using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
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
                    extra = "<style>a{width:240px;height:130px;line-height:normal}</style>"+
                        "<script>function draw(a,b){document.querySelectorAll('canvas').forEach((c,i)=>{let g=c.getContext('2d');g.fillStyle='white';g.fillRect(0,0,240,130);g.fillStyle='black';g.font='bold 26px Arial';g.fillText(i?b:a,155,113);});}draw('3:15','7:42');</script>";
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
                    "case '/duration-late-swap':case '/duration-swap':draw('7:42','3:15');break;case '/duration-duplicate':draw('3:15','3:15');break;case '/duration-missing':draw('5:20','7:42');break;"+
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
        var password = Console.ReadLine() ?? throw new Exception("Missing temporary test account input");
        Console.WriteLine("Displays: "+Screen.AllScreens.Length);
        foreach (var screen in Screen.AllScreens)
        foreach (string mode in new[]{"visible","adjacent","covered","duplicate","disabled","small","logo","popup","frame","late-duplicate","late-dispatch","late-ordinal","late-move","late-disable","late-overlap","duration-stable","duration-swap","duration-duplicate","duration-missing","duration-late-swap"})
        {
            var area = screen.WorkingArea;
            var profile = Path.Combine(@"C:\Users", user, "AppData", "Local",Guid.NewGuid().ToString("N"));
            var start = new ProcessStartInfo(args[0]) { UseShellExecute=false, UserName=user, Domain=Environment.MachineName, PasswordInClearText=password, LoadUserProfile=true, WorkingDirectory=Path.GetDirectoryName(args[0])! };
            foreach (var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check",
                "--disable-background-networking","--site-per-process","--force-renderer-accessibility","--disable-features=Translate",
                $"--window-position={area.X+10},{area.Y+10}","--window-size=740,530",root+mode})
                start.ArgumentList.Add(arg);
            mutate = applied = false;
            using var chrome = Process.Start(start)!;
            try
            {
                bool Title(string title) { chrome.Refresh(); return chrome.MainWindowTitle.Contains(title); }
                if (!SpinWait.SpinUntil(()=>Title("Fixture /"+mode),15000))
                    throw new Exception("Chrome fixture unavailable: "+mode);
                var h = chrome.MainWindowHandle;
                Desktop.VerifyFixtureWindow(h);
                if (Screen.FromHandle(h).DeviceName != screen.DeviceName) throw new Exception("Wrong display");
                Thread.Sleep(800);
                clicks.Clear();
                string result;
                bool changed = false;
                void Change(){
                    if(changed)return;
                    mutate=true;
                    if(!SpinWait.SpinUntil(()=>applied,3000))throw new Exception("Fixture did not acknowledge mutation");
                    Thread.Sleep(450); // allow Chromium accessibility to publish the observed change
                    changed=true;
                }
                using var timeout = new CancellationTokenSource(15000);
                try {
                    var request = mode=="late-ordinal"?new Desktop.PageRequest("open","link","",1,false):
                        new Desktop.PageRequest("open","exact", mode=="adjacent"?"forest trail":"alpine lake",0,false);
                    if(mode.StartsWith("duration-")){
                        var view=Desktop.ObserveCards(h,timeout.Token,195);
                        int printed=Desktop.PrintedDuration(view,timeout.Token).GetAwaiter().GetResult();
                        Console.WriteLine($"OCR {mode}: accessible={view.DurationMatch}, printed={printed}, boxes={view.Boxes.Length}");
                        if(printed!=0 || view.DurationMatch!=-1)throw new Exception("Fixture did not reach printed-only OCR path");
                        if(mode!="duration-stable" && mode!="duration-late-swap")Change();
                        int guardCalls=0;
                        result=Desktop.ActivateCard(view,printed,timeout.Token,()=>{
                            if(++guardCalls==2 && mode=="duration-late-swap")Change();
                        },printed:printed).Message;
                    }else if(mode=="late-dispatch"){
                        bool ready=false;
                        result=Desktop.UsePage(h,request,null,timeout.Token,()=>ready=true,()=>{if(ready)Change();}).Message;
                    }else result = Desktop.UsePage(h,request,null,timeout.Token,mode.StartsWith("late-")?Change:null).Message;
                } catch (InvalidOperationException ex) { result = ex.Message; }
                Thread.Sleep(800);
                if (serving.IsFaulted) throw serving.Exception!;
                string dest = mode=="adjacent"?"other":mode.StartsWith("duration-")?"videos/lake":"lake";
                bool positive = mode is "visible" or "adjacent" or "small" or "logo" or "frame" or "duration-stable";
                bool pass = positive
                    ? clicks.Count==1 && clicks.TryPeek(out var hit) && hit=="/hit/"+dest &&
                      Title("Destination /"+dest) && Screen.FromHandle(h).DeviceName==screen.DeviceName && result.StartsWith("Opened ")
                    : clicks.IsEmpty && Title("Fixture /"+mode) && (mode switch {
                        "covered" or "popup" or "late-move" or "late-disable" or "late-overlap" => result.Contains("covered") || result.Contains("choices changed"),
                        "late-duplicate" or "late-dispatch" => result.Contains("choices changed"),
                        "late-ordinal" => result.Contains("choices changed") || result.Contains("covered"),
                        "duration-swap" or "duration-duplicate" or "duration-missing" or "duration-late-swap" => result.Contains("visible duration changed"),
                        "duplicate" => result.Contains("several"),
                        "disabled" => result.Contains("match a visible") || result.Contains("covered"),
                        _ => false
                    });
                if(mode.StartsWith("late-") || mode.StartsWith("duration-") && mode!="duration-stable")pass &= changed;
                Console.WriteLine($"{area} {mode} clicks=[{string.Join(",",clicks)}] {result} pass={pass}");
                if (pass && positive) correct++;
                if (pass && !positive) abstentions++;
                if (!pass && !clicks.IsEmpty) wrong++;
                if (!pass) failures++;
            }
            finally
            {
                if (!chrome.HasExited) chrome.Kill(true);
                chrome.WaitForExit(5000);
                try { Directory.Delete(profile,true); } catch (IOException) { }
            }
        }
        Console.WriteLine($"SUMMARY: correct={correct}, wrong-or-unverified={wrong}, abstentions={abstentions}, failures={failures}");
        return failures==0 ? 0 : 1;
    }
}
