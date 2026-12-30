using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Automation;

// Runs one build of GODVIEW against real windows on GitHub's disposable Windows desktop. Never on a personal PC.
// Arguments: DrewOrbit.dll, the made-up window's program, "measure" or "require".
static class Trial {
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] input, int size);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public uint Type; [FieldOffset(20)] public uint Flags; }
    static int failed;
    static bool require;
    // Says where the trial is, and ends it when one place takes too long. A silent wait tells nothing.
    static readonly ConcurrentDictionary<int, Process> children = new();
    static readonly Stopwatch clockAll = Stopwatch.StartNew();
    static string stage = "start"; static long stageAt;
    static void At(string where) { stage = where; Interlocked.Exchange(ref stageAt, clockAll.ElapsedMilliseconds); }
    static void Watch() => new Thread(() => {
        while (true) {
            Thread.Sleep(1000); long now = clockAll.ElapsedMilliseconds;
            if (now - Interlocked.Read(ref stageAt) < 45000 && now < 12 * 60000) continue;
            Console.WriteLine($"FAIL the trial stood still or ran out of time after {now / 1000} s, at: {stage}");
            foreach (var p in children.Values) try { p.Kill(); } catch { }
            Environment.Exit(3);
        }
    }) { IsBackground = true }.Start();
    static void Check(bool ok, string what, bool always = false) {
        Console.WriteLine((ok ? "PASS " : require || always ? "FAIL " : "OLD-FAULT ") + what);
        if (!ok && (require || always)) failed++;
    }
    static void Click() { // A person's click: pressed and released at once.
        var clicks = new Input[] { new() { Flags = 2 }, new() { Flags = 4 } };
        if (SendInput(2, clicks, Marshal.SizeOf<Input>()) != 2) throw new InvalidOperationException("Windows refused the trial's click");
    }
    sealed class Shown : IDisposable {
        readonly Process p; internal nint H; internal readonly ConcurrentQueue<(string What, long At)> Log = new();
        internal Shown(string exe, params object[] args) {
            var s = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardOutput = true };
            foreach (var x in args) s.ArgumentList.Add(x.ToString()!);
            p = Process.Start(s)!; children[p.Id] = p;
            var ready = new ManualResetEventSlim();
            new Thread(() => {
                while (p.StandardOutput.ReadLine() is { } line) {
                    var w = line.Split(' ');
                    if (w[0] == "ready") { H = nint.Parse(w[1]); ready.Set(); } else Log.Enqueue((w[0], long.Parse(w[1])));
                }
            }) { IsBackground = true }.Start();
            if (!ready.Wait(30000)) throw new InvalidOperationException("The trial window did not open");
            Thread.Sleep(500);
        }
        public void Dispose() { children.TryRemove(p.Id, out _); try { p.Kill(); p.WaitForExit(5000); } catch { } p.Dispose(); }
    }
    [STAThread]
    static int Main(string[] a) {
        // A window that stays open would keep the output open, and the whole job would wait for it.
        try { return Run(a); }
        catch (Exception e) { Console.WriteLine("FAIL the trial broke off at: " + stage + ". " + e); return 2; }
        finally { foreach (var p in children.Values) try { p.Kill(); } catch { } }
    }
    static int Run(string[] a) {
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") throw new InvalidOperationException("Use the disposable Windows CI job.");
        Watch();
        var app = Assembly.LoadFrom(Path.GetFullPath(a[0])); string exe = Path.GetFullPath(a[1]); require = a[2] == "require";
        const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        var desktop = app.GetType("DrewOrbit.Desktop", true)!; var picture = app.GetType("DrewOrbit.Operator", true)!;
        // The arrow's trip to the target takes its normal time, as in the app.
        desktop.GetField("PointerFeedback", Any)!.SetValue(null, (Action<Point, bool, CancellationToken>)((_, _, _) => { }));
        object? Call(Type t, string name, params object?[] args) {
            var m = t.GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length >= args.Length && m.GetParameters().Skip(args.Length).All(p => p.IsOptional)
                && args.Zip(m.GetParameters()).All(z => z.First == null || z.Second.ParameterType.IsInstanceOfType(z.First)));
            try { return m.Invoke(null, args.Concat(m.GetParameters().Skip(args.Length).Select(p => p.DefaultValue)).ToArray()); }
            catch (TargetInvocationException e) { throw e.InnerException!; }
        }
        string Do(string name, params object?[] args) {
            At(name + " in " + stage.Split(" in ")[^1]);
            try { return (string)Call(desktop, name, args)!; } catch (OperationCanceledException) { return "stopped"; } catch (Exception e) { return e.Message; }
        }
        string Scroll(nint h) => Do("NavigateScroll", h, "scroll down", default(CancellationToken), null);
        string Named(string name) => Do("FocusNamedTab", name, default(CancellationToken), "", null);
        string Numbered(nint h, int n) => Do("ChooseTab", h, n, default(CancellationToken), false, null);
        void Tab(nint h, string name) {
            var tab = AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem), new PropertyCondition(AutomationElement.NameProperty, name)));
            ((SelectionItemPattern)tab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); Thread.Sleep(120);
        }
        string Selected(nint h) => AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(SelectionItemPattern.IsSelectedProperty, true))
            .Cast<AutomationElement>().First(e => e.Current.ControlType == ControlType.TabItem).Current.Name;
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        Console.WriteLine($"Display {screen.Width}x{screen.Height}");

        using (var w = new Shown(exe, "pages", 40, 40, 700, 600)) {
            SetForegroundWindow(w.H); Thread.Sleep(300);
            Console.WriteLine("The trial window is in front: " + (GetForegroundWindow() == w.H));
            foreach (var (what, run) in new (string, Func<string>)[] { ("scroll", () => Scroll(w.H)), ("tab by name", () => Named("pictures")), ("tab by number", () => Numbered(w.H, 2)) }) {
                SetCursorPos(600, 90); // Empty space beside the tabs.
                void Fresh() { Tab(w.H, "Letters"); Tab(w.H, "Music"); Thread.Sleep(150); w.Log.Clear(); }
                Fresh(); var clock = Stopwatch.StartNew(); var said = run(); double whole = clock.Elapsed.TotalMilliseconds; Thread.Sleep(60);
                double acted = w.Log.IsEmpty ? 0 : whole;
                Check(!w.Log.IsEmpty, $"{what} works when nothing happens: {said}", true);
                if (acted == 0) continue;
                Console.WriteLine($"     {what} takes {whole:0} ms, at {clockAll.Elapsed.TotalSeconds:0} s");
                int stopped = 0, before = 0, late = 0, tries = 24; double worst = 0; var words = new Dictionary<string, int>();
                for (int i = 0; i < tries; i++) {
                    At($"{what}, try {i + 1}"); Fresh(); long clicked = 0; double wait = 40 + whole * i / tries;
                    var person = new Thread(() => { var c = Stopwatch.StartNew(); while (c.Elapsed.TotalMilliseconds < wait) Thread.SpinWait(200); Click(); clicked = Stopwatch.GetTimestamp(); });
                    person.Start(); said = run(); person.Join(); Thread.Sleep(80);
                    words[said] = words.GetValueOrDefault(said) + 1;
                    if (!w.Log.TryPeek(out var first)) { stopped++; continue; }
                    double after = Stopwatch.GetElapsedTime(clicked, first.At).TotalMilliseconds;
                    if (after <= 0) before++; else { worst = Math.Max(worst, after); if (after > 60) late++; }
                }
                // One request can already be on its way to a busy window, so up to 60 ms is not a missed click.
                Check(late == 0, $"{what}, a click at {tries} moments over {whole:0} ms: stopped {stopped}, acted before the click {before}, acted more than 60 ms after it {late}, longest {worst:0} ms");
                foreach (var (text, count) in words) Console.WriteLine($"     {count} x {text}");
            }
            At("covered tab");
            Tab(w.H, "Music");
            using (var cover = new Shown(exe, "cover", 60, 40, 400, 120)) {
                SetForegroundWindow(w.H); Thread.Sleep(200); w.Log.Clear();
                var said = Named("pictures"); Thread.Sleep(100);
                Check(Selected(w.H) == "Music" && said.Contains("covered"), "a tab behind another app is left alone: " + said);
            }
            Tab(w.H, "Music"); Check(Named("pictures").StartsWith("Showing") && Selected(w.H) == "Pictures", "the same tab once nothing covers it", true);
            At("two covers");
            using (var one = new Shown(exe, "cover", 300, 300, 330, 260)) using (var two = new Shown(exe, "cover", 300, 300, 330, 260)) {
                var region = new Rectangle(40, 40, 700, 600);
                var covers = (Rectangle[]?)Call(picture, "Covers", w.H, region);
                Console.WriteLine("Covers: " + (covers == null ? "unknown" : string.Join(" ", covers)));
                Check(covers != null && covers.Length >= 2 && (bool)Call(picture, "MostlyVisible", region, covers)!, "two windows over the same fifth count once");
            }
        }
        At("window off the edge");
        var gap = new Point(screen.Right + 100, 300);
        using (var w = new Shown(exe, "pages", screen.Right - 330, 60, 900, 600)) {
            SetForegroundWindow(w.H); Thread.Sleep(300);
            var there = WindowFromPoint(gap);
            Console.WriteLine($"Windows names {(there == 0 ? "no window" : there == w.H ? "the trial window" : "another window")} beside the display");
            var said = Scroll(w.H); Thread.Sleep(80);
            Check(w.Log.Any(x => x.What == "scroll") && said == "Scrolled down.", "a window hanging off the edge scrolls: " + said);
            using var cover = new Shown(exe, "cover", screen.Right - 330, 60, 330, 600);
            SetForegroundWindow(w.H); Thread.Sleep(200); w.Log.Clear();
            said = Scroll(w.H); Thread.Sleep(80);
            Check(w.Log.IsEmpty && said.Contains("covered"), "and is refused when the part that shows is covered: " + said);
        }
        Console.WriteLine(failed == 0 ? "The trial finished." : failed + " failed.");
        return failed == 0 ? 0 : 1;
    }
}
