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
Check(!Asks(["File", "Save image as"]), "a window for the name comes first");
var one = app.GetType("DrewOrbit.NamedAtOnce", true)!.GetField("On", Any)!;
Check(!(bool)one.GetValue(null)!, "the switch for named entries is off");
string[][] named = [["Image", "Flip Horizontally"], ["Image", "Rotate 180º"], ["Format", "Bold"], ["Format", "Center"]];
string[][] still = [["Edit", "Delete"], ["File", "Send"], ["File", "Print"], ["Account", "Buy credits"], ["Edit", "Broken"], ["File", "Share"], ["Sheet", "Hide Sheet"], ["Tools", "Reset"], ["File", "Close without saving"], ["Account", "Change password"], ["Server", "Leave Server"], ["Tools", "Run Macro"], ["Account", "Sign out"]];
foreach (var way in named.Concat(still)) Check(Asks(way), string.Join(" > ", way) + " asks while the switch is off");
// The menu above decides: "History" under "Clear" is gone afterwards.
string[][] acting = [["Clear", "History"], ["Delete", "History"], ["Delete", "Bookmarks"], ["Delete", "Comments"], ["Remove", "Extensions"], ["Remove", "Header"], ["Reset", "Toolbars"],
    ["Move to", "Downloads"], ["Move to", "Favorites"], ["Move to", "History"], ["Move to", "Music"], ["Send to", "Downloads"], ["Send to", "Documents"], ["Add to", "Favorites"],
    ["Copy to", "Pictures"], ["Export to", "Documents"], ["Save to", "Desktop"], ["Set as", "Desktop background"], ["Edit", "Clear", "History"], ["File", "Send to", "Downloads"], ["Clear", "View", "History"],
    ["Clear", "Copy"], ["Remove", "Select all"], ["Import", "Bookmarks"], ["\u0002get rid of", "Comments"], ["Delete", "Comments..."]];
foreach (var way in acting) Check(Asks(way), string.Join(" > ", way) + " asks for the menu above, switch off");
bool Within(string entry, string menu) => (bool)needs.Invoke(null, [entry, "", Ask([entry], ""), menu])!;
Check(Within("History", "Clear") && Within("Downloads", "Send to") && !Within("History", "View"), "an entry that was named alone asks for the menu it was found in");
Check(!(bool)needs.Invoke(null, ["Edit", "", Ask(["Edit", "Clear", "History"], ""), ""])! == !Asks(["Edit"]), "the way there is judged by itself");
one.SetValue(null, true);
foreach (var way in acting) Check(Asks(way), string.Join(" > ", way) + " asks for the menu above, switch on");
Check(!Asks(["New", "Folder"]), "New > Folder goes at once with the switch");
foreach (var way in named) Check(!Asks(way), string.Join(" > ", way) + " goes at once with the switch");
foreach (var way in still) Check(Asks(way), string.Join(" > ", way) + " still asks with the switch");
Check(Asks(["Image", "Flip Horizontally"], "", true), "what the model guessed still asks with the switch");
Check(Asks(["Edit", "Flip Horizontal"], "obs64"), "what viewers of a stream would see still asks with the switch");
one.SetValue(null, false);
Console.WriteLine(failed == 0 ? $"All {ran} menu effect checks passed." : $"{failed} of {ran} failed.");
return failed == 0 ? 0 : 1;
