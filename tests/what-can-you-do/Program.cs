using System.Reflection;
using System.Runtime.Loader;

// Usage: WhatCanYouDo <published app folder> [file with one request per line]
// Reads the compiled application's one list of abilities against its real rules. No window or input is used.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "DrewOrbit.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string name) => app.GetType("DrewOrbit." + name, true)!;
object? Call(string type, string name, params object?[] a) => T(type).GetMethod(name, Any)!.Invoke(null, a);
object? Part(object? o, string name) => o?.GetType().GetProperty(name, Own)?.GetValue(o);
object Where(string name) => Enum.Parse(T("Place"), name);
string[] places = Enum.GetNames(T("Place"));
var all = ((Array)T("Abilities").GetField("All", Any)!.GetValue(null)!).Cast<object>().ToArray();
string Say(object a) => (string)Part(a, "Say")!;
var works = T("Ability").GetMethod("Works", Own)!;

// New parts are off until the person turns them on, and then their examples are not offered.
var newWatch = T("NewParts").GetField("Watch", Any)!;
object watchExample = all.Single(a => Say(a) == "tell me when the download is done");
Check(works.Invoke(watchExample, null) is false, "Watching is not offered while it is off");
newWatch.SetValue(null, true);

// Every example must be accepted by the rule that will handle it.
var elsewhere = new HashSet<string>();
foreach (var a in all)
{
    try { Check(works.Invoke(a, null) is true, $"“{Say(a)}” is accepted by its own rule"); }
    catch (TargetInvocationException e)
    {
        Exception inner = e; while (inner.InnerException != null) inner = inner.InnerException;
        // Three rules need Windows itself. Anywhere else this says so instead of passing.
        if (!OperatingSystem.IsWindows() && inner is FileNotFoundException or PlatformNotSupportedException) { elsewhere.Add(Say(a)); Console.WriteLine($"SKIP “{Say(a)}” can only be read on Windows ({inner.GetType().Name})"); }
        else Check(false, $"“{Say(a)}” threw {inner.Message}");
    }
}
Check(elsewhere.IsSubsetOf(new[] { "scroll down", "show numbers", "open Downloads" }), "No other example needs Windows to be read");
Check(all.Select(Say).Distinct().Count() == all.Length, "No example is listed twice");
Check(all.All(a => Say(a).Length <= 40), "Every example fits on one line of the card");

string[] Examples(string place, bool auto, int page = 0) => (string[])Call("Abilities", "Examples", Where(place), auto, page)!;
string home(string say) => Part(all.Single(a => Say(a) == say), "Where")!.ToString()!;
foreach (string place in places)
    foreach (bool auto in new[] { true, false })
        for (int page = 0; page < 9; page++)
        {
            var list = Examples(place, auto, page);
            bool fits = list.All(s => home(s) == "Anywhere" || home(s) == place || home(s) == "Browser" && place == "YouTube");
            bool allowed = auto || list.All(s => Part(all.Single(a => Say(a) == s), "Auto") is false);
            Check(list.Length is >= 3 and <= 5 && list.Distinct().Count() == list.Length && fits && allowed, $"{place}, automatic {auto}, page {page + 1}: {string.Join(" | ", list)}");
        }
foreach (string place in places.Where(p => p is "YouTube" or "Browser" or "Text"))
    Check(Examples(place, true).Count(s => home(s) == place) >= 3, $"{place} starts with its own examples");
Check(!Examples("Browser", true).SequenceEqual(Examples("Browser", true, 1)), "Asking again shows other examples");

// The question itself.
string? Ask(string q, bool shown = false) => Call("AbilityQuestion", "Read", q, shown) is { } r ? (Part(r, "Where")?.ToString() ?? "here") + (Part(r, "More") is true ? " more" : "") : null;
foreach (var (q, want) in new[] { ("what can you do?", "here"), ("What can I say here?", "here"), ("hey godview, what can you do", "here"), ("so what can I ask you", "here"), ("what else can you do", "here more"),
    ("what can you do on YouTube?", "YouTube"), ("what can I say in Word", "Text"), ("what can you do with my files", "Files"), ("what can you do in Google Chrome", "Browser"), ("what can you do on this page", "here"),
    ("what commands do you know?", "here"), ("help", "here"), ("can you help", null!), ("show me some examples", "here"), ("tell me what you can do", "here"), ("how do I use you", "here"), ("what can you do on my computer", "Anywhere"),
    ("what are you able to do", "here"), ("what can you do for me", "here"), ("what things can you do", "here"), ("could you tell me what I can say", "here") })
    Check(Ask(q) == want, $"“{q}” reads as {want ?? "something else"}, got {Ask(q) ?? "nothing"}");
foreach (string q in new[] { "what can you do in Paris", "what can I do about my back pain", "what can I say to my boss", "what can you see here", "help me write an email", "what can you do about the slow internet", "what else", "more", "show me more", "what can you do if it rains",
    "what can I say in my speech", "give me some ideas for dinner", "show me examples of haiku", "what do you think", "what can a dog do", "what can I ask my doctor", "anything else" })
    Check(Ask(q) == null, $"“{q}” is a different question, got {Ask(q) ?? "nothing"}");
foreach (string q in new[] { "what else?", "more examples please", "show me more", "anything else" }) Check(Ask(q, true)?.EndsWith(" more") == true, $"“{q}” right after the card asks for more");
foreach (var a in all) Check(Ask(Say(a), true) == null, $"“{Say(a)}” does not open the card");

// The closest thing. "certain" means a control step already failed. Otherwise a chat answer may be better.
string? Near(string q, string place, bool certain, bool auto = true) => Call("Abilities", "Closest", q, Where(place), auto, certain) is { } a ? Say(a) : null;
bool windows = OperatingSystem.IsWindows();
foreach (var (q, place, want) in new[] { ("crank the audio way up to eleven", "Anywhere", "turn the volume down a little"), ("record my screen", "Anywhere", "take a screenshot"), ("pair my headphones", "Anywhere", "open Bluetooth settings"),
    ("dim the monitor", "Anywhere", "open display settings"), ("wake me with an alarm at dawn", "Anywhere", "set a timer for five minutes"), ("hunt down that spreadsheet from Bob", "Anywhere", "find the PDF I downloaded yesterday"),
    ("shrink all the windows except one", "Anywhere", "minimize this window"), ("repair the network adapter", "Anywhere", "my internet is not working"), ("replace my wallpaper with a beach", "Anywhere", "open background settings"),
    ("add a tab group", "Browser", "open a new tab"), ("freeze the playback", "YouTube", "pause the video") })
    Check(Near(q, place, false) == want, $"“{q}” is closest to “{want}”, got “{Near(q, place, false)}”");
foreach (var (q, place, want) in new[] { ("highlight the first paragraph of text", "Text", "select all"), ("click the blue link", "Browser", windows ? "show numbers" : "open the second link"), ("tell me once the upload is done", "Anywhere", "tell me when Done appears") })
    Check(Near(q, place, true) == want, $"After a failed step, “{q}” is closest to “{want}”, got “{Near(q, place, true)}”");
Check(Near("add a tab group", "Text", false) != "open a new tab", "A browser example is not suggested in Word");
Check(Near("crank the audio way up to eleven", "Anywhere", false, false) == null, "Nothing that needs automatic actions is suggested while they are off");
foreach (string q in new[] { "tell me a story about a mouse", "what is a file system", "write a poem about windows", "why is my volume so low?", "how do I record my screen", "don't touch the volume", "do you like music", "put these words in order", "update the planner", "remind you of anyone", "make the sound of a cow",
    "I closed the window", "who invented the timer", "the alarm went off this morning", "explain bluetooth", "set the table", "let me know what you think", "hello", "change the ending to something happier", "thanks" })
    Check(Near(q, "Anywhere", false) == null, $"“{q}” stays a conversation, got “{Near(q, "Anywhere", false)}”");

// A suggestion is words only.
var volume = all.Single(a => Say(a) == "mute the sound");
string sentence = (string)Call("Abilities", "NotSure", volume)!;
Check(sentence.Contains("“mute the sound”") && !sentence.Contains('?') && sentence.Contains('\n'), "A suggestion names the words to say, asks nothing and opens the card");
Check(((string)Call("Abilities", "SayIt", volume)!).StartsWith("I only suggested it"), "A yes gets the words again, not the action");
Check(((string)T("Actions").GetProperty("Help", Any)!.GetValue(null)!).Contains("“" + Examples("Anywhere", true)[0] + "”"), "The old help text comes from the same list");

if (args.Length > 1)
    foreach (string q in File.ReadLines(args[1]).Where(l => l.Trim().Length > 0))
    {
        if (Ask(q) is string asked) Console.WriteLine($"ASK\t{q}\t{asked}");
        foreach (string place in new[] { "Anywhere", "Browser" }) if (Near(q, place, false) is string near) Console.WriteLine($"NEAR {place}\t{q}\t{near}");
    }
Console.WriteLine($"{passed} passed, {failed} failed" + (elsewhere.Count > 0 ? $", {elsewhere.Count} only on Windows" : ""));
return failed == 0 ? 0 : 1;
