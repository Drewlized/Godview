using System.Reflection;

// Usage: RequestRules <published app folder>
// Reads the compiled application's pure rules. No window, browser or input is used.
int failed = 0;
void Check(bool ok, string name) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "Godview.dll")));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
MethodInfo? Method(string type, string name) => app.GetType("DrewOrbit." + type, true)!.GetMethods(Any).FirstOrDefault(m => m.Name == name);
object? Call(string type, string name, params object?[] a)
{
    try { return Method(type, name) is { } m ? m.Invoke(null, a) : "missing " + name; }
    catch (TargetInvocationException e) { return "threw " + e.InnerException!.Message; }
}
string Command(string q) => ((string)Call("Actions", "CommandText", q)!).TrimEnd('.', '?', '!').ToLowerInvariant();

object Page(string address, string document) => Activator.CreateInstance(app.GetType("DrewOrbit.Desktop+PageMark", true)!, Any | BindingFlags.Instance, null, new object[] { address, document }, null)!;
bool SameView(string before, string now, object? page, object? live)
{
    var method = Method("Desktop", "SameView")!;
    var read = typeof(Same<>).MakeGenericType(app.GetType("DrewOrbit.Desktop+PageMark", true)!).GetMethod("Reader")!.Invoke(null, new[] { live });
    return (bool)method.Invoke(null, new[] { before, now, page, read })!;
}
if (Method("Desktop", "SameView") == null) Check(false, "A page may change its own title");
else
{
    var mail = Page("https://mail.example/inbox", "42.7");
    Check(SameView("Inbox (3)", "Inbox (4)", mail, Page("https://mail.example/inbox", "42.7")), "A new unread count is still the same page");
    Check(!SameView("Inbox (3)", "Inbox (4)", mail, Page("https://mail.example/message", "42.7")), "Another address is another page");
    Check(!SameView("Inbox (3)", "Inbox (4)", mail, Page("https://mail.example/inbox", "42.9")), "The same address in another tab, or reloaded, is another page");
    Check(!SameView("Inbox (3)", "Inbox (4)", mail, null), "A page that cannot be read is not trusted");
    Check(!SameView("Notes", "Other notes", null, null), "Other programs still need the same title");
    Check(SameView("Notes", "Notes", null, null), "An unchanged title needs no page read");
}

// Carrying on with a typed search or a loaded video: any wording made only of words that mean that, and nothing else.
string Carried(string name, string q) => Call("CarryOn", name, q) switch { null => "", var v => v.ToString()! };
foreach (var q in new[] { "submit", "submit it", "enter", "press enter", "hit enter", "click enter", "hit the enter key", "search", "search it", "click search", "click the search button", "click on the search icon", "ok now search for it", "go ahead and search", "can you search that please", "click it to search", "click to search it", "press the magnifying glass", "tap the magnifier", "just press enter for me", "and hit return", "okay submit that" })
    Check(Carried("Send", q) == "(True, True)", $"“{q}” sends a typed search");
foreach (var q in new[] { "go", "ok go", "do it", "send it", "find it", "look it up" })
    Check(Carried("Send", q) == "(True, False)", $"“{q}” sends it only right after GODVIEW typed it");
foreach (var q in new[] { "search for shoes", "click the search bar", "go to the search box", "don't search", "submit the order", "send it to Sam", "enter my name", "go back", "click on that", "show me", "press the button", "submit the form", "search my email", "i want to go home", "go back up" })
    Check(Carried("Send", q) == "(False, False)", $"“{q}” is not about sending a typed search");
foreach (var q in new[] { "unpause the video", "unpause video", "unpause my video", "unpause the youtube video", "un-pause it", "resume", "resume the movie", "play", "play the video", "keep playing", "continue the video please", "can you start the video again", "keep the video going", "hit the play button", "press play", "play the video again", "put the video back on" })
    Check(Carried("Player", q).StartsWith("(play"), $"“{q}” plays what is loaded");
foreach (var q in new[] { "pause", "pause it", "pause the video", "pause this for a second", "stop the video", "stop playing", "stop playing the video", "freeze the video", "can you pause that please", "hold the video for a minute", "put the video on pause" })
    Check(Carried("Player", q).StartsWith("(pause"), $"“{q}” pauses it");
foreach (var q in new[] { "play a song", "play music", "play despacito", "stop", "hold on", "continue", "start", "don't play the video", "play the next video", "play the second video", "pause my subscription", "stop listening", "resume my task", "play a game", "go back", "start the timer", "stop it", "play videos of cats", "share the video", "delete the video", "why is the video paused" })
    Check(Carried("Player", q) == "", $"“{q}” is something else");
Check(Carried("TypedIn", "type lofi beats in the search bar") == "(lofi beats, False)" && Carried("TypedIn", "put running shoes into the search box and hit enter") == "(running shoes, True)" && Carried("TypedIn", "write cats in the YouTube search bar, then search") == "(cats, True)", "words for a search field");
Check(Carried("TypedIn", "type hello in the document") == "" && Carried("TypedIn", "type it in the search bar") == "" && Carried("TypedIn", "type shoes in the search bar and buy them") == "", "other places and longer jobs stay out");

foreach (var (q, browser, app2) in new[] { ("close it", true, false), ("close this", true, false), ("close that please", true, false), ("close this tab", true, true), ("close the window", false, false), ("close this window", false, false) })
{
    var goal = Call("Desktop", "CloseGoal", Command(q));
    Check(Equals(Call("Desktop", "ClosesTab", goal, true), browser), $"“{q}” in a browser closes the {(browser ? "tab" : "window")}");
    Check(Equals(Call("Desktop", "ClosesTab", goal, false), app2), $"“{q}” elsewhere closes the {(app2 ? "tab" : "window")}");
}

foreach (var (same, minimized, held, quiet, ok, what) in new[] {
    (true, false, false, 700u, true, "A quiet PC lets the browser on the named display come forward"),
    (true, false, false, 699u, false, "Recent typing or clicking keeps the other app in front"),
    (true, false, true, 5000u, false, "A held key or button keeps the other app in front"),
    (false, false, false, 5000u, false, "Switching apps after asking keeps the new app in front"),
    (true, true, false, 5000u, false, "A minimized browser is not brought forward") })
    Check(Equals(Call("Desktop", "BringForward", same, minimized, held, quiet), ok), what);
foreach (var (q, named) in new[] { ("open the second link on my left monitor", true), ("scroll down on display 2", true), ("open the second link", false), ("scroll down", false), ("don't scroll on my left monitor", false) })
    Check((Call("Desktop", "RequestedMonitor", q) != null) == named, $"“{q}” {(named ? "names" : "does not name")} a display");

object? Tab(string title, params (string, string)[] tabs) => Call("Desktop", "VisibleExplorerTab", title, tabs);
foreach (var (x, y, w, h, ok, what) in new[] {
    (0.0, 40.0, 0.0, 0.0, true, "A control pushed down by an ad is followed"), (0.0, 0.5, 0.0, 0.0, true, "Half a pixel is followed"),
    (0.0, 0.0, 0.0, 0.0, false, "A control that stayed needs no change"), (0.0, 301.0, 0.0, 0.0, false, "A far jump is not followed"),
    (-301.0, 0.0, 0.0, 0.0, false, "A far sideways jump is not followed"), (0.0, 40.0, 40.0, 0.0, false, "A control that changed size is not followed") })
    Check(Equals(Call("Desktop", "Nudged", x, y, w, h), ok), what);

(string, string) docs = ("Documents", @"C:\Users\a\Documents"), work = ("Documents 2024", @"D:\Documents 2024"), pics = ("Pictures", @"C:\Users\a\Pictures");
Check(Equals(Tab("Pictures and 1 more tab - File Explorer", docs, pics), 1), "The visible Explorer tab is found");
Check(Equals(Tab("Documents 2024 and 1 more tab - File Explorer", docs, work), 1), "A longer folder name is not mistaken for a shorter one");
Check(Equals(Tab(@"C:\Users\a\Pictures and 1 more tab - File Explorer", docs, pics), 1), "A full path in the title bar works");
Check(Equals(Tab("Documents and 1 more tab - File Explorer", docs, (docs.Item1, @"D:\Documents")), -1), "Two tabs with the same folder name are refused");
Check(Equals(Tab("Something else", docs), 0), "A single tab is unchanged");

object? Strip(double[] page, params double[][] boxes)
{
    if (Method("Desktop", "StripTabs") is not { } m) return "missing StripTabs";
    var box = app.GetType("DrewOrbit.Desktop+TabBox", true)!;
    // Left, top, width, height.
    object Box(double[] r) => Activator.CreateInstance(box, r[0], r[1], r[0] + r[2], r[1] + r[3])!;
    var source = Array.CreateInstance(box, boxes.Length);
    for (int i = 0; i < boxes.Length; i++) source.SetValue(Box(boxes[i]), i);
    var same = typeof(Same<>).MakeGenericType(box).GetMethod("Value")!.CreateDelegate(typeof(Func<,>).MakeGenericType(box, box));
    var found = (Array)m.MakeGenericMethod(box).Invoke(null, [source, same, Box(page)])!;
    return string.Join(",", found.Cast<object>().Select(x => Array.IndexOf(source, x)));
}
double[] insidePage = [400, 300, 120, 30];
Check(Equals(Strip([0, 90, 1600, 900], [10, 8, 200, 34], [210, 8, 200, 34], insidePage), "0,1"), "Tabs above the page are used, tabs inside it are not");
Check(Equals(Strip([240, 90, 1360, 900], [8, 120, 220, 34], [8, 160, 220, 34], insidePage), "0,1"), "Vertical tabs beside the page are used");
Check(Equals(Strip([0, 90, 1300, 900], [10, 8, 200, 34], [1310, 120, 100, 30]), "0"), "A side panel does not compete with a normal tab row");
Check(Equals(Strip([240, 90, 1360, 900], [8, 40, 220, 34], [8, 80, 220, 34], [8, 120, 220, 34], insidePage), "0,1,2"), "A vertical list that starts above the page keeps its first tabs");
Check(Equals(Strip([240, 90, 1360, 900], [8, 8, 150, 34], [160, 8, 200, 34], [8, 120, 220, 34]), "0,1"), "A left side panel does not turn a tab row into a list");

foreach (var (q, term) in new[] {
    ("search google for c++ tutorials", "c++ tutorials"), ("google c# string format", "c# string format"), ("google what is 15% of 80?", "what is 15% of 80"),
    ("google 5.5 / 2", "5.5 / 2"), ("google हिन्दी समाचार", "हिन्दी समाचार"), ("show me pictures of at&t stores", "at&t stores"),
    ("search google for red shoes", "red shoes"), ("google red shoes on google", "red shoes") })
    Check(Call("Desktop", "WebGoal", Command(q), "") is ValueTuple<string, bool> goal && goal.Item1 == term, $"“{q}” searches for “{term}”");
Check(Call("Desktop", "WebGoal", "google him", "Alan Turing - Google Search") is ValueTuple<string, bool> { Item1: "Alan Turing" }, "“google him” still uses the page title");
Check(Call("Desktop", "WebGoal", "google my password", "") == null, "Private searches are still left alone");

foreach (var (q, text) in new[] { ("put the following on my clipboard: call me right now", "call me right now"), ("copy the following: call me now", "call me now") })
    Check(Equals(Call("CopyText", "Literal", q), text), $"“{q}” copies every word");

foreach (var page in new[] { "https://example.com/", "http://localhost:8080/", "file:///C:/Users/a/Documents/guide.pdf", "chrome://newtab/", "chrome://new-tab-page/", "edge://newtab/", "chrome://history/", "chrome://downloads/", "chrome://bookmarks/" })
    Check(Equals(Call("Desktop", "ReadablePage", page), true), $"{page} can be scrolled, reloaded and left with Back");
foreach (var page in new[] { "chrome://settings/", "chrome://settings/passwords", "chrome://password-manager/passwords", "chrome://extensions/", "chrome://flags/", "edge://settings/profiles", "chrome://newtab@settings/", "chrome-extension://newtab/x.html", "devtools://devtools/x", "javascript:alert(1)", "data:text/html,x", "", null })
    Check(Equals(Call("Desktop", "ReadablePage", page), false), $"{(string.IsNullOrEmpty(page) ? "An empty address" : page)} stays protected");

foreach (var (q, draft) in new[] {
    ("search google for nba draft results", false), ("google fill dirt prices", false), ("play fill the void", false),
    ("draft a reply to this email", true), ("fill out this form", true), ("write a draft of a thank you email", true),
    ("search my notes and fill in the form", true), ("look up the address, then fill it in", true), ("google the address, fill in the form", true) })
    Check(Equals(Call("DraftEvidence", "IsDraft", q), draft), $"“{q}” is {(draft ? "" : "not ")}form filling");

Type stopReason = app.GetType("DrewOrbit.StopReason") ?? typeof(DayOfWeek);
string Cause(object? error) => error is Exception e ? Call("StopReasons", "Of", e)?.ToString() ?? "" : "missing";
if (stopReason == typeof(DayOfWeek)) Check(false, "Every stop has a plain reason");
else
{
    foreach (var (moved, held, sent, cause, words) in new (bool, int, bool?, string, string)[] {
        (true, 0, null, "YourInput", "The mouse moved."), (false, 0, null, "UnknownInput", "another program sent it"),
        (false, 124, null, "HeldKey", "F13 is held down."), (false, 5, false, "HeldKey", "A side mouse button is held down."),
        (false, 65, null, "HeldKey", "A key is held down."), (true, 0, true, "YourInput", "may have completed"),
        (false, 0, true, "UnknownInput", "may have completed"), (false, 160, true, "HeldKey", "may have completed") })
    {
        var error = Call("StopReasons", "Input", moved, held, sent) as Exception;
        Check(Cause(error) == cause && error!.Message.Contains(words), $"Input stop: {error?.Message}");
    }
    foreach (var (text, cause) in new[] { ("The link is covered.", "Covered"), ("The link changed. I stopped.", "TargetChanged"), ("Which field should I use?", "Other") })
        Check(Cause(new InvalidOperationException(text)) == cause, $"“{text}” is recorded as {cause}");
    var marked = Call("StopReasons", "Mark", new InvalidOperationException("The page changed"), Enum.Parse(stopReason, "PageType"));
    Check(marked!.GetType() == typeof(InvalidOperationException) && Cause(marked) == "PageType", "A known reason wins, and the error keeps its type");
    var line = (string)Call("StopReasons", "Line", Enum.Parse(stopReason, "TitleChanged"), "chrome", new DateTime(2026, 1, 2, 16, 5, 9))!;
    Check(line == "stopped · title changed · chrome · 16:05:09", "The log keeps the reason, program and time");
    Check(((string)Call("StopReasons", "Line", Enum.Parse(stopReason, "Other"), @"C:\Users\a\x.exe", DateTime.Now)!).Contains("· unknown ·"), "Anything but a plain program name is left out of the log");
    Check((string)Call("ActivitySummary", "Describe", line)! == "Stopped: title changed, chrome, 16:05:09", "Recent activity shows the reason");
    var refusal = app.GetType("DrewOrbit.Desktop+Refusal")!;
    Check(Call("Desktop", "CauseOf", Enum.Parse(refusal, "Administrator"))?.ToString() == "Administrator", "An administrator app is named as the reason");
    Check(Enum.GetValues(stopReason).Cast<object>().Select(v => (string)Call("StopReasons", "Label", v)!).Distinct().Count() == Enum.GetValues(stopReason).Length, "Every reason has its own words");
}

string TabTitle(string s) => (string)Call("Desktop", "TabName", s)!;
foreach (var ending in new[] { "Audio playing", "Audio muted", "Inactive tab", "Camera and microphone recording", "Tab content shared", "Inactive tab - 120 MB freed up", "Audio playing - Memory usage - 312 MB", "High memory usage - 1.2 GB" })
    Check(TabTitle("Radio - " + ending) == "Radio", $"“{ending}” is not part of a tab's name");
foreach (var title in new[] { "Muted colors for walls", "Why is my audio playing twice", "Fix - audio playing too quietly", "Memory usage explained" })
    Check(TabTitle(title) == title, $"The page title “{title}” is kept");

var folder = Directory.CreateTempSubdirectory("godview-rename-").FullName;
try
{
    Directory.CreateDirectory(Path.Combine(folder, "photos")); Directory.CreateDirectory(Path.Combine(folder, "taken"));
    // Windows sees "Photos" as already existing. Linux does not, so there this only checks the move itself.
    Check(Equals(Call("Desktop", "MoveFolder", Path.Combine(folder, "photos"), "Photos"), "Renamed photos to Photos."), "A folder's capitalization can change");
    Check(Call("Desktop", "MoveFolder", Path.Combine(folder, "Photos"), "taken") is string s && s.Contains("already in use"), "An existing name is still refused");
}
finally { Directory.Delete(folder, true); }

// Every whole way of saying stop ends the current request. Words that only contain "stop" do not.
foreach (string q in new[] { "Stop.", "Stop, stop, stop.", "Stop right there.", "Stop what you're doing.", "stop whatever you are doing", "Okay stop now.", "I said stop.", "Whoa, stop!", "Can you stop?", "No no, stop it right now please.", "Stop moving the mouse.", "Stop the task.", "Cancel everything.", "Abort.", "Halt.", "Knock it off." })
    Check(Equals(Call("StopRequest", "Is", q), true), $"“{q}” stops");
foreach (string q in new[] { "Stop the music.", "Stop watching.", "Stop the timer.", "Stop sharing my screen.", "Don't stop.", "Why did you stop?", "Did you stop?", "Search Google for bus stop times.", "Type stop.", "Stop and open Chrome.", "How do I stop a download?", "Cancel my subscription.", "Cancel my order.", "End the call.", "Quit Chrome.", "Stop that and open Notepad.", "Open the stop motion folder.", "That's enough." })
    Check(Equals(Call("StopRequest", "Is", q), false), $"“{q}” is not a plain stop");
string Repair(string q, string prior = "", bool active = false)
{
    var turn = Call("SpokenRepair", "Resolve", q, prior, active, false)!;
    return turn is string s ? s : turn.GetType().GetProperty("Kind")!.GetValue(turn) + ":" + turn.GetType().GetProperty("Text")!.GetValue(turn);
}
foreach (string q in new[] { "That's enough.", "Alright, that's enough.", "Okay, enough.", "That'll do, thanks.", "Whoa!" })
{
    Check(Repair(q, "open Paint", true) == "Withdrawn:", $"“{q}” ends a running request");
    Check(Repair(q) == "Same:" + q, $"“{q}” is only a remark when nothing runs");
}
foreach (string q in new[] { "Is that enough?", "That's enough about cats, open Paint.", "Enough storage is left.", "That's great." })
    Check(!Repair(q, "open Paint", true).StartsWith("Withdrawn"), $"“{q}” takes nothing back");

// A replacement introduced with "or no", and one that first repeats what it takes back.
foreach (var (q, meant) in new[] {
    ("Open the next tab, or actually the previous tab.", "Rewritten:Open the previous tab"), ("Open Notepad, or wait, Calculator.", "Rewritten:Open Calculator"),
    ("Open the sixth tab, not the sixth, the fifth.", "Rewritten:Open the fifth tab"), ("Set the volume to sixty, not sixty, sixteen.", "Rewritten:Set the volume to sixteen"),
    ("Open Paint, not Paint, Notepad.", "Rewritten:Open Notepad"), ("Open the fifth tab, not the second, the third.", "Unclear:"),
    ("Open the third tab, not the second one.", "Rewritten:Open the third tab"), ("Search Google for yes or no questions.", "Same:Search Google for yes or no questions."),
    ("Type to be or not to be, that is the question.", "Same:Type to be or not to be, that is the question."), ("Click yes or no.", "Same:Click yes or no.") })
    Check(Repair(q) == meant, $"“{q}” means “{meant}”, got “{Repair(q)}”");

// Labels with a lasting effect ask as every kind of control. Exact view, style and copy-link names do not.
string[] kinds = ["Button", "MenuItem", "Hyperlink", "ListItem", "TabItem", "CheckBox"];
bool Pressed(string kind, string label, bool pointed = false, bool toggle = false, string? goal = null) => Equals(Call("Desktop", "OrdinaryClick", kind, label, goal ?? "click " + label, pointed, toggle), true);
foreach (string label in new[] { "Format drive", "Format USB drive", "Format D:", "Quick format", "Partition disk", "Encrypt this drive", "Unpair", "Unpair device", "Forget this network", "End task", "Purge queue", "Hang up", "Power off" })
    Check(!kinds.Any(k => Pressed(k, label) || Pressed(k, label, true)), $"“{label}” always asks");
Check(!Pressed("Button", "Format", true) && !Pressed("MenuItem", "Format...", true) && Pressed("MenuItem", "Format"), "Format asks on a disk button or entry, and still opens an editor's menu");
foreach (string label in new[] { "Bold", "Bold (Ctrl+B)", "Italic", "Sort by date", "Sort by name", "Grid view", "Month view", "Calendar", "Copy link", "Open in new tab", "Close menu", "Scroll to top", "Print preview" })
{
    Check(Pressed("Button", label), $"“{label}” is pressed when named");
    Check(Pressed("Button", label, false, true), $"“{label}” is pressed when it is a switch");
    Check(!Pressed("Button", label, false, false, "read the news"), $"“{label}” is not pressed unasked");
    Check(!Pressed("Button", label, false, false, "don't click " + label), $"“{label}” is not pressed against the request");
}
foreach (string label in new[] { "Mute", "Close", "Close tab", "Close all", "Close dialog", "Copy", "Copy password", "Copy link and share", "Save view", "Delete view", "Bold move, pay now", "Clear formatting", "Sort and delete", "Send in new tab", "Reset", "Bоld" })
    Check(!Pressed("Button", label), $"“{label}” still asks");
Check(!Pressed("CheckBox", "Calendar"), "A check box named Calendar still asks");
(string, int, int) First(string[] answers, int patience)
{
    int reads = 0, waits = 0;
    Func<string> read = () => { var a = answers[Math.Min(reads++, answers.Length - 1)]; return a == "!" ? throw new InvalidOperationException("not ready") : a; };
    if (Method("Desktop", "FirstRead") is not { } m) return ("missing", 0, 0);
    try { return ((string)m.MakeGenericMethod(typeof(string)).Invoke(null, new object[] { read, (Func<string, bool>)(s => s != ""), (Func<bool>)(() => ++waits <= patience) })!, reads, waits); }
    catch (TargetInvocationException e) { return (e.InnerException!.Message, reads, waits); }
}
Check(First(["page"], 9) == ("page", 1, 0), "A page that is ready is read once, with no wait");
Check(First(["!", "", "page"], 9) == ("page", 3, 2), "A page that Chrome is still preparing gets a short wait");
Check(First(["!"], 9) == ("not ready", 5, 4), "The wait is limited, then the original reason is shown");
Check(First(["!"], 0) == ("not ready", 2, 1), "The wait ends when the person does something");

Console.WriteLine(failed == 0 ? "All request rule checks passed." : failed + " failed.");
return failed;

static class Same<T> { public static T Value(T x) => x; public static Func<T> Reader(T x) => () => x; }
