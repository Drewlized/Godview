using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

// BookmarkPage <folder with DrewOrbit.dll> <chrome.exe or msedge.exe>
// Real browser with a profile of its own. One page is ordinary, one catches every shortcut. Both must end up in the
// browser's own bookmarks file. It presses keys, so it runs only on a computer made for tests.
static class BookmarkPage
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    static int failed;
    static void Check(bool ok, string name) { if (!ok) failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static void Press(byte key, bool ctrl = false)
    {
        if (ctrl) keybd_event(17, 0, 0, 0);
        keybd_event(key, 0, 0, 0); Thread.Sleep(40); keybd_event(key, 0, 2, 0);
        if (ctrl) keybd_event(17, 0, 2, 0);
        Thread.Sleep(400);
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") { Console.WriteLine("Only on a computer made for tests: it presses keys."); return 2; }
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "DrewOrbit.dll")));
        var desktop = app.GetType("DrewOrbit.Desktop", true)!;
        var read = desktop.GetMethod("ReadKeyTarget", any)!; var bookmark = desktop.GetMethod("BookmarkPage", any)!;
        var make = bookmark.GetParameters()[0].ParameterType.GetConstructors(any).OrderByDescending(c => c.GetParameters().Length).First();
        object key = make.Invoke(make.GetParameters().Select((p, i) => i switch { 0 => "Ctrl+D", 1 => Convert.ChangeType((int)'D', p.ParameterType), 2 => (object)true, _ => p.DefaultValue }).ToArray());

        using var port = new TcpListener(IPAddress.Loopback, 0); port.Start();
        string root = $"http://127.0.0.1:{((IPEndPoint)port.LocalEndpoint).Port}/"; port.Stop();
        using var server = new HttpListener(); server.Prefixes.Add(root); server.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                var c = await server.GetContextAsync();
                string html = c.Request.Url!.AbsolutePath == "/greedy"
                    ? "<!doctype html><title>Greedy page</title><textarea autofocus></textarea><script>addEventListener('keydown',e=>{e.preventDefault();e.stopImmediatePropagation()},true)</script>"
                    : "<!doctype html><title>Plain page</title><h1>Plain page</h1>";
                byte[] b = Encoding.UTF8.GetBytes(html); c.Response.ContentType = "text/html"; c.Response.Close(b, false);
            }
        });
        string profile = Path.Combine(Path.GetTempPath(), "bookmark-page-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo(args[1]) { UseShellExecute = false };
        foreach (string a in new[] { "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check", "--disable-background-networking", "--force-renderer-accessibility", "--window-position=10,10", "--window-size=900,650", root + "plain", root + "greedy" }) start.ArgumentList.Add(a);
        using var browser = Process.Start(start)!;
        try
        {
            string Title() { browser.Refresh(); return browser.HasExited ? "" : browser.MainWindowTitle; }
            if (!SpinWait.SpinUntil(() => Title().Contains("Plain page"), 60000)) { Console.WriteLine("FAIL the browser didn't open"); return 1; }
            nint window = browser.MainWindowHandle; SetForegroundWindow(window); Thread.Sleep(1500);
            // The file is written a few seconds after the box opens.
            bool Saved(string page) => SpinWait.SpinUntil(() =>
            {
                Thread.Sleep(200);
                try { return Directory.Exists(profile) && Directory.EnumerateFiles(profile, "Bookmarks", SearchOption.AllDirectories).Any(f => { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); return new StreamReader(s).ReadToEnd().Contains(root + page); }); }
                catch (IOException) { return false; }
            }, 15000);
            foreach (string page in new[] { "plain", "greedy" })
            {
                if (page == "greedy") { Press(0x32, true); Check(SpinWait.SpinUntil(() => Title().Contains("Greedy page"), 4000), "the page that catches every shortcut is in front"); Thread.Sleep(800); }
                string said;
                try { said = (string)bookmark.Invoke(null, [key, read.Invoke(null, [window]), CancellationToken.None, (Action)(() => { })])!; } catch (TargetInvocationException e) { said = "refused: " + e.InnerException!.Message; }
                Check(said.Contains("shows its bookmark box"), page + " page, the answer: " + said);
                Press(13);
                Check(Saved(page), page + " page is in the browser's bookmarks file");
                SetForegroundWindow(window); Thread.Sleep(400);
            }
        }
        finally { try { if (!browser.HasExited) browser.Kill(true); } catch (Exception) { } }
        Console.WriteLine(failed == 0 ? "PASS bookmark page" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
