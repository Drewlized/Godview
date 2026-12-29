using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

// Disposable hosted Windows job only. Exercise the published assembly with test=false.
// The browser reports the visible document independently from Godview's UIA readback.
internal static class Chrome
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);

    static void Require(bool ok, string reason) {
        if (!ok) throw new InvalidOperationException(reason);
    }

    static async Task Serve(HttpListener server, Action<string> visible, CancellationToken token) {
        while (!token.IsCancellationRequested) {
            var context = await server.GetContextAsync().WaitAsync(token);
            using var response = context.Response;
            var parts = context.Request.Url!.Segments;
            string id = parts[^1];
            if (id is not ("Alpha" or "Bravo" or "Charlie")) {
                response.StatusCode = 404;
                continue;
            }
            if (parts.Length == 4 && parts[2] == "seen/") {
                visible(id);
                response.StatusCode = 204;
                continue;
            }
            response.ContentType = "text/html; charset=utf-8";
            response.Headers["Cache-Control"] = "no-store";
            var html = $$"""
                <!doctype html><title>P010 {{id}}</title><h1>{{id}}</h1>
                <div role="tablist"><button role="tab" aria-selected="true">Decoy tab</button></div>
                <script>
                function report() {
                    if (document.visibilityState === 'visible')
                        fetch('seen/{{id}}', {cache: 'no-store'});
                }
                document.addEventListener('visibilitychange', report);
                report();
                </script>
                """;
            byte[] bytes = Encoding.UTF8.GetBytes(html);
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes, token);
        }
    }

    [STAThread]
    static void Main(string[] args) {
        Require(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" &&
            Environment.GetEnvironmentVariable("P010_RUNNER") == "github-hosted" &&
            Environment.UserInteractive && args.Length == 3, "Use the disposable Windows CI job.");
        var desktop = Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("DrewOrbit.Desktop", true)!;
        MethodInfo Method(string name) => desktop.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(name);
        var relative = Method("RelativeTab").CreateDelegate<Func<string, int>>();
        var ordinal = Method("TabPosition").CreateDelegate<Func<string, int>>();
        var choose = Method("ChooseTab").CreateDelegate<Func<nint, int, CancellationToken, bool, Action?, string>>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        using var port = new TcpListener(IPAddress.Loopback, 0);
        port.Start();
        string root = $"http://127.0.0.1:{((IPEndPoint)port.LocalEndpoint).Port}/{Guid.NewGuid():N}/";
        port.Stop();
        using var server = new HttpListener();
        server.Prefixes.Add(root);
        server.Start();
        string seen = "";
        int transitions = 0;
        var serving = Serve(server, id => {
            Volatile.Write(ref seen, id);
            Interlocked.Increment(ref transitions);
        }, timeout.Token);
        var start = new ProcessStartInfo(args[1]) {
            UseShellExecute = false, UserName = args[2], Domain = Environment.MachineName,
            PasswordInClearText = Console.ReadLine() ?? throw new Exception("Missing test account input"),
            LoadUserProfile = true, WorkingDirectory = Path.GetDirectoryName(args[1])!
        };
        string profile = Path.Combine(@"C:\Users", args[2], "AppData", "Local", Guid.NewGuid().ToString("N"));
        foreach (string arg in new[] { "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check",
                "--disable-background-networking", "--force-renderer-accessibility", "--window-position=10,10",
                "--window-size=900,610", root + "Alpha", root + "Bravo", root + "Charlie" })
            start.ArgumentList.Add(arg);
        using var browser = Process.Start(start) ?? throw new Exception("Chrome startup failed");
        try {
            Require(SpinWait.SpinUntil(() => {
                browser.Refresh();
                return browser.HasExited || browser.MainWindowTitle.StartsWith("P010 ") && Volatile.Read(ref seen) != "";
            }, 30000) && !browser.HasExited, "Synthetic browser window unavailable");
            nint window = browser.MainWindowHandle;
            Require(window != 0, "Missing fixture window");
            void Guard() {
                timeout.Token.ThrowIfCancellationRequested();
                if (serving.IsFaulted) serving.GetAwaiter().GetResult();
                browser.Refresh();
                Require(!browser.HasExited && browser.MainWindowHandle == window && GetForegroundWindow() == window &&
                    browser.MainWindowTitle.StartsWith("P010 "), "Fixture changed or lost focus");
            }
            void Verify(string expected) {
                Require(SpinWait.SpinUntil(() => {
                    browser.Refresh();
                    return Volatile.Read(ref seen) == expected && browser.MainWindowTitle.StartsWith("P010 " + expected);
                }, 4000), $"Expected {expected}, last visible page was {Volatile.Read(ref seen)}");
                Guard();
            }
            Thread.Sleep(900);
            Guard();
            Console.WriteLine($"Windows={Environment.OSVersion.Version} Chrome={browser.MainModule?.FileVersionInfo.FileVersion}");
            Require(GetCursorPos(out var pointer), "Cursor unavailable");
            void Route(string command, string expected) {
                Guard();
                int index = relative(command);
                if (index == 0) index = ordinal(command);
                Require(index != 0, $"Unrecognized command {command}");
                var watch = Stopwatch.StartNew();
                string reply = choose(window, index, timeout.Token, false, Guard);
                Require(reply.StartsWith("Showing tab "), $"Unverified {command}: {reply}");
                Verify(expected);
                Console.WriteLine($"PASS {command} -> {expected} ({watch.ElapsedMilliseconds} ms)");
            }
            Route("show me tab two", "Bravo");
            Route("switch to the previous tab to the left", "Alpha");
            Route("go to the following tab to the right", "Bravo");
            Route("select the prior tab to the left", "Alpha");
            Route("go to the previous tab", "Charlie");
            Route("next tab", "Alpha");
            Route("select the second tab", "Bravo");

            int unchanged = Volatile.Read(ref transitions);
            foreach (string command in new[] { "switch tabs", "go to the other tab to the left" }) {
                string reply = choose(window, relative(command), timeout.Token, false, Guard);
                Require(reply.StartsWith("Which tab"), $"Ambiguous switch accepted: {command}");
                Verify("Bravo");
                Console.WriteLine("PASS ambiguous: " + command);
            }
            using var cancel = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
            try {
                choose(window, relative("next tab"), cancel.Token, false, () => { Guard(); cancel.Cancel(); });
                throw new Exception("Missing cancellation");
            } catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
            Thread.Sleep(250);
            Verify("Bravo");
            Require(Volatile.Read(ref transitions) == unchanged, "Unexpected intermediate page");
            Console.WriteLine("PASS cancelled before selection");

            // Simulate a competing, programmatic selection after resolution. No
            // keyboard or pointer event will alert the existing takeover guard.
            bool changed = false, stopped = false;
            void Compete() {
                Guard();
                if (changed) return;
                changed = true;
                var tabs = AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem));
                var target = tabs.Cast<AutomationElement>().Single(t => t.Current.Name.StartsWith("P010 Charlie"));
                Guard();
                ((SelectionItemPattern)target.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
                Verify("Charlie");
            }
            try {
                choose(window, relative("previous tab"), timeout.Token, false, Compete);
            } catch (InvalidOperationException e) when (e.Message.Contains("tab changed", StringComparison.OrdinalIgnoreCase)) {
                stopped = true;
            }
            Thread.Sleep(250);
            Require(changed && stopped, $"Stale selection was not stopped. Visible={Volatile.Read(ref seen)}");
            Verify("Charlie");
            Require(Volatile.Read(ref transitions) == unchanged + 1, "Additional dispatch after takeover");
            Require(GetCursorPos(out var after) && after == pointer, "Physical pointer moved");
            Console.WriteLine("PASS stale selection rejected, cursor unchanged");
        } finally {
            timeout.Cancel();
            if (!browser.HasExited) browser.Kill(entireProcessTree: true);
            Require(browser.WaitForExit(10000), "Fixture failed to exit");
        }
    }
}
