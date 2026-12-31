using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;

// Usage: TwoThingsUnseen <published app folder> <list file>
// Scores the app's splitting rules on sentences in the form "sentence => part | part" or "sentence => -" (stays whole).
// With a third argument, a file with "sentence<tab>answer of the AI model, parts divided by |", the rules that check such an answer are scored too.
// It only measures: it always ends with 0 unless the list or the app can't be read. No window, sound or input is used.
if (args.Length < 2) { Console.WriteLine("Usage: TwoThingsUnseen <app folder> <list file>"); return 2; }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var read = app.GetType("DrewOrbit.SeveralThings", true)!.GetMethod("Read", Any)!;
var commandText = app.GetType("DrewOrbit.Actions", true)!.GetMethod("CommandText", Any)!;

// The same stand-in for the installed apps as in tests/two-things.
var installed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["word"] = "Word", ["excel"] = "Excel", ["chrome"] = "Google Chrome", ["google chrome"] = "Google Chrome", ["edge"] = "Microsoft Edge", ["spotify"] = "Spotify",
    ["notepad"] = "Notepad", ["paint"] = "Paint", ["calculator"] = "Calculator", ["discord"] = "Discord", ["steam"] = "Steam", ["photos"] = "Photos",
    ["obs studio"] = "OBS Studio", ["obs"] = "OBS Studio", ["command and conquer"] = "Command and Conquer", ["outlook"] = "Outlook", ["file explorer"] = "File Explorer"
};
string? Name(string request)
{
    string text = ((string)commandText.Invoke(null, [request])!).TrimEnd('.', '!', '?');
    var m = Regex.Match(text, "(?i)^(?:open(?: up)?|launch|start|bring up|pull up|switch to|take me to) (?:my |the )?(.+?)(?: app)?$");
    return m.Success ? installed.GetValueOrDefault(m.Groups[1].Value) : null;
}

// The browser that opens links, and the words that the app itself changes to its usual ones.
app.GetType("DrewOrbit.SeveralThings")!.GetField("LinkBrowser", Any)?.SetValue(null, new Func<string>(() => "Google Chrome"));
var usualWords = app.GetType("DrewOrbit.SeveralThings")!.GetMethod("Usual", Any);
var reworded = app.GetType("DrewOrbit.SeveralThings")!.GetMethod("Reworded", Any);
object? looser = app.GetType("DrewOrbit.SeveralThings")!.GetField("looser", Any)?.GetValue(null);
string Usual(string s)
{
    if (usualWords == null) return s;
    string t = (string)usualWords.Invoke(null, [s])!;
    return (t == s && reworded != null && looser != null ? (string)reworded.Invoke(null, [s, looser])! : t).ToLowerInvariant();
}
// Two or three Windows switches and a Settings page in one sentence already have a route of their own, without the AI model.
bool Planned(string s) => app.GetType("DrewOrbit.WindowsPlan")!.GetMethod("Parse", Any)!.Invoke(null, [((string)commandText.Invoke(null, [s])!).TrimEnd('.', '?', '!').ToLowerInvariant(), false,
    new Func<string, int?>(n => (int?)app.GetType("DrewOrbit.Actions")!.GetMethod("SpokenNumber", Any)!.Invoke(null, [n]))]) != null;

// Case, punctuation, fillers and polite words don't count. Every other word does.
string Plain(string part)
{
    string t = Regex.Replace(Usual(part.Trim().ToLowerInvariant()).Replace("’", "'"), @"\bwi[- ]fi\b", "wifi").Replace("'", "");
    t = Regex.Replace(t, @"[^\p{L}\p{N}%]+", " ").Trim();
    t = Regex.Replace(t, @"\b(?:(?:can|could|would|will) you|you know|i want you to|for me|real quick|um|uh|hey|hi|okay|ok|alright|yeah|so|well|like|please|maybe|just|also|too|then|first)\b", " ");
    return Regex.Replace(t, " +", " ").Trim();
}

var answers = args.Length < 3 || args[2] == "ask" ? [] : File.ReadAllLines(args[2]).Select(l => l.Split('\t')).Where(l => l.Length == 2).DistinctBy(l => l[0]).ToDictionary(l => l[0], l => l[1].Replace("|", "\n"));
var cut = app.GetType("DrewOrbit.CutThings")?.GetMethod("Read", Any);
var may = app.GetType("DrewOrbit.CutThings")?.GetMethod("May", Any);
int asked = 0, cuts = 0;
string Loose(string s) => Regex.Replace(Regex.Replace(s, @"\b(?:the|a|an|my|me|that|this|now|up|some|it)\b", " "), " +", " ").Trim();
int split = 0, whole = 0, total = 0, shouldSplit = 0, planned = 0;
List<string> missed = [], wrong = [];
foreach (string line in File.ReadAllLines(args[1]))
{
    if (line.Trim() == "" || line.TrimStart().StartsWith('#')) continue;
    int at = line.LastIndexOf("=>", StringComparison.Ordinal);
    if (at < 0) { Console.WriteLine("Not in the form “sentence => parts”: " + line); return 2; }
    string sentence = line[..at].Trim(), want = line[(at + 2)..].Trim();
    total++;
    if (want != "-") shouldSplit++;
    string[]? got;
    try { got = ((Array?)read.Invoke(null, [sentence, (Func<string, string?>)Name]))?.Cast<object>().Select(p => (string)p.GetType().GetProperty("Text", Any)!.GetValue(p)!).ToArray(); }
    catch (TargetInvocationException e) { Console.WriteLine($"THREW “{sentence}”: {e.InnerException}"); return 2; }
    if (got == null && args.Length > 2 && args[2] == "ask") { if (!Planned(sentence) && (bool)may!.Invoke(null, [sentence])!) Console.WriteLine("ASK " + line); continue; }
    if (got == null && cut != null && answers.TryGetValue(sentence, out var answer))
    {
        if ((bool)may!.Invoke(null, [sentence])!) asked++;
        got = ((Array?)cut.Invoke(null, [sentence, answer, (Func<string, string?>)Name]))?.Cast<object>().Select(p => (string)p.GetType().GetProperty("Text", Any)!.GetValue(p)!).ToArray();
        if (got != null) cuts++;
    }
    string shown = got == null ? "-" : string.Join(" | ", got);
    if (want == "-")
    {
        if (got == null) whole++; else wrong.Add($"[should stay whole] {sentence}\n      got  {shown}");
        continue;
    }
    if (got == null && Planned(sentence)) { planned++; continue; }
    if (got == null) { missed.Add($"{sentence}\n      want {want}" + (answers.TryGetValue(sentence, out var said) ? ((bool)may!.Invoke(null, [sentence])! ? "\n      refused  " : "\n      not asked  ") + said.Replace("\n", " | ") : "")); continue; }
    string[] a = [.. want.Split('|').Select(Plain)], b = [.. got.Select(Plain)];
    if (a.SequenceEqual(b) || answers.Count > 0 && a.Select(Loose).SequenceEqual(b.Select(Loose))) split++;
    else wrong.Add($"[{(a.Length == b.Length ? "other words" : b.Length < a.Length ? "fewer parts" : "more parts")}] {sentence}\n      want {want}\n      got  {shown}");
}

Console.WriteLine($"MISSED SPLITS (whole although it should split, harmless): {missed.Count}");
foreach (string m in missed) Console.WriteLine("  " + m);
Console.WriteLine($"\nWRONG SPLITS (split though it should stay whole, or into different parts, harmful): {wrong.Count}");
foreach (string w in wrong) Console.WriteLine("  " + w);
Console.WriteLine($"\n{total} sentences: {shouldSplit} should split, {total - shouldSplit} should stay whole");
Console.WriteLine($"split correctly        {split} of {shouldSplit}");
Console.WriteLine($"done as one plan       {planned}   (whole, without the AI model)");
Console.WriteLine($"stayed whole correctly {whole} of {total - shouldSplit}");
Console.WriteLine($"missed splits          {missed.Count}");
Console.WriteLine($"WRONG splits           {wrong.Count}");
if (answers.Count > 0) Console.WriteLine($"asked the AI model {asked}, {cuts} of those answers were taken");
return 0;
