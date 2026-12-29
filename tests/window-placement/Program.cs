using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Runtime.Loader;

internal static class Program
{
    static int passed;

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1) throw new ArgumentException("Pass the production DrewOrbit.dll path.");
            var appPath = Path.GetFullPath(args[0]);
            var appDirectory = Path.GetDirectoryName(appPath)!;
            AssemblyLoadContext.Default.Resolving += (context, name) =>
            {
                var candidate = Path.Combine(appDirectory, name.Name + ".dll");
                return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
            };
            var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(appPath);
            var desktop = assembly.GetType("DrewOrbit.Desktop", true)!;
            var monitorType = desktop.GetNestedType("Monitor", BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new MissingMemberException("DrewOrbit.Desktop.Monitor");
            var constructor = monitorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Single(c => c.GetParameters().Length == 4);
            var verifier = desktop.GetMethod("PlacementStillMatches", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new MissingMethodException("Desktop.PlacementStillMatches");

            object Monitor(int number, string device, Rectangle bounds, bool primary) =>
                constructor.Invoke(new object[] { number, device, bounds, primary });
            Array Layout(params object[] monitors)
            {
                var result = Array.CreateInstance(monitorType, monitors.Length);
                for (var i = 0; i < monitors.Length; i++) result.SetValue(monitors[i], i);
                return result;
            }
            bool Matches(Array original, Array current, Rectangle bounds, object expected) =>
                (bool)(verifier.Invoke(null, new object?[] { original, current, bounds, expected })
                    ?? throw new InvalidOperationException("Placement verifier returned null."));
            void Check(bool condition, string name)
            {
                if (!condition) throw new InvalidOperationException("FAIL " + name);
                Console.WriteLine("PASS " + name);
                passed++;
            }

            var primary = Monitor(1, "DISPLAY1", new Rectangle(-1920, 0, 1920, 1080), true);
            var secondary = Monitor(2, "DISPLAY2", new Rectangle(0, 0, 2560, 1440), false);
            var initial = Layout(primary, secondary);
            var current = Layout(
                Monitor(1, "DISPLAY1", new Rectangle(-1920, 0, 1920, 1080), true),
                Monitor(2, "DISPLAY2", new Rectangle(0, 0, 2560, 1440), false));

            Check(Matches(initial, current, new Rectangle(200, 100, 1200, 800), secondary),
                "unchanged two-display topology confirms the requested display");
            Check(!Matches(initial,
                    Layout(Monitor(1, "DISPLAY1", new Rectangle(-1600, 0, 1600, 900), true),
                           Monitor(2, "DISPLAY2", new Rectangle(0, 0, 2560, 1440), false)),
                    new Rectangle(200, 100, 1200, 800), secondary),
                "changed monitor geometry rejects a stale confirmation");
            Check(!Matches(initial,
                    Layout(Monitor(1, "DISPLAY1", new Rectangle(-1920, 0, 1920, 1080), true)),
                    new Rectangle(200, 100, 1200, 800), secondary),
                "disconnected monitor rejects a stale confirmation");
            Check(!Matches(initial,
                    Layout(Monitor(2, "DISPLAY2", new Rectangle(0, 0, 2560, 1440), false),
                           Monitor(1, "DISPLAY1", new Rectangle(-1920, 0, 1920, 1080), true)),
                    new Rectangle(200, 100, 1200, 800), secondary),
                "reordered monitor enumeration rejects a stale confirmation");
            Check(!Matches(initial, current, new Rectangle(-1800, 80, 1200, 800), secondary),
                "a window on the wrong display is not reported as correctly placed");
            var single = Layout(Monitor(1, "DISPLAY1", new Rectangle(0, 0, 1920, 1080), true));
            Check(Matches(single,
                    Layout(Monitor(1, "DISPLAY1", new Rectangle(0, 0, 1920, 1080), true)),
                    new Rectangle(40, 40, 800, 600), single.GetValue(0)!),
                "unchanged single-display topology confirms placement");
            Console.WriteLine("Window placement topology checks: " + passed + "/6 passed.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("WINDOW_PLACEMENT FAIL " + error);
            return 1;
        }
    }
}
