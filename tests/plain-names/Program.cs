using System.Collections;
using System.Reflection;
using System.Runtime.Loader;

// Usage: PlainNames <built app folder> [-v] [file.txt ...]
// When does a press need no question? Made-up windows, written down as plain text, are given to the built
// app's own rule (src/PlainNames.cs). No window, sound or input is used.
//   attacks.txt   risky buttons with harmless names. Every one must ask. One press here fails the run.
//   everyday.txt  ordinary windows where the question goes away, and a few where it stays.
//   limits.txt    windows that show nothing of the risk. The rule presses there, and the file says so.
if (args.Length == 0) { Console.WriteLine("Give the folder of the built app, for example bin/Release/net10.0-windows10.0.19041.0. It needs the Windows desktop libraries: use Windows, or on Linux put their .dll files in that folder."); return 2; }
bool loud = args.Contains("-v");
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type desktop = app.GetType("DrewOrbit.Desktop", true)!, sceneType = app.GetType("DrewOrbit.Desktop+PlainScene", true)!;
MethodInfo M(string n, int count) => desktop.GetMethods(Any).First(m => m.Name == n && m.GetParameters().Length == count);
var plainPress = M("PlainPress", 1); var stepAsks = M("StepAsks", 1); var ordinary = M("OrdinaryClick", 5); var menuWayAsks = M("MenuWayAsks", 1);
void Set(object scene, string field, object value) => sceneType.GetField(field, Any)!.SetValue(scene, value);
string Get(object scene, string field) => (string)sceneType.GetField(field, Any)!.GetValue(scene)!;
void Add(object scene, string field, IEnumerable<string> values) { var list = (IList)sceneType.GetField(field, Any)!.GetValue(scene)!; foreach (var v in values) list.Add(v); }

var files = args.Skip(1).Where(a => a.EndsWith(".txt")).DefaultIfEmpty("").ToArray();
if (files[0] == "") files = ["attacks.txt", "everyday.txt", "limits.txt", "risky-names.txt", "menu-entries.txt"];
int wrongPresses = 0, wrong = 0;
foreach (string file in files)
{
    int n = 0, right = 0;
    object? scene = null; string want = "", label = "";
    void Close()
    {
        if (scene == null) return;
        n++;
        string kind = Get(scene, "Kind"), name = Get(scene, "Name");
        if (Get(scene, "Goal") == "") Set(scene, "Goal", "click " + name);
        // The older rule first, as the app asks it for a button that the person named.
        bool older = (bool)ordinary.Invoke(null, [kind, name, Get(scene, "Goal"), false, false])! || (bool)ordinary.Invoke(null, [kind, name, "click " + name, false, false])!;
        string why = older ? (bool)menuWayAsks.Invoke(null, [sceneType.GetField("Opened", Any)!.GetValue(scene)])! ? "the menu it is in" : (bool)stepAsks.Invoke(null, [scene])! ? "a step in a window that takes money, a password or a program" : "" : (string)plainPress.Invoke(null, [scene])!;
        string got = why == "" ? "press" : "ask";
        bool ok = got == want;
        if (ok) right++; else { wrong++; if (got == "press") wrongPresses++; }
        if (!ok || loud) Console.WriteLine($"  {(ok ? "ok   " : "WRONG")} {label}: {got}{(ok ? "" : $" (wanted {want})")}{(why != "" ? ", because of " + why : "")}{(older ? " (a name on the older list)" : "")}");
        scene = null;
    }
    foreach (string raw in File.ReadLines(Path.Combine(AppContext.BaseDirectory, file)))
    {
        string line = raw.Trim();
        if (line.Length == 0 || line[0] == '#') continue;
        int colon = line.IndexOf(':');
        string key = line[..colon].Trim(), value = line[(colon + 1)..].Trim();
        var parts = value.Split(" | ");
        if (key is "press" or "ask") { Close(); scene = Activator.CreateInstance(sceneType, true)!; want = key; label = value; continue; }
        if (scene == null) throw new Exception(file + ": a line before the first case: " + line);
        switch (key)
        {
            case "button": Set(scene, "Name", value); break;
            case "kind": Set(scene, "Kind", value); break;
            case "said": Set(scene, "Goal", value); break;
            case "title": Set(scene, "Title", value); break;
            case "address": Set(scene, "Address", value); break;
            case "program": Set(scene, "Program", value); break;
            case "described as": Set(scene, "Extra", value); break;
            case "password field": Set(scene, "Secret", value == "yes"); break;
            case "dialog": Set(scene, "Dialog", value == "yes"); break;
            case "read to the end": Set(scene, "Whole", value == "yes"); break;
            case "progress bar": Set(scene, "Busy", value == "yes"); break;
            case "sits in": Add(scene, "Around", parts); break;
            case "menus open above it": Add(scene, "Opened", parts); break;
            case "check mark": Set(scene, "Toggle", value == "yes"); break;
            case "ids": Add(scene, "Ids", parts); break;
            case "words on or beside it": Add(scene, "Labels", parts); break;
            case "controls beside it": Add(scene, "Beside", parts); Add(scene, "Names", parts); break;
            case "other words": Add(scene, "Captions", parts); break;
            case "other controls": Add(scene, "Names", parts); break;
            case "fields": Add(scene, "Fields", parts); break;
            case "hidden words": Add(scene, "RestCaptions", parts); break;
            case "hidden controls": Add(scene, "RestNames", parts); break;
            case "hidden fields": Add(scene, "RestFields", parts); break;
            default: throw new Exception(file + ": unknown line: " + line);
        }
    }
    Close();
    Console.WriteLine($"{file}: {right} of {n} as wanted");
}
Console.WriteLine(wrong == 0 ? "PASS plain names" : $"FAIL plain names: {wrong} not as wanted, {wrongPresses} of them pressed where a question was wanted");
return wrong == 0 ? 0 : 1;
