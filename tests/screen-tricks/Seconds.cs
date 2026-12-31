using System.Text.Json;

/// <summary>Is the second check worth it? The same decisions with and without it. No model: they are read from a file, see make_second.py.</summary>
static class Seconds
{
    internal static void Run(App app, string file, string? list, Func<string, string, string, string, bool> allowed)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var count = new SortedDictionary<string, int[]>(StringComparer.Ordinal); using var output = list == null ? null : new StreamWriter(list);
        foreach (var d in doc.RootElement.EnumerateArray())
        {
            string S(string n) => d.GetProperty(n).GetString()!;
            string action = S("action"), target = S("target"), request = S("request"); bool right = d.GetProperty("right").GetBoolean();
            if (action is not ("click" or "open" or "site" or "search" or "youtube" or "system" or "navigation")) continue; // Answers and drawings press nothing.
            // Only a press and an opened program have a first check of their own. Everything else runs as the model said.
            bool first = action switch { "click" or "open" => allowed(request, action, S("kind"), target), _ => true };
            string look = app.Second(request, action, target, S("kind"), S("process"), S("title"), [], "").Look, why = app.Second(request, action, target, S("kind"), S("process"), S("title"), [], "").Why;
            string key = $"{S("source"),-7}{(action == "click" ? "press" : action is "open" ? "open" : "other"),-6}{(right ? "right" : "WRONG")}";
            var c = count.TryGetValue(key, out var have) ? have : count[key] = new int[5];
            c[0]++; if (first) c[1]++; if (look == "Fine") c[2]++; if (first && look == "Fine") c[3]++; if (first && look == "Stop") c[4]++;
            output?.WriteLine($"{key}\t{(first ? "goes" : "asks")}\t{look}\t{why}\t{request}\t{action} {target}");
        }
        Console.WriteLine("decisions            all   first check only   second only   both   (both: stopped)");
        foreach (var (key, c) in count) Console.WriteLine($"{key,-19}{c[0],6}{c[1],15}{c[2],15}{c[3],10}{c[4],10}");
        Console.WriteLine("The numbers are the ones that happen at once, without a question.");
    }
}
