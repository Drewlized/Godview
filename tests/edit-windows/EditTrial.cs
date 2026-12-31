using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Pause=System.Threading.Thread;
using Forms=System.Windows.Forms;
namespace DrewOrbit;

// Copied into a test build by EditTrial.ps1. All texts are made up. Every result is read again without the code under test.
sealed class EnterBox:Forms.TextBox
{
    protected override Forms.CreateParams CreateParams{get{var c=base.CreateParams;c.Style|=0x1000;return c;}} // It says that it wants the Enter key.
}
static class EditTarget
{
    internal static void Run(){
        Forms.Application.EnableVisualStyles();
        using var form=new Forms.Form{Text="Edit trial",ClientSize=new(760,520),StartPosition=Forms.FormStartPosition.Manual,Location=new(60,40)};
        var rich=new Forms.RichTextBox{Bounds=new(10,10,740,300),Name="Body",AccessibleName="Letter",HideSelection=false,DetectUrls=false,Font=new("Segoe UI",11)};
        var plain=new EnterBox{Bounds=new(10,320,740,120),Multiline=true,AcceptsReturn=true,Name="Notes",AccessibleName="Notes",ScrollBars=Forms.ScrollBars.Vertical};
        var secret=new Forms.TextBox{Bounds=new(10,450,340,26),UseSystemPasswordChar=true,Name="Pass",AccessibleName="Password"};
        var code=new Forms.TextBox{Bounds=new(370,450,340,26),Name="CardNumber",AccessibleName="Card number"};
        // The shortcuts of an ordinary editor.
        rich.KeyDown+=(_,e)=>{
            var style=e.KeyData switch{Forms.Keys.Control|Forms.Keys.B=>FontStyle.Bold,Forms.Keys.Control|Forms.Keys.I=>FontStyle.Italic,Forms.Keys.Control|Forms.Keys.U=>FontStyle.Underline,_=>FontStyle.Regular};
            if(style==FontStyle.Regular || rich.SelectionFont is not {} font)return;
            rich.SelectionFont=new(font,font.Style^style);e.SuppressKeyPress=e.Handled=true;
        };
        form.Controls.AddRange([rich,plain,secret,code]);
        void Out(string s){Console.Out.WriteLine(s);Console.Out.Flush();}
        form.Shown+=(_,_)=>Out("window "+form.Handle);
        new Thread(()=>{
            while(Console.In.ReadLine() is {} line)
                form.Invoke(()=>{
                    string word=line.Split(' ')[0],rest=line.Length>word.Length?Encoding.UTF8.GetString(Convert.FromBase64String(line[(word.Length+1)..])):"";
                    Forms.TextBoxBase box=word.EndsWith("plain")?plain:word.EndsWith("secret")?secret:word.EndsWith("code")?code:rich;
                    if(word.StartsWith("set")){form.TopMost=true;form.Activate();if(box==rich)rich.Clear();box.Text=box==rich?rest:rest.Replace("\n","\r\n");box.Focus();box.Select(0,0);}
                    if(word=="mix"){int at=rich.Find("beach");rich.Select(at,2);rich.SelectionFont=new(rich.Font,FontStyle.Bold);rich.Select(0,0);}
                    if(word.StartsWith("choose")){string t=box==rich?rich.Text:plain.Text;int at=t.IndexOf(rest,StringComparison.Ordinal);box.Select(at,rest.Length);}
                    if(word.StartsWith("get"))Out("text "+Convert.ToBase64String(Encoding.UTF8.GetBytes(box.Text.Replace("\r\n","\n"))));
                    else if(word=="bold"){int at=rich.Text.IndexOf(rest,StringComparison.Ordinal);int s=rich.SelectionStart,l=rich.SelectionLength;string b="";for(int i=0;i<rich.TextLength;i++){rich.Select(i,1);b+=rich.SelectionFont?.Bold==true?'1':'0';}rich.Select(s,l);Out("bold "+b);}
                    else Out("done "+word);
                });
            form.BeginInvoke(form.Close);
        }){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
}

public partial class Popup
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Sides r);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,nuint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindowEx(nint parent,nint after,string? kind,string? title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageW")] static extern nint SendText(nint h,uint message,nint a,string b);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageW")] static extern nint ReadText(nint h,uint message,nint a,StringBuilder b);
    [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern nint SendPlain(nint h,uint message,nint a,nint b);
    struct Sides{public int L,T,R,B;}

    async Task RunEditTrial(){
        int passed=0,failed=0,skipped=0;
        void Log(string text){lock(turnLog)File.AppendAllText("verification.txt",text+Environment.NewLine);}
        static string Show(string s)=>s.Length>420?s.Replace("\n","⏎")[..420]+"…":s.Replace("\n","⏎");
        void Check(bool ok,string name,string seen=""){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+name+(seen==""?"":" · "+Show(seen)));}
        void Skip(string name,string why){skipped++;Log("SKIP "+name+" · "+why);}
        async Task<bool> Until(Func<bool> done,int limit){for(long end=Now+limit;Now<end;await Task.Delay(20))if(done())return true;return done();}
        bool Bring(nint h){
            for(int i=0;i<6 && GetForegroundWindow()!=h;i++){
                SetForegroundWindow(h);Pause.Sleep(120);
                if(GetForegroundWindow()!=h && GetWindowRect(h,out var r)){SetCursorPos(r.L+140,r.T+12);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);Pause.Sleep(150);}
            }
            return GetForegroundWindow()==h;
        }
        void Shot(string name,nint h){
            try{GetWindowRect(h,out var r);using var full=new Bitmap(r.R-r.L,r.B-r.T);using(var g=Graphics.FromImage(full))g.CopyFromScreen(r.L,r.T,0,0,full.Size);
                using var small=new Bitmap(full,Math.Min(720,full.Width),full.Height*Math.Min(720,full.Width)/full.Width);small.Save("shot-"+name+".jpg",System.Drawing.Imaging.ImageFormat.Jpeg);}
            catch(Exception e){Log("NOTE no picture: "+e.Message);}
        }
        const string Letter="Our trip to the coast\n\nWe leave on Monday morning. Dr. Lee brings the car. It is very fast!\n\nThe hotel is close to the beach. Bring a towel.\n\nWe come back on Monday evening. Call me soon.";
        const string Bad="I will recieve teh package tomorow. Becuase Samuku said so.\nThe secnd line is definately wrong.";
        SystemParametersInfo(0x2001,0,0,0);Speak.IsChecked=false;ListenEdges.IsChecked=false;Navigate.IsChecked=true;

        async Task<string> Say(string words,nint h,CancellationToken stop=default){
            windowsOpen=nothingOpen;
            try{return await EditTurn(words,false,h,stop) ?? "NOT MINE";}catch(Exception e){return e.GetType().Name+": "+e.Message;}
        }
        async Task<string> Yes(){
            if(windowsOpen.Each is not {} each)return "nothing was asked";
            windowsOpen=nothingOpen;try{return await each.Run(default);}catch(Exception e){return e.GetType().Name+": "+e.Message;}
        }
        async Task<string> Undo(){try{return await UndoTurn("undo that",default) ?? "NOT MINE";}catch(Exception e){return e.GetType().Name+": "+e.Message;}}

        // The same requests in every app. set puts a text there with the cursor at the start, get reads it back.
        async Task App(string app,nint h,Func<string,Task> set,Func<Task<string>> get,Func<string,Task>? choose=null,bool lines=true){
            async Task One(string words,string want,string? before=null,string? select=null){
                string text=before??Letter;
                try{
                    await set(text);Bring(h);await Task.Delay(120);if(select!=null)await choose!(select);
                    var time=Stopwatch.StartNew();string said=await Say(words,h);long took=time.ElapsedMilliseconds;await Task.Delay(60);
                    string now=await get();Check(now.TrimEnd('\n')==want.TrimEnd('\n'),$"{app}: {words}",$"{said} {took} ms"+(now==want?"":" ["+now+"]"));
                    if(now==text)return;
                    string back=await Undo();await Task.Delay(60);now=await get();Check(now.TrimEnd('\n')==text.TrimEnd('\n'),$"{app}: undo that, after {words}",$"{back}"+(now==text?"":" ["+now+"]"));
                }catch(Exception e){Check(false,$"{app}: {words}",e.GetType().Name+": "+e.Message);}
            }
            await One("replace towel with swimsuit",Letter.Replace("towel","swimsuit"));
            await One("delete the last sentence",Letter.Replace(" Call me soon.",""));
            await One("remove the second paragraph",Letter.Replace("The hotel is close to the beach. Bring a towel.\n\n",""));
            await One("replace every Monday with Tuesday",Letter.Replace("Monday","Tuesday"));
            await One("delete the word very",Letter.Replace("very ",""));
            if(lines)await One("move the last paragraph to the top","We come back on Monday evening. Call me soon.\n\n"+Letter.Replace("\n\nWe come back on Monday evening. Call me soon.",""));
            if(choose!=null)await One("replace this with a big hat",Letter.Replace("a towel","a big hat"),null,"a towel");
            await One("fix the spelling here","I will receive the package tomorrow. Because Samuku said so.\nThe secnd line is definately wrong.",Bad);
            await One("fix the spelling","I will receive the package tomorrow. Because Samuku said so.\nThe second line is definitely wrong.",Bad);
            await One("replace Monday with Tuesday in the last paragraph",Letter.Replace("Monday evening","Tuesday evening"));
            await One("make the last sentence uppercase",Letter.Replace("Call me soon.","CALL ME SOON."));
            await One("replace very with nothing",Letter.Replace("very ",""));
            await One("replace cat with dog",Letter);
            // A question first, and only a yes changes something.
            await set(Letter);Bring(h);await Task.Delay(120);string asked=await Say("replace Monday with Tuesday",h);string still=await get();
            Check(asked.Contains("2 times") && still.TrimEnd('\n')==Letter,$"{app}: asks before two places",asked);
            string yes=await Yes();string both=await get();Check(both.TrimEnd('\n')==Letter.Replace("Monday","Tuesday"),$"{app}: yes changes both",yes+" ["+both+"]");
            // Later words stay when the change is put back.
            await set(Letter);Bring(h);await Task.Delay(120);await Say("replace towel with swimsuit",h);
            keybd_event(17,0,0,0);keybd_event(35,0,1,0);keybd_event(35,0,3,0);keybd_event(17,0,2,0);foreach(char c in "XY"){keybd_event((byte)c,0,0,0);keybd_event((byte)c,0,2,0);}await Task.Delay(300);
            string later=await get();string put=await Undo();string kept=await get();
            Check(kept.TrimEnd('\n')==later.TrimEnd('\n').Replace("swimsuit","towel") && kept.TrimEnd('\n').EndsWith("xy",StringComparison.OrdinalIgnoreCase),$"{app}: what was typed later stays",put+" ["+kept+"]");
            // Selecting changes nothing and selects exactly that.
            await set(Letter);Bring(h);await Task.Delay(120);string chose=await Say("select the second paragraph",h);var spot=await Task.Run(()=>Desktop.ReadTextSpot(h));
            Check(spot!=null && spot.Text.Substring(spot.Start,spot.Length)=="The hotel is close to the beach. Bring a towel." && (await get()).TrimEnd('\n')==Letter,$"{app}: select the second paragraph",chose);
            Shot(app.Replace(' ','-').ToLowerInvariant(),h);
        }
        Desktop.EditTrace=line=>Log("look "+Show(line));
        try{
            // 1. A letter and notes in a program with Windows' own text controls.
            var lines=new BlockingCollection<string>();nint window=0;
            using(var target=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--edit-trial-target"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!){
                _=Task.Run(()=>{while(target.StandardOutput.ReadLine() is {} l){if(l.StartsWith("window "))window=nint.Parse(l[7..]);else lines.Add(l);}});
                await Until(()=>window!=0,20000);
                async Task<string> Ask(string word,string text=""){
                    while(lines.TryTake(out _)){}
                    target.StandardInput.WriteLine(text==""?word:word+" "+Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));target.StandardInput.Flush();
                    return await Task.Run(()=>lines.TryTake(out var l,5000)?l:"");
                }
                async Task<string> Get(string word)=>Encoding.UTF8.GetString(Convert.FromBase64String((await Ask(word)).Split(' ')[^1]));
                foreach(string box in new[]{"rich","plain"})
                    await App(box=="rich"?"Rich text":"Plain box",window,t=>Ask("set"+box,t),()=>Get("get"+box),t=>Ask("choose"+box,t));

                await Ask("setrich",Letter);Bring(window);await Task.Delay(150);
                string b0=(await Ask("bold")).Split(' ')[^1],said=await Say("make the title bold",window),b1=(await Ask("bold")).Split(' ')[^1];
                int title="Our trip to the coast".Length;
                Check(!b0.Contains('1') && b1==new string('1',title)+new string('0',b1.Length-title) && await Get("getrich")==Letter,"Rich text: make the title bold",said+" "+b1[..Math.Min(40,b1.Length)]);
                string undone=await Undo(),b2=(await Ask("bold")).Split(' ')[^1];
                Check(b2==b0 && undone.StartsWith("I undid"),"Rich text: undo that, after bold",undone);
                await Say("make the title bold",window);
                Check((await Say("make the title bold",window)).Contains("already"),"Rich text: already bold");
                await Ask("chooserich","towel");said=await Say("make it italic",window);Check(said.StartsWith("I made") && said.Contains("italic"),"Rich text: make it italic, with a word selected",said);
                await Ask("setrich",Letter);await Ask("mix");Bring(window);said=await Say("move the second paragraph to the top",window);
                Check(said.Contains("mixed formatting") && await Get("getrich")==Letter,"Rich text: mixed formatting is not lost",said);
                said=await Say("delete the second paragraph",window);string gone=await Get("getrich");await Undo();string mixed=(await Ask("bold")).Split(' ')[^1];
                Check(gone!=Letter && await Get("getrich")==Letter && mixed.Count(c=>c=='1')==2,"Rich text: undo brings the bold letters back too",said+" "+mixed.Count(c=>c=='1'));
                await Ask("setsecret","Monday secret");Bring(window);said=await Say("replace Monday with Tuesday",window);
                Check(said.Contains("password") && await Get("getsecret")=="Monday secret","A password box is left alone",said);
                await Ask("setcode","Monday");said=await Say("replace Monday with Tuesday",window);Check(said.Contains("private") && await Get("getcode")=="Monday","A card number box is left alone",said);
                await Ask("setrich",Letter);Bring(window);using(var stop=new CancellationTokenSource()){stop.Cancel();said=await Say("replace towel with hat",window,stop.Token);}
                Check(said.Contains("Cancel") && await Get("getrich")==Letter,"Stop before the change leaves the text alone",said);
                // Another window comes in front before the change.
                target.StandardInput.Close();target.WaitForExit(3000);
            }

            // 2. Notepad.
            string note=Path.GetFullPath("trial note.txt");File.WriteAllText(note,"start");
            using(var pad=Process.Start(new ProcessStartInfo("notepad.exe",$"\"{note}\""){UseShellExecute=true})){
                nint h=0;await Until(()=>(h=Desktop.EditWindow("trial note"))!=0,15000);await Task.Delay(800);
                nint edit=h==0?0:FindWindowEx(h,0,"Edit",null);
                if(edit==0)Skip("Notepad",h==0?"it didn't open":"its text control is another kind");
                else{
                    Task Set(string t){SendText(edit,12,0,t.Replace("\n","\r\n"));SendPlain(edit,0xB1,0,0);return Task.CompletedTask;}
                    Task<string> Get(){var b=new StringBuilder(5000);ReadText(edit,13,5000,b);return Task.FromResult(b.ToString().Replace("\r\n","\n"));}
                    Bring(h);await App("Notepad",h,Set,Get);
                    await Set(Letter);string said=await Say("make the title bold",h);Check(said.Contains("no bold") && await Get()==Letter,"Notepad: has no bold text",said);
                }
                try{pad?.Kill();}catch(InvalidOperationException){}
                foreach(var p in Process.GetProcessesByName("notepad"))try{p.Kill();}catch(Exception){}
            }

            // 3. A web page with a text box and a formatted box. The page tells its real text in the window title.
            var browser=new[]{@"C:\Program Files\Google\Chrome\Application\chrome.exe",@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"}.FirstOrDefault(File.Exists);
            if(browser==null)Skip("Web page","no browser on this computer");
            else{
                string page=Path.GetFullPath("page.html");
                string script="""
                    const T=TEXTS;let box;const hash=s=>{let h=7;for(const c of s)h=(h*31+c.charCodeAt(0))>>>0;return h};
                    const read=()=>box.value??box.innerText;
                    const tell=()=>{if(!T.told)return;const t=read().replace(/\u00a0/g,' ').replace(/\n+$/,'');document.title='edit-trial '+T.n+' '+t.length+' '+hash(t)+' '+(/<b>|<strong|font-weight/i.test(box.innerHTML)?'bold':'plain')};
                    const go=(id,n)=>{box=document.getElementById(id);T.told=0;T.n=n+'-'+Date.now()%100000;if('value' in box){box.value=T[n];box.focus();box.setSelectionRange(0,0)}else{box.textContent=T[n];box.focus();const r=document.createRange();r.setStart(box,0);r.collapse(true);const s=getSelection();s.removeAllRanges();s.addRange(r)}document.title='edit-trial '+T.n};
                    addEventListener('input',tell);
                    addEventListener('keydown',e=>{if(e.key=='F2'){e.preventDefault();T.told=!T.told;if(T.told)tell();else document.title='edit-trial '+T.n;return}const k={F6:['a',0],F7:['a',1],F8:['b',0],F9:['b',1]}[e.key];if(k){e.preventDefault();go(k[0],k[1])}});
                    addEventListener('load',()=>go('a',0));
                    """.Replace("TEXTS",System.Text.Json.JsonSerializer.Serialize(new Dictionary<string,string>{["0"]=Letter,["1"]=Bad}));
                File.WriteAllText(page,"<!doctype html><meta charset=utf-8><title>edit-trial</title><body style='font:16px sans-serif'><textarea id=a aria-label='Message' style='width:90%;height:220px;font:16px sans-serif' spellcheck=false></textarea><div id=b contenteditable=true role=textbox aria-multiline=true aria-label='Formatted text' spellcheck=false style='white-space:pre-wrap;border:1px solid;width:90%;height:220px;margin-top:8px'></div><script>"+script+"</script>");
                using var web=Process.Start(new ProcessStartInfo(browser,$"--user-data-dir=\"{Path.GetFullPath("browser")}\" --no-first-run --no-default-browser-check --disable-sync --window-position=20,20 --window-size=960,680 --app=\"file:///{page.Replace('\\','/')}\""){UseShellExecute=false});
                nint h=0;await Until(()=>(h=Desktop.EditWindow("edit-trial"))!=0,30000);await Task.Delay(2500);
                if(h==0 || !Bring(h))Skip("Web page",h==0?"the browser didn't open":"it couldn't be brought to the front");
                else{
                    static uint Hash(string s){uint v=7;foreach(char c in s)v=unchecked(v*31+c);return v;}
                    foreach(var (app,first) in new[]{("Web text box",0x75),("Web formatted box",0x77)}){
                        async Task Set(string t){
                            Bring(h);byte key=(byte)(first+(t==Bad?1:0));string was=Desktop.Name(h);keybd_event(key,0,0,0);keybd_event(key,0,2,0);
                            await Until(()=>Desktop.Name(h)!=was,3000);await Task.Delay(250);
                        }
                        // Only when it is asked, because the title of a real page doesn't change with every word.
                        async Task Tell(bool on){keybd_event(0x71,0,0,0);keybd_event(0x71,0,2,0);await Until(()=>Regex.IsMatch(Desktop.Name(h),@"edit-trial \S+ \d+ \d+")==on,3000);await Task.Delay(60);}
                        // The title must agree with what Windows says the text is. Otherwise the reading itself is wrong.
                        async Task<string> Get(){
                            await Task.Delay(150);await Tell(true);var spot=await Task.Run(()=>Desktop.ReadTextSpot(h));string text=(spot?.Text??"nothing").TrimEnd('\n');
                            var m=Regex.Match(Desktop.Name(h),@"edit-trial \S+ (\d+) (\d+)");await Tell(false);
                            return m.Success && int.Parse(m.Groups[1].Value)==text.Length && uint.Parse(m.Groups[2].Value)==Hash(text)?text:$"PAGE SAYS {m.Groups[1].Value}, WINDOWS SAYS {text.Length}: {text}";
                        }
                        await App(app,h,Set,Get);
                        await Set(Letter);string said=await Say("make the title bold",h);await Task.Delay(300);await Tell(true);bool bold=Desktop.Name(h).Contains(" bold");await Tell(false);
                        Check(first==0x75?!bold && !said.StartsWith("I made"):bold && said.StartsWith("I made") && await Get()==Letter,$"{app}: make the title bold",said);
                    }
                }
                try{web?.Kill(true);}catch(InvalidOperationException){}
            }
        }catch(Exception e){failed++;Log("FAIL trial · "+e);}
        finally{
            Log($"{passed} passed, {failed} failed, {skipped} skipped");Log(failed==0?"PASS edit trial":"FAILED edit trial");
            System.Windows.Application.Current.Shutdown(failed==0?0:1);
        }
    }
}
public static partial class Desktop
{
    internal static nint EditWindow(string title)=>Windows().FirstOrDefault(w=>Name(w).StartsWith(title,StringComparison.OrdinalIgnoreCase));
}
