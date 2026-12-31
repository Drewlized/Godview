using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
namespace DrewOrbit;

// Types made-up texts through GODVIEW's own two ways, "type …" and a planned "type" step, and reads the box again.
// Only for a disposable computer. TypeText.ps1 builds it.
static class TypeText
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a,uint b,bool on);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(nint h);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Sides r);
    [DllImport("user32.dll")] static extern void mouse_event(int f,int x,int y,int d,nint e);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nint extra);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what,uint a,nint b,uint c);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(nint h,Each each,nint x);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint x);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageW")] static extern nint SendText(nint h,uint m,nint a,string text);
    [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern nint Send(nint h,uint m,nint a,nint b);
    delegate bool Each(nint h,nint x);
    struct Sides{public int L,T,R,B;}
    internal static bool Keys; // What GODVIEW did before: always keys.
    static int passed,failed,disturbed;
    static void Log(string s){Console.WriteLine(s);File.AppendAllText("verification.txt",s+Environment.NewLine);}
    static void Check(bool ok,string name){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+name);}
    static string Class(nint h){var s=new StringBuilder(128);GetClassName(h,s,128);return s.ToString();}
    static string Title(nint h){var s=new StringBuilder(300);GetWindowText(h,s,300);return s.ToString();}
    static nint Window(Func<nint,bool> test,int ms=30000){
        nint found=0;
        for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<ms && found==0;Thread.Sleep(200))EnumWindows((h,_)=>{if(IsWindowVisible(h) && test(h))found=h;return found==0;},0);
        return found;
    }
    // Sees whether another window comes in front during one text, also for a moment.
    static volatile nint watched;static volatile string other="";
    static void Watch(){while(true){nint h=watched,now=GetForegroundWindow();if(h!=0 && now!=h && other=="")other=now==0?"nothing":Class(now)+" “"+Title(now)+"”";Thread.Sleep(2);}}
    static uint Owner(nint h){GetWindowThreadProcessId(h,out uint pid);return pid;}
    static bool Front(nint h){
        SystemParametersInfo(0x2001,0,0,0);
        for(int i=0;i<6;i++){
            if(GetForegroundWindow()==h)return true;
            if(Class(GetForegroundWindow())=="Windows.UI.Core.CoreWindow"){Tap(27);Thread.Sleep(400);}
            // A window that opened by itself is only made small, never closed.
            else if(i>0)ShowWindow(GetForegroundWindow(),6);
            // The first-use page of a new computer covers the whole screen. An empty desktop doesn't have it.
            if(i==2 && Class(GetForegroundWindow())=="Windows.UI.Core.CoreWindow"){ShowWindow(GetForegroundWindow(),0);dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;shell.MinimizeAll();Thread.Sleep(1000);Log("NOTE a page covered the screen, now in front is "+Class(GetForegroundWindow()));}
            ShowWindow(h,9);SetForegroundWindow(h);Thread.Sleep(300);if(GetForegroundWindow()==h)return true;
            uint mine=GetCurrentThreadId(),other=GetWindowThreadProcessId(GetForegroundWindow(),out _);
            AttachThreadInput(mine,other,true);BringWindowToTop(h);SetForegroundWindow(h);AttachThreadInput(mine,other,false);Thread.Sleep(300);if(GetForegroundWindow()==h)return true;
            GetWindowRect(h,out var r);SetCursorPos((r.L+r.R)/2,(r.T+r.B)/2);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);Thread.Sleep(400);
        }
        Log("NOTE in front is "+Class(GetForegroundWindow())+" “"+Title(GetForegroundWindow())+"”");
        return false;
    }
    static string Read(string want){
        string now="";
        for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<(want.Length>400?20000:5000);Thread.Sleep(50)){
            try{
                var e=AutomationElement.FocusedElement;
                now=(e.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?((ValuePattern)v).Current.Value:e.TryGetCurrentPattern(TextPattern.Pattern,out var p)?((TextPattern)p).DocumentRange.GetText(-1):"").TrimEnd('\r','\n');
            }catch(Exception x)when(x is ElementNotAvailableException or COMException or InvalidOperationException){}
            if(now==want)break;
        }
        return now;
    }
    static void Tap(byte key,byte with=0){if(with!=0)keybd_event(with,0,0,0);keybd_event(key,0,0,0);keybd_event(key,0,2,0);if(with!=0)keybd_event(with,0,2,0);}
    static void Set(nint edit,string text){
        if(edit!=0){Send(edit,0xB1,0,-1);SendText(edit,0xC2,1,text);}
        else{Tap(65,17);Thread.Sleep(80);Tap(46);Thread.Sleep(80);}
        Read(text);
    }
    static readonly string[] Words="please send the blue folder to seven green offices before Friday morning and keep all letters little butter coffee committee balloon 2026 (exact) Zürich, really!".Split(' ');
    static string Make(int length,int seed){var r=new Random(seed);var s=new StringBuilder();while(s.Length<length)s.Append(Words[r.Next(Words.Length)]).Append(' ');return s.ToString()[..(length-1)]+".";}
    static void Box(string name,nint h,nint edit,bool before){
        if(!Front(h)){Check(false,name+": comes to the front");return;}
        foreach(string way in new[]{"spoken text","planned step"})
            foreach(int length in new[]{8,40,200,790}){
                int right=0,tries=length>200?3:5;long worst=0;string odd="";
                for(int i=0;i<tries;i++){
                    string want=Make(length,length*10+i);bool ready=false;
                    try{
                        Set(edit,"");Front(h);if(way=="planned step")Desktop.Inspect(h);
                        other="";watched=h;ready=true;
                        var time=Stopwatch.StartNew();
                        if(way=="spoken text"){if(!Desktop.InsertFocused(h,want,default))throw new Exception("refused");}
                        else Desktop.Execute(h,"type",want,0,0);
                        worst=Math.Max(worst,time.ElapsedMilliseconds);
                        string got=Read(want);
                        // Another program came in front. That says nothing about typing.
                        if(got!=want && other!="" && disturbed++<15){Log("NOTE again, in front came "+other);i--;continue;}
                        if(got==want)right++;else odd=got;
                    }catch(Exception e) when((e is InputTakeoverException or InvalidOperationException) && ready && other!="" && disturbed++<15){
                        // GODVIEW rightly stops when another window comes in front.
                        Log("NOTE stopped, in front came "+other+": "+e.Message);i--;
                    }catch(Exception e){odd=e.GetType().Name+": "+e.Message;}
                }
                string line=$"{name}, {way}, {length} letters: {right} of {tries} exact, at most {worst} ms"+(odd==""?"":" ["+(odd.Length>60?odd[..60]+"…":odd)+"]");
                if(before)Log("BEFORE "+line);else Check(right==tries,line);
            }
    }
    [STAThread] static void Main(){
        try{
            new Thread(Watch){IsBackground=true}.Start();
            // TypeText.ps1 has opened an empty Notepad.
            nint h=Window(w=>Class(w)=="Notepad"),edit=0;Thread.Sleep(2500);
            if(h!=0){EnumChildWindows(h,(c,_)=>{if(Class(c)=="RichEditD2DPT" && IsWindowVisible(c))edit=c;return edit==0;},0);if(edit==0)EnumChildWindows(h,(c,_)=>{if(Class(c)=="Edit")edit=c;return edit==0;},0);}
            Log("NOTE Notepad's box: "+(edit==0?"none":Class(edit))+""+(h==0?"":", program "+Process.GetProcessById((int)Owner(h)).MainModule?.FileName));
            if(edit==0)Check(false,"Notepad opens");
            else{
                Front(h);Set(edit,"");Send(edit,7,0,0);
                Keys=true;Box("Notepad",h,edit,true);Keys=false;Box("Notepad",h,edit,false);
                // The cursor stands in the middle of a text. A planned step also replaces what is selected.
                Set(edit,"one three");Send(edit,0xB1,4,4);Desktop.InsertFocused(h,"two ",default);Check(Read("one two three")=="one two three","Notepad: into the middle of a text");
                Send(edit,0xB1,4,7);bool refused=!Desktop.InsertFocused(h,"gone",default);Check(refused && Read("one two three")=="one two three","Notepad: selected text is not typed over by dictation");
                Desktop.Inspect(h);Desktop.Execute(h,"type","2",0,0);Check(Read("one 2 three")=="one 2 three","Notepad: a planned step replaces the selected text");
                Tap(90,17);Check(Read("one two three")=="one two three","Notepad: Ctrl+Z takes it back");
                Send(edit,0xCF,1,0);string kept=Read("");bool written=false;try{written=Desktop.InsertFocused(h,"no",default);}catch(InvalidOperationException){}
                Check(!written && Read(kept)==kept,"Notepad: a box that is only for reading stays as it is");Send(edit,0xCF,0,0);
                Set(edit,"");
            }
        }catch(Exception e){Check(false,"trial · "+e);}
        // Other programs still get keys.
        Browser("Edge",@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe");
        Log($"{passed} passed, {failed} failed");Log(failed==0?"PASS type text":"FAILED type text");Environment.Exit(failed==0?0:1);
    }
    static void Browser(string name,string file){
        if(!File.Exists(file)){Log("NOTE no "+name);return;}
        try{
            string dir=Path.GetFullPath("web");Directory.CreateDirectory(dir);string page=Path.Combine(dir,"page.html");
            File.WriteAllText(page,"<!doctype html><meta charset=utf-8><title>Typing page</title><textarea autofocus aria-label=Message style='width:95%;height:300px'></textarea>");
            using var web=Process.Start(new ProcessStartInfo(file,$"--user-data-dir=\"{dir}\" --no-first-run --no-default-browser-check --disable-sync --window-size=800,500 --app=\"file:///{page.Replace('\\','/')}\""){UseShellExecute=false});
            nint h=Window(w=>Title(w).StartsWith("Typing page"),40000);Thread.Sleep(3000);
            if(h==0)Check(false,name+" opens");else Box(name+" text box",h,0,false);
            web!.Kill(true);
        }catch(Exception e){Check(false,name+" · "+e.Message);}
    }
}
