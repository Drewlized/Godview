// Measures how evenly Godview's animations reach the displays. Silent. Uses the app's own source, unchanged, with empty settings of its own.
// It asks Windows when each new picture of the desktop was shown (desktop duplication), so every kind of drawing is measured the same way. No picture is read or kept.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using F=System.Windows.Forms;

namespace DrewOrbit;

internal static class Smoothness{
    static StreamWriter? file;
    internal static void Say(string s){Console.WriteLine(s);file?.WriteLine(s);file?.Flush();}
    internal static double Now=>Stopwatch.GetTimestamp()*1000d/Stopwatch.Frequency;

    // --- One watcher for each display
    internal sealed record Seen(double At,int Count,Rectangle[] Where);
    internal sealed class Eye:IDisposable{
        internal readonly string Name;internal readonly Rectangle At;internal readonly double Hertz;
        internal readonly ConcurrentQueue<Seen> All=new();
        readonly ID3D11Device device;readonly IDXGIOutput1 output;IDXGIOutputDuplication? copy;readonly Thread thread;volatile bool gone;internal string Problem="";
        internal Eye(IDXGIAdapter1 adapter,IDXGIOutput1 output){
            this.output=output;var d=output.Description;var r=d.DesktopCoordinates;At=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);Name=d.DeviceName;Hertz=Rate(Name);
            D3D11.D3D11CreateDevice(adapter,DriverType.Unknown,DeviceCreationFlags.BgraSupport,null!,out ID3D11Device? made).CheckError();device=made!;
            copy=output.DuplicateOutput(device);
            thread=new(Watch){IsBackground=true,Priority=ThreadPriority.Highest,Name="Eye"};thread.Start();
        }
        void Watch(){
            var moved=new OutduplMoveRect[256];var wet=new Vortice.RawRect[512];bool held=false;
            while(!gone){
                try{
                    if(held){copy!.ReleaseFrame();held=false;}
                    var got=copy!.AcquireNextFrame(200,out var info,out var resource);
                    if(got.Failure){if(got.Code==unchecked((int)0x887A0027))continue;got.CheckError();}
                    held=true;resource?.Dispose();if(info.LastPresentTime==0)continue;
                    var where=new List<Rectangle>();
                    if(info.TotalMetadataBufferSize>0){
                        while(moved.Length*24<info.TotalMetadataBufferSize){moved=new OutduplMoveRect[moved.Length*2];wet=new Vortice.RawRect[moved.Length*2];}
                        copy.GetFrameMoveRects((uint)moved.Length*24,moved,out uint moves);
                        for(int i=0;i<moves/24;i++){var m=moved[i].DestinationRect;where.Add(Rectangle.FromLTRB(m.Left+At.X,m.Top+At.Y,m.Right+At.X,m.Bottom+At.Y));}
                        copy.GetFrameDirtyRects((uint)wet.Length*16,wet,out uint dirty);
                        for(int i=0;i<dirty/16;i++){var m=wet[i];where.Add(Rectangle.FromLTRB(m.Left+At.X,m.Top+At.Y,m.Right+At.X,m.Bottom+At.Y));}
                    }
                    All.Enqueue(new(info.LastPresentTime*1000d/Stopwatch.Frequency,(int)info.AccumulatedFrames,where.ToArray()));
                }catch(Exception e){
                    held=false;Problem=e.GetType().Name+" "+e.HResult.ToString("x");copy?.Dispose();copy=null;
                    // The desktop changed for a moment.
                    for(int i=0;i<20 && !gone && copy==null;i++){Thread.Sleep(100);try{copy=output.DuplicateOutput(device);}catch(Exception){}}
                    if(copy==null)return;
                }
            }
        }
        public void Dispose(){gone=true;thread.Join(1000);copy?.Dispose();device.Dispose();}
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Mode{
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;public ushort Spec,Driver,Size,Extra;public uint Fields;public int X,Y;public uint Turn,Fixed;public short Color,Duplex,YRes,TT,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Form;public ushort Log;public uint Bits;public int W,H;public uint Flags,Hertz,I1,I2,I3,I4,I5,I6,I7,I8;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string name,int which,ref Mode m);
    static double Rate(string name){var m=new Mode{Size=(ushort)Marshal.SizeOf<Mode>()};return EnumDisplaySettingsW(name,-1,ref m) && m.Hertz>1?m.Hertz:60;}
    internal static readonly List<Eye> Eyes=new();
    static void Open(){
        using var factory=DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for(uint a=0;factory.EnumAdapters1(a,out var adapter).Success;a++){
            for(uint o=0;adapter.EnumOutputs(o,out var output).Success;o++)
                try{var eye=new Eye(adapter,output.QueryInterface<IDXGIOutput1>());Eyes.Add(eye);Say($"display {eye.Name} {eye.At.Width}x{eye.At.Height} at {eye.At.X},{eye.At.Y}, {eye.Hertz} Hz, {adapter.Description1.Description}");}
                catch(Exception e){Say($"display {output.Description.DeviceName}: can't be watched, {e.GetType().Name} {e.HResult:x}");}
        }
    }

    // --- Own windows, so that a clock or a film elsewhere doesn't count
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    delegate bool Each(nint h,nint p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each e,nint p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out int id);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint h,uint a);
    static Rectangle[] Own(){
        var all=new List<Rectangle>();
        // Windows that hide from copies would not be seen by the watchers either.
        EnumWindows((h,_)=>{GetWindowThreadProcessId(h,out int id);if(id!=Environment.ProcessId || !IsWindowVisible(h))return true;
            SetWindowDisplayAffinity(h,0);GetWindowRect(h,out var r);var at=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);if(at.Width>7 && at.Height>7)all.Add(at);return true;},0);
        return all.ToArray();
    }
    internal static Dispatcher? Window;
    // --- One scene
    internal static async Task Scene(string name,Func<Task> play,double skip=0){
        foreach(var e in Eyes)e.All.Clear();
        var own=new ConcurrentDictionary<Rectangle,byte>();var waits=new ConcurrentBag<double>();using var end=new CancellationTokenSource();
        var look=new Thread(()=>{while(!end.IsCancellationRequested){foreach(var r in Own())own[r]=0;Thread.Sleep(25);}}){IsBackground=true};
        // How long a click would wait. One question at a time.
        var ask=new Thread(()=>{while(!end.IsCancellationRequested){double at=Now;try{if(Window!.InvokeAsync(()=>{},DispatcherPriority.Input).Task.Wait(3000))waits.Add(Now-at);else waits.Add(3000);}catch(Exception){}Thread.Sleep(8);}}){IsBackground=true};
        look.Start();ask.Start();
        using var me=Process.GetCurrentProcess();var cpu=me.TotalProcessorTime;double from=Now;
        try{await play();}catch(Exception e){Say($"{name}: ERROR {e.GetType().Name} {e.Message}");}
        double to=Now;end.Cancel();me.Refresh();double used=(me.TotalProcessorTime-cpu).TotalMilliseconds/(to-from);await Task.Delay(60);
        var w=waits.OrderBy(x=>x).ToArray();var line=new StringBuilder($"{name} | {to-from:0} ms | click waits {(w.Length==0?0:w[(int)(w.Length*.95)]):0} ms, at worst {(w.Length==0?0:w[^1]):0} | {used:0.0} cores");
        foreach(var e in Eyes){
            var mine=e.All.Where(s=>s.At>=from+skip && s.At<=to && (s.Where.Length==0 || s.Where.Any(r=>own.Keys.Any(o=>o.IntersectsWith(r))))).ToArray();
            if(mine.Length<5)continue;
            var gaps=new List<double>();int hidden=0;
            for(int i=1;i<mine.Length;i++){int n=Math.Clamp(mine[i].Count,1,50);hidden+=n-1;for(int k=0;k<n;k++)gaps.Add((mine[i].At-mine[i-1].At)/n);}
            // A stop of a quarter of a second or more is a pause between two movements, not a stutter. It is counted apart.
            int pauses=gaps.Count(g=>g>250);var s=gaps.Where(g=>g<=250).OrderBy(g=>g).ToArray();if(s.Length<4)continue;
            double beat=1000/e.Hertz,mid=s[s.Length/2];int uneven=s.Count(g=>Math.Abs(g-mid)>beat*.6);
            line.Append($"\n    {e.Name[^1]} at {e.Hertz} Hz: {1000/s.Average():0} pictures a second, usual gap {mid:0.0} ms ({mid/beat:0.0} beats), 95% {s[(int)(s.Length*.95)]:0.0}, 99% {s[(int)(s.Length*.99)]:0.0}, longest {s[^1]:0.0}, uneven {100d*uneven/s.Length:0}%{(pauses>0?$", {pauses} pauses":"")}{(hidden>0?$", {hidden} counted unseen":"")}");
        }
        Say(line.ToString());
    }

    // --- The graphics card
    internal static string Card(){
        try{
            using var p=Process.Start(new ProcessStartInfo("nvidia-smi","--query-gpu=temperature.gpu,utilization.gpu,clocks.gr,memory.used,memory.total,power.draw --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true});
            string s=p!.StandardOutput.ReadToEnd().Trim();p.WaitForExit(3000);return s.Split('\n')[0];
        }catch(Exception){return "";}
    }
    internal static bool Hot(){string s=Card();Say("card (heat, load %, MHz, memory used, all, watts): "+(s==""?"unknown":s));return int.TryParse(s.Split(',')[0],out int heat) && heat>=80;}

    // --- Godview's own AI, from where it is installed. Started here, ended here.
    static Process? ai;static HttpClient? http;static readonly CancellationTokenSource quiet=new();
    internal static bool StartAi(string models){
        try{
            var exe=Directory.EnumerateFiles(models,"llama-server.exe",SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
            var model=Directory.EnumerateFiles(models,"*.gguf",SearchOption.AllDirectories).Select(f=>new FileInfo(f)).Where(f=>!f.Name.Contains("mmproj",StringComparison.OrdinalIgnoreCase) && !f.Name.Contains("-of-") && f.Length is >1L<<30 and <8L<<30).OrderByDescending(f=>f.Length).FirstOrDefault();
            if(exe==null || model==null){Say("AI: not installed in "+models);return false;}
            using var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
            ai=Process.Start(new ProcessStartInfo(exe,$"--host 127.0.0.1 --port {port} -m \"{model.FullName}\" -c 8192 -np 1 -ngl 99 --offline -t 6"){WorkingDirectory=Path.GetDirectoryName(exe)!,CreateNoWindow=true,UseShellExecute=false})!;
            try{ai.PriorityClass=ProcessPriorityClass.BelowNormal;}catch(Exception){}
            http=new(new HttpClientHandler{UseProxy=false}){BaseAddress=new($"http://127.0.0.1:{port}/"),Timeout=TimeSpan.FromSeconds(60)};Say($"AI: {model.Name}, {model.Length/1e9:0.0} GB");return true;
        }catch(Exception e){Say("AI: did not start, "+e.Message);return false;}
    }
    internal static async Task<bool> AiReady(){
        for(int i=0;i<300 && ai is {HasExited:false};i++){try{if((await http!.GetAsync("health")).IsSuccessStatusCode)return true;}catch(HttpRequestException){}await Task.Delay(100);}
        Say("AI: not ready");return false;
    }
    internal static void AiTalks()=>_=Task.Run(async()=>{
        while(!quiet.IsCancellationRequested)try{
            using var body=new StringContent("{\"prompt\":\"Write a very long story about a river and everyone who lives beside it.\",\"n_predict\":400,\"ignore_eos\":true,\"cache_prompt\":false}",Encoding.UTF8,"application/json");
            (await http!.PostAsync("completion",body,quiet.Token)).Dispose();
        }catch(Exception e){if(!quiet.IsCancellationRequested)Say("AI: "+e.GetType().Name);await Task.Delay(300);}
    });
    static void StopAi(){quiet.Cancel();try{if(ai is {HasExited:false})ai.Kill(true);}catch(Exception){}}

    [STAThread] static int Main(string[] args){
        string result=args.FirstOrDefault(a=>!a.StartsWith('-'))??Path.Combine(AppContext.BaseDirectory,"result.txt");bool alone=args.Contains("--no-ai");
        file=new(result,false,new UTF8Encoding(false));
        F.Application.SetHighDpiMode(F.HighDpiMode.PerMonitorV2);
        string models=args.FirstOrDefault(a=>a.StartsWith("--models="))?[9..]??AppPaths.Models;
        string own=Path.Combine(Path.GetTempPath(),"godview-smooth-"+Guid.NewGuid().ToString("N"));AppPaths.UseIsolatedLocalDataRoot(own);
        Say($"Godview smoothness, {DateTime.Now:yyyy-MM-dd HH:mm}, {Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(AppContext.BaseDirectory+"x")))}");
        if(OpeningStage.Hindered(false) is {} why){Say("NOT STARTED: "+why);return 2;}
        if(Hot()){Say("NOT STARTED: the card is hot");return 2;}
        Open();F.Application.EnableVisualStyles();
        var app=new System.Windows.Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};int code=0;
        void End(int c){StopAi();try{Directory.Delete(own,true);}catch(Exception){}Say("done");Environment.Exit(c);}
        app.DispatcherUnhandledException+=(_,e)=>{Say("ERROR "+e.Exception);e.Handled=true;};
        app.Startup+=async(_,_)=>{Window=app.Dispatcher;try{await Popup.Smooth(alone?null:models);}catch(Exception e){Say("ERROR "+e);code=1;}End(code);};
        // It may never hang the computer, and it goes when a game or a full-screen program comes.
        new Thread(()=>{Thread.Sleep(TimeSpan.FromSeconds(170));Say("STOPPED: it took too long");End(9);}){IsBackground=true}.Start();
        app.Run();return 0;
    }
}
public partial class Popup{
    internal static async Task Smooth(string? models){
        Directory.CreateDirectory(Folder);var p=new Popup();p.Opacity=0;p.Show();await Task.Delay(5000);
        p.Opacity=1;p.openingChoice=p.openingChoice with{Sound=false,Start="none"};
        if(p.ReducedMotion){Smoothness.Say("animations are off in Windows, so Godview's switch for that is set to off here");p.FollowWindowsMotion.IsChecked=false;}
        Smoothness.Say("less motion "+p.ReducedMotion);
        p.SetMini(true);await Task.Delay(500);
        await p.Round("");
        if(models!=null && !Smoothness.Hot() && Smoothness.StartAi(models)){
            await Smoothness.Scene("opening while the AI loads",()=>p.PlayOne("threads"));
            if(await Smoothness.AiReady()){Smoothness.AiTalks();await Task.Delay(1500);await p.Round(" while the AI writes");}
        }
        Smoothness.Hot();
    }
    async Task PlayOne(string id){var stage=PlayOpening(Openings.All.First(o=>o.Id==id),false);ShowWithOpening(stage);await Task.WhenAny(stage.Over,Task.Delay(14000));Smoothness.Say("  "+stage.Note);opening=null;}
    async Task Round(string how){
        await Smoothness.Scene("nothing moves"+how,()=>Task.Delay(1000));
        await Smoothness.Scene("opening"+how,()=>PlayOne("threads"));await Task.Delay(500);
        foreach(string style in how==""?new[]{"line","liquid","tiles"}:new[]{"line"}){
            openingChoice=openingChoice with{Menu=style};
            for(int i=0;i<(style=="line"?2:1);i++){
                await Smoothness.Scene($"menu opens, {style}"+how,async()=>{Reveal(false);await Task.Delay(900);});
                await Smoothness.Scene($"menu closes, {style}"+how,async()=>{SetMini(true);await Task.Delay(900);});
            }
        }
        openingChoice=openingChoice with{Menu="line"};
        await Smoothness.Scene("settings open"+how,async()=>{ShowPanel("");await Task.Delay(700);});panel?.Leave(true);await Task.Delay(300);
        await Smoothness.Scene("orb listens"+how,async()=>{State(1,"Listening");await Task.Delay(2500);State(0);});
        await Smoothness.Scene("orb thinks"+how,async()=>{State(2,"Working");await Task.Delay(2500);State(0);});await Task.Delay(1500);
        if(how=="")await Smoothness.Scene("light around the displays"+how,async()=>{listeningGlow.Sync(true,false,false,null);await Task.Delay(2500);listeningGlow.Sync(false,false,false,null);});
        foreach(string look in how==""?new[]{"Trail","Ink"}:new[]{"Ink"}){
            replyChoice=replyChoice with{Look=look};
            await Smoothness.Scene("reply "+look+how,async()=>{FloatReply("The river is about 6,650 kilometers long and runs through eleven countries before it reaches the sea near Alexandria.",true);await Task.Delay(3500);});
            floating?.Drop();await Task.Delay(400);
        }
    }
}
