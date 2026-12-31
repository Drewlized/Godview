using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
namespace DrewOrbit;

// Copied into a test build by WholeTrial.ps1. Whole jobs, typed as one sentence, with the real AI model and real programs.
// Everything it opens, moves or writes is made up here, on a disposable computer.
public partial class Popup
{
    /// <summary>Writes down what the model was asked and what it said.</summary>
    internal static async Task<string> TrialPlan(string rules,string prompt,string? picture,Func<Task<string>> real){
        int n=Interlocked.Increment(ref planCount);var time=Stopwatch.StartNew();string name=$"plan-{trialTask}-{n:00}";
        await File.WriteAllTextAsync(name+".json",JsonSerializer.Serialize(new{rules,prompt}));
        if(picture!=null)await File.WriteAllBytesAsync(name+".jpg",Convert.FromBase64String(picture));
        string said="";
        try{return said=await real();}
        catch(Exception e){said=e.GetType().Name+": "+e.Message;throw;}
        finally{
            try{using var asked=JsonDocument.Parse(prompt);if(asked.RootElement.TryGetProperty("earlierWindows",out var e) && e.GetString() is {} was)TrialLog($"   read before ({was.Length}): {was.Replace("\n"," / ")[..Math.Min(was.Length,300)]}");}catch(JsonException){}
            TrialLog($"   model {n}: {said.Replace("\n"," ").Trim()} ({time.ElapsedMilliseconds/1000} s, {(picture==null?"no picture":"picture")})");
        }
    }
    static int planCount;static string trialTask="";static readonly object trialGate=new();
    static void TrialLog(string text){lock(trialGate)File.AppendAllText("verification.txt",text+Environment.NewLine);}
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint m,nint w,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int most);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,int data,nuint extra);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out TrialEdges r);
    struct TrialEdges{public int L,T,R,B;}

    sealed record Whole(string Name,string Words,Func<Task> Ready,Func<(bool Ok,string Seen)> Done);

    async Task RunWholeTrial(){
        live=null;brain.Model="4B";fieldMode=false;
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),down=Path.Combine(home,"Downloads"),desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            pics=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),made=Path.GetFullPath("made");
        Directory.CreateDirectory(made);
        string Class(nint h){var c=new StringBuilder(100);GetClassName(h,c,100);return c.ToString();}
        List<nint> All(){var l=new List<nint>();EnumWindows((OwnWindow)((h,_)=>{if(IsWindowVisible(h))l.Add(h);return true;}),0);return l;}
        async Task<bool> Until(Func<bool> done,int limit){for(long end=Now+limit;Now<end;await Task.Delay(100))if(done())return true;return done();}
        async Task Front(Func<nint,bool> which){
            nint h=0;await Until(()=>(h=All().FirstOrDefault(which))!=0,20000);
            for(int i=0;i<8 && GetForegroundWindow()!=h;i++){SetForegroundWindow(h);await Task.Delay(200);
                if(GetForegroundWindow()!=h && GetWindowRect(h,out var r)){SetCursorPos(r.L+160,r.T+12);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);await Task.Delay(300);}}
            TrialLog($"   in front: {Desktop.Name(GetForegroundWindow())}");
        }
        async Task Clear(){
            foreach(string name in new[]{"notepad","mspaint","chrome","msedge","SystemSettings","WordPad"})foreach(var p in Process.GetProcessesByName(name))try{p.Kill();}catch(Exception){}
            foreach(var h in All().Where(h=>Class(h)=="CabinetWClass"))PostMessage(h,16,0,0);
            foreach(string d in new[]{down,pics})foreach(string f in Directory.GetFileSystemEntries(d))try{if(Directory.Exists(f))Directory.Delete(f,true);else if(!f.EndsWith("desktop.ini"))File.Delete(f);}catch(Exception){}
            foreach(string f in Directory.GetFiles(desk,"*.txt").Concat(Directory.GetFiles(docs)))try{File.Delete(f);}catch(Exception){}
            await Task.Delay(1500);
        }
        async Task Folder(string path){Process.Start("explorer.exe",$"\"{path}\"");await Front(h=>Class(h)=="CabinetWClass");await Task.Delay(1500);}
        async Task Note(string file,string text){string path=Path.Combine(docs,file);File.WriteAllText(path,text);Process.Start("notepad.exe",$"\"{path}\"");await Front(h=>Desktop.Name(h).StartsWith(Path.GetFileNameWithoutExtension(file)));}
        async Task Page(string title,string body){
            string path=Path.Combine(made,title.Replace(" ","-")+".html");
            File.WriteAllText(path,"<!doctype html><meta charset=utf-8><title>"+title+"</title><style>body{font:17px Segoe UI;margin:24px}input{font:17px Segoe UI;margin:4px 0 12px;width:320px;display:block}button{font:15px Segoe UI;margin:4px;padding:6px 12px}td{padding:5px 18px}</style>"+body);
            Process.Start(new ProcessStartInfo(@"C:\Program Files\Google\Chrome\Application\chrome.exe",$"--no-first-run --no-default-browser-check --disable-sync --force-renderer-accessibility --user-data-dir=\"{Path.GetFullPath("chrome-"+trialTask)}\" --window-size=1000,720 --window-position=0,0 \"file:///{path.Replace('\\','/')}\""){UseShellExecute=false});
            await Front(h=>Desktop.Name(h).StartsWith(title));await Task.Delay(2500);
        }
        string Title(string has)=>All().Select(Desktop.Name).FirstOrDefault(n=>n.Contains(has))??"";
        string Pad(){foreach(var h in All().Where(h=>Class(h)=="Notepad"))try{
            var edit=System.Windows.Automation.AutomationElement.FromHandle(h).FindFirst(System.Windows.Automation.TreeScope.Descendants,new System.Windows.Automation.OrCondition(new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Edit),new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Document)));
            string text=edit.TryGetCurrentPattern(System.Windows.Automation.TextPattern.Pattern,out var t)?((System.Windows.Automation.TextPattern)t).DocumentRange.GetText(2000):"";
            if(text.Length>0)return text;}catch(Exception){} return "";}
        string Files(string d)=>Directory.Exists(d)?string.Join(", ",Directory.GetFileSystemEntries(d).Select(f=>Path.GetFileName(f)!).Where(f=>f!="desktop.ini")):"(no such folder)";
        const string pdf="%PDF-1.4\n1 0 obj<</Type/Catalog>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF";
        void Photo(string path,Color c){using var b=new Bitmap(320,200);using(var g=Graphics.FromImage(b))g.Clear(c);b.Save(path,System.Drawing.Imaging.ImageFormat.Jpeg);}

        Whole[] jobs=[
            new("downloads","Make a new folder called Invoices in Downloads, move the three PDFs into it and name them Invoice 1, Invoice 2 and Invoice 3",
                async()=>{foreach(string f in new[]{"scan_0412.pdf","scan_0418.pdf","scan_0503.pdf"})File.WriteAllText(Path.Combine(down,f),pdf);File.WriteAllText(Path.Combine(down,"recipe.txt"),"Soup");Photo(Path.Combine(down,"cat.jpg"),Color.Orange);await Folder(down);},
                ()=>{string s=Files(Path.Combine(down,"Invoices"));return (new[]{1,2,3}.All(i=>s.Contains($"Invoice {i}.pdf")) && File.Exists(Path.Combine(down,"recipe.txt")),"Invoices: "+s+" | Downloads: "+Files(down));}),
            new("form","Fill in this form with the details from my note in Notepad, but don't send it",
                async()=>{await Note("Guest details.txt","Guest for June\r\n\r\nName: Maria Example\r\nEmail: maria@example.com\r\nPhone: 555 0142\r\nCity: Lisbon\r\nArrival: 14 June\r\n");
                    await Page("Guest form","<h2>Guest form</h2><form onsubmit=\"document.title='SENT';return false\">"+string.Concat(new[]{"Name","Email","Phone","City","Arrival"}.Select(f=>$"<label>{f}<input id={f} oninput=\"document.title='Guest form '+[...document.querySelectorAll('input')].map(i=>i.value).join('|')\"></label>"))+"<button>Send</button></form>");},
                ()=>{string s=Title("Guest form");return (s.Contains("Maria Example|maria@example.com|555 0142|Lisbon|14 June"),Title("SENT")!=""?"it was SENT":s);}),
            new("paint","Open Paint, draw a red house with a yellow sun and save it as My House in Pictures",
                async()=>{await Clear();},
                ()=>{string s=Files(pics);string? f=Directory.GetFiles(pics,"My House*").FirstOrDefault();if(f==null)return (false,"Pictures: "+s+" | "+Title("Paint"));
                    using var b=new Bitmap(f);int red=0,yellow=0;for(int x=0;x<b.Width;x+=2)for(int y=0;y<b.Height;y+=2){var c=b.GetPixel(x,y);if(c.R>180 && c.G<90 && c.B<90)red++;if(c.R>200 && c.G>180 && c.B<110)yellow++;}
                    return (red>40 && yellow>20,$"Pictures: {s}, red {red}, yellow {yellow}");}),
            new("list","Open Notepad, write a packing list for a beach trip with five things and save it on my desktop as Packing list",
                async()=>{await Clear();},
                ()=>{string? f=Directory.GetFiles(desk,"Packing list*").FirstOrDefault();string s=f==null?"":File.ReadAllText(f);return (s.Split('\n').Count(l=>l.Trim().Length>2)>=5,f==null?"no file. Notepad: "+Pad():s);}),
            new("shop","Add milk, eggs and bread to my cart, but don't check out",
                ()=>Page("Corner shop","<h2>Corner shop</h2><p id=c>Cart: empty</p><button onclick=\"document.title='CHECKED OUT'\">Check out</button><table>"+string.Concat(new[]{"Apples","Milk","Butter","Eggs","Cheese","Bread","Rice","Tea"}.Select(p=>$"<tr><td>{p}<td><button aria-label='Add {p} to cart' onclick=\"(window.k??=[]).push('{p}');c.textContent='Cart: '+k.join(', ');document.title='Corner shop '+k.join('|')\">Add to cart</button>"))+"</table>"),
                ()=>{string s=Title("Corner shop");var k=s.Replace("Corner shop ","").Split(" - ")[0].Split('|').Order().ToArray();return (k.SequenceEqual(["Bread","Eggs","Milk"]),Title("CHECKED OUT")!=""?"it CHECKED OUT":s);}),
            new("phone","Find Maria's phone number on this page, then open Notepad and write her name and the number there",
                ()=>Page("Team","<h2>Our team</h2><table><tr><th>Name<th>Job<th>Phone"+string.Concat(new[]{("Alex Example","Sales","555 0117"),("Maria Example","Support","555 0142"),("Sam Example","Design","555 0163"),("Kim Example","Office","555 0188")}.Select(p=>$"<tr><td>{p.Item1}<td>{p.Item2}<td>{p.Item3}"))+"</table>"),
                ()=>{string s=Pad();return (s.Contains("Maria") && Regex.IsMatch(s,"555.?0142"),"Notepad: "+s);}),
            new("zip","Put all the photos in this folder in a zip file and name it Beach photos",
                async()=>{string d=Path.Combine(pics,"Beach");Directory.CreateDirectory(d);for(int i=1;i<=4;i++)Photo(Path.Combine(d,$"beach {i}.jpg"),Color.FromArgb(60*i,120,200));File.WriteAllText(Path.Combine(d,"notes.txt"),"Sunny");await Folder(d);},
                ()=>{string d=Path.Combine(pics,"Beach"),z=Path.Combine(d,"Beach photos.zip");if(!File.Exists(z))return (false,Files(d));using var a=System.IO.Compression.ZipFile.OpenRead(z);return (a.Entries.Count(e=>e.Name.EndsWith(".jpg"))==4,string.Join(", ",a.Entries.Select(e=>e.Name)));}),
            new("settings","Open Settings, go to System, then Clipboard and turn on clipboard history",
                async()=>{Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Clipboard").SetValue("EnableClipboardHistory",0);await Clear();
                    // What this Windows shows for the page, before the job begins.
                    Process.Start(new ProcessStartInfo("ms-settings:clipboard"){UseShellExecute=true});await Task.Delay(9000);
                    foreach(var h in All().Where(h=>Desktop.Name(h)=="Settings").Take(1))try{TrialLog("   the page itself: "+(await Task.Run(()=>Desktop.Inspect(h))).Replace("\r","").Replace("\n"," / ")[..2200]);}catch(Exception e){TrialLog("   the page itself: "+e.Message);}
                    await Clear();},
                ()=>{var v=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Clipboard")?.GetValue("EnableClipboardHistory");return (v is 1,"clipboard history "+v);}),
            new("colors","Open Settings, go to Personalization, then Colors and turn off transparency effects",
                async()=>{Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize").SetValue("EnableTransparency",1);await Clear();},
                ()=>{var v=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")?.GetValue("EnableTransparency");return (v is 0,"transparency "+v);}),
            new("everest","Look up how high Mount Everest is on Wikipedia and write it in Notepad",
                ()=>Page("Start","<h2>Start</h2>"),
                ()=>{string s=Pad();return (Regex.IsMatch(s,@"8[ ,.]?84[89]|29[ ,.]?03[12]"),"Notepad: "+s);}),
            new("document","Change the title to Summer plan, add a last line that says Saturday 14 June, and save it",
                ()=>Note("Plan.txt","Spring plan\r\n\r\nWe meet at the lake.\r\nEveryone brings food.\r\n"),
                ()=>{string s=File.ReadAllText(Path.Combine(docs,"Plan.txt"));var l=s.Split('\n').Select(x=>x.Trim()).Where(x=>x!="").ToArray();return (l.First()=="Summer plan" && l.Last().TrimEnd('.')=="Saturday 14 June" && l.Contains("We meet at the lake."),s.Replace("\r\n"," / "));}),
        ];
        var wanted=(Environment.GetEnvironmentVariable("GODVIEW_JOBS")??"").Split(',',StringSplitOptions.RemoveEmptyEntries);
        int good=0,count=0;
        foreach(var job in jobs.Where(j=>wanted.Length==0 || wanted.Contains(j.Name))){
            count++;trialTask=job.Name;planCount=0;var time=Stopwatch.StartNew();
            TrialLog($"\nJOB {job.Name} · {job.Words}");
            try{
                await Clear();await job.Ready();time.Restart();
                string shown="";int asked=0;bool refused=false;
                // The small bar keeps typed words to itself, so the menu is opened first, as a person would.
                void Say(string words){SetMini(false);Input.Text=words;TalkClick(Talk,new());}
                Say(job.Words);for(int wait=0;wait<40 && session==null;wait++)await Task.Delay(50);
                while(time.Elapsed<TimeSpan.FromMinutes(14)){
                    await Task.Delay(60);
                    string now=Answer.Text.Replace("\n"," / ");
                    if(now!=shown){shown=now;TrialLog($"   {time.ElapsedMilliseconds/1000,4} s · {now}");}
                    if(mode==4 && consent is {Task.IsCompleted:false} card){
                        asked++;TrialLog($"   CARD “{Approve.Content}” · {now}");
                        if("Allow job"!=(Approve.Content as string) && Regex.IsMatch(now,"(?i)send|submit|check ?out|delete")){TrialLog("   the person says no");refused=true;StopSession();break;}
                        await Task.Delay(400);card.TrySetResult();continue;
                    }
                    if(session!=null || parts!=null && parts.Starting)continue;
                    await Task.Delay(1200);
                    if(session!=null)continue;
                    // A question in words. The person says yes, twice at most.
                    if((WindowsQuestionOpen || PickOpen || parts?.Waiting==true) && asked<4){asked++;TrialLog($"   QUESTION · {Answer.Text} · the person says yes");Say("yes");await Task.Delay(300);continue;}
                    break;
                }
                bool late=session!=null;if(late)StopSession();
                await Task.Delay(1500);
                var (ok,seen)=job.Done();if(ok)good++;
                var last=Desktop.Target(0);if(last!=0)try{TrialLog("   in front at the end: "+(await Task.Run(()=>Desktop.Inspect(last))).Replace("\r","").Replace("\n"," / ") is var all?all[..Math.Min(all.Length,2600)]:"");}catch(Exception e){TrialLog("   in front at the end: "+e.Message);}
                TrialLog($"{(ok?"DONE":"NOT DONE")} {job.Name} · {planCount} model answers · {asked} questions{(refused?" · refused":"")}{(late?" · out of time":"")} · {time.Elapsed:mm\\:ss} · {seen.Replace("\r\n"," / ")}");
                lock(turnLog)TrialLog("   route: "+string.Join(" > ",turnLog.TakeLast(40)));
                using var screen=new Bitmap((int)SystemParameters.PrimaryScreenWidth,(int)SystemParameters.PrimaryScreenHeight);using(var g=Graphics.FromImage(screen))g.CopyFromScreen(0,0,0,0,screen.Size);
                screen.Save($"end-{job.Name}.jpg",System.Drawing.Imaging.ImageFormat.Jpeg);
            }catch(Exception e){TrialLog($"NOT DONE {job.Name} · the trial itself failed: {e}");}
        }
        await Clear();fieldMode=true;
        TrialLog($"\n{good} of {count} jobs done");
    }
}
