using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
// Asks the built app which programs it lists, and lets it start each named one. Usage: RealApps <app folder> <name> [name]
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => File.Exists(Path.Combine(folder, n.Name + ".dll")) ? c.LoadFromAssemblyPath(Path.Combine(folder, n.Name + ".dll")) : null;
var apps = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "DrewOrbit.dll")).GetType("DrewOrbit.Apps", true)!;
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var found = ((Array)apps.GetMethod("Discover", Any)!.Invoke(null, null)!).Cast<object>().Select(a => (Name: (string)a.GetType().GetProperty("Name")!.GetValue(a)!, Target: (string)a.GetType().GetProperty("Target")!.GetValue(a)!)).ToArray();
Console.WriteLine($"GODVIEW lists {found.Length} programs");
int bad = 0;
foreach (string name in args.Skip(1))
{
    var app = found.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    if (app.Name == null) { Console.WriteLine($"FAIL {name} is not in the list"); bad++; continue; }
    Console.WriteLine($"PASS {name} is listed: {app.Target}");
    try { apps.GetMethod("Open", Any, [typeof(string)])!.Invoke(null, [app.Name]); } catch (TargetInvocationException e) { Console.WriteLine($"FAIL {name} doesn't start: {e.InnerException?.Message}"); bad++; continue; }
    string process = Path.GetFileNameWithoutExtension(app.Target); bool runs = false;
    for (int i = 0; i < 60 && !runs; i++) { Thread.Sleep(500); runs = Process.GetProcessesByName(process).Length > 0; }
    Console.WriteLine((runs ? "PASS " : "FAIL ") + $"{name} runs as {process}"); if (!runs) bad++;
}
return bad;
