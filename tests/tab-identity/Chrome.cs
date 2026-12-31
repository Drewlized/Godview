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
internal static partial class Chrome
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(nint window);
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
            if (id is not ("Alpha" or "Bravo" or "Charlie" or "Delta")) {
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
                <a href="Delta">Visit Delta</a>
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
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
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
            Interlocked.Increment(ref transitions);
            Volatile.Write(ref seen, id);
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
            }, 60000) && !browser.HasExited, "Synthetic browser window unavailable");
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
            var chrome = AutomationElement.FromHandle(window);
            int Tabs() => chrome.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))
                .Cast<AutomationElement>().Count(t => t.Current.Name.StartsWith("P010 "));
            void WaitForStrip(int count, int quietMs = 160) {
                // Chrome can remove a tab before its neighbors finish resizing.
                // Observe the same geometry that SelectBrowserTab guards at commit.
                var stable = Stopwatch.StartNew();
                (string, System.Windows.Rect)[] previous = [];
                Require(SpinWait.SpinUntil(() => {
                    Guard();
                    try {
                        var strip = chrome.FindAll(TreeScope.Descendants,
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem))
                            .Cast<AutomationElement>().Select(t => t.Current)
                            .Where(t => t.Name.StartsWith("P010 ") && t.IsEnabled && !t.IsOffscreen)
                            .Select(t => (t.Name, t.BoundingRectangle)).ToArray();
                        if (strip.Length == count && previous.SequenceEqual(strip))
                            return stable.ElapsedMilliseconds >= quietMs;
                        previous = strip;
                    } catch (ElementNotAvailableException) { previous = []; }
                    stable.Restart();
                    return false;
                }, 4000), $"Expected {count} stable fixture tabs in the accessibility tree");
            }
            WaitForStrip(3);
            Guard();
            Console.WriteLine($"Windows={Environment.OSVersion.Version} Chrome={browser.MainModule?.FileVersionInfo.FileVersion}");
            Require(GetCursorPos(out var pointer), "Cursor unavailable");
            void Route(string command, string expected) {
                Guard();
                int initial = Volatile.Read(ref transitions);
                bool already = browser.MainWindowTitle.StartsWith("P010 " + expected);
                int index = relative(command);
                if (index == 0) index = ordinal(command);
                Require(index != 0, $"Unrecognized command {command}");
                var watch = Stopwatch.StartNew();
                string reply = choose(window, index, timeout.Token, false, Guard);
                Require(reply.StartsWith("Showing tab "), $"Unverified {command}: {reply}");
                Verify(expected);
                Require(Volatile.Read(ref transitions) == initial + (already ? 0 : 1),
                    $"Incorrect first or extra intermediate selection for {command}");
                Console.WriteLine($"PASS {command} -> {expected} ({watch.ElapsedMilliseconds} ms)");
            }
            Route("show me tab two", "Bravo");
            Route("switch to the previous tab to the left", "Alpha");
            Route("go to the following tab to the right", "Bravo");
            Route("select the prior tab to the left", "Alpha");
            Route("go to the previous tab", "Charlie");
            Route("next tab", "Alpha");
            Route("select the second tab", "Bravo");

            Route("¿Puedes cambiar a la pestaña anterior, por favor?", "Alpha");
            Route("Por favor, ve a la siguiente pestaña", "Bravo");

            // The decoy in-page tab must never be counted as a browser tab.
            Require(choose(window, ordinal("select tab four"), timeout.Token, false, Guard).Contains("3 visible tabs"),
                "Browser and page tabs were not separated");
            int unchanged = Volatile.Read(ref transitions);
            // Exercise the real parse → title fallback boundary with Chrome visible.
            // Any return (including a miss) fails before dispatch. No planner is run.
            foreach(string command in new[]{"open tab -#2","switch to tab −(3)","select tab −\u200B2","open tab -two"}){
                Guard();
                bool clarified=false;
                try { Method("TabWork").Invoke(null,[command]); }
                catch(TargetInvocationException e) when(e.InnerException is InvalidOperationException error &&
                    error.Message.Contains("Which tab")) { clarified=true; }
                Require(clarified,"Signed lead returned an actionable result or a miss");
                Verify("Bravo");
                Require(Volatile.Read(ref transitions)==unchanged,"Unexpected signed-command transition");
            }
            Console.WriteLine("PASS signed leads stopped before title resolution, Bravo unchanged");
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
            // Keep all three negative observation windows to catch late dispatch.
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
            Console.WriteLine("PASS stale selection rejected");

            var task = Method("TabWork").Invoke(null, ["switch to the p010 bravo tab"]);
            Require(task != null, "Named tab not recognized");
            string named = (string)Method("RunTabWork").Invoke(null, [window, task, timeout.Token, (Action)Guard, null])!;
            Require(named.StartsWith("Showing "), "Named selection unverified: " + named);
            Verify("Bravo");
            Console.WriteLine("PASS named tab -> Bravo");

            // Exercise the same verified callback used by FollowInTab. Use a
            // counter as the second-stage sink, never send keys on failure.
            foreach(string phase in new[]{"missing","correction","replacement"}){
                Guard();
                using var turn=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
                int initial=Volatile.Read(ref transitions),callbacks=0,continued=0;
                var plan=Method("ContinueOnTab").Invoke(null,[
                    phase=="missing"?"select tab 9 then refresh":"select tab 2 then refresh"]);
                var first=plan!.GetType().GetProperty("First")!.GetValue(plan);
                Action<Action> boundary=recheck=>{
                    callbacks++;
                    if(phase=="correction")turn.Cancel();
                    if(phase=="replacement"){changed=false;Compete();}
                    recheck();
                    continued++;
                };
                try{
                    Method("RunTabWork").Invoke(null,[window,first,turn.Token,(Action)Guard,boundary]);
                }catch(TargetInvocationException ex) when(
                    (phase=="correction" && ex.InnerException is OperationCanceledException) ||
                    (phase=="replacement" && ex.InnerException is InvalidOperationException)){ }
                Verify(phase=="replacement"?"Charlie":"Bravo");
                Require(callbacks==(phase=="missing"?0:1) && continued==0,"Unexpected continuation "+phase);
                Require(Volatile.Read(ref transitions)==initial+(phase=="replacement"?1:0),"Unexpected transition "+phase);
                Console.WriteLine($"PASS first-stage {phase}, no continuation");
                if(phase=="replacement")Route("previous tab","Bravo");
            }

            AutomationElement Unique(AutomationElement parent, ControlType type, string title) =>
                parent.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, type))
                    .Cast<AutomationElement>().Single(e => !e.Current.IsOffscreen && e.Current.IsEnabled &&
                        e.Current.Name.StartsWith(title, StringComparison.Ordinal));
            void Invoke(AutomationElement element) {
                var invoke = (InvokePattern)element.GetCurrentPattern(InvokePattern.Pattern);
                Guard();
                invoke.Invoke();
            }
            // Fixture setup uses only this disposable tab's close button.
            var bravo = Unique(chrome, ControlType.TabItem, "P010 Bravo");
            Require(bravo.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is true,
                "Expected Bravo before close");
            Invoke(Unique(bravo, ControlType.Button, "Close"));
            Verify("Charlie");
            // Closing can remove a tab before Chrome starts expanding its neighbors.
            WaitForStrip(2, quietMs: 500);
            Route("switch tabs", "Alpha");
            Route("switch to the other tab", "Charlie");
            var reopen = Method("ReopenTab").CreateDelegate<Func<nint, CancellationToken, Action, string>>();
            Guard();
            string reopened = reopen(window, timeout.Token, Guard);
            Require(reopened == "The browser reopened a tab.", "Reopen unverified: " + reopened);
            Verify("Bravo");
            Console.WriteLine("PASS closed Bravo, switched on a two-tab strip, reopened Bravo by actual browser shortcut");
            WaitForStrip(3);

            var toolbar = Method("ToolbarAction").CreateDelegate<Func<nint,string,CancellationToken,Action,Action<string>,string>>();
            int loaded = Volatile.Read(ref transitions);
            string reloaded = toolbar(window, "reload", timeout.Token, Guard, _ => {});
            Require(reloaded == "Refreshed the page." && SpinWait.SpinUntil(() => Volatile.Read(ref transitions) > loaded, 4000),
                "Reload unverified: " + reloaded);
            Verify("Bravo");
            Console.WriteLine("PASS reload -> new Bravo document");
            Invoke(Unique(chrome, ControlType.Hyperlink, "Visit Delta"));
            Verify("Delta");
            Require(SpinWait.SpinUntil(() => {
                Guard();
                try {
                    return chrome.FindAll(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document))
                        .Cast<AutomationElement>().Any(d => !d.Current.IsOffscreen &&
                            d.Current.Name.StartsWith("P010 Delta", StringComparison.Ordinal));
                } catch (ElementNotAvailableException) { return false; }
            }, 4000), "Delta document unavailable to accessibility");
            string back = (string)Method("FollowResult").Invoke(null, [window,"back",timeout.Token,null,false,null,null,false])!;
            Require(back.StartsWith("Showing "), "Back unverified: " + back);
            Verify("Bravo");
            Console.WriteLine("PASS back -> Bravo");
            string forward = toolbar(window, "forward", timeout.Token, Guard, _ => {});
            Require(forward == "Went forward one page.", "Forward unverified: " + forward);
            Verify("Delta");
            Require(GetCursorPos(out var after) && after == pointer, "Physical pointer moved");
            Console.WriteLine("PASS forward -> Delta, cursor unchanged");

            // A saved step older than its limit must not refuse a plain "go back".
            // An explicit undo of that step must still refuse.
            var expired = Activator.CreateInstance(desktop.GetNestedType("PageStep", BindingFlags.NonPublic)!,
                window, (uint)browser.Id, "expired", root + "Bravo", root + "Delta", 0L);
            bool undone = true;
            try { Method("FollowResult").Invoke(null, [window,"back",timeout.Token,null,false,expired,null,false]); }
            catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { undone = false; }
            Require(!undone, "Undo accepted an expired step");
            Verify("Delta");
            string plain = (string)Method("FollowResult").Invoke(null, [window,"back",timeout.Token,null,false,expired,null,true])!;
            Require(plain.StartsWith("Showing "), "Plain back refused: " + plain);
            Verify("Bravo");
            Require(toolbar(window, "forward", timeout.Token, Guard, _ => {}) == "Went forward one page.", "Forward after plain back");
            Verify("Delta");
            Console.WriteLine("PASS go back works after the saved step expires, undo still refuses");

            // "Close it" must close only the tab in view.
            int open = Tabs();
            Require(open == 3, $"Expected three tabs, found {open}");
            string closed = (string)Method("CloseRequested").Invoke(null, [window, "it", timeout.Token])!;
            Require(closed == "Requested tab close.", "Close it: " + closed);
            Require(SpinWait.SpinUntil(() => Tabs() == 2, 4000), $"Close it left {Tabs()} tabs");
            Guard();
            Require(reopen(window, timeout.Token, Guard) == "The browser reopened a tab.", "Reopen after close it");
            Verify("Delta");
            Require(Tabs() == 3, "The closed tab did not return");
            Console.WriteLine("PASS close it closed one tab and left the browser open");

            // Losing the foreground is distinct from a switch within the same window.
            // Minimize only our verified fixture. A delayed request must not restore it.
            bool minimized = false, refused = false;
            int prior = Volatile.Read(ref transitions);
            try {
                choose(window, relative("previous tab"), timeout.Token, false, () => {
                    Guard();
                    Require(ShowWindowAsync(window, 6) && SpinWait.SpinUntil(
                        () => IsIconic(window) && GetForegroundWindow() != window, 3000), "Fixture did not lose focus");
                    minimized = true;
                });
            // The harness loads the app by reflection, so it names the takeover type.
            } catch (Exception e) when (minimized && e.GetType().Name is "InputTakeoverException" or nameof(InvalidOperationException) &&
                (e.Message.Contains("active window changed") || e.Message.Contains("tab changed"))) {
                refused = true;
            }
            Thread.Sleep(250);
            Require(refused && IsIconic(window) && GetForegroundWindow() != window &&
                Volatile.Read(ref transitions) == prior, "Dispatched after focus loss");
            browser.Refresh();
            Require(!browser.HasExited && browser.MainWindowHandle == window && browser.MainWindowTitle.StartsWith("P010 Delta"),
                "Fixture identity changed while minimized");
            Require(ShowWindowAsync(window, 9) && SpinWait.SpinUntil(() => !IsIconic(window) &&
                Volatile.Read(ref transitions) > prior, 4000), "Fixture did not return");
            Verify("Delta");
            Require(GetCursorPos(out after) && after == pointer, "Physical pointer moved during focus loss");
            Console.WriteLine("PASS focus loss left Chrome minimized and Delta selected");
        } finally {
            timeout.Cancel();
            if (!browser.HasExited) browser.Kill(entireProcessTree: true);
            Require(browser.WaitForExit(10000), "Fixture failed to exit");
        }
    }
}
