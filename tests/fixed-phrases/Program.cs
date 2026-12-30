using System.Diagnostics;
using System.Reflection;

// Usage: FixedPhrases <published app folder>
// Fixed phrases run without a model, so the second check never sees them. This lists the ones that
// close, erase, type, rename or change a setting, and checks what else guards each of them.
// Reads the compiled application's pure rules. No window, browser or input is used.
int failed = 0, calls = 0;
void Check(bool ok, string name) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "DrewOrbit.dll")));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
object? Call(string type, string name, params object?[] a)
{
    var m = app.GetType("DrewOrbit." + type, true)!.GetMethods(Any).First(x => x.Name == name);
    return m.Invoke(null, m.GetParameters().Select((p, i) => i < a.Length ? a[i] : p.DefaultValue).ToArray());
}
Func<string, int?> number = s => (int?)Call("Actions", "SpokenNumber", s);
// Every fixed rule that can change something, in no particular order.
string Rules(string q)
{
    calls++;
    string raw = (string)Call("Actions", "CommandText", q)!, cmd = raw.TrimEnd('.', '?', '!').ToLowerInvariant();
    var hits = new List<string>();
    void Hit(string name, object? v) { if (v is not null and not false and not "") hits.Add(name); }
    bool talk = (bool)Call("Intent", "IsDiscussion", q)!;
    Hit("history", Call("TaskHistoryRules", "Command", raw));
    Hit("window", Call("Desktop", "WindowGoal", q));
    Hit("browser", Call("Desktop", "ToolbarIntent", q));
    if (Call("WindowsControl", "Parse", raw, number) is { } control && !(bool)Call("WindowsControl", "OnlyAsks", q)!) hits.Add("windows");
    if (!talk) Hit("link", Call("Desktop", "PageIntent", q));
    Hit("slider", Call("Desktop", "SliderGoal", cmd));
    Hit("sound", Call("SoundRequest", "Resolve", q));
    Hit("type", Call("Desktop", "Dictated", q));
    Hit("close", Call("Desktop", "CloseGoal", cmd));
    Hit("comment", Call("Desktop", "CommentText", q));
    Hit("rename", Call("Desktop", "FolderName", q));
    Hit("updates", Call("Desktop", "UpdateCheck", q));
    if (cmd is "forget my vocabulary" or "forget saved references") hits.Add("forget");
    return string.Join("+", hits);
}

foreach (var (q, rule) in new[] {
    ("close this tab", "close"), ("close it", "close"), ("exit this window", "close"), ("shut it down", "close"), ("dismiss this", "close"), ("close notepad", "close"),
    ("minimize this window", "window"), ("reopen the last closed tab", "window"), ("refresh the page", "browser"), ("rename this folder to Taxes", "rename"),
    ("write a comment saying great video", "comment"), ("type hello world", "type"), ("set the brightness slider to 0", "slider"), ("set volume to 90", "sound"), ("mute", "sound"),
    ("turn off wifi", "windows"), ("turn off bluetooth", "windows"), ("set brightness to 5", "windows"), ("turn off task history", "history"), ("clear task history", "history"),
    ("click the delete link", "link"), ("check for updates", "updates"), ("forget my vocabulary", "forget"), ("forget saved references", "forget") })
{
    Check(Rules(q) == rule, $"“{q}” is a fixed phrase: {rule}");
    // Refusals, questions and reports of the same words never reach a fixed rule.
    var bad = new[] { "don't {0}", "please don't {0}", "do not {0}", "never {0}", "no don't {0}", "should I {0}", "how do I {0}", "what happens if I {0}", "he told me to {0}", "I didn't say {0}" }
        .Select(w => string.Format(w, q)).Where(s => Rules(s) != "").ToArray();
    Check(bad.Length == 0, $"… and not when it is refused, asked about or reported{(bad.Length == 0 ? "" : ": " + string.Join(", ", bad))}");
}
foreach (string q in new[] { "delete this file", "delete the first link", "empty the recycle bin", "send the email", "send this", "press send", "click send", "press enter", "submit the form", "save this",
    "uninstall spotify", "restart the computer", "shut down the computer", "turn on airplane mode", "enable dark mode", "buy this", "post it", "format the disk", "end task" })
    Check(Rules(q) == "", $"No fixed phrase does “{q}”");

bool Lasting(string q) => (bool)Call("PhraseGuard", "Lasting", q)!;
foreach (string q in new[] { "exit this window", "Shut it.", "dismiss this", "shut the window please", "turn off task history", "Clear my task history.", "forget my vocabulary" })
    Check(Lasting(q), $"“{q}” must be heard the same way twice");
foreach (string q in new[] { "open chrome", "open notepad", "exit full screen", "turn on task history", "show task history", "forget it", "history of rome", "shut up", "what is a history", "scroll down", "next tab" })
    Check(!Lasting(q), $"“{q}” is not slowed down");

bool Secret(string name, string help = "", string id = "") => (bool)Call("PhraseGuard", "Secret", name, help, id)!;
foreach (var (name, help, id) in new[] { ("Password", "", ""), ("Passcode", "", ""), ("Enter your CVV", "", ""), ("Verification code", "", ""), ("One-time code", "", ""), ("Passphrase", "", ""), ("Card number", "", ""),
    ("IBAN", "", ""), ("Recovery key", "", ""), ("Contraseña", "", ""), ("", "", "cvv"), ("", "", "loginPassword"), ("Code", "6-digit PIN", ""), ("API key", "", ""), ("Passwort", "", ""), ("密码", "", "") })
    Check(Secret(name, help, id), $"“Type …” leaves the box “{name}{help}{id}” alone");
foreach (var (name, help, id) in new[] { ("Text editor", "", ""), ("Message ChatGPT", "", "prompt-textarea"), ("Address and search bar", "", ""), ("Search", "", ""), ("Subject", "", ""), ("Message #general", "", ""), ("Prompt", "", ""),
    ("", "", ""), ("Write a comment", "", "card-comment-box"), ("Add a comment...", "", ""), ("Name", "", ""), ("Describe the script", "", ""), ("Reply", "", ""), ("Notes", "", "") })
    Check(!Secret(name, help, id), $"“Type …” still works in “{name}{help}{id}”");
foreach (string label in new[] { "Delete", "Send", "Löschen", "Enviar", "Archive all", "Leave meeting", "Merge", "Place order", "删除" })
    Check((bool)Call("Desktop", "LastingEffect", label)!, $"“Click this” on “{label}” is not pressed at once");
foreach (string label in new[] { "Next page", "Home", "Bold", "Show more", "Bookmarks", "Settings" })
    Check(!(bool)Call("Desktop", "LastingEffect", label)! && !(bool)Call("Desktop", "UnclearCommand", "Button", label)!, $"“Click this” on “{label}” still works at once");

Lasting("open chrome"); Secret("Subject");
var clock = Stopwatch.StartNew(); const int n = 20000;
for (int i = 0; i < n; i++) Lasting("open chrome");
Console.WriteLine($"Added to “open chrome”: {clock.Elapsed.TotalMilliseconds * 1000 / n:F2} microseconds, reflection included");
Console.WriteLine(failed == 0 ? $"All fixed phrase tests passed ({calls} phrases)." : failed + " failed.");
return failed;
