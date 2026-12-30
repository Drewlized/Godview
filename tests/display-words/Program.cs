using System.Reflection;
using System.Runtime.Loader;

// Usage: DisplayWords <folder of a self-contained publish>
// Reads the compiled application's own rules. No window, browser or input is used.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "DrewOrbit.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
object? Call(string type, string name, params object?[] a)
{
    try { return app.GetType("DrewOrbit." + type, true)!.GetMethods(Any).FirstOrDefault(m => m.Name == name) is { } m ? m.Invoke(null, a) : "missing " + name; }
    catch (TargetInvocationException e) { return "threw " + e.InnerException!.GetBaseException().Message; }
}
object? Rule(string name, params object?[] a) => Call("Desktop", name, a);
const int Previous = -2, Other = -3, Next = -4;

string[] displays = ["display 2", "monitor four", "screen number eight", "the left monitor", "my right screen", "the right-hand monitor", "my second monitor", "the top display",
    "my other screen", "my laptop", "the portrait display", "the main screen", "the vertical 4k monitor"];
foreach (var d in displays)
{
    foreach (var (q, want) in new[] { ($"scroll down on {d}", "scroll down"), ($"Scroll up a little on {d}, please.", "scroll up small"), ($"on {d}, scroll down", "scroll down"),
        ($"scroll left on {d}", "scroll left"), ($"can you scroll down in {d}?", "scroll down") })
        Check(Equals(Rule("ScrollRequest", q), want), $"“{q}” is {want}, got {Rule("ScrollRequest", q) ?? "nothing"}");
    foreach (var (q, want) in new[] { ($"next tab on {d}", Next), ($"switch to the next tab on {d}", Next), ($"go to the previous tab on {d} please", Previous), ($"switch tabs on {d}", Other), ($"on {d} go to the next tab", Next) })
    {
        Check(Equals(Rule("RelativeTab", q), want), $"“{q}” is a tab switch, got {Rule("RelativeTab", q)}");
        // "Right" in the display's name must not turn into "that is a vertical list, above or below?"
        Check(Rule("WayToTab", q)?.ToString() == "Any", $"“{q}” gives no sideways direction");
    }
    Check(Rule("WayToTab", $"the left tab on {d}")?.ToString() == "Sideways", $"the left tab on {d} keeps its own direction");
    foreach (var verb in new[] { "click", "press", "tap on" })
        Check(Equals(Rule("DirectLabel", $"{verb} Radar on {d}"), "radar"), $"“{verb} Radar on {d}” looks for Radar, got {Rule("DirectLabel", $"{verb} Radar on {d}")}");
    Check(Rule("RequestedMonitor", $"scroll down on {d}") != null, d + " still chooses the display");
}
string[] words = ["one", "two", "three", "four", "five", "six", "seven", "eight"];
for (int i = 0; i < 8; i++)
    Check(Equals(Rule("DirectLabel", $"click Radar on monitor {words[i]}"), Rule("DirectLabel", $"click Radar on monitor {i + 1}")) &&
        Equals(Rule("DisplayKey", $"on monitor {words[i]}"), (i + 1).ToString()), $"monitor {words[i]} and {i + 1} are the same");

// What must not become a scroll, a tab switch or another label.
foreach (var q in new[] { "don't scroll down on display 2", "how do I scroll down on display 2", "never scroll down on the left monitor", "\"scroll down on display 2\"", "type scroll down on display 2",
    "scroll down and click Send on display 2", "move down to display 2", "scroll down to display 2", "scroll down, not on display 2", "scroll on display 2", "move the window down to the left screen" })
    Check(Rule("ScrollRequest", q) == null, $"“{q}” is no scroll, got {Rule("ScrollRequest", q)}");
// Text here is a refusal: the rule asks which tab is meant.
foreach (var q in new[] { "don't go to the next tab on display 2", "move the tab to the left screen", "move this tab to display 2", "close the next tab on display 2", "next tab on the internet", "switch tabs, not on display 2" })
    Check(Rule("RelativeTab", q) is 0 or string, $"“{q}” is no tab switch, got {Rule("RelativeTab", q)}");
Check(Equals(Rule("DirectLabel", "click on monitor four"), "monitor four"), "a control named after a display keeps its name");
Check(Equals(Rule("DirectLabel", "click monitor settings"), "monitor settings"), "labels without a display stay whole");
foreach (var (q, want) in new[] { ("scroll down", "scroll down"), ("scroll right", "scroll right"), ("scroll down the page", "scroll down"), ("keep scrolling", "scroll repeat") })
    Check(Equals(Rule("ScrollRequest", q), want), $"“{q}” is unchanged");
Check(Equals(Rule("RemoveDisplay", "open paint on my second monitor"), "open paint") && Equals(Rule("RemoveDisplay", "open notes on the internet"), "open notes on the internet"), "opening an app on a named display");

// Two readings of one request.
foreach (var (a, b, ask) in new[] { ("scroll down on display two", "scroll down on display three", true), ("next tab on the left monitor", "next tab on the right monitor", true),
    ("scroll down on display two", "scroll down on display 2", false), ("scroll down on the main screen", "scroll down on the primary monitor", false),
    ("scroll down on", "scroll down on display 2", false), ("scroll down on display 2", "scroll down", false), ("scroll down on display 2", "stop", false),
    ("open notepad on display 2", "open notepad on display 3", false) })
    Check(Equals(Rule("DisplayConflict", a, b), ask), $"“{a}” then “{b}” {(ask ? "asks" : "does not ask")}, got {Rule("DisplayConflict", a, b)}");
Check(Equals(Call("HeardRequest", "Question", "scroll down on display three"), "Scroll down on display three?"), "the question names what was heard");
Console.WriteLine(failed == 0 ? $"All {passed} passed." : $"{failed} failed, {passed} passed.");
return failed == 0 ? 0 : 1;
