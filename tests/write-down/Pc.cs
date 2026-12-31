using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// The hands on a real Windows: new notes through the app's own code. It opens three Notepad pages of its own, reads them back, and never
/// saves, closes or changes anything else. No sound, no browser, no AI model.
/// </summary>
static class Pc
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, nint p);
    delegate bool Each(nint h, nint p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(nint parent, Each each, nint p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint SendMessageW(nint h, uint message, nint size, StringBuilder? text);
    /// <summary>What stands in the visible page of this Notepad, read without the app's own code.</summary>
    static string? Page(nint h)
    {
        string? found = null;
        EnumChildWindows(h, (c, _) =>
        {
            var kind = new StringBuilder(64); GetClassNameW(c, kind, 64);
            if (kind.ToString() is not ("Edit" or "RichEditD2DPT") || !IsWindowVisible(c)) return true;
            var text = new StringBuilder((int)SendMessageW(c, 14, 0, null) + 1); SendMessageW(c, 13, text.Capacity, text);
            found = text.ToString().Replace("\r\n", "\n").Replace('\r', '\n').Trim(); return false;
        }, 0);
        return found;
    }
    static string Title(nint h) { var s = new StringBuilder(200); GetWindowTextW(h, s, 200); return s.ToString(); }
    static nint[] Notes()
    {
        var found = new List<nint>();
        EnumWindows((h, _) => { GetWindowThreadProcessId(h, out uint pid); try { if (IsWindowVisible(h) && Process.GetProcessById((int)pid).ProcessName.Equals("notepad", StringComparison.OrdinalIgnoreCase) && Title(h) != "") found.Add(h); } catch (ArgumentException) { } return true; }, 0);
        return [.. found];
    }
    internal static int Run(App app)
    {
        if (!OperatingSystem.IsWindows()) { Console.WriteLine("Only on Windows"); return 2; }
        int failed = 0;
        void Say(string name, bool ok, string more = "") { if (!ok) failed++; Console.WriteLine((ok ? "ok      " : "FAILED  ") + name + (more == "" ? "" : ": " + more)); }
        if (Notes().Length > 0) { Console.WriteLine("Notepad is open. Nothing was tried. Run this when no Notepad window is open."); return 2; }
        string mark = "GODVIEW test " + DateTime.Now.ToString("HHmmss");
        string[] texts = [mark + " one\n18% of 64 is 11.52.", mark + " two\nFlour\nEggs\nMilk", mark + " three: naïve café, 8,849 m – 日本"];
        int gates = 0;
        foreach (string text in texts)
        {
            var watch = Stopwatch.StartNew(); string? why;
            try { why = (string?)app.Call("Desktop", "WriteNote", text, (Action)(() => gates++), CancellationToken.None); } catch (Exception e) { why = e.Message; }
            Say("new note: " + text.Split('\n')[0], why == null, why ?? $"{watch.ElapsedMilliseconds} ms");
            var h = GetForegroundWindow();
            Console.WriteLine($"        front window: {Title(h)}, {Notes().Length} Notepad windows");
            if (why != null) try { app.Call("Desktop", "Check", h, false); } catch (Exception e) { Console.WriteLine("        GODVIEW may not use this window: " + e.Message); }
            string? there = Page(h);
            Say("only this text stands there", there == text, there ?? "nothing readable");
        }
        Say("it asked before every step whether it may go on", gates >= texts.Length * 2, gates.ToString());
        // "Stop" before the words go in: a new page may open, but it stays empty.
        using var stop = new CancellationTokenSource(); int asked = 0; string end = "it went on";
        try { end = (string?)app.Call("Desktop", "WriteNote", mark + " MUST NOT APPEAR", (Action)(() => { if (++asked == 2) { stop.Cancel(); stop.Token.ThrowIfCancellationRequested(); } }), stop.Token) ?? "it wrote"; }
        catch (Exception e) { end = "stopped (" + (e.InnerException ?? e).GetType().Name + ")"; }
        string? last = Page(GetForegroundWindow());
        Say("stop leaves the page empty", end.StartsWith("stopped") && last?.Contains("MUST NOT") != true, end);
        // In the classic Notepad every note is a window. In the new one they can be pages of one window, and only the front page can be read.
        foreach (var h in Notes()) Console.WriteLine($"        still open: {Title(h)}: {Page(h)?.Replace("\n", " / ")}");
        Console.WriteLine(failed == 0 ? "ALL OK. Close the test notes without saving." : failed + " FAILED. Close the test notes without saving.");
        return failed == 0 ? 0 : 1;
    }
}
