using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;

// Usage: own-words <built app folder>
// Every row of the settings panel must also work in words. The rows are read from the source, so a new row without words fails here.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string name) => app.GetType("DrewOrbit." + name, true)!;
object? Call(string type, string name, params object?[] a) => T(type).GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == a.Length && m.GetParameters().Zip(a).All(p => p.Second == null || p.First.ParameterType.IsInstanceOfType(p.Second))).Invoke(null, a);
object? Part(object? o, string name) => o?.GetType().GetProperty(name, Own)?.GetValue(o);
object New(string type, params object?[] a) => T(type).GetConstructors(Own).First(c => c.GetParameters().Length == a.Length).Invoke(a);
object With(object o, string name, object? value) { o.GetType().GetProperty(name, Own)!.SetValue(o, value); return o; }

// 1. The natural phrases.
string[] switches = ["Aloud", "Cue", "KeepListening", "GlowMoves", "LessMotion", "WindowsMotion", "Orb", "Light", "OnTop", "KeepTimers", "AskFirst", "Memory", "LargeModel", "Glow"];
string Short(string said)
{
    if (Call("ChangeByVoice", "Read", said) is not { } c) return "-";
    string part = Part(c, "Part")!.ToString()!;
    if (switches.Contains(part)) return part + ((bool)Part(c, "On")! ? " on" : " off");
    if (Part(c, "Level") is int level) return part + " =" + level;
    int step = (int)Part(c, "Step")!;
    return step != 0 ? part + " " + step : (part + " " + Part(c, "Name")).Trim();
}
var phrases = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "phrases.tsv")).Select(l => l.Split('\t')).Where(l => l.Length > 1).ToArray();
foreach (var line in phrases) { string got = Short(line[0]); Check(got == line[1], $"“{line[0]}”: wanted {line[1]}, got {got}"); }

// 2. The rows, from the source.
string root = AppContext.BaseDirectory;
while (!File.Exists(Path.Combine(root, "src", "SettingsPanelTurn.cs"))) root = Path.GetDirectoryName(root)!;
string source = File.ReadAllText(Path.Combine(root, "src", "SettingsPanelTurn.cs"));
source = source[source.IndexOf("SettingsPage[] PanelPages()")..source.IndexOf("return all;")];
var rows = new List<(object Row, string Kind, string Name, string Words)>();
var starts = Regex.Matches(source, @"new (\w+Row)\(""([^""]+)""");
for (int i = 0; i < starts.Count; i++)
{
    string piece = source[starts[i].Index..(i + 1 < starts.Count ? starts[i + 1].Index : source.Length)], kind = starts[i].Groups[1].Value, name = starts[i].Groups[2].Value;
    string words = Regex.Match(piece, @"\bWords=""([^""]*)""").Groups[1].Value;
    object row = kind switch
    {
        "SwitchRow" => New(kind, name, null, null, ""),
        "SliderRow" => name.Contains("size", StringComparison.OrdinalIgnoreCase)
            ? New(kind, name, 0d, 4d, 1d, (Func<double, string>)(v => new[] { "Small", "Normal", "Big", "Bigger", "Biggest" }[(int)v]), null, null, null)
            : New(kind, name, name == "Talking volume" ? 10d : .25, name == "Talking volume" ? 100d : 2d, name == "Talking volume" ? 5d : .05, (Func<double, string>)(v => v.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture)), null, null, null),
        "ChoiceRow" => New(kind, name, new[] { "Slow", "Normal", "Fast", "Instant" }, null, null, ""),
        "ListRow" => New(kind, name, null, null, null, ""),
        "ButtonRow" => New(kind, name, null, null, "", false),
        "KeysRow" => New(kind, name, null, null, null, ""),
        "WordsRow" => New(kind, name, "", 160, null, null, null, ""),
        _ => throw new Exception(kind)
    };
    rows.Add((With(row, "Words", words), kind, name, words));
}
foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(root, "src", "NewParts.cs")), @"^\s+Add\(""([^""]+)"",""(?:[^""])+"",""([^""]*)"",", RegexOptions.Multiline))
    rows.Add((With(New("SwitchRow", m.Groups[1].Value, null, null, ""), "Words", m.Groups[2].Value), "SwitchRow", m.Groups[1].Value, m.Groups[2].Value));
Check(rows.Count > 30, $"the rows were found: {rows.Count}");
Type pickType = T("LookPick"), kindType = T("LookPicks");
object Kind(string name, string words, bool play, params string[] ids)
{
    var all = Array.CreateInstance(pickType, ids.Length);
    for (int i = 0; i < ids.Length; i++) all.SetValue(New("LookPick", i.ToString(), ids[i].Split('/')[0], "", null, ids[i].Contains('/') ? ids[i].Split('/')[1] : "", "", ""), i);
    var get = System.Linq.Expressions.Expression.Lambda(typeof(Func<>).MakeGenericType(all.GetType()), System.Linq.Expressions.Expression.Constant(all)).Compile();
    object kind = New("LookPicks", name, words, get, null, null);
    if (play) With(kind, "Play", (Action<string>)(_ => { }));
    return New("PicksRow", kind);
}
rows.Add((Kind("Orb", "orbs?(?: design| style)?", false, "Original", "Vortex", "Möbius", "Infinity", "Jellyfish/jelly", "The eye/eye|iris"), "PicksRow", "Orb", ""));
rows.Add((Kind("Opening", "openings?(?: animation)?|start animation|intro", true, "The rings", "Curtain", "None"), "PicksRow", "Opening", ""));
rows.Add((Kind("Menu style", "menu styles?|menu", false, "Glass", "Plain"), "PicksRow", "Menu style", ""));
var list = Array.CreateInstance(T("SettingRow"), rows.Count);
for (int i = 0; i < rows.Count; i++) list.SetValue(rows[i].Row, i);

string Read(string said)
{
    if (T("OwnWords").GetMethod("Read", Any)!.Invoke(null, [said, list]) is not { } a) return "-";
    string text = (string)Part(Part(a, "Row"), "Name")!;
    if (Part(a, "On") is bool on) text += on ? " on" : " off";
    if (Part(a, "Value") is string v) text += " =" + v;
    if (Part(a, "Number") is double n) text += " =" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    if ((int)Part(a, "Step")! is not 0 and var step) text += step > 0 ? " up" : " down";
    return text + ((bool)Part(a, "Play")! ? " play" : "") + ((bool)Part(a, "Next")! ? " next" : "");
}
void Says(string said, string want) { string got = Read(said); Check(got == want, $"“{said}”: wanted {want}, got {got}"); }

// 3. Every row by the name that stands on the panel.
foreach (var (_, kind, name, _) in rows)
{
    string low = char.ToLowerInvariant(name[0]) + name[1..];
    switch (kind)
    {
        case "SwitchRow": Says($"turn on {low}", name + " on"); Says($"Please turn {low} off.", name + " off"); break;
        case "SliderRow": Says($"increase the {low}", name + " up"); Says($"turn down your {low}", name + " down"); break;
        case "ChoiceRow": Says($"set the {low} to fast", name + " =Fast"); break;
        case "ButtonRow": Says(Regex.IsMatch(name, "^(Hear|Test|Hide|Quit) ") ? name : "open " + low, name); break;
        case "WordsRow": Says($"set {low} to Keep it brief", name + " =Keep it brief"); Says("clear " + low, name + " ="); break;
        case "ListRow": Check(phrases.Any(p => p[1].StartsWith(name + " ")), name + " has natural phrases"); break;
        case "KeysRow": Check(Short("change your shortcut") == "Open shortcut", "the shortcut opens its page"); break;
    }
}
// 4. How people say it.
foreach (var (said, want) in new[] {
    ("turn on editing text", "Edit text by talking on"), ("can you turn off text editing", "Edit text by talking off"), ("turn on dragging", "Drag, draw and longer jobs on"),
    ("enable longer jobs please", "Drag, draw and longer jobs on"), ("turn on watching for things", "Watch for something on"), ("switch before and after on", "Show before and after on"),
    ("turn off the glow", "Glow while listening off"), ("turn on reduced motion", "Less motion on"), ("make the answer text bigger", "Answer size up"), ("set the answer size to biggest", "Answer size =4"),
    ("set the talking speed to 1.2", "Talking speed =1.2"), ("set talking volume to fifty percent", "Talking volume =50"), ("set your mouse speed to slow", "Pointer speed =Slow"),
    ("change the orb to vortex", "Orb =1"), ("use the mobius orb", "Orb =2"), ("use the jellyfish orb", "Orb =4"), ("use the jelly orb", "Orb =4"), ("use the eye orb", "Orb =5"), ("next orb", "Orb next"), ("change your orb", "Orb next"), ("show me another orb", "Orb next"),
    ("play the opening", "Opening play"), ("play the rings opening", "Opening =0 play"), ("use the curtain opening", "Opening =1"), ("change the opening to none", "Opening =2"), ("switch the menu style to glass", "Menu style =0"),
    ("let me hear your voice", "Hear this voice"), ("open the memory window", "Memory"), ("check for updates", "-"), ("check for Godview updates", "Godview updates"), ("start the microphone test", "Test how well it hears you") }) Says(said, want);
// 5. What must be left alone.
foreach (string said in new[] { "stop drawing", "stop watching", "play the rings", "play curtain", "show me infinity", "change the opening", "change the menu", "change the circle to red", "open the look", "open original",
    "turn on the lights", "turn off the volume", "turn on bluetooth", "turn up the volume", "make it bigger", "set the size to 12", "use the plain text", "switch to glass", "delete the opening", "open Chrome",
    "what does the glow do", "how do I turn on less motion", "don't turn on less motion", "turn on less motion and open Chrome", "make the text bigger", "set the talking speed to 9", "set talking volume to -50", "change the voice in this text", "write “turn on less motion”" }) Says(said, "-");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed;
