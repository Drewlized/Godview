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
