using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using Forms=System.Windows.Forms;

// How many typed texts arrive exactly, for each way of sending them. Only for a disposable computer: it uses the
// real keyboard queue. All text is made up.
static class FastTyping {
    [StructLayout(LayoutKind.Explicit,Size=40)] struct Input {
        [FieldOffset(0)] public int Type; [FieldOffset(8)] public ushort Vk; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public int Flags;
    }
    [StructLayout(LayoutKind.Sequential)] struct Gui { public int Size,Flags; public nint Active,Focus,Capture,Menu,Move,Caret; public int L,T,R,B; }
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] inputs,int size);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref Gui gui);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder s,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern nint Put(nint h,uint m,nint undo,string text,uint how,uint wait,out nuint result);
    static Input K(int vk,int flags=0,int scan=0)=>new(){Type=1,Vk=(ushort)vk,Scan=(ushort)scan,Flags=flags};
    static void Send(params Input[] k){if(SendInput((uint)k.Length,k,40)!=k.Length)throw new Exception("SendInput refused, error "+Marshal.GetLastWin32Error());}
    static IEnumerable<Input> Keys(string s)=>s.SelectMany(c=>new[]{K(0,4,c),K(0,6,c)});
    static nint Focused(nint h){var g=new Gui{Size=Marshal.SizeOf<Gui>()};GetGUIThreadInfo(GetWindowThreadProcessId(h,out _),ref g);return g.Focus;}
    static string Class(nint h){var s=new StringBuilder(128);GetClassName(h,s,128);return s.ToString();}
    static string Text(){
        var e=AutomationElement.FocusedElement;
        string t=e.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?((ValuePattern)v).Current.Value:e.TryGetCurrentPattern(TextPattern.Pattern,out var p)?((TextPattern)p).DocumentRange.GetText(-1):throw new Exception("no readable text in "+e.Current.ControlType.ProgrammaticName);
        return t.TrimEnd('\r','\n');
    }
    static readonly string[] Words="please send the blue folder to seven green offices before Friday morning and keep all letters little butter coffee committee balloon 2026 (exact) Zürich, really!".Split(' ');
    static string Make(int length,int seed){var r=new Random(seed);var s=new StringBuilder();while(s.Length<length)s.Append(Words[r.Next(Words.Length)]).Append(' ');return s.ToString()[..(length-1)]+"x";}
    static void Clear(){Send(K(17),K(65),K(65,2),K(17,2));Thread.Sleep(60);Send(K(46,1),K(46,3));for(int i=0;i<40 && Text()!="";i++)Thread.Sleep(25);if(Text()!="")throw new Exception("box did not clear");}
    static string Read(string want){string last="";long still=Environment.TickCount64;for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<6000;Thread.Sleep(40)){string now=Text();if(now==want)return now;if(now!=last){last=now;still=Environment.TickCount64;}else if(Environment.TickCount64-still>1200)break;}return last;}
    static void Way(string name,nint h,string text){
        if(name=="at once"){Send(Keys(text).ToArray());return;}
        if(name=="message"){Put(Focused(h),0xC2,1,text,2,2000,out _);return;}
        if(name.StartsWith("pieces of ")){int n=int.Parse(name.Split(' ')[2].TrimEnd(','));for(int i=0;i<text.Length;i+=n){Send(Keys(text.Substring(i,Math.Min(n,text.Length-i))).ToArray());Thread.Sleep(15);}return;}
        int gap=int.Parse(name.Split(' ')[^2]);
        foreach(char c in text){Send(Keys(c.ToString()).ToArray());Thread.Sleep(gap);}
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what,uint a,nint b,uint c);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a,uint b,bool on);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(nint h);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out System.Drawing.Rectangle r);
    [DllImport("user32.dll")] static extern void mouse_event(int f,int x,int y,int d,nint e);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern nint GetConsoleWindow();
    static string Title(nint h){var s=new StringBuilder(200);GetWindowText(h,s,200);return s.ToString();}
    // This is a disposable computer, so the fixture may be clicked to bring it forward.
    static bool Front(nint h){
        SystemParametersInfo(0x2001,0,0,2);ShowWindow(GetConsoleWindow(),6);
        for(int i=0;i<4;i++){
            ShowWindow(h,9);SetForegroundWindow(h);Thread.Sleep(500);if(GetForegroundWindow()==h)return true;
            uint mine=GetCurrentThreadId(),other=GetWindowThreadProcessId(GetForegroundWindow(),out _);
            AttachThreadInput(mine,other,true);BringWindowToTop(h);SetForegroundWindow(h);AttachThreadInput(mine,other,false);Thread.Sleep(300);if(GetForegroundWindow()==h)return true;
            GetWindowRect(h,out var r);SetCursorPos((r.X+r.Width)/2,(r.Y+r.Height)/2);mouse_event(2,0,0,0,0);mouse_event(4,0,0,0,0);Thread.Sleep(500);if(GetForegroundWindow()==h)return true;
            Send(K(27),K(27,2));Thread.Sleep(200);
        }
        return false;
    }
    static void Target(string name,nint h,string[] ways,int runs){
        if(!Front(h)){var f=GetForegroundWindow();Console.WriteLine($"SKIP {name}: not in front, in front is {f} {Class(f)} \"{Title(f)}\"");return;}
        Console.WriteLine($"INFO {name}: box {Class(Focused(h))}");
        foreach(int length in new[]{40,200,800})foreach(var way in ways){
            if(way.EndsWith("ms") && length==800 && runs>3)runs=3;
            int exact=0,done=0;long ms=0;string sample="";
            for(int i=0;i<runs;i++){
                try{
                    Clear();string want=Make(length,i*31+length);var t=Stopwatch.StartNew();Way(way,h,want);string got=Read(want);ms+=t.ElapsedMilliseconds;done++;
                    if(got==want)exact++;else if(sample==""){int at=0;while(at<got.Length&&at<want.Length&&got[at]==want[at])at++;sample=$" first fault at {at}, arrived {got.Length} of {want.Length}: \"{want.Substring(at,Math.Min(18,want.Length-at))}\" became \"{got.Substring(at,Math.Min(18,got.Length-at))}\"";}
                }catch(Exception e){sample=" "+e.Message;}
            }
            Console.WriteLine($"RESULT {name} | {length} letters | {way} | exact {exact} of {done} | {(done>0?ms/done:0)} ms{sample}");
        }
    }
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern nint Ask(nint h,uint m,nint w,nint l,uint how,uint wait,out nuint result);
    static void Empty(nint h){
        for(int i=0;i<5;i++){Ask(Focused(h),0xB1,0,-1,2,2000,out _);Put(Focused(h),0xC2,1,"",2,2000,out _);for(int k=0;k<20;k++){if(Text()=="")return;Thread.Sleep(25);}}
        throw new Exception("box did not clear, it holds "+Text().Length+" letters");
    }
    static void Note(int length,string way,int runs){
        string note=Path.GetFullPath($"Typing {length} {way.Replace(",","")}.txt");File.WriteAllText(note,"");Process? p=null;nint h=0;
        try{
            p=Process.Start(new ProcessStartInfo("notepad.exe","\""+note+"\""){UseShellExecute=false});h=Wait(p,Path.GetFileNameWithoutExtension(note));if(h==0){Console.WriteLine($"SKIP {length} {way}: no window");return;}
            Thread.Sleep(1200);if(!Front(h)){Console.WriteLine($"SKIP {length} {way}: not in front");return;}
            string box=Class(Focused(h)),sample="";int exact=0,done=0;long ms=0;
            for(int i=0;i<runs;i++)try{
                Empty(h);string want=Make(length,i*31+length);var t=Stopwatch.StartNew();Way(way,h,want);ms+=t.ElapsedMilliseconds;string got=Read(want);done++;
                if(got==want)exact++;else if(sample==""){int at=0;while(at<got.Length&&at<want.Length&&got[at]==want[at])at++;sample=$" first fault at {at}, arrived {got.Length} of {want.Length}: \"{want.Substring(at,Math.Min(18,want.Length-at))}\" became \"{got.Substring(at,Math.Min(18,got.Length-at))}\"";}
            }catch(Exception e){sample+=" "+e.Message;}
            Console.WriteLine($"RESULT Notepad {box} | {length} letters | {way} | exact {exact} of {done} | sent in {(done>0?ms/done:0)} ms{sample}");
        }catch(Exception e){Console.WriteLine($"SKIP {length} {way}: {e.GetType().Name} {e.Message}");}
        finally{try{p?.Kill(true);}catch{}foreach(var q in Process.GetProcessesByName("notepad"))try{q.Kill();}catch{}Thread.Sleep(500);}
    }
    static nint Wait(Process? p,string title){
        for(var t=Stopwatch.StartNew();t.ElapsedMilliseconds<25000;Thread.Sleep(200))
            foreach(AutomationElement w in AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition)){
                try{if(w.Current.Name.Contains(title,StringComparison.OrdinalIgnoreCase) && w.Current.NativeWindowHandle!=0 && !w.Current.ClassName.StartsWith("Shell"))return w.Current.NativeWindowHandle;}catch{}
            }
        return 0;
    }
    [STAThread] static int Main(string[] a){
        Console.OutputEncoding=Encoding.UTF8;
        if(a.Length>0 && a[0]=="--forms"){var f=new Forms.Form{Text="Typing fixture forms",Width=700,Height=400};f.Controls.Add(new Forms.TextBox{Multiline=true,Dock=Forms.DockStyle.Fill,MaxLength=0});Forms.Application.Run(f);return 0;}
        if(a.Length>0 && a[0]=="--rich"){var f=new Forms.Form{Text="Typing fixture rich",Width=700,Height=400};f.Controls.Add(new Forms.RichTextBox{Dock=Forms.DockStyle.Fill});Forms.Application.Run(f);return 0;}
        if(a.Length>0 && a[0]=="--wpf"){var b=new System.Windows.Controls.TextBox{TextWrapping=System.Windows.TextWrapping.Wrap};var w=new System.Windows.Window{Title="Typing fixture wpf",Width=700,Height=400,Content=b};w.Loaded+=(_,_)=>b.Focus();new System.Windows.Application().Run(w);return 0;}
        if(a.Length>0 && a[0]=="--notepad"){
            foreach(var way in new[]{"message","at once","pieces of 5, 15 ms","pieces of 20, 15 ms","one letter, 15 ms","one letter, 30 ms"})foreach(int n in new[]{8,20,200,800})
                if(!(n==800 && way.StartsWith("one letter")))Note(n,way,n==800?5:n==200 && way.StartsWith("one letter")?5:10);
            Console.WriteLine("END notepad");return 0;
        }
        string page=Path.GetFullPath("typing.html");File.WriteAllText(page,"<!doctype html><meta charset=utf-8><title>Typing fixture web</title><textarea autofocus style='width:95vw;height:80vh'></textarea><script>setInterval(()=>document.querySelector('textarea').focus(),200)</script>");
        string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),px=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string? Find(params string[] c)=>c.FirstOrDefault(File.Exists);
        string note=Path.GetFullPath("Typing fixture notepad.txt");File.WriteAllText(note,"");
        var keyed=new[]{"at once","one letter, 5 ms","one letter, 15 ms"};
        void One(string name,string? exe,string args,string title,string[] ways){
            if(exe==null){Console.WriteLine($"SKIP {name}: not installed");return;}
            Process? p=null;
            try{p=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false});var h=Wait(p,title);if(h==0){Console.WriteLine($"SKIP {name}: no window");return;}Thread.Sleep(1500);Target(name,h,ways,10);}
            catch(Exception e){Console.WriteLine($"SKIP {name}: {e.GetType().Name} {e.Message}");}
            finally{try{p?.Kill(true);}catch{}Thread.Sleep(400);}
        }
        string me=Environment.ProcessPath!;
        One("Notepad","notepad.exe","\""+note+"\"","Typing fixture notepad",[..keyed,"message"]);
        One("Old text box",me,"--forms","Typing fixture forms",[..keyed,"message"]);
        One("Rich text box",me,"--rich","Typing fixture rich",[..keyed,"message"]);
        One("WPF",me,"--wpf","Typing fixture wpf",keyed);
        string web="--no-first-run --no-default-browser-check --force-renderer-accessibility --user-data-dir=\""+Path.GetFullPath("web-")+"{0}\" --app=\"file:///"+page.Replace('\\','/')+"\"";
        One("Edge",Find(px+@"\Microsoft\Edge\Application\msedge.exe",pf+@"\Microsoft\Edge\Application\msedge.exe"),web.Replace("{0}","e"),"Typing fixture web",keyed);
        One("Chrome",Find(pf+@"\Google\Chrome\Application\chrome.exe",px+@"\Google\Chrome\Application\chrome.exe"),web.Replace("{0}","c"),"Typing fixture web",keyed);
        string fire="-no-remote -profile \""+Directory.CreateDirectory("web-f").FullName+"\" \"file:///"+page.Replace('\\','/')+"\"";
        One("Firefox",Find(pf+@"\Mozilla Firefox\firefox.exe"),fire,"Typing fixture web",keyed);
        // Notepad once more while every processor is busy, as during a model answer.
        using(var stop=new CancellationTokenSource()){
            for(int i=0;i<Environment.ProcessorCount;i++)new Thread(()=>{while(!stop.IsCancellationRequested){}}){IsBackground=true}.Start();
            One("Notepad on a busy PC","notepad.exe","\""+note+"\"","Typing fixture notepad",[..keyed,"message"]);
            stop.Cancel();
        }
        Console.WriteLine("END fast typing");return 0;
    }
}
