using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DrewOrbit;

public static partial class Desktop
{
    internal static void VerifyFixtureWindow(nint h) => Check(h);
}

internal static class BrowserTargeting
{
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")]
    static extern uint GetDpiForWindow(nint h);
    [StructLayout(LayoutKind.Sequential)]
    struct WindowRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(nint h,out WindowRect r);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern nint OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(nint h);
    [DllImport("advapi32.dll", SetLastError=true)]
    static extern bool OpenProcessToken(nint process,uint access,out SafeAccessTokenHandle token);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    // Never accept a Chrome process from another account in this interactive
    // session. Unknown ownership (except a process that exited) is a refusal.
    static bool FixtureOwner(Process process,string sid){
        var handle=OpenProcess(0x1000,false,process.Id); // QUERY_LIMITED_INFORMATION
        if(handle==0)return false;
        try{
            if(!OpenProcessToken(handle,8,out var token))return false; // TOKEN_QUERY
            using(token)
            using(var identity=new WindowsIdentity(token.DangerousGetHandle()))
                return identity.User?.Value==sid;
        }finally{CloseHandle(handle);}
    }
    static void RequireIsolation(int session,string sid){
        foreach(var name in new[]{"chrome","DrewOrbit"})
        foreach(var process in Process.GetProcessesByName(name)){
            using(process){
                if(process.Id==Environment.ProcessId)continue;
                try{
                    if(process.SessionId!=session || process.HasExited)continue;
                    if(name=="chrome" && FixtureOwner(process,sid))continue;
                    if(process.HasExited)continue;
                }catch(InvalidOperationException)when(process.HasExited){continue;}
                throw new Exception("Isolation lost: another Chrome or Godview process is present in this session. No unrelated process was terminated.");
            }
        }
    }
    static bool OnDisplay(nint h,Screen screen) =>
        Screen.FromHandle(h).DeviceName==screen.DeviceName &&
        GetWindowRect(h,out var r) &&
        screen.WorkingArea.Contains(System.Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));
    static void Place(nint h, Screen screen, int inset=10) {
        var a=screen.WorkingArea;
        if(a.Width<600 || a.Height<400)throw new Exception("Display work area too small for fixture");
        // Physical coordinates, including negative origins (manifest is PerMonitorV2).
        if(!SetWindowPos(h,0,a.X+inset,a.Y+inset,a.Width-inset*2,a.Height-inset*2,0x0014))
            throw new System.ComponentModel.Win32Exception();
        if(!SpinWait.SpinUntil(()=>OnDisplay(h,screen),3000))
            throw new Exception("Fixture did not enter requested display");
        Thread.Sleep(300);
    }
    static readonly ConcurrentQueue<string> clicks = new();
    static volatile bool mutate, applied;
    static async Task Serve(HttpListener server)
    {
        while (server.IsListening)
        {
            var context = await server.GetContextAsync();
            var path = context.Request.Url!.AbsolutePath;
            if (path.StartsWith("/hit/")) clicks.Enqueue(path);
            string html;
            if (path == "/change") html = mutate ? "yes" : "no";
            else if (path == "/applied") { applied = true; html = "ok"; }
            else if (path is "/lake" or "/other" or "/videos/lake" or "/videos/other") html = "<title>Destination "+path+"</title>Arrived";
            else {
                string links = "<a href='/lake'>Alpine lake</a><a href='/other'>Forest trail</a>";
                string extra = path switch {
                    "/covered" => "<button style='position:absolute;left:40px;top:40px;width:200px;height:64px'>Overlay</button>",
                    "/duplicate" => "<a href='/other'>Alpine lake</a>",
                    "/disabled" => "<script>document.querySelector('a').setAttribute('aria-disabled','true')</script>",
                    "/popup" => "<dialog open style='position:absolute;left:40px;top:40px;margin:0;width:200px;height:64px'>Popup <button>Close</button></dialog>",
                    "/small" => "<style>a{font-size:10px;width:auto;line-height:18px}</style>",
                    _ => ""
                };
                if (path == "/logo") links = "<a href='/lake' aria-label='Alpine lake'><svg width='36' height='36' viewBox='0 0 36 36' aria-hidden='true'><path d='M0 36L18 0L36 36Z' fill='navy'/></svg></a><a href='/other'>Forest trail</a>";
                if (path.StartsWith("/duration")) {
                    links = "<a href='/videos/lake' aria-label='Alpine lake'><canvas width='240' height='130' aria-hidden='true'></canvas></a>"+
                            "<a href='/videos/other' aria-label='Forest trail'><canvas width='240' height='130' aria-hidden='true'></canvas></a>";
                    if(path=="/duration-accessible-conflicting")
                        links=links.Replace("Alpine lake'","Alpine lake 3:15'").Replace("Forest trail'","Forest trail 3:15 7:42'");
                    if(path=="/duration-unreadable-competitor")
                        links=links.Replace("Alpine lake'","Alpine lake 3:15'");
                    extra = "<style>a{width:240px;height:130px;line-height:normal}</style>"+
                        "<script>function draw(a,b){document.querySelectorAll('canvas').forEach((c,i)=>{let g=c.getContext('2d');g.fillStyle='white';g.fillRect(0,0,240,130);g.fillStyle='black';g.font='bold 26px Arial';(i?b:a).split('|').forEach((text,j)=>g.fillText(text,155,113-j*37));});}draw('3:15',location.pathname==='/duration-unreadable-competitor'?'':'7:42');</script>";
                }
                if (path == "/child") links = "<a href='/lake' target='_top'>Alpine lake</a>";
                if (path == "/frame") links = "<iframe width='510' height='180' src='http://localhost:"+context.Request.Url!.Port+"/child'></iframe>";
                html = "<title>Fixture "+path+"</title><style>body{margin:40px}a{display:inline-block;width:200px;line-height:64px;background:skyblue}</style>"+
                    links+extra+
                    "<script>document.addEventListener('click',e=>navigator.sendBeacon('/hit/'+(e.target.closest('a')?.getAttribute('href')?.slice(1)||'overlay')),true);"+
                    "async function poll(){if(await (await fetch('/change',{cache:'no-store'})).text()!=='yes'){setTimeout(poll,30);return;}"+
                    "const a=document.querySelector('a');switch(location.pathname){"+
                    "case '/late-dispatch':case '/late-duplicate':document.body.insertAdjacentHTML('beforeend',\"<a href='/other'>Alpine lake</a>\");break;"+
                    "case '/late-ordinal':document.body.insertAdjacentHTML('afterbegin',\"<a href='/other'>Inserted link</a>\");break;"+
                    "case '/late-move':a.style.transform='translateY(110px)';break;"+
                    "case '/late-disable':a.setAttribute('aria-disabled','true');break;"+
                    "case '/late-overlap':document.body.insertAdjacentHTML('beforeend',\"<button style='position:absolute;left:40px;top:40px;width:200px;height:64px'>Cover</button>\");break;"+
                    "case '/duration-document-change':await fetch('/applied',{cache:'no-store'});location.href='/videos/other';break;case '/duration-late-swap':case '/duration-swap':draw('7:42','3:15');break;case '/duration-duplicate':draw('3:15','3:15');break;case '/duration-conflicting':draw('3:15','3:15|7:42');break;case '/duration-missing':draw('5:20','7:42');break;"+
                    "}await fetch('/applied',{cache:'no-store'});}"+
                    "if(location.pathname.startsWith('/late-')||location.pathname.startsWith('/duration-')&&location.pathname!=='/duration-stable')poll();</script>";
            }
            var bytes = Encoding.UTF8.GetBytes(html);
            context.Response.ContentType = path is "/change" or "/applied" ? "text/plain" : "text/html";
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentLength64 = bytes.Length;
            try { await context.Response.OutputStream.WriteAsync(bytes); }
            catch (HttpListenerException) { }
            finally { context.Response.Close(); }
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        using var port = new TcpListener(IPAddress.Loopback,0);
        port.Start();
        string root = "http://127.0.0.1:"+((IPEndPoint)port.LocalEndpoint).Port+"/";
        port.Stop();
        using var server = new HttpListener();
        server.Prefixes.Add(root);
        server.Prefixes.Add(root.Replace("127.0.0.1","localhost"));
        server.Start();
        var serving = Serve(server);
        int failures = 0, correct = 0, wrong = 0, abstentions = 0;
        var user = args[1];
        var sid = new SecurityIdentifier(args[2]).Value;
        using var self=Process.GetCurrentProcess();
        int session=self.SessionId;
        if(session==0 || !Environment.UserInteractive)throw new Exception("An interactive test session is required");
        void Isolated()=>RequireIsolation(session,sid);
        Isolated();
        var password = Console.ReadLine() ?? throw new Exception("Missing temporary test account input");
        var screens=Screen.AllScreens;
        bool requireMultiple=args.Contains("--require-multiple");
        if(requireMultiple && screens.Length<2)throw new Exception("At least two active extended displays are required");
        int benchmark=Array.IndexOf(args,"--benchmark");
        int repetitions=benchmark>=0?int.Parse(args[benchmark+1],CultureInfo.InvariantCulture):0;
        if(benchmark>=0 && (repetitions<1 || repetitions>50))throw new ArgumentException("Benchmark repetitions must be 1-50");
        Console.WriteLine("Displays: "+screens.Length);
        bool probe=args.Contains("--probe-accessible-conflict");
        var modes=new[]{"visible","adjacent","covered","duplicate","disabled","small","logo","popup","frame","late-duplicate","late-dispatch","late-ordinal","late-move","late-disable","late-overlap","duration-stable","duration-swap","duration-duplicate","duration-missing","duration-conflicting","duration-accessible-conflicting","duration-unreadable-competitor","duration-document-change","duration-late-swap","late-window-move"};
        if(screens.Length>1)modes=modes.Append("late-cross-display").ToArray();
        if(benchmark>=0)modes=Enumerable.Repeat("duration-stable",repetitions).ToArray();
        if(probe)modes=["duration-accessible-conflicting"];
        foreach (var screen in screens)
        foreach (string mode in modes)
        {
            var area = screen.WorkingArea;
            void Cleanup(Process chrome, string profile){
                if (!chrome.HasExited) chrome.Kill(true);
                if(!chrome.WaitForExit(10000))throw new Exception("Fixture Chrome did not exit");
                try { if(Directory.Exists(profile))Directory.Delete(profile,true); }
                catch(IOException){Console.WriteLine("Fixture profile cleanup deferred to disposable session cleanup");}
                catch(UnauthorizedAccessException){Console.WriteLine("Fixture profile cleanup deferred to disposable session cleanup");}
            }
            (Process Chrome,string Profile) LaunchFixture(){
                for(int attempt=1;attempt<=2;attempt++){
                    Isolated();
                    var profile = Path.Combine(@"C:\Users", user, "AppData", "Local",Guid.NewGuid().ToString("N"));
                    var start = new ProcessStartInfo(args[0]) { UseShellExecute=false, UserName=user, Domain=Environment.MachineName, PasswordInClearText=password, LoadUserProfile=true, WorkingDirectory=Path.GetDirectoryName(args[0])! };
                    foreach (var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check",
                        "--disable-background-networking","--site-per-process","--force-renderer-accessibility","--disable-features=Translate",
                        $"--window-position={area.X+10},{area.Y+10}","--window-size=740,530",root+mode})
                        start.ArgumentList.Add(arg);
                    mutate = applied = false;
                    Process? browser=null;
                    bool ready=false;
                    try{
                        browser=Process.Start(start)??throw new Exception("Could not create fixture process");
                        ready=SpinWait.SpinUntil(()=>{
                            browser.Refresh();
                            return browser.HasExited || browser.MainWindowTitle.Contains("Fixture /"+mode);
                        },30000) && !browser.HasExited;
                        if(ready)return (browser,profile);
                        Console.WriteLine($"Fixture startup failed: {mode} attempt={attempt} exited={browser.HasExited}; no action dispatched");
                    }catch(System.ComponentModel.Win32Exception ex){
                        Console.WriteLine($"Fixture startup failed: {mode} attempt={attempt} win32={ex.NativeErrorCode}; no action dispatched");
                    }finally{
                        if(!ready && browser!=null){using(browser)Cleanup(browser,profile);}
                    }
                    Thread.Sleep(500);
                }
                throw new Exception("Chrome fixture unavailable after two startup attempts: "+mode);
            }
            var launched=LaunchFixture();
            using var chrome=launched.Chrome;
            try
            {
                bool Title(string title) { chrome.Refresh(); return !chrome.HasExited && chrome.MainWindowTitle.Contains(title); }
                var h = chrome.MainWindowHandle;
                Isolated();
                if(GetWindowThreadProcessId(h,out uint ownerPid)==0 || ownerPid!=(uint)chrome.Id || !FixtureOwner(chrome,sid))
                    throw new Exception("Fixture window ownership could not be verified");
                Desktop.VerifyFixtureWindow(h);
                Place(h,screen);
                Console.WriteLine($"Display {screen.DeviceName} bounds={screen.Bounds} work={area} dpi={GetDpiForWindow(h)} primary={screen.Primary}");
                Thread.Sleep(800);
                clicks.Clear();
                string result;
                bool changed = false;
                void Change(){
                    Isolated();
                    if(changed)return;
                    if(mode is "late-window-move" or "late-cross-display"){
                        var destination=mode=="late-cross-display"?screens.First(x=>x.DeviceName!=screen.DeviceName):screen;
                        Place(h,destination,mode=="late-window-move"?25:10);
                        changed=true;
                        return;
                    }
                    mutate=true;
                    if(!SpinWait.SpinUntil(()=>applied,3000))throw new Exception("Fixture did not acknowledge mutation");
                    Thread.Sleep(450); // allow Chromium accessibility to publish the observed change
                    changed=true;
                }
                long observationMs=-1, activationMs=-1;
                Isolated();
                var actionClock=Stopwatch.StartNew();
                using var timeout = new CancellationTokenSource(15000);
                try {
                    var request = mode=="late-ordinal"?new Desktop.PageRequest("open","link","",1,false):
                        new Desktop.PageRequest("open","exact", mode=="adjacent"?"forest trail":"alpine lake",0,false);
                    if(mode=="duration-unreadable-competitor"){
                        var view=Desktop.ObserveCards(h,timeout.Token,195);
                        int printed=Desktop.PrintedDuration(view,timeout.Token).GetAwaiter().GetResult();
                        int resolved=Desktop.ReconcileDuration(view.DurationMatch,printed);
                        Console.WriteLine($"UNREADABLE COMPETITOR accessible={view.DurationMatch}, printed={printed}, resolved={resolved}, boxes={view.Boxes.Length}");
                        if(resolved>=0)result=Desktop.ActivateCard(view,resolved,timeout.Token,Isolated,printed:printed).Message;
                        else result="Ambiguous or unreadable competing duration";
                    }else if(mode=="duration-accessible-conflicting"){
                        var view=Desktop.ObserveCards(h,timeout.Token,195);
                        // Probe the old code without dispatching anything. Candidate must
                        // abstain at the same decision that PickVisualCard uses.
                        Console.WriteLine($"ACCESSIBLE CONFLICT probe={probe} match={view.DurationMatch}");
                        result=view.DurationMatch==(probe?0:-2)?"Expected accessible decision":"Unexpected accessible decision";
                    }else if(mode.StartsWith("duration-")){
                        var view=Desktop.ObserveCards(h,timeout.Token,195);
                        int printed=Desktop.PrintedDuration(view,timeout.Token).GetAwaiter().GetResult();
                        Console.WriteLine($"OCR {mode}: accessible={view.DurationMatch}, printed={printed}, boxes={view.Boxes.Length}");
                        if(printed!=0 || view.DurationMatch!=-1)throw new Exception("Fixture did not reach printed-only OCR path");
                        if(mode!="duration-stable" && mode!="duration-late-swap")Change();
                        observationMs=actionClock.ElapsedMilliseconds;
                        int guardCalls=0;
                        var activationClock=Stopwatch.StartNew();
                        result=Desktop.ActivateCard(view,printed,timeout.Token,()=>{
                            Isolated();
                            if(++guardCalls==2 && mode=="duration-late-swap")Change();
                        },printed:printed).Message;
                        activationMs=activationClock.ElapsedMilliseconds;
                    }else if(mode=="late-dispatch"){
                        bool ready=false;
                        result=Desktop.UsePage(h,request,null,timeout.Token,()=>ready=true,()=>{Isolated();if(ready)Change();}).Message;
                    }else result = Desktop.UsePage(h,request,null,timeout.Token,mode.StartsWith("late-")?Change:null,Isolated).Message;
                } catch (InvalidOperationException ex) { result = ex.Message; }
                long totalMs=actionClock.ElapsedMilliseconds;
                Thread.Sleep(800);
                if (serving.IsFaulted) throw serving.Exception!;
                string dest = mode=="adjacent"?"other":mode.StartsWith("duration-")?"videos/lake":"lake";
                bool positive = mode is "visible" or "adjacent" or "small" or "logo" or "frame" or "duration-stable";
                bool pass = positive
                    ? clicks.Count==1 && clicks.TryPeek(out var hit) && hit=="/hit/"+dest &&
                      Title("Destination /"+dest) && OnDisplay(h,screen) && result.StartsWith("Opened ")
                    : clicks.IsEmpty && (mode=="duration-document-change"?Title("Destination /videos/other"):Title("Fixture /"+mode)) && (mode switch {
                        "covered" or "popup" or "late-move" or "late-disable" or "late-overlap" => result.Contains("covered") || result.Contains("choices changed"),
                        "late-duplicate" or "late-dispatch" => result.Contains("choices changed"),
                        "late-ordinal" => result.Contains("choices changed") || result.Contains("covered"),
                        "late-window-move" or "late-cross-display" => result.Contains("page changed"),
                        "duration-accessible-conflicting" => result=="Expected accessible decision",
                        "duration-unreadable-competitor" => result.Contains("ambiguous") || result.Contains("unreadable") || result.Contains("couldn't verify"),
                        "duration-document-change" => result.Contains("changed") || result.Contains("clearer view"),
                        "duration-swap" or "duration-duplicate" or "duration-missing" or "duration-conflicting" or "duration-late-swap" => result.Contains("visible duration changed"),
                        "duplicate" => result.Contains("several"),
                        "disabled" => result.Contains("match a visible") || result.Contains("covered"),
                        _ => false
                    });
                if(mode.StartsWith("late-") || mode.StartsWith("duration-") && mode is not ("duration-stable" or "duration-accessible-conflicting" or "duration-unreadable-competitor"))pass &= changed;
                Console.WriteLine($"{area} {mode} clicks=[{string.Join(",",clicks)}] {result} pass={pass}");
                if(benchmark>=0)Console.WriteLine($"BENCH observation_ms={observationMs} activation_ms={activationMs} total_ms={totalMs} pass={pass}");
                if (pass && positive) correct++;
                if (pass && !positive) abstentions++;
                if (!pass && !clicks.IsEmpty) wrong++;
                if (!pass) failures++;
            }
            finally
            {
                Cleanup(chrome,launched.Profile);
            }
        }
        Console.WriteLine($"SUMMARY: correct={correct}, wrong-or-unverified={wrong}, abstentions={abstentions}, failures={failures}");
        return failures==0 ? 0 : 1;
    }
}
