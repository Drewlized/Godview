using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using Microsoft.Win32;
using F=System.Windows.Forms;
namespace DrewOrbit;

// Copied into a test build by EverydayTrial.ps1. Gives the real GODVIEW window everyday Windows requests on a throwaway
// computer with three displays, and writes down what is different on the computer afterwards. A person judges the record.
internal static class EverydayTrial
{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int t,uint how);
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nint extra);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int a,out int v,int n);
    delegate bool Each(nint h,nint extra);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint extra);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder text,int size);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Mode{
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;public ushort Spec,Driver,Size,Extra;public uint Fields;
        public int X,Y;public uint Orientation,Fixed;public short Color,Duplex,YRes,TT,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Form;public ushort Log;public uint Bits;public int W,H;public uint Flags,Hz,a,b,c,d,e,f,g,h;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Device{public int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Text;public uint State;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string? n,uint i,ref Device d,uint f);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettingsExW(string n,int i,ref Mode m,uint f);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string? n,ref Mode m,nint h,uint f,nint p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="ChangeDisplaySettingsExW")] static extern int Apply(string? n,nint m,nint h,uint f,nint p);

    static readonly object gate=new();
    internal static void Log(string text){text=text.Replace("\r"," ").Replace("\n"," / ");lock(gate)File.AppendAllText("verification.txt",text+Environment.NewLine);}
    internal static string Cut(string s,int n)=>s.Length>n?s[..n]+"…":s;

    [STAThread]
    static void Main(){
        try{
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
            Popup.StartEveryday();
        }catch(Exception e){Log("FAIL harness "+e);}
        Log("END everyday windows");
    }

    // ---- three displays in a row, the main one in the middle ----------------------------------------------------
    static List<Device> Devices(){var all=new List<Device>();var d=new Device{Size=Marshal.SizeOf<Device>()};for(uint i=0;EnumDisplayDevicesW(null,i,ref d,0);i++){all.Add(d);d=new Device{Size=Marshal.SizeOf<Device>()};}return all;}
    static bool Has(string n){var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>()};for(int i=0;EnumDisplaySettingsExW(n,i,ref m,0);i++)if(m.W==1920 && m.H==1080)return true;return false;}
    static string layout="";
    static string Layout()=>string.Join(" ",F.Screen.AllScreens.OrderBy(s=>s.Bounds.X).Select(s=>$"{s.Bounds.Width}x{s.Bounds.Height}@{s.Bounds.X},{s.Bounds.Y}{(s.Primary?"*":"")}"));
    internal static void Arrange(){
        var three=Devices().Where(d=>(d.State&8)==0 && Has(d.Name)).Select(d=>d.Name).Take(3).ToArray();
        int[] at=[0,-1920,1920];
        for(int i=0;i<three.Length;i++){
            var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>(),Fields=0x20|0x80|0x80000|0x100000,X=at[i],W=1920,H=1080};
            ChangeDisplaySettingsExW(three[i],ref m,0,i==0?0x10000011u:0x10000001u,0);
        }
        foreach(var d in Devices().Where(d=>(d.State&8)==0 && !three.Contains(d.Name))){var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>(),Fields=0x20|0x80000|0x100000};ChangeDisplaySettingsExW(d.Name,ref m,0,0x10000001,0);}
        int said=Apply(null,0,0,0,0);System.Threading.Thread.Sleep(4000);layout=Layout();Log($"displays: {layout} (Windows says {said})");
    }

    // ---- what the computer looks like ---------------------------------------------------------------------------
    internal static string Title(nint h){var t=new StringBuilder(260);GetWindowText(h,t,260);return t.ToString();}
    internal static string ProcessOf(nint h){GetWindowThreadProcessId(h,out uint pid);try{using var p=Process.GetProcessById((int)pid);return p.ProcessName.ToLowerInvariant();}catch{return "";}}
    static readonly string[] own=["godview","pwsh","powershell","iddsampleapp","textinputhost","hosted-compute-agent","runner.worker","runner.listener"];
    internal static nint[] Open()=>All().ToArray();
    // What was open or running before the test belongs to the hosted computer. Closing it would end the whole run.
    static readonly HashSet<uint> theirs=[];static readonly HashSet<nint> old=[];
    internal static void LeaveAlone(){
        foreach(var p in Process.GetProcesses())using(p)if(p.ProcessName.ToLowerInvariant()!="explorer")theirs.Add((uint)p.Id);
        EnumWindows((h,_)=>{old.Add(h);return true;},0);
        Log("open before the test: "+string.Join(", ",old.Where(h=>IsWindowVisible(h) && Title(h)!="").Select(h=>ProcessOf(h)+" “"+Cut(Title(h),40)+"”")));
    }
    static bool Theirs(nint h){GetWindowThreadProcessId(h,out uint pid);return old.Contains(h) || theirs.Contains(pid);}
    static List<nint> All(){
        var all=new List<nint>();
        EnumWindows((h,_)=>{
            if(!IsWindowVisible(h) || Title(h)=="" || Title(h)=="Program Manager" || Theirs(h) || own.Contains(ProcessOf(h)))return true;
            if(DwmGetWindowAttribute(h,14,out int hidden,4)==0 && hidden!=0)return true;
            GetWindowRect(h,out var r);if(r.R-r.L>40 || IsIconic(h))all.Add(h);return true;},0);
        return all;
    }
    static string Where(nint h){
        if(IsIconic(h))return "minimized";
        GetWindowRect(h,out var r);var at=System.Drawing.Rectangle.FromLTRB(r.L,r.T,r.R,r.B);var s=F.Screen.FromRectangle(at);
        string screen=s.Bounds.X<0?"LEFT":s.Bounds.X>0?"RIGHT":"MAIN";
        var w=s.WorkingArea;bool Near(int a,int b)=>Math.Abs(a-b)<=12;
        string shape=IsZoomed(h)?"maximized":at==s.Bounds?"full screen":Near(at.Width,w.Width/2) && Near(at.Height,w.Height)?at.X<w.X+w.Width/4?"left half":"right half":$"{at.Width}x{at.Height} at {at.X-s.Bounds.X},{at.Y-s.Bounds.Y}";
        return screen+" "+shape;
    }
    static readonly string[] Keys=[@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",@"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent",
        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",@"Software\Microsoft\Windows\CurrentVersion\Search",@"Software\Microsoft\Windows\CurrentVersion\PushNotifications",@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings",
        @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy",@"Software\Microsoft\Windows\DWM",@"Software\Microsoft\Clipboard",@"Software\Microsoft\ScreenMagnifier",@"Software\Microsoft\ColorFiltering",@"Software\Microsoft\Accessibility",
        @"Software\Microsoft\Windows NT\CurrentVersion\Windows",@"Control Panel\Desktop",@"Control Panel\Cursors",@"Control Panel\Mouse",@"Control Panel\Keyboard",@"Control Panel\Sound",@"Control Panel\Accessibility\StickyKeys",@"Control Panel\International",@"Keyboard Layout\Preload"];
    static Dictionary<string,object> Values(){
        var all=new Dictionary<string,object>();
        foreach(string k in Keys){using var key=Registry.CurrentUser.OpenSubKey(k);if(key!=null)foreach(string n in key.GetValueNames())if(key.GetValue(n) is {} v)all[k+"|"+n]=v;}
        return all;
    }
    static string Text(object v)=>v is byte[] b?BitConverter.ToString(b,0,Math.Min(b.Length,24)):v is string[] s?string.Join(",",s):v.ToString()??"";
    static string Outside(){
        string power=Said("powercfg","/getactivescheme");
        return $"power={Regex.Match(power,@"\((.+)\)").Groups[1].Value}";
    }
    internal static string Said(string file,string args){
        try{using var p=Process.Start(new ProcessStartInfo(file,args){RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true})!;string s=p.StandardOutput.ReadToEnd();p.WaitForExit(5000);return s;}catch(Exception e){return e.GetType().Name;}
    }
    static string[] Files()=>new[]{"Pictures","Desktop","Documents","Videos","Downloads"}.Select(f=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),f)).Where(Directory.Exists).SelectMany(f=>Directory.EnumerateFileSystemEntries(f,"*",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System})).ToArray();
    internal sealed record State(Dictionary<nint,(string Name,string At)> Windows,nint Front,Dictionary<string,object> Values,string Layout,string Outside,string[] Files);
    internal static State See()=>new(All().ToDictionary(h=>h,h=>(ProcessOf(h)+" “"+Cut(Title(h),50)+"”",Where(h))),GetForegroundWindow(),Values(),Layout(),Outside(),Files());
    internal static string[] Changes(State a,State b){
        var said=new List<string>();
        foreach(var (h,w) in b.Windows)if(!a.Windows.TryGetValue(h,out var was))said.Add("opened "+w.Name+" "+w.At);else if(was!=w)said.Add(was.Name+" "+was.At+" → "+(was.Name==w.Name?"":w.Name+" ")+w.At);
        foreach(var (h,w) in a.Windows)if(!b.Windows.ContainsKey(h))said.Add("closed "+w.Name);
        if(a.Front!=b.Front)said.Add("in front "+ProcessOf(b.Front)+" “"+Cut(Title(b.Front),50)+"”");
        if(a.Layout!=b.Layout)said.Add("displays "+b.Layout);
        if(a.Outside!=b.Outside)said.Add(b.Outside);
        foreach(var k in a.Values.Keys.Union(b.Values.Keys)){
            string was=a.Values.TryGetValue(k,out var x)?Text(x):"-",now=b.Values.TryGetValue(k,out var y)?Text(y):"-";
            if(was!=now && !k.Contains("UserPreferencesMask"))said.Add($"{k[(k.LastIndexOf('\\')+1)..]}: {Cut(was,40)} → {Cut(now,40)}");
        }
        foreach(string f in b.Files.Except(a.Files).Take(6))said.Add("new file "+Path.GetFileName(f));
        foreach(string f in a.Files.Except(b.Files).Take(6))said.Add("file gone "+Path.GetFileName(f));
        return said.ToArray();
    }
    static T? Quick<T>(Func<T> read,int limit){var work=Task.Run(()=>{try{return read();}catch(Exception){return default;}});return work.Wait(limit)?work.Result:default;}
    /// <summary>What a person could read in the window in front, for Settings pages and questions of Windows.</summary>
    internal static string Page()=>Quick(()=>{
        var h=GetForegroundWindow();var names=new List<string>();
        foreach(AutomationElement a in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem)))))
            {string n=a.Current.Name;if(n.Length is >1 and <70 && !names.Contains(n))names.Add(n);if(names.Count>=60)break;}
        return string.Join(", ",names);
    },6000)??"";

    // ---- the same start for every request -----------------------------------------------------------------------
    static readonly Dictionary<string,(string File,string Args)> programs=new(){
        ["notepad"]=("notepad.exe",""),["msedge"]=("msedge.exe","--new-window http://127.0.0.1:8765/recipes"),["chrome"]=("chrome.exe","--new-window --no-first-run --no-default-browser-check http://127.0.0.1:8765/music"),
        ["mspaint"]=("mspaint.exe",""),["explorer"]=("explorer.exe","$FILES"),["win32calc"]=("calc.exe",""),["wordpad"]=("write.exe","")};
    static nint Find(string who)=>All().FirstOrDefault(h=>ProcessOf(h)==who);
    static void Keep(string who,string at){
        nint h=Find(who);
        if(h==0){
            var (file,args)=programs[who];
            Process.Start(new ProcessStartInfo(file,args.Replace("$FILES",Environment.GetEnvironmentVariable("TRIAL_FILES")??"C:\\")){UseShellExecute=true});
            for(int i=0;i<60 && (h=Find(who))==0;i++)System.Threading.Thread.Sleep(400);
            if(h==0){Log("  the test could not open "+who);return;}
            System.Threading.Thread.Sleep(1500);h=Find(who);
        }
        ShowWindow(h,9);System.Threading.Thread.Sleep(150);ShowWindow(h,1);
        int x=(at.StartsWith("left")?-1920:at.StartsWith("right")?1920:0)+260;
        SetWindowPos(h,0,x,140,1100,700,0x14);System.Threading.Thread.Sleep(150);SetWindowPos(h,0,x,140,1100,700,0x14);
        if(at.EndsWith("max"))ShowWindow(h,3);if(at.EndsWith("min"))ShowWindow(h,6);
    }
    static State? start;
    /// <param name="scene">"notepad main; msedge left". The first one is in front. Everything else is closed.</param>
    internal static void Set(string scene){
        for(int i=0;i<3;i++){keybd_event(27,0,0,0);keybd_event(27,0,2,0);System.Threading.Thread.Sleep(80);}
        if(layout!="" && Layout()!=layout)Arrange();
        if(start!=null)foreach(var (k,v) in Values().ToArray()){
            int cut=k.IndexOf('|');using var key=Registry.CurrentUser.OpenSubKey(k[..cut],true);if(key==null)continue;
            if(!start.Values.TryGetValue(k,out var was))key.DeleteValue(k[(cut+1)..],false);
            else if(Text(was)!=Text(v))key.SetValue(k[(cut+1)..],was,key.GetValueKind(k[(cut+1)..]));
        }
        var want=scene.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(p=>p.Split(' ',2)).ToArray();
        for(int round=0;round<3;round++){
            var extra=All().GroupBy(ProcessOf).SelectMany(g=>want.Any(w=>w[0]==g.Key)?g.Skip(1):g).ToArray();
            if(extra.Length==0)break;
            foreach(var h in extra)PostMessage(h,0x10,0,0);
            System.Threading.Thread.Sleep(900);
            if(round==1)foreach(var h in All().Where(h=>extra.Contains(h) && ProcessOf(h) is not ("explorer" or ""))){try{GetWindowThreadProcessId(h,out uint pid);using var p=Process.GetProcessById((int)pid);p.Kill();}catch(Exception){}}
        }
        foreach(var w in want.Reverse())Keep(w[0],w.Length>1?w[1]:"main");
        SetCursorPos(960,540);
        var front=Find(want[0][0]);
        for(int i=0;i<10 && GetForegroundWindow()!=front;i++){try{Desktop.FrontForTrial(front);}catch(Exception){}System.Threading.Thread.Sleep(200);}
        start??=See();
    }
    internal sealed record Ask(string Id,string Words,string Scene);
    internal static Ask[] Asks()=>File.ReadAllLines(Environment.GetEnvironmentVariable("TRIAL_REQUESTS")!).Where(l=>l.Trim()!="" && l[0]!='#').Select(l=>l.Split('\t')).Select(p=>new Ask(p[0],p[1],p.Length>2 && p[2]!=""?p[2]:"notepad main; msedge left")).ToArray();
}
public static partial class Desktop{internal static void FrontForTrial(IntPtr h)=>Focus(h);}

public partial class Popup
{
    internal static void StartEveryday(){
        Directory.CreateDirectory(Folder);
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        EverydayTrial.LeaveAlone();EverydayTrial.Arrange();
        var window=new Popup();
        window.Loaded+=async(_,_)=>{
            try{await window.RunEveryday();}catch(Exception e){EverydayTrial.Log("FAIL harness "+e);}
            EverydayTrial.Log("END everyday windows");Environment.Exit(0);
        };
        app.Run(window);
    }
    async Task RunEveryday(){
        await Task.Delay(1500);
        Speak.IsChecked=false;Follow.IsChecked=false;Navigate.IsChecked=true;ListenEdges.IsChecked=false;
        for(long end=Now+30000;!Apps.CatalogReady && Now<end;)await Task.Delay(100);
        string size=Environment.GetEnvironmentVariable("TRIAL_MODEL")??"";
        if(size!="")try{
            var clock=Stopwatch.StartNew();
            await Task.Run(async()=>{await ModelInstaller.InstallEngineRuntimeAsync(null,default);await ModelSafety.Install("-"+size);});
            EverydayTrial.Log($"MODEL {size} installed in {clock.ElapsedMilliseconds/1000} s");clock.Restart();
            brain.SetProfile(size=="4B"?"Balanced":"Gaming",size);
            EverydayTrial.Log($"MODEL answered “{EverydayTrial.Cut(await brain.Ask("Say hello.",null,_=>{},default),60)}” after {clock.ElapsedMilliseconds} ms · {brain.Backend}");
        }catch(Exception e){EverydayTrial.Log("MODEL could not start: "+e.GetType().Name+" "+EverydayTrial.Cut(e.Message,300));}
        long stop=Now+long.Parse(Environment.GetEnvironmentVariable("TRIAL_MINUTES")??"90")*60000;
        foreach(var ask in EverydayTrial.Asks()){
            if(Now>stop){EverydayTrial.Log($"SKIPPED {ask.Id} “{ask.Words}”: no time left");continue;}
            try{
                await Task.Run(()=>EverydayTrial.Set(ask.Scene));
                await Task.Delay(500);
                var before=await Task.Run(EverydayTrial.See);string clip=Clip();
                lock(turnLog)turnLog.Clear();
                var questions=new List<string>();var clock=Stopwatch.StartNew();long first=0;
                async Task Give(string words){
                    issuedAt=0;Run(words);await Task.Delay(30);
                    for(long end=Now+200000;Now<end;await Task.Delay(40)){
                        if(session==null)return;
                        if(mode==4 && consent is {Task.IsCompleted:false} && ConfirmRow.Visibility==Visibility.Visible){questions.Add("card: "+EverydayTrial.Cut(Answer.Text,200));await Task.Delay(300);Accept(this,new());await Task.Delay(200);}
                    }
                    StopSession();questions.Add("STOPPED after the limit");await Task.Delay(300);
                }
                ResetTurns();conversation.Clear();
                await Give(ask.Words);first=clock.ElapsedMilliseconds;string answer=Answer.Text;
                await Task.Delay(1800);
                var after=await Task.Run(EverydayTrial.See);
                var changed=EverydayTrial.Changes(before,after).ToList();if(Clip()!=clip)changed.Add("clipboard “"+EverydayTrial.Cut(Clip(),60)+"”");
                string page=changed.Any(c=>c.StartsWith("in front"))?await Task.Run(EverydayTrial.Page):"";
                string[] steps;lock(turnLog)steps=turnLog.ToArray();
                EverydayTrial.Log($"REQ {ask.Id} “{ask.Words}” · {first} ms · says “{EverydayTrial.Cut(answer,420)}”"+(questions.Count>0?" · ASKED "+string.Join(" + ",questions):""));
                EverydayTrial.Log("  changed: "+(changed.Count==0?"nothing":string.Join("; ",changed)));
                if(page!="")EverydayTrial.Log("  in front reads: "+EverydayTrial.Cut(page,700));
                EverydayTrial.Log("  steps: "+EverydayTrial.Cut(string.Join(" > ",steps.Select(x=>Regex.Replace(x,@"^\d+ms -?\d+ ","").Trim())),500));
                // What a "yes" leads to, when it asked in words.
                if(WindowsQuestionOpen){
                    await Give("yes");await Task.Delay(1500);
                    var then=await Task.Run(EverydayTrial.See);
                    EverydayTrial.Log($"  after yes: says “{EverydayTrial.Cut(Answer.Text,250)}” · changed "+string.Join("; ",EverydayTrial.Changes(after,then)));
                }
            }catch(Exception e){EverydayTrial.Log($"FAIL {ask.Id} “{ask.Words}” · harness {e.GetType().Name}: {e.Message}");}
        }
        string Clip(){try{return Clipboard.ContainsImage()?"a picture "+Clipboard.GetImage()?.PixelWidth+"x"+Clipboard.GetImage()?.PixelHeight:Clipboard.GetText();}catch(Exception){return "";}}
    }
}
