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

// Copied into a test build by DictationTrial.ps1. All texts are made up. Every result is read again without the code under test.
static class DictationTarget
{
    internal static void Run(){
        Forms.Application.EnableVisualStyles();
        using var form=new Forms.Form{Text="Dictation trial",ClientSize=new(760,420),StartPosition=Forms.FormStartPosition.Manual,Location=new(60,40),KeyPreview=true};
        var rich=new Forms.RichTextBox{Bounds=new(10,10,740,130),Name="Body",AccessibleName="Letter",Font=new("Segoe UI",11)};
        var plain=new Forms.TextBox{Bounds=new(10,150,740,120),Multiline=true,AcceptsReturn=true,Name="Notes",AccessibleName="Notes"};
        var line=new Forms.TextBox{Bounds=new(10,290,740,26),Name="Subject",AccessibleName="Subject"};
        var secret=new Forms.TextBox{Bounds=new(10,330,340,26),UseSystemPasswordChar=true,Name="Pass",AccessibleName="Password"};
        var code=new Forms.TextBox{Bounds=new(370,330,340,26),Name="CardNumber",AccessibleName="Card number"};
        var send=new Forms.Button{Bounds=new(10,370,200,30),Text="Send"};int sent=0;send.Click+=(_,_)=>sent++;form.AcceptButton=send;
        form.Controls.AddRange([rich,plain,line,secret,code,send]);
        void Out(string s){Console.Out.WriteLine(s);Console.Out.Flush();}
        form.Shown+=(_,_)=>Out("window "+form.Handle);
        new Thread(()=>{
            while(Console.In.ReadLine() is {} l)
                form.Invoke(()=>{
                    var f=l.Split(' ');string rest=f.Length>2?Encoding.UTF8.GetString(Convert.FromBase64String(f[2])):"";
                    Forms.TextBoxBase box=f.Length<2?plain:f[1] switch{"rich"=>rich,"line"=>line,"secret"=>secret,"code"=>code,_=>plain};
                    if(f[0]=="set"){form.Activate();box.Text=rest.Replace("\n","\r\n");box.Focus();box.Select(box.TextLength,0);}
                    if(f[0]=="focus")box.Focus();
                    if(f[0]=="caret")box.Select(int.Parse(rest),0);
                    if(f[0]=="get")Out("text "+Convert.ToBase64String(Encoding.UTF8.GetBytes(box.Text.Replace("\r\n","\n").Replace('\v','\n'))));
                    else if(f[0]=="sent")Out("sent "+sent);
                    else Out("done "+l.Split(' ')[0]);
                });
            form.BeginInvoke(form.Close);
        }){IsBackground=true}.Start();
        Forms.Application.Run(form);
    }
}
public partial class Popup
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder b,int most);
    delegate bool EachWindow(nint h,nint x);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(nint h,EachWindow each,nint x);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder b,int most);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Sides r);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,nuint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint FindWindowEx(nint parent,nint after,string? kind,string? title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageW")] static extern nint ReadText(nint h,uint message,nint a,StringBuilder b);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageW")] static extern nint SendText(nint h,uint message,nint a,string b);
    [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern nint SendPlain(nint h,uint message,nint a,nint b);
    struct Sides{public int L,T,R,B;}
    static readonly List<string> trialWords=new();
    // Each made-up sound holds the number of its sentence, small enough that the rest doesn't count as quiet. Joined sounds are joined sentences.
    static float[] TrialSound(string text){lock(trialWords){trialWords.Add(text);var s=new float[text.Split(' ').Length*4800];Array.Fill(s,.5f);s[0]=1+trialWords.Count/4096f;return s;}}
    static Reading TrialReader(float[] s){
        var said=new List<string>();lock(trialWords)foreach(float v in s)if(v>=1)said.Add(trialWords[(int)Math.Round((v-1)*4096)-1]);
        var w=string.Join(' ',said).Split(' ');return new(string.Join(' ',w),w.Select(x=>" "+x).ToArray(),w.Select((_,i)=>i*.3f).ToArray());
    }
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    static string KindOf(nint h){var k=new StringBuilder(80);GetClassName(h,k,80);return k.ToString();}
    static volatile nint watched;static volatile string other="";
    async Task RunDictationTrial(){
        int passed=0,failed=0,skipped=0;
        void Log(string text){lock(turnLog)File.AppendAllText("verification.txt",text+Environment.NewLine);}
        static string Show(string s)=>s.Length>420?s.Replace("\n","⏎")[..420]+"…":s.Replace("\n","⏎");
        void Check(bool ok,string name,string seen=""){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+name+(seen==""?"":" · "+Show(seen)));}
        async Task<bool> Until(Func<bool> done,int limit){for(long end=Now+limit;Now<end;await Task.Delay(20))if(done())return true;return done();}
        bool Bring(nint h){
            for(int i=0;i<6 && GetForegroundWindow()!=h;i++){SetForegroundWindow(h);Pause.Sleep(120);
                if(GetForegroundWindow()!=h && GetWindowRect(h,out var r)){SetCursorPos(r.L+140,r.T+12);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);Pause.Sleep(150);}}
            if(GetForegroundWindow()!=h && KindOf(GetForegroundWindow())=="Windows.UI.Core.CoreWindow"){
                // The first-use page of a new computer covers the whole screen. An empty desktop doesn't have it.
                ShowWindow(GetForegroundWindow(),0);dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;shell.MinimizeAll();Pause.Sleep(1000);ShowWindow(h,9);SetForegroundWindow(h);Pause.Sleep(500);
            }
            return GetForegroundWindow()==h;
        }
        // Sees whether another window comes in front during one dictation, also for a moment.
        new Thread(()=>{while(true){nint w=watched,now=GetForegroundWindow();if(w!=0 && now!=w && now!=0 && other=="")other=KindOf(now)+" “"+Desktop.Name(now)+"”";Pause.Sleep(3);}}){IsBackground=true}.Start();
        int again=0;DictationTypist.Locking=t=>Log("NOTE   kept what stands there: "+Show(t));
        bool Disturbed(string name){if(other=="" || again>=10)return false;again++;Log("NOTE "+name+" again, in front came "+other);return true;}
        void Shot(string name,nint h){
            try{GetWindowRect(h,out var r);using var full=new Bitmap(r.R-r.L,r.B-r.T);using(var g=Graphics.FromImage(full))g.CopyFromScreen(r.L,r.T,0,0,full.Size);
                using var small=new Bitmap(full,Math.Min(560,full.Width),full.Height*Math.Min(560,full.Width)/full.Width);small.Save("shot-"+name+".jpg",System.Drawing.Imaging.ImageFormat.Jpeg);}
            catch(Exception e){Log("NOTE no picture: "+e.Message);}
        }
        void Tap(byte key){keybd_event(key,0,0,0);keybd_event(key,0,2,0);}
        SystemParametersInfo(0x2001,0,0,0);Speak.IsChecked=false;ListenEdges.IsChecked=false;
        CancellationTokenSource mic=new();live=mic;
        // A sentence arrives as it does from the microphone: words so far, then the end. slow gives the first letters time to appear.
        List<long> delays=new();
        int pace=45;
        async Task Say(string text,bool slow=true){
            var w=text.Split(' ');string quick=Regex.Replace(text.ToUpperInvariant(),"[^A-Z' ]","");
            for(int i=1;slow && i<=w.Length;i++){OnWords(string.Join(' ',quick.Split(' ').Take(i)),false,Array.Empty<float>(),mic.Token);ShowExact(string.Join(' ',w[..i]));await Task.Delay(pace);}
            OnWords(quick,true,TrialSound(text),mic.Token);
        }
        async Task<string> Begin(string words="start dictating"){try{return await DictationTurn(words,mic.Token)??"NOT MINE";}catch(Exception e){return e.GetType().Name+": "+e.Message;}}
        async Task Done(){var w=writing;await Say("Stop writing.");await Until(()=>writing==null,3000);if(w!=null)await Task.WhenAny(w.Typing,Task.Delay(5000));}
        async Task Flush(){if(writing is {} w){await w.Tail;w.Changed.Release();}await Task.Delay(350);}
        // The same dictation in every box. get reads the box without the code under test.
        bool listened=false;
        async Task Box(string app,nint h,Func<string,Task> set,Func<Task<string>> get,bool lines,bool between=true){
            int many=app.StartsWith("Firefox")?3:14; // Its window title holds less text.
            // Two dictations close together: the end of the first must not make the second one deaf. Windows lets keys
            // through only when a window of the same rank is in front, so this waits for the first box.
            if(!listened){
                listened=true;await set("");Bring(h);await Task.Delay(300);
                using var second=await Task.Run(()=>{var first=DictationKeys.Start();var next=DictationKeys.Start();bool old=first?.Hears==true;first?.Dispose();Check(first!=null && next!=null && !old && next.Hears,"The newer of two listeners hears the person");return next;});
                await Task.Delay(150);int before=second?.Count??0;Tap(0x87);await Task.Delay(300);Check(second!=null && second.Count==before+1,"A key counts once after the older one ended",$"{before} then {second?.Count}, in front {GetForegroundWindow()==h}");
            }
            string L(string s)=>lines?s:s.Replace("\n\n","  ").Replace('\n',' ');
            async Task One(string name,string before,string want,params string[] said){
                for(bool once=true;once;)try{
                    once=false;await set(before);Bring(h);await Task.Delay(150);other="";watched=h;string began=await Begin();if(began!=WritingNow){if(Disturbed(name)){once=true;continue;}Check(false,app+": "+name,"began with: "+began+", focus "+await Task.Run(()=>{try{var f=System.Windows.Automation.AutomationElement.FocusedElement;return f==null?"none":f.Current.ControlType.ProgrammaticName+" "+f.Current.ClassName;}catch(Exception e){return e.GetType().Name;}}));return;}
                    var time=Stopwatch.StartNew();foreach(var s in said){await Say(s);await Task.Delay(60);}
                    await Done();long took=time.ElapsedMilliseconds;await Task.Delay(250);string got=await get();
                    // A slow computer shows typed letters later.
                    var late=Stopwatch.StartNew();string last=got;long moved=0;
                    while(got.TrimEnd('\n')!=L(want).TrimEnd('\n') && late.ElapsedMilliseconds-moved<8000 && late.ElapsedMilliseconds<90000){await Task.Delay(250);got=await get();if(got!=last){last=got;moved=late.ElapsedMilliseconds;}}
                    if(moved>3000)Log($"NOTE {app}: {name}, the app showed the last letters {moved/1000.0:0.0} s after the end");
                    if(got.TrimEnd('\n')!=L(want).TrimEnd('\n') && Disturbed(name)){once=true;continue;}
                    Check(got.TrimEnd('\n')==L(want).TrimEnd('\n'),app+": "+name,(got.TrimEnd('\n')==L(want)?"":"["+got+"] wanted ["+L(want)+"] ")+Regex.Replace(PillText.Text,@"\s+"," "));
                }catch(Exception e){Check(false,app+": "+name,e.GetType().Name+": "+e.Message);}
                finally{watched=0;DropDictation();dropRest=false;}
            }
            await One("a letter with lines","","Hi Marcus, thanks for the plan.\nWe need 25 chairs by March 3rd.\n\nSee you at 6:30.","Hi Marcus, thanks for the plan.","New line.","Um, we need twenty five chairs by march third.","New paragraph.","See you at six thirty.");
            await One("corrections","","The meeting is on Tuesday at the office. Bring your laptop.","The meeting is on Monday at the office.","No, I meant Tuesday.","Bring a towel.","Scratch that.","Bring your laptop.");
            await One("names, marks and an address","","Hi Priya, it's Siobhan O'Connor. My email is siobhan.oconnor@example.com. Can you ask Dr. Nguyen about the budget? Great!","Hi Priya, it's Siobhan O'Connor.","My email is siobhan dot oconnor at example dot com.","Can you ask Dr. Nguyen about the budget?","Great!");
            await One("corrections of names and times","","Lunch with Maria on Friday at 1:15.","Lunch with Mario on Friday at one fifteen.","No, I meant Maria.");
            // Google Docs doesn't tell what stands in front of the cursor, so there is no telling whether a space is missing.
            if(!app.Contains("Google Docs") && app!="Writer")await One("behind what was there","Dear Anna,","Dear Anna, I will be late. “Sorry” is the word…","I will be late.","“Sorry” is the word…");
            await One("long text","",string.Join(" ",Enumerable.Range(0,many).Select(i=>$"This is sentence {(char)('A'+i)} of a long letter.")),Enumerable.Range(0,many).Select(i=>$"This is sentence {(char)('A'+i)} of a long letter.").ToArray());
            // One sentence far in front changes, and the next one still goes to the end.
            string[] story=Enumerable.Range(0,many).Select(i=>$"This is sentence {(char)('A'+i)} of a long letter.").ToArray();
            await One("a change of the second sentence","",string.Join(" ",story[..1].Append("We will see Bob there.").Concat(story[2..]).Append("Goodbye for now.")),[..story,"Change the second sentence to we will see Bob there.","Goodbye for now."]);
            await One("the second sentence goes","",string.Join(" ",story[..1].Concat(story[2..]).Append("Goodbye for now.")),[..story,"Delete the second sentence.","Goodbye for now."]);
            // The person presses a key in the moment before GODVIEW changes it. Then the sentence stays, and the next one still goes to the end.
            if(!app.Contains("Google Docs") && app!="Writer" && many>5){
                int asked=0;Desktop.DictationField.Typing=()=>{if(!Ready())return;asked++;Desktop.DictationField.Typing=null;Tap(0x87);Pause.Sleep(120);};
                bool Ready(){lock(this)return writing?.Text.Text.Contains("We will see Bob",StringComparison.Ordinal)==true;}
                await One("a key in the moment of the change","",string.Join(" ",story.Append("Goodbye for now.")),[..story,"Change the second sentence to we will see Bob there.","Goodbye for now."]);
                Desktop.DictationField.Typing=null;Check(asked==1,app+": the key came in that moment",asked+" times");
                await One("put it back","",string.Join(" ",story.Append("Goodbye for now.")),[..story,"Delete the second sentence.","Put it back.","Goodbye for now."]);
            }
            // What the person typed or selected stays, whatever is corrected after it.
            async Task Theirs(string name,string want,Action act,bool behind=false){
                for(bool once=true;once;)try{
                    once=false;await set("");Bring(h);await Task.Delay(150);other="";watched=h;await Begin();
                    // At once behind GODVIEW's own keys, or when they are all there.
                    var did=new TaskCompletionSource();
                    if(behind)Desktop.DictationField.Typing=()=>{Desktop.DictationField.Typing=null;_=Task.Run(()=>{Pause.Sleep(40);act();did.TrySetResult();});};
                    await Say("We meet on Monday.",false);await Flush();
                    if(behind)await Task.WhenAny(did.Task,Task.Delay(5000));
                    else{if(between)for(int i=0;i<60 && !(await get()).Contains("We meet on Monday.");i++)await Task.Delay(250);else await Task.Delay(1500);await Task.Delay(300);act();}
                    await Task.Delay(300);await Say("No, I meant Tuesday.");await Flush();await Task.Delay(400);string caption=Regex.Replace(PillText.Text,@"\s+"," ");await Done();await Task.Delay(400);
                    string got=await get();if(got!=want && Disturbed(name)){once=true;continue;}
                    Check(Regex.IsMatch(got.Replace('\u00a0',' '),want,RegexOptions.IgnoreCase),app+": "+name,"["+got+"] "+caption);
                }catch(Exception e){Check(false,app+": "+name,e.GetType().Name+": "+e.Message);}
                finally{Desktop.DictationField.Typing=null;watched=0;DropDictation();dropRest=false;}
            }
            await Theirs("a blank of the person stays",@"^We meet on Monday\. ?\s*$",()=>Tap(32));
            await Theirs("letters right behind its own stay",@"^We meet on Monday\.ab\s*$",()=>{Tap(65);Tap(66);},true);
            await Theirs("selected text stays",@"^We meet on Monday\.\s*$",()=>{keybd_event(17,0,0,0);Tap(65);keybd_event(17,0,2,0);});
            await Theirs("a moved cursor takes nothing back",@"^We meet on Monday\.\s*$",()=>{for(int i=0;i<5;i++)Tap(37);});
            if(!between)return; // Reading this app takes keys.
            // As fast as a person talks: three words a second.
            pace=330;await One("at the speed of a person","","This is sentence A of a letter. We need 25 chairs on Friday. Everybody is happy with that.","This is sentence A of a letter.","We need twenty five chairs on Friday.","Everybody is happy with that.");pace=45;
            // While somebody talks, the words are already there.
            await set("");Bring(h);await Task.Delay(150);await Begin();
            pace=150;var talk=Say("People open the app and they say what they want and it is done.");await Task.Delay(900);string early=await get();await talk;pace=45;await Task.Delay(500);await Done();await Task.Delay(250);string end=await get();
            Check(early.StartsWith("People open") && early.Length<60 && end.TrimEnd()=="People open the app and they say what they want and it is done.",app+": words appear while talking","["+early+"] then ["+end+"]");
            // The person types in between.
            await set("");Bring(h);await Task.Delay(150);await Begin();await Say("The first part.");await Flush();
            for(int i=0;i<60 && !(await get()).Contains("The first part.");i++)await Task.Delay(250);
            Tap(35);foreach(char c in "XY")Tap((byte)c);await Task.Delay(300);await Say("The second part.");await Say("Scratch that.");await Say("The third part.");await Done();await Task.Delay(250);end=await get();
            Check(Regex.IsMatch(end,@"^The first part\.\s?xy\s?The third part\.\s*$",RegexOptions.IgnoreCase),app+": keys of the person in between stay","["+end+"]");
            DropDictation();dropRest=false;
        }
        Desktop.DictationField? field=null;
        async Task Writer(){
            string profile="file:///"+Path.GetFullPath("only-writer").Replace('\\','/');
            using var office=Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\LibreOffice\program\swriter.exe"),$"-env:UserInstallation={profile} --norestore --nologo"){UseShellExecute=false});
            nint h=0;await Until(()=>(h=Desktop.TrialWindow("Untitled"))!=0,90000);await Task.Delay(8000);
            if(h==0 || !Bring(h)){Check(false,"Writer opens and comes to the front");return;}
            Log("NOTE Writer: "+Desktop.Name(h)+", "+KindOf(h));
            void Ctrl(byte key){keybd_event(17,0,0,0);Tap(key);keybd_event(17,0,2,0);}
            async Task Set(string t){Bring(h);Ctrl(65);await Task.Delay(150);Tap(46);await Task.Delay(150);if(t!=""){System.Windows.Clipboard.SetText(t);Ctrl(86);await Task.Delay(500);}Ctrl(35);await Task.Delay(300);}
            // Read by copying, and then the cursor goes back to the end. Writer makes marks curly by itself.
            async Task<string> Get(){Bring(h);try{System.Windows.Clipboard.Clear();}catch(Exception){}Ctrl(65);await Task.Delay(200);Ctrl(67);await Task.Delay(400);string t="";try{t=System.Windows.Clipboard.GetText();}catch(Exception e){Log("NOTE clipboard "+e.GetType().Name);}Ctrl(35);await Task.Delay(100);return t.Replace("\r\n","\n").Replace('’','\'');}
            await Set("");
            try{var f=System.Windows.Automation.AutomationElement.FocusedElement;Log($"NOTE Writer focus: {f?.Current.ControlType.ProgrammaticName} {f?.Current.ClassName} “{f?.Current.Name}”, ways {string.Join(", ",f?.GetSupportedPatterns().Select(p=>p.ProgrammaticName)??[])}");}catch(Exception e){Log("NOTE focus "+e.GetType().Name);}
            field=Desktop.DictationField.FindSoon(out var no,default);Log($"NOTE Writer: {(field==null?"no box "+no:"lines "+field.TakesLines+", tells "+(field.Before(5)==null?"nothing":"its text"))}");
            // What the program says about its focus after somebody asked for the first time, and in a second paragraph.
            async Task Tells(string when)=>Log($"NOTE {when}: "+await Task.Run(()=>{
                var said=new List<string>();
                try{var e=System.Windows.Automation.AutomationElement.FocusedElement;var up=System.Windows.Automation.TreeWalker.ControlViewWalker;
                    for(int i=0;e!=null && i<6;i++,e=up.GetParent(e)){var c=e.Current;said.Add($"{c.ControlType.ProgrammaticName[12..]} {c.LocalizedControlType} class “{c.ClassName}” name {c.Name.Length} window {c.NativeWindowHandle!=0} [{string.Join(",",e.GetSupportedPatterns().Select(x=>x.ProgrammaticName.Replace("PatternIdentifiers.Pattern","")))}]");}
                }catch(Exception e){said.Add(e.GetType().Name);}
                return string.Join(" < ",said);}));
            for(int i=0;i<4;i++){await Tells("focus "+i);await Task.Delay(500);}
            foreach(char c in "ONE")Tap((byte)c);Tap(13);foreach(char c in "TWO")Tap((byte)c);await Task.Delay(500);await Tells("second paragraph");
            await Box("Writer",h,Set,Get,true,false);Shot("writer",h);
            await Set("My own text.");await Task.Delay(150);string message=await Begin("Text him I'm coming.");await Task.Delay(500);string kept=await Get();
            Check(message=="NOT MINE" && kept.TrimEnd()=="My own text.","Writer: “text him” leaves the document alone",message+" ["+kept+"]");DropDictation();
            foreach(var p in Process.GetProcessesByName("soffice.bin").Concat(Process.GetProcessesByName("soffice")))try{p.Kill();}catch(Exception){}
        }
        // Copies of the boxes where people type most. Each box has the same kind of editor as the site.
        async Task Boxes(){
            foreach(var (browser,file) in new[]{("Chrome",@"C:\Program Files\Google\Chrome\Application\chrome.exe"),("Edge",@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe")}){
                if(!File.Exists(file)){skipped++;Log("SKIP "+browser);continue;}
                string dir=Path.GetFullPath("web-"+browser);Directory.CreateDirectory(dir);string url="file:///"+Path.GetFullPath(@"only-boxes\page.html").Replace('\\','/');
                using var web=Process.Start(new ProcessStartInfo(file,$"--user-data-dir=\"{dir}\" --no-first-run --no-default-browser-check --disable-sync --window-position=20,20 --window-size=940,660 --app=\"{url}\""){UseShellExecute=false});
                nint h=0;await Until(()=>(h=Desktop.TrialWindow("dictation-trial"))!=0,40000);await Task.Delay(4000);
                if(h==0 || !Bring(h)){skipped++;Log("SKIP "+browser+": no window in front");continue;}
                (string Text,int Sent) Page(){var title=new StringBuilder(8000);GetWindowText(h,title,8000);var m=Regex.Match(title.ToString(),@"dictation-trial \d+ (\d+) (\S*) end");return m.Success?(Encoding.UTF8.GetString(Convert.FromBase64String(m.Groups[2].Value.PadRight((m.Groups[2].Value.Length+3)/4*4,'='))),int.Parse(m.Groups[1].Value)):("title: "+title,-1);}
                foreach(var (box,empty,anna) in new[]{("Gmail copy",0x75,0x71),("WhatsApp copy",0x76,0x73),("Discord copy",0x77,0x79),("Google Docs copy",0x78,0x70)}){
                    bool docs=box.StartsWith("Google");
                    // Google Docs makes its marks curly by itself.
                    async Task<string> Get(){await Task.Delay(150);string t=Page().Text;return docs?t.Replace('’','\'').Replace("…","..."):t;}
                    async Task Set(string t){Bring(h);string was=Desktop.Name(h);if(t.Length>0 && t!="Dear Anna,")throw new ArgumentException(t);Tap((byte)(t==""?empty:anna));await Until(()=>Desktop.Name(h)!=was && Page().Text==t,5000);await Task.Delay(350);}
                    await Set("");field=Desktop.DictationField.FindSoon(out var no,default);
                    Log($"NOTE {browser} {box}: {(field==null?"no box "+no:"lines "+field.TakesLines+", draws "+field.Draws+", tells "+(field.Before(5)==null?"nothing":"its text"))}, says {Desktop.DictationField.AriaOfFocus()}");
                    await Box(browser+" "+box,h,Set,Get,field?.TakesLines==true);
                }
                Check(Page().Sent==0,browser+": nothing was sent",Page().Sent.ToString());Shot("boxes-"+browser.ToLowerInvariant(),h);
                try{web?.Kill(true);}catch(Exception){}
                foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))try{p.Kill();}catch(Exception){}
            }
        }
        try{
            if(Directory.Exists("only-boxes")){await Boxes();return;}
            if(Directory.Exists("only-writer")){await Writer();return;}
            // 1. Windows' own text boxes.
            var lines=new BlockingCollection<string>();nint window=0;
            if(!File.Exists("only-notepad"))using(var target=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--dictation-trial-target"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!){
                _=Task.Run(()=>{while(target.StandardOutput.ReadLine() is {} l){if(l.StartsWith("window "))window=nint.Parse(l[7..]);else lines.Add(l);}});
                await Until(()=>window!=0,20000);
                async Task<string> Ask(string word,string box,string text=""){
                    while(lines.TryTake(out _)){}
                    target.StandardInput.WriteLine(word+" "+box+(text==""?"":" "+Convert.ToBase64String(Encoding.UTF8.GetBytes(text))));target.StandardInput.Flush();
                    return await Task.Run(()=>lines.TryTake(out var l,5000)?l:"");
                }
                async Task<string> Get(string box)=>Encoding.UTF8.GetString(Convert.FromBase64String((await Ask("get",box)).Split(' ')[^1]));
                foreach(string box in new[]{"rich","plain","line"}){await Box(box=="rich"?"Rich box":box=="plain"?"Notes box":"One-line box",window,t=>Ask("set",box,t),()=>Get(box),box!="line");Log($"NOTE sent after {box}: {await Ask("sent","plain")}");}
                Check((await Ask("sent","plain")).EndsWith(" 0"),"Nothing was sent, though Enter would press Send");
                Shot("form",window);
                foreach(var (box,name,word) in new[]{("secret","password","password"),("code","card number","private")}){
                    await Ask("set",box,"");Bring(window);await Task.Delay(120);string said=await Begin();
                    Check(said.Contains(word) && writing==null && await Get(box)=="","A "+name+" box is left alone",said);
                }
                // It ends when the box changes, and the rest of the sentence goes nowhere.
                await Ask("set","secret","");await Ask("set","plain","");Bring(window);await Task.Delay(150);await Begin();await Say("Into the notes.");await Flush();
                await Ask("focus","secret");var talk=Say("My secret word is banana and more words follow here now.");await Task.Delay(1300);bool ended=writing==null;string caption=PillText.Text;await talk;await Task.Delay(300);
                Check(ended && await Get("secret")=="" && (await Get("plain")).Trim()=="Into the notes.","It stops when the cursor moves into a password box",caption);
                Check(!dropRest,"The rest of that sentence is not run as a request");
                await Ask("set","line","");await Ask("set","plain","");await Task.Delay(120);await Begin();await Say("Into the notes.");await Flush();await Ask("focus","line");await Task.Delay(1300);await Say("Not in here.");await Task.Delay(300);
                Check(writing==null && await Get("line")=="" && (await Get("plain")).Trim()=="Into the notes.","It stops when another box has the cursor",PillText.Text);dropRest=false;
                // A single message, then a correction of it.
                await Ask("set","plain","");await Task.Delay(120);string once=await Begin("Answer him that I'm coming at six.");await Flush();string message=await Get("plain");await Say("No, I meant at seven.");await Flush();string better=await Get("plain");
                Check(message=="I'm coming at six." && better=="I'm coming at seven.","Answer him that I'm coming at six, then: no, I meant at seven",once+" ["+message+"] ["+better+"]");DropDictation();
                // No box has the cursor at first.
                await Ask("set","plain","");var button=await Ask("set","plain","");
                await Task.Delay(100);
                // Send it hands over and types nothing.
                await Begin();await Say("See you there.");await Flush();int runs=matching;await Say("Send it.");await Task.Delay(700);
                Check((await Get("plain")).Trim()=="See you there." && writing==null && (await Ask("sent","plain")).EndsWith(" 0"),"“Send it” ends the dictation and nothing is sent by it",PillText.Text);
                StopTrialTurn();
                // Escape key and mic off.
                await Ask("set","plain","");Bring(window);await Task.Delay(120);await Begin();await Say("Before the stop.");await Flush();DropDictation();await Say("After the stop.",false);await Task.Delay(400);
                Check((await Get("plain")).Trim()=="Before the stop.","Cancel ends it at once",await Get("plain"));StopTrialTurn();
                // Whole sentences that are a stop, however long. Those about the microphone also turn it off.
                foreach(var (word,off) in new[]{("Stop stop stop.",false),("Stop it right now.",false),("Go to sleep.",true),("Stop listening.",true),("End conversation.",true)}){
                    await Ask("set","plain","");Bring(window);await Task.Delay(120);await Begin();await Say("Into the notes.");await Flush();await Say(word);await Task.Delay(700);string there=await Get("plain");
                    Check(there.Trim()=="Into the notes." && writing==null && (live==null)==off,"“"+word+"” ends it"+(off?" and turns the microphone off":""),"["+there+"] live "+(live!=null));
                    DropDictation();StopTrialTurn();mic=new();live=mic;
                }
                // Another window in front.
                await Ask("set","plain","");Bring(window);await Task.Delay(120);await Begin();await Say("In the notes.");await Flush();
                using(var pad=Process.Start(new ProcessStartInfo("notepad.exe"){UseShellExecute=true})){
                    nint h=0;await Until(()=>(h=Desktop.TrialWindow("Untitled"))!=0,15000);Bring(h);await Task.Delay(500);await Say("Not in Notepad.");await Task.Delay(700);
                    nint edit=FindWindowEx(h,0,"Edit",null);var b=new StringBuilder(500);if(edit!=0)ReadText(edit,13,500,b);
                    Check(writing==null && b.Length==0 && (await Get("plain")).Trim()=="In the notes.","It stops when another window comes in front",PillText.Text+" ["+b+"]");
                    foreach(var p in Process.GetProcessesByName("notepad"))try{p.Kill();}catch(Exception){}
                }
                dropRest=false;StopTrialTurn();
                target.StandardInput.Close();target.WaitForExit(3000);
            }
            // 2. Notepad.
            string note=Path.GetFullPath("trial note.txt");File.WriteAllText(note,"start");
            bool own=File.Exists("only-notepad"); // DictationTrial.ps1 has opened Windows' own Notepad.
            using(var pad=own?null:Process.Start(new ProcessStartInfo("notepad.exe",$"\"{note}\""){UseShellExecute=true})){
                nint h=0;await Until(()=>(h=Desktop.TrialWindow(own?"Untitled":"trial note"))!=0,15000);await Task.Delay(800);nint edit=h==0?0:FindWindowEx(h,0,"Edit",null);
                // Windows 11 has its own Notepad with another box in it.
                if(h!=0 && edit==0)EnumChildWindows(h,(c,_)=>{var k=new StringBuilder(80);GetClassName(c,k,80);if(k.ToString()=="RichEditD2DPT")edit=c;return edit==0;},0);
                Log("NOTE Notepad with the "+(h!=0 && FindWindowEx(h,0,"Edit",null)!=0?"classic":edit!=0?"new":"unknown")+" box");
                if(own)Check(KindOf(edit)=="RichEditD2DPT","This is Windows 11's own Notepad",KindOf(edit));
                if(edit==0){skipped++;Log("SKIP Notepad");}
                else{
                    Task Set(string t){SendPlain(edit,0xB1,0,-1);SendText(edit,0xC2,1,t.Replace("\n","\r\n"));SendPlain(edit,0xB1,t.Length+9,t.Length+9);return Task.CompletedTask;}
                    Task<string> Get(){var b=new StringBuilder(5000);ReadText(edit,13,5000,b);return Task.FromResult(b.ToString().Replace("\r\n","\n").Replace('\r','\n'));}
                    Bring(h);await Box("Notepad",h,Set,Get,true);
                    await Set("My own text.");Bring(h);await Task.Delay(150);string message=await Begin("Text him I'm coming.");await Task.Delay(500);string kept=await Get();
                    Check(message=="NOT MINE" && writing==null && kept.TrimEnd()=="My own text.","Notepad: “text him” leaves the document alone",message+" ["+kept+"]");DropDictation();
                    await Set("");await Begin();await Say("Hello from Notepad.");await Say("New line.");await Say("It works.");await Done();Shot("notepad",h);
                }
                foreach(var p in Process.GetProcessesByName("notepad"))try{p.Kill();}catch(Exception){}
            }
            // 3. Web pages: a text box, a chat box that sends with Enter, a single line in a form, and a password.
            if(!File.Exists("only-notepad"))foreach(var (browser,file) in new[]{("Chrome",@"C:\Program Files\Google\Chrome\Application\chrome.exe"),("Edge",@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),("Firefox",@"C:\Program Files\Mozilla Firefox\firefox.exe")}){
                if(!File.Exists(file)){skipped++;Log("SKIP "+browser+" is not on this computer");continue;}
                string dir=Path.GetFullPath("web-"+browser);Directory.CreateDirectory(dir);string page=Path.Combine(dir,"page.html");
                // The page tells its own text, piece by piece, in the window title.
                string script="""
                    let sent=0,box,n=0;const $=i=>document.getElementById(i);
                    const tell=()=>{const t=(box.value??box.innerText).replace(/\u00a0/g,' ').replace(/\n+$/,'');document.title='dictation-trial '+n+' '+sent+' '+btoa(unescape(encodeURIComponent(t))).slice(0,1500)+' end'};
                    const go=(id,t)=>{n++;box=$(id);if('value' in box){box.value=t;box.focus();box.setSelectionRange(t.length,t.length)}else{box.textContent=t;box.focus();const s=getSelection();s.selectAllChildren(box);s.collapseToEnd()}tell()};
                    addEventListener('input',tell);
                    addEventListener('keydown',e=>{const k={F6:['area',''],F7:['chat',''],F8:['line',''],F9:['pass',''],F2:['area','Dear Anna,'],F4:['chat','Dear Anna,'],F10:['line','Dear Anna,']}[e.key];if(k){e.preventDefault();go(k[0],k[1]);return}
                      if(e.target.id=='chat'&&e.key=='Enter'&&!e.shiftKey){e.preventDefault();sent++;box.textContent='';tell()}});
                    addEventListener('submit',e=>{e.preventDefault();sent++;tell()});addEventListener('load',()=>go('area',''));
                    """;
                File.WriteAllText(page,"<!doctype html><meta charset=utf-8><title>dictation-trial</title><body style='font:16px sans-serif'><form><textarea id=area aria-label='Message' style='width:90%;height:150px;font:16px sans-serif'></textarea><p><input id=line aria-label='Subject' style='width:90%;font:16px sans-serif'><p><input id=pass type=password aria-label='Word'><button>Send</button></form><div id=chat contenteditable=true role=textbox aria-multiline=true aria-label='Write a message' style='white-space:pre-wrap;border:1px solid;width:90%;height:120px'></div><script>"+script+"</script>");
                string url="file:///"+page.Replace('\\','/');
                if(browser=="Firefox")File.WriteAllLines(Path.Combine(dir,"user.js"),new[]{"termsofuse.bypassNotification","datareporting.policy.dataSubmissionPolicyBypassNotification"}.Select(p=>$"user_pref(\"{p}\", true);").Concat(new[]{"browser.aboutwelcome.enabled","browser.shell.checkDefaultBrowser","browser.preonboarding.enabled"}.Select(p=>$"user_pref(\"{p}\", false);")));
                string args=browser=="Firefox"?$"-no-remote -profile \"{dir}\" -width 900 -height 640 \"{url}\"":$"--user-data-dir=\"{dir}\" --no-first-run --no-default-browser-check --disable-sync --window-position=20,20 --window-size=900,640 --app=\"{url}\"";
                using var web=Process.Start(new ProcessStartInfo(file,args){UseShellExecute=false});
                nint h=0;await Until(()=>(h=Desktop.TrialWindow("dictation-trial"))!=0,40000);await Task.Delay(4000);
                if(h==0 || !Bring(h)){skipped++;Log("SKIP "+browser+": "+(h==0?"no window":"not in front"));}
                else{
                    (string Text,int Sent) Page(){var title=new StringBuilder(8000);GetWindowText(h,title,8000);var m=Regex.Match(title.ToString(),@"dictation-trial \d+ (\d+) (\S*) end");return m.Success?(Encoding.UTF8.GetString(Convert.FromBase64String(m.Groups[2].Value.PadRight((m.Groups[2].Value.Length+3)/4*4,'='))),int.Parse(m.Groups[1].Value)):("title: "+title,-1);}
                    if(browser=="Firefox"){
                        // Firefox describes its page only from the first question on. What had the cursor before that stays unknown.
                        string cold=await Begin();DropDictation();Log("NOTE Firefox, a box that had the cursor before the first question: "+cold);
                        await Task.Delay(1500);Tap(0x77);await Task.Delay(500);
                    }
                    foreach(var (box,empty,anna) in new[]{("text box",0x75,0x71),("chat box",0x76,0x73),("one-line box",0x77,0x79)}){
                        async Task Set(string t){Bring(h);string was=Desktop.Name(h);Tap((byte)(t==""?empty:anna));await Until(()=>Desktop.Name(h)!=was && Page().Text==t,5000);await Task.Delay(350);}
                        await Set("");try{var f=System.Windows.Automation.AutomationElement.FocusedElement;Log($"NOTE {browser} {box} focus: {f?.Current.ControlType.ProgrammaticName} {f?.Current.ClassName}");}catch(Exception e){Log("NOTE focus "+e.GetType().Name);}
                        Log($"NOTE {browser} {box} says: {Desktop.DictationField.AriaOfFocus()}");
                        bool lineable=box!="one-line box" && (field=Desktop.DictationField.FindSoon(out var no,default))?.TakesLines==true;
                        if(box!="one-line box" && browser=="Firefox")Log("NOTE Firefox "+box+(field==null?": no box":lineable?": several lines":": doesn't say that it holds several lines, so a new line becomes a space"));
                        else if(box!="one-line box")Check(lineable,browser+" "+box+": is known to hold several lines",field==null?"no box":"");
                        await Box(browser+" "+box,h,Set,async()=>{await Task.Delay(150);return Page().Text;},lineable);
                    }
                    // How fast this browser shows plain keys on this computer, without any of the code under test.
                    {
                        Tap(0x76);await Task.Delay(800);int keys=browser=="Firefox"?60:400;for(int i=0;i<keys;i++)Tap((byte)(65+i%26));var plain=Stopwatch.StartNew();
                        while(plain.ElapsedMilliseconds<60000 && Page().Text.Length<keys)await Task.Delay(100);
                        Log($"NOTE {browser} shows {keys} plain keys after {plain.ElapsedMilliseconds/1000.0:0.0} s, {Page().Text.Length} there");
                    }
                    Check(Page().Sent==0,browser+": nothing was sent",Page().Sent.ToString());
                    Bring(h);Tap(0x78);await Task.Delay(500);string said=await Begin();Check(said.Contains("password") && writing==null,browser+": a password box is left alone",said);DropDictation();
                    Tap(0x76);await Task.Delay(400);await Begin();await Say("Hello from the web.");await Say("New line.");await Say("Nothing was sent.");await Done();Shot(browser.ToLowerInvariant(),h);
                }
                try{web?.Kill(true);}catch(Exception){}
                foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(file)))try{p.Kill();}catch(Exception){}
            }
        }catch(Exception e){failed++;Log("FAIL trial · "+e);}
        finally{
            Log($"{passed} passed, {failed} failed, {skipped} skipped");Log(failed==0?"PASS dictation trial":"FAILED dictation trial");
            System.Windows.Application.Current.Shutdown(failed==0?0:1);
        }
        void StopTrialTurn(){EndTurn();ClearQueuedSpeech();heard="";dropRest=false;}
    }
}
public static partial class Desktop
{
    internal static nint TrialWindow(string title)=>Windows().FirstOrDefault(w=>Name(w).StartsWith(title,StringComparison.OrdinalIgnoreCase));
}
