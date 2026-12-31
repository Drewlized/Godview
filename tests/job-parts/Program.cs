using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;

// Usage: JobParts <published app folder> [file with sentences]
// How a job with unfamiliar parts is taken apart. Reads the compiled application's rules. No window, sound or input is used.
int failed = 0, passed = 0;
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string name) => app.GetType("DrewOrbit." + name, true)!;
object Get(object o, string name) => o.GetType().GetProperty(name, Any)!.GetValue(o)!;
// These stand for the apps on the PC. The real list is read from Windows.
string[] installed = ["Word", "Excel", "Google Chrome", "Microsoft Edge", "Spotify", "Notepad", "Paint", "Calculator", "Discord", "Steam", "Photos", "OBS Studio", "Outlook", "File Explorer"];
string? Name(string request)
{
    string text = ((string)T("Actions").GetMethod("CommandText", Any)!.Invoke(null, [request])!).TrimEnd('.', '!', '?');
    var m = Regex.Match(text, "(?i)^(?:open(?: up)?|launch|start|bring up|pull up|switch to|take me to) (?:my |the )?(.+?)(?: app)?$");
    return m.Success ? installed.FirstOrDefault(a => a.Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase) || a.EndsWith(" " + m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) : null;
}
var known = T("SeveralThings").GetMethod("Read", Any)!;
var read = T("JobParts").GetMethod("Read", Any)!;
var knowOne = T("SeveralThings").GetMethod("Know", Any)!;
// The two readers in the order of SplitRequest.
(string Who, string Parts, string Left) Look(string q)
{
    Func<string, string?> name = Name;
    string Show(Array parts) => string.Join(" | ", parts.Cast<object>().Select(p => $"{Get(p, "Text")} [{Get(p, "Kind")}]"));
    if (known.Invoke(null, [q, name]) is Array all) return ("known", Show(all), "");
    // The delegate's type is the app's own, so it is made from this method.
    var part = T("SentencePart");
    var words = System.Linq.Expressions.Expression.Parameter(typeof(string));
    var body = System.Linq.Expressions.Expression.Call(knowOne, words, System.Linq.Expressions.Expression.Constant(name));
    var know = System.Linq.Expressions.Expression.Lambda(typeof(Func<,>).MakeGenericType(typeof(string), part), body, words).Compile();
    return read.Invoke(null, [q, know, new DateTime(2026, 12, 31, 12, 0, 0)]) is { } plan ? ("steps", Show((Array)Get(plan, "Parts")), (string)Get(plan, "Left")) : ("-", "", "");
}
if (args.Length > 1)
{
    foreach (string line in File.ReadAllLines(args[1]).Where(l => l.Trim() != "" && l[0] != '#'))
    {
        string q = line.Contains('\t') ? line.Split('\t')[2] : line;
        (string who, string parts, string left) = ("stops", "", "");
        try { (who, parts, left) = Look(q); } catch (TargetInvocationException) { }
        Console.WriteLine($"{who}\t{q}\t{parts}{(left == "" ? "" : "\tleft: " + left)}");
    }
    return 0;
}
void Check(bool ok, string text) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + text); } }
void Steps(string q, string want, string left = "") { var got = Look(q); Check(got.Who == "steps" && got.Parts == want && got.Left == left, $"“{q}”\n   want {want} {left}\n   got  {got.Who} {got.Parts} {got.Left}"); }
void Whole(string q) { var got = Look(q); Check(got.Who != "steps", $"“{q}” must not be taken apart, got {got.Parts}"); }
foreach (string line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "cases.txt")).Where(l => l.Trim() != "" && l[0] != '#'))
{
    var x = line.Split(" => ");
    if (x.Length == 1) Whole(x[0]); else Steps(x[0], x[1].Split(" ;; ")[0], x[1].Contains(" ;; ") ? x[1].Split(" ;; ")[1] : "");
}
// ---- What a step does without the model. Names from a page never get into the request. ----
var words = T("StepWords"); var desktop = T("Desktop");
object? Call(string name, params object?[] a) => words.GetMethod(name, Any)!.Invoke(null, a);
var knows = (Func<string, bool>)Delegate.CreateDelegate(typeof(Func<string, bool>), desktop.GetMethod("SearchField", Any, [typeof(string)])!);
int Box(params string[] names) => (int)Call("SearchBox", names, knows)!;
Check((string?)Call("Search", "search for whales on this page") == "search for whales in the search box and press Enter", "the search is said without the page's words");
Check(Call("Search", "sort by price") == null, "another step is no search");
bool Into(string goal, string kind, bool searches) => (bool)Call("IntoSearch", goal, kind, searches)!;
Check(Into("search for whales in the search box and press Enter", "Edit", true) && !Into("search for whales in the search box and press Enter", "Button", true) && !Into("search for whales in the search box and press Enter", "Edit", false) && !Into("send whales", "Edit", true), "only the click into a search box needs no second question");
Check(Box("Search") == 0 && Box("Address and search bar", "Search Wikipedia") == 1 && Box("Message", "What do you want to play?") == 1, "the page's own search box");
Check(Box("Search and open Next offer") == -1 && Box("Search or enter web address") == -1 && Box("Address and search bar") == -1 && Box("Search", "Search mail") == -1 && Box() == -1, "no box, a made-up name, the address bar or two boxes");
bool Undone(string left, string name) => (bool)Call("StaysUndone", left, name)!;
foreach (var (left, name) in new[] { ("paying", "Pay now"), ("pay", "Place your order"), ("pay", "Buy Now"), ("paying", "Complete purchase"), ("the checkout", "Proceed to checkout"), ("send it", "Send"), ("submit", "Submit form"), ("save it", "Save"), ("delete it", "Remove") })
    Check(Undone(left, name), $"“{left}” keeps “{name}” undone");
foreach (var (left, name) in new[] { ("", "Pay now"), ("paying", "Check out"), ("paying", "Add to cart"), ("paying", "Order history"), ("send it", "Attach"), ("save it", "Buy now") })
    Check(!Undone(left, name), $"“{left}” says nothing about “{name}”");
object P(string text, string kind) => Activator.CreateInstance(T("SentencePart"), Any, null, [text, Enum.Parse(T("PartKind"), kind), ""], null)!;
bool Place(string text, string kind, bool browser, string program, string before, string title) => (bool)T("JobParts").GetMethod("SamePlace", Any)!.Invoke(null, [P(text, kind), browser, program, before, title])!;
Check(Place("search for a lamp on Amazon", "Search", true, "chrome", "discord", "lamp"), "a search ends in a browser");
Check(!Place("search for a lamp on Amazon", "Search", false, "discord", "chrome", "general - Discord"), "Discord is not the page that was searched");
Check(Place("sort by price", "Step", true, "chrome", "chrome", "lamp") && !Place("sort by price", "Step", false, "discord", "chrome", "general - Discord") && !Place("sort by price", "Step", false, "", "", ""), "a press stays in its program");
Check(Place("start Portal", "Step", false, "portal", "steam", "Portal") && !Place("start Portal", "Step", false, "discord", "steam", "general - Discord"), "what a step opened by name may be another program");
Check(!Place("open the top one", "Step", false, "discord", "chrome", "the top one"), "a vague name proves nothing");
Check(Place("go to the shop page", "Start", true, "chrome", "", "Clay") && !Place("go to the shop page", "Start", false, "discord", "", "general"), "a place that was opened");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
