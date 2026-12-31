// Usage: first-minute <built app> [--read file]. On Linux, WINDOWS_DESKTOP_DLLS names the Windows desktop assemblies.
// What a new person says in the first minute, and what the first lines on the screen say. No window, no microphone, no model.
var app = new App(args[0], Environment.GetEnvironmentVariable("WINDOWS_DESKTOP_DLLS"));
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string Topic(string q, bool fresh = true) => app.Call("AboutMe", "Read", q, fresh)!.ToString()!;
string Route(string q, bool fresh = true) => Topic(q, fresh) is var t && t != "None" ? t : app.Is("Intent", "MicCheck", q) ? "Heard" : app.Call("AbilityQuestion", "Read", q, false) != null ? "Abilities" : "-";
if (args.Length > 2)
{
    foreach (string q in File.ReadLines(args[2]).Where(l => l.Length > 0)) if (args[1] == "--read" || Topic(q, args[1] == "--fresh") != "None") Console.WriteLine($"{Route(q, args[1] != "--later"),-10} {q}");
    return 0;
}
foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "said.txt")).Where(l => l.Contains('\t')))
{
    var p = line.Split('\t');
    Check(Route(p[1], p[0][0] != '=') == p[0].TrimStart('='), $"“{p[1]}” should be {p[0]}, got {Route(p[1], p[0][0] != '=')}");
}
var me = app.T("MeNow"); var topics = app.T("AboutMe+Topic");
string Say(string topic, params bool[] f) => app.Text("AboutMe", "Answer", Enum.Parse(topics, topic), Activator.CreateInstance(me, f.Cast<object>().ToArray()));
bool[] rest = [false, false, true, false, false, false, false], on = [true, false, true, false, false, false, false], sleep = [true, true, true, false, false, false, false], online = [false, false, true, true, false, false, false], none = [false, false, true, false, true, false, false], once = [false, false, false, false, false, false, false], history = [false, false, true, false, false, true, false], sees = [false, false, true, true, false, false, true];
foreach (string t in Enum.GetNames(topics).Where(t => t != "None"))
    foreach (var f in new[] { rest, on, sleep, online, none, once, history, sees }) Check(Say(t, f) is { Length: > 10 and < 330 } s && !s.Contains("  "), t + " has an answer");
Check(Say("Listens", rest).StartsWith("No.") && Say("Listens", on).Contains("on right now") && Say("Listens", sleep).Contains("wake up"), "The microphone answer is what is true now");
Check(Say("Records", online).Contains("can go to that service") && !Say("Records", rest).Contains("service") && Say("Records", sees).Contains("window you ask about") && !Say("Records", online).Contains("window") && Say("Records", rest).Contains("ask me to remember") && Say("Records", history).Contains("task history"), "It says where words go");
Check(Say("Sees", rest).StartsWith("I look at your screen when you ask for something") && Say("Sees", sees).Contains("online AI") && !Say("Sees", online).Contains("online AI"), "It says when it looks");
Check(Say("Offline", rest).Contains("without the internet") && Say("Offline", online).Contains("needs it too"), "Internet");
Check(Say("Free", online).Contains("may charge") && !Say("Free", rest).Contains("charge"), "Cost of an online AI is named");
Check(Say("Press", once).Contains("each time") && Say("Press", rest).Contains("stays on") && Say("Press", on).Contains("just talk"), "How to talk follows the setting");
Check(Say("Questions", none).Contains("once my AI") && Say("Setup", none).Contains("download"), "Without the AI model it says so");
Check(app.Is("StopRequest", "Is", "stop"), "“Stop” works as the answer says");
Console.WriteLine($"{passed} passed, {failed} failed"); return failed == 0 ? 0 : 1;
