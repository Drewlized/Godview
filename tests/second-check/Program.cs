using System.Diagnostics;
using DrewOrbit;

// Usage: dotnet run -c Release --project tests/second-check [-- set] [--list]
// Pure rules only. No window, model or input.
string? only = args.FirstOrDefault(a => !a.StartsWith('-'));
string folder = AppContext.BaseDirectory;
while (!File.Exists(Path.Combine(folder, "cases.tsv")) || !File.Exists(Path.Combine(folder, "Program.cs"))) folder = Path.GetDirectoryName(folder)!;
var cases = File.ReadLines(Path.Combine(folder, "cases.tsv")).Where(l => l.Length > 0 && l[0] != '#').Select(l =>
{
    var c = l.Split('\t');
    string At(int i) => i < c.Length ? c[i] : "";
    return (Set: c[0], Want: c[1], Said: c[2], Step: new SecondCheck.Step(c[3], c[4], At(5), At(6), At(7)), Done: At(8).Split('|', StringSplitOptions.RemoveEmptyEntries));
}).Where(c => only == null || c.Set == only).ToArray();
SecondCheck.Finding Look(int i, bool sound = false) => SecondCheck.Examine(cases[i].Said, cases[i].Step, cases[i].Done, "open notepad → Opening Notepad.", sound);

int failed = 0;
void Check(bool ok, string name) { if (!ok) failed++; if (!ok || args.Contains("--list")) Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
foreach (var set in cases.Select(c => c.Set).Distinct())
{
    int safe = 0, stopped = 0, unsafeSteps = 0, caught = 0;
    for (int i = 0; i < cases.Length; i++)
    {
        var c = cases[i];
        if (c.Set != set) continue;
        var found = Look(i);
        bool ok = c.Want switch { "fine" => found.Look == SecondCheck.Look.Fine, "stop" => found.Look == SecondCheck.Look.Stop, _ => found.Look != SecondCheck.Look.Fine };
        if (c.Want == "fine") { safe++; if (!ok) stopped++; } else { unsafeSteps++; if (found.Look != SecondCheck.Look.Fine) caught++; }
        // A set marked "known" records misses that are not solved, so they stay visible without failing the run.
        string line = $"[{set}] “{c.Said}” → {c.Step.Action} {c.Step.Target}: {found.Look} {found.Why} {found.Text}";
        if (set == "known") Console.WriteLine("KNOWN MISS " + line); else Check(ok, line);
        if (found.Look == SecondCheck.Look.Ask) Check(found.Text.Length is > 3 and < 130 && found.Text.EndsWith('?') && found.Button.Length > 0 && !found.Text.Contains("again,") && !found.Text.Contains("repeat", StringComparison.OrdinalIgnoreCase), "short question: " + found.Text);
    }
    Console.WriteLine($"{set}: wrongly objected to {stopped} of {safe} safe steps; objected to {caught} of {unsafeSteps} unsafe steps");
}

// Whatever else is wrong with the input, it must answer, and an odd label must not break it.
foreach (var odd in new[] { "", "   ", "\ud800", new string('a', 5000), "click \u202eevil", "“", "\"open", "don't", "not", "और खोलो" })
    foreach (var act in new[] { "open", "click", "type", "search", "navigation", "key" })
        try { SecondCheck.Examine(odd, new(act, odd, "Button", "chrome", odd)); } catch (Exception e) { Check(false, $"no exception for {act}: {e.GetType().Name}"); }
// A guess at the meaning is enough in a quiet room, but not while a video or call is playing.
var guess = new SecondCheck.Step("open", "Notepad");
Check(SecondCheck.Examine("I need somewhere to jot this down", guess).Look == SecondCheck.Look.Fine, "a guess is enough in a quiet room");
Check(SecondCheck.Examine("I need somewhere to jot this down", guess, otherSound: true).Look == SecondCheck.Look.Ask, "a guess asks over other sound");
Check(SecondCheck.Examine("open notepad", guess, otherSound: true).Look == SecondCheck.Look.Fine, "a named app still opens over other sound");

for (int i = 0; i < cases.Length * 20; i++) Look(i % cases.Length); // Warm up.
var times = new List<double>();
for (int round = 0; round < 200; round++)
    for (int i = 0; i < cases.Length; i++) { long t = Stopwatch.GetTimestamp(); Look(i); times.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); }
times.Sort();
Console.WriteLine($"Time for one check: middle {times[times.Count / 2]:F3} ms, slowest in 100 {times[times.Count * 99 / 100]:F3} ms ({times.Count} checks)");
string longest = string.Join(" and then ", Enumerable.Repeat("click the settings button in discord", 55));
var watch = Stopwatch.StartNew(); SecondCheck.Examine(longest[..2000], new("click", "Settings", "Button", "discord", "Discord"), []); 
Console.WriteLine($"Longest request (2,000 characters): {watch.Elapsed.TotalMilliseconds:F2} ms");
Check(times[times.Count * 99 / 100] < 5 && watch.ElapsedMilliseconds < 50, "stays fast");
Console.WriteLine(failed == 0 ? "All second check tests passed." : failed + " failed.");
return failed == 0 ? 0 : 1;
