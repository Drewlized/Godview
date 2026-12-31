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
    // The delegate's type is the app's own, so it is made from this method.
    var part = T("SentencePart");
    var words = System.Linq.Expressions.Expression.Parameter(typeof(string));
    var body = System.Linq.Expressions.Expression.Call(knowOne, words, System.Linq.Expressions.Expression.Constant(name));
    var know = System.Linq.Expressions.Expression.Lambda(typeof(Func<,>).MakeGenericType(typeof(string), part), body, words).Compile();
    object? steps = null;
    if (known.Invoke(null, [q, name]) is Array all)
    {
        // A known part that took in the rest of the sentence.
        if (T("JobParts").GetMethod("Swallows", Any) is not { } swallows || !(bool)swallows.Invoke(null, [all])! || (steps = read.Invoke(null, [q, know, new DateTime(2026, 12, 31, 12, 0, 0)])) == null || ((Array)Get(steps, "Parts")).Length <= all.Length) return ("known", Show(all), "");
    }
    return (steps ?? read.Invoke(null, [q, know, new DateTime(2026, 12, 31, 12, 0, 0)])) is { } plan ? ("steps", Show((Array)Get(plan, "Parts")), (string)Get(plan, "Left")) : ("-", "", "");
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
// ---- A choice in a list that has to be opened first. ----
{
    var two = T("TwoPress").GetMethod("Step", Any)!; var song = T("TwoPress").GetMethod("Song", Any)!; var entry = T("TwoPress").GetMethod("OrderEntry", Any)!;
    static (string, string)[] C(string list) => [.. list.Split('|').Select(x => x.Trim().Split(' ', 2)).Select(x => (x[0], x[1]))];
    // The names pressed one after the other in windows that follow each other. "=" and the words when it says that it is done.
    string Presses(string goal, params string[] windows)
    {
        string[] before = []; var pressed = new List<string>();
        foreach (string w in windows)
        {
            object?[] a = [goal, C(w), pressed.ToArray(), before];
            var got = two.Invoke(null, a); before = (string[])a[3]!;
            if (got is not ValueTuple<int, string> step) return string.Join(" > ", [.. pressed, "-"]);
            if (step.Item2 != "") return string.Join(" > ", [.. pressed, "="]);
            pressed.Add(C(w)[step.Item1].Item2);
        }
        return string.Join(" > ", pressed);
    }
    void Two(string goal, string want, params string[] windows) { string got = Presses(goal, windows); Check(got == want, $"two presses “{goal}”: want {want}, got {got}"); }
    foreach (string line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "two-press.txt")).Where(l => l.Trim() != "" && l[0] != '#')) { var x = line.Split(" => "); var w = x[1].Split(" ;; "); Two(x[0], w[0], w[1..]); }
    int Song(string goal, string list) => (int)song.Invoke(null, [goal, C(list)])!;
    const string rows = "Button Play|Button Play Rainy Sunday|Button Play Grey Window by Nora Finch|Button Play Umbrella by Nora Finch|Button Play Slow Kettle by Nora Finch";
    Check(Song("play the third song", rows) == 4 && Song("play the first track", rows) == 2, "the third song of a list");
    Check(Song("play the fourth song", rows) == -1 && Song("play the last song", rows) == -1 && Song("play the third song", rows + "|Button Play Umbrella by Nora Finch") == -1 && Song("play some songs", rows) == -1, "no such song, or not clear which list");
    bool Order(string goal, string kind, string name) => (bool)entry.Invoke(null, [goal, kind, name])!;
    Check(Order("sort it by new", "MenuItem", "New") && Order("sort by price low to high", "ListItem", "Price: Low to High"), "an order in the list");
    Check(!Order("sort it by new", "Button", "New") && !Order("sort it by new", "MenuItem", "New folder") && !Order("make a new one", "MenuItem", "New") && !Order("sort by size", "MenuItem", "Delete"), "no order");
}
// ---- "The newest one" is a place in a list, and "called Beach trip" is a whole name. ----
{
    bool Fit(string goal, string label, params string[] others) => (bool)T("Desktop").GetMethod("PickFits", Any)!.Invoke(null, ["ListItem", label, goal, false, null, others])!;
    bool Way(string goal, string label) => (bool)T("Desktop").GetMethod("OnTheWay", Any)!.Invoke(null, ["Hyperlink", label, goal, Array.Empty<string>()])!;
    Check(!Fit("open the newest one", "Newest arrivals at Boot Barn") && !Way("open the newest mail", "Newest arrivals at Boot Barn") && !Way("open the latest message", "Latest offers for you"), "a place in a list is no name");
    Check(Fit("show me the newest arrivals", "Newest arrivals"), "and a name with that word still is one");
    Check(!Fit("open the folder called Beach trip", "Beach 2023") && Fit("open the folder called Beach trip", "Beach trip") && !Way("open the page called Garden plans", "Garden centre"), "a whole name was said");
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
bool Place(string text, string kind, bool browser, string program, string before, string title, bool stood = false) => (bool)T("JobParts").GetMethod("SamePlace", Any)!.Invoke(null, [P(text, kind), browser, program, before, title, stood])!;
Check(Place("search for a lamp on Amazon", "Search", true, "chrome", "discord", "lamp"), "a search ends in a browser");
Check(!Place("search for a lamp on Amazon", "Search", false, "discord", "chrome", "general - Discord"), "Discord is not the page that was searched");
Check(Place("sort by price", "Step", true, "chrome", "chrome", "lamp") && !Place("sort by price", "Step", false, "discord", "chrome", "general - Discord") && !Place("sort by price", "Step", false, "", "", ""), "a press stays in its program");
Check(Place("start Portal", "Step", false, "portal", "steam", "Portal") && !Place("start Portal", "Step", false, "discord", "steam", "general - Discord"), "what a step opened by name may be another program");
// A player that shows only the song. Its program has the name that was said.
Check(Place("open Winamp", "Start", false, "winamp", "", "Slow Kettle - Nora Finch") && Place("open the VLC player", "Start", false, "vlc", "", "Slow Kettle") && Place("switch to MusicBee", "Step", false, "MusicBee", "chrome", "Slow Kettle"), "a player that shows only the song");
Check(!Place("open Winamp", "Start", false, "discord", "", "general - Discord") && !Place("open the message from Discord", "Step", false, "discord", "chrome", "general") && !Place("open Winamp", "Start", false, "", "", ""), "another program is not that player");
// Two windows of one browser. One that stood there unchanged is where the person went, not what the part did.
Check(!Place("search for a lamp on Amazon", "Search", true, "chrome", "chrome", "Inbox - Gmail", true) && !Place("sort by price", "Step", true, "chrome", "chrome", "Inbox - Gmail", true) && !Place("go to the shop page", "Start", true, "chrome", "", "Inbox - Gmail", true), "the other window of the same browser");
Check(Place("search for a lamp on Amazon", "Search", true, "chrome", "chrome", "Amazon.com : a lamp", true) && Place("open the invoice", "Step", false, "outlook", "outlook", "Invoice - Message", true), "a window that was there and is what was asked for");
Check(!Place("open the top one", "Step", false, "discord", "chrome", "the top one"), "a vague name proves nothing");
Check(Place("go to the shop page", "Start", true, "chrome", "", "Clay") && !Place("go to the shop page", "Start", false, "discord", "", "general"), "a place that was opened");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
