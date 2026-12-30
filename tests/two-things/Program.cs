using System.Reflection;
using System.Runtime.Loader;

// Usage: TwoThings <published app folder> [file with sentences]
// Reads the compiled application's rules for several requests in one sentence. No window, sound or input is used.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; if (!ok || args.Contains("-v")) Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "DrewOrbit.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var things = app.GetType("DrewOrbit.SeveralThings", true)!;
object? Get(object o, string name) => o.GetType().GetProperty(name, Any)!.GetValue(o);

// These stand for the apps on the PC. The real list is read from Windows.
var installed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["word"] = "Word", ["excel"] = "Excel", ["chrome"] = "Google Chrome", ["google chrome"] = "Google Chrome", ["edge"] = "Microsoft Edge", ["spotify"] = "Spotify",
    ["notepad"] = "Notepad", ["paint"] = "Paint", ["calculator"] = "Calculator", ["discord"] = "Discord", ["steam"] = "Steam", ["photos"] = "Photos",
    ["obs studio"] = "OBS Studio", ["command and conquer"] = "Command and Conquer", ["outlook"] = "Outlook", ["file explorer"] = "File Explorer",
    ["just dance"] = "Just Dance"
};
string? Name(string request)
{
    string text = ((string)app.GetType("DrewOrbit.Actions")!.GetMethod("CommandText", Any)!.Invoke(null, [request])!).TrimEnd('.', '!', '?');
    var m = System.Text.RegularExpressions.Regex.Match(text, "(?i)^(?:open(?: up)?|launch|start|bring up|pull up|switch to|take me to) (?:my |the )?(.+?)(?: app)?$");
    return m.Success ? installed.GetValueOrDefault(m.Groups[1].Value) : null;
}
var read = things.GetMethod("Read", Any)!;
object[]? Parts(string q)
{
    try { return ((Array?)read.Invoke(null, [q, (Func<string, string?>)Name]))?.Cast<object>().ToArray(); }
    catch (TargetInvocationException e) { Console.WriteLine("THREW " + q + ": " + e.InnerException); failed++; return null; }
}
string Show(object[]? parts) => parts == null ? "-" : string.Join(" | ", parts.Select(p => Get(p, "Text")));
if (args.Length > 1 && File.Exists(args[1]))
{
    foreach (string q in File.ReadAllLines(args[1]).Where(l => l.Trim() != ""))
        Console.WriteLine($"{q}\n      {(Parts(q) is { } p ? string.Join(" | ", p.Select(x => $"{Get(x, "Text")} [{Get(x, "Kind")} {Get(x, "Name")}]")) : "-")}");
    return 0;
}
// ---- One sentence, several requests ----
void Splits(string q, params string[] expected)
{
    string got = Show(Parts(q)), want = string.Join(" | ", expected);
    Check(string.Equals(got, want, StringComparison.OrdinalIgnoreCase), $"“{q}” is {want}" + (got == want ? "" : $"   got {got}"));
}
void Whole(string q) { string got = Show(Parts(q)); Check(got == "-", $"“{q}” stays one request" + (got == "-" ? "" : $"   got {got}")); }

Splits("open Chrome, go to YouTube and make it louder", "open Chrome", "go to YouTube", "make it louder");
Splits("open Chrome go to YouTube make it louder", "open Chrome", "go to YouTube", "make it louder");
Splits("close Word and then open my last download", "close Word", "open my last download");
Splits("open Notepad and type hello", "open Notepad", "type hello");
Splits("open Notepad and type hello and goodbye, then press enter", "open Notepad", "type hello and goodbye, then press enter");
Splits("open Notepad and type close Word and open Excel", "open Notepad", "type close Word and open Excel");
Splits("open Word and Excel", "open Word", "open Excel");
Splits("open Chrome, Spotify and Notepad", "open Chrome", "open Spotify", "open Notepad");
Splits("close Word, Excel and Discord", "close Word", "close Excel", "close Discord");
Splits("open Word on the left screen and Excel on the right screen", "open Word on the left screen", "open Excel on the right screen");
Splits("mute the sound and minimize everything", "mute the sound", "minimize everything");
Splits("pause the music and turn the volume down", "pause the music", "turn the volume down");
Splits("open Downloads and Documents", "open Downloads", "open Documents");
Splits("open Photos then Downloads", "open Photos", "open Downloads");
Splits("open gmail and youtube", "open gmail", "open youtube");
Splits("take a screenshot and open Paint", "take a screenshot", "open Paint");
Splits("set a timer for ten minutes and open Spotify", "set a timer for ten minutes", "open Spotify");
Splits("mute the sound and remind me in ten minutes to stretch and drink", "mute the sound", "remind me in ten minutes to stretch and drink");
Splits("scroll down and open the first link", "scroll down", "open the first link");
Splits("open a new tab and go to gmail", "open a new tab", "go to gmail");
Splits("open Bluetooth settings and mute the sound", "open Bluetooth settings", "mute the sound");
Splits("turn off wifi and open Word", "turn off wifi", "open Word");
Splits("open Chrome, go to YouTube, search for piano music and make it louder", "open Chrome", "go to YouTube and search for piano music", "make it louder");
Splits("search YouTube for piano music and make it louder", "search YouTube for piano music", "make it louder");
Splits("google cats and dogs and then open Word", "google cats and dogs", "open Word");
Splits("play the second video and make it full screen", "play the second video", "make it full screen");
Splits("open Command and Conquer and mute the sound", "open Command and Conquer", "mute the sound");
Splits("First open Word, then open Excel, and finally mute the sound.", "open Word", "open Excel", "mute the sound");
Splits("Can you open Word and Excel please?", "open Word", "open Excel");
Splits("open my last download and close it", "open my last download", "close it");
Splits("save it and then close Word", "save it", "close Word");

// ---- The way people speak ----
Splits("um okay so can you open Chrome and uh go to YouTube and like make it louder", "open Chrome", "go to YouTube", "make it louder");
Splits("can you open Word and also could you mute the sound", "open Word", "mute the sound");
Splits("I want you to open Word and after you did that open Excel", "open Word", "open Excel");
Splits("I want you to open Word and to mute the sound", "open Word", "mute the sound");
Splits("I'd like you to pause the music and I also want you to open Word", "pause the music", "open Word");
Splits("once you're done with that open Word and then, when that's done, mute the sound", "open Word", "mute the sound");
Splits("okay so first open Word then uh Excel and finally, um, mute the sound", "open Word", "open Excel", "mute the sound");
Splits("come on, open Word and close Excel, come on", "open Word", "close Excel");
Splits("open open Word and mute the sound", "open Word", "mute the sound");
Splits("open Chrome and and go to go to YouTube", "open Chrome", "go to YouTube");
Splits("open Word open Word and mute the sound", "open Word", "mute the sound");
Splits("open um Word and turn the volume uh down", "open Word", "turn the volume down");
Splits("open both Word and Excel", "open Word", "open Excel");
Splits("open Word and Excel both", "open Word", "open Excel");
Splits("can you close both Word and Excel please", "close Word", "close Excel");
Splits("open Word as well as Excel", "open Word", "open Excel");
Splits("open Word and Excel too and mute the sound as well", "open Word", "open Excel", "mute the sound");
Splits("open Chrome please go to YouTube and make it please louder", "open Chrome", "go to YouTube", "make it louder");
Splits("open Chrome um go to YouTube um make it louder", "open Chrome", "go to YouTube", "make it louder");
Splits("open Word and, you know, Excel", "open Word", "open Excel");
Splits("open Word, uh, Excel and Paint", "open Word", "open Excel", "open Paint");
Splits("open Word first and then Excel", "open Word", "open Excel");
Splits("go to YouTube first and then open Word", "go to YouTube", "open Word");
Splits("Can you open Word? And can you mute the sound?", "open Word", "mute the sound");
Splits("take a screenshot, please, and then open Paint, okay", "take a screenshot", "open Paint");
Splits("set a timer for um ten minutes please and open Spotify too", "set a timer for ten minutes", "open Spotify");
Splits("open Command and Conquer and um mute the sound please", "open Command and Conquer", "mute the sound");
Splits("open Spotify and Just Dance", "open Spotify", "open Just Dance");
Splits("open Spotify and just Word", "open Spotify", "open Word");
Splits("open Chrome go to gmail take a screenshot", "open Chrome", "go to gmail", "take a screenshot");
Splits("google cats and dogs and could you open Word", "google cats and dogs", "open Word");
// Text to type, to search for or to remember stays exactly as it was said.
Splits("open Notepad and um type um hello you know please", "open Notepad", "type um hello you know please");
Splits("open Notepad and type see you now", "open Notepad", "type see you now");
Splits("open Notepad and type I would like to close Word, thanks", "open Notepad", "type I would like to close Word, thanks");
Splits("open Notepad and please type open open Word too", "open Notepad", "type open open Word too");
Splits("google cats and uh dogs and then open Word", "google cats and uh dogs", "open Word");
Splits("mute the sound and remind me in ten minutes to um stretch, you know", "mute the sound", "remind me in ten minutes to um stretch, you know");
foreach (string q in new[] {
    // A correction, or it may be one.
    "open Word, uh, Excel", "open Word uh Excel", "scroll up uh down and open Word", "make it louder, um, quieter and open Word", "make it louder um make it quieter and open Word", "set the volume to twenty uh thirty and open Word", "open Word um no close Excel", "open Word uh I mean Excel and mute the sound",
    // It may only be wanted later.
    "set a timer for ten minutes and after that open Spotify", "set a timer for ten minutes and when you're done open Spotify", "play the second video and after that open Word", "open Word after you close Excel", "after you open Word close Excel", "open Word when Excel is done and mute the sound", "mute the sound and open Word first",
    "um can you open Word and like don't close Excel", "can you maybe open Word and close Excel", "I don't want you to open Word and close Excel", "can you open Word and please never close Excel", "okay so open Word or uh Excel", "open Word and um close it uh tomorrow", "open Word and if you can close Excel",
    // "Both" goes with two names.
    "open both Word, Excel and Paint", "open both of them and mute the sound", "close both and open Word", "open both Word and mute the sound", "both open Word and close Excel or Paint",
    // Where the title or the search ends is not certain.
    "mute the sound and google cats and um open Word", "search for who can you trust and can you open Word", "google how to open Word and can you close Excel", "play come on Eileen and mute the sound", "um play please please me and mute the sound",
    // A word that belongs to nothing.
    "open Word and make it louder Excel", "close Excel and make it a bit louder for grandma", "make it louder both and open Word", "open Word and play the second video and buy milk", "open Word and go to YouTube first",
    "go to YouTube and like the second video", "go to YouTube and like this video", "open Word and tell me um a joke", "open Word and you know what I mean", "can you open Word and can you help me", "open Word and I want Excel to be bigger", "do you want me to open Word and close Excel", "I think you should open Word and close Excel", "I just opened Word and closed Excel",
    "open Google Play and mute the sound", "um okay so open Command and Conquer", "like open Word", "please um open open Word", "remind me in ten minutes to um stretch and please open Word", "type um hello and could you open Word", "um", "um and uh", "okay so like", "can you and could you", "both and both", "open both", "please please please" }) Whole(q);

// "And also" ends a search. Names may come without commas, when they can be cut in only one way.
Splits("mute the sound and google cats and also open Word", "mute the sound", "google cats", "open Word");
Splits("open Word Excel and Outlook please", "open Word", "open Excel", "open Outlook");
Splits("close Steam Discord and Spotify", "close Steam", "close Discord", "close Spotify");
Splits("open Outlook Word Excel and Chrome and then mute the sound", "open Outlook", "open Word", "open Excel", "open Chrome", "mute the sound");
Splits("open Google Chrome Excel and Paint", "open Google Chrome", "open Excel", "open Paint");
Splits("alright computer save this and close Word", "save this", "close Word");
Splits("save this close Excel show the desktop and then lower the volume", "save this", "close Excel", "show the desktop", "lower the volume");
Whole("open Word Blorbo and Excel");Whole("open Word Excel notes and mute the sound");Whole("open Word document Excel");Whole("close Word Excel Discord Steam Spotify");Whole("open the word Excel");

// One request, or one that another route already does as a whole.
foreach (string q in new[] { "open Command and Conquer", "google cats and dogs", "play salt and pepper", "play open your eyes", "go to YouTube and search for piano music", "turn off wifi and bluetooth", "search for how to close Word and open Excel", "type hello and open Word", "type go to the shop and open Word", "remind me in ten minutes to stretch and mute the sound", "open the report and the summary", "copy hello and goodbye" }) Whole(q);
// "This" is the window in front now. After closing something, nobody knows what comes forward.
foreach (string q in new[] { "open Chrome and close this window", "open Chrome and close this tab", "open Notepad and close this tab", "open Word and minimize this", "open Word and copy this", "open Word and save this", "minimize Word and close it", "close Notepad and type hello", "close Chrome and undo that", "close Word and press enter", "show the desktop and close this window", "close Word, mute the sound and type hello" }) Whole(q);
Splits("close Word and open Notepad and type hello", "close Word", "open Notepad", "type hello");
Splits("minimize Word and close Excel", "minimize Word", "close Excel");
Splits("close this window and open Word", "close this window", "open Word");
Splits("bookmark this page and close this tab", "bookmark this page", "close this tab");
Splits("open Chrome and make chrome full screen", "open Chrome", "make chrome full screen");
Splits("save this then print it", "save this", "print it");
Splits("pause the music and lock the computer", "pause the music", "lock the computer");
foreach (string q in new[] { "lock the computer and open Word", "print this and close Word and type hello", "print this page and press enter", "open Word and print this", "close Word and bookmark this", "lock the door and mute the sound" }) Whole(q);
// A condition, a choice, a correction, a later time or a negation.
foreach (string q in new[] { "open Word and don't save", "open Word and never close Excel", "open Word or Excel", "open Word if Excel is closed", "open Word, actually open Excel", "open Word and close it tomorrow", "mute the sound until I open Word", "open Word, wait, open Excel", "open Word unless Excel is open", "close Word but open Excel", "mute and minimize everything in ten minutes", "open Word in ten minutes and mute the sound", "open Word instead and mute the sound", "open Word before you close Excel" }) Whole(q);
// A part that isn't known by itself. Doing only the rest would be a guess.
foreach (string q in new[] { "open Word and tell me a joke", "close the deal and open Word", "delete the file and open Word", "shut down the computer and open Word", "turn off the lights and open Word", "open Blorbo and mute the sound", "mute the sound and email my boss", "open Word and buy milk", "open Paint and draw a circle", "right click this and open Word", "drag it to the left and open Word", "go to Amazon and search for shoes", "open Chrome and go to that page I liked" }) Whole(q);
// A question is not a request.
foreach (string q in new[] { "how do I open Word and Excel", "what happens when I open Word and close Excel", "is Word open and Excel closed?", "why did you open Word and close Excel" }) Whole(q);
Whole("open Word, Excel, Spotify, Discord, Steam and Paint");
Whole("open \"Word\" and close Excel");
Whole("");Whole("and");Whole("and then");Whole(", , ,");Whole("open and close and open");
Whole(string.Concat(Enumerable.Repeat("open Word and ", 60)));

// Speech is cleaned before it is split. What a later part types or remembers stays as it was said.
var repair=app.GetType("DrewOrbit.SpokenRepair")!.GetMethods(Any).First(m=>m.Name=="Resolve" && m.GetParameters().Skip(1).All(p=>p.HasDefaultValue));
string Clean(string q){var a=new object?[repair.GetParameters().Length];a[0]=q;for(int i=1;i<a.Length;i++)a[i]=repair.GetParameters()[i].DefaultValue;return (string)Get(repair.Invoke(null,a)!,"Text")!;}
foreach(var (said,want) in new[]{("open Notepad and um type um hello","open Notepad and type um hello"),("open Notepad and type open open Word too","open Notepad and type open open Word too"),("mute the sound and remind me in ten minutes to um stretch you know","mute the sound and remind me in ten minutes to um stretch you know"),
    ("um open open Word and uh close Excel","open Word and close Excel")})
    Check(Clean(said)==want,$"“{said}” is cleaned to “{Clean(said)}”, should be “{want}”");

// ---- What was done ----
var kinds = app.GetType("DrewOrbit.PartKind")!;
var partType = app.GetType("DrewOrbit.SentencePart")!;
object Part(string text, string kind, string name = "") => Activator.CreateInstance(partType, Any, null, [text, Enum.Parse(kinds, kind), name], null)!;
bool Failed(string kind, string answer, string text = "x") => (bool)things.GetMethod("Failed", Any)!.Invoke(null, [Part(text, kind), answer])!;
foreach (var (kind, answer) in new[] {
    ("App", "Opening Word. Verified on display 1."), ("App", "Opening Word. I could not verify a matching window to move."), ("File", "Opening “can’t stop.mp3” from Downloads."), ("Settings", "Opening Night light in Settings. I haven’t changed anything. The control is on that page."),
    ("Sound", "Audio muted."), ("Sound", "Volume 60%."), ("Windows", "Here’s the desktop. Say “bring everything back” to undo that."), ("Named", "Closed Word."), ("Scroll", "Scrolled down."), ("Type", "Typed."), ("Key", "Pressed Ctrl+S in Notepad."),
    ("Wait", "Timer set for 10 minutes. It rings at 18:10."), ("Browse", "Showing tab 2."), ("Video", "Playing “I can’t stop”."), ("Front", "Maximized."), ("Front", "Already maximized."), ("Picture", "Saved 1920 × 1080 to C:\\Pictures\\a.png") })
    Check(!Failed(kind, answer), $"“{answer}” counts as done");
Check(!Failed("Named", "Word isn’t open.", "close Word"), "Closing an app that is not open is done");
Check(Failed("Named", "Word isn’t open.", "maximize Word"), "Maximizing an app that is not open is not done");
foreach (var (kind, answer) in new[] {
    ("App", "I couldn't find Word installed on this PC."), ("App", "The window hasn’t appeared."), ("Named", "Word wants to know what to do with the unsaved file."), ("File", "I found nothing with that name."), ("Named", "I asked Word to close. It may be waiting for you."), ("Named", "Okay. I left it open."), ("Named", "Windows declined to close Word."), ("Type", "Click where you want it first, then ask again."),
    ("Key", "The cursor moved, so I pressed nothing. Ask me again."), ("Browse", "The tab did not switch."), ("Browse", "Which tab? I see more than two."), ("Browse", "I need one selected tab."), ("Video", "YouTube is still opening. I won’t open another tab."), ("Control", "This PC has no built-in screen that accepts brightness changes."),
    ("Control", "No music app is offering controls right now."), ("Front", "That window changed. I left it alone."), ("Scroll", "No visible scrollable area in this window."), ("Video", "Which visible video should I click?"), ("Sound", ""), ("Copy", "The clipboard is empty.") })
    Check(Failed(kind, answer), $"“{answer}” stops the rest");

// ---- The list of parts, as the app uses it ----
var listType = app.GetType("DrewOrbit.PartList")!;
Array Array3(params object[] items) { var a = Array.CreateInstance(partType, items.Length); for (int i = 0; i < items.Length; i++) a.SetValue(items[i], i); return a; }
object New(params object[] items) => Activator.CreateInstance(listType, Any, null, [Array3(items), true, 7, false], null)!;
bool Flag(object list, string name) => (bool)listType.GetField(name, Any)!.GetValue(list)!;
string After(object list, string answer, bool question = false, bool stopped = false) { object?[] a = [answer, question, stopped, null]; return (string)listType.GetMethod("After", Any)!.Invoke(list, a)!; }
void Advance(object list) => listType.GetMethod("Advance", Any)!.Invoke(list, null);
object Three() => New(Part("open Chrome", "App", "Google Chrome"), Part("close Word", "Named", "word"), Part("make it louder", "Sound"));

var list = Three();
Check(After(list, "Opening Google Chrome. Verified on display 1.") != "" && Flag(list, "Ready"), "After the first part the next one may start");
Advance(list);
Check(!Flag(list, "Ready") && Flag(list, "Starting"), "The next part starts once");
string text1 = After(list, "Close Word?", question: true);
Check(text1 == "Opening Google Chrome. Close Word? After that comes “make it louder”." && Flag(list, "Waiting") && !Flag(list, "Ready"), "A question holds the later parts: " + text1);
Check(After(list, "Close Word?", question: true).Contains("Close Word?") && Flag(list, "Waiting"), "Asked again, it still waits");
After(list, "Closed Word.");
Check(Flag(list, "Ready") && !Flag(list, "Waiting"), "After a yes the list goes on");
Advance(list);
text1 = After(list, "Volume 60%.");
Check(text1 == "Opening Google Chrome. Closed Word. Volume 60%." && !Flag(list, "Ready") && !Flag(list, "Waiting"), "The last answer names every result: " + text1);

list = Three(); After(list, "Opening Google Chrome."); Advance(list); After(list, "Close Word?", question: true);
listType.GetField("Declined", Any)!.SetValue(list, true);
text1 = After(list, "Okay. I left it open.");
Check(text1 == "Okay. I left it open. I did “open Chrome”. I didn’t do “make it louder”." && !Flag(list, "Ready"), "A no ends the rest and says so: " + text1);

list = Three();
text1 = After(list, "I couldn't find Google Chrome installed on this PC.");
Check(text1 == "I couldn't find Google Chrome installed on this PC. I didn’t do “close Word” and “make it louder”." && !Flag(list, "Ready"), "The first part fails: " + text1);
list = Three(); After(list, "Opening Google Chrome."); Advance(list);
Check((string)listType.GetMethod("Stopped", Any)!.Invoke(list, null)! == "Stopped. I did “open Chrome”. I didn’t do “make it louder”.", "Stop says how far it got");
Check(After(list, "Anything", stopped: true).Contains("didn’t do") && !Flag(list, "Ready"), "A stopped part ends the rest");

list = Three();
Check(listType.GetMethod("Refuse", Any)!.Invoke(list, [(Func<string, bool>)(p => p.Contains("Word"))]) is true, "“Don’t close Word” takes that part off the list");
text1 = After(list, "Opening Google Chrome.");
Check(!Flag(list, "Ready") && text1 == "Opening Google Chrome. I left out the rest, as you said.", "and what follows it: " + text1);
Check(listType.GetMethod("Refuse", Any)!.Invoke(Three(), [(Func<string, bool>)(p => p.Contains("Chrome"))]) is false, "A part that already runs is not taken off here");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
