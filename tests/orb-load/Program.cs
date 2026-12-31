using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DrewOrbit;
using OrbLoad;

// Measures what GODVIEW's window and its five new orbs ask of the graphics card. Silent, about two minutes.
// Everything is drawn on a desktop that nobody sees. It opens no microphone, presses nothing and changes no setting.
//   OrbLoad.exe                    runs, and writes result.txt beside itself
//   OrbLoad.exe --rules            only checks the rules for beginning and stopping
//   OrbLoad.exe --no-card          also runs without a card whose heat can be read, for a computer in a data center
//   ... --seconds 3  --out <file>  --stop-after 10 (a trial of stopping)
[DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateDesktopW(string name,nint device,nint mode,int flags,uint access,nint security);
[DllImport("user32.dll")] static extern bool CloseDesktop(nint desktop);
[DllImport("user32.dll")] static extern nint GetThreadDesktop(uint thread);
[DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
[DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformationW(nint what,int kind,char[] into,int size,out int needed);
[DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcessW(string app,System.Text.StringBuilder line,nint a,nint b,bool inherit,uint flags,nint environment,string folder,ref Startup startup,out Started started);
[DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
const string Hidden="GodviewOrbLoad";

Pc card=null!;var lastUse=new Dictionary<string,double>();double lastMb=0;long useAt=0;object useGate=new();bool lost=false;
string? After(string name)=>args.SkipWhile(a=>a!=name).Skip(1).FirstOrDefault();
double Number(string name,double other)=>double.TryParse(After(name),System.Globalization.CultureInfo.InvariantCulture,out double v)?v:other;
string file=After("--out")??Path.Combine(AppContext.BaseDirectory,"result.txt");
void Say(string line)=>File.AppendAllText(file,line+Environment.NewLine);
System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
if(args.Contains("--rules")){File.Delete(file);return RuleChecks.Run(Say);}
bool noCard=args.Contains("--no-card");double length=Math.Clamp(Number("--seconds",5),2,8),stopAfter=Number("--stop-after",double.PositiveInfinity);
if(args.Contains("--draw"))return Draw();

using var once=new Mutex(true,@"Local\GodviewOrbLoad",out bool first);
if(!first)return 3;
File.Delete(file);
// This program watches from the person's desktop, where a game would open. A second copy of it draws on the hidden one.
nint hidden=CreateDesktopW(Hidden,0,0,0,0x10000000,0);
if(hidden==0){Say("NOT STARTED: Windows gave no hidden desktop, error "+Marshal.GetLastWin32Error());return 2;}
Say("GODVIEW orb load, version 1");
try{using var factory=Vortice.DXGI.DXGI.CreateDXGIFactory1<Vortice.DXGI.IDXGIFactory1>();
    for(uint i=0;factory.EnumAdapters1(i,out var a).Success;i++){using(a)Say((i==0?"Draws on: ":"Also there: ")+a.Description1.Description);}
}catch(Exception e){Say("Cards: "+e.GetType().Name);}
Reading Look(Pc pc,double? others)=>new(pc.Heat,others,pc.RoomGb,Pc.FullScreen,Pc.OnBattery,false);
int? startHeat;
using(var pc=new Pc(Environment.ProcessId)){
    Thread.Sleep(1500);var others=pc.Use().Others;startHeat=pc.Heat;
    Say($"Before: {(startHeat is int h?h+" °C":"heat unknown")}, other programs {(others is double o?$"{o*100:0} %":"unknown")}, free graphics memory {(pc.RoomGb is double g?$"{g:0.0} GB":"unknown")}");
    if(Rules.MayBegin(Look(pc,others),noCard) is string why){Say("NOT STARTED: "+why);return 2;}
}
var startup=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop=Hidden};
var command=new System.Text.StringBuilder($"\"{Environment.ProcessPath}\" --draw {Environment.ProcessId} --out \"{file}\" --seconds {length}{(noCard?" --no-card":"")}");
// Below normal, so everything the person does comes first.
if(!CreateProcessW(Environment.ProcessPath!,command,0,0,false,0x4000,0,AppContext.BaseDirectory,ref startup,out var started)){Say("NOT STARTED: error "+Marshal.GetLastWin32Error());return 2;}
CloseHandle(started.Thread);
var clock=Stopwatch.StartNew();string? stopped=null;int code;
using(var child=Process.GetProcessById(started.Id))
using(var pc=new Pc(started.Id)){
    _=child.Handle;CloseHandle(started.Process);
    var watch=new Watch(startHeat,noCard);double? others=null;
    for(int turn=0;!child.WaitForExit(250);turn++){
        if(turn%2==1)others=pc.Use().Others;
        stopped=watch.Stop(Look(pc,others),clock.Elapsed.TotalSeconds);
        if(stopped==Rules.OtherProgram)stopped+=$" ({pc.Busiest})";
        if(clock.Elapsed.TotalSeconds>stopAfter)stopped??="this was a trial of stopping";
        if(stopped==null)continue;
        // Everything it drew goes with it.
        try{child.Kill();}catch(InvalidOperationException){}
        child.WaitForExit(5000);break;
    }
    code=child.HasExited?child.ExitCode:1;
    CloseDesktop(hidden);
    Say(stopped!=null?"STOPPED EARLY: "+stopped:code==4?"STOPPED EARLY: the graphics driver reported a problem":code!=0?"FAILED: code "+code:$"DONE in {clock.Elapsed.TotalSeconds:0} s");
    Say($"After: {(pc.Heat is int end?end+" °C":"heat unknown")}");
}
return stopped==null?code:1;

int Draw(){
    // Never on a desktop that somebody can see.
    var name=new char[64];GetUserObjectInformationW(GetThreadDesktop(GetCurrentThreadId()),2,name,128,out _);
    if(new string(name).TrimEnd('\0')!=Hidden)return 5;
    // It never outlives the program that watches it.
    int watcher=(int)Number("--draw",0);
    new Thread(()=>{try{using var p=Process.GetProcessById(watcher);p.WaitForExit(200000);}catch(Exception){}Environment.Exit(6);}){IsBackground=true}.Start();
    card=new Pc(Environment.ProcessId);
    new Thread(()=>{while(true){Thread.Sleep(500);var (own,_,mb)=card.Use();lock(useGate){lastUse=own;lastMb=mb;useAt++;}}}){IsBackground=true}.Start();
    int code=0;
    var draw=new Thread(()=>{
        var d=Dispatcher.CurrentDispatcher;SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(d));
        async void Go(){try{await Measure();if(lost)code=4;}catch(Exception e){Say("Error: "+e.GetType().Name+": "+e.Message);code=1;}finally{d.BeginInvokeShutdown(DispatcherPriority.Send);}}
        d.BeginInvoke(Go);Dispatcher.Run();
    });
    draw.SetApartmentState(ApartmentState.STA);draw.Start();draw.Join();
    return code;
}
async Task Measure(){
    Say("");Say("Each line: this test's part of the card's drawing engine, and the same if the card ran at full speed. Then copying, the card's speed and power, this test's graphics memory, the processor (100 % is one core) and pictures a second.");
    await Line("nothing drawn",null,null,false);
    await Case("big window, Original, at rest",0,true,0);
    foreach(var look in OrbLooks.All.Where(l=>OrbLooks.Own(l.Design)))foreach(bool big in new[]{true,false})
        await Case($"{(big?"big window":"small bar")}, {look.Name}, speaking",look.Design,big,3);
    await Case("small bar, Original, speaking",0,false,3);
}
async Task Case(string name,int design,bool big,int mode){
    if(lost)return;
    var orb=new OrbitField{Design=design,Mode=mode,Halo=true,Floating=!big};
    // The same kind of window, size and see-through corners as GODVIEW's own.
    FrameworkElement face;
    if(big){
        var rows=new Grid();rows.RowDefinitions.Add(new(){Height=new(63)});rows.RowDefinitions.Add(new());rows.RowDefinitions.Add(new(){Height=new(227)});
        Grid.SetRow(orb,1);rows.Children.Add(orb);
        face=new Border{Background=Brushes.Black,CornerRadius=new(26),BorderThickness=new(1),BorderBrush=Brushes.DimGray,Child=rows};
    }else{orb.Width=238;orb.Height=153;face=orb;}
    var window=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,
        Width=big?424:238,Height=big?552:190,Left=40,Top=40,Content=face};
    var voice=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(40)};var time=Stopwatch.StartNew();
    voice.Tick+=(_,_)=>{double t=time.Elapsed.TotalMilliseconds;if(mode==3)orb.Input=(float)(.35+.3*Math.Sin(t/90)*Math.Sin(t/510));};
    try{window.Show();voice.Start();await Task.Delay(mode==0?5000:1500);await Line(name,orb,()=>orb.Driver!="D3D11",mode!=0);}
    finally{voice.Stop();window.Close();}
    if(!lost)await Task.Delay(3000); // The card rests between two orbs.
}
async Task Line(string name,OrbitField? orb,Func<bool>? broken,bool moves){
    using var me=Process.GetCurrentProcess();long frames=orb?.Frames??0,seen;var cpu=me.TotalProcessorTime;var time=Stopwatch.StartNew();
    double draws=0,copies=0,other=0,mb=0,speed=0,watts=0;int n=0,cards=0;lock(useGate)seen=useAt+1;
    while(time.Elapsed.TotalSeconds<length){
        await Task.Delay(100);
        if(broken?.Invoke()==true){if(noCard)broken=null;else{lost=true;return;}}
        lock(useGate){
            if(useAt<=seen)continue;
            seen=useAt;n++;mb=Math.Max(mb,lastMb);
            foreach(var (kind,value) in lastUse)if(kind.StartsWith("3D",StringComparison.OrdinalIgnoreCase))draws+=value;else if(kind.StartsWith("Copy",StringComparison.OrdinalIgnoreCase))copies+=value;else other+=value;
        }
        if(card.Speed is double s && card.Watts is double w){speed+=s;watts+=w;cards++;}
    }
    double secs=time.Elapsed.TotalSeconds;me.Refresh();n=Math.Max(1,n);bool known=cards>0;cards=Math.Max(1,cards);
    Say($"{name,-36} draws {draws/n,5:0.0} %, at full speed {(known?$"{draws/n*speed/cards,4:0.0} %":"   ?  ")}, copies {copies/n,4:0.0} %, other {other/n,4:0.0} % | card at {(known?$"{speed/cards*100,3:0} % speed, {watts/cards,3:0} W, {card.Heat} °C":"?")} | {mb,4:0} MB | processor {(me.TotalProcessorTime-cpu).TotalSeconds/secs*100,4:0} % | {((orb?.Frames??0)-frames)/secs,4:0.0} pictures/s{(moves && orb?.Frames==frames?"  NOTHING DRAWN":"")}{(orb?.Driver=="software"?"  without the card":"")}");
}
[StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup{
    public int Size;public string? A;public string Desktop;public string? Title;public int X,Y,W,H,Wc,Hc,Fill,Flags;public short Show,More;public nint B,In,Out,Error;
}
[StructLayout(LayoutKind.Sequential)] struct Started{public nint Process,Thread;public int Id,ThreadId;}
static class RuleChecks{
    internal static int Run(Action<string> say){
        int bad=0,good=0;void Check(bool ok,string name){if(ok)good++;else{bad++;say("FAIL "+name);}}
        var fine=new Reading(50,.02,8,false,false,false);
        Check(Rules.MayBegin(fine,false)==null,"a quiet PC may begin");
        foreach(var (r,name) in new[]{(fine with{Heat=66},"warm"),(fine with{Heat=null},"heat unknown"),(fine with{OthersOnCard=.5},"busy"),(fine with{RoomGb=1},"full"),(fine with{FullScreen=true},"game"),(fine with{OnBattery=true},"battery")})
            Check(Rules.MayBegin(r,false)!=null,name+" doesn't begin");
        Check(Rules.MayBegin(fine with{Heat=null,RoomGb=null,OthersOnCard=null},true)==null,"a computer without a card may be allowed");
        string? Late(Reading r,int times,double at=10,int? start=50){var w=new Watch(start,false);string? s=null;for(int i=0;i<times;i++)s=w.Stop(r,at);return s;}
        Check(Late(fine,20)==null,"goes on while all is well");
        Check(Late(fine with{Heat=75},1,start:70)!=null,"hot stops at once");Check(Late(fine with{Heat=62},1)!=null,"warming up fast stops at once");Check(Late(fine with{Heat=61},9)==null,"a little warmer goes on");
        Check(Late(fine with{FullScreen=true},1)!=null,"a game stops at once");Check(Late(fine with{OrbLost=true},1)!=null,"a driver problem stops at once");
        Check(Late(fine with{Heat=null},2)==null && Late(fine with{Heat=null},3)!=null,"unread heat stops within a second");
        Check(Late(fine with{OthersOnCard=.6},3)==null && Late(fine with{OthersOnCard=.6},4)!=null,"another busy program stops within a second");
        Check(Late(fine with{RoomGb=1.5},1)!=null,"full memory stops");Check(Late(fine with{OnBattery=true},1)!=null,"battery stops");Check(Late(fine,1,201)!=null,"never longer than the limit");
        say(bad==0?$"PASS {good} rules":$"{bad} failed, {good} passed");return bad;
    }
}
