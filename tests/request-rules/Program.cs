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
object? AppPart(string name, params object?[] args) => Method("Desktop", name)?.Invoke(null, args);
object? Named(string name, params object?[] args) => Method("AppNames", name)?.Invoke(null, args);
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

foreach (var (typed, asked, now, want) in new[] { (1000L, 900L, 5000L, true), (1000L, 3000L, 5000L, false), (1000L, 900L, 130000L, false), (1000L, 0L, 5000L, false) })
    Check(Equals(Call("CarryOn", "Just", typed, asked, now), want), $"typed at {typed}, the request before at {asked}, now {now}: {(want ? "sends that field" : "is about something else")}");
foreach (var (said, want) in new[] { ("running shoes on this website", "running shoes"), ("running shoes in this shop", "running shoes"), ("apps in the store", "apps in the store"), ("on this page", "on this page") })
    Check(Equals(Call("CarryOn", "WithoutPage", said), want), $"“{said}” searches “{want}”");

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
// Spots seen only in the picture.
foreach (var (text, risky) in new[] { ("Library", false), ("Play", false), ("click play in Steam", false), ("Friends & Chat", false), ("", false), ("Settings", false),
    ("Delete", true), ("Buy now", true), ("Send", true), ("Pay $20", true), ("Card number", true), ("Uninstall", true), ("click delete", true), ("Password", true), ("Eliminar", true), ("Place order", true) })
    if (Call("Desktop", "Risky", text) is string missing) { Console.WriteLine("SKIP “" + text + "”: " + missing + " Run this on Windows."); }
    else Check(Equals(Call("Desktop", "Risky", text), risky), $"“{text}” is {(risky ? "never clicked" : "allowed after a yes")} from the picture");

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
    ("search my notes and fill in the form", true), ("look up the address, then fill it in", true), ("google the address, fill in the form", true),
    ("choose the fill tool", false), ("select the fill color button", false), ("select the fill tool and fill out the form", true) })
    Check(Equals(Call("DraftEvidence", "IsDraft", q), draft), $"“{q}” is {(draft ? "" : "not ")}form filling");

foreach (var (texts, buttons, fields, want) in new[] {
    (new[]{"You must select one or more files"}, new[]{"OK","Close"}, false, "A message came up: “You must select one or more files”"),
    (new[]{"You have no sources.","Start anyway?"}, new[]{"&Yes","&No"}, false, "A message came up: “You have no sources. Start anyway?” You can choose Yes or No."),
    (new[]{"Name"}, new[]{"OK","Cancel"}, true, ""), (new[]{"Your recovery key is AB12-CD34-EF56"}, new[]{"OK"}, false, "A message came up. Please read it on the screen."), (new[]{"Enter 482913 on your phone"}, new[]{"OK"}, false, "A message came up. Please read it on the screen."), (new[]{"Tip"}, new[]{"A","B","C","D","E"}, false, "") })
    Check(Equals(Call("AfterClick", "Line", "7-Zip", texts, buttons, fields), want), $"after a click: {(want == "" ? "a form or a full window is no message" : want)}");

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

// Real programs: names, menus, check boxes and fields.
foreach (var (said, own, same) in new[] { ("gimp", "GIMP 3.2.8", true), ("7-zip", "7-Zip File Manager", true), ("7 zip", "7-Zip File Manager", true), ("notepad plus plus", "Notepad++", true), ("notepad++", "Notepad++", true),
    ("notepad", "Notepad++", false), ("notepad++", "Notepad", false), ("portal", "Portal 2", false), ("libreoffice", "LibreOffice", true), ("libreoffice", "LibreOffice 26.8.4.1", true), ("obs studio", "OBS Studio (64bit)", true), ("teams", "Microsoft Teams", true), ("", "", false), ("gimp", null, false) })
    Check(Named("SameProgram", said, own) is bool b && b == same, $"“{said}” and “{own}”: {same}");
Check(Named("WithoutVersion", "File Manager") is "File Manager" && Named("WithoutVersion", "Half-Life 2") is "Half-Life 2" && Named("WithoutVersion", "GIMP 3.2.8") is "GIMP", "Only a version number is dropped");
foreach (var (text, name) in new[] { ("LibreOffice", "LibreOffice"), ("VLC media player", "VLC media player"), ("Notepad++", "Notepad++"), ("soffice.bin", ""), ("Setup", ""), ("", ""), ("This is a long sentence about a program", "") })
    Check(AppPart("PlainDescription", text) as string == name, $"The description “{text}” gives “{name}”");
Check(AppPart("OpensMenu", "MenuItem", "Playback", "click playback", true, false) is true && AppPart("OpensMenu", "MenuItem", "Delete", "click delete", true, false) is true, "Opening a closed menu needs no question");
Check(AppPart("OpensMenu", "MenuItem", "Media", "click the media menu", false, true) is true && AppPart("OpensMenu", "MenuItem", "Exit", "click exit", false, true) is false, "On the menu bar only a plain name opens");
Check(AppPart("OpensMenu", "MenuItem", "Media", "click media", false, false) is false && AppPart("OpensMenu", "Button", "Media", "click media", true, false) is false && AppPart("OpensMenu", "MenuItem", "Media", "don't click media", true, true) is false, "A command, a button or a refusal is not an opening menu");
foreach (string label in new[] { "Newsletter", "Match case", "Show hidden files", "Gift wrap" }) Check(AppPart("PlainTick", label, "click the " + label + " box") is true, $"“{label}” is ticked at once");
foreach (string label in new[] { "", "I agree to the terms", "Remember my password", "Allow remote access", "Real-time protection", "Donate 5 dollars", "Delete my files", "Select all", "I am over 18 years old", "Make my profile public", "Two-factor authentication", "Extended warranty", "Location", "Use VPN", "Send diagnostic data" }) Check(AppPart("PlainTick", label, "click it") is false, $"“{label}” keeps its question");
Check(AppPart("PlainTick", "Newsletter", "don't click newsletter") is false, "A refusal ticks nothing");
string Entry(string q) => Method("FieldEntry", "Read")!.Invoke(null, [q]) is { } e ? $"{e.GetType().GetProperty("Text")!.GetValue(e)}|{e.GetType().GetProperty("Field")!.GetValue(e)}" : "";
foreach (var (q, want) in new[] { ("type Alex in the name field", "Alex|name"), ("Type New York into the city box.", "New York|city"), ("put 12 in the quantity field", "12|quantity"), ("fill in the first name field with Alex", "Alex|first name"), ("type \"it\" in the title field", "it|title"),
    ("type hunter2 in the password field", ""), ("type 4111 in the card number field", ""), ("type 1234 in the security code box", ""), ("type hello in the text box", ""), ("type cats in the search box", ""), ("type it in the name field", ""), ("type my password in the name field", ""), ("type Alex in the name field and click send", ""), ("don't type Alex in the name field", ""), ("type hello world", "") })
    Check(Entry(q) == want, $"“{q}” gives “{Entry(q)}”, not “{want}”");
Check(AppPart("OnThisPage", "search this page for sugar") is true && AppPart("OnThisPage", "search for banana bread recipe") is false, "Only “this page” means the page itself");
{
    var act = app.GetType("DrewOrbit.Desktop+Activity", true)!; var own = app.GetType("DrewOrbit.Desktop+MenuInput", true)!;
    object At(uint t, int x) => Activator.CreateInstance(act, t, new System.Drawing.Point(x, 9), (IntPtr)5)!;
    bool Own(uint from, int x, object next) => (bool)own.GetMethod("Own", Any)!.Invoke(null, [from, new System.Drawing.Point(x, 9), next])!;
    void Record(object a, object b, bool held) => own.GetMethod("Record", Any)!.Invoke(null, [a, b, held]);
    Record(At(10, 4), At(20, 4), false);
    Check(Own(10, 4, At(20, 4)) && !Own(10, 4, At(21, 4)) && !Own(9, 4, At(20, 4)) && !Own(10, 4, At(20, 40)), "Only the menu's own keys count as GODVIEW's");
    Record(At(10, 4), At(20, 4), true); Check(!Own(10, 4, At(20, 4)), "A held key is the person's");
    Record(At(10, 4), At(20, 60), false); Check(!Own(10, 4, At(20, 60)), "A moved pointer is the person's");
}
// A request that is only the name of a visible control.
var press = app.GetType("DrewOrbit.NamedPress", true)!;
string[] rows = ["Button|Start Recording", "Button|Start Streaming", "Button|Studio Mode", "Button|Settings", "ListItem|Scene", "MenuItem|Playlist", "MenuItem|Media Alt+M", "Button|Eraser", "Button|Fill with color", "Button|Text", "Button|Loop", "Button|Yes", "Button|Add", "ListItem|Cats", "CheckBox|Match case", "Button|Insert Table", "TabItem|Extensions", "Button|Zoom In", "Button|Delete"];
string Press(string q, bool browser = false, string[]? on = null)
{
    if (press.GetMethod("Read", Any)!.Invoke(null, [q]) is not { } ask) return "";
    var seen = (on ?? rows).Select(r => (r.Split('|')[0], r.Split('|')[1])).ToArray();
    var hits = (int[])press.GetMethod("Find", Any)!.Invoke(null, [ask, seen, browser])!;
    return string.Join("+", hits.Select(i => seen[i].Item2)) + (hits.Length > 0 && press.GetProperty("On")!.GetValue(ask) is bool b ? b ? " on" : " off" : "");
}
foreach (var (q, want) in new[] { ("start recording", "Start Recording"), ("Please start recording.", "Start Recording"), ("can you start recording for me", "Start Recording"), ("turn on studio mode", "Studio Mode on"), ("turn studio mode off", "Studio Mode off"), ("disable studio mode", "Studio Mode off"),
    ("open the playlist", "Playlist"), ("show media", "Media Alt+M"), ("use the eraser", "Eraser"), ("grab the eraser tool", "Eraser"), ("use the fill tool", "Fill with color"), ("switch to the text tool", "Text"), ("loop this song", "Loop"), ("loop it", "Loop"), ("add", "Add"), ("match case", "Match case"),
    ("insert a table", "Insert Table"), ("go to extensions", "Extensions"), ("zoom in", "Zoom In"), ("go to scene", "Scene"),
    // Talk, questions, refusals, searches and longer jobs keep their own route.
    ("yes", ""), ("okay", ""), ("stop", ""), ("don't start recording", ""), ("how do I start recording", ""), ("start recording?", ""), ("did you start recording", ""), ("never start recording", ""), ("start recording and open chrome", ""), ("start recording my screen", ""), ("I love studio mode", ""),
    ("what is studio mode", ""), ("studio mode is nice", ""), ("cats", ""), ("open cats", ""), ("search for cats", ""), ("play cats", ""), ("add milk to my list", ""), ("turn it on", ""), ("turn on the lights", ""), ("start", ""), ("record", ""), ("text mom", ""), ("eraser history", ""), ("repeat that", ""), ("my settings", ""), ("open the password", ""), ("type start recording", "") })
    Check(Press(q) == want, $"“{q}” gives “{Press(q)}”, not “{want}”");
Check(Press("settings", true) == "" && Press("open the playlist", true) == "" && Press("turn on studio mode", true) == "Studio Mode on", "On a website only a switch is matched");
Check(Press("add", false, ["Button|Add", "Button|Add"]) == "Add+Add", "Two controls with the name are both seen, so it is asked");
bool Back(string kind, string label, string? goal = null, bool toggle = false, string process = "obs64", bool web = false) => Equals(press.GetMethod("Reversible", Any)!.Invoke(null, [kind, label, goal ?? "click " + label, toggle, process, web]), true);
foreach (string label in new[] { "Start Recording", "Stop Recording", "Pause Recording", "Add", "Add...", "Loop", "Eraser", "Paintbrush", "Fill with color" }) Check(Back("Button", label), $"“{label}” is pressed when it is the whole request");
Check(!Back("Button", "Add", null, false, "shop") && !Back("Button", "New", null, false, "crm") && Back("Button", "New...", null, false, "crm"), "“Add” and “New” are asked in an unknown program unless a window follows");
Check(Back("Button", "Studio Mode", null, true) && !Back("Button", "Studio Mode"), "A switch that shows its state is pressed, an unknown button is asked");
Check(Back("Button", "Text", "click text tool") && Back("Button", "Move", "choose the move tool") && !Back("Button", "Text") && !Back("Button", "Move"), "“Move” counts as a tool only when the word is there");
foreach (string label in new[] { "Start Streaming", "Stop Streaming", "Start Virtual Camera", "Go live", "Record", "Mute", "Delete", "Send", "Save", "Print", "Buy", "Add to cart", "Add and pay", "Close", "Yes", "Allow", "Extract", "Export", "Install", "Reset", "Start", "Stop", "Delete Recording", "Start Recording and share" })
    Check(!Back("Button", label), $"“{label}” is never pressed without a question");
foreach (string label in new[] { "Wi-Fi", "Bluetooth", "VPN", "Location", "Real-time protection", "Like", "Auto-save", "Start Streaming", "Allow remote control", "Camera" }) Check(!Back("Button", label, null, true), $"The switch “{label}” keeps its question");
foreach (string process in new[] { "ms-teams", "zoom", "discord", "slack", "webexmta" }) Check(!Back("Button", "Start Recording", null, false, process) && !Back("Button", "Add", null, false, process), $"In {process} other people are there");
Check(!Back("Button", "Start Recording", null, false, "chrome", true) && !Back("Button", "Add", null, false, "chrome", true), "A website is never trusted with this");
Check(!Back("Button", "Start Recording", "don't click start recording") && !Back("Button", "Start Recording", "click recording") && !Back("Button", "Add", "click add account") && !Back("ListItem", "Add"), "Only the whole name counts, and never a refusal");
bool Asks(string label) => Equals(press.GetMethod("Askable", Any)!.Invoke(null, ["Button", label]), true);
Check(new[] { "Print", "Start Streaming", "Mute", "Start Recording", "Start Virtual Camera", "Extract" }.All(Asks) && !new[] { "Delete", "Send", "Pay now", "Sign in", "Install", "Allow", "Submit" }.Any(Asks), "Unlisted names are asked. Paying, sending and deleting stay with the stricter route");
Check(Equals(Call("Desktop", "ClickComplete", "choose the eraser tool", "Click Button “Eraser” in Untitled - Paint"), true) && Equals(Call("Desktop", "ClickComplete", "choose the eraser tool", "Click Button “Pencil” in Untitled - Paint"), false), "The eraser tool is the button Eraser");
{
    var second = app.GetType("DrewOrbit.SecondCheck", true)!; var step = app.GetType("DrewOrbit.SecondCheck+Step", true)!;
    string Look(string q, string label) { var f = second.GetMethod("Examine", Any)!.Invoke(null, [q, Activator.CreateInstance(step, "click", label, "Button", "obs64", "OBS"), null, "", false])!; return f.GetType().GetProperty("Look")!.GetValue(f)!.ToString()!; }
    foreach (var (q, label) in new[] { ("start recording", "Start Recording"), ("stop recording", "Stop Recording"), ("turn on studio mode", "Studio Mode"), ("turn off studio mode", "Studio Mode"), ("loop this song", "Loop"), ("use the eraser tool", "Eraser"), ("add", "Add") })
        Check(Look(q, label) == "Fine", $"The second look agrees with “{q}”: {Look(q, label)}");
    Check(((string)second.GetMethod("Examine", Any)!.Invoke(null, ["click the format menu", Activator.CreateInstance(step, "click", "Format", "MenuItem", "soffice.bin", "Untitled"), null, "", false])!.ToString()!).Contains("Fine") && Look("format the drive", "Format") != "Fine", "The format menu opens, a disk is not formatted");
}
// One item in the list or tree of the program in front.
object? Listed(string q) => Method("ListItemRequest", "Read")!.Invoke(null, [q]);
string ListWords(string q) => Listed(q) is { } r ? string.Join("|", new[] { "Name", "Kind", "Expand", "Clear" }.Select(n => r.GetType().GetProperty(n)!.GetValue(r))) : "";
foreach (var (q, want) in new[] { ("open notes.txt", "notes.txt||False|True"), ("Please open the recipes folder.", "recipes|folder|False|True"), ("open pictures.zip", "pictures.zip||False|True"), ("open notes dot txt", "notes.txt||False|True"), ("open the file notes.txt", "notes.txt|file|False|True"),
    ("open the folder called salt and pepper", "salt and pepper|folder|False|True"), ("open recipes", "recipes||False|False"), ("double-click notes.txt", "notes.txt||False|True"), ("expand the src folder", "src|folder|True|True"), ("open the new folder", "|folder|False|True"), ("open new plan.docx", "new plan.docx||False|True"),
    // Apps, websites and Windows' own folders keep their route: these are never clear.
    ("open spotify", "spotify||False|False"), ("open amazon.com", "amazon.com||False|False"), ("open the downloads folder", "downloads|folder|False|False"), ("open my documents folder", "documents|folder|False|False"), ("open spotify.txt", "spotify.txt||False|True"),
    // No item is named.
    ("open this folder", ""), ("open this folder's properties", ""), ("open that file", ""), ("open it", ""), ("open a new file", ""), ("don't open notes.txt", ""), ("never open notes.txt", ""), ("how do I open notes.txt", ""), ("should I open notes.txt", ""), ("select notes.txt", ""), ("close notes.txt", ""), ("delete notes.txt", ""), (@"open C:\Windows\notes.txt", ""), ("open https://example.com/a.txt", ""), ("type notes.txt", "") })
    Check(ListWords(q) == want, $"“{q}” reads as “{ListWords(q)}”, not “{want}”");
string Picked(string q, params (string, bool?)[] items) => string.Join(",", (int[])Method("ListItemRequest", "Pick")!.Invoke(null, [Listed(q), items])!);
(string, bool?)[] trial = [("recipes", null), ("budget.csv", null), ("holiday.png", null), ("notes.txt", null), ("pictures.zip", null), ("song.wav", null)];
foreach (var (q, want) in new[] { ("open notes.txt", "3"), ("open the recipes folder", "0"), ("open pictures.zip", "4"), ("open notes", "3"), ("open the notes file", "3"), ("open the notes folder", ""), ("open note", ""), ("open notes.md", ""), ("open notes.txt and print it", ""), ("open notes.txt with paint", ""), ("open notes.txt tomorrow", ""), ("open the new folder", "") })
    Check(Picked(q, trial) == want, $"“{q}” picks “{Picked(q, trial)}”, not “{want}”");
Check(Picked("open pictures", ("pictures", null), ("pictures.zip", null)) == "0" && Picked("open the pictures file", ("pictures", null), ("pictures.zip", null)) == "1" && Picked("open the pictures folder", ("pictures", true), ("pictures.zip", false)) == "0", "The whole name, or the word file or folder, decides");
Check(Picked("open notes", ("notes.txt", null), ("notes.md", null)) == "0,1" && Picked("open notes.txt", ("notes.txt", null), ("notes.txt", null)) == "0,1", "Two matches are a question");
Check(Picked("open the recipes file", ("recipes", true)) == "" && Picked("open the recipes folder", ("recipes", false)) == "" && Picked("open the new folder", ("New folder", null)) == "0", "A folder is no file");
Check(Picked("open c#", ("C++", null)) == "" && Picked("open my notes", ("my-notes.txt", null)) == "0", "A said symbol counts, a missing one does not");
Check(Picked("open my notes", ("my-notes.txt", null), ("notes.pdf", null)) == "0,1" && Picked("open the plan.docx", ("The plan.docx", null)) == "0", "An article can belong to the name");
Check(AppPart2("MayBe", Listed("open notes.txt"), "notes") is true && AppPart2("MayBe", Listed("open notes.txt"), "notebook") is false && Picked("open notes.txt", ("notes.exe", false)) == "", "A hidden ending is looked up first");
object? AppPart2(string name, params object?[] a) => Call("ListItemRequest", name, a);
foreach (string file in new[] { "setup.exe", "setup .exe", "invoice..exe", "invoice.pdf.exe", "setup.exe. .", new string('a', 200) + ".exe", "patch.msu", "play.wsb", "query.iqy", "sheet.slk", "tool.vsix", "letter.docm", "budget.xlsm" }) Check(Equals(AppPart2("Runs", file), true), $"“{file}” is asked before it opens");
Check(AppPart2("Question", "invoice", false, true, "invoice" + new string(' ', 95) + ".exe") is string, "A program with a long name is asked, also when its ending is cut off on the screen");
foreach (string file in new[] { "notes.txt", "budget.xlsx", "exe", "my exe notes", "party letter.odt" }) Check(Equals(AppPart2("Runs", file), false), $"“{file}” opens at once");
foreach (string file in new[] { "setup.exe", "Setup.EXE", "run.bat", "clean.ps1", "app.msi", "Game.lnk", "photo.jpg.exe", "a.vbs", "disk.iso", "site.url", "key.reg", "setup.exe." })
    Check(AppPart2("Question", file, false, false, "") is string and not "", $"“{file}” asks first");
foreach (string file in new[] { "notes.txt", "pictures.zip", "song.wav", "exe", "report v1.2" }) Check(AppPart2("Question", file, null, false, "") is null, $"“{file}” opens at once");
Check(AppPart2("Question", "setup", null, true, "") is string && AppPart2("Question", "recipes", true, true, "") is null && AppPart2("Question", "tools.exe", true, true, "") is null, "An unknown kind in File Explorer asks, a folder never does");
Check(AppPart2("InDialog", "Open", false, false, "a.txt") is "" && AppPart2("InDialog", "Save", false, true, "recipes") is "", "An open dialog opens, and folders always do");
Check(AppPart2("InDialog", "&Save", false, false, "a.txt") is "no" && AppPart2("InDialog", "", false, false, "a.txt") is "no" && AppPart2("InDialog", "Select Folder", false, false, "a") is "no", "A save dialog never takes an existing file");
Check(AppPart2("InDialog", "Open", true, false, "a.txt") is string { Length: > 5 } && AppPart2("InDialog", "Attach", false, false, "a.txt") is string { Length: > 5 }, "A file for a website or a message asks first");
Check(AppPart2("Line", "notes.txt", "", "") is string none && !none.StartsWith("Opened") && AppPart2("Line", "notes.txt", "front", "notes - Notepad") is "Opened “notes.txt”." && AppPart2("Line", "a.xyz", "message", "Pick an app") is string note && !note.StartsWith("Opened"), "Only a visible change counts as opened");
// Things to insert are not words to type.
foreach (var (q, typed) in new[] { ("insert a table", ""), ("insert a picture", ""), ("Insert a page break here.", ""), ("insert a new row", ""), ("insert two columns", ""), ("insert a table with 3 rows and 4 columns", ""), ("insert \"a table\"", "a table"), ("insert hello world", "hello world"), ("type a table", "a table"), ("insert a table lamp costs ten dollars", "a table lamp costs ten dollars") })
    Check((Call("Desktop", "Dictated", q) as string ?? "") == typed, $"“{q}” types “{Call("Desktop", "Dictated", q)}”, not “{typed}”");
foreach (var (kind, title, takes) in new[] { ("Scintilla", "new 1 - Notepad++", true), ("SALFRAME", "Untitled 1 — LibreOffice Writer", true), ("SALFRAME", "Untitled 1 — LibreOffice Calc", false), ("KiTTY", "Prompt", false) })
    Check(Equals(Call("PictureProof", "EditorWindow", kind, title), takes), $"“{title}” takes typed text without a text box: {takes}");
// Menus of programs whose buttons have no names.
foreach (var (own, variable, windows, english) in new[] { ("", "", 1033, true), ("", "", 2057, true), ("", "", 1031, false), ("(language \"de\")", "", 1033, false), ("(theme \"x\")\n(language \"en_US\")\n", "", 1031, true), ("(language \"\")", "", 3082, false),
    ("", "de_DE.UTF-8", 1033, false), ("", "en_GB.UTF-8", 1031, true), ("", "C", 1031, true), ("# (language \"de\")", "", 1033, true), ("(language \"enm\")", "", 1033, false) })
    Check(Equals(Call("MenuWalk", "GimpEnglish", new[] { own }, new[] { variable }, windows), english), $"GIMP with “{own}”, “{variable}” and Windows {windows} is English: {english}");
Check(Equals(Call("MenuWalk", "GimpEnglish", new[] { "(language \"en\")", "(language \"fr\")" }, new[] { "" }, 1033), false), "Two GIMP settings that differ are no proof");
foreach (var (name, label) in new[] { ("Media Alt+M", "media"), ("Pause", "pause"), ("Play", "play"), ("Playlist Ctrl+L", "playlist"), ("Fullscreen Interface F11", "fullscreen interface"), ("&Stop", "stop"), ("Next N", "next"), ("Open File... Ctrl+O", "open file") })
    Check(Call("MenuWalk", "Label", name) is string got && got == label, $"The entry “{name}” is called “{Call("MenuWalk", "Label", name)}”, not “{label}”");
// Everyday commands in programs without a route of their own.
string Wants(string q) => Method("ProgramCommand", "Read")!.Invoke(null, [q]) is { } c ? $"{c.GetType().GetProperty("Act")!.GetValue(c)}:{c.GetType().GetProperty("Text")!.GetValue(c)}".TrimEnd(':') : "";
foreach (var (q, want) in new[] { ("zoom in", "ZoomIn"), ("Zoom out a little please", "ZoomOut"), ("reset the zoom", "ZoomReset"), ("make the text bigger", "TextBigger"), ("make the text a bit smaller", "TextSmaller"),
    ("find milk", "Find:milk"), ("find the word milk", "Find:milk"), ("Find the phrase New York in this document.", "Find:New York"), ("search this document for butter and eggs", "Find:butter and eggs"),
    ("make a new tab", "NewTab"), ("open another tab", "NewTab"), ("make a new file", "NewFile"), ("create a blank document", "NewFile"), ("new picture", "NewPicture"),
    ("select all and copy it", "CopyAll"), ("save this as party letter", "SaveAs:party letter"), ("Save it as My Drawing", "SaveAs:My Drawing"), ("save it as soon as you can", ""), ("save this as quickly as possible", ""), ("save it as usual", ""), ("save it as quick notes", "SaveAs:quick notes"), ("save it as early draft", "SaveAs:early draft"), ("save it as \"soon\"", "SaveAs:soon"), ("save the document as \"pdf\"", "SaveAs:pdf"),
    ("save this as a PDF", "ExportPdf"), ("export it as a PDF", "ExportPdf"), ("export it", "Export"), ("make this bold", "Bold"), ("italicize the text", "Italic"), ("underline that", "Underline"), ("center it", "Center"), ("align the text to the right", "AlignRight"),
    ("print this", "Print"), ("print it", "Print"), ("close this tab", "CloseTab"), ("turn on word wrap", "WrapOn"), ("turn word wrap off", "WrapOff"),
    ("pause", "Pause"), ("pause the video", "Pause"), ("play", "Play"), ("resume", "Play"), ("stop the music", "StopPlaying"), ("next song", "NextItem"), ("previous track", "PreviousItem"), ("go full screen", "FullScreen"), ("make it fullscreen", "FullScreen"), ("exit full screen", "LeaveFullScreen"),
    ("open the playlist", "Playlist"), ("loop this song", "Repeat"), ("make it black and white", "BlackAndWhite"), ("flip the picture", "FlipAcross"), ("flip it upside down", "FlipDown"), ("choose the eraser tool", "Tool:eraser"), ("pick the paintbrush", "Tool:paintbrush"), ("use the fill tool", "Tool:bucket fill"),
    ("go up one folder", "UpFolder"), ("sort by size", "SortBy:size"), ("extract this", "Extract"), ("sort by price", ""), ("open the file menu", "Menu:file"), ("click the image menu", "Menu:image"), ("stop", ""), ("play some jazz", ""), ("play the song file", ""), ("don't pause", ""), ("how do I go full screen", ""), ("open the media menu", ""), ("pause for ten seconds", "") })
    Check(Wants(q) == want, $"“{q}” gives “{Wants(q)}”, not “{want}”");
foreach (string q in new[] { "don't zoom in", "how do I zoom in", "how do I make this bold?", "should I print this?", "never save this as party letter", "make it bigger", "make it bold and send it", "find my downloads", "find me a restaurant", "find a recipe for pancakes", "find notes.txt",
    "find the budget file", "find out who won", "find the settings", "find it", "find milk and replace it with bread", "find cheap flights online", "search for pancakes", "open a new window", "make a new folder", "make a new file called holiday", "save this", "save it", "save this as a template",
    "save this as a word document", "save this as a/b", "save this as letter and close it", "save this as con", "print 5 copies", "print this on the kitchen printer", "undo that", "select all", "copy it", "close this window", "close the settings tab", "center the window", "export my contacts", "print this and close it" })
    Check(Wants(q) == "", $"“{q}” is left to its own route, not “{Wants(q)}”");
var acts = app.GetType("DrewOrbit.ProgramAct", true)!;
object Act(string name) => Enum.Parse(acts, name);
string Keys(string process, string act, string title = "", bool tabs = false) => Method("ProgramCommand", "Known")!.Invoke(null, [process, title, Act(act), tabs]) is { } k ? (string)k.GetType().GetProperty("Name")!.GetValue(k)! : "";
const string Writer = "Untitled 1 — LibreOffice Writer", Calc = "Untitled 1 — LibreOffice Calc";
foreach (var (process, act, title, keys) in new[] { ("notepad", "ZoomIn", "", "Ctrl+Plus"), ("notepad", "Find", "", "Ctrl+F"), ("notepad", "NewTab", "", ""), ("notepad", "Bold", "", ""), ("notepad", "SaveAs", "", "Ctrl+Shift+S"),
    ("notepad++", "Bold", "", ""), ("notepad++", "SaveAs", "", "Ctrl+Alt+S"), ("notepad++", "ZoomIn", "", "Ctrl+Num +"), ("notepad++", "CloseTab", "", "Ctrl+W"), ("mspaint", "ZoomIn", "", "Ctrl+Page Up"), ("mspaint", "Find", "", ""), ("mspaint", "Center", "", ""), ("mspaint", "CloseTab", "", ""),
    ("soffice.bin", "Bold", Writer, "Ctrl+B"), ("soffice.bin", "Center", Writer, "Ctrl+E"), ("soffice.bin", "TextBigger", Writer, "Ctrl+]"), ("soffice.bin", "TextBigger", Calc, ""), ("soffice.bin", "ZoomIn", Calc, ""), ("soffice.bin", "CloseTab", Writer, ""), ("soffice.bin", "Bold", "Welcome to LibreOffice!", ""),
    ("gimp-3", "ZoomIn", "", ""), ("gimp-3", "Export", "", "Ctrl+Shift+E"), ("gimp-3", "Print", "", ""), ("vlc", "Find", "", ""), ("vlc", "Print", "", ""), ("vlc", "NewFile", "", ""), ("obs64", "Find", "", ""), ("obs64", "Center", "", ""), ("7zfm", "NewFile", "", ""), ("7zfm", "Find", "", ""), ("unknown", "Find", "", ""), ("unknown", "Print", "", "") })
    Check(Keys(process, act, title) == keys, $"{act} in {process} {title} is “{Keys(process, act, title)}”, not “{keys}”");
Check(Keys("notepad", "NewTab", "", true) == "Ctrl+N", "Notepad with tabs opens one");
string Printed(string text) => Method("Chord", "Read")!.Invoke(null, [text]) is { } k ? $"{k.GetType().GetProperty("Key")!.GetValue(k)} {k.GetType().GetProperty("Ctrl")!.GetValue(k)} {k.GetType().GetProperty("Shift")!.GetValue(k)} {k.GetType().GetProperty("Alt")!.GetValue(k)}" : "";
foreach (var (text, want) in new[] { ("Ctrl+N", "78 True False False"), ("Ctrl+Shift+S", "83 True True False"), ("Ctrl+Alt+S", "83 True False True"), ("Ctrl+Plus", "187 True False False"), ("Ctrl++", "187 True False False"), ("Ctrl+Num +", "107 True False False"), ("F12", "123 False False False"), ("Ctrl+PgUp", "33 True False False"),
    ("N", ""), ("Shift+S", ""), ("Alt+F4", ""), ("Alt+Enter", ""), ("Enter", ""), ("Del", ""), ("Shift+[Grey +]", ""), ("Strg+N", ""), ("", "") })
    Check(Printed(text) == want, $"The printed shortcut “{text}” is “{Printed(text)}”, not “{want}”");
bool Fits(string act, string label) => (bool)Method("ProgramCommand", "EntryFits")!.Invoke(null, [Act(act), label, ""])!;
foreach (var (act, label, fits) in new[] { ("SaveAs", "Save &As...\tCtrl+Shift+S", true), ("Print", "&Print...\tCtrl+P", true), ("Print", "Print", false), ("Print", "Print Setup...", false), ("Print", "Print Now!", false), ("Find", "&Find...\tCtrl+F", true), ("Find", "Find Next\tF3", false), ("Find", "Find in Files...", false),
    ("NewFile", "&New\tCtrl+N", true), ("NewFile", "New Window\tCtrl+Shift+N", false), ("ZoomIn", "Zoom &In (Ctrl+Mouse Wheel Up)\tCtrl+Num +", true), ("ZoomIn", "Zoom Out", false), ("WrapOn", "&Word Wrap", true), ("CloseTab", "Close All", false) })
    Check(Fits(act, label) == fits, $"The menu entry “{label}” for {act}: {fits}");
bool Free(string name, params string[] files) => !(bool)Method("ProgramCommand", "Taken")!.Invoke(null, [files, name])!;
Check(Free("party letter", "party.odt", "party letter 2.odt") && !Free("party letter", "Party Letter.odt") && !Free("party letter", "party letter") && !Free("list.txt", "LIST.TXT") && !Free("list.txt", "list"), "A name that is there with any ending is taken");
Check(Method("ProgramCommand", "Percent")!.Invoke(null, [new[] { "Ln 1", " 100%", "CPU: 8.2%" }]) is 100 && Method("ProgramCommand", "Percent")!.Invoke(null, [new[] { "50%", "100%" }]) is null, "Only a single zoom level is trusted");
string? Differs(string process, string q) { var key = Method("KeyRequest", "Read")!.Invoke(null, [q])!; key = key.GetType().GetField("Item1")!.GetValue(key)!; return (string?)Method("ProgramCommand", "OtherMeaning")!.Invoke(null, [process, key, q]); }
Check(Differs("7zfm", "undo that") != null && Differs("obs64", "save it") != null && Differs("obs64", "undo that") == null && Differs("notepad", "save it") == null && Differs("7zfm", "press ctrl z") == null, "Undo and save are not pressed where the key does something else");
foreach (string name in new[] { "chrome", "firefox", "explorer", "excel", "applicationframehost" }) Check(Method("ProgramCommand", "OwnRoute")!.Invoke(null, [name]) is true, $"{name} keeps its own route");
// Browser shortcuts, a program's own search field, and scrolling without a scroll pattern.
string Browse(string q) => Method("BrowserCommand", "Read")!.Invoke(null, [q]) is { } e ? $"{e.GetType().GetProperty("Kind")!.GetValue(e)}|{e.GetType().GetProperty("Browser")!.GetValue(e)}" : "";
foreach (var (q, want) in new[] { ("open a private window", "private|"), ("Open a new incognito tab, please.", "private|"), ("can you open an InPrivate window", "private|"), ("go incognito", "private|"), ("open a private window in Firefox", "private|firefox"), ("open an incognito chrome window", "private|chrome"),
    ("open an edge inprivate window", "private|msedge"), ("bookmark this page", "bookmark|"), ("add this page to my favorites", "bookmark|"), ("bookmark it", "bookmark|"), ("print this page", "print|"), ("print it", "print|"),
    ("don't open a private window", ""), ("never print this page", ""), ("how do I open a private window", ""), ("what is a private window?", ""), ("is this a private window?", ""), ("open youtube in a private window", ""), ("open a new window", ""), ("open a new tab", ""), ("close the private window", ""), ("open private messages", ""),
    ("add this to my favorites", ""), ("favorite this", ""), ("open my bookmarks", ""), ("remove this bookmark", ""), ("print two copies of this page", ""), ("print this page and close it", ""), ("print hello", ""), ("open the print queue", ""), ("should I bookmark this page?", "") })
    Check(Browse(q) == want, $"“{q}” gives “{Browse(q)}”, not “{want}”");
object? Browser(string name, params object?[] args) => Method("BrowserCommand", name)!.Invoke(null, args);
Check(Browser("Shortcut", "private", "firefox")?.ToString() == "(P, True)" && new[] { "chrome", "msedge", "brave" }.All(b => Browser("Shortcut", "private", b)?.ToString() == "(N, True)"), "Firefox has its own private window shortcut");
Check(new[] { "chrome", "msedge", "brave", "firefox" }.All(b => Browser("Shortcut", "bookmark", b)?.ToString() == "(D, False)" && Browser("Shortcut", "print", b)?.ToString() == "(P, False)") && Browser("Shortcut", "private", "notepad") is null && Browser("Shortcut", "print", "iexplore") is null, "Only known browsers get a shortcut");
Check(Browser("Sign", "bookmark", "Favorite added") is "added" && Browser("Sign", "bookmark", "Bookmark added") is "added" && Browser("Sign", "bookmark", "Edit bookmark") is "open" && Browser("Sign", "bookmark", "Bookmark this page (Ctrl+D)") is "" && Browser("Sign", "bookmark", "Kitchen notes") is "" && Browser("Sign", "print", "Print") is "open" && Browser("Sign", "print", "Print queue") is "", "Only the browser's own box counts as a sign");
Check(Browser("Reply", "private", "Firefox", "private") is "Opened a private window in Firefox." && Browser("Reply", "private", "Chrome", "new") is string maybe && maybe.Contains("couldn’t confirm") && Browser("Reply", "print", "Edge", "open") is string printing && printing.Contains("printed nothing"), "Each reply says what was seen");
Check(AppPart("WindowGoal", "reopen the tab I closed")?.ToString()?.Contains("reopen") == true, "Reopening a tab keeps its own route");
string InProgram(string q) => Method("ProgramSearch", "Read")!.Invoke(null, [q]) is { } e ? $"{e.GetType().GetProperty("Text")!.GetValue(e)}|{e.GetType().GetProperty("Place")!.GetValue(e)}" : "";
foreach (var (q, want) in new[] { ("search for mouse", "mouse|plain"), ("Search for mouse in settings.", "mouse|settings"), ("search settings for night light", "night light|settings"), ("search here for invoices", "invoices|here"), ("find Alex in this app", "Alex|here"), ("search for report in here please", "report|here"), ("search this program for tabs", "tabs|here"),
    ("find mouse", ""), ("search the web for mouse", ""), ("search for mouse on google", ""), ("search google for mouse", ""), ("search for cats on youtube", ""), ("search for it", ""), ("search for mouse and open it", ""), ("search for the invoice in my downloads", ""), ("search this page for sugar", ""), ("don't search for mouse", ""), ("how do I search for mouse here", ""),
    ("should I search for mouse in settings?", ""), ("search for sugar on this page", "") })
    Check(InProgram(q) == want, $"“{q}” gives “{InProgram(q)}”, not “{want}”");
bool Means(string q, bool settings, string title) => (bool)app.GetType("DrewOrbit.ProgramSearch", true)!.GetMethod("Means", Any | BindingFlags.Instance)!.Invoke(Method("ProgramSearch", "Read")!.Invoke(null, [q]), [settings, title])!;
Check(Means("search for mouse", true, "Settings") && !Means("search for mouse", false, "Inbox - Mail") && Means("search for mouse here", false, "Inbox - Mail") && !Means("search for mouse in settings", false, "Inbox - Mail") && Means("search for mouse in settings", false, "Settings - Editor"), "A plain search stays on the web outside Settings");
bool Box(string name, string help = "", string id = "") => (bool)Method("ProgramSearch", "Field")!.Invoke(null, [name, help, id])!;
Check(Box("Search box, Find a setting") && Box("Search") && Box("Search Mail") && Box("", "", "SearchBox") && !Box("Research notes") && !Box("Address and search bar") && !Box("Find and replace") && !Box("Name", "", "searchField") && !Box("Search password"), "Only a search field is one");
Check(Named2("SettingsField", "Search box, Find a setting") && !Named2("SettingsField", "Search") && Named2("BackButton", "Back") && Named2("BackButton", "Back (Alt + Left Arrow)") && !Named2("BackButton", "Backup") && !Named2("BackButton", "Back up now") && !Named2("BackButton", "Feedback"), "Settings' own field and a real Back button");
bool Named2(string rule, string name) => (bool)Method("ProgramSearch", rule)!.Invoke(null, [name])!;
Check(Named2("Back", "go back") && Named2("Back", "Go back, please") && !Named2("Back", "don't go back") && !Named2("Back", "go back to the start") && !Named2("Back", "how do I go back") && !Named2("Back", "back up my files"), "Only going back");
string Way(string process, string kind, bool horizontal, bool value, bool pointer, string focus) => AppPart("PlainScrollWay", process, kind, horizontal, value, pointer, focus)!.ToString()!;
Check(Way("firefox", "MozillaWindowClass", false, false, true, "Edit") == "Pointer" && Way("firefox", "MozillaWindowClass", false, false, false, "Hyperlink") == "Key" && Way("firefox", "MozillaWindowClass", false, false, false, "Edit") == "Taken" && Way("firefox", "MozillaWindowClass", false, false, false, "") == "Taken" && Way("firefox", "MozillaWindowClass", true, false, false, "Page") == "None", "Firefox scrolls by a real wheel turn or a page key");
Check(Way("notepad++", "Notepad++", false, false, false, "") == "Message" && Way("obs64", "Qt", false, true, false, "") == "None" && Way("vlc", "Qt", false, false, true, "Page") == "None" && Way("chrome", "Chrome_WidgetWin_1", false, false, true, "Page") == "None", "A wheel never changes a value or a volume");
foreach (string kind in new[] { "Edit", "ComboBox", "List", "ListItem", "Slider", "RadioButton", "MenuItem", "Document", "TreeItem" }) Check(AppPart("PageKeysScroll", kind) is false, $"Page Down isn't sent to a {kind}");
bool? Moved(double[] a, double[] b, bool up) => (bool?)AppPart("PlainMoved", a, b, up);
Check(Moved([100, 300], [100, 40], false) == true && Moved([100], [360], true) == true && Moved([100, 300], [100, 300.5], false) == false && Moved([100], [360], false) == null && Moved([], [], false) == null && Moved([100, 5], [double.NaN, 5], false) == null, "Only real movement counts as scrolled");
Check(AppPart("PlainScrolled", true, "down") is "Scrolled down." && AppPart("PlainScrolled", null, "down") is string unseen && unseen.Contains("can’t see"), "An unseen scroll is not called done");
foreach (var (q, want) in new[] { ("which version of windows do I have", true), ("What version of Windows is this?", true), ("what's my windows version?", true), ("tell me which windows version I have", true), ("what windows do I have open", false), ("which version of windows should I buy", false), ("update my windows version", false), ("which version of chrome do I have", false) })
    Check(Method("WindowsVersion", "Asked")!.Invoke(null, [q]) is bool asked && asked == want, $"“{q}”: {want}");
object? Version(params object?[] args) => Method("WindowsVersion", "Say")!.Invoke(null, args);
Check(Version("Windows 10 Pro", "24H2", "26100", "2454") is "You have Windows 11 Pro, version 24H2 (build 26100.2454)." && Version("Windows 10 Home", "22H2", "19045", "") is "You have Windows 10 Home, version 22H2 (build 19045)." && Version("Windows Server 2025 Datacenter", "24H2", "26100", "1") is string server && server.Contains("Server 2025") && Version("", "", "", "") is null, "The Windows version comes from this PC");
Check(Method("WindowsSettings", "TextSize")!.Invoke(null, ["make the text bigger"]) is true && Method("WindowsSettings", "TextSize")!.Invoke(null, ["don't make the text bigger"]) is false && Method("WindowsSettings", "TextSize")!.Invoke(null, ["make it bigger"]) is false && Method("WindowsSettings", "Parse")!.Invoke(null, ["open text size settings", false, null])?.ToString()?.Contains("easeofaccess-display") == true, "Text size has a page of its own");
string InCode(string q) => Method("CodeEditor", "Read")!.Invoke(null, [q]) is { } c ? $"{c.GetType().GetProperty("Act")!.GetValue(c)}:{c.GetType().GetProperty("Name")!.GetValue(c)}" : "";
foreach (var (q, want) in new[] { ("open the search panel", "Panel:Search"), ("go to extensions", "Panel:Extensions"), ("show the explorer panel", "Panel:Explorer"), ("open source control", "Panel:Source Control"), ("click the file menu", "Menu:File"), ("open notes.txt", "File:notes.txt"), ("zoom in", "Zoom:zoom in"),
    ("open the terminal", "Terminal:"), ("open a new terminal", "Terminal:"), ("click the terminal menu", "Terminal:"), ("open explorer", ""), ("type hello world", ""), ("run the build", ""), ("make a new file", "NewFile:"), ("open github.com", ""), ("open bbc.co.uk", ""), ("open claude.ai", ""), ("go to version 2.0", ""), ("open main.py", "File:main.py"), ("open readme.md", "File:readme.md"), ("open build.sh", "File:build.sh"), ("click run", ""), ("don't open the search panel", ""), ("delete notes.txt", ""), ("press enter", ""), ("open notes.txt and type hello", "") })
    Check(InCode(q) == want, $"In VS Code “{q}” is {(want == "" ? "no command of its own" : want)}, got {InCode(q)}");
Check(Method("CodeEditor", "PanelNamed")!.Invoke(null, ["Explorer (Ctrl+Shift+E) - 1 unsaved file", "Explorer"]) is true && Method("CodeEditor", "PanelNamed")!.Invoke(null, ["Search Editor", "Search"]) is false && Method("CodeEditor", "FileNamed")!.Invoke(null, ["notes.txt, Modified", "notes.txt"]) is true && Method("CodeEditor", "FileNamed")!.Invoke(null, ["my notes.txt", "notes.txt"]) is false, "VS Code panels and files go by their whole name");
bool Dots(string label) => Method("ProgramCommand", "EntryFits")!.Invoke(null, [Act("Entry"), label, "size"]) is true;
Check(Dots("&Resize Image...\tCtrl+R") && !Dots("Resize Image"), "a picture is only resized through an entry that opens a window first");
string Counted(string name) => (string)Method("Desktop", "CountIn")!.Invoke(null, [name])!;
foreach (var (name, want) in new[] { ("6 words, 41 characters", "6"), ("Word Count: 6", "6"), ("1,204 words", "1,204"), ("500 words about my summer", ""), ("12 words, 60 characters selected", ""), ("6 words left", "") })
    Check(Counted(name) == want, $"“{name}” counts “{want}”, got “{Counted(name)}”");
// A command in the person's own words is one entry of the program, or it is nothing.
bool Idea(string said, string shown) => Method("EntryWords", "Same")!.Invoke(null, [said, shown]) is true;
foreach (var (said, shown) in new[] { ("turn the photo upside down", "Rotate 180º"), ("rotate it to the left", "Rotate left 90º"), ("rotate the picture clockwise", "Rotate 90° clockwise"), ("mirror this image", "Flip horizontal"), ("flip it upside down", "Flip Vertically"), ("give me the rubber", "Eraser"),
    ("comment that line out", "Toggle Single Line Comment"), ("clone this line", "Duplicate Current Line"), ("count the words", "&Word Count..."), ("number the pages", "&Page Number..."), ("double space the text", "Line Spacing: 2"), ("play this a bit faster", "&Faster"), ("take a picture of this frame", "Take &Snapshot"),
    ("keep the video on top", "Always on &top"), ("unpack this", "Extract"), ("save this under another name", "Save &As...\tCtrl+Shift+S"), ("make it black and white", "Desaturate"), ("show two panels", "2 Panels"), ("remove the empty lines", "Remove Empty Lines") })
    Check(Idea(said, shown), $"“{said}” is the entry “{shown}”");
foreach (var (said, shown) in new[] { ("rotate it to the left", "Rotate right 90º"), ("mirror this image", "Flip vertical"), ("open photos", "Open"), ("delete the folder", "Delete"), ("save it", "Save As..."), ("put in a table", "&Text to Table..."), ("show the settings", "Show Settings Folder"), ("make a new layer", "New"), ("make a new window", "New tab"),
    ("show my bookmarks bar", "bookmark"), ("close this tab", "Close window"), ("make the text bigger", "Zoom in"), ("play it faster", "Slower"), ("duplicate this layer", "Duplicate Current Line"), ("make it see through", "Through"), ("move it again", "Move Up"), ("open folder options", "Options..."), ("open maps", "&Document Map"), ("go to the next one", "Next Tab") })
    Check(!Idea(said, shown), $"“{said}” isn't the entry “{shown}”");
string InBrowser(string said, string process) => Method("EntryRequest", "InBrowser")!.Invoke(null, [said, process]) is { } k ? (string)k.GetType().GetProperty("Name")!.GetValue(k)! : "";
foreach (var (said, process, want) in new[] { ("show me my history", "msedge", "Ctrl+H"), ("bring up my downloads", "chrome", "Ctrl+J"), ("mute this tab", "firefox", ""), ("show me my extensions", "firefox", ""), ("mute this tab", "chrome", ""), ("clone this tab", "msedge", "Ctrl+Shift+K"), ("show the source of this page", "msedge", "Ctrl+U"), ("clear my history", "msedge", ""), ("close this tab", "msedge", ""),
    ("show my bookmarks", "chrome", "Ctrl+Shift+O"), ("show my bookmarks bar", "chrome", ""), ("open the history channel website", "chrome", ""), ("mute this video", "msedge", "") })
    Check(InBrowser(said, process) == want, $"“{said}” in {process} is “{want}”, got “{InBrowser(said, process)}”");
// The model on this PC picks from the program's own menus. These are the rules around it; what a real model picks is measured elsewhere.
object? PickCall(string name, params object?[] a) => Method("EntryPick", name)!.Invoke(null, a);
foreach (var q in new[] { "which version of 7-zip do I have", "work out the SHA-256 for budget.csv", "let me see the stats", "how many words is this", "could you give me two folders side by side", "the ruler can go", "I'm sick of these colors", "the letters are too small", "this should be sideways", "I need the little copyright sign", "stick a photo from my computer in here", "which keys do what in this thing", "how big is this picture" })
    Check((bool)PickCall("Possible", q)!, $"“{q}” may be a menu entry");
foreach (var q in new[] { "type hello there", "click the blue button", "how do I crop this", "open the file and then print it", "don't crop it", "send this to anna", "search for pancakes", "copy it to spotify", "stop", "go to https://example.com", "hide the orb", "scroll to the top", "I told her about my bad day", "the dog is hungry", "my doctor said I have diabetes", "okay thank you", "wait a second", "what is the capital of france", "turn off the lights", "shut down the computer", "what's the weather like tomorrow", "is it going to rain", "tell me a good joke", "she said it looks great", "book me a table for two", "turn on the bluetooth", "yes please do", "never mind that" })
    Check(!(bool)PickCall("Possible", q)!, $"“{q}” never asks the model for a menu entry");
foreach (var n in new[] { "Lock Preview", "SHA-256", "2 Panels", "Split file...", "Auto-Configuration Wizard", "Flip Vertically", "Save As", "Find and Replace", "Move to Top" })
    Check((bool)PickCall("Guessable", n)!, $"“{n}” may be guessed");
foreach (var n in new[] { "Delete", "Clear Recent Files", "Exit", "Start Streaming", "Start Recording", "Remove Column", "Close All", "Send as E-mail", "Reset UI", "Check for Updates", "", "Wipe Free Space...", "Abandon", "Factory Defaults", "Broadcast", "Reload from Disk", "Trust This Publisher", "Sync Now" })
    Check(!(bool)PickCall("Guessable", n)!, $"“{n}” is never guessed");
foreach (var (n, want) in new[] { ("&Split file...", true), ("Flip Vertically", true), ("Zoom In", true), ("Lock Preview", false), ("Move to Top", false), ("Merge Cells", false), ("Merge Cells", false), ("New Folder", false), ("Protect Document", false) })
    Check((bool)PickCall("Harmless", n)! == want, $"“{n}” is {(want ? "done at once" : "asked first")}");
foreach (var (q, n, want) in new[] { ("make the picture black and white", "Grayscale", true), ("mirror it for me", "Flip Horizontally", true), ("play all the songs in a folder", "Fullscreen Interface", false), ("make it super simple", "Always on top", false), ("give it that old look", "Sepia...", true), ("lock the preview", "Lock Preview", false) })
    Check((bool)PickCall("AtOnce", q, n, "")! == want, $"“{q}” with “{n}” is {(want ? "done at once" : "asked first")}");
foreach (var (q, n, exe, want) in new[] { ("mirror it", "Flip Horizontal", "obs64", false), ("mirror it", "Flip Horizontal", "gimp-3", true), ("put it in the middle", "Center to screen", "obs64", false), ("make it fill the screen", "Fullscreen Interface", "obs64", true), ("show me the filters", "Filters...", "obs64", true), ("delete everything I wrote", "Select All", "notepad", false), ("mark all of it", "Select All", "notepad", true), ("keep my bookmarks", "Protect Bookmarks", "soffice.bin", false) })
    Check((bool)PickCall("AtOnce", q, n, exe)! == want, $"“{q}” with “{n}” in {exe} is {(want ? "done at once" : "asked first")}");
foreach (var (q, n, want) in new[] { ("I don't need the ruler any more", "Rulers", (bool?)false), ("the status bar can go", "Status Bar", false), ("show me the ruler", "Rulers", true), ("bring back the toolbar", "Toolbar", true), ("bigger please", "Zoom In", null), ("hide the ruler", "Hide Ruler", null) })
    Check((bool?)PickCall("On", q, n) == want, $"“{q}” with “{n}” wants {want}");
foreach (var (q, want) in new[] { ("which version of 7-zip do I have", true), ("how many characters are in this file", true), ("where do I change how this program works", true), ("what kind of file is this song, show me the details", true), ("which folders was I in before", true), ("what does this say", false), ("where is the blue car in the picture", false), ("which button is red", false), ("what is on my screen", false), ("how many people are in this photo", false) })
    Check((bool)PickCall("MenuQuestion", q)! == want, $"“{q}” is {(want ? "looked for in the menus first" : "answered from the screen")}");
foreach (var q in new[] { "my cat walks on the keyboard, make it so nothing can be changed", "people talk before their lips move, can I line those up", "where do I choose how sharp my recordings are" })
    Check((bool)PickCall("Possible", q)!, $"“{q}” may be a menu entry");
Check(!(bool)PickCall("Possible", "I told her about my bad day, she was nice")!, "two halves of talk are still talk");
Check((bool)PickCall("Possible", "hang on, I missed that, go back a few seconds")!, "a wish after a pause word");
Check((string)PickCall("Name", "&Find...\tCtrl+F")! == "Find" && (string)PickCall("Name", "Auto-Configuration Wizard")! == "Auto-Configuration Wizard", "a menu name without its keys");
var many = Enumerable.Range(0, 200).Select(i => new[] { i < 100 ? "Edit" : i < 130 ? "View" : "Tools", "Entry " + i }).ToArray();
var parts = ((System.Collections.IEnumerable)PickCall("Parts", (object)many)!).Cast<System.Collections.IEnumerable>().Select(p => p.Cast<string[]>().Count()).ToArray();
Check(parts.Sum() == 200 && parts.All(n => n <= 90), "a long menu list goes to the model in parts");
string PickWith(string q, string[][] menus, params string[] answers)
{
    int at = 0;
    Func<string, string, string, CancellationToken, Task<string>> ask = (_, _, _, _) => Task.FromResult(at < answers.Length ? answers[at++] : "0");
    var t = (Task<string[]?>)PickCall("Pick", q, "Test", menus, ask, CancellationToken.None, 6000)!;
    return t.GetAwaiter().GetResult() is { } p ? string.Join(">", p) : "";
}
string[][] small = [["File", "Delete"], ["File", "Split file..."], ["View", "2 Panels"]];
Check(PickWith("chop it up", small, "1", "yes") == "File>Split file...", "the number counts in the list without what deletes");
Check(PickWith("chop it up", small, "1", "no") == "", "a no to the entry alone means nothing");
Check(PickWith("that split thing can go", small, "1", "yes") == "", "what should go away is never done by opening something");
Check(PickWith("chop it up", small, "0", "yes") == "", "none of these means nothing");
Check(PickWith("chop it up", small, "3", "yes") == "" && PickWith("chop it up", small, "File", "yes") == "", "an answer that isn't on the list means nothing");
Check(PickWith("find entry 150", many, "0", "0", "5", "yes").Length > 0, "a hit in a later part counts");
string OwnAsk(string q) => Method("EntryRequest", "Read")!.Invoke(null, [q]) is { } r ? $"{r.GetType().GetField("Item1")!.GetValue(r)}/{r.GetType().GetField("Item2")!.GetValue(r)}" : "";
foreach (var (q, want) in new[] { ("hide the status bar", "the status bar/False"), ("turn on word wrap", "word wrap/True"), ("Crop the picture, please.", "crop the picture/"), ("don't crop it", ""), ("why is it cropped", ""), ("paste it into word", ""), ("keep the bar on top", ""), ("start streaming", ""), ("go live", ""), ("type crop this", ""), ("send this to anna", ""), ("close it", ""), ("open it", "") })
    Check(OwnAsk(q) == want, $"“{q}” asks for “{want}”, got “{OwnAsk(q)}”");
// From the review: ideas that look alike and are other commands.
foreach (var (said, shown) in new[] { ("go to the next page", "Insert Page Break"), ("mute the audio", "Silence Audio"), ("mute this", "Silence"), ("empty the playlist", "New Playlist"), ("empty the table", "New Table"), ("start the server", "New Server"), ("start the timer", "New Timer"), ("start the project", "New Project"), ("add this to the playlist", "Playlist"),
    ("make this layer bigger", "Raise Layer"), ("make this layer smaller", "Lower Layer"), ("more", "Raise"), ("more", "Increase"), ("more", "Larger"), ("do that again", "Redo"), ("swap the colors", "Replace Colors"), ("open the video settings", "Options..."), ("duplicate this tab", "Duplicate Current Line"), ("give me another copy of this tab", "Duplicate Current Line") })
    Check(!Idea(said, shown), $"“{said}” isn't the entry “{shown}”");
bool AsksFirst(string said, string shown) => Method("EntryWords", "Asks")!.Invoke(null, [said, shown]) is true;
foreach (var (said, shown, want) in new[] { ("unpack this", "Extract All", true), ("unpack this", "Extract...", false), ("extract all", "Extract All", false), ("mirror this image", "Flip Horizontal", false), ("hide the bar at the bottom", "Status bar", false), ("merge down", "Merge Down", false), ("create a layer", "New Layer", true) })
    Check(AsksFirst(said, shown) == want, $"“{said}” {(want ? "asks" : "asks nothing")} before “{shown}”");
Check(Method("EntryWords", "Undoes")!.Invoke(null, ["Flip Horizontal"]) is true && Method("EntryWords", "Undoes")!.Invoke(null, ["Word Count..."]) is false, "only what one Undo takes back says so");
foreach (string talk in new[] { "I quit", "I will quit", "that is bold", "I made a typo", "that is random", "I need to slow down", "I need to go faster", "I got the link", "here is the link", "I have some options", "these are the options", "it will update", "I will share it", "we are going to restart now", "that's bold", "this looks blurry", "the text is bold", "slow down", "show me the comments", "go to the table", "hide the footer" })
    Check(OwnAsk(talk) == "", $"“{talk}” is no order, got “{OwnAsk(talk)}”");
foreach (string order in new[] { "I need to crop it", "I'd like you to mirror this image", "I want to count the words", "slow it down", "play the video faster" })
    Check(OwnAsk(order) != "", $"“{order}” is an order");
string Placed(string q) => Method("ProgramCommand", "Read")!.Invoke(null, [q]) is { } c ? $"{c.GetType().GetProperty("Act")!.GetValue(c)}:{c.GetType().GetProperty("Text")!.GetValue(c)}@{c.GetType().GetProperty("Place")!.GetValue(c)}" : "";
foreach (var (q, want) in new[] { ("save this on my desktop as groceries", "SaveAs:groceries@Desktop"), ("save it as party letter in my documents", "SaveAs:party letter@Documents"), ("save this as groceries", "SaveAs:groceries@"), ("save this as groceries on my desktop", "SaveAs:groceries@Desktop"), ("please save this as groceries on my desktop, thanks", "SaveAs:groceries@Desktop"), ("save this as letter on the desktop", "SaveAs:letter@Desktop"), ("save this to my downloads folder as Rent 2027", "SaveAs:Rent 2027@Downloads"), ("don't save this on my desktop as groceries", ""), ("save this on my desktop", "") })
    Check(Placed(q) == want, $"“{q}” is {want}, got {Placed(q)}");
bool Bar(params string[] around) => Method("CodeEditor", "InMenuBar")!.Invoke(null, [around.Select(k => "ControlType." + k)]) is true;
Check(Bar("MenuBar", "Pane") && Bar("Group", "MenuBar") && !Bar("Menu", "MenuBar") && !Bar("MenuItem", "MenuBar") && !Bar("Pane", "Window") && !Bar(), "an entry inside an open menu is not a menu of VS Code");
bool Holds(string kind) => Method("CodeEditor", "HoldsFile")!.Invoke(null, ["ControlType." + kind]) is true;
Check(Holds("TabItem") && Holds("TreeItem") && !Holds("ListItem") && !Holds("MenuItem"), "a writing suggestion is not a file in VS Code");
bool Titled(string title, string file) => Method("CodeEditor", "TitleNames")!.Invoke(null, [title, file]) is true;
Check(Titled("app.js - Trial - Visual Studio Code", "app.js") && Titled("● app.js - Trial - Visual Studio Code", "app.js") && !Titled("myapp.js - Trial - Visual Studio Code", "app.js") && !Titled("app.json - Trial - Visual Studio Code", "app.js") && !Titled("Trial - Visual Studio Code", "app.js"), "a file counts as open in VS Code only by its whole name");
// Play and pause buttons in the names and languages that players use. A title in the name doesn't change what the button does.
string Reads(string? label) => (string)Call("PlayerNames", "Read", label)!;
foreach (var (label, want) in new[] { ("Play (k)", "play"), ("Pause keyboard shortcut k", "pause"), ("Wiedergabe (k)", "play"), ("Pausa (k)", "pause"), ("Reproducir", "play"), ("Lecture (k)", "play"), ("再生（k）", "play"), ("一時停止", "pause"), ("Smotret", ""), ("Смотреть (k)", "play"), ("Play Video", "play"), ("play", "play"), ("Play/Pause", "both"), ("Play video: Red Mountain", "play"),
    ("Play all", ""), ("Play Store", ""), ("Pause subscription", ""), ("Pause ads", ""), ("Play now and pay later", ""), ("Playlist", ""), ("Autoplay", ""), ("", "") })
    Check(Reads(label) == want, $"The button “{label}” means “{want}”, got “{Reads(label)}”");
bool Shows(string window, string media) => Call("WindowsDevices", "Shows", window, media) is true;
Check(Shows("Red Mountain - YouTube - Google Chrome", "Red Mountain by Anna") && Shows("(3) Red Mountain! - YouTube", "Red Mountain") && !Shows("Trail shop - Google Chrome", "Red Mountain by Anna") && !Shows("Trail shop", ""), "Only the player that the window in front shows comes first");

// A click by meaning: what can be such a request, and what may go without a question.
foreach (var q in new[] { "take me to the older releases", "hide the bar on the left", "click the little copy icon next to install", "another language please", "make the page dark" })
    Check(Call("PickControl", "Possible", q) is true, "Can be one press: " + q);
foreach (var q in new[] { "don't open the comments", "type hello in the box", "scroll down", "open anything except the settings", "click", "never press that" })
    Check(Call("PickControl", "Possible", q) is false, "Is no press to look for: " + q);
foreach (var (q, name, ok) in new[] { ("click the star", "Star", true), ("I want to keep up with openai", "Follow OpenAI", false), ("follow openai", "Follow OpenAI", true), ("show the old versions", "Release history", true), ("where is my stuff", "Add to list", false), ("turn on captions", "Turn on captions", true), ("completely mute a channel in Discord", "Mute", false), ("mute this video", "Mute", true), ("hit the little star icon", "Star", true), ("save it please", "Save", true) })
    Check(Call("PickControl", "SaysChange", q, name) is bool may && may == ok, $"“{name}” for “{q}” " + (ok ? "needs no question for the change" : "is asked first"));
foreach (var (goal, name, goes) in new[] { ("turn on notifications", "Turn off notifications", false), ("turn off notifications", "Turn off notifications", true), ("save this", "Save and subscribe", false), ("make chrome my browser", "Make default", false), ("give anna the file", "Give access", false), ("get rid of this", "Hide", false), ("tidy my files", "Clean up", false), ("finish this", "Done", false), ("skip this", "Skip", true), ("read the story about cleaning", "Ten ways to clean a carpet in a day", true) })
    Check((bool)Call("PickControl", "SaysChange", goal, name)! == goes, $"“{name}” for “{goal}” {(goes ? "goes" : "asks")}");
foreach (var (goal, name, goes) in new[] { ("open the history", "Wipe history", false), ("see my deposit", "Deposit", false), ("connect the headphones", "Forget headphones", false), ("see my photos", "Sync photos", false),
    ("open the project", "Fork project", false), ("open the project", "Open project", true), ("open my membership", "Membership renewal", true) })
    Check((bool)Call("Desktop", "PickedPress", "Button", name, goal, false, null, new[] { ("Button", name), ("Button", "Something else") }, "Example", "example", "")! == goes, $"The pick “{name}” for “{goal}” {(goes ? "goes" : "asks")}");
{
    var thing = app.GetType("DrewOrbit.PickControl+Thing", true)!;
    var things = Array.CreateInstance(thing, 70);
    for (int i = 0; i < 70; i++) things.SetValue(Activator.CreateInstance(thing, i + 1, i == 64 ? "Release history" : i == 3 ? "Send feedback now" : "Thing " + i, "Button", "top left"), i);
    // The stand-in for the model finds a name in the list it was given, or answers with a fixed number.
    object? Pick(string find, string verdict, bool stuck = false)
    {
        Func<string, string, string, int, CancellationToken, Task<string>> ask = (rules, prompt, grammar, tokens, stop) =>
        {
            if (grammar.Contains("does")) return Task.FromResult(verdict);
            var line = rules.Split('\n').FirstOrDefault(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^\d+\. " + find));
            return Task.FromResult(stuck ? "1" : line == null ? "0" : line.Split('.')[0]);
        };
        var task = (Task)Method("PickControl", "Pick")!.Invoke(null, new object?[] { "show the old versions", "Page", "", things, ask, CancellationToken.None, 6000 })!;
        task.GetAwaiter().GetResult();
        return task.GetType().GetProperty("Result")!.GetValue(task);
    }
    object? Of(object? found, string name) => found?.GetType().GetProperty(name, Any | BindingFlags.Instance)!.GetValue(found);
    var good = Pick("Release history", "does");
    Check(Of(good, "Sure") is true && Of(good, "More") is false && Of(Of(good, "Thing"), "Id") is 65, "The same control forwards and backwards is pressed");
    Check(Of(Pick("Release history", "opens"), "More") is true, "A list that only opens asks for the next choice");
    Check(Pick("Release history", "no") == null, "A control that only comes near is not used");
    Check(Pick("Nothing like it", "does") == null, "Nothing fits, so nothing is pressed");
    Check(Of(Pick("", "does", stuck: true), "Sure") is false, "A number that depends on the order of the list is only asked about");
    // Reading less must never change what is pressed or asked. So the same made-up models answer once for the app and once for
    // the plain way: the whole list forwards, a check, the whole list backwards, and a check when nothing was found before.
    int lists = 0, plain = 0, less = 0, differ = 0, sure = 0, ask2 = 0, alone = 0;
    for (int seed = 0; seed < 4000; seed++)
    {
        var dice = new Random(seed); int count = dice.Next(1, 301), liked = dice.Next(count), noise = dice.Next(0, 5), wins = dice.Next(3);
        var page = Array.CreateInstance(thing, count);
        for (int i = 0; i < count; i++) page.SetValue(Activator.CreateInstance(thing, i + 1, "Name" + i + ".", "Button", "top left"), i);
        // What this model says depends only on what it reads, as with the real one at temperature 0.
        int Roll(string text, int below) { uint x = 2166136261; foreach (char c in text + seed) x = (x ^ c) * 16777619; x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15; return (int)(x % (uint)below); }
        string Answers(string rules, string prompt, string grammar)
        {
            if (grammar.Contains("does")) return new[] { "does", "opens", "no" }[Roll(prompt, 3)];
            var names = rules.Split('\n').Where(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^[1-9]\d*\. Name")).ToArray();
            int at = Array.FindIndex(names, l => l.Contains(" Name" + liked + "."));
            if (at >= 0 && Roll(rules, 3) >= wins - 1) return (at + 1).ToString();
            return Roll(rules + "x", 5) < noise ? (Roll(rules + "y", names.Length) + 1).ToString() : "0";
        }
        Func<string, string, string, int, CancellationToken, Task<string>> model = (rules, prompt, grammar, tokens, stop) => { lists++; return Task.FromResult(Answers(rules, prompt, grammar)); };
        lists = 0;
        var run = (Task)Method("PickControl", "Pick")!.Invoke(null, new object?[] { "show it", "Page", "", page, model, CancellationToken.None, 60000 })!;
        run.GetAwaiter().GetResult(); var got = run.GetType().GetProperty("Result")!.GetValue(run); less += lists; lists = 0;
        string List(IEnumerable<int> part) { var a = Array.CreateInstance(thing, part.Count()); int n = 0; foreach (int i in part) a.SetValue(page.GetValue(i), n++); return (string)Call("PickControl", "List", "Page", a)!; }
        int One(int[] part) { plain++; int n = int.Parse(Answers(List(part), "show it", "")); return n == 0 ? -1 : part[n - 1]; }
        int Best(int[] all) { var hits = all.Chunk(60).Select(One).Where(i => i >= 0).ToArray(); return hits.Length == 0 ? -1 : hits.Length == 1 ? hits[0] : One(hits); }
        string Judge(int i) { if (i < 0) return "no"; plain++; return Answers("", $"Window: Page\nRequest: show it\nControl: Name{i}. (button, top left)", "does"); }
        int[] forward = Enumerable.Range(0, count).ToArray();
        int one = Best(forward); string first = Judge(one); int two = Best(forward.Reverse().ToArray());
        string wanted;
        if (one >= 0 && one == two) wanted = first == "no" ? "" : $"{one + 1} {first == "opens"} True";
        else if (first != "no") wanted = $"{one + 1} {first == "opens"} False";
        else { string second = Judge(two); wanted = second == "no" ? "" : $"{two + 1} {second == "opens"} False"; }
        string is_ = got == null ? "" : $"{Of(Of(got, "Thing"), "Id")} {Of(got, "More")} {Of(got, "Sure")}";
        if (is_ != wanted) { if (differ++ < 3) Console.WriteLine($"seed {seed}: {is_} instead of {wanted}"); }
        if (wanted == "") alone++; else if (wanted.EndsWith("True")) sure++; else ask2++;
    }
    Check(differ == 0 && sure > 300 && ask2 > 300 && alone > 300, $"4000 pages: the same pick as with every list read twice ({sure} pressed, {ask2} asked, {alone} left alone, {differ} different)");
    Check(less < plain, $"with {less} questions to the model instead of {plain}");
}
// Which document of a browser window is the page. Chrome's toolbar has a small one of its own, and it comes first.
foreach (var (shown, want, why) in new[] {
    (new[] { ("", 400d), ("https://news.example/", 900000d) }, 1, "a small document of the toolbar without an address"),
    (new[] { ("chrome://omnibox-popup.top-chrome/", 3000d), ("https://news.example/", 900000d) }, 1, "a part of Chrome's frame with an address"),
    (new[] { ("https://news.example/", 900000d), ("https://ads.example/", 60000d) }, 0, "a frame inside the page"),
    (new[] { ("https://side.example/", 100000d), ("https://news.example/", 900000d) }, 1, "a narrow panel before the page"),
    (new[] { ("https://one.example/", 500000d), ("https://two.example/", 520000d) }, 0, "two pages side by side"),
    (new[] { ("", 400d), ("", 900000d) }, 1, "a page that has no address yet"),
    (new[] { ("chrome://newtab/", 900000d) }, 0, "a new tab"), (Array.Empty<(string, double)>(), -1, "no document at all") })
    Check(Call("PageRule", "Page", shown, null) is int at && at == want, "The page of the browser: " + why);
// A name further down the page: better than anything in view, or nothing.
foreach (var (goal, name, fit) in new[] { ("click on Espresso", "Espresso", 9), ("go to passports, travel and living abroad", "Passports, travel and living abroad", 9), ("next page", "next", 9), ("go to the previous comic", "< Prev", 9), ("show me the next recipe", "Next →", 9),
    ("open the book called A Light in the Attic", "A Light in the Attic", 9), ("click on Espresso", "French press", 0), ("next page", "Next day delivery", 0) })
    Check(Call("Desktop", "NameFits", goal, name) is int got && (fit == 9 ? got == 9 : got < 9), $"“{name}” {(fit == 9 ? "is" : "isn't")} the name in “{goal}”, got {Call("Desktop", "NameFits", goal, name)}");
Check(Call("Desktop", "NameFits", "can you click json - JSON encoder and decoder", "json — JSON encoder and decoder") is >= 2 and < 9 or 9, "A long title shares its telling words");
Check(Call("Desktop", "NameFits", "go to the components page about modals", "Modal") is > 0, "“Modals” leads to “Modal”");
Check(Call("Desktop", "FurtherFirst", 9, 1) is true && Call("Desktop", "FurtherFirst", 9, 9) is false && Call("Desktop", "FurtherFirst", 1, 0) is false && Call("Desktop", "FurtherFirst", 3, 3) is false, "What is in view comes first when it fits as well");
// A list to choose from only opens. The browser's own buttons are no answer to words about the page.
foreach (var (kind, goal, more) in new[] { ("ComboBox", "choose option 2 in the dropdown", true), ("ComboBox", "sort by price", true), ("ComboBox", "open the language list", false), ("ComboBox", "click the dropdown", false), ("Button", "choose option 2", false) })
    Check(Call("PickControl", "OpensOnly", kind, goal) is bool only && only == more, $"{kind} for “{goal}” {(more ? "needs the next choice" : "is all")}");
foreach (var (goal, window) in new[] { ("reload this", true), ("close the window", true), ("the tab search", true), ("close the window that came up with the x", false), ("go to the newest posts", false), ("remove the checkbox", false) })
    Check(Call("PickControl", "AboutWindow", goal) is bool w && w == window, $"“{goal}” is {(window ? "" : "not ")}about the window itself");
foreach (var (goal, box) in new[] { ("close the window that came up with the x", true), ("get rid of this pop-up", true), ("dismiss the cookie banner", true), ("close that box that popped up", true), ("hide the message that just appeared", true), ("close the newsletter popup please", true),
    ("close the window", false), ("close this tab", false), ("close chrome", false), ("don't close the popup", false), ("remove the file that came up", false), ("delete the message", false), ("close my account", false), ("the pop-up is annoying", false), ("remove the box from my cart", false), ("close all windows", false) })
    Check(Call("HereFirst", "Dismisses", goal) is bool d && d == box, $"“{goal}” {(box ? "puts a box on the page away" : "is something else")}");
foreach (var (name, away) in new[] { ("Close", true), ("×", true), ("No thanks", true), ("Close dialog", true), ("Close account", false), ("Accept all", false), ("OK", false), ("Delete", false), ("Subscribe", false) })
    Check(Call("HereFirst", "PutsAway", "Button", name) is bool p && p == away, $"The button “{name}” {(away ? "only puts it away" : "does more")}");
// A name that is out of view comes before GODVIEW's own answers only when the words say that the page is meant.
foreach (var (goal, page) in new[] { ("open the weather link", true), ("go to the contact page", true), ("show me the pricing section", true), ("open the article about espresso", true), ("show me the weather", false), ("open downloads", false), ("show me my reminders", false), ("show me the next reminder", false), ("take me to espresso", false) })
    Check(Call("HereFirst", "OfPage", goal) is bool o && o == page, $"“{goal}” {(page ? "speaks" : "does not speak")} of the page");
// Scrolling a page that grows or writes its place into its address.
foreach (var (from, to, same) in new[] { ("https://news.example/list", "https://news.example/list?page=2", true), ("https://docs.example/a#one", "https://docs.example/a#two", true), ("https://news.example/list", "https://other.example/list", false) })
    Check(Method("Desktop", "SameScrollPage")!.Invoke(null, new object[] { from, "42", "7", to, "42", "7" }) is bool here && here == same, $"Scrolling: {from} and {to} are {(same ? "one page" : "two pages")}");
Check(Call("Desktop", "SameScrollPage", "https://a.example/", "42", "7", "https://a.example/", "42", "8") is false, "Scrolling: another tab is another page");
Check(Call("Desktop", "SameScrollPage", "Song one - Player", "list", "", "Song two - Player", "list", "") is true, "Scrolling: a new title is the same window");
Check(Call("Desktop", "ScrolledOn", 50d, 10d, 40d, 5d, false) is true, "A page that got longer: a lower percentage can still be further down");
Check(Call("Desktop", "ScrolledOn", 50d, 10d, 23.7d, 5d, false) is false, "A page that only got longer has not moved");
Check(Call("Desktop", "ScrolledOn", 50d, 10d, 40d, 10d, true) is true && Call("Desktop", "ScrolledOn", 50d, 10d, 40d, 10d, false) is false, "Up is not down");
Check(Call("Desktop", "SameSite", "https://packagist.org/", "https://packagist.org/?query=log") is true && Call("Desktop", "SameSite", "https://packagist.org/", "https://evil.example/?query=log") is false && Call("Desktop", "SameSite", "https://a.example/", "https://u:p@a.example/") is false, "A search while typing stays on its site");
foreach (var (q, want) in new[] { ("make the canvas smaller", "Entry:size"), ("shrink the picture to half", "Entry:size"), ("make it bigger", ""), ("save everything", "Entry:save all"), ("make this all caps", "Entry:uppercase"), ("test this archive", "Entry:test archive"), ("make this a heading", "Entry:heading"),
    ("add a bullet list", "Entry:bullets"), ("make a new layer", "Entry:new layer"), ("make it brighter", "Entry:brightness"), ("skip ahead ten seconds", "Entry:skip ahead"), ("go ahead", ""), ("go back", ""), ("save it as a png", "SaveKind:PNG"), ("save it as a jpg", "SaveKind:JPEG"), ("save it as png holiday", ""),
    ("pause the recording", "PauseRecording"), ("how many words is this", "CountWords"), ("how many words are in the dictionary", ""), ("make a fresh note", "NewFile"), ("don't save everything", ""), ("save everything to dropbox", ""), ("make the screen brighter", "") })
    Check(Wants(q) == want, $"“{q}” is {(want == "" ? "no such command" : want)}, got {Wants(q)}");
Check(app.GetType("DrewOrbit.MenuWords")!.GetField("All", Any)!.GetValue(null) is Array saids && saids.Length == saids.Cast<object>().Select(o => o.GetType().GetProperty("Key")!.GetValue(o)).Distinct().Count() && saids.Cast<object>().All(o => !System.Text.RegularExpressions.Regex.IsMatch(string.Join(" ", ((string[])o.GetType().GetProperty("Names")!.GetValue(o)!)), "delete|remove|send|stream|publish")), "No said menu entry deletes, sends or goes live");
// Several videos and tabs. A picture without a button counts, so a small clip's "Play" doesn't stand for a big video that plays.
var foundType = app.GetType("DrewOrbit.PlayerNames+Found", true)!;
System.Drawing.Rectangle Rect(int x, int y, int w, int h) => new(x, y, w, h);
object Button(string says, System.Drawing.Rectangle box, System.Drawing.Rectangle player, bool seen = true) => Activator.CreateInstance(foundType, Any | BindingFlags.Instance, null, new object[] { says, box, player, seen }, null)!;
string Stands(object[] buttons, System.Drawing.Rectangle[] films, System.Drawing.Point? mouse = null, System.Drawing.Rectangle last = default)
{
    var list = Array.CreateInstance(foundType, buttons.Length);
    buttons.CopyTo(list, 0);
    return Call("PlayerNames", "Shown", list, films, mouse, last) switch { int and < 0 => "", int i => (string)foundType.GetProperty("Says", Any | BindingFlags.Instance)!.GetValue(buttons[i])!, var other => other + "" };
}
var whole = Rect(0, 100, 1900, 900); var bigFilm = Rect(20, 150, 800, 450); var smallFilm = Rect(900, 150, 320, 180);
object bigPlay = Button("play", Rect(20, 610, 40, 30), whole), bigPause = Button("pause", Rect(20, 560, 40, 30), bigFilm), smallPlay = Button("play", Rect(900, 335, 40, 30), whole), smallPause = Button("pause", Rect(1000, 200, 40, 30), smallFilm);
foreach (var (got, want, name) in new[] {
    (Stands([bigPlay], [bigFilm]), "play", "A button under the video tells how it stands"),
    (Stands([bigPlay], []), "play", "One button on the page tells it without a known picture"),
    (Stands([bigPlay, smallPause], [bigFilm, smallFilm]), "play", "Of two videos the large one is meant"),
    (Stands([bigPlay, smallPause], [bigFilm, smallFilm], new System.Drawing.Point(1000, 250)), "pause", "The video under the mouse is meant"),
    (Stands([bigPause, smallPlay], [bigFilm, smallFilm], null, smallFilm), "play", "The video used last is meant"),
    (Stands([smallPlay], [bigFilm, smallFilm]), "", "A small clip's button says nothing about a large video without one"),
    (Stands([bigPlay, bigPause], [bigFilm]), "", "Two buttons that disagree show nothing"),
    (Stands([Button("play", Rect(20, 900, 40, 40), whole), Button("play", Rect(400, 300, 60, 60), whole)], []), "", "Two play buttons without a picture don't say which one is meant"),
    (Stands([Button("both", Rect(20, 610, 40, 30), bigFilm)], [bigFilm]), "", "A button that says both shows nothing"),
    (Stands([Button("play", Rect(20, 1610, 40, 30), bigFilm, false)], []), "", "A button out of view shows nothing"),
    (Stands([], [bigFilm]), "", "No button shows nothing") })
    Check(got == want, name + $" (got “{got}”)");

// Playing and full screen in one request.
foreach (var q in new[] { "play the video in full screen", "play the video full screen", "play this in fullscreen", "unpause the video in full screen mode", "play the video and make it full screen", "make it full screen and play it", "watch this in full screen", "can you play the video on the whole screen please", "resume it and go full screen", "play it and fill the screen", "fullscreen the video and play it", "I want to watch the video in full screen", "start the video in full screen", "continue the movie in full-screen" })
    Check(Carried("InFull", q) != "", $"“{q}” plays it in full screen (got “{Carried("InFull", q)}”)");
foreach (var q in new[] { "full screen", "make the video full screen", "make it full screen", "exit full screen and play the video", "pause the full screen video", "play the video", "play the video but not in full screen", "don't play the video in full screen", "play a video in full screen", "play despacito in full screen", "play the video in full screen on the left monitor", "i was watching the video in full screen", "why does it play in full screen", "play the game in full screen", "put the browser in full screen" })
    Check(Carried("InFull", q) == "", $"“{q}” is something else (got “{Carried("InFull", q)}”)");
string Fills(string label) => (string)Call("PlayerNames", "Fills", label)!;
foreach (var (label, want) in new[] { ("Full screen (f)", "full"), ("Full screen keyboard shortcut f", "full"), ("enter full screen", "full"), ("Vollbildmodus (f)", "full"), ("Plein écran", "full"), ("全画面（f）", "full"), ("exit full screen", "leave"), ("Exit full screen (f)", "leave"), ("Vollbildmodus beenden", "leave"), ("Full screen ads", ""), ("Screen", ""), ("", "") })
    Check(Fills(label) == want, $"The button “{label}” means “{want}” for full screen, got “{Fills(label)}”");
string InFull(string played, bool? filled) => (string)Call("CarryOn", "SaidInFull", played, filled)!;
Check(InFull("Playing.", true) == "Playing in full screen." && InFull("It’s already playing.", true) == "Playing in full screen." && !InFull("Playing.", false).Contains("Playing in full") && !InFull("Playing.", null).Contains("Playing in full"), "Full screen is said only when it is there");

// Windows lists an older tab with the same title. The page in front decides.
var hardwareType = app.GetType("DrewOrbit.IWindowsHardware", true)!; var playerType = app.GetType("DrewOrbit.IWindowsPlayer", true)!; var stateType = app.GetType("DrewOrbit.PlayerState", true)!;
object Fake(Type type, Func<MethodInfo, object?[]?, object?> answer)
{
    object made = DispatchProxy.Create(type, typeof(Answers));
    ((Answers)made).Answer = answer; return made;
}
(string? Done, int Sent) Turn(string action, string old, string? pageDone, string pageShows, bool askPage = true)
{
    int sent = 0; string now = old;
    object tab = Fake(playerType, (m, a) => m.Name switch
    {
        "get_App" => "Edge", "get_State" => Enum.Parse(stateType, now), "Can" => true, "Title" => Task.FromResult("Trail shop"),
        "Send" => Task.FromResult(sent++ == 0 && (now = action == "play" ? "Playing" : "Paused") != ""), _ => null
    });
    var tabs = Array.CreateInstance(playerType, 1); tabs.SetValue(tab, 0);
    var listType = typeof(IReadOnlyList<>).MakeGenericType(playerType);
    object hardware = Fake(hardwareType, (m, a) => m.Name == "Players" ? typeof(Task).GetMethod("FromResult")!.MakeGenericMethod(listType).Invoke(null, [tabs]) : null);
    var type = app.GetType("DrewOrbit.WindowsDevices", true)!;
    object devices = type.GetConstructors(Any | BindingFlags.Instance)[0].Invoke([hardware]);
    if (!askPage)
    {
        var old1 = (Task<string?>)type.GetMethod("Loaded", Any | BindingFlags.Instance)!.Invoke(devices, ["Edge", action, CancellationToken.None, "Trail shop - Microsoft Edge"])!;
        return (old1.GetAwaiter().GetResult(), sent);
    }
    Func<(string?, string)> page = () => (pageDone, pageShows);
    var task = (Task<(string?, string)>)type.GetMethod("InFront", Any | BindingFlags.Instance)!.Invoke(devices, ["Edge", "Trail shop - Microsoft Edge", action, page, CancellationToken.None])!;
    return (task.GetAwaiter().GetResult().Item1, sent);
}
// What the list alone answers, which was the first answer before.
Check(Turn("play", "Playing", null, "", false) == ("It’s already playing.", 0) && Turn("play", "Paused", null, "", false) == ("Playing in Edge.", 1), "The list alone takes the older tab");
Check(Turn("play", "Playing", "Playing.", "play") == ("Playing.", 0), "An older tab that plays doesn't hide the paused video in front");
Check(Turn("play", "Paused", "Playing.", "play") == ("Playing.", 0), "An older paused tab isn't started instead of the video in front");
Check(Turn("play", "Paused", null, "pause") == ("It’s already playing.", 0), "An older paused tab isn't started while the video in front plays");
Check(Reads("Start video") == "", "A call's camera button is no player");
Check(Turn("pause", "Playing", "Paused.", "pause") == ("Paused.", 0), "The video in front is paused, not the older tab");
Check(Turn("pause", "Playing", null, "play") == ("Paused another tab in Edge.", 1), "Pausing another tab says so");
Check(Turn("pause", "Playing", null, "") == ("Paused Edge.", 1) && Turn("play", "Paused", null, "") == ("Playing in Edge.", 1) && Turn("play", "Playing", null, "") == ("It’s already playing.", 0), "A page that shows nothing leaves it to Windows, as before");


// Numbers on the controls: "show numbers", then "seven".
string Spoken(string words)
{
    if (Call("NumberWords", "Asks", words) is true) return "show";
    if (Call("NumberWords", "Hides", words) is true) return "hide";
    if (Call("NumberWords", "Turns", words) is int turn && turn != 0) return turn > 0 ? "more" : "before";
    return Call("NumberWords", "Pick", words) is ValueTuple<int, string> pick ? (pick.Item2 == "click" ? "" : pick.Item2 + " ") + pick.Item1 : "";
}
foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "numbers.txt")).Concat(args.Contains("--closed") ? File.ReadLines(Path.Combine(AppContext.BaseDirectory, "numbers-closed.txt")) : []))
{
    if (line.Length == 0 || line[0] == '#') continue;
    var f = line.Split('|').Select(x => x.Trim()).ToArray();
    string got = Spoken((string)Call("Actions", "CommandText", f[0])!);
    Check(got == f[1], $"Numbers: \"{f[0]}\" is \"{f[1]}\"" + (got == f[1] ? "" : $", got \"{got}\""));
}
int[] Worth(params (string, System.Drawing.Rectangle)[] all) => ((List<int>)Call("NumberWords", "Worth", (object)all)!).ToArray();
Check(Worth(("Hyperlink", Rect(0, 0, 200, 100)), ("Image", Rect(5, 5, 190, 60)), ("Button", Rect(300, 0, 80, 30))) is [0, 2], "The picture inside a link gets no number of its own");
Check(Worth(("ListItem", Rect(0, 0, 200, 40)), ("Hyperlink", Rect(2, 1, 196, 38))) is [1] && Worth(("Button", Rect(0, 0, 80, 30)), ("Button", Rect(0, 0, 80, 30))) is [0], "One place gets one number");
Check(Worth(("Image", Rect(0, 0, 1000, 800)), ("Button", Rect(20, 20, 80, 30)), ("ListItem", Rect(0, 900, 900, 60)), ("Button", Rect(800, 910, 60, 30))) is [0, 1, 2, 3], "A button on a picture or in a row keeps its own");
var place = new Random(7); int covered = 0, farOff = 0, outside = 0, hidden = 0, shownNumbers = 0;
for (int round = 0; round < 60; round++)
{
    // Windows on a display left of the main one too, with tight toolbars and small icons.
    var window = new System.Drawing.Rectangle(round % 3 == 0 ? -1920 : 40, 20, 1400, 900); int size = round % 2 == 0 ? 17 : 34;
    var controls = Enumerable.Range(0, 60).Select(i => i < 24 ? new System.Drawing.Rectangle(window.X + 4 + i * (size + 6), window.Y + 4, size + 4, size + 4) : new System.Drawing.Rectangle(window.X + place.Next(1200), window.Y + 80 + (i - 24) * 22, 60 + place.Next(140), 20)).ToArray();
    var spots = (System.Drawing.Rectangle[])Call("NumberWords", "Spots", window, controls, (Func<int, System.Drawing.Size>)(i => new(i < 9 ? size : size * 3 / 2, size)))!;
    for (int i = 0; i < spots.Length; i++)
    {
        shownNumbers++;
        if (!window.Contains(spots[i])) outside++;
        if (spots.Where((x, j) => j != i).Any(x => x.IntersectsWith(spots[i]))) covered++;
        var near = controls[i]; near.Inflate(size * 2, size * 2); if (!near.IntersectsWith(spots[i])) farOff++;
        if (controls.Where((c, j) => j != i && !c.IntersectsWith(controls[i])).Any(c => spots[i].Contains(c.X + c.Width / 2, c.Y + c.Height / 2))) hidden++;
    }
}
Console.WriteLine($"{shownNumbers} numbers placed: {outside} outside, {covered} on another number, {farOff} away from their control, {hidden} over the middle of another control");
Check(outside == 0 && covered == 0 && farOff == 0, "Every number is inside the window, alone, and at its own control");


// Speed, captions, volume, jumping, episodes and the small window of a player.
var jobType = app.GetType("DrewOrbit.PlayerJob", true)!;
string Job(string words)
{
    object? job = Call("PlayerJob", "Read", words);
    if (job == null) return "";
    object? Of(string name) => jobType.GetProperty(name, Any | BindingFlags.Instance)!.GetValue(job);
    return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Of("Do")} {Of("Amount")}{(Of("Step") is true ? " step" : "")}{(Of("On") is true ? "" : " off")}{(Of("Player") is "" ? "" : " " + Of("Player"))}");
}
foreach (var (said, means) in new[] {
    ("Skip 30 seconds", "Skip 30"), ("skip ahead thirty seconds", "Skip 30"), ("Can you go back 10 seconds?", "Skip -10"), ("go forward a minute and a half", "Skip 90"), ("rewind the video 15 seconds", "Skip -15 video"),
    ("fast forward two minutes", "Skip 120"), ("rewind a bit", "Skip -10"), ("jump forward half a minute", "Skip 30"), ("skip spotify ahead 20 seconds", "Skip 20 spotify"), ("Skip 1 minute and 20 seconds ahead", "Skip 80"),
    ("30 seconds back please", "Skip -30"), ("go back a few seconds in the video", "Skip -3 video"),
    ("go to 2:30 in the video", "GoTo 150 video"), ("skip to 1:02:03", "GoTo 3723"), ("jump to minute five", "GoTo 300"), ("go to the 10 minute mark", "GoTo 600"),
    ("play it at 1.5 speed", "Speed 1.5"), ("play the video at one point five speed", "Speed 1.5 video"), ("set the playback speed to 2x", "Speed 2"), ("double speed", "Speed 2"), ("set the speed to 1,25", "Speed 1.25"),
    ("play this at 2x", "Speed 2"), ("watch the video at 2 times", "Speed 2 video"), ("back to normal speed", "Speed 1"), ("normal speed please", "Speed 1"), ("change the video speed to one and a half", "Speed 1.5"), ("half speed", "Speed 0.5"),
    ("make the video faster", "Speed 1 step video"), ("slow it down a bit", "Speed -1 step"), ("speed up the video", "Speed 1 step video"), ("play it slower", "Speed -1 step"),
    ("turn on the subtitles", "Captions 0"), ("turn the captions off", "Captions 0 off"), ("show subtitles", "Captions 0"), ("hide the closed captions", "Captions 0 off"), ("captions on", "Captions 0"), ("play the movie with subtitles", "Captions 0 video"), ("get rid of the subtitles on this video", "Captions 0 off video"),
    ("set the video to 40 percent", "Volume 40 video"), ("turn the video volume down to 20%", "Volume 20 video"), ("set the volume of spotify to thirty percent", "Volume 30 spotify"), ("turn the music down", ""), ("make the video a lot louder", "Volume 30 step video"), ("turn Spotify up by 20 percent", "Volume 20 step spotify"),
    ("mute the video", "Mute 0 video"), ("unmute youtube", "Mute 0 off video"), ("mute spotify", "Mute 0 spotify"),
    ("next episode", "Episode 1"), ("play the next episode", "Episode 1"), ("go to the previous episode", "Episode -1"), ("skip this episode", "Episode 1"),
    ("skip the intro", "SkipPart 1"), ("skip the recap", "SkipPart 2"), ("skip credits", "SkipPart 3"), ("skip the ad", "SkipPart 4"), ("skip ads", "SkipPart 4"),
    ("picture in picture", "Pip 0"), ("put the video in picture-in-picture", "Pip 0 video"), ("pop the video out", "Pip 0 video"), ("exit picture in picture", "Pip 0 off"), ("turn off picture in picture", "Pip 0 off"),
    // Not about a player.
    ("go back", ""), ("skip", ""), ("next", ""), ("go to page 5", ""), ("go back to the last page", ""), ("set the volume to 40 percent", ""), ("turn it up", ""), ("mute", ""), ("mute the microphone", ""), ("what is the speed of light", ""), ("how do I turn on subtitles", ""),
    ("set the mouse speed to 5", ""), ("set the fan speed to high", ""), ("skip the meeting", ""), ("move the window forward", ""), ("remind me in 30 seconds", ""), ("set a timer for 30 seconds", ""), ("go back two pages", ""), ("write skip 30 seconds in the note", ""),
    ("don't skip the intro", ""), ("move the meeting back 30 minutes", ""), ("move it to 2:30 pm", ""), ("go back 3 emails", ""), ("delete the video", ""), ("skip -30 seconds", ""), ("turn the brightness down to 20 percent", ""), ("speed up my computer", ""), ("turn on the lights", ""), ("I watched the next episode", ""), ("go to 40 percent", "") })
{
    Check(Job(said) == means, $"Player request \"{said}\" is \"{means}\"" + (Job(said) == means ? "" : $", got \"{Job(said)}\""));
    if (means == "") continue;
    Check(Call("Intent", "IsDiscussion", said) is false, $"Taken as a request: \"{said}\"");
    Func<string, string?> noApp = _ => null;
    if (Call("SeveralThings", "Everyday", said, noApp) is string other) Check(Job(other) == means || means.StartsWith("Episode"), $"\"{said}\" keeps its meaning as \"{other}\"");
}
bool Part(string test, params object?[] a) => Call("PlayerParts", test, a) is true;
foreach (var name in new[] { "Subtitles/closed captions (c)", "Captions", "Turn on captions", "CC", "Untertitel", "show closed captions menu", "Subtitles/closed captions unavailable", "字幕" }) Check(Part("Captions", name), "Captions control " + name);
// What Chromium's own player calls its entries, read from a real page with two languages.
Check(Part("CaptionEntry", "show closed captions menu Off") && Part("EndsOff", "show closed captions menu Off") && !Part("EndsOff", "show closed captions menu Deutsch") && Call("PlayerParts", "Track", new[] { "Caption settings", "Off", "English", "Deutsch" }, true) is 2 && Call("PlayerParts", "Track", new[] { "Caption settings", "Off", "English" }, false) is 1 && Part("Volume", "volume") && Part("Seek", "video time scrubber"), "The browser's own captions menu");
foreach (var name in new[] { "Captions are important for everyone", "Subtitle translator jobs", "Account", "Copy" }) Check(!Part("Captions", name), "No captions control " + name);
foreach (var name in new[] { "Playback speed", "Playback speed Normal", "Speed", "1x", "1.5×", "show playback speed menu", "Playback Rate", "Wiedergabegeschwindigkeit" }) Check(Part("Speed", name), "Speed control " + name);
foreach (var name in new[] { "Speed test", "Page speed insights", "10x", "Delete" }) Check(!Part("Speed", name), "No speed control " + name);
Check(Part("Options", "Settings") && Part("Options", "show more media controls") && !Part("Options", "Account settings") && !Part("Options", "Privacy settings"), "Only a player's own settings are opened");
Check(Part("Pip", "Picture-in-picture") && Part("Pip", "enter picture-in-picture") && Part("Pip", "Pop out this video") && !Part("Pip", "Pop up"), "Names of the small window");
Check(Part("Episode", "Next episode", true) && Part("Episode", "Nächste Folge", true) && !Part("Episode", "Next", true) && !Part("Episode", "Next episode", false) && Part("Episode", "Previous Episode", false), "Names of the next episode");
Check(Part("Skip", "Skip Intro", 1) && Part("Skip", "Skip Ad", 4) && Part("Skip", "Skip ads", 4) && !Part("Skip", "Skip Intro", 4) && !Part("Skip", "Skip trial and pay", 4) && !Part("Skip", "Skip", 1), "Names of parts to skip");
Check(Part("Mute", "Mute (m)", true) && !Part("Mute", "Unmute", true) && Part("Mute", "Unmute", false) && !Part("Mute", "Mute this conversation", true), "Names of the sound button");
Check(Call("PlayerParts", "Jump", "Skip forward 10 seconds") is 10 && Call("PlayerParts", "Jump", "Rewind 10 seconds") is -10 && Call("PlayerParts", "Jump", "Go back 15s") is -15 && Call("PlayerParts", "Jump", "Forward") is 0, "How far a skip button goes");
Check(Call("PlayerParts", "Track", new[] { "Back", "Off", "English (auto-generated)", "Auto-translate" }, true) is 2 && Call("PlayerParts", "Track", new[] { "Off", "English" }, false) is 0 && Call("PlayerParts", "Track", new[] { "Options" }, true) is -1, "The right entry of a list of captions");
// After a menu opened: only what is that menu, on the picture. A page beside a live chat shows something new all the time.
(string, string, System.Drawing.Rectangle) New(string kind, string name, int x, int y, int w = 180, int h = 30) => (kind, name, Rect(x, y, w, h));
string[][] MenusOf(params (string, string, System.Drawing.Rectangle)[] fresh) => ((List<int[]>)Call("PlayerParts", "Menus", fresh, Rect(0, 0, 900, 500))!).Select(m => m.Select(i => fresh[i].Item2).ToArray()).ToArray();
bool ListOf(string what, params string[] names) => Call("PlayerParts", what, (object)names) is true;
(string, string, System.Drawing.Rectangle)[] captionMenu = [New("MenuItem", "Caption settings", 650, 300), New("MenuItem", "Off", 650, 330), New("MenuItem", "English", 650, 360), New("MenuItem", "Deutsch", 650, 390)];
var chat = new[] { New("Button", "Buy now", 920, 100), New("Button", "Subscribe", 920, 130), New("ListItem", "English Lover 92", 920, 160), New("ListItem", "Donate $5", 920, 190), New("Button", "2", 920, 220), New("Hyperlink", "Delete", 650, 420) };
Check(MenusOf([.. chat, .. captionMenu]) is [["Caption settings", "Off", "English", "Deutsch"]], "Only the menu on the picture counts, not the chat beside it");
foreach (var own in new[] { "download", "download media", "Mute", "unmute" })
    Check(MenusOf(New("MenuItem", own, 650, 300), New("MenuItem", "show closed captions menu Off", 650, 330), New("MenuItem", "show playback speed menu", 650, 360), New("MenuItem", "enter picture-in-picture", 650, 390)) is [{ Length: 4 }], "The browser's own menu still counts with: " + own);
Check(MenusOf(New("MenuItem", "download", 650, 300), New("MenuItem", "Buy now", 650, 330)).Length == 0, "Download doesn't excuse a name that buys");
Check(MenusOf(chat).Length == 0, "Nothing new but the chat: nothing to press");
Check(MenusOf([.. captionMenu, New("MenuItem", "Buy now", 650, 420)]).Length == 0 && MenusOf(New("Button", "Delete", 300, 200)).Length == 0, "A list with a name that buys or deletes is no player menu");
Check(MenusOf(New("Button", "Subscribe", 300, 100), New("MenuItem", "Off", 650, 330), New("MenuItem", "English", 650, 360)).All(m => !m.Contains("Subscribe") || !ListOf("Tracks", m)), "An offer over the picture is no list of captions");
Check(ListOf("Tracks", "Caption settings", "Off", "English", "Deutsch") && ListOf("Tracks", "Off", "English (auto-generated)", "Auto-translate") && ListOf("Tracks", "Off", "Español", "Português (Brasil)", "日本語"), "Real lists of captions");
foreach (var name in new[] { "Buy now", "Subscribe", "Donate $5", "Delete", "Sam", "Maria92", "Next", "English lessons", "English Lover", "Accept", "Follow" })
    Check(!Part("Language", name) && !ListOf("Tracks", "Off", name) && Call("PlayerParts", "Track", new[] { name }, true) is -1, "Never taken for captions: " + name);
Check(ListOf("Speeds", "0.5", "0.75", "Normal", "1.25") && !ListOf("Speeds", "2") && !ListOf("Speeds", "2", "5") && !ListOf("Speeds", "1", "2") && !ListOf("Speeds", "2", "3", "4"), "A bare number on the page is no speed");
Check(Call("PlayerJob", "Clock", 3723.2) is "1:02:03" && Call("PlayerJob", "Clock", 65.0) is "1:05", "A position is said as a clock");
var menu = new[] { "Custom", "0.25", "0.5", "0.75", "Normal", "1.25", "1.5", "1.75", "2" }.Select(x => (double?)Call("PlayerJob", "Option", x)).ToArray();
int Faster(string words, double now) => (int)Call("PlayerJob", "PickSpeed", menu, Call("PlayerJob", "Read", words), now)!;
Check(Faster("play it at 1.5 speed", 1) == 6 && Faster("make it faster", 1.5) == 7 && Faster("slow it down", 1) == 3 && Faster("make it faster", 2) == -1 && Faster("triple speed", 1) == -1 && Faster("normal speed", 2) == 4, "The offered speed that fits, never another one");

// Which of several players.
var seenType = app.GetType("DrewOrbit.PlayerPick+Seen", true)!;
int Which(string said, params (string App, string Kind, bool Playing, bool Front)[] all)
{
    var list = Array.CreateInstance(seenType, all.Length);
    for (int i = 0; i < all.Length; i++) list.SetValue(seenType.GetConstructors(Any | BindingFlags.Instance)[0].Invoke([all[i].App, all[i].Kind, all[i].Playing, all[i].Front]), i);
    return (int)Call("PlayerPick", "Choose", list, said, false)!;
}
var aSong = ("Spotify", "music", true, false); var aClip = ("Chrome", "video", true, false); var aShown = ("Edge", "", false, true); var aPlain = ("Chrome", "", false, false);
Check(Which("", aSong, aShown) == 1, "What is in front comes before what is heard behind it");
Check(Which("music", aSong, aShown) == 0 && Which("video", aSong, aClip) == 1 && Which("video", aSong, aPlain) == 1, "Music and video are told apart");
Check(Which("spotify", aClip, aSong) == 1 && Which("vlc", aClip, aSong) == -1, "A named program is the only one that counts");
Check(Which("", aSong, aClip) == -2 && Which("", aSong, aPlain) == 0 && Which("") == -1, "Two that play and none in front is a question, one that plays is an answer");
Check(Which("video", aSong) == -1, "A music program is never the video");

// Jumping through Windows, with a made-up player.
(string? Said, int Sent, double At) Jump(string words, double at, double end, bool obeys = true, bool offers = true)
{
    var playerType = app.GetType("DrewOrbit.IWindowsPlayer", true)!; int sent = 0; double now = at;
    object player = Fake(playerType, (m, a) => m.Name switch
    {
        "get_App" => "Edge", "Can" => offers, "get_Times" => ((double, double, double)?)(now, end, 1),
        "Seek" => Sent((double)a![0]!), _ => null
    });
    Task<bool> Sent(double to) { sent++; if (obeys) now = to; return Task.FromResult(true); }
    var type = app.GetType("DrewOrbit.WindowsDevices", true)!;
    object devices = type.GetConstructors(Any | BindingFlags.Instance)[0].Invoke([Fake(app.GetType("DrewOrbit.IWindowsHardware", true)!, (_, _) => null)]);
    var task = (Task<string?>)type.GetMethod("Skip", Any | BindingFlags.Instance)!.Invoke(devices, [player, Call("PlayerJob", "Read", words), CancellationToken.None])!;
    return (task.GetAwaiter().GetResult(), sent, now);
}
Check(Jump("skip 30 seconds", 60, 600) == ("Now at 1:30.", 1, 90), "Skipping says where it is now");
Check(Jump("go back 30 seconds", 10, 600) == ("Now at 0:00.", 1, 0) && Jump("skip 5 minutes", 500, 600) == ("Now at 9:59.", 1, 599), "It stays inside the video");
Check(Jump("go to 20:00 in the video", 10, 600) is ("It is only 10:00 long.", 0, _), "A place behind the end isn't tried");
Check(Jump("skip 30 seconds", 60, 600, false) is ({ } unsure, 1, 60) && unsure.Contains("can’t see"), "A player that doesn't move is not called done, and gets one try");
Check(Jump("skip 30 seconds", 60, 600, true, false) is (null, 0, _), "A player that offers no jumping gets none");

Console.WriteLine(failed == 0 ? "All request rule checks passed." : failed + " failed.");
return failed;

static class Same<T> { public static T Value(T x) => x; public static Func<T> Reader(T x) => () => x; }
public class Answers : DispatchProxy { public Func<MethodInfo, object?[]?, object?> Answer = (_, _) => null; protected override object? Invoke(MethodInfo? m, object?[]? a) => Answer(m!, a); }
