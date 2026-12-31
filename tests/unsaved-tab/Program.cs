using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

// UnsavedTab <folder with DrewOrbit.dll> <chrome.exe or msedge.exe>
// Real browser, own profile, a page of its own with typed text. "Close this tab" is asked several times.
// The text must still be there. It presses keys, so it runs only on a computer made for tests.
static class UnsavedTab
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetLastActivePopup(nint h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Rect r);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, uint data, nuint extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder name, int length);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    struct Rect { public int L, T, R, B; }
    static int failed;
    static long beat;
    static void Check(bool ok, string name) { if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static void Press(byte key) { keybd_event(key, 0, 0, 0); Thread.Sleep(40); keybd_event(key, 0, 2, 0); Thread.Sleep(250); }

    [STAThread]
    static int Main(string[] args)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") { Console.WriteLine("Only on a computer made for tests: it types and closes tabs."); return 2; }
        var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "DrewOrbit.dll")));
        var close = app.GetType("DrewOrbit.Desktop", true)!.GetMethod("CloseRequested", BindingFlags.Static | BindingFlags.NonPublic)!;
        using var port = new TcpListener(IPAddress.Loopback, 0); port.Start();
        string root = $"http://127.0.0.1:{((IPEndPoint)port.LocalEndpoint).Port}/"; port.Stop();
        using var server = new HttpListener(); server.Prefixes.Add(root); server.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                var c = await server.GetContextAsync(); string path = c.Request.Url!.AbsolutePath;
                if (path.StartsWith("/beat")) Volatile.Write(ref beat, Environment.TickCount64);
                string html = path == "/unsaved" ? """
                    <!doctype html><title>Unsaved letter</title><textarea autofocus style="width:90vw;height:80vh"></textarea>
                    <script>setInterval(()=>fetch('/beat'+Date.now()),150);onbeforeunload=e=>{e.preventDefault();e.returnValue='x'}</script>
                    """ : path == "/permission" ? "<!doctype html><title>Wants permission</title><h1>Wants permission</h1><script>navigator.geolocation.getCurrentPosition(()=>{},()=>{});Notification.requestPermission()</script>" : "<!doctype html><title>Plain page</title><h1>Plain page</h1>";
                byte[] b = Encoding.UTF8.GetBytes(html); c.Response.ContentType = "text/html"; c.Response.Close(b, false);
            }
        });
        string profile = Path.Combine(Path.GetTempPath(), "unsaved-tab-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo(args[1]) { UseShellExecute = false };
        foreach (string a in new[] { "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check", "--disable-background-networking", "--window-position=10,10", "--window-size=900,650", root + "one", root + "permission", root + "permission", root + "two", root + "unsaved" }) start.ArgumentList.Add(a);
        using var browser = Process.Start(start)!;
        try
        {
            string Title() { browser.Refresh(); return browser.HasExited ? "" : browser.MainWindowTitle; }
            if (!SpinWait.SpinUntil(() => Title().Contains("Plain page"), 60000)) { Console.WriteLine("FAIL the browser didn't open"); return 1; }
            nint window = browser.MainWindowHandle; SetForegroundWindow(window); Thread.Sleep(500);
            string Ask(string goal = "tab", nint at = 0) { try { return (string)close.Invoke(null, [at == 0 ? window : at, goal, CancellationToken.None])!; } catch (TargetInvocationException e) { return "refused: " + e.InnerException!.Message; } }
            // "Close Chrome" takes another way. Versions before update 2 don't have it.
            string? Named()
            {
                var desktop = app.GetType("DrewOrbit.Desktop", true)!; const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                if (desktop.GetMethod("ApplyNamed", any) is not { } apply) return null;
                var name = new StringBuilder(200); GetClassName(window, name, 200); GetWindowThreadProcessId(window, out uint pid);
                // Later versions know more about a request, and all of that can stay empty here.
                object?[] known = ["close", "chrome"];
                var make = apply.GetParameters()[0].ParameterType.GetConstructors(any).MaxBy(c => c.GetParameters().Length)!;
                object request = make.Invoke(make.GetParameters().Select((p, i) => i < known.Length ? known[i] : p.ParameterType == typeof(nint) ? (nint)0 : p.HasDefaultValue ? p.DefaultValue : null).ToArray());
                object found = Activator.CreateInstance(apply.GetParameters()[1].ParameterType, any, null, [window, pid, name.ToString(), "Chrome", 1, true], null)!;
                try { return apply.Invoke(null, [request, found, CancellationToken.None, (Action)(() => { })])!.ToString(); } catch (TargetInvocationException e) { return "refused: " + e.InnerException!.Message; }
            }
            void Show(string when) { nint box = GetLastActivePopup(window); Console.WriteLine($"  {when}: title “{Title()}”, box {(box == window ? "none" : box.ToString())}, window enabled {IsWindowEnabled(window)}, in front {(GetForegroundWindow() == window ? "window" : GetForegroundWindow() == box ? "box" : "other")}"); }
            // The page's own signal stops while the box is open, so it's read after Escape, which means "stay".
            bool Alive() { long now = Environment.TickCount64; return SpinWait.SpinUntil(() => Volatile.Read(ref beat) > now, 4000); }

            string plain = Ask();
            Check(plain == "Closed the tab.", "an ordinary tab closes without a question: " + plain); Thread.Sleep(600);
            Check(!browser.HasExited, "the browser stays open");
            // People close exactly these pages. The browser's question about a permission must not stop that.
            Check(SpinWait.SpinUntil(() => Title().Contains("Wants permission"), 4000), "the page that wants a permission is in front"); Thread.Sleep(2000);
            Show("the page wants a permission");
            // "This" may mean the bubble, so the page stays until the person names the tab.
            nint inFront = GetForegroundWindow();
            Check(inFront != window, "its bubble is in front");
            foreach (string word in new[] { "this", "it", "window" })
            {
                string unclear = Ask(word, inFront); Thread.Sleep(700);
                Check(unclear == "Say close this tab, or choose in the small window." && Title().Contains("Wants permission"), "\"close " + word + "\" with the bubble in front leaves the page open: " + unclear);
            }
            // Two such pages: once asked of the window, once of what is in front, as the app does it.
            string wants = Ask(); Thread.Sleep(2500); Show("the second one");
            Check(wants == "Closed the tab." && Title().Contains("Wants permission"), "a page that wants a permission closes at once: " + wants);
            wants = Ask("tab", GetForegroundWindow());
            Check(wants == "Closed the tab." && SpinWait.SpinUntil(() => !Title().Contains("Wants permission"), 2000), "also when its bubble is in front: " + wants);
            // The page with text is the last tab.
            keybd_event(17, 0, 0, 0); Press(0x39); keybd_event(17, 0, 2, 0); Thread.Sleep(700);
            Check(Title().Contains("Unsaved letter") && Alive(), "the page with text is in front");
            GetWindowRect(window, out var r); SetCursorPos((r.L + r.R) / 2, (r.T + r.B) / 2 + 60); mouse_event(2, 0, 0, 0, 0); mouse_event(4, 0, 0, 0, 0); Thread.Sleep(300);
            Press(0x41); Press(0x42); Show("typed");
            for (int round = 1; round <= 2; round++)
            {
                string first = Ask(); Thread.Sleep(900); Show("asked once");
                Check(first.Contains("asking you something"), $"round {round}, the first time says that the browser asks: {first}");
                foreach (string goal in new[] { "tab", "it", "window", "front" })
                {
                    string again = goal == "front" ? Ask("tab", GetForegroundWindow()) : Ask(goal); Thread.Sleep(700);
                    Check(!again.StartsWith("Requested") && again != "Window closed.", $"round {round}, “close {goal}” while it asks presses nothing: {again}");
                }
                if (Named() is { } named) { Thread.Sleep(700); Check(named.Contains("asking you something") || named.StartsWith("refused"), $"round {round}, “close Chrome” while it asks sends nothing: {named}"); }
                Show("asked again and again");
                Press(27); Thread.Sleep(500);
                Check(!browser.HasExited && Alive(), $"round {round}, the text is still there");
                if (browser.HasExited) break;
                SetForegroundWindow(window); Thread.Sleep(400);
            }
        }
        finally { try { if (!browser.HasExited) browser.Kill(true); } catch (Exception) { } }
        Console.WriteLine(failed == 0 ? "PASS unsaved tab" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
