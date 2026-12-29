using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
    static async Task Serve(HttpListener server)
    {
        while (server.IsListening)
        {
            var context = await server.GetContextAsync();
            var path = context.Request.Url!.AbsolutePath;
            if (path.StartsWith("/hit/")) clicks.Enqueue(path);
            var extra = path switch {
                "/covered" => "<button style='position:absolute;left:40px;top:40px;width:200px;height:64px'>Overlay</button>",
                "/duplicate" => "<a href='/other'>Alpine lake</a>",
                "/disabled" => "<script>document.querySelector('a').setAttribute('aria-disabled','true')</script>",
                _ => ""
            };
            string html = path is "/lake" or "/other" ? "<title>Destination "+path+"</title>Arrived" :
                "<title>Fixture "+path+"</title><style>body{margin:40px}a{display:inline-block;width:200px;line-height:64px;background:skyblue}</style>"+
                "<a href='/lake'>Alpine lake</a><a href='/other'>Forest trail</a>"+extra+
                "<script>document.addEventListener('click',e=>navigator.sendBeacon('/hit/'+(e.target.getAttribute('href')?.slice(1)||'overlay')),true)</script>";
            var bytes = Encoding.UTF8.GetBytes(html);
            context.Response.ContentType = "text/html";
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
        int failures = 0;
        Console.WriteLine("Displays: "+Screen.AllScreens.Length);
        foreach (var screen in Screen.AllScreens)
        foreach (string mode in new[]{"visible","adjacent","covered","duplicate","disabled"})
        {
            var area = screen.WorkingArea;
            var profile = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            var start = new ProcessStartInfo("runas.exe") { UseShellExecute=false };
            start.ArgumentList.Add("/trustlevel:0x20000");
            var command = new StringBuilder().Append('"').Append(args[0]).Append('"');
            foreach (var arg in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check",
                "--disable-background-networking","--force-renderer-accessibility","--disable-features=Translate",
                $"--window-position={area.X+10},{area.Y+10}","--window-size=740,530",root+mode})
                command.Append(' ').Append('"').Append(arg).Append('"');
            start.ArgumentList.Add(command.ToString());
            using var launcher = Process.Start(start)!;
            if (!launcher.WaitForExit(10000) || launcher.ExitCode!=0) throw new Exception("Standard user Chrome launch failed");
            Process? FindFixture() => Process.GetProcessesByName("chrome").FirstOrDefault(p=>p.MainWindowTitle.Contains("Fixture /"+mode));
            Process? found = null;
            if (!SpinWait.SpinUntil(()=>(found=FindFixture())!=null,20000)) throw new Exception("Chrome fixture unavailable: "+mode);
            using var chrome = found!;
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
                using var timeout = new CancellationTokenSource(15000);
                try {
                    var request = new Desktop.PageRequest("open","exact", mode=="adjacent"?"forest trail":"alpine lake",0,false);
                    result = Desktop.UsePage(h,request,null,timeout.Token).Message;
                } catch (InvalidOperationException ex) { result = ex.Message; }
                Thread.Sleep(800);
                if (serving.IsFaulted) throw serving.Exception!;
                string dest = mode=="adjacent"?"other":"lake";
                bool positive = mode is "visible" or "adjacent";
                bool pass = positive
                    ? clicks.Count==1 && clicks.TryPeek(out var hit) && hit=="/hit/"+dest &&
                      Title("Destination /"+dest) && result.StartsWith("Opened ")
                    : clicks.IsEmpty && Title("Fixture /"+mode) && (mode switch {
                        "covered" => result.Contains("covered"),
                        "duplicate" => result.Contains("several"),
                        "disabled" => result.Contains("match a visible") || result.Contains("covered"),
                        _ => false
                    });
                Console.WriteLine($"{area} {mode} clicks=[{string.Join(",",clicks)}] {result} pass={pass}");
                if (!pass) failures++;
            }
            finally
            {
                if (!chrome.HasExited) chrome.Kill(true);
                chrome.WaitForExit(5000);
                try { Directory.Delete(profile,true); } catch (IOException) { }
            }
        }
        return failures==0 ? 0 : 1;
    }
}
