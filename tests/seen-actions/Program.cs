using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

// SeenActions <folder with Godview.dll> <chrome.exe or msedge.exe>
// Does GODVIEW say "done" only when it is done? One page is ordinary, one keeps every key for itself. The pages report their
// own size and text, so each answer is held against the truth. It presses keys and minimizes windows, so it runs only on a
// computer made for tests.
static class SeenActions
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    static int failed;
    static void Check(bool ok, string name) { if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static void Press(byte key, bool ctrl = false)
    {
        if (ctrl) keybd_event(17, 0, 0, 0);
        keybd_event(key, 0, 0, 0); Thread.Sleep(40); keybd_event(key, 0, 2, 0);
        if (ctrl) keybd_event(17, 0, 2, 0);
        Thread.Sleep(500);
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") { Console.WriteLine("Only on a computer made for tests: it presses keys."); return 2; }
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "Godview.dll")));
        var desktop = app.GetType("DrewOrbit.Desktop", true)!;
        var print = desktop.GetMethod("PrintPage", any)!;
        var make = print.GetParameters()[0].ParameterType.GetConstructors(any).OrderByDescending(c => c.GetParameters().Length).First();
        object Key(string name, int code, bool ctrl) => make.Invoke(make.GetParameters().Select((p, i) => i switch { 0 => name, 1 => Convert.ChangeType(code, p.ParameterType), 2 => (object)ctrl, _ => p.DefaultValue }).ToArray());
        Action free = () => { };
        string Call(string method, params object?[] a)
        {
            var clock = Stopwatch.StartNew(); string said;
            try { said = desktop.GetMethod(method, any)!.Invoke(null, a)?.ToString() ?? ""; } catch (TargetInvocationException e) { said = "refused: " + e.InnerException!.Message; }
            Console.WriteLine($"  {method} took {clock.ElapsedMilliseconds} ms: {said}");
            return said;
        }

        using var port = new TcpListener(IPAddress.Loopback, 0); port.Start();
        string root = $"http://127.0.0.1:{((IPEndPoint)port.LocalEndpoint).Port}/"; port.Stop();
        using var server = new HttpListener(); server.Prefixes.Add(root); server.Start();
        string state = ""; // "<page>|<device pixels>|<text in the box>"
        _ = Task.Run(async () =>
        {
            while (true)
            {
                var c = await server.GetContextAsync();
                string path = c.Request.Url!.AbsolutePath;
                if (path == "/state") { Volatile.Write(ref state, Uri.UnescapeDataString(c.Request.Url.Query.TrimStart('?'))); c.Response.Close(); continue; }
                string name = path == "/greedy" ? "Greedy page" : "Plain page";
                string html = $"<!doctype html><title>{name}</title><h1>{name}</h1><textarea autofocus></textarea><script>setInterval(()=>{{if(document.visibilityState=='visible')fetch('/state?'+encodeURIComponent('{name}|'+devicePixelRatio+'|'+document.querySelector('textarea').value))}},150);"
                    + (path == "/greedy" ? "addEventListener('keydown',e=>{e.preventDefault();e.stopImmediatePropagation()},true)" : "") + "</script>";
                byte[] b = Encoding.UTF8.GetBytes(html); c.Response.ContentType = "text/html"; c.Response.Close(b, false);
            }
        });
        string Part(int i) => Volatile.Read(ref state).Split('|') is { Length: 3 } p ? p[i] : "";
        double Pixels() => double.TryParse(Part(1), System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : 0;
        string profile = Path.Combine(Path.GetTempPath(), "seen-actions-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo(args[1]) { UseShellExecute = false };
        foreach (string a in new[] { "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check", "--disable-background-networking", "--force-renderer-accessibility", "--window-position=10,10", "--window-size=900,650", root + "plain", root + "greedy" }) start.ArgumentList.Add(a);
        using var browser = Process.Start(start)!;
        try
        {
            string Title() { browser.Refresh(); return browser.HasExited ? "" : browser.MainWindowTitle; }
            if (!SpinWait.SpinUntil(() => Title().Contains("Plain page"), 60000)) { Console.WriteLine("FAIL the browser didn't open"); return 1; }
            nint window = browser.MainWindowHandle; SetForegroundWindow(window); Thread.Sleep(1500);
            object Seen() => desktop.GetMethod("ReadKeyTarget", any)!.Invoke(null, [window])!;
            bool Full() => (bool)desktop.GetMethod("FillsScreen", any)!.Invoke(null, [window])!;
            var now = CancellationToken.None;
            foreach (string page in new[] { "Plain page", "Greedy page" })
            {
                bool greedy = page == "Greedy page";
                if (greedy) Press(0x32, true);
                Check(SpinWait.SpinUntil(() => Title().Contains(page) && Part(0) == page, 6000), page + " is in front"); Thread.Sleep(800);

                // The page has the keyboard. Each of these goes to the browser and gives the keyboard back.
                string typed = "";
                var insert = desktop.GetMethod("InsertFocused", any)!;
                object? went = null;
                try { went = insert.Invoke(null, [window, "hello there", now, false, (Action<string>)(s => typed = s)]); } catch (TargetInvocationException e) { typed = "refused: " + e.InnerException!.Message; }
                Thread.Sleep(500);
                bool arrived = Part(2) == "hello there";
                Check(went is true && arrived == !greedy && typed == (arrived ? "Typed." : "I typed it, but I can’t see it in the box. Look before you say it again."), $"{page}, typing: the box holds “{Part(2)}”, the answer is “{typed}”");

                double before = Pixels();
                string said = Call("NavigateSeen", window, "zoom in", now); Thread.Sleep(500);
                Check(Pixels() > before, $"{page}, zoom in: {before} to {Pixels()}");
                Check(said.StartsWith("Zoom is ") || said == "Sent the browser zoom in shortcut.", $"{page}, the answer to zoom in: {said}");
                said = Call("NavigateSeen", window, "zoom reset", now); Thread.Sleep(500);
                Check(Math.Abs(Pixels() - before) < 0.01, $"{page}, zoom back: {Pixels()}, the answer: {said}");

                said = Call("NavigateSeen", window, "find", now);
                Check(said == "The find box is open.", page + ", find: " + said);
                Press(27); SetForegroundWindow(window); Thread.Sleep(300);

                said = Call("ToFullScreen", Key("F11", 122, false), Seen(), false, now, free);
                Check(Full() && said.Contains("is in full screen"), page + ", full screen: " + said); Thread.Sleep(1200);
                said = Call("ToFullScreen", Key("F11", 122, false), Seen(), true, now, free);
                Check(!Full() && said.Contains("is out of full screen"), page + ", out of full screen: " + said); Thread.Sleep(1200);

                said = Call("PrintPage", Key("Ctrl+P", 'P', true), Seen(), now, free);
                Check(said.Contains("shows its print window"), page + ", print: " + said);
                Thread.Sleep(1500); Press(27); Press(27); SetForegroundWindow(window); Thread.Sleep(800);
            }

            string opened = Call("NavigateSeen", window, "new tab", now);
            Check(opened == "Opened a new tab." && SpinWait.SpinUntil(() => !Title().Contains("Plain page") && !Title().Contains("Greedy page"), 2000), "a new tab: " + opened); Thread.Sleep(1000);
            opened = Call("NavigateSeen", window, "new tab", now);
            Check(opened == "Opened a new tab.", "another new tab with the same name: " + opened); Thread.Sleep(1000);
            string closed = Call("CloseRequested", window, "tab", now);
            Check(closed == "Closed the tab.", "closing one of two tabs with the same name: " + closed); Thread.Sleep(1000);
            closed = Call("CloseRequested", window, "tab", now);
            Check(closed == "Closed the tab." && SpinWait.SpinUntil(() => Title().Contains("Plain page") || Title().Contains("Greedy page"), 2000), "closing the other: " + closed);

            string Ask(bool show)
            {
                var hardware = Activator.CreateInstance(app.GetType("DrewOrbit.WindowsHardware", true)!, true)!;
                return ((Task<string>)hardware.GetType().GetMethod("ShowDesktop", any)!.Invoke(hardware, [show, now])!).GetAwaiter().GetResult();
            }
            string desk = Ask(true);
            Check(IsIconic(window) && desk.StartsWith("Here’s the desktop"), "the desktop: " + desk); Thread.Sleep(700);
            desk = Ask(false);
            Check(SpinWait.SpinUntil(() => !IsIconic(window), 2000) && desk == "I brought the windows back.", "the windows back: " + desk);
        }
        finally { try { if (!browser.HasExited) browser.Kill(true); } catch (Exception) { } }
        Console.WriteLine(failed == 0 ? "PASS seen actions" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
