using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;

// Usage: TwoThingsUnseen <published app folder> <list file>
// Scores the app's splitting rules on sentences in the form "sentence => part | part" or "sentence => -" (stays whole).
// It only measures: it always ends with 0 unless the list or the app can't be read. No window, sound or input is used.
if (args.Length < 2) { Console.WriteLine("Usage: TwoThingsUnseen <app folder> <list file>"); return 2; }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "DrewOrbit.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var read = app.GetType("DrewOrbit.SeveralThings", true)!.GetMethod("Read", Any)!;
var commandText = app.GetType("DrewOrbit.Actions", true)!.GetMethod("CommandText", Any)!;

// The same stand-in for the installed apps as in tests/two-things.
var installed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["word"] = "Word", ["excel"] = "Excel", ["chrome"] = "Google Chrome", ["google chrome"] = "Google Chrome", ["edge"] = "Microsoft Edge", ["spotify"] = "Spotify",
    ["notepad"] = "Notepad", ["paint"] = "Paint", ["calculator"] = "Calculator", ["discord"] = "Discord", ["steam"] = "Steam", ["photos"] = "Photos",
    ["obs studio"] = "OBS Studio", ["command and conquer"] = "Command and Conquer", ["outlook"] = "Outlook", ["file explorer"] = "File Explorer"
};
string? Name(string request)
{
    string text = ((string)commandText.Invoke(null, [request])!).TrimEnd('.', '!', '?');
    var m = Regex.Match(text, "(?i)^(?:open(?: up)?|launch|start|bring up|pull up|switch to|take me to) (?:my |the )?(.+?)(?: app)?$");
    return m.Success ? installed.GetValueOrDefault(m.Groups[1].Value) : null;
}

// Case, punctuation, fillers and polite words don't count. Every other word does.
string Plain(string part)
{
    string t = Regex.Replace(part.ToLowerInvariant().Replace("’", "'"), @"\bwi[- ]fi\b", "wifi").Replace("'", "");
    t = Regex.Replace(t, @"[^\p{L}\p{N}%]+", " ").Trim();
    t = Regex.Replace(t, @"\b(?:(?:can|could|would|will) you|you know|i want you to|for me|real quick|um|uh|hey|hi|okay|ok|alright|yeah|so|well|like|please|maybe|just|also|too|then|first)\b", " ");
    return Regex.Replace(t, " +", " ").Trim();
}

int split = 0, whole = 0, total = 0, shouldSplit = 0;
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
    string shown = got == null ? "-" : string.Join(" | ", got);
    if (want == "-")
    {
        if (got == null) whole++; else wrong.Add($"[should stay whole] {sentence}\n      got  {shown}");
        continue;
    }
    if (got == null) { missed.Add($"{sentence}\n      want {want}"); continue; }
    string[] a = [.. want.Split('|').Select(Plain)], b = [.. got.Select(Plain)];
    if (a.SequenceEqual(b)) split++;
    else wrong.Add($"[{(a.Length == b.Length ? "other words" : b.Length < a.Length ? "fewer parts" : "more parts")}] {sentence}\n      want {want}\n      got  {shown}");
}

Console.WriteLine($"MISSED SPLITS (whole although it should split, harmless): {missed.Count}");
foreach (string m in missed) Console.WriteLine("  " + m);
Console.WriteLine($"\nWRONG SPLITS (split though it should stay whole, or into different parts, harmful): {wrong.Count}");
foreach (string w in wrong) Console.WriteLine("  " + w);
Console.WriteLine($"\n{total} sentences: {shouldSplit} should split, {total - shouldSplit} should stay whole");
Console.WriteLine($"split correctly        {split} of {shouldSplit}");
Console.WriteLine($"stayed whole correctly {whole} of {total - shouldSplit}");
Console.WriteLine($"missed splits          {missed.Count}");
Console.WriteLine($"WRONG splits           {wrong.Count}");
return 0;
