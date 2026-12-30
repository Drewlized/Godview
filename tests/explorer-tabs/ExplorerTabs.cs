using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

// Real File Explorer tabs on GitHub's disposable Windows desktop. It never runs on a personal PC.
static class ExplorerTabs {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint window, StringBuilder text, int length);
    static void Require(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
    static string Title(nint h) { var b = new StringBuilder(600); GetWindowText(h, b, 600); return b.ToString(); }

    [STAThread]
    static void Main(string[] args) {
        Require(Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" &&
            Environment.GetEnvironmentVariable("P010_RUNNER") == "github-hosted" && args.Length == 1, "Use the disposable Windows CI job.");
        var desktop = Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("DrewOrbit.Desktop", true)!;
        MethodInfo Method(string name) => desktop.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingMethodException(name);
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "godview-" + Guid.NewGuid().ToString("N"));
        string[] folders = [Path.Combine(root, "Reports"), Path.Combine(root, "Reports 2024")];
        foreach (var f in folders) Directory.CreateDirectory(Path.Combine(f, "Inside " + Path.GetFileName(f)));
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        List<dynamic> Views(nint h) {
            var found = new List<dynamic>();
            foreach (dynamic w in shell.Windows())
                try { if (h == 0 ? ((string)w.Document.Folder.Self.Path).StartsWith(root) : (long)w.HWND == h) found.Add(w); } catch { }
            return found;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folders[0] + "\"") { UseShellExecute = false });
        Require(SpinWait.SpinUntil(() => Views(0).Count == 1, 30000), "Explorer did not open the folder");
        nint window = (nint)(long)Views(0)[0].HWND;
        try {
            var frame = AutomationElement.FromHandle(window);
            AutomationElement[] Tabs() => frame.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem)).Cast<AutomationElement>().ToArray();
            var add = frame.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button))
                .Cast<AutomationElement>().FirstOrDefault(b => b.Current.AutomationId == "AddButton" || b.Current.Name.Contains("new tab", StringComparison.OrdinalIgnoreCase));
            Require(add != null, "This Explorer has no tabs");
            ((InvokePattern)add!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            Require(SpinWait.SpinUntil(() => Tabs().Length == 2 && Views(window).Count == 2, 15000), $"No second tab: {Tabs().Length} tabs, {Views(window).Count} views");
            foreach (var v in Views(window))
                if (!((string)v.Document.Folder.Self.Path).StartsWith(root)) v.Navigate2(folders[1]);
            Require(SpinWait.SpinUntil(() => Views(0).Count == 2, 15000), "The second tab did not open its folder");
            foreach (var v in Views(window)) v.Document.SelectItem(v.Document.Folder.Items().Item(0), 29);
            for (int i = 0; i < 2; i++) {
                string name = Path.GetFileName(folders[i]);
                var tab = Tabs().Single(t => t.Current.Name == name || t.Current.Name.StartsWith(name + ",") || t.Current.Name.StartsWith(name + " -"));
                ((SelectionItemPattern)tab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
                Thread.Sleep(1500);
                Console.WriteLine($"Title: {Title(window).Replace(root, "<root>")}");
                var tabs = Views(window).Select(v => ((string)v.Document.Folder.Title, (string)v.Document.Folder.Self.Path)).ToArray();
                int visible = (int)Method("VisibleExplorerTab").Invoke(null, [Title(window), tabs])!;
                Require(visible >= 0 && tabs[visible].Item2 == folders[i], $"Tab in view is {name}, chosen {visible}");
                Console.WriteLine("PASS the tab in view is " + name);
                try {
                    string selected = (string)Method("SelectedFolder").Invoke(null, [window])!;
                    Require(selected == Path.Combine(folders[i], "Inside " + name), "Wrong folder selected");
                    Console.WriteLine("PASS rename would use the folder selected in " + name);
                } catch (TargetInvocationException e) when (e.InnerException!.Message is var why && (why.Contains("elevated") || why.Contains("administrator"))) {
                    Console.WriteLine("SKIP the full selection, because Explorer is elevated on this machine");
                }
            }
        } finally {
            foreach (var v in Views(window)) try { v.Quit(); } catch { }
            Directory.Delete(root, true);
        }
    }
}
