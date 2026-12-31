using System.Reflection;

// Usage: MenuEffect <built app folder>
// Which menu entries only open or show something. Everything else is one short question.
int failed = 0, ran = 0;
var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "Godview.dll")));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
MethodInfo Of(string type, string name) => app.GetType("DrewOrbit." + type, true)!.GetMethods(Any).First(m => m.Name == name);
var needs = Of("Desktop", "MenuNeedsYes"); var request = app.GetType("DrewOrbit.MenuRequest", true)!;
object Ask(string[] steps, string process, bool guessed = false) => Activator.CreateInstance(request, steps, null, "", null, false, false, guessed, process)!;
bool Asks(string[] path, string process = "", bool guessed = false) => (bool)needs.Invoke(null, [path[^1], "", Ask(path, process, guessed), ""])!;
void Check(bool ok, string name) { ran++; if (!ok) { failed++; Console.WriteLine("FAIL " + name); } }

if (args.Length > 1)
{
    // Lists what is asked for the entries in a file: menus divided by tabs, one entry a line.
    foreach (string line in File.ReadLines(args[1]).Where(l => l.Trim() != "")) { var p = line.Split('\t'); Console.WriteLine((Asks(p) ? "asks  " : "opens ") + string.Join(" > ", p)); }
    return 0;
}

foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "entries.txt")))
{
    if (line.Trim() == "" || line.StartsWith('#')) continue;
    var parts = line.Split(" | "); var path = parts[1].Split(" > ");
    Check(Asks(path, parts.Length > 2 ? parts[2] : "") == (parts[0] == "asks"), $"“{parts[1]}” {(parts[0] == "asks" ? "asks" : "goes at once")}");
}
Check(Asks(["View", "Status Bar"], "", true), "what the model only guessed asks when it says so");
var one = app.GetType("DrewOrbit.MenuEffect", true)!.GetField("AskBeforeChanges", Any)!;
Check((bool)one.GetValue(null)!, "the careful way is on");
one.SetValue(null, false);
Check(!Asks(["Image", "Flip Horizontally"]) && Asks(["Edit", "Delete"]) && !Asks(["View", "Zoom In"]) && Asks(["View", "Status Bar"], "", true), "with the switch off a named change goes at once, and what lasts still asks");
Console.WriteLine(failed == 0 ? $"All {ran} menu effect checks passed." : $"{failed} of {ran} failed.");
return failed == 0 ? 0 : 1;
