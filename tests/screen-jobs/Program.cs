using System.Drawing;
using System.Reflection;
using System.Runtime.Loader;

// Usage: ScreenJobs <published app folder>
// Requests about several windows, or a window and a screen: what is understood, and what is left alone. Reads words only.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var read = app.GetType("DrewOrbit.ScreenJob", true)!.GetMethod("Read", Any)!;
string Job(string q)
{
    if (read.Invoke(null, [q]) is not { } j) return "none";
    string P(string n) => j.GetType().GetProperty(n, Any)!.GetValue(j)!.ToString()!;
    return P("Kind") + (P("What") == "" ? "" : " " + P("What")) + (P("Screen") == "" ? "" : " @" + P("Screen")) + (P("But") == "" ? "" : " but " + P("But")) + (P("At") == "" ? "" : " at " + P("At"));
}
foreach (var (q, want) in new[] {
    ("minimize everything except this", "Minimize but this"),
    ("Minimize all windows except Chrome.", "Minimize but chrome"),
    ("minimize everything but this window", "Minimize but this"),
    ("can you minimize everything else", "Minimize but this"),
    ("hide all the other windows", "Minimize but this"),
    ("minimize all the windows on the left screen", "Minimize @left screen"),
    ("minimize everything on my right monitor", "Minimize @right monitor"),
    ("close all windows", "Close"),
    ("close everything except Spotify", "Close but spotify"),
    ("close all the other apps", "Close but this"),
    ("close all my open windows on the left screen", "Close @left screen"),
    ("move everything to the main screen", "Gather @main screen"),
    ("bring all my windows to the middle monitor", "Gather @middle monitor"),
    ("move all windows except Discord to the left screen", "Gather @left screen but discord"),
    ("swap these two windows", "Swap"),
    ("swap the windows around", "Swap"),
    ("swap Chrome and Word", "Swap chrome|word"),
    ("Notepad on the left half and Edge on the right half", "Pair notepad|edge"),
    ("put Edge on the right side and Notepad on the left side", "Pair notepad|edge"),
    ("quickly position two windows side by side", "Pair"), ("close all open windows at once", "Close"),
    ("line up my windows side by side", "Pair"),
    ("what's open on my left screen", "List @left screen"),
    ("what windows are open on the right monitor", "List @right monitor"),
    ("which screen is Edge on", "Where edge"),
    ("what monitor is Discord on", "Where discord"),
    ("close the window on the right screen", "OneClose @right screen"),
    ("minimize whatever is on the left monitor", "OneMinimize @left monitor"),
    ("maximize the window on the left screen", "OneMaximize @left screen"),
    ("make the window on the left screen full screen", "OneFull @left screen"),
    ("make this full screen on the left monitor", "Full @left monitor"),
    ("make this fullscreen on my other screen", "Full @other screen"),
    ("put Edge full screen on the right screen", "Full edge @right screen"),
    ("full screen this on the left monitor", "Full @left monitor"),
    ("move this to the left screen and make it full screen", "Full @left screen"),
    ("maximize this on the left screen", "Fill @left screen"),
    ("maximize Chrome on my second monitor", "Fill chrome @second monitor"),
    ("make this fill the whole left screen", "Fill @left screen"),
    ("fill up the entire screen on my external monitor", "Fill @other monitor"),
    ("move this window to the left screen", "Move @left screen"),
    ("put this on the other screen", "Move @other screen"),
    ("throw this over to the screen on the left", "Move @screen on the left"),
    ("drag this over to screen two", "Move @screen two"),
    ("put Notepad on the right screen", "Move notepad @right screen"),
    ("send Edge to the middle screen", "Move edge @middle screen"),
    ("bring Edge over here", "Move edge @here"),
    ("move Spotify to this screen", "Move spotify @here"),
    ("snap this to the right side of the left screen", "Snap @left screen at right"),
    ("put this window in the corner of the right screen", "Snap @right screen at top right"),
    ("put Spotify in the bottom left corner of the right monitor", "Snap spotify @right monitor at bottom left"),
}) Check(Job(q) == want, $"{q} -> {Job(q)}, wanted {want}");
foreach (string q in new[] {
    "minimize everything", "show the desktop", "minimize this", "close this window", "close Chrome", "maximize this", "make this full screen",
    "close all tabs", "close everything except this tab", "close everything but this page", "close all windows except the Gmail tab", "close everything except this video", "close all the other tabs", "delete everything", "select everything", "move everything to the documents folder", "move all files to the left folder",
    "don't close all windows", "why did everything minimize", "how do I swap two windows", "never close everything", "if everything is open close it",
    "swap the first and second words", "swap the title and the picture", "switch windows", "switch to the other window", "go to the next window",
    "put the title on the left half", "put the picture in the corner of the screen", "move the mouse to the right screen", "move the cursor to the left screen",
    "take a screenshot of the left screen", "turn off the left screen", "make the right screen my main display", "open Paint on the left screen",
    "move this to the left", "put this on the right", "move yourself to the left screen", "move GODVIEW to the right screen", "close the program guide",
    "what's on my screen", "what's on the left screen", "read what's on the right screen", "put the captions on the left screen", "make the text full screen on the left monitor",
    "bring it here", "move the button to the right side of the screen", "put your answers on the left screen", "close everything in this folder", "quit",
    "what is the best app for windows", "which app is better", "exchange dollars and euros", "trade Apple and Tesla", "switch Bluetooth and Wi-Fi", "tell Anna to close all windows",
    "write move this to the left screen", "search for move window to other screen", "put a chart on the left half and a table on the right half",
}) Check(Job(q) == "none", $"{q} -> {Job(q)}, wanted none");

// How a screen is called in an answer.
var name = app.GetType("DrewOrbit.Desktop", true)!.GetMethods(Any).First(m => m.Name == "ScreenName" && m.GetParameters().Length == 2);
string Called(int i, params Rectangle[] all) => (string)name.Invoke(null, [all[i], all])!;
Rectangle R(int x, int y = 0, int w = 1920, int h = 1080) => new(x, y, w, h);
Check(Called(0, R(0), R(-1920), R(1920)) == "middle screen", "main one in the middle");
Check(Called(1, R(0), R(-1920), R(1920)) == "left screen", "left of three");
Check(Called(2, R(0), R(-1920, 200), R(1920, -300)) == "right screen", "right of three, not level");
Check(Called(0, R(0), R(1920)) == "left screen", "left of two");
Check(Called(1, R(0), R(0, 1080)) == "display 2", "one above the other keeps its number");
Check(Called(0, R(0)) == "screen", "the only screen");

// A question before closing names every window.
var names = app.GetType("DrewOrbit.Desktop", true)!.GetMethod("Names", Any)!;
string[] seven = ["Word", "Excel", "Edge", "Edge", "Paint", "Notepad", "Spotify", "Discord"];
Check((string)names.Invoke(null, [seven, true])! == "Word, Excel, 2 Edge windows, Paint, Notepad, Spotify and Discord", "every window is named");
Check(((string)names.Invoke(null, [seven, false])!).EndsWith("and 3 more"), "a report may be short");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
