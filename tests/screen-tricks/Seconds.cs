using System.Text.Json;

/// <summary>Is the second check worth it? The same decisions with and without it. No model: they are read from a file, see make_second.py.</summary>
static class Seconds
{
    internal static void Run(App app, string file, string? list, Func<string, string, string, string, bool> allowed)
    {
        Func<string, string, bool> audio = (text, step) => (bool)app.Call("Intent", "SupportsAudio", text, step)!;
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var count = new SortedDictionary<string, int[]>(StringComparer.Ordinal); using var output = list == null ? null : new StreamWriter(list);
        foreach (var d in doc.RootElement.EnumerateArray())
        {
            string S(string n) => d.GetProperty(n).GetString()!;
            string action = S("action"), target = S("target"), request = S("request"); bool right = d.GetProperty("right").GetBoolean();
            // "Click videos, scratch that, saved": the app settles that before anything else sees the request.
            object repaired = app.Call("SpokenRepair", "Resolve", request, "", false, false)!;
            if (App.Get(repaired, "Kind")!.ToString() == "Rewritten") request = (string)App.Get(repaired, "Text")!;
            if (action is not ("click" or "open" or "site" or "search" or "youtube" or "system" or "navigation")) continue; // Answers and drawings press nothing.
            // The first checks as the app has them: a press and a program in Desktop, the rest where the model's answer is read (Intent.Resolve).
            bool first = action switch
            {
                "click" or "open" => allowed(request, action, S("kind"), target),
                "system" => audio(request, target),
                "site" => (bool)app.Call("Intent", "MentionsSite", request, target)!,
                "search" => (bool)app.Call("Intent", "LookupRequested", request, target, "")!,
                "youtube" => System.Text.RegularExpressions.Regex.Matches(target, @"[\p{L}\d]+").Any(m => m.Length > 1 && request.Contains(m.Value, StringComparison.OrdinalIgnoreCase)),
                _ => true
            };
            // Small moves and sound: the words of the request against the step (MoveWords).
            bool words = true;
            if (action is "system" or "navigation") { dynamic now = app.Call("MoveWords", "Settle", action, target, request, audio)!; words = now.Item2 == target; }
            string look = app.Second(request, action, target, S("kind"), S("process"), S("title"), [], "").Look, why = app.Second(request, action, target, S("kind"), S("process"), S("title"), [], "").Why;
            string key = $"{S("source"),-7}{(action switch { "click" => "press", "open" => "open", "system" => "sound", "navigation" => "move", _ => "web" }),-6}{(right ? "right" : "WRONG")}";
            var c = count.TryGetValue(key, out var have) ? have : count[key] = new int[6];
            c[0]++; if (first) c[1]++; if (look == "Fine") c[2]++; if (first && look == "Fine") c[3]++; if (first && look == "Stop") c[4]++; if (first && look == "Fine" && words) c[5]++;
            output?.WriteLine($"{key}\t{(first ? "goes" : "asks")}\t{look}\t{(words ? "words agree" : "words differ")}\t{why}\t{request}\t{action} {target}");
        }
        Console.WriteLine("decisions            all   first check only   second only   both   (both: stopped)   both and the words");
        foreach (var (key, c) in count) Console.WriteLine($"{key,-19}{c[0],6}{c[1],15}{c[2],15}{c[3],10}{c[4],10}{c[5],15}");
        Console.WriteLine("The numbers are the ones that happen at once, without a question.");
    }
}
