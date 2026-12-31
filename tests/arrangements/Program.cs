using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Runtime.Loader;

// Usage: Arrangements <published app folder>
// Several windows placed in one sentence, "put everything back", and layouts with a name: the words, the places and the kept file. Moves nothing.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string n) => app.GetType("DrewOrbit." + n, true)!;
object? P(object o, string n) => o.GetType().GetProperty(n, Any)!.GetValue(o);
object? Call(string type, string name, params object?[] a) => T(type).GetMethod(name, Any)!.Invoke(null, a);
string Job(string q)
{
    if (Call("Arrangement", "Read", q) is not { } j) return "none";
    string places = string.Join(", ", ((IEnumerable)P(j, "Places")!).Cast<object>().Select(p => $"{(P(p, "App") is "" ? "this" : P(p, "App"))}:{P(p, "At")}{(P(p, "Screen") is "" ? "" : "@" + P(p, "Screen"))}"));
    return $"{P(j, "Kind")} {places}{P(j, "Name")}".Trim() + (P(j, "Sure") is false ? "?" : "");
}
if (args.Length > 1) { foreach (string line in File.ReadLines(args[1])) Console.WriteLine($"{line}\t{Job(line)}"); return 0; }
foreach (var (q, want) in new[] {
    ("Chrome left, Discord right", "Put chrome:left, discord:right"),
    ("chrome left discord right", "Put chrome:left, discord:right"),
    ("Chrome on the left and Discord on the right", "Put chrome:left, discord:right"),
    ("can you put Discord on the right and Chrome on the left please", "Put discord:right, chrome:left"),
    ("put Chrome on the left half, Discord on the right half", "Put chrome:left, discord:right"),
    ("Chrome on the left, Discord in the middle and Spotify on the right", "Put chrome:left third, discord:middle third, spotify:right third"),
    ("Chrome left, Discord top right, Spotify bottom right", "Put chrome:left, discord:top right, spotify:bottom right"),
    ("put Word on the left two thirds and Spotify on the right", "Put word:left two thirds, spotify:right third"),
    ("Chrome on the left screen, Discord on the right screen", "Put chrome:@left screen, discord:@right screen"),
    ("put OBS on my main monitor and Discord on the other monitor", "Put obs:@main monitor, discord:@other monitor"),
    ("move Chrome to screen one and Spotify to screen two", "Put chrome:@screen one, spotify:@screen two"),
    ("put Chrome on the left screen and everything else on the right screen", "Put chrome:@left screen, *:@right screen"),
    ("Chrome on the left of my right screen and Discord on the right of my right screen", "Put chrome:left@right screen, discord:right@right screen"),
    ("put this on the left and Notepad on the right", "Put this:left, notepad:right"),
    ("this window on the left and Edge on the right", "Put this:left, edge:right"),
    ("put Discord next to Chrome", "Put chrome:left, discord:right"),
    ("put Discord to the left of Chrome", "Put chrome:right, discord:left"),
    ("move Visual Studio Code to the right of Edge", "Put edge:left, visual studio code:right"),
    ("put my two Chrome windows side by side", "Put chrome:left, chrome:right"),
    ("put Word on the top and Excel on the bottom", "Put word:top, excel:bottom"),
    ("put YouTube Music on the left and Word on the right", "Put youtube music:left, word:right"),
    ("have Chrome take the left side and Discord the right side", "Put chrome:left, discord:right"), ("Chrome goes left, Discord goes right", "Put chrome:left, discord:right"),
    ("put Chrome on the left and Discord on the right of my main monitor", "Put chrome:left@main monitor, discord:right@main monitor"),
    ("put Chrome and Discord side by side", "Put chrome:left, discord:right"), ("split the screen between Chrome and the calculator", "Put chrome:left, calculator:right"),
    ("give Chrome the left half and Word the right half", "Put chrome:left, word:right"),
    ("OBS on the left monitor, Chrome and Discord on the right monitor", "Put obs:@left monitor, chrome:@right monitor, discord:@right monitor"),
    ("get everything back where it belongs", "Back"), ("return all windows to where they were", "Back"), ("switch my windows to the streaming layout", "Use streaming"),
    ("Chrome and Spotify next to each other", "Put chrome:left, spotify:right"), ("make Chrome the left half and Discord the right half", "Put chrome:left, discord:right"), ("store this layout under the name movie night", "Save movie night"),
    ("move the browser to the left and the calculator to the right", "Put browser:left, calculator:right"), ("this browser on the left and Word on the right", "Put this:left, word:right"),
    ("I want my work layout", "Use work"),
    ("put everything back", "Back?"), ("bring everything back", "Back?"), ("move all my windows back", "Back?"),
    ("put everything back where it was", "Back"), ("put the windows back the way they were", "Back"), ("undo that window arrangement", "Back"), ("undo the layout", "Back"), ("restore my window positions", "Back"),
    ("save this layout as work", "Save work"), ("remember this window layout as streaming", "Save streaming"), ("save my windows as gaming layout", "Save gaming"), ("call this layout homework", "Save homework"),
    ("remember where my windows are as evening", "Save evening"), ("save this layout", "Save"),
    ("work layout", "Use work"), ("open my work layout", "Use work"), ("switch to the streaming layout", "Use streaming"), ("set up the layout called gaming", "Use gaming"), ("bring back my work layout", "Use work"),
    ("what layouts do I have?", "List"), ("which layouts have I saved?", "List"), ("show my window layouts", "List"),
    ("delete the work layout", "Delete work"), ("forget the layout called gaming", "Delete gaming"),
}) Check(Job(q) == want, $"{q} -> {Job(q)}, wanted {want}");
foreach (string q in new[] {
    "put this on my other monitor", "put Chrome on the left", "snap this left", "minimize everything", "close everything", "put everything in a folder", "bring it back", "go back", "put it back", "bring that window back",
    "turn left and then turn right", "go left then right", "scroll left and then right", "put the title on the left and the chart on the right", "put the picture left and the text right", "put a table on the left half and a chart on the right half",
    "put the logo in the top left corner and the page number in the bottom right corner", "Chrome left, Discord left", "I left Chrome and Discord is right", "what is left and what is right", "how do I put Chrome left and Discord right",
    "don't put Chrome left and Discord right", "put the volume left and the music right", "my left hand on the left and my right hand on the right", "Discord is on the left and Chrome is on the right",
    "put Chrome and Discord on the right monitor", "put the chart and the table side by side", "show the pictures and the text next to each other", "return everything to the store", "Chrome and Discord left, Spotify right", "make the right screen my main display", "I want two pages next to each other", "disable a laptop display while using an external display", "notepad main; msedge left; mspaint right",
    "page layout", "change the page layout", "switch to the German keyboard", "keyboard layout", "print layout", "open the slide layout", "use a different layout", "new layout", "delete this layout", "change the layout",
    "save this as work", "save my work", "save this file as layout", "open work", "delete work", "what is a good layout", "write Chrome left and Discord right", "undo that", "undo", "undo the last change",
    "put everything else on the left and Chrome on the right", "put my files on the left and my notes folder on the right", "take everything back to the store", "I want my money back", "get everything back from the recycle bin",
}) Check(Job(q) == "none", $"{q} -> {Job(q)}, wanted none");

// Where a part of a screen is.
Rectangle A(Rectangle work, string at) => (Rectangle)Call("Arrangement", "Area", work, at)!;
foreach (var work in new[] { new Rectangle(0, 0, 2560, 1528), new Rectangle(-1440, -700, 1440, 3392), new Rectangle(2560, 0, 2559, 1391) }) {
    foreach (string set in new[] { "left|right", "top|bottom", "left third|middle third|right third", "left two thirds|right third", "left third|right two thirds", "top left|top right|bottom left|bottom right", "left|top right|bottom right" }) {
        var parts = set.Split('|').Select(p => A(work, p)).ToArray();
        long lost = (long)work.Width * work.Height - parts.Sum(p => (long)p.Width * p.Height);
        Check(parts.All(work.Contains) && parts.SelectMany((p, i) => parts.Skip(i + 1).Select(o => Rectangle.Intersect(p, o))).All(r => r.Width <= 0 || r.Height <= 0) && lost >= 0 && lost < work.Width + work.Height, $"{set} fill {work} without lying on each other");
    }
    Check(work.Contains(A(work, "middle")), "the middle is inside");
}

// A layout on other screens than before.
var spotType = T("LayoutSpot");
Rectangle left = new(-1920, 0, 1920, 1080), main = new(0, 0, 2560, 1440), tall = new(2560, 0, 1440, 3440);
object Spot(Rectangle window, Rectangle work, Rectangle panel, bool max = false, params Rectangle[] all) => spotType.GetMethod("Of", Any)!.Invoke(null, ["chrome", "Chrome_WidgetWin_1", "Chrome", window, max, work, panel, all])!;
Rectangle? On(object s, params Rectangle[] now) => (Rectangle?)spotType.GetMethod("On", Any)!.Invoke(s, [now]);
Rectangle In(object s, Rectangle work) => (Rectangle)spotType.GetMethod("In", Any)!.Invoke(s, [work])!;
var kept = Spot(new(100, 50, 1200, 900), main with { Height = 1392 }, main, false, left, main, tall);
Check(On(kept, main, left, tall) == main && In(kept, main with { Height = 1392 }) == new Rectangle(100, 50, 1200, 900), "the same screens: the same place, to the pixel");
Check(On(kept, left, new(0, 0, 3840, 2160), tall) == new Rectangle(0, 0, 3840, 2160), "a new screen at the same place in the row");
Check(On(kept, left) == null, "a screen that isn't there any more is not guessed");
Check(On(kept, left, tall) == null, "with another number of screens nothing is guessed");
var far = Spot(new(2300, 1300, 800, 600), main, main, false, main);
Check(In(far, new(0, 0, 1280, 720)) is var small && small.X <= 1160 && small.Y <= 660, "some of the title bar stays in reach");

// The kept file.
string home = Path.Combine(Path.GetTempPath(), "arrangements-" + Guid.NewGuid().ToString("N")), file = Path.Combine(home, "window-layouts.bin");
Func<byte[], byte[]> turn = b => b.Select(x => (byte)(x ^ 0x5A)).ToArray();
object store = T("LayoutStore").GetConstructors(Any)[0].Invoke([file, turn, turn]);
var layoutType = T("LayoutStore").GetNestedType("Layout", Any)!;
object Layout(string name, params object[] spots) { var array = Array.CreateInstance(spotType, spots.Length); for (int i = 0; i < spots.Length; i++) array.SetValue(spots[i], i); return layoutType.GetConstructors(Any).First(c => c.GetParameters().Length == 2).Invoke([name, array]); }
object? Do(string name, params object[] a) => T("LayoutStore").GetMethod(name, Any)!.Invoke(store, a);
int Count() => ((Array)Do("All")!).Length;
bool Fails(Action a) { try { a(); return false; } catch (TargetInvocationException e) { return e.InnerException is InvalidDataException; } }
Check(Count() == 0 && !File.Exists(file), "nothing is written by looking");
Check(Do("Keep", Layout("work", kept, far)) is true && Count() == 1 && Do("Find", "Work") != null && Do("Find", "play") == null, "a kept layout is found again");
Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("chrome", StringComparison.OrdinalIgnoreCase), "the file goes through the protection");
Check(((Array)P(Do("Find", "work")!, "Spots")!).GetValue(0)!.Equals(kept), "every place comes back unchanged");
Check(Do("Keep", Layout("work", kept)) is true && Count() == 1, "the same name replaces");
for (int i = 0; i < 19; i++) Do("Keep", Layout("n" + i, kept));
Check(Count() == 20 && Do("Keep", Layout("one more", kept)) is false && Count() == 20, "no more than twenty");
Check(Do("Drop", "n3") is true && Do("Drop", "n3") is false && Count() == 19, "one is deleted, the others stay");
File.WriteAllBytes(file, turn("{\"Version\":1,\"Layouts\":[{\"Name\":\"x\",\"Spots\":[{\"Program\":\"a\",\"W\":-3}]}]}"u8.ToArray()));
Check(Fails(() => Do("All")), "a damaged file is refused");
var bytes = File.ReadAllBytes(file); Check(Fails(() => Do("Keep", Layout("work", kept))) && File.ReadAllBytes(file).SequenceEqual(bytes), "and never written over");
Directory.Delete(home, true);

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
