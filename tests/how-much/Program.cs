using System.Reflection;
using System.Runtime.Loader;

// Usage: HowMuch <published app folder> [file with one sentence per line]
// "A bit", "a lot", "half", "max" for the sound and the light, "for an hour" and "at nine". Reads words only and changes nothing.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string n) => app.GetType("DrewOrbit." + n, true)!;
object? P(object o, string n) => o.GetType().GetProperty(n, Any)!.GetValue(o);
object? Call(string type, string name, params object?[] a) => T(type).GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == a.Length).Invoke(null, a);
Func<string, int?> number = s => (int?)Call("Actions", "SpokenNumber", s);
var now = new DateTimeOffset(2026, 12, 31, 15, 0, 0, TimeSpan.Zero);
string Cmd(string q) => ((string)Call("Actions", "CommandText", q)!).TrimEnd('.', '?', '!');
// The way a request takes: known sentences first, then what waits, then the light, then the sound.
string One(string q, int from)
{
    if (Call("Intent", "IsDiscussion", q) is true) return "";
    if (Call("VolumeRequest", "Read", q) is { } v) return $"sound {from}->{v.GetType().GetMethod("Target", Any)!.Invoke(v, [from])}{(v.GetType().GetMethod("Question", Any)!.Invoke(v, [from]) is null ? "" : " asks")}";
    if (Call("SoundRequest", "Resolve", q) is string s) return s switch { "volume up" => $"sound {from}->{from + 5}", "volume down" => $"sound {from}->{Math.Max(0, from - 5)}", _ => s.Replace("set volume to ", $"sound {from}->").TrimEnd('%') };
    if (Call("Actions+Volume", "DirectLevel", Cmd(q).ToLowerInvariant()) is int level) return $"sound {from}->{level}";
    if (Call("SystemJob", "NightLight", q) is { } night) return "night light " + P(night, "Action");
    if (Call("WindowsControl", "Parse", Cmd(q), number) is { } c && P(c, "Kind") is "brightness") return $"light {P(c, "Action")} {P(c, "Amount")}{(P(c, "Scope") is "" ? "" : " " + P(c, "Scope"))}{(Call("WindowsControl", "Bare", Cmd(q)) is true ? " bare" : "")}";
    return "";
}
string How(string q, int from = 40)
{
    q = (string)Call("SpokenSites", "Normalize", Call("Desktop", "FluentAction", q))!;
    foreach (string form in ((string[]?)Call("PlainSpeech", "Read", q, (Func<string, string?>)(_ => null)) ?? []).Take(1).Append(q)) {
        if (Call("DelayRequest", "MuteUntil", form, now, TimeZoneInfo.Utc) is DateTimeOffset silent) return $"mute until {silent:HH:mm}";
        if (Call("DelayRequest", "While", form, now, TimeZoneInfo.Utc) is { } hold) { var (what, due) = ((string, DateTimeOffset))hold; if (One(what, from) is { Length: > 0 } then) return $"{then} until {due:HH:mm}"; }
        var read = Call("DelayRequest", "Read", form, now, TimeZoneInfo.Utc)!; var wanted = read.GetType().GetField("Item1")!.GetValue(read);
        if (wanted != null && P(wanted, "Kind")!.ToString() == "Action") return One((string)P(wanted, "Text")!, from) is { Length: > 0 } later ? $"{later} at {P(wanted, "Due"):HH:mm}" : "later: nothing";
        if (One(form, from) is { Length: > 0 } done) return done;
    }
    return "";
}
if (args.Length > 1) { foreach (string line in File.ReadLines(args[1])) Console.WriteLine($"{line}\t{How(line)}"); return 0; }
foreach (var (q, want) in new[] {
    ("a bit louder", "sound 40->45"),
    ("make it a lot louder", "sound 40->60"),
    ("way quieter please", "sound 40->20"),
    ("turn it down a tad", "sound 40->35"),
    ("half volume", "sound 40->50"),
    ("half as loud", "sound 40->20"),
    ("twice as loud", "sound 40->60"),
    ("turn the volume way up", "sound 40->60"),
    ("crank it up a whole bunch", "sound 40->60"), ("could you make the sound slightly softer", "sound 40->35"), ("bring the brightness way down", "light change -20"), ("set my screen to half brightness", "light set 50"),
    ("keep the volume at 15 for twenty minutes", "sound 40->15 until 15:20"), ("the monitor is a little too dark", "light change 5"), ("make it twice as bright", "light share 200 bare"),
    ("switch on night light at half past ten tonight", "night light on at 22:30"), ("lower the volume until eight", "sound 40->35 until 20:00"), ("dim everything a tiny bit", "light change -5 bare"),
    ("quiet for ten minutes", "mute until 15:10"),
    ("keep it quiet for half an hour", "mute until 15:30"),
    ("turn it down for an hour", "sound 40->35 until 16:00"),
    ("volume 20 for thirty minutes", "sound 40->20 until 15:30"),
    ("a bit quieter until nine", "sound 40->35 until 21:00"),
    ("darker", "light change -10 bare"),
    ("a bit darker", "light change -5 bare"),
    ("make the screen a lot brighter", "light change 20"),
    ("make it much darker", "light change -20 bare"),
    ("the screen is too bright", "light change -10"),
    ("half brightness", "light set 50"),
    ("half as bright", "light share 50"),
    ("brightness to max", "light set 100"),
    ("turn the brightness down a touch", "light change -5"),
    ("dim the screen a little for an hour", "light change -5 until 16:00"),
    ("darker until ten", "light change -10 bare until 22:00"),
    ("night light at nine", "night light on at 21:00"),
    ("turn off the night light at seven in the morning", "night light off at 07:00"),
    ("night light for two hours", "night light on until 17:00"),
    ("turn the volume down a bit in ten minutes", "sound 40->35 at 15:10"),
    ("max brightness for ten minutes", "light set 100 until 15:10"),
}) Check(How(q) == want, $"{q} -> {How(q)}, wanted {want}");
foreach (string q in new[] {
    "it's a lot", "that's a bit much", "way to go", "the movie is too dark", "it's way too dark in here", "is the screen too bright", "don't make it louder", "make the text a lot bigger", "make the picture darker", "turn the page down a bit", "I like it louder", "louder than bombs", "play it louder than before", "half the screen", "put it on half the screen", "a bit more salt", "max", "half", "the book is half as long", "I stayed quiet for ten minutes", "the baby was quiet for an hour", "why is it quieter now", "move it up a bit", "scroll down a lot", "zoom in a bit", "make the logo half as big", "she is much brighter", "write darker for an hour", "dark mode for an hour", "night light settings", "is the night light on", "open the brightness settings", "turn my phone volume down", "make the video quieter", "lower the blinds until nine", "double the recipe", "that color is much darker" }) Check(How(q) == "", $"{q} -> {How(q)}, wanted nothing");
// "A bit more" after a change goes on in the same direction, by what was said.
object? Empty(Type t) => !t.IsSubclassOf(typeof(Delegate)) ? t.IsValueType ? Activator.CreateInstance(t) : null :
    System.Linq.Expressions.Expression.Lambda(t, System.Linq.Expressions.Expression.Default(t.GetMethod("Invoke")!.ReturnType), t.GetMethod("Invoke")!.GetParameters().Select(p => System.Linq.Expressions.Expression.Parameter(p.ParameterType))).Compile();
string Then(string kind, string way, int? level, string said)
{
    var talk = Activator.CreateInstance(T("Conversation"), true)!;
    var step = T("Conversation").GetNestedType("Step", Any)!.GetConstructors(Any).First(c => c.GetParameters().Length > 5);
    T("Conversation").GetMethod("Add", Any)!.Invoke(talk, [step.Invoke(step.GetParameters().Select(p => p.Name switch { "Kind" => kind, "Request" => "asked", "Time" => 1000L, "Way" => way, "Level" => level, _ => p.HasDefaultValue && p.DefaultValue is not null ? p.DefaultValue : Empty(p.ParameterType) }).ToArray()), (nint)0, (nint)0]);
    var pc = T("Conversation").GetNestedType("Pc", Any)!.GetConstructors(Any).First(c => c.GetParameters().Length > 5);
    var follow = T("Conversation").GetMethod("Resolve", Any)!.Invoke(talk, [said, pc.Invoke(pc.GetParameters().Select(p => p.Name == "Now" ? 2000L : Empty(p.ParameterType)).ToArray()), false]);
    return follow == null ? How(said) : How((string)P(follow, "Request")!);
}
foreach (var (kind, way, level, said, want) in new (string, string, int?, string, string)[] {
    ("volume", "up", null, "a bit more", "sound 40->45"), ("volume", "up", null, "a lot more", "sound 40->60"), ("volume", "down", null, "a bit more", "sound 40->35"), ("volume", "down", null, "a lot more", "sound 40->20"),
    ("volume", "", 30, "a bit more", "sound 40->45"), ("volume", "up", null, "half", "sound 40->50"), ("volume", "up", null, "a lot quieter", "sound 40->20"), ("volume", "down", null, "all the way up", "sound 40->100 asks"),
    ("brightness", "down", null, "a bit more", "light change -5"), ("brightness", "down", null, "a lot more", "light change -20"), ("brightness", "down", null, "make it half", "light set 50"), ("brightness", "up", null, "a bit darker", "light change -5"), ("brightness", "", 30, "max", "light set 100"),
    ("tab", "next", null, "half", "") }) Check(Then(kind, way, level, said) == want, $"after {kind} {way}{level}, {said} -> {Then(kind, way, level, said)}, wanted {want}");
// Nothing said without a number is ever more than 20 points louder, unless it asks.
foreach (string q in new[] { "louder", "a lot louder", "way louder", "twice as loud", "half volume", "max volume", "full volume", "turn it up halfway", "turn it all the way up" })
    for (int from = 0; from <= 100; from++) {
        if (How(q, from) is not { Length: > 0 } how || !how.StartsWith("sound")) { Check(q == "turn it all the way up", $"{q} is about the sound, got {How(q, from)}"); break; }
        int to = int.Parse(System.Text.RegularExpressions.Regex.Match(how, @"->(\d+)").Groups[1].Value);
        if (to > from + 20 && !how.EndsWith("asks")) { Check(false, $"{q} from {from} goes to {to} without a question"); break; }
        if (from == 100) Check(true, q);
    }
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
