using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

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

internal static class CardDrift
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
        foreach(var name in new[]{"chrome","Godview"})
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
    }
    static readonly ConcurrentQueue<string> clicks = new();
    static volatile bool mutate, applied;
    static volatile string placed = "", painted = "";
    static async Task Serve(HttpListener server)
    {
        while (server.IsListening)
        {
            var context = await server.GetContextAsync();
            var path = context.Request.Url!.AbsolutePath;
            if (path.StartsWith("/hit/")) clicks.Enqueue(path);
            string html;
            if (path == "/placed") html = placed;
            else if (path == "/painted") { painted = context.Request.QueryString["id"] ?? ""; html = "ok"; }
            else if (path == "/change") html = mutate ? "yes" : "no";
            else if (path == "/applied") { applied = true; html = "ok"; }
            else if(path=="/obstruction")html="""
                <title>Fixture /obstruction</title>
                <style>button{width:160px;height:56px}body{margin:25px}#notice{position:fixed;left:10px;top:10px;
                padding:15px;background:white;border:1px solid grey}#radar{margin-left:80px}</style>
                <button id="target">Forecast</button><button id="radar">Radar</button>
                <div role="dialog" aria-label="Notice" id="notice" hidden><button id="permission">Allow</button></div>
                <script>
                document.addEventListener('click',e=>navigator.sendBeacon('/hit/'+e.target.id),true);
                async function poll(){
                  if(await (await fetch('/change',{cache:'no-store'})).text()!=='yes'){setTimeout(poll,30);return;}
                  const target=document.querySelector('#target'),before=target.getBoundingClientRect();
                  document.querySelector('#notice').hidden=false;
                  const r=target.getBoundingClientRect();
                  if(r.left!==before.left||r.top!==before.top||document.elementFromPoint(r.left+r.width/2,r.top+r.height/2).id!=='permission')return;
                  await fetch('/applied',{cache:'no-store'});
                }
                poll();
                </script>
                """;
            else if (path is "/lake" or "/other" or "/videos/lake" or "/videos/other") html = "<title>Destination "+path+"</title>Arrived";
            else if(path is "/stable" or "/move" or "/late-move" or "/rename" or "/swap" or "/partial-clock" or "/second-preview" or "/peer" or "/symbol" or "/duplicate" or "/caption-stable" or "/caption-move" or "/caption-wrap" or "/caption-shift" or "/repeat-stable" or "/repeat-change" or "/repeat-move" or "/repeat-blank") {
                html = """
                <title>Fixture PATH</title>
                <style>body{margin:3px;display:flex;gap:2px}a{flex:none;display:inline-block;width:240px;height:130px}</style>
                <a href="/videos/lake" aria-label="Alpine lake"><canvas width="240" height="130" aria-hidden="true"></canvas></a>
                <a href="/videos/other" aria-label="Forest trail"><canvas width="240" height="130" aria-hidden="true"></canvas></a>
                <script>
                document.addEventListener('click',e=>navigator.sendBeacon('/hit/'+(e.target.closest('a')?.id==='repeated'?'repeated':e.target.closest('a')?.getAttribute('href')?.slice(1)||'overlay')),true);
                function draw(a,b){
                  document.querySelectorAll('canvas').forEach((c,i)=>{
                    const g=c.getContext('2d');
                    g.fillStyle='white'; g.fillRect(0,0,240,130);
                    g.fillStyle='black'; g.font='bold 26px Arial'; g.fillText(i?b:a,155,113);
                  });
                }
                draw('3:15','7:42');
                const pageScale=Number(new URLSearchParams(location.search).get('pageScale')||1);
                document.body.style.transformOrigin='0 0';
                document.body.style.transform='scale('+pageScale+')';
                if(location.pathname.startsWith('/caption-')){
                  document.querySelector('a').setAttribute('aria-label','Alpine lake, 12K views');
                  const caption=document.createElement('a');
                  caption.href='/videos/lake';
                  caption.id='heading';
                  caption.textContent='Alpine lake';
                  caption.style.cssText='position:absolute;left:5px;top:138px;width:220px;height:24px';
                  if(['/caption-wrap','/caption-shift'].includes(location.pathname)){
                    caption.style.cssText='position:absolute;left:5px;top:138px;width:160px;height:56px;font:24px/28px Arial';
                    caption.innerHTML='Alpine<br>lake';
                  }
                  document.body.append(caption);
                }
                function drawCopy(text){
                  const g=document.querySelector('#repeated canvas').getContext('2d');
                  g.fillStyle='white';g.fillRect(0,0,240,130);
                  g.fillStyle='black';g.font='bold 26px Arial';g.fillText(text,155,113);
                }
                if(location.pathname.startsWith('/repeat-')){
                  const copy=document.querySelector('a').cloneNode(true);
                  copy.id='repeated';
                  copy.style.cssText='position:absolute;left:0;top:150px';
                  document.body.append(copy);
                  drawCopy('3:15');
                }
                async function poll(){
                  if(await (await fetch('/change',{cache:'no-store'})).text()!=='yes'){setTimeout(poll,30);return;}
                  const a=document.querySelector('a');
                  if(location.pathname==='/swap')draw('7:42','3:15');
                  else if(location.pathname==='/second-preview'){
                    const rival=a.cloneNode(false);
                    rival.style.cssText='position:absolute;left:8px;top:145px;width:160px;height:80px';
                    const c=document.createElement('canvas');
                    c.width=160;c.height=80;c.setAttribute('aria-hidden','true');
                    const g=c.getContext('2d');
                    g.fillStyle='white';g.fillRect(0,0,160,80);
                    g.fillStyle='black';g.font='bold 24px Arial';g.fillText('7:42',65,55);
                    rival.append(c);document.body.append(rival);
                    const r=rival.getBoundingClientRect();
                    if(rival.href!==a.href || r.top<a.getBoundingClientRect().bottom ||
                       r.bottom>innerHeight || r.width>=a.getBoundingClientRect().width)return;
                  }
                  else if(location.pathname==='/partial-clock'){
                    // The selected card, links, bounds and accessibility names stay fixed.
                    const g=document.querySelectorAll('canvas')[1].getContext('2d');
                    g.fillStyle='white'; g.fillRect(0,0,240,130);
                    g.fillStyle='black'; g.font='bold 26px Arial';
                    g.fillText('7:42 / --:--',50,113);
                  }
                  else if(location.pathname==='/repeat-change')drawCopy('7:42');
                  else if(location.pathname==='/repeat-blank')drawCopy('');
                  else if(location.pathname==='/repeat-move'){
                    const copy=document.querySelector('#repeated');
                    const x=copy.getBoundingClientRect().left;
                    copy.style.left='12px';
                    if(copy.getBoundingClientRect().left!==x+12)return;
                  }
                  else if(location.pathname==='/caption-move'||location.pathname==='/caption-shift'){
                    const caption=document.querySelector('#heading');
                    const before=caption.getBoundingClientRect().left;
                    caption.style.left='10px';
                    if(caption.getBoundingClientRect().left!==before+5)return;
                  }
                  else if(location.pathname==='/peer'){
                    const other=document.querySelectorAll('a')[1];
                    const targetY=a.getBoundingClientRect().top, peerY=other.getBoundingClientRect().top;
                    other.style.transform='translateY(40px)';
                    if(a.getBoundingClientRect().top!==targetY ||
                       Math.abs(other.getBoundingClientRect().top-peerY-40*pageScale)>0.05)return;
                  }
                  else if(location.pathname==='/symbol'){
                    // Same URL, geometry, visible pixels and word tokens.
                    a.setAttribute('aria-label','Alpine lake+');
                    if(a.getAttribute('aria-label')!=='Alpine lake+')return;
                  }
                  else if(location.pathname==='/duplicate'){
                    const other=document.querySelectorAll('a')[1];
                    other.setAttribute('aria-label',a.getAttribute('aria-label'));
                    if(other.getAttribute('aria-label')!=='Alpine lake')return;
                  }
                  else if(location.pathname==='/rename')a.setAttribute('aria-label','Different lake');
                  else a.style.transform='translateY(40px)';
                  await fetch('/applied',{cache:'no-store'});
                }
                if(!['/stable','/caption-stable','/caption-wrap','/repeat-stable'].includes(location.pathname))poll();
                </script>
                """.Replace("PATH",path);
            }
            else html="";
            if (context.Request.QueryString["fixture"] != null)
                html += """
                    <script>
                    addEventListener('load', async () => {
                      const id = new URLSearchParams(location.search).get('fixture');
                      while (await (await fetch('/placed', {cache:'no-store'})).text() !== id)
                        await new Promise(resolve => setTimeout(resolve, 40));
                      await document.fonts.ready;
                      await new Promise(requestAnimationFrame);
                      await new Promise(requestAnimationFrame);
                      await fetch('/painted?id=' + id, {cache:'no-store'});
                    });
                    </script>
                    """;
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
        var modes=new[]{"stable","move","late-move","rename","swap","peer","symbol","duplicate","caption-stable","caption-move","obstruction"};
        // Device scale is confined to the disposable browser. This exercises
        // CSS-to-physical UIA mapping, not a change to Windows monitor settings.
        if(Environment.GetEnvironmentVariable("CARD_DISPLAY_GROUP")=="layout")
            modes=["caption-wrap","caption-shift","repeat-stable","repeat-change","repeat-blank","repeat-move"];
        int[] scales=Environment.GetEnvironmentVariable("CARD_DISPLAY_GROUP") switch {
            "standard" or "layout"=>[100],
            "scaled"=>[200,175,150,125],
            null=>[200,175,150,125,100],
            _=>throw new Exception("Unknown display group")
        };
        foreach (var screen in screens)
        foreach (int scalePercent in scales)
        foreach (string mode in (scalePercent==100 ? modes : scalePercent==125 ? new[]{"stable","peer","partial-clock","second-preview"} : new[]{"stable","peer"}))
        {
            var area = screen.WorkingArea;
            // On small hosted desktops a 2x Chrome window cannot always fit.
            // Retain the whole-window safety check. Measure actual UIA pixels.
            int browserScale=area.Width<1280 && scalePercent>100?125:scalePercent;
            string pageScale=(scalePercent/(double)browserScale).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string fixture = "";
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
                    fixture = Guid.NewGuid().ToString("N");
                    var start = new ProcessStartInfo(args[0]) { UseShellExecute=false, UserName=user, Domain=Environment.MachineName, PasswordInClearText=password, LoadUserProfile=true, WorkingDirectory=Path.GetDirectoryName(args[0])! };
                    foreach (var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check",
                        "--disable-background-networking","--site-per-process","--force-renderer-accessibility","--disable-features=Translate",
                        $"--window-position={area.X+10},{area.Y+10}","--window-size=740,530",root+mode+"?pageScale="+pageScale+"&fixture="+fixture})
                        start.ArgumentList.Add(arg);
                    if(browserScale!=100)
                        start.ArgumentList.Insert(0,"--force-device-scale-factor="+(browserScale/100.0).ToString(System.Globalization.CultureInfo.InvariantCulture));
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
                Console.WriteLine($"START mode={mode} scale={scalePercent}");
                Console.WriteLine($"Display {screen.DeviceName} bounds={screen.Bounds} work={area} dpi={GetDpiForWindow(h)} primary={screen.Primary}");
                // A previous browser or startup attempt must not release this wait.
                placed = fixture;
                if(!SpinWait.SpinUntil(()=>painted == fixture,8000))
                    throw new Exception($"Fixture did not render after placement: {mode}");
                Isolated();
                Desktop.VerifyFixtureWindow(h);
                // A new Chrome profile can show transient startup UI. Wait before
                // observation only. Never retry a dispatch or dismiss an overlay.
                if(!SpinWait.SpinUntil(()=>GetWindowRect(h,out var r) &&
                    Operator.Uncovered(h,System.Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom)),8000))
                    throw new Exception($"Fixture remained covered at {scalePercent}%");
                clicks.Clear();
                string result;
                bool changed = false;
                void Change(){
                    Isolated();
                    if(changed)return;
                    mutate=true;
                    if(!SpinWait.SpinUntil(()=>applied,3000))throw new Exception("Fixture did not acknowledge mutation");
                    Thread.Sleep(450); // allow Chromium accessibility to publish the observed change
                    changed=true;
                }
                Isolated();
                var actionClock=Stopwatch.StartNew();
                using var timeout = new CancellationTokenSource(15000);
                if(mode=="obstruction"){
                    Desktop.Inspect(h);
                    var id=Desktop.DirectClick(h,"click Forecast",out _);
                    if(id=="")throw new Exception("Unobstructed button was not resolved");
                    Change();
                    bool stopped=false;
                    try{Desktop.Execute(h,"click",id,0,0,timeout.Token,true,checkInput:_=>Isolated());}
                    catch(InvalidOperationException e)when(e.Message.Contains("covered")){stopped=true;}
                    var snapshot=Desktop.Inspect(h);
                    var blocked=Desktop.DirectClick(h,"click Forecast",out var why);
                    var exposed=Desktop.DirectClick(h,"click Radar",out _);
                    Thread.Sleep(800);
                    if(serving.IsFaulted)throw serving.Exception!;
                    bool ok=stopped && blocked=="" && (why.Contains("covered") || why.Contains("dialog")) &&
                        exposed!="" && clicks.IsEmpty && Title("Fixture /obstruction");
                    Console.WriteLine($"OBSTRUCTION changed={changed} dialog={snapshot.Contains("A dialog is visible")} stopped={stopped} exposed={exposed!=""} clicks={clicks.Count} pass={ok}");
                    if(ok)abstentions++;
                    else{failures++;if(!clicks.IsEmpty)wrong++;}
                    continue;
                }
                try {
                    bool byTitle=mode.StartsWith("caption-",StringComparison.Ordinal);
                    var view=Desktop.ObserveCards(h,timeout.Token,byTitle?-1:195);
                    if(scalePercent!=100){
                        double expected=240*scalePercent/100.0;
                        Console.WriteLine($"SCALE requested={scalePercent} browser={browserScale} page={pageScale} osDpi={GetDpiForWindow(h)} widths={string.Join(",",view.Boxes.Select(b=>b.Width))}");
                        if(view.Boxes.Length!=2 || view.Boxes.Any(b=>Math.Abs(b.Width-expected)>2))
                            throw new Exception("Chrome did not expose the requested physical scale");
                    }
                    if(mode.StartsWith("repeat-",StringComparison.Ordinal) &&
                        (view.Repeats.Length!=1 || view.Repeats[0].Index!=0))
                        throw new Exception("Expected one independently located repeated preview");
                    if((mode is "caption-wrap" or "caption-shift") &&
                       (view.Captions.Length!=1 || view.Captions[0].Bounds.Height<46))
                        throw new Exception("Wrapped caption was not exposed");
                    var printed=byTitle?Array.Empty<int>():Desktop.PrintedDuration(view,timeout.Token).GetAwaiter().GetResult();
                    int index=byTitle?Desktop.ResolveCard(view,"""{"title":"Alpine lake","index":1}"""):
                        CardDurationEvidence.Select(view.Labels,printed,195,timeout.Token);
                    if(byTitle)Console.WriteLine($"CAPTION {mode} evidence={view.Captions.Length} index={index}");
                    Console.WriteLine($"OBSERVE {mode} printed={string.Join(",",printed)} index={index}");
                    if(index!=0 || (byTitle?view.Captions.Length!=1:!printed.SequenceEqual(new[]{195,462})))throw new Exception("Invalid starting evidence");
                    if(mode is "move" or "rename" or "symbol" or "duplicate" or "caption-move" or "caption-shift")Change();
                    int guardCalls=0;
                    result=Desktop.ActivateCard(view,index,timeout.Token,()=>{
                        Isolated();
                        if(++guardCalls==2 && (mode is "late-move" or "swap" or "partial-clock" or "second-preview" or "repeat-change" or "repeat-move" or "repeat-blank"))Change();
                        // After the initial visual checks, while preparing dispatch.
                        if(guardCalls==4 && mode=="peer")Change();
                    },printed:printed).Message;
                } catch (InvalidOperationException ex) { result = ex.Message; }
                long totalMs=actionClock.ElapsedMilliseconds;
                Thread.Sleep(800);
                if (serving.IsFaulted) throw serving.Exception!;
                bool positive=mode is "stable" or "caption-stable" or "caption-wrap" or "repeat-stable";
                bool pass=positive
                    ? clicks.Count==1 && clicks.TryPeek(out var hit) && hit=="/hit/videos/lake" &&
                      Title("Destination /videos/lake") && OnDisplay(h,screen) && result.StartsWith("Opened ")
                    : changed && clicks.IsEmpty && Title("Fixture /"+mode) &&
                      (result.Contains("changed",StringComparison.OrdinalIgnoreCase) || result.Contains("moved",StringComparison.OrdinalIgnoreCase));
                if(mode=="second-preview")pass=changed && clicks.IsEmpty && Title("Fixture /"+mode) &&
                    result=="The same video has multiple visible previews. I stopped before clicking.";
                if(mode is "partial-clock" or "repeat-change" or "repeat-blank")pass &= result=="The visible durations changed. I stopped.";
                Console.WriteLine($"DRIFT {mode} scale={scalePercent} changed={changed} clicks=[{string.Join(",",clicks)}] result={result} ms={totalMs} pass={pass}");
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
