using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Wpf=System.Windows;
using Parts=System.Windows.Controls;

namespace DrewOrbit;

// "Scroll slowly while I read" and its relatives in real windows: a long page in Edge and a window of the test's own. The words come from
// the test, not from a microphone. Measures the time from the word to the change that the page itself reports.
static partial class LiveTrial
{
    static readonly CultureInfo Plain=CultureInfo.InvariantCulture;
    // ---- The other program: a slider and a long text, which report where they are.
    static void GlideWindow(){
        var app=new Wpf.Application();
        var slider=new Parts.Slider{Minimum=0,Maximum=200,Value=60,Width=400,Margin=new(20)};
        System.Windows.Automation.AutomationProperties.SetName(slider,"Contrast");
        slider.ValueChanged+=(_,e)=>Out("slider "+(e.NewValue/2).ToString(Plain));
        var text=new Parts.ScrollViewer{Content=new Parts.TextBlock{Text=string.Join("\n",Enumerable.Range(1,900).Select(i=>"Line "+i+" of a long text.")),FontSize=16}};
        text.ScrollChanged+=(_,e)=>Out("text "+e.VerticalOffset.ToString(Plain));
        var all=new Parts.DockPanel();Parts.DockPanel.SetDock(slider,Parts.Dock.Top);all.Children.Add(slider);all.Children.Add(text);
        var window=new Wpf.Window{Title="Glide trial",Left=60,Top=40,Width=700,Height=560,Content=all};
        window.Loaded+=(_,_)=>Out("window "+new Wpf.Interop.WindowInteropHelper(window).Handle);
        new Thread(()=>{
            while(Console.In.ReadLine() is {} line)window.Dispatcher.Invoke(()=>{if(line=="front")window.Activate();if(line=="middle"){slider.Value=60;text.ScrollToVerticalOffset(3000);}Out("done "+line);});
            window.Dispatcher.Invoke(window.Close);
        }){IsBackground=true}.Start();
        app.Run(window);
    }
    // ---- The page. It tells this test where it is each time it is drawn at another place.
    const string LongPage="""
        <!doctype html><meta charset=utf-8><title>Long page</title><style>body{font:18px sans-serif;margin:30px}input{position:fixed;top:8px;right:30px;width:300px}</style>
        <input type=range min=0 max=100 step=0.5 value=30 aria-label="Brightness"><div id=t></div><script>
        for(let i=1;i<1200;i++){let p=document.createElement('p');p.textContent='Paragraph '+i+' of a long page that somebody reads slowly.';t.append(p)}
        let r=document.querySelector('input'),was='',queue=[],busy=false;
        async function send(){if(busy)return;busy=true;while(queue.length){let q=queue.splice(0);try{await fetch('/at',{method:'POST',body:q.join(';')})}catch{}}busy=false}
        function look(){let now=[scrollY.toFixed(2),devicePixelRatio.toFixed(3),r.value].join(' ');if(now!=was){was=now;queue.push(Date.now()+' '+now);send()}requestAnimationFrame(look)}
        addEventListener('load',()=>{scrollTo(0,3000);look()});
        </script>
        """;
    sealed record Seen(long At,double Y,double Zoom,double Slider);
    static readonly List<Seen> seen=new();
    static long Utc=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static void Add(Seen s){lock(seen)seen.Add(s);}
    static Seen[] Since(long from){lock(seen)return seen.Where(s=>s.At>=from).ToArray();}
    static Seen Last(){lock(seen)return seen[^1];}
    static (HttpListener,string) Serve(){
        var free=new TcpListener(IPAddress.Loopback,0);free.Start();int port=((IPEndPoint)free.LocalEndpoint).Port;free.Stop();
        var web=new HttpListener();string at=$"http://localhost:{port}/";web.Prefixes.Add(at);web.Start();
        new Thread(()=>{
            try{
                while(true){
                    var c=web.GetContext();
                    if(c.Request.HttpMethod=="POST"){
                        foreach(string one in new StreamReader(c.Request.InputStream).ReadToEnd().Split(';')){
                            var p=one.Split(' ');if(p.Length==4)Add(new(long.Parse(p[0]),double.Parse(p[1],Plain),double.Parse(p[2],Plain),double.Parse(p[3],Plain)));
                        }
                    }else if(c.Request.Url!.AbsolutePath=="/"){var b=System.Text.Encoding.UTF8.GetBytes(LongPage);c.Response.ContentType="text/html; charset=utf-8";c.Response.OutputStream.Write(b);}
                    else c.Response.StatusCode=404;
                    c.Response.Close();
                }
            }catch(Exception e) when(e is HttpListenerException or ObjectDisposedException or InvalidOperationException){}
        }){IsBackground=true}.Start();
        return (web,at);
    }
    sealed class Going:IDisposable{
        readonly CancellationTokenSource stop=new(60000);readonly IGlideHand hand;readonly Desktop.IWindowEyes eyes;readonly LiveLoop loop;internal readonly Task<LiveEnd> Run;int sentence;
        internal Going(nint window,string words){
            var want=GlideRequest.Read(words)??throw new Exception("Not understood: "+words);
            hand=Desktop.GlideHand(window,want,stop.Token);eyes=Desktop.WatchWindow(window);
            loop=new(LivePlan.For(want),eyes,new Quiet(),null,Desktop.LiveMouse(),Desktop.LiveRisk,lastInput:Desktop.LastInputAt){Hand=hand};
            Run=Task.Run(()=>loop.Run(stop.Token));
        }
        internal long Say(string words){long at=Utc;loop.Tell(new(words,true,sentence++,Environment.TickCount64));return at;}
        internal string Ended(int ms=3000){try{return Run.Wait(ms)?Run.Result.Text:"still running";}catch(AggregateException e){return "error: "+e.InnerException!.Message;}}
        public void Dispose(){stop.Cancel();try{Run.Wait(3000);}catch(AggregateException){}hand.Dispose();(eyes as IDisposable)?.Dispose();stop.Dispose();}
    }
    static double Pace(long from,long to,Func<Seen,double> of){var s=Since(from).Where(x=>x.At<=to).ToArray();return s.Length<2?0:(of(s[^1])-of(s[0]))/Math.Max(1,s[^1].At-s[0].At)*1000;}
    static string Times(List<double> t){t.Sort();return t.Count==0?"never":$"middle {t[t.Count/2]:0} ms, longest {t[^1]:0} ms, {t.Count} times";}
    static bool FrontOf(nint h){for(int i=0;i<10 && GetForegroundWindow()!=h;i++){SetForegroundWindow(h);Thread.Sleep(120);}Thread.Sleep(200);return GetForegroundWindow()==h;}

    static void GlideAll(){
        SystemParametersInfo(0x2001,0,0,0);
        Log($"SETUP {Environment.OSVersion.VersionString} · processors {Environment.ProcessorCount} · sound outputs {waveOutGetNumDevs()}");
        void Part(string name,Action work){try{work();}catch(Exception e){Check(false,name,e.ToString().ReplaceLineEndings(" "));}if(!Up()){Check(false,name+" left a button down");mouse_event(4|0x10,0,0,0,0);}}
        Part("Own window",OwnWindow);Part("Edge",InEdge);Part("Volume",SlowVolume);
    }
    static void OwnWindow(){
        using var other=new Other("--glide");
        nint h=other.Window;double Value(string what)=>other.Lines.Where(l=>l.StartsWith(what+" ")).Select(l=>double.Parse(l[(what.Length+1)..],Plain)).LastOrDefault(double.NaN);
        SetCursorPos(400,500);Check(Front(other),"The test's own window is in front");
        other.Say("middle");Thread.Sleep(300);
        using(var g=new Going(h,"drag the contrast slider up until it looks right")){
            // The first start on a computer that has just been switched on can take a second or two, so its time is a check of its own.
            var first=System.Diagnostics.Stopwatch.StartNew();while(double.IsNaN(Value("slider")) && first.ElapsedMilliseconds<8000)Thread.Sleep(10);
            Check(first.ElapsedMilliseconds<3000,"The very first movement begins within 3 seconds",$"{first.ElapsedMilliseconds} ms");
            Thread.Sleep(1000);g.Say("wait");Thread.Sleep(250);double a=Value("slider");Thread.Sleep(500);double b=Value("slider");
            g.Say("a bit more");Thread.Sleep(700);double c=Value("slider");g.Say("back a little");Thread.Sleep(700);double d=Value("slider");g.Say("that looks right");string end=g.Ended();
            Check(a>33 && a==b && c-b is >2 and <4 && c-d is >2 and <4 && end.Contains("left it"),"The slider: moves, waits, a bit more, back a little, stays",$"30, {a:0.0}, {b:0.0}, {c:0.0}, {d:0.0}, {end}");
        }
        Front(other);other.Say("middle");Thread.Sleep(300);
        using(var g=new Going(h,"scroll slowly while I read")){
            Thread.Sleep(3000);double a=Value("text");g.Say("stop");string end=g.Ended();Thread.Sleep(200);double b=Value("text");Thread.Sleep(400);
            Check(a>3040 && Math.Abs(b-a)<60 && Value("text")==b && end.StartsWith("Stopped"),"A long text outside a browser scrolls and stops",$"from 3000 to {a:0}, then {b:0}, {end}");
        }
    }
    static void InEdge(){
        string? edge=new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles}.Select(f=>Path.Combine(Environment.GetFolderPath(f),@"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
        if(edge==null){Skip("Edge","it isn't installed here");return;}
        var (web,address)=Serve();
        var before=Process.GetProcessesByName("msedge").Select(p=>p.Id).ToHashSet();
        var start=new ProcessStartInfo(edge){UseShellExecute=false};
        foreach(string a in new[]{"--user-data-dir="+Path.GetFullPath("edge"),"--no-first-run","--no-default-browser-check","--disable-sync","--force-renderer-accessibility","--app="+address,"--window-position=0,0","--window-size=1000,720"})start.ArgumentList.Add(a);
        using var p=Process.Start(start)!;
        try{
            nint h=0;Until(()=>{foreach(var q in Process.GetProcessesByName("msedge"))if(!before.Contains(q.Id) && q.MainWindowTitle.Contains("Long page"))h=q.MainWindowHandle;return h!=0;},30000);
            Check(h!=0 && Until(()=>{lock(seen)return seen.Count>0;},10000),"Edge shows the long page and reports");if(h==0)return;
            Thread.Sleep(2500);SetCursorPos(500,450);Check(FrontOf(h),"Edge is in front");
            Reading(h);Ends(h);Slider(h);Zooming(h);
        }finally{foreach(var q in Process.GetProcessesByName("msedge"))if(!before.Contains(q.Id))try{q.Kill();}catch(Exception){}web.Close();}
    }
    static void Reading(nint h){
        var wait=new List<double>();var back=new List<double>();var on=new List<double>();
        using var g=new Going(h,"scroll slowly while I read");
        Thread.Sleep(2500);long t=Utc;double slow=Pace(t-1500,t,s=>s.Y);var frames=Since(t-1500);
        double jump=frames.Zip(frames.Skip(1),(a,b)=>Math.Abs(b.Y-a.Y)).DefaultIfEmpty(0).Max();
        Check(slow is >15 and <60,"The page scrolls slowly",$"{slow:0} points a second, {frames.Length/1.5:0} moves a second, largest move {jump:0.0} points");
        g.Say("faster");Thread.Sleep(1500);t=Utc;double fast=Pace(t-1000,t,s=>s.Y);g.Say("slower");Thread.Sleep(1500);t=Utc;double again=Pace(t-1000,t,s=>s.Y);
        Check(fast/slow is >1.4 and <2.1 && again/slow is >.7 and <1.35,"“Faster” and “slower” change the speed",$"{slow:0}, then {fast:0}, then {again:0} points a second");
        for(int i=0;i<10;i++){
            long at=g.Say("wait");Thread.Sleep(700);var late=Since(at);wait.Add(late.Length==0?0:late[^1].At-at);
            at=g.Say("go on");Thread.Sleep(700);on.Add(Since(at).FirstOrDefault() is {} first?first.At-at:9999);
            double y=Last().Y;at=g.Say("go back a little");Thread.Sleep(700);var s=Since(at);
            int turn=Enumerable.Range(0,s.Length).FirstOrDefault(n=>s[n].Y<(n==0?y:s[n-1].Y),-1);back.Add(turn<0?9999:s[turn].At-at);
        }
        Check(wait.Max()<400,"From “wait” until the page stands still",Times(wait));
        Check(on.Max()<250,"From “go on” until the page moves",Times(on));
        Check(back.Max()<250,"From “go back a little” until the page moves back",Times(back));
        g.Say("stop");Check(g.Ended().StartsWith("Stopped"),"“Stop” ends it",g.Ended());
    }
    static void Ends(nint h){
        using var other=new Other("--window","Another","1000","300","420","300","Yellow","plain");
        foreach(var (name,act) in new(string,Action)[]{("The mouse",()=>mouse_event(1,60,-45,0,0)),("Esc",()=>{keybd_event(27,1,0,0);Thread.Sleep(30);keybd_event(27,1,2,0);}),
            ("The scroll wheel",()=>mouse_event(0x800,0,0,unchecked(-120),0)),("Another window in front",()=>{SetForegroundWindow(other.Window);if(GetForegroundWindow()!=other.Window)other.Say("front");})}){
            var took=new List<double>();var said=new HashSet<string>();int moved=0;
            for(int i=0;i<8;i++){
                FrontOf(h);SetCursorPos(500,450);Thread.Sleep(300);using var g=new Going(h,"scroll slowly while I read");Thread.Sleep(900+37*i);
                long at=Utc;var watch=Stopwatch.StartNew();act();said.Add(g.Ended());took.Add(watch.ElapsedMilliseconds);
                Thread.Sleep(700);if(name!="The scroll wheel" && Since(at+500).Length>0)moved++;
            }
            Check(took.Max()<400 && moved==0 && !said.Any(s=>s.StartsWith("still") || s.StartsWith("error")),name+" ends it and the page stands still",Times(took)+$", still moving {moved} times, said: {string.Join(" / ",said)}");
        }
    }
    static void Slider(nint h){
        FrontOf(h);SetCursorPos(500,450);Thread.Sleep(400);var first=new List<double>();
        using var g=new Going(h,"drag the brightness slider until it looks right");
        Thread.Sleep(1200);g.Say("wait");Thread.Sleep(400);double a=Last().Slider;
        for(int i=0;i<6;i++){long at=g.Say(i%2==0?"a bit more":"back a little");Thread.Sleep(700);var s=Since(at);first.Add(s.Length==0?9999:s[0].At-at);}
        double b=Last().Slider;g.Say("perfect");
        Check(a>33 && Math.Abs(a-b)<1.1 && first.Max()<250 && g.Ended().Contains("left it"),"A slider in the page follows “a bit more” and “back a little”",$"30, then {a:0.0}, at the end {b:0.0}, from the word to the change: {Times(first)}");
    }
    static void Zooming(nint h){
        FrontOf(h);SetCursorPos(500,450);Thread.Sleep(400);double from=Last().Zoom;long at;
        using var g=new Going(h,"keep zooming in until I say stop");
        Thread.Sleep(2600);double bigger=Last().Zoom;at=g.Say("zoom out");Thread.Sleep(1800);double less=Last().Zoom;var turn=Since(at).FirstOrDefault(s=>s.Zoom<bigger);
        long turned=turn==null?-1:turn.At-at;at=g.Say("stop");string end=g.Ended();Thread.Sleep(900);bool still=Since(at+400).All(s=>s.Zoom==Last().Zoom);
        Check(bigger>from && less<bigger && still && end.StartsWith("Stopped"),"Zooming in, then out, then stop",$"{from:0.00}, {bigger:0.00}, {less:0.00}, turned after {turned} ms, {end}");
        keybd_event(17,0,0,0);keybd_event(0x30,0,0,0);keybd_event(0x30,0,2,0);keybd_event(17,0,2,0);
    }
    static void SlowVolume(){
        if(waveOutGetNumDevs()==0){Skip("The volume","this computer has no sound output");return;}
        using var main=new Other("--window","Sound","90","70","560","360","White","plain");Front(main);
        double Level()=>Actions.Volume.Current();
        Actions.Volume.Apply("set",50);Thread.Sleep(200);
        using var g=new Going(main.Window,"turn the volume down slowly");
        Thread.Sleep(2000);double a=Level();g.Say("stop");string end=g.Ended();double b=Level();Thread.Sleep(500);double c=Level();
        Check(a is >35 and <49 && Math.Abs(b-a)<3 && b==c && end.StartsWith("Stopped"),"The volume goes down slowly and stops",$"50, {a:0}, {c:0}, {end}");
    }
}
