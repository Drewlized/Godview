// Reads the same window with .NET's own library ("old"), with Windows' newer interface ("new"), and with the newer
// interface in a process that has loaded the old library first ("both"). Each mode is its own process.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Uia = Interop.UIAutomationClient;
using Old = System.Windows.Automation;

static class Program
{
    delegate bool Visit(nint h, nint d);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit v, nint d);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder t, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder t, int n);
    static string Kind(nint h) { var t = new StringBuilder(200); GetClassName(h, t, 200); return t.ToString(); }

    static int Main(string[] a)
    {
        if (a[0] == "pressed") { Pressed(a[1]); return 0; }
        if (a[0] == "boxes") { Boxes(); return 0; }
        string mode = a[0], process = a[1]; nint found = 0;
        for (int i = 0; i < 80 && found == 0; i++)
        {
            EnumWindows((h, _) =>
            {
                if (found != 0 || !IsWindowVisible(h)) return true;
                var t = new StringBuilder(200); if (GetWindowText(h, t, 200) == 0) return true;
                GetWindowThreadProcessId(h, out uint pid);
                try { using var p = Process.GetProcessById((int)pid); if (p.ProcessName.Equals(process, StringComparison.OrdinalIgnoreCase)) found = h; } catch (ArgumentException) { }
                return true;
            }, 0);
            if (found == 0) Thread.Sleep(250);
        }
        if (found == 0) { Console.WriteLine($"READ {process} {mode}: no window"); return 0; }
        var times = new List<string>(); int parts = 0, named = 0;
        for (int round = 0; round < 4; round++)
        {
            var clock = Stopwatch.StartNew();
            try { (parts, named) = mode is "old" or "null" or "empty" ? ReadOld(found, mode) : ReadNew(found, mode == "both"); times.Add(clock.ElapsedMilliseconds.ToString()); }
            catch (Exception e) { times.Add($"{clock.ElapsedMilliseconds} ({e.GetType().Name})"); }
        }
        Console.WriteLine($"READ {process} [{Kind(found)}] {mode}: {string.Join(" / ", times)} ms, {parts} parts, {named} named");
        if (mode is "old" or "null" or "empty") try { Detail(found, mode); } catch (Exception e) { Console.WriteLine($"  detail {mode}: {e.GetType().Name}"); }
        return 0;
    }
    // Each reader stays in its own method, so that "new" never loads the old library.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static (int, int) ReadOld(nint h, string mode)
    {
        if (!switched)
        {
            switched = true;
            // The library registers its translators once, on its first use.
            _ = Old.AutomationElement.RootElement.Current.ProcessId;
            if (mode == "null") Console.WriteLine($"  register null: {Register(null)}");
            if (mode == "empty") Console.WriteLine($"  register empty: {Register(keep = (_, _) => null)}");
        }
        var want = new Old.CacheRequest();
        want.Add(Old.AutomationElement.NameProperty); want.Add(Old.AutomationElement.ControlTypeProperty); want.Add(Old.AutomationElement.BoundingRectangleProperty);
        using (want.Activate())
        {
            var all = Old.AutomationElement.FromHandle(h).FindAll(Old.TreeScope.Subtree, Old.Condition.TrueCondition);
            int named = 0; foreach (Old.AutomationElement x in all) if (!string.IsNullOrWhiteSpace(x.Cached.Name)) named++;
            return (all.Count, named);
        }
    }
    // A window of plain Windows text boxes. Only the private ones may be told apart by what the reader says.
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowExW(uint ex, string kind, string text, uint style, int x, int y, int w, int h, nint owner, nint menu, nint module, nint extra);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint LoadLibraryW(string file);
    [StructLayout(LayoutKind.Sequential)] struct Msg { public nint h; public uint m; public nint w, l; public uint t; public int x, y; }
    [DllImport("user32.dll")] static extern int GetMessageW(out Msg m, nint h, uint a, uint b);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref Msg m);
    [DllImport("user32.dll")] static extern nint DispatchMessageW(ref Msg m);
    [DllImport("user32.dll")] static extern nint SendMessageW(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern nint Ask(nint h, uint m, out int from, out int to, uint how, uint limit, out nint result);
    static void Boxes()
    {
        LoadLibraryW("msftedit.dll");
        nint top = CreateWindowExW(0, "STATIC", "Text boxes", 0x10CF0000, 50, 50, 500, 400, 0, 0, 0, 0); int y = 10;
        foreach (var (kind, text, style) in new[] { ("EDIT", "plain", 0u), ("EDIT", "private", 0x20u), ("EDIT", "readonly", 0x800u), ("RICHEDIT50W", "richplain", 0u), ("RICHEDIT50W", "richprivate", 0x20u) })
        { CreateWindowExW(0, "STATIC", text + " label", 0x50000000, 10, y, 200, 20, top, 0, 0, 0); nint box = CreateWindowExW(0, kind, text, 0x50810000 | style, 220, y, 200, 24, top, 0, 0, 0); if (text != "readonly") SendMessageW(box, 0xB1, 1, 4); y += 40; }
        while (GetMessageW(out var m, 0, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessageW(ref m); }
    }
    [StructLayout(LayoutKind.Sequential)] struct Place { public int X, Y; }
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromPoint(Place at, [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible? found, [MarshalAs(UnmanagedType.Struct)] out object child);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Place at);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    static void Chord(byte key) { keybd_event(17, 0, 0, 0); keybd_event(key, 0, 0, 0); keybd_event(key, 0, 2, 0); keybd_event(17, 0, 2, 0); Thread.Sleep(1200); }
    // Which reader knows that a toolbar button is pressed?
    static void Pressed(string process)
    {
        nint h = Process.GetProcessesByName(process).Select(p => p.MainWindowHandle).FirstOrDefault(x => x != 0); SetForegroundWindow(h); Thread.Sleep(500);
        _ = Old.AutomationElement.RootElement.Current.ProcessId; Register(null);
        void Look(string when)
        {
            foreach (var name in new[] { "Bold", "Align Center", "Center", "Center Horizontally", "Align Left", "Left" })
                foreach (Old.AutomationElement a in Old.AutomationElement.FromHandle(h).FindAll(Old.TreeScope.Descendants, new Old.PropertyCondition(Old.AutomationElement.NameProperty, name)))
                {
                    var r = a.Current.BoundingRectangle; string at = "empty";
                    if (!r.IsEmpty)
                    {
                        var p = new Place { X = (int)(r.Left + r.Width / 2), Y = (int)(r.Top + r.Height / 2) };
                        int hr = AccessibleObjectFromPoint(p, out var part, out object child);
                        child ??= 0; at = part == null ? "hr " + hr : "hr " + hr + " " + Try(() => $"\"{part.get_accName(child)}\" role {part.get_accRole(child)} state {part.get_accState(child)} child {child} under {Kind(WindowFromPoint(p))}");
                    }
                    Console.WriteLine($"  pressed {when}: {a.Current.ControlType.ProgrammaticName} \"{a.Current.Name}\" off={a.Current.IsOffscreen} {r} at point: {at}; patterns {string.Join(",", a.GetSupportedPatterns().Select(x => x.ProgrammaticName))}");
                }
        }
        Look("before"); Chord((byte)'B'); Look("after Ctrl+B"); Chord((byte)'E'); Look("after Ctrl+E");
    }
    static string Try(Func<string> read) { try { return read(); } catch (Exception e) { return e.GetType().Name; } }
    static bool switched;
    static Translate? keep;
    [return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_UNKNOWN)]
    delegate object[]? Translate(nint h, int kind);
    [DllImport("UIAutomationCore.dll", EntryPoint = "UiaRegisterProviderCallback")] static extern int Register(Translate? translate);
    // What can be done with the parts, and one line that shows whether two modes read the same.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Detail(nint h, string mode)
    {
        var want = new Old.CacheRequest();
        var can = new[] { Old.AutomationElement.IsInvokePatternAvailableProperty, Old.AutomationElement.IsTogglePatternAvailableProperty, Old.AutomationElement.IsValuePatternAvailableProperty, Old.AutomationElement.IsExpandCollapsePatternAvailableProperty,
            Old.AutomationElement.IsSelectionItemPatternAvailableProperty, Old.AutomationElement.IsTextPatternAvailableProperty, Old.AutomationElement.IsScrollPatternAvailableProperty };
        foreach (var x in can.Append(Old.AutomationElement.NameProperty).Append(Old.AutomationElement.ControlTypeProperty)) want.Add(x);
        using (want.Activate())
        {
            var all = Old.AutomationElement.FromHandle(h).FindAll(Old.TreeScope.Subtree, Old.Condition.TrueCondition).Cast<Old.AutomationElement>().ToArray();
            if (Kind(h) == "Static" || Kind(h).StartsWith("Chrome_")) foreach (var x in all.Where(e => Kind(h) == "Static" || e.Current.ControlType == Old.ControlType.Edit)) Console.WriteLine($"  box {mode}: marked={(x.Current.NativeWindowHandle == 0 ? "" : Ask(x.Current.NativeWindowHandle, 0xB0, out int from, out int to, 2, 300, out _) + ":" + from + "-" + to)} {x.Current.ClassName} {x.Current.ControlType.ProgrammaticName} \"{x.Current.Name}\" private={x.Current.IsPassword} value={(x.TryGetCurrentPattern(Old.ValuePattern.Pattern, out var v) ? Try(() => ((Old.ValuePattern)v).Current.Value + " readonly=" + ((Old.ValuePattern)v).Current.IsReadOnly) : "none")} text={(x.TryGetCurrentPattern(Old.TextPattern.Pattern, out var t) ? Try(() => ((Old.TextPattern)t).DocumentRange.GetText(50)) : "none")}");
            Console.WriteLine($"  can {mode}: " + string.Join(" ", can.Select(x => x.ProgrammaticName.Split('.')[1].Replace("Is", "").Replace("PatternAvailableProperty", "") + "=" + all.Count(e => e.GetCachedPropertyValue(x) is true))));
            Console.WriteLine($"  kinds {mode}: " + string.Join(" ", all.GroupBy(e => e.Cached.ControlType?.ProgrammaticName.Split('.')[1] ?? "none").OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}/{g.Count(e => !string.IsNullOrWhiteSpace(e.Cached.Name))}")));
        }
    }
    [MethodImpl(MethodImplOptions.NoInlining)] static void LoadOld(nint h) => _ = Old.AutomationElement.FromHandle(h).Current.Name;
    [MethodImpl(MethodImplOptions.NoInlining)]
    static (int, int) ReadNew(nint h, bool loadOld)
    {
        if (loadOld) LoadOld(h);
        Uia.IUIAutomation uia = new Uia.CUIAutomation8();
        var want = uia.CreateCacheRequest(); want.AddProperty(30005); want.AddProperty(30003); want.AddProperty(30001);
        var all = uia.ElementFromHandle(h).FindAllBuildCache(Uia.TreeScope.TreeScope_Subtree, uia.CreateTrueCondition(), want);
        int named = 0; for (int i = 0; i < all.Length; i++) if (!string.IsNullOrWhiteSpace(all.GetElement(i).CachedName)) named++;
        return (all.Length, named);
    }
}
