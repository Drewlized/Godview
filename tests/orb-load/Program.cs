using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DrewOrbit;
using OrbLoad;

// Measures what GODVIEW's window and its five new orbs ask of the graphics card. Silent, in five parts of one to two minutes, the lightest first.
// Everything is drawn on a desktop that nobody sees. It opens no microphone, presses nothing and changes no setting.
//   OrbLoad.exe --part 2           runs that part, and writes result-2.txt beside itself. --anyway leaves out the order and the breaks
//   OrbLoad.exe --rules            only checks the rules for beginning and stopping
//   OrbLoad.exe --no-card          also runs without a card whose heat can be read, for a computer in a data center
//   ... --seconds 3  --out <file>  --stop-after 10 (a trial of stopping)  --three (one display counts as three)
[DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateDesktopW(string name,nint device,nint mode,int flags,uint access,nint security);
[DllImport("user32.dll")] static extern bool CloseDesktop(nint desktop);
[DllImport("user32.dll")] static extern nint GetThreadDesktop(uint thread);
[DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
[DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformationW(nint what,int kind,char[] into,int size,out int needed);
[DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcessW(string app,System.Text.StringBuilder line,nint a,nint b,bool inherit,uint flags,nint environment,string folder,ref Startup startup,out Started started);
[DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
const string Hidden="GodviewOrbLoad";const int Parts=5;

Pc card=null!;var lastUse=new Dictionary<string,double>();double lastMb=0;long useAt=0;object useGate=new();bool lost=false;Displays.Place? main=null;var heavy=new Dictionary<string,double>();
string? After(string name)=>args.SkipWhile(a=>a!=name).Skip(1).FirstOrDefault();
double Number(string name,double other)=>double.TryParse(After(name),System.Globalization.CultureInfo.InvariantCulture,out double v)?v:other;
int part=Math.Clamp((int)Number("--part",1),1,Parts);
string FileOf(int n)=>Path.Combine(AppContext.BaseDirectory,$"result-{n}.txt");
string file=After("--out")??FileOf(part);
// Each line is on the disk before the next thing is drawn, so nothing is lost if the PC stops.
void Say(string line){using var to=new FileStream(file,FileMode.Append,FileAccess.Write,FileShare.Read,4096,FileOptions.WriteThrough);to.Write(System.Text.Encoding.UTF8.GetBytes(line+Environment.NewLine));to.Flush(true);}
System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
if(args.Contains("--rules")){File.Delete(file);return RuleChecks.Run(Say);}
bool noCard=args.Contains("--no-card");double length=Math.Clamp(Number("--seconds",3.5),2,6),stopAfter=Number("--stop-after",double.PositiveInfinity);
if(args.Contains("--draw"))return Draw();

using var once=new Mutex(true,@"Local\GodviewOrbLoad",out bool first);
if(!first)return 3;
if(!noCard && !args.Contains("--anyway")){
    // The lightest part comes first. A heavier one waits until the one before it has ended well, and the card rests in between.
    string Of(int n)=>File.Exists(FileOf(n))?File.ReadAllText(FileOf(n)):"";
    var last=Enumerable.Range(1,Parts).Select(FileOf).Where(File.Exists).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max();
    string? wait=part>1 && !Of(part-1).Contains("DONE in")?$"part {part-1} hasn't ended well yet. Look at result-{part-1}.txt first":
        Of(part).Contains("DONE in")?$"part {part} is done already. Delete result-{part}.txt to repeat it":
        DateTime.UtcNow-last<TimeSpan.FromMinutes(2)?"the card should rest for two minutes after the last part":null;
    if(wait!=null){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"not-started.txt"),$"Part {part} was not started: {wait}.{Environment.NewLine}");return 2;}
}
File.Delete(Path.Combine(AppContext.BaseDirectory,"not-started.txt"));File.Delete(file);
// This program watches from the person's desktop, where a game would open. A second copy of it draws on the hidden one.
nint hidden=CreateDesktopW(Hidden,0,0,0,0x10000000,0);
if(hidden==0){Say("NOT STARTED: Windows gave no hidden desktop, error "+Marshal.GetLastWin32Error());return 2;}
Say($"GODVIEW orb load, version 3, part {part} of {Parts}, {DateTime.Now:yyyy-MM-dd HH:mm}");
try{using var factory=Vortice.DXGI.DXGI.CreateDXGIFactory1<Vortice.DXGI.IDXGIFactory1>();
    for(uint i=0;factory.EnumAdapters1(i,out var a).Success;i++){using(a)Say((i==0?"Draws on: ":"Also there: ")+a.Description1.Description);}
}catch(Exception e){Say("Cards: "+e.GetType().Name);}
var games=new Games();
Reading Look(Pc pc,double? others)=>new(pc.Heat,others,pc.RoomGb,Pc.FullScreen,Pc.OnBattery,false,games.Open());
int? startHeat;
using(var pc=new Pc(Environment.ProcessId)){
    Thread.Sleep(1500);var others=pc.Use().Others;startHeat=pc.Heat;
    Say($"Before: {(startHeat is int h?h+" °C":"heat unknown")}, other programs {(others is double o?$"{o*100:0} %":"unknown")}, free graphics memory {(pc.RoomGb is double g?$"{g:0.0} GB":"unknown")}");
    if(Rules.MayBegin(Look(pc,others),noCard) is string why){Say("NOT STARTED: "+why);return 2;}
}
var startup=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop=Hidden};
var command=new System.Text.StringBuilder($"\"{Environment.ProcessPath}\" --draw {Environment.ProcessId} --part {part} --out \"{file}\" --seconds {length}{(noCard?" --no-card":"")}{(args.Contains("--three")?" --three":"")}");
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
    new Thread(()=>{try{using var p=Process.GetProcessById(watcher);p.WaitForExit((int)Rules.Longest*1000);}catch(Exception){}Environment.Exit(6);}){IsBackground=true}.Start();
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
    var places=Displays.All();if(args.Contains("--three") && places.Count==1){var p=places[0];places=[p,..new[]{-1,1}.Select(n=>p with{Main=false,At=p.At with{X=p.At.X+n*p.At.W}})];}
    for(int i=0;i<places.Count;i++)Say($"Display {i+1}: {places[i].Name}");
    Say("");Say("Each line: this test's part of the card's drawing engine, and the same if the card ran at full speed. Then copying, the card's speed and power, this test's graphics memory, the processor (100 % is one core) and pictures a second.");
    await Line("nothing drawn",null,null,false);
    var star=OrbLooks.Of(OrbLooks.StarCloud);var five=OrbLooks.All.Where(l=>OrbLooks.Own(l.Design)).ToArray();
    async Task Both(OrbLook look){await Case(look,places[0],true,true);await Case(look,places[0],false,false);}
    switch(part){
        case 1:
            // The window alone, and with something small in it that changes with every picture of the display. That is what the window costs without an orb.
            await Black(places[0],true);
            foreach(var look in five.Where(l=>l!=star))await Both(look);
            break;
        case 2:
            await Both(star);
            // The same picture with fewer sums. If it is clearly lower than the lines around it, GODVIEW should get it.
            Gpu.StarTable=2;try{await Case(star,places[0],true,false,", lighter version");}finally{Gpu.StarTable=0;}
            await Case(star,places[0],true,false,", again");
            await Both(OrbLooks.Of(0));
            break;
        case 3:
            if(places.Count==1)Say("Only one display, so there is nothing to do here.");
            for(int i=1;i<places.Count && !lost;i++){Say("");Say($"Display {i+1}");await Black(places[i],false);foreach(var look in five)await Case(look,places[i],true,false);}
            break;
        case 4:await Menus(places);break;
        case 5:await Openings(places);break;
    }
    if(!lost && heavy.Count>0){Say("");Say("Most of the drawing engine, as at full speed, big window, moving: "+string.Join(", ",heavy.OrderByDescending(h=>h.Value).Select(h=>$"{h.Key} {h.Value:0.0} %")));}
}
// The openings on all displays together, and the menu styles between the window in the corner and the small bar.
async Task Openings(List<Displays.Place> places){
    Say("");Say("Openings, all displays together, off the screen");
    await Opened(DrewOrbit.Openings.All.First(o=>o.Id=="threads"),places,true);
    foreach(var o in DrewOrbit.Openings.All)await Opened(o,places,false);
}
async Task Menus(List<Displays.Place> places){
    Say("");Say("Menu styles, opening and closing without a pause, display 1");
    foreach(var style in DrewOrbit.Openings.Menus){
        if(lost)return;
        var window=Face(new Border{Width=8,Height=8,Background=Brushes.DimGray},places[0],true);
        try{
            window.Show();await Task.Delay(300);MenuDrawing.Rehearse(style);
            using var film=new MenuFilm(style,window,places[0]);await Task.Delay(500);int turns=film.Turns;
            await Line("menu, "+style.Title,null,null,false,()=>film.Pictures);
            if(film.Turns<=turns)Say("  NOTHING DRAWN");
        }finally{window.Close();}
        await Task.Delay(500);
    }
}
async Task Opened(Opening o,List<Displays.Place> places,bool brief){
    if(lost)return;
    using(var film=new Film(o,places,brief,noCard,Math.Max(length,3))){
        var wait=Stopwatch.StartNew();while(!film.Ready && wait.Elapsed.TotalSeconds<(noCard?30:10))await Task.Delay(50);
        long before=film.Pictures;string name=$"opening, {o.Title}{(brief?", short version":"")}";
        if(film.Problem==null && !film.Heavy)await Line(name,null,()=>film.Problem!=null,false,()=>film.Pictures);
        if(film.Problem is string bad)Say($"  FAILED: {name}: {bad}");
        else if(film.Heavy)Say($"{name}: TOO HEAVY for this card, not played on. {film.Chosen}; {film.Took}");
        else Say($"  {film.Chosen}; {film.Took}{(film.Pictures==before?"  NOTHING DRAWN":"")}");
    }
    if(!lost)await Task.Delay(1000);
}
// The same kind of window, size and see-through corners as GODVIEW's own, in the middle of that display.
Window Face(FrameworkElement inside,Displays.Place at,bool big){
    FrameworkElement face=inside;
    if(big){
        var rows=new Grid();rows.RowDefinitions.Add(new(){Height=new(63)});rows.RowDefinitions.Add(new());rows.RowDefinitions.Add(new(){Height=new(227)});
        Grid.SetRow(inside,1);rows.Children.Add(inside);
        face=new Border{Background=Brushes.Black,CornerRadius=new(26),BorderThickness=new(1),BorderBrush=Brushes.DimGray,Child=rows};
    }
    var window=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,
        Width=big?424:238,Height=big?552:190,Content=face};
    window.SourceInitialized+=(_,_)=>Displays.Move(new System.Windows.Interop.WindowInteropHelper(window).Handle,at);
    return window;
}
async Task Black(Displays.Place at,bool still){
    if(lost)return;
    var dot=new Border{Width=8,Height=8,Background=Brushes.DimGray};var window=Face(dot,at,true);
    long turns=0;EventHandler move=(_,_)=>dot.Opacity=.5+.4*Math.Sin(turns++*.1);bool on=false;
    try{
        window.Show();await Task.Delay(1000);
        if(still)await Line("black window, still",null,null,false);
        CompositionTarget.Rendering+=move;on=true;await Task.Delay(500);
        await Line("black window, redrawn, no orb",null,null,false,()=>turns);
    }finally{if(on)CompositionTarget.Rendering-=move;window.Close();}
    await Task.Delay(1500);
}
async Task Case(OrbLook look,Displays.Place at,bool big,bool rest,string more=""){
    if(lost)return;
    var orb=new OrbitField{Design=look.Design,Mode=3,Halo=true,Floating=!big};if(!big){orb.Width=238;orb.Height=153;}
    var window=Face(orb,at,big);string name=$"{(big?"big window":"small bar")}, {look.Name}{more}";
    var voice=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(40)};var time=Stopwatch.StartNew();
    voice.Tick+=(_,_)=>{double t=time.Elapsed.TotalMilliseconds;orb.Input=(float)(.35+.3*Math.Sin(t/90)*Math.Sin(t/510));};
    try{
        window.Show();voice.Start();await Task.Delay(1200);
        double draws=await Line(name+", moving",orb,()=>orb.Driver!="D3D11",true);
        if(big && more=="" && ReferenceEquals(at,main??=at))heavy.TryAdd(look.Name,draws);
        if(rest && !lost){voice.Stop();orb.Input=0;orb.Mode=0;await Task.Delay(4000);await Line(name+", at rest",orb,()=>orb.Driver!="D3D11",false);}
    }finally{voice.Stop();window.Close();}
    if(!lost)await Task.Delay(1500); // The card rests between two orbs.
}
async Task<double> Line(string name,OrbitField? orb,Func<bool>? broken,bool moves,Func<long>? count=null){
    long Drawn()=>orb?.Frames??count?.Invoke()??0;
    Say("  now: "+name);
    using var me=Process.GetCurrentProcess();long frames=Drawn(),seen;var cpu=me.TotalProcessorTime;var time=Stopwatch.StartNew();
    double draws=0,copies=0,other=0,mb=0,speed=0,watts=0;int n=0,cards=0;lock(useGate)seen=useAt+1;
    while(time.Elapsed.TotalSeconds<length){
        await Task.Delay(100);
        if(broken?.Invoke()==true){if(noCard)broken=null;else{lost=true;return 0;}}
        lock(useGate){
            if(useAt<=seen)continue;
            seen=useAt;n++;mb=Math.Max(mb,lastMb);
            foreach(var (kind,value) in lastUse)if(kind.StartsWith("3D",StringComparison.OrdinalIgnoreCase))draws+=value;else if(kind.StartsWith("Copy",StringComparison.OrdinalIgnoreCase))copies+=value;else other+=value;
        }
        if(card.Speed is double s && card.Watts is double w){speed+=s;watts+=w;cards++;}
    }
    double secs=time.Elapsed.TotalSeconds;me.Refresh();n=Math.Max(1,n);bool known=cards>0;cards=Math.Max(1,cards);
    Say($"{name,-46} draws {draws/n,5:0.0} %, at full speed {(known?$"{draws/n*speed/cards,4:0.0} %":"   ?  ")}, copies {copies/n,4:0.0} %, other {other/n,4:0.0} % | card at {(known?$"{speed/cards*100,3:0} % speed, {watts/cards,3:0} W, {card.Heat} °C":"?")} | {mb,4:0} MB | processor {(me.TotalProcessorTime-cpu).TotalSeconds/secs*100,4:0} % | {(Drawn()-frames)/secs,4:0.0} pictures/s{(moves && orb?.Frames==frames?"  NOTHING DRAWN":"")}{(orb?.Driver=="software"?"  without the card":"")}");
    return known?draws/n*speed/cards:draws/n; // The card changes its speed, so only the second number can be compared.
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
        foreach(var (r,name) in new[]{(fine with{Heat=66},"warm"),(fine with{Heat=null},"heat unknown"),(fine with{OthersOnCard=.5},"busy"),(fine with{RoomGb=1},"full"),(fine with{FullScreen=true},"game"),(fine with{OnBattery=true},"battery"),(fine with{Game="Demo"},"a game in a window")})
            Check(Rules.MayBegin(r,false)!=null,name+" doesn't begin");
        Check(Rules.MayBegin(fine with{Heat=null,RoomGb=null,OthersOnCard=null},true)==null,"a computer without a card may be allowed");
        string? Late(Reading r,int times,double at=10,int? start=50){var w=new Watch(start,false);string? s=null;for(int i=0;i<times;i++)s=w.Stop(r,at);return s;}
        Check(Late(fine,20)==null,"goes on while all is well");
        Check(Late(fine with{Heat=75},1,start:70)!=null,"hot stops at once");Check(Late(fine with{Heat=62},1)!=null,"warming up fast stops at once");Check(Late(fine with{Heat=61},9)==null,"a little warmer goes on");
        Check(Late(fine with{FullScreen=true},1)!=null,"a game stops at once");Check(Late(fine with{OrbLost=true},1)!=null,"a driver problem stops at once");Check(Late(fine with{Game="Demo"},1)?.Contains("Demo")==true,"a game in a window stops at once");
        foreach(var (path,name) in new[]{(@"D:\SteamLibrary\steamapps\common\Demo\bin\demo.exe","demo"),(@"C:\XboxGames\Demo\Content\demo.exe","demo"),(@"C:\Program Files (x86)\Steam\steam.exe",null),(@"C:\Program Files\Epic Games\Launcher\Portal\EpicGamesLauncher.exe",null),(@"C:\Steam\steamapps\common\wallpaper_engine\wallpaper64.exe",null),(@"C:\Windows\explorer.exe",null),("",null)})
            Check(Games.NameOf(path,new HashSet<string>(StringComparer.OrdinalIgnoreCase))==name,"game or not: "+path);
        Check(Games.NameOf(@"E:\old\arena.exe",new HashSet<string>(StringComparer.OrdinalIgnoreCase){@"e:\old\ARENA.exe"})=="arena","a game that Windows knows");
        Check(Late(fine with{Heat=null},2)==null && Late(fine with{Heat=null},3)!=null,"unread heat stops within a second");
        Check(Late(fine with{OthersOnCard=.6},3)==null && Late(fine with{OthersOnCard=.6},4)!=null,"another busy program stops within a second");
        Check(Late(fine with{RoomGb=1.5},1)!=null,"full memory stops");Check(Late(fine with{OnBattery=true},1)!=null,"battery stops");Check(Late(fine,1,Rules.Longest+1)!=null,"never longer than the limit");
        say(bad==0?$"PASS {good} rules":$"{bad} failed, {good} passed");return bad;
    }
}
