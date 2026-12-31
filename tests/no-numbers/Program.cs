using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;

// Usage: NoNumbers <built app folder> [-v] [--screens dump.json]
// How often GODVIEW asks when a name is there more than once, before and after, and how often it picks the wrong one.
// Reads the built app's own rules. No window, sound or input is used.
int failed = 0, passed = 0;
bool loud = args.Contains("-v");
void Check(bool ok, string name) { if (ok) passed++; else failed++; if (!ok || loud) Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
if (args.Length == 0) { Console.WriteLine("Give the folder of the built app, for example bin/Release/net10.0-windows10.0.19041.0. It needs the Windows desktop libraries: use Windows, or on Linux put their .dll files in that folder."); return 2; }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "DrewOrbit.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string n) => app.GetType("DrewOrbit." + n, true)!;
Type candidate = T("Candidate"), clueType = T("ChoiceClues"), best = T("BestChoice"), desktop = T("Desktop");
var ctor = candidate.GetConstructors(Any).First(c => c.GetParameters().Length > 5);
var clueCtor = clueType.GetConstructors(Any).First(c => c.GetParameters().Length == 5);
MethodInfo M(Type t, string n, int count) => t.GetMethods(Any).First(m => m.Name == n && m.GetParameters().Length == count);
var pick = M(best, "Pick", 2); var answer = M(best, "Answer", 1); var named = M(best, "Named", 3); var read = M(best, "Read", 5);
var lasting = M(desktop, "LastingEffect", 1); var score = M(desktop, "LabelScore", 2); var direct = M(desktop, "DirectLabel", 1); var words = M(desktop, "Words", 1); var harmless = M(best, "Harmless", 1);
bool Lasting(string s) => (bool)lasting.Invoke(null, [s])! && !(bool)harmless.Invoke(null, [s])!;
var window = new Rectangle(0, 0, 1600, 1040);

(int[] Order, bool Sure, string Question) Choose(string say, Thing[] things, Point? pointer, Rectangle? last)
{
    string label = (string)direct.Invoke(null, [say])!;
    var list = Array.CreateInstance(candidate, things.Length);
    for (int i = 0; i < things.Length; i++)
    {
        var t = things[i];
        string opened = Regex.Replace((string)words.Invoke(null, [say])!, "^open ", ""), whole = (string)words.Invoke(null, [t.Name])!;
        int near = label == "" ? whole == opened ? 4 : whole.StartsWith(opened + " ") ? 3 : 2 : Math.Max(1, (int)score.Invoke(null, [label, t.Name])!);
        list.SetValue(ctor.Invoke([t.Name, t.Kind, t.Box, near, Lasting(t.Name), t.Leads, t.Group, t.Row, t.Front, t.Focus]), i);
    }
    var clues = clueCtor.Invoke([(string)words.Invoke(null, [say])!, pointer, last, window, 1d]);
    var p = pick.Invoke(null, [list, clues])!;
    object? Get(string n) => p.GetType().GetProperty(n, Any)!.GetValue(p);
    lastList = list; lastClues = clues;
    return ((int[])Get("Order")!, (bool)Get("Sure")!, (string)Get("Question")!);
}

// ---- 1. Hand-written windows ----
var scenes = new List<Scene>();
foreach (string raw in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "windows.txt")))
{
    if (raw.Length == 0 || raw[0] == '#') continue;
    var f = raw.TrimStart('>').Split('|').Select(x => x.Trim()).ToArray();
    int[] N(string s) => s.Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
    if (raw[0] == '>') { scenes.Add(new(f[0], f[1], f[2] == "-" ? null : new Point(N(f[2])[0], N(f[2])[1]), f[3] == "-" ? null : Box(N(f[3])), [])); continue; }
    scenes[^1].Things.Add(new(f[1], f[2], Box(N(f[3])), f[4], f[5], f[6], f[7].Contains('f'), f[7].Contains('k')));
}
int askedBefore = 0, asked = 0, wrong = 0, needless = 0;
foreach (var s in scenes)
{
    var things = s.Things.ToArray();
    var (order, sure, question) = Choose(s.Say, things, s.Pointer, s.Last);
    askedBefore++; // The old rule asked for a number whenever the best name was there twice.
    string got = sure ? ((char)('a' + order[0])).ToString() : "ask";
    if (!sure) asked++;
    if (sure && got != s.Meant) wrong++;
    if (!sure && s.Meant != "ask") needless++;
    Check(got == s.Meant, $"{s.Say}: {got}, meant {s.Meant}   {question}");
    if (sure) Check(!things.Any(t => Lasting(t.Name)), s.Say + " can send, buy, delete or close, so it is never a guess");
    if (!sure) Check(question.EndsWith('?') && question.Length < 90 && !Regex.IsMatch(question, @"(?i)number|\d which|which one"), "One short question that names it: " + question);
}
Console.WriteLine($"Hand-written windows: {scenes.Count}. Asked before {askedBefore}, asks now {asked} ({needless} needless). Picks the wrong one: {wrong}.");

// ---- 2. Many windows made by chance ----
// The person means one of the things at random. The clues are what a person would leave: sometimes the pointer is there, sometimes the row was just used.
var chance = new Random(20261230);
string[] plain = ["Edit", "Open", "View", "Details", "More", "Copy", "Rename", "Options", "Play", "Like", "Next", "Select"], risky = ["Delete", "Remove", "Send", "Buy now", "Close"];
int total = 0, nowAsks = 0, nowWrong = 0, firstRight = 0, risk = 0, riskGuess = 0, clueless = 0, strayWrong = 0, stray = 0, hinted = 0, hintedAsks = 0;
for (int round = 0; round < 20000; round++)
{
    bool danger = chance.Next(6) == 0;
    string name = danger ? risky[chance.Next(risky.Length)] : plain[chance.Next(plain.Length)];
    int count = 2 + chance.Next(5), left = 300 + chance.Next(900), top = 120 + chance.Next(150), step = 44 + chance.Next(90);
    bool across = chance.Next(4) == 0;
    var things = Enumerable.Range(0, count).Select(i => new Thing(name, "Button", across ? new(100 + i * 230, top, 80, 32) : new(left, top + i * step, 80, 32), "", "", "Row " + (char)('A' + i), false, false)).ToArray();
    int meant = chance.Next(count);
    if (chance.Next(5) == 0) things[meant] = things[meant] with { Front = true, Box = new(760, 540, 90, 34) };
    Point? pointer = null; Rectangle? last = null; var b = things[meant].Box; bool wild = false;
    switch (chance.Next(5))
    {
        case 0: pointer = new(b.Left + chance.Next(b.Width), b.Top + chance.Next(b.Height)); break;
        case 1: pointer = new(b.Left - 30 + chance.Next(b.Width + 60), b.Top - 15 + chance.Next(b.Height + 30)); break;
        case 2: last = new(b.Left - 90, b.Top, 60, 32); break;
        case 3: pointer = new(chance.Next(1600), chance.Next(1040)); wild = true; break; // The pointer was just left somewhere.
        default: clueless++; break;
    }
    var (order, sure, _) = Choose("click " + name.ToLowerInvariant(), things, pointer, last);
    total++;
    if (danger) { risk++; if (sure) riskGuess++; }
    if (order[0] == meant) firstRight++;
    if (!sure) nowAsks++;
    else if (order[0] != meant) nowWrong++;
    if (!danger && !wild && (pointer != null || last != null || things[meant].Front)) { hinted++; if (!sure) hintedAsks++; }
    if (wild && !danger) { stray++; if (sure && order[0] != meant) strayWrong++; }
}
Check(riskGuess == 0, $"Sending, buying, deleting and closing: {riskGuess} guesses in {risk} windows");
Console.WriteLine($"Windows made by chance: {total}. Asked before {total}, asks now {nowAsks} ({100.0 * nowAsks / total:0.0}%). Picks the wrong one: {nowWrong} ({100.0 * nowWrong / total:0.00}%). First guess is right in {100.0 * firstRight / total:0.0}%.");
Console.WriteLine($"  Of those, the pointer was left somewhere by accident in {stray}: wrong in {strayWrong} ({100.0 * strayWrong / Math.Max(1, stray):0.0}%).");

Console.WriteLine($"  With a real clue (pointer on or near it, same row as the last click, open menu or dialog): asks in {hintedAsks} of {hinted} ({100.0 * hintedAsks / hinted:0.0}%).");

// ---- 3. The answers ----
foreach (var (said, want) in new[] { ("yes", "Yes"), ("Yeah.", "Yes"), ("yep, that one", "Yes"), ("okay", "Yes"), ("um, yes please", "Yes"), ("that's the one", "Yes"), ("click it", "Yes"), ("no", "No"), ("nope", "No"), ("no, not that one", "No"),
    ("next one", "No"), ("next", "None"), ("don't click it", "None"), ("yes, don't", "None"), ("the other one", "Other"), ("no, the other one", "Other"), ("no thanks open chrome", "None"), ("yes but open paint", "None"), ("stop", "None"), ("open the other window", "None"), ("what is that", "None"), ("right click it", "None"), ("next song", "None"), ("", "None") })
{
    string got = answer.Invoke(null, [said])!.ToString()!;
    Check(got == want, $"\"{said}\" answers {got}, should be {want}");
}
Thing[] pair = [new("Save", "Button", new(1500, 44, 70, 32), "", "toolbar", "", false, false), new("Save", "Button", new(820, 860, 90, 34), "", "Profile", "", false, false)];
var asks = Choose("click save", pair, null, null);
foreach (var (said, want) in new (string, int?)[] { ("the top one", 0), ("the bottom one", 1), ("no, the bottom one", 1), ("the left one", 1), ("the one on the right", 0), ("the one in the toolbar", 0), ("the profile one", 1), ("the one in profile", 1), ("open the bottom drawer app", null), ("scroll to the bottom", null), ("that's right", null), ("left", 1), ("on the left, please", 1), ("click the left one", 1),
    ("don't click the left one", null), ("not the left one", null), ("no, not the left one", null), ("delete the left one", null), ("stop, the left one is wrong", null), ("is the left one a trap", null), ("what is the left one", null), ("never the bottom one", null), ("close the one in profile", null), ("send the profile one", null), ("the left one is wrong", null) })
{
    var got = (int?)named.Invoke(null, [said, asks.Order, lastList]);
    Check(got == want, $"\"{said}\" names {got?.ToString() ?? "nothing"}, should be {want?.ToString() ?? "nothing"}");
}

// "Link" and "button" have to fit what the question is about, and "delete one" is not the row "Delete old mail".
Thing[] edits = [new("Edit", "Button", new(900, 200, 70, 32), "", "Inbox", "Delete old mail", false, false), new("Edit", "Button", new(900, 400, 70, 32), "", "Drafts", "Invoice", false, false)];
var editAsk = Choose("click edit", edits, null, null);
foreach (var (said, want) in new (string, int?)[] { ("open the first link", null), ("the first link", null), ("open the first button", null), ("the first button", 0), ("delete one", null), ("the delete old mail one", 0), ("invoice one", 1), ("the invoice one", 1), ("the one in drafts", 1), ("open one", null) })
{
    var got = (int?)named.Invoke(null, [said, editAsk.Order, lastList]);
    Check(got == want, $"with two Edit buttons \"{said}\" names {got?.ToString() ?? "nothing"}, should be {want?.ToString() ?? "nothing"}");
}

// Two equal buttons. Windows puts the keyboard focus on one of them by itself, so that says nothing about what is meant.
foreach (int focus in new[] { -1, 0, 1 })
{
    Thing[] twins = [new("Details", "Button", new(700, 200, 80, 32), "", "", "Budget", false, focus == 0), new("Details", "Button", new(700, 420, 80, 32), "", "", "Travel", false, focus == 1)];
    var (order, sure, question) = Choose("click details", twins, null, null);
    Check(!sure && order[0] == Math.Max(0, focus) && question == $"The “Details” next to “{(focus == 1 ? "Travel" : "Budget")}”?", $"two equal buttons, focus on {focus}: asks about the likelier one. {question}");
    (order, sure, _) = Choose("click details", twins, new Point(740, 436), null);
    Check(sure && order[0] == 1, $"two equal buttons, focus on {focus}, the pointer rests on the lower one");
    (order, sure, _) = Choose("click details", twins, null, new Rectangle(100, 420, 80, 32));
    Check(sure && order[0] == 1, $"two equal buttons, focus on {focus}, something in the lower row was just used");
    (_, sure, question) = Choose("click details", [.. twins.Select(t => t with { Row = "" })], null, null);
    Check(!sure && question == (focus == 1 ? "The “Details” at the bottom?" : "The “Details” at the top?"), $"two equal buttons without a name near them: {question}");
}
Thing[] three = [new("Details", "Button", new(700, 200, 80, 32), "", "", "", false, true), new("Details", "Hyperlink", new(700, 420, 80, 32), "https://a", "", "", false, false), new("Details", "CheckBox", new(700, 640, 80, 32), "", "", "", false, false)];
Thing[] inside = [new("Details", "Button", new(700, 200, 80, 32), "", "Report", "", true, true), new("Details", "Button", new(700, 420, 80, 32), "", "Report", "", true, false), new("Details", "Button", new(100, 900, 80, 32), "", "", "", false, false)];
Check(!Choose("click details", inside, null, null).Sure, "two equal buttons in one dialog, the focus on one of them");
Check(!Choose("click details", three, null, null).Sure, "the focus together with a slightly better kind still asks");

// When the question names a side, "right" is that side.
Thing[] sides = [new("Save", "Button", new(100, 500, 70, 32), "", "", "", false, false), new("Save", "Button", new(900, 500, 70, 32), "", "", "", false, false)];
var sideAsk = Choose("click save", sides, null, null);
int L = 0, R = 1;
foreach (var (said, want) in new (string, string)[] { ("right", "None 1"), ("the right one", "None 1"), ("left", "None 0"), ("yes", "Yes "), ("yes, right", "Yes "), ("no", "No "), ("the other one", "Other "), ("don't click the right one", "None ") })
    for (int first = 0; first < 2; first++)
    {
        int[] order = first == 0 ? [L, R] : [R, L];
        var got = read.Invoke(null, [said, order, 0, lastList, lastClues])!;
        string text = got.GetType().GetField("Item1")!.GetValue(got) + " " + got.GetType().GetField("Item2")!.GetValue(got);
        Check(text == want, $"\"The Save on the {(first == 0 ? "left" : "right")}?\" \"{said}\" gives {text}, should be {want}");
    }

// ---- 4. The practice screens (see README) ----
int at = Array.IndexOf(args, "--screens");
if (at >= 0)
{
    int cases = 0, repeated = 0, old = 0, now = 0, bad = 0, unique = 0;
    foreach (var c in JsonDocument.Parse(File.ReadAllText(args[at + 1])).RootElement.EnumerateArray())
    {
        cases++;
        string say = c.GetProperty("say").GetString()!; string? on = c.GetProperty("on").GetString();
        string label = (string)direct.Invoke(null, [say])!;
        if (label == "") continue;
        var all = c.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("seen").GetBoolean() && i.GetProperty("name").GetString() != "").Select(i => (Id: i.GetProperty("id").GetString()!, Thing: new Thing(i.GetProperty("name").GetString()!,
            i.GetProperty("tag").GetString() switch { "BUTTON" => "Button", "A" => "Hyperlink", _ => "ListItem" }, Box(i.GetProperty("box").EnumerateArray().Select(v => v.GetInt32()).ToArray()), "", "", i.GetProperty("parent").GetString()!.Split('|')[^1].Trim(), i.GetProperty("pop").GetBoolean(), false),
            Fit: (int)score.Invoke(null, [label, i.GetProperty("name").GetString()!])!)).Where(x => x.Fit > 0).ToArray();
        if (all.Length == 0) continue;
        int high = all.Max(x => x.Fit); var fit = all.Where(x => x.Fit == high).ToArray();
        if (fit.Length == 1) { unique++; continue; }
        repeated++; old++;
        var (order, sure, question) = Choose(say, fit.Select(x => x.Thing).ToArray(), null, null);
        if (!sure) now++; else if (fit[order[0]].Id != on) bad++;
        Console.WriteLine($"  {c.GetProperty("id").GetString()} \"{say}\": {fit.Length} fit, " + (sure ? "picks " + fit[order[0]].Id : "asks " + question) + $", meant {on ?? "unclear"}");
    }
    Console.WriteLine($"Practice screens: {cases}. A fixed rule found one control in {unique}, several in {repeated}. Asked for a number before {old}, asks now {now}. Wrong {bad}.");
}
Console.WriteLine($"{passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;

static Rectangle Box(int[] n) => new(n[0], n[1], n[2], n[3]);
sealed record Thing(string Name, string Kind, Rectangle Box, string Leads, string Group, string Row, bool Front, bool Focus);
sealed record Scene(string Say, string Meant, Point? Pointer, Rectangle? Last, List<Thing> Things);
partial class Program { static Array? lastList; static object? lastClues; }
