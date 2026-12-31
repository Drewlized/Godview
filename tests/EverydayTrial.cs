using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

// Many ordinary lists of presses, one after the other, to find a wrong one. In windows of this test and on pages
// in Edge and Chrome, where the page or window itself notes every press that reaches it, and in real programs,
// where the state afterwards is read. ONLY for a disposable GitHub computer. Windows, controls and presses are real.
// The way through the program is the one of Popup.KnownPart, with its second check and without any question.
// Speech, the model and GODVIEW's own window are not in it.
internal static partial class EverydayTrial{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    static void Log(string text){Console.WriteLine(text);File.AppendAllText("verification.txt",text+"\n");}
    static nint[] Windows(string title)=>AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>()
        .Where(w=>{try{return w.Current.Name.Contains(title,StringComparison.OrdinalIgnoreCase);}catch(ElementNotAvailableException){return false;}}).Select(w=>(nint)w.Current.NativeWindowHandle).Where(h=>h!=0).ToArray();
    static void Front(nint h){for(int i=0;i<10 && GetForegroundWindow()!=h;i++){keybd_event(0x87,0,0,0);keybd_event(0x87,0,2,0);ShowWindow(h,5);SetForegroundWindow(h);Thread.Sleep(200);}Thread.Sleep(300);}
    // On somebody's own computer a hand on the mouse ends the trial before the next request. Nothing else is stopped by it.
    static readonly bool own=Environment.GetEnvironmentVariable("ORBIT_OWN_PC")=="1";
    internal static bool Someone;static System.Drawing.Point? parked;
    [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point p);
    static void Park(){
        if(own && parked is {} left && GetCursorPos(out var now) && now!=left && !Someone){Someone=true;Log("STOPPED: somebody uses this computer.");}
        if(Someone)throw new OperationCanceledException("somebody uses this computer");
        SetCursorPos(1000,20);if(GetCursorPos(out var at))parked=at;
    }
    sealed class Free:IDisposable{public void Dispose(){}}
    static readonly List<string> did=[];
    static Desktop.FastDesk Desk(nint h)=>Desktop.FastDesk.For(h,Desktop.Measure(),new(t=>{t.ThrowIfCancellationRequested();return Task.CompletedTask;},()=>{},_=>Task.FromResult<IDisposable>(new Free()),null,Did:(_,_,text)=>did.Add(text)))!;

    [STAThread]
    static int Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        if(args.Length==2 && args[0]=="--fixture"){Fixture(args[1]);return 0;}
        if(!(own && args.Contains("--own-pc")) && (!args.Contains("--disposable") || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")){Console.WriteLine("Only for a disposable GitHub computer, or with -OwnPc.");return 2;}
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        string part=Environment.GetEnvironmentVariable("ORBIT_PART")??"";
        if(part=="look"){Task.Run(Discover).GetAwaiter().GetResult();Log("PASS everyday");return 0;}
        bool ok=Task.Run(()=>Practice(part)).GetAwaiter().GetResult();
        Log(ok?"PASS everyday":"FAIL everyday");
        return ok?0:1;
    }
    static async Task Show(nint h,string when){
        try{
            var s=await Desk(h).Screen(default);
            Log($"  {when}: in front {GetForegroundWindow()==h}, title {Desktop.Name(h)}, {s?.Controls.Count} controls: "+string.Join(", ",s?.Controls.Take(90).Select(c=>c.Kind+" “"+(c.Name.Length>50?c.Name[..50]:c.Name)+"”")??[]));
        }catch(Exception e){Log("  "+when+": "+e.GetType().Name+" "+e.Message);}
    }
    static async Task Say(nint h,string request){
        did.Clear();Front(h);
        try{
            var time=Stopwatch.StartNew();
            var desk=Desk(h);var loop=new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System,desk);
            using var limit=new CancellationTokenSource(40_000);
            var planner=new FastPlanner(desk.Screen,null,Desktop.LastingEffect,TimeProvider.System,true);
            var r=await FastTask.Run(request,planner,loop,new(),limit.Token);
            Log($"  “{request}”: {r.Why} {planner.No} {r.Done} done, {time.ElapsedMilliseconds} ms, {string.Join("; ",did)}. {loop.Tried} {desk.Trouble}");
        }catch(Exception e){Log($"  “{request}”: {e.GetType().Name} {e.Message}");}
        await Task.Delay(700);
        if(did.Count==0)What(h,System.Text.RegularExpressions.Regex.Match(request,"^click ([^,]+)").Groups[1].Value);
    }
    // What is at the place of a control that could not be used, and what the control says about itself.
    static void What(nint h,string name){
        try{
            foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase)).Cast<AutomationElement>().Take(3)){
                var c=a.Current;var r=c.BoundingRectangle;
                Log($"    {c.ControlType.ProgrammaticName} “{c.Name}” {r}, off screen {c.IsOffscreen}, on {c.IsEnabled}, {c.FrameworkId} {c.ClassName}, can: "+string.Join(" ",a.GetSupportedPatterns().Select(p=>p.ProgrammaticName.Replace("PatternIdentifiers.Pattern",""))));
                if(r.IsEmpty)continue;
                var walker=TreeWalker.RawViewWalker;var there=AutomationElement.FromPoint(new(r.Left+r.Width/2,r.Top+r.Height/2));
                for(int i=0;i<6 && there!=null;i++,there=walker.GetParent(there))Log($"      there: {there.Current.ControlType.ProgrammaticName} “{there.Current.Name}” {there.Current.BoundingRectangle} {there.Current.ClassName}, the same {there.Equals(a)}");
            }
        }catch(Exception e){Log("    "+e.GetType().Name+" "+e.Message);}
    }
    static async Task Discover(){
        string songs=Directory.CreateDirectory("Practice folder").FullName;
        foreach(string n in new[]{"Jazz","Holiday","Recipes","Garden"}){Directory.CreateDirectory(Path.Combine(songs,n));File.WriteAllText(Path.Combine(songs,n,"notes about "+n.ToLowerInvariant()+".txt"),"made up");}
        for(int i=0;i<40;i++)File.WriteAllText(Path.Combine(songs,$"letter {i}.txt"),"made up");
        string text=Path.GetFullPath("made-up.txt");File.WriteAllText(text,"");
        string Profile(string b)=>"--no-first-run --no-default-browser-check --force-renderer-accessibility --user-data-dir=\""+Path.GetFullPath("profile-"+b)+"\" ";
        foreach(var (name,file,arguments,title,requests) in new (string,string,string,string,string[])[]{
            ("Explorer","explorer.exe","\""+songs+"\"","Practice folder",["click View, then click List","click View, then click Details","click Sort, then click Name"]),
            ("Settings","ms-settings:about","","Settings",["click Bluetooth & devices, then click Personalization, then click Accounts","click System, then click Display","click Time & language, then click Typing"]),
            ("Chrome settings","chrome.exe",Profile("chrome")+"--new-window about:blank","about:blank",["click Privacy and security, then click Appearance, then click Languages"]),
            ("Edge settings","msedge.exe",Profile("edge")+"--new-window about:blank","about:blank",["click Appearance, then click Downloads","click Languages, then click Accessibility"]),
            ("Firefox","C:\\Program Files\\Mozilla Firefox\\firefox.exe","-no-remote -profile \""+Directory.CreateDirectory("profile-firefox").FullName+"\" about:preferences","Settings",["click Home, then click Search, then click General"]),
            ("7-Zip","C:\\Program Files\\7-Zip\\7zFM.exe","\""+songs+"\"","Practice folder",["click View, then click Large Icons","click View, then click Details"]),
            ("Character Map","charmap.exe","","Character Map",[]),
            ("Paint","mspaint.exe","","Paint",["click View, then click Rulers","click Home, then click View"]),
            ("Notepad","notepad.exe","\""+text+"\"","made-up",["click View, then click Status Bar","click Edit, then click Go To","click Format, then click Word Wrap"]),
            ("Magnifier or Task Scheduler","control.exe","","Control Panel",["click Hardware and Sound, then click Appearance and Personalization"]),
            ("WordPad","write.exe","","WordPad",[])}){
            Log("--- "+name);
            Process? started=null;nint h=0;
            try{
                var old=Windows(title);
                started=Process.Start(new ProcessStartInfo(file,arguments){UseShellExecute=true});
                for(int i=0;i<150 && h==0;i++){Thread.Sleep(100);h=Windows(title).Except(old).FirstOrDefault();}
                if(h==0){Log("  no window called "+title+". There are: "+string.Join(", ",Windows("").Select(Desktop.Name)));continue;}
                Thread.Sleep(3000);Front(h);
                if(name.EndsWith("e settings",StringComparison.Ordinal)){System.Windows.Forms.SendKeys.SendWait("^l");Thread.Sleep(300);System.Windows.Forms.SendKeys.SendWait((name[0]=='C'?"chrome":"edge")+"://settings/appearance{ENTER}");Thread.Sleep(3500);}
                await Show(h,"at first");
                foreach(string q in requests){keybd_event(27,0,0,0);keybd_event(27,0,2,0);Thread.Sleep(300);await Say(h,q);await Show(h,"after");}
            }catch(Exception e){Log("  "+e.GetType().Name+" "+e.Message);}
            finally{
                if(h!=0){keybd_event(27,0,0,0);keybd_event(27,0,2,0);PostMessage(h,0x10,0,0);Thread.Sleep(700);}
                try{if(name!="Explorer" && started is {HasExited:false})started.Kill(true);}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            }
        }
    }
}
