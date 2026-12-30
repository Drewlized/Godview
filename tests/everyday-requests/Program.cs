using System.Reflection;
using System.Runtime.Loader;

// Usage: EverydayRequests <published app folder>
// Reads the compiled application's pure rules for everyday requests. No window, clipboard or input is used.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "DrewOrbit.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
object? Call(string type, string name, params object?[] a)
{
    var m = app.GetType("DrewOrbit." + type, true)!.GetMethods(Any).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == a.Length);
    try { return m == null ? "missing " + name : m.Invoke(null, a); }
    catch (TargetInvocationException e) { return "threw " + e.InnerException!.Message; }
}
string Spoken(string q) => (string)Call("SpokenSites", "Normalize", Call("Desktop", "FluentAction", q))!;
string Command(string q) => ((string)Call("Actions", "CommandText", Spoken(q))!).TrimEnd('.', '?', '!').ToLowerInvariant();
object? Part(object? o, string name) => o?.GetType().GetProperty(name)?.GetValue(o);
(string Text, string Button)? Plan(string q)
{
    var m = app.GetType("DrewOrbit.Actions")!.GetMethod("Plan", Any)!;
    var given = m.GetParameters().Select((p, i) => i == 0 ? Spoken(q) : p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
    return m.Invoke(null, given) is { } r ? ((string)Part(r, "Text")!, Part(r, "Button") as string ?? "") : null;
}

// Copying: words that name something on screen never replace the clipboard with themselves.
foreach (string q in new[] { "copy the email address", "copy everything", "copy it all", "copy this file", "copy the second paragraph", "copy that link", "copy my address", "copy all of it", "copy the phone number from this page", "copy the error message" })
    Check(Plan(q) is { Button: "" } p && p.Text.StartsWith("Select it first"), $"“{q}” does not copy its own words");
foreach (string q in new[] { "copy hello world", "copy meet me at five", "copy the quick brown fox jumps over the lazy dog" })
    Check(Plan(q) is { Button: "Copy" } p && p.Text.EndsWith(q[5..]), $"“{q}” still copies those words");

// A search or a title may contain "how to" or "don't".
bool Talk(string q) => Call("Intent", "IsDiscussion", Spoken(q)) is true;
foreach (string q in new[] { "google how to boil an egg", "search the web for how to tie a tie", "search for how do I reset my router", "can you google why is the sky blue", "play don't stop me now on youtube", "play how to save a life", "put on don't worry be happy" })
    Check(!Talk(q), $"“{q}” is a request");
foreach (string q in new[] { "don't google that", "how do I google something", "don't play music", "search for cats, but don't open anything", "google it if I say so", "should I google it", "don't search the web for how to boil an egg", "how to play guitar", "play it, no, don't play it" })
    Check(Talk(q), $"“{q}” is not a request");

// Opening something on a screen that has no window yet.
string? There(string q) { string cmd = Command(q), local = (string)Call("Desktop", "RemoveDisplay", cmd)!; return cmd == local ? "no screen" : Call("Intent", "OnDisplay", local) as string; }
Check(There("open Downloads on the left screen") == "Downloads", "Downloads opens on an empty screen");
Check(There("open my documents folder on the right monitor") == "Documents", "Documents opens on an empty screen");
Check(There("show file explorer on the left screen") == "File Explorer", "File Explorer opens on an empty screen");
Check(There("open the second tab on the left screen") == null, "A tab is not an app to open");
Check(There("close Downloads on the left screen") == null, "Closing is not opening");

// Windows by app name.
string Named(string q) => Call("Desktop", "NamedWindowGoal", Spoken(q)) is { } g ? g is string s ? s : $"{Part(g, "Kind")} {Part(g, "App")}{(Part(g, "Display") is string d ? " > " + d : "")}" : "";
foreach (var (q, want) in new[] {
    ("move Spotify to my other screen", "move spotify > other screen"), ("put Word on the left monitor", "move word > left monitor"),
    ("minimize Spotify", "minimize spotify"), ("can you maximize Google Chrome please", "maximize google chrome"), ("restore Excel", "restore excel"),
    ("close Word", "close word"), ("quit Discord", "close discord"), ("exit out of Spotify", "close spotify"), ("bring Teams to the front", "show teams"),
    ("close the Discord app", "close discord") })
    Check(Named(q) == want, $"“{q}” reads as {want}, got “{Named(q)}”");
foreach (string q in new[] { "close it", "close this", "close this window", "minimize this", "close all windows", "close everything", "close Word and Excel", "don't close Word", "how do I close Word", "should I close Word",
    "close every tab", "close the second tab", "close the downloads folder", "shut down", "shut down the pc", "exit full screen", "minimize everything except Word", "close the browser", "move it to the left screen", "move the file to the desktop", "she said \"close Word\"", "close Word if it is frozen" })
    Check(Named(q) == "", $"“{q}” names no single app, got “{Named(q)}”");

bool Names(string app2, string process, string title, string type = "", bool browser = false) => Call("AppWindows", "NamesWindow", app2, process, title, type, browser) is bool b ? b : throw new Exception("NamesWindow did not run");
Check(Names("word", "winword", "Letter - Word"), "Word is found by its program");
Check(!Names("word", "chrome", "Letter - Word", browser: true), "A web page titled “… - Word” is not Word");
Check(!Names("word", "notepad", "word - Notepad"), "A note called word is not Word");
Check(Names("spotify", "spotify", "Artist - Song"), "An app is found by its program name");
Check(!Names("spotify", "chrome", "Playlist - Spotify", browser: true), "A web page is not the Spotify app");
Check(!Names("file explorer", "explorer", "Program Manager", "Progman") && Names("file explorer", "explorer", "Downloads", "CabinetWClass"), "The desktop is not a File Explorer window");
Check(Call("Desktop", "CloseQuestion", "Word", 1, false) is "Close Word?", "Closing asks by name");
Check(Call("Desktop", "CloseQuestion", "Google Chrome", 2, true) is string c2 && c2.Contains("2 are open") && c2.Contains("All tabs"), "Closing a browser says how many windows and that its tabs close");

// A new tab.
bool Tab(string q) => Call("Desktop", "NewTabGoal", Spoken(q)) is true;
foreach (string q in new[] { "open a new tab", "new tab", "open another tab", "can you open a new tab please", "give me a blank tab", "open one more tab" })
    Check(Tab(q), $"“{q}” opens a new tab");
foreach (string q in new[] { "how do I open a new tab", "don't open a new tab", "open the second tab", "open this link in a new tab", "close the new tab", "go to another tab", "open youtube in a new tab" })
    Check(!Tab(q), $"“{q}” does not open an empty tab");

Console.WriteLine($"Everyday request checks: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
