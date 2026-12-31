using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;

// Usage: own-settings <published app folder> [--corpus <file with one request per line> | --microphone]
// Reads the compiled application's own rules for changing itself and for the first start. Only --microphone changes something: the level, and back.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string name) => app.GetType("DrewOrbit." + name, true)!;
object? Call(string type, string name, params object?[] a) => T(type).GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == a.Length && m.GetParameters().Zip(a).All(p => p.Second == null || p.First.ParameterType.IsInstanceOfType(p.Second))).Invoke(null, a);
object? Part(object? o, string name) => o?.GetType().GetProperty(name, Own)?.GetValue(o);
object? Ask(object o, string name, params object?[] a) => o.GetType().GetMethods(Own).First(m => m.Name == name && m.GetParameters().Length == a.Length && m.GetParameters().Zip(a).All(p => p.Second == null || p.First.ParameterType.IsInstanceOfType(p.Second) )).Invoke(o, a);
object New(string type, params object?[] a) => Activator.CreateInstance(T(type), Own, null, a, null)!;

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
// Windows with a recording device, a virtual one is fine: the real level goes down, and exactly back.
if (args.Length > 1 && args[1] == "--microphone")
{
    float? Exact(string id) => (float?)Call("WindowsMicrophone", "Exact", id);
    bool Write(string id, float level) => (bool)Call("WindowsMicrophone", "Write", id, level)!;
    string? id = (string?)Call("WindowsMicrophone", "DefaultId");
    if (id == null || Exact(id) is not float was) { Console.WriteLine("Windows names no microphone with a level, so nothing was tried."); return 1; }
    try
    {
        Check(Write(id, .8f) && Exact(id) is > .77f and < .83f, "it can be set to 80%");
        int down = (int)Call("MicLevel", "Down", 80)!;
        Check(Write(id, down / 100f) && Exact(id) is float low && Math.Abs(low * 100 - down) <= 3, $"down to {down}%");
        Check(Exact("") is float same && Math.Abs(same * 100 - down) <= 3, "the default and the named device are the same one");
        Check(Exact("no such device") == null && !Write("no such device", .5f), "a missing device is an honest no");
    }
    finally { Check(Write(id, was) && Exact(id) is float now && Math.Abs(now - was) < .005f, $"back to {was * 100:0.0}%"); }
    Console.WriteLine($"{passed} passed, {failed} failed");
    return failed;
}
if (args.Length > 2 && args[1] == "--corpus")
{
    foreach (string line in File.ReadLines(args[2]).Distinct()) if (Short(line) is not "-" and var read) Console.WriteLine($"{read}\t{line}");
    return 0;
}

foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "phrases.tsv")))
{
    var (said, want) = (line.Split('\t')[0], line.Split('\t')[1]);
    string got = Short(said);
    Check(got == want, $"“{said}”: wanted {want}, got {got}");
    if (want == "-") continue;
    // The turns that come first must not take it, and "stop" must not end the task instead.
    if (want != "Back" && app.GetType("DrewOrbit.PersonalMemory") != null) Check(Call("PersonalMemory", "Parse", said) == null, $"“{said}” is not a memory request");
    Check(!(bool)Call("StopRequest", "Is", said)!, $"“{said}” is not a stop");
}

// Steps and limits.
object Change(string said) => Call("ChangeByVoice", "Read", said)!;
int Loud(int now, string said) => (int)Call("ChangeByVoice", "Loudness", now, Change(said))!;
Check(Loud(100, "talk quieter") == 80 && Loud(20, "talk quieter") == 10 && Loud(10, "talk quieter") == 10, "quieter never reaches silence");
Check(Loud(100, "talk louder") == 100 && Loud(90, "talk louder") == 100 && Loud(100, "set your voice to 5 percent") == 10, "loudness stays between the limits");
double Pace(double now, string said) => (double)Call("ChangeByVoice", "Pace", now, Change(said))!;
Check(Pace(1, "talk faster") == 1.1 && Pace(1.25, "talk faster") == 1.25 && Pace(.85, "talk slower") == .85 && Pace(1.2, "talk at normal speed") == 1, "speed stays between the limits");

// Picking from a list.
var item = T("ListItem");
object Items(params string[] names) { var list = Array.CreateInstance(item, names.Length); for (int i = 0; i < names.Length; i++) list.SetValue(New("ListItem", names[i], names[i]), i); return list; }
string? Pick(object items, string now, string name) => (string?)Part(Call("ChangeByVoice", "Pick", items, now, name), "Id");
var mics = Items("Desk Microphone (USB)", "Headset (Bluetooth)", "Webcam (HD)");
Check(Pick(mics, "Desk Microphone (USB)", "") == "Headset (Bluetooth)" && Pick(mics, "Webcam (HD)", "") == "Desk Microphone (USB)", "the other one is the next one, and the last goes to the first");
Check(Pick(mics, "Desk Microphone (USB)", "headset") == "Headset (Bluetooth)" && Pick(mics, "Desk Microphone (USB)", "guitar") == null, "a name finds one, an unknown name finds none");
Check(Pick(Items("Only"), "Only", "") == null && Pick(Items(), "", "") == null, "one microphone has no other");
Check(Pick(Items("Emma · British Female", "Adam · American Male"), "Emma · British Female", "male") == "Adam · American Male", "male is not female");

// The first start: one thing at a time.
var need = T("StartNeed");
object Pc(long speech = 0, long ai = 0, bool small = false, long? disk = 500_000_000_000, bool blocked = false, int mics = 1, bool unplugged = false, bool loud = false, int? memory = 16000, bool ready = true, bool large = false, bool hello = false, bool again = false) =>
    New("PcHas", speech, ai, small, disk, blocked, mics, unplugged, loud, memory, ready, large, hello, again);
Delegate Skip(params string[] names)
{
    var p = System.Linq.Expressions.Expression.Parameter(need);
    var body = System.Linq.Expressions.Expression.Call(System.Linq.Expressions.Expression.Constant(names), typeof(object).GetMethod("Equals", [typeof(object)])!, System.Linq.Expressions.Expression.Constant(null));
    System.Linq.Expressions.Expression any = System.Linq.Expressions.Expression.Constant(false);
    foreach (string n in names) any = System.Linq.Expressions.Expression.OrElse(any, System.Linq.Expressions.Expression.Equal(p, System.Linq.Expressions.Expression.Constant(Enum.Parse(need, n))));
    return System.Linq.Expressions.Expression.Lambda(typeof(Func<,>).MakeGenericType(need, typeof(bool)), any, p).Compile();
}
object? Next(object pc, params string[] said) => Call("FirstStart", "Next", pc, Skip(said));
string Need(object pc, params string[] said) => Part(Next(pc, said), "Need")?.ToString() ?? "-";
Check(Need(Pc()) == "-", "nothing is said when nothing is missing");
string Line(object pc) => Part(Next(pc), "Line")!.ToString()!;
Check(Line(Pc(mics: 0)) != Line(Pc(mics: 0, again: true)) && Line(Pc(mics: 0, again: true)).StartsWith("Still"), "looking again without luck says so");
Check(Line(Pc(mics: 0)).Contains("near the clock") && Line(Pc(blocked: true)).Contains("near the clock"), "without a microphone it says where to type");
Check(Need(Pc(speech: 700_000_000, ai: 2_980_000_000, blocked: true, loud: true)) == "Files", "files come first");
Check(Need(Pc(speech: 700_000_000), "Files") == "-", "a closed line does not come back");
Check(Need(Pc(speech: 700_000_000, disk: 1_000_000_000)) == "Space", "a full drive is named before the download fails");
Check(Need(Pc(speech: 700_000_000, disk: null)) == "Files", "an unknown drive does not stop the setup");
Check(Need(Pc(blocked: true, mics: 0)) == "Blocked" && Need(Pc(mics: 0)) == "NoMicrophone" && Need(Pc(unplugged: true)) == "Unplugged", "the microphone");
Check(Need(Pc(loud: true, memory: 900)) == "TooLoud" && Need(Pc(memory: 900)) == "Memory" && Need(Pc(memory: 900, ready: false)) == "-" && Need(Pc(memory: null)) == "-", "level, then memory");
foreach (var pc in new[] { Pc(speech: 700_000_000), Pc(ai: 2_980_000_000), Pc(speech: 700_000_000, ai: 2_000_000_000, small: true), Pc(speech: 700_000_000, ai: 2_000_000_000, small: true, hello: true), Pc(speech: 1, disk: 5), Pc(blocked: true), Pc(mics: 0), Pc(unplugged: true), Pc(loud: true), Pc(memory: 900), Pc(large: true) })
{
    var line = Next(pc)!;
    string text = (string)Part(line, "Line")!, button = (string)Part(line, "Button")!, bar = (string)Part(line, "Bar")!;
    Check(text.Length <= 95 && button.Length <= 20 && bar.Length <= 40, $"short enough: {text}");
    Console.WriteLine($"  [{bar}] {text} ({button})");
}
Check(Need(Pc(large: true, blocked: true)) == "Blocked" && Need(Pc(large: true, memory: 900)) == "Large" && Need(Pc(large: true), "Large") == "-", "the very large AI is asked about once");
Check(((string)Part(Next(Pc(speech: 3_000_000_000, disk: 3_800_000_000)), "Line")!).Contains("200 MB more"), "a full drive says how much more is needed");

// A slow look at the screen steps aside for these, and not for what waits for its answer.
foreach (var go in new[] { "Open Notepad.", "open paint", "turn the volume down", "mute the computer", "set a timer for five minutes", "pause it", "close it", "Type hello, this is my first note.", "what time is it" })
    Check((bool)Call("StepAside", "Simple", go)!, "goes first: " + go);
foreach (var plain in new[] { "What is the capital of France?", "who wrote Hamlet", "how do plants grow" })
    Check((bool)Call("StepAside", "Question", plain)!, "can be asked again: " + plain);
foreach (var not in new[] { "what's on my screen?", "what does this mean", "can you open Notepad", "click the blue button", "when is my next meeting" })
    Check(!(bool)Call("StepAside", "Question", not)!, "is not asked again: " + not);
foreach (var waits in new[] { "read it to me", "click that one", "open that link", "and what about the left side?", "what's on my screen?", "what does this window say", "copy the answer", "don't open Notepad", "open the one you saw", "thank you", "stop" })
    Check(!(bool)Call("StepAside", "Simple", waits)!, "waits: " + waits);
Check((bool)Call("FirstStart", "Small", 8_400_000_000L)! && !(bool)Call("FirstStart", "Small", 16_800_000_000L)! && !(bool)Call("FirstStart", "Small", 0L)!, "8 GB takes the small AI");

// The setup never takes the very large model by itself.
var setup = T("LocalModelSetup");
object Plan(string profile, string model) => Activator.CreateInstance(setup, Own, null, [profile, model, Enum.Parse(setup.GetNestedType("Scope", BindingFlags.NonPublic)!, "Profile")], null)!;
Check((string)Part(Plan("Balanced", "4B"), "Contents")! == "Windows runtime + 4B" && (long)Part(Plan("Balanced", "4B"), "Bytes")! < 3_100_000_000, "the everyday setup is under 3.1 GB");
var brain = Activator.CreateInstance(T("Brain"), true)!;
Ask(brain, "SetProfile", "Balanced", "4B");
string Uses(Func<string, bool> here) => (string)Ask(brain, "Available", "27B", here)!;
Check(Uses(_ => true) == "4B", "the very large model stays asleep even when it is on the PC");
T("Brain").GetProperty("LargeAllowed", Own)!.SetValue(brain, true);
Check(Uses(_ => true) == "27B" && Uses(m => m == "4B") == "4B", "allowed, it answers hard questions if it is there");
T("Brain").GetProperty("LargeAllowed", Own)!.SetValue(brain, false);
Check(Uses(m => m == "27B") == "4B", "without permission it never answers, also when it is the only one here");

// The microphone level. Made-up sound, never a recording.
object Meter() => New("MicLevel");
short[] Tone(double loud) => Enumerable.Range(0, 1600).Select(i => (short)Math.Clamp(loud * 32767 * Math.Sin(i * .1), -32768, 32767)).ToArray();
byte[] Bytes(short[] s) { var b = new byte[s.Length * 2]; Buffer.BlockCopy(s, 0, b, 0, b.Length); return b; }
string Level(double loud, float gain, int packets, double quietShare = 0)
{
    var m = Meter(); byte[] talk = Bytes(Tone(loud)), room = Bytes(Tone(.01));
    for (int i = 0; i < packets; i++) { Ask(m, "Offer", talk, talk.Length, gain); for (int k = 0; k < quietShare * 10; k++) Ask(m, "Offer", room, room.Length, gain); }
    return Part(m, "Now")!.ToString()!;
}
Check(Level(3, 1, 110) == "Microphone" && Level(3, 1, 60) == "None", "a distorted voice is found after some seconds of talking");
{
    // As Windows delivers it: the flat tops have small waves, so never four samples in a row are at the very end.
    var m = Meter(); byte[] wavy = Bytes(Tone(3).Select((s, i) => i % 3 == 0 ? (short)(s * .993) : s).ToArray());
    for (int i = 0; i < 110; i++) Ask(m, "Offer", wavy, wavy.Length, 1f);
    Check(Part(m, "Now")!.ToString() == "Microphone", "also after Windows converted the sound");
}
{
    // As a virtual cable on Windows delivered it: flat at 98.7% of the scale, with small waves.
    var m = Meter(); byte[] low = Bytes(Tone(3).Select((s, i) => (short)(Math.Clamp((int)s, -32340, 32340) + i % 5 * 8)).ToArray());
    for (int i = 0; i < 110; i++) Ask(m, "Offer", low, low.Length, 1f);
    Check(Part(m, "Now")!.ToString() == "Microphone", "also when it flattens a little below the end");
}
Check(Level(1, 1, 200) == "None", "a clean voice that a headset holds at full level is fine");
Check(Level(.5, 1, 200) == "None" && Level(.99, 1, 200) == "None", "a loud but clean voice is fine");
Check(Level(.5, 4, 110) == "Gain", "Godview's own gain can be the cause");
{
    // Three seconds of shouting in one go, then a normal voice: not a loud microphone.
    var m = Meter(); byte[] shout = Bytes(Tone(3)), talk = Bytes(Tone(.5));
    for (int i = 0; i < 35; i++) Ask(m, "Offer", shout, shout.Length, 1f);
    for (int i = 0; i < 90; i++) Ask(m, "Offer", talk, talk.Length, 1f);
    Check(Part(m, "Now")!.ToString() == "None", "one shout is not a loud microphone");
    for (int i = 0; i < 400; i++) Ask(m, "Offer", shout, shout.Length, 1f);
    Check(Part(m, "Now")!.ToString() == "Microphone", "distorted all the time is");
    Ask(m, "Reset");
    Check(Part(m, "Now")!.ToString() == "None", "after a change only new sound counts");
}
Check(Level(3, 1, 110, 1) == "Microphone", "silence between the words doesn't hide it");
var limits = T("MicLevel");
Check((int)limits.GetMethod("Down", Any)!.Invoke(null, [100])! == 65 && (int)limits.GetMethod("Down", Any)!.Invoke(null, [10])! == 15 && (float)limits.GetMethod("LessGain", Any)!.Invoke(null, [4f])! == 2.6f, "steps down");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed;
