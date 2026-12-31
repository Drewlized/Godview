using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Runtime.Loader;

// Usage: picture-words <built app folder> [held.tsv]
// Pictures of the screen in people's own words: what is taken, where it goes, and what "copy it" means right after it.
// Then what must never be in a picture, and that no file is replaced. Changes nothing outside a new temporary folder.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string name) => app.GetType("DrewOrbit." + name, true)!;
object? Call(string type, string name, params object?[] with) => T(type).GetMethod(name, Any)!.Invoke(null, with);
object? Get(object? o, string name) => o?.GetType().GetProperty(name, Any)?.GetValue(o);
string S(object? o, string name) => Get(o, name)?.ToString() ?? "";
string Where(object? o) => (S(o, "Folder") is { Length: > 0 } f ? " place=" + f : "") + (S(o, "Name") is { Length: > 0 } n ? " name=" + n : "");

string Take(string q)
{
    // "Put it in my reply" and the like are asked first, as in the app.
    if (Call("ShotRequest", "Read", q) != null) return "reply";
    if (Call("SystemJob", "Read", q) is not { } job || S(job, "Kind") != "Shot") return "none";
    string what = S(job, "What"); var keep = Get(job, "Keep");
    bool copy = what == "copy" || Get(keep, "Copy") is true;
    return S(job, "Action") + (Get(job, "Amount") is 1 ? "?" : "") + (what is "" or "copy" ? "" : ":" + what) + (copy ? " copy" : "") + Where(keep);
}
string Next(string q)
{
    if (Call("PictureWords", "After", Call("Actions", "CommandText", q)) is not IEnumerable all) return "none";
    return string.Join(" + ", all.Cast<object>().Select(n => S(n, "Kind").ToLowerInvariant() + (S(n, "Kind") == "Attach" ? ":" + S(n, "Into") : "") + (Get(n, "Send") is true ? " send" : "") + Where(n) + " " + S(n, "By").ToLowerInvariant()));
}
string file = args.Length > 1 ? args[1] : Path.Combine(AppContext.BaseDirectory, "../../../cases.tsv");
int right = 0, all = 0;
foreach (string line in File.ReadAllLines(file).Where(l => l.Contains('\t')))
{
    string said = line.Split('\t')[0], want = line.Split('\t')[1], got = said[0] == '>' ? Next(said[1..]) : Take(said);
    all++; if (want == "any") { Console.WriteLine($"NOTE “{said}” is {got}"); right++; continue; }
    if (want.Split('|').Contains(got)) right++;
    Check(want.Split('|').Contains(got), $"“{said}” is {got}, not {want}");
}
Console.WriteLine($"{right} of {all} requests right");
if (args.Length > 1) return failed == 0 ? 0 : 1;

// Two parts of one picture stay one request.
Func<string, string?> none = _ => null;
foreach (string q in new[] { "take a picture of this window and save it on the desktop", "take a picture of this window, call it Rent March and save it in Documents", "take a screenshot and copy it", "copy it and save it on the desktop" })
    Check(Call("SeveralThings", "Read", q, none) is not Array { Length: > 1 }, $"“{q}” is one request");
foreach (var (q, want) in new[] { ("take a picture of this window and mute the sound", 2), ("take a screenshot and then turn on dark mode", 2) })
    Check(Call("SeveralThings", "Read", q, none) is Array { Length: var n } && n == want, $"“{q}” is {want} requests");

// Nothing that is asked before it takes these words.
foreach (var (type, name) in new[] { ("EditRequest", "Read"), ("WheneverCommand", "Read"), ("WheneverAsk", "Read"), ("DictationStart", "Of"), ("SettingsWords", "Read"), ("OpeningRequest", "Read"), ("WholeJob", "Editing"), ("ReplyChange", "Read"), ("WatchAsk", "Read"), ("MouseWords", "Read"), ("TeachRequest", "Read"), ("SwitchPair", "Read"), ("PaintSketch", "Read") })
{
    if (app.GetType("DrewOrbit." + type) is not { } t) { Console.WriteLine("NOTE no " + type); continue; }
    var read = t.GetMethods(Any).Where(m => m.IsStatic && m.Name == name && m.GetParameters() is { Length: > 0 } p && p[0].ParameterType == typeof(string)).OrderBy(m => m.GetParameters().Length).FirstOrDefault();
    if (read == null) { Console.WriteLine($"NOTE no {type}.{name}"); continue; }
    foreach (string line in File.ReadAllLines(file).Where(l => l.Contains('\t') && !l.EndsWith("none")))
    {
        string q = line.Split('\t')[0].TrimStart('>');
        object? got; try { got = read.Invoke(null, read.GetParameters().Select((p, i) => i == 0 ? q : p.ParameterType == typeof(DateTime) ? DateTime.Now : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : p.HasDefaultValue ? p.DefaultValue : null).ToArray()); } catch (TargetInvocationException e) { Console.WriteLine($"NOTE {type}: {e.InnerException!.GetType().Name}"); break; }
        bool took = got is not null && !got.Equals(Activator.CreateInstance(typeof(int))) && !(got.GetType().IsEnum && Convert.ToInt32(got) == 0) && !(got is System.Runtime.CompilerServices.ITuple { Length: > 0 } pair && pair[0] is null or false or "" );
        Check(!took, $"{type} takes “{q}”: {got}");
    }
}
foreach (string line in File.ReadAllLines(file).Where(l => l.Contains('\t') && l[0] != '>' && !l.EndsWith("none")))
    Check(Call("Intent", "IsDiscussion", line.Split('\t')[0].TrimStart('>')) is false, $"“{line.Split('\t')[0]}” is no talk");

// How long "it" is the picture.
// Not every "call it" gives a name.
foreach (string q in new[] { "call that number", "call it back", "call it up", "call that phone number", "call it later" }) Check(Next(q) == "none", $"“{q}” renames nothing: {Next(q)}");
foreach (string q in new[] { "call it back yard", "call it number one" }) Check(Next(q) != "none", $"“{q}” is a name");
var by = T("ShotNext").GetNestedType("Said", Any)!;
bool Fresh(string who, int turns, int seconds) => (bool)Call("PictureWords", "Fresh", Enum.Parse(by, who), turns, TimeSpan.FromSeconds(seconds))!;
Check(Fresh("It", 1, 60) && !Fresh("It", 2, 10) && !Fresh("It", 1, 200), "“it” is the picture only in the next request");
Check(Fresh("Picture", 3, 60) && !Fresh("Picture", 4, 60) && Fresh("Screenshot", 20, 1200) && !Fresh("Screenshot", 1, 2000), "“the screenshot” stays clear for longer");

// What shows through.
bool Shows(Rectangle area, params Rectangle[] front) => (bool)Call("PictureWords", "Shows", area, front)!;
var a = new Rectangle(0, 0, 100, 100);
Check(Shows(a) && !Shows(a, a) && Shows(a, new Rectangle(0, 0, 99, 100)) && !Shows(a, new(0, 0, 50, 100), new(50, 0, 50, 100)) && !Shows(new(5, 5, 0, 0)) && Shows(a, new(10, 10, 20, 20), new(40, 40, 60, 60)), "a window behind others counts while one line of it shows");
var random = new Random(7); int wrong = 0;
for (int i = 0; i < 400; i++)
{
    var fronts = Enumerable.Range(0, random.Next(1, 6)).Select(_ => new Rectangle(random.Next(-5, 15), random.Next(-5, 15), random.Next(1, 25), random.Next(1, 25))).ToArray();
    var box = new Rectangle(0, 0, 20, 20); bool dots = Enumerable.Range(0, 400).Any(n => !fronts.Any(f => f.Contains(n % 20, n / 20)));
    if (Shows(box, fronts) != dots) wrong++;
}
Check(wrong == 0, $"{wrong} of 400 random piles of windows wrong");

// The no is clear and never says the title.
var hide = T("PictureWords").GetNestedType("Hide", Any)!; var step = Call("SeveralThings", "Know", "take a screenshot", none);
foreach (string why in Enum.GetNames(hide)) foreach (bool screen in new[] { false, true })
{
    string? no = (string?)Call("PictureWords", "No", Enum.Parse(hide, why), "Chrome", screen);
    Check(why == "None" ? no == null : no!.Contains("I took nothing") && (bool)Call("SeveralThings", "Failed", step, no)!, $"{why}: {no}");
}
foreach (string done in new[] { "I took a picture of “This can’t be”. It’s on your desktop as “April bill.png”.", "I copied a picture of the screen. It’s also in Pictures, in the Godview folder." })
    Check(!(bool)Call("SeveralThings", "Failed", step, done)!, "done: " + done);

// File names, and never over another file.
string Name(string s) => (string)Call("PictureWords", "FileName", s)!;
Check(Name("April bill") == "April bill" && Name("bug: a/b?") == "Bug a b" && Name("..\\..\\x") == "X" && Name("con") == "Con picture" && Name("photo.png") == "Photo" && Name("???") == "", "names Windows allows");
string temp = Directory.CreateTempSubdirectory("picture-words").FullName;
try
{
    string one = Path.Combine(temp, "Screenshot 1.png"); File.WriteAllText(one, "new"); File.WriteAllText(Path.Combine(temp, "April bill.png"), "old");
    string two = (string)Call("Desktop", "CopyPictureTo", one, temp, "April bill")!, three = (string)Call("Desktop", "CopyPictureTo", one, temp, "April bill")!;
    Check(Path.GetFileName(two) == "April bill (2).png" && Path.GetFileName(three) == "April bill (3).png" && File.ReadAllText(Path.Combine(temp, "April bill.png")) == "old", "a taken name gets a number");
    string four = (string)Call("Desktop", "NamePicture", one, "April bill")!;
    Check(Path.GetFileName(four) == "April bill (4).png" && !File.Exists(one) && File.ReadAllText(four) == "new" && (string)Call("Desktop", "NamePicture", four, "april bill (4)")! == four, "a new name replaces nothing");
}
catch (TargetInvocationException e) { Check(false, "files: " + e.InnerException); }
// "Undo that" takes a saved picture away, and leaves one that somebody changed.
try
{
    var files = T("UndoFiles"); var gone = new List<string>();
    files.GetField("Recycle", Any)!.SetValue(null, (Action<string>)(p => { gone.Add(p); File.Delete(p); })); files.GetField("HasBin", Any)!.SetValue(null, (Func<string, bool>)(_ => true));
    string shot = Path.Combine(temp, "shot.png"); File.WriteAllText(shot, "picture");
    // The step as PictureTurn.Saved makes it. That class needs Windows to load.
    var saved = T("UndoStep").GetConstructors(Any).First(c => c.GetParameters().Length == 7).Invoke(["copy", "saved the picture", null, shot, null, Call("UndoLog", "Stamp", shot), null]);
    async Task<string?> Back() => await (Task<string?>)Call("UndoFiles", "RemoveCopy", saved, CancellationToken.None)!;
    Check(await Back() == null && gone.Count == 1 && !File.Exists(shot), "undo puts the saved picture in the Recycle Bin");
    File.WriteAllText(shot, "another one"); Check(await Back() != null && File.Exists(shot), "undo leaves another file with that name");
}
catch (TargetInvocationException e) { Check(false, "files: " + e.InnerException); }
finally { Directory.Delete(temp, true); }
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
