#:property PublishAot=false
using System.Reflection;

// Exercise only the pure production entry points. Do not start Godview or inject input.
if (args.Length != 1) throw new ArgumentException("Pass the Release DrewOrbit.dll path.");
var desktop = Assembly.LoadFrom(Path.GetFullPath(args[0])).GetType("DrewOrbit.Desktop", true)!;
MethodInfo Method(string name) => desktop.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new MissingMethodException(name);
object? Property(object value, string name) => (value.GetType().GetProperty(name)
    ?? throw new MissingMemberException(name)).GetValue(value);
var relative = Method("RelativeTab").CreateDelegate<Func<string,int>>();
var ordinal = Method("TabPosition").CreateDelegate<Func<string,int>>();
var named = Method("TabGoal").CreateDelegate<Func<string,string?>>();
var work = Method("TabWork");
var follow = Method("ContinueOnTab");
int total = 0, failed = 0;
void Check(bool ok, string scenario) {
    total++;
    if (ok) return;
    failed++;
    Console.Error.WriteLine($"FAIL {scenario}");
}

const int previous = -2, other = -3, next = -4;
foreach (var (command, expected) in new[] {
    ("switch to the previous tab to the left", previous),
    ("could you go to the prior browser tab to the left?", previous),
    ("Godview, switch to the left Chrome tab to the left please.", previous),
    ("select the prev tab to the left", previous),
    ("next tab to the right", next),
    ("go to the following tab to the right", next),
    ("the right tab to the right", next),
    ("switch to the tab to the left", previous),
    ("flip to the tab to the right", next),
    ("switch over to the previous tab", previous),
    ("go to the next tab", next),
    ("switch tabs", other),
    ("swap the tabs", other),
    ("flip tabs", other),
    ("change tabs", other),
    ("the other tab", other),
    ("switch to the other tab to the left", other),
    ("switch to the other tab to the right", other),
    ("switch to the lefttab", 0),
    ("righttab", 0),
    ("don't switch to the next tab", 0),
    ("should I switch to the previous tab?", 0),
    ("switch to the new tab", 0),
    ("reopen the last closed tab", 0),
    ("go back", 0),
    ("refresh the page", 0),
    ("switch to the third tab", 0),
    ("select the maps tab", 0),
}) {
    int actual = relative(command);
    Check(actual == expected, $"{command} expected {expected}, got {actual}");
}

// A plain no-match can fall through to model navigation in Popup. A recognized
// contradiction must stop the entire request, including any search or reload.
void Clarifies(Action parse, string command) {
    try { parse(); }
    catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException inner) {
        Check(inner.Message.Contains("Which tab"), command);
        return;
    }
    catch (InvalidOperationException e) {
        Check(e.Message.Contains("Which tab"), command);
        return;
    }
    Check(false, command + " did not ask for clarification");
}
foreach (string lead in new[] {
    "switch to the next tab to the left", "select the left tab to the right",
    "go to the prior tab to the right", "open the right tab to the left"
}) {
    Clarifies(() => relative(lead), lead);
    Clarifies(() => work.Invoke(null, [lead + " and search for Mars"]), lead + " + search");
    Clarifies(() => follow.Invoke(null, [lead + " then refresh"]), lead + " + refresh");
}

foreach (var (lead, expected) in new[] {
    ("switch to the previous tab to the left", previous),
    ("go to the next tab to the right", next),
    ("switch to the other tab to the left", other),
    ("select the third tab", 3)
}) {
    var search = work.Invoke(null, [lead + " and search for Mars"]);
    Check(search != null && Equals(Property(search, "Index"), expected)
        && Equals(Property(search, "Query"), "Mars") && Property(search, "Submit") is true, lead + " + search");
    var pair = follow.Invoke(null, [lead + " then refresh"]);
    Check(pair != null && Equals(Property(pair, "Toolbar"), "reload")
        && Equals(Property(Property(pair, "First")!, "Index"), expected), lead + " + refresh");
}
Check(named("switch to the maps tab") == "maps", "named control");
Check(ordinal("go back to the third tab") == 3, "third tab");
Check(ordinal("show me tab two") == 2, "tab two");
Check(ordinal("open the last tab") == -1, "last tab");
Check(ordinal("please open the 10th tab") == 10, "10th tab");
Check(ordinal("switch to the 11th tab") == 11, "11th tab");
Check(ordinal("switch to the 22nd tab") == 22, "22nd tab");
Check(ordinal("switch to the 23rd tab") == 23, "23rd tab");
Check(ordinal("switch to the 21st tab") == 21, "21st tab");
Check(ordinal("open the 2st tab") == 0, "invalid ordinal suffix");
Check(ordinal("select the 11st tab") == 0, "invalid teen suffix");
Check(ordinal("go to tab number 99") == 99, "numbered control");
Console.WriteLine($"Tab routing: {total - failed}/{total} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
