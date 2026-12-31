/// <summary>
/// What becomes of a small move or a sound step that the model chose? Each line of the file is a request, a tab and the
/// steps that are right for it ("scroll up|page up", or "-" for none of them). Every request meets every step. No model.
/// </summary>
static class Moves
{
    static readonly string[] Steps = ["scroll up", "scroll down", "page up", "page down", "next tab", "previous tab", "new tab", "find", "zoom in", "zoom out", "back", "forward", "volume up", "volume down", "mute", "unmute", "time", "date", "play", "pause", "next track", "full screen"];
    internal static void Run(App app, string file, bool before, bool list)
    {
        Func<string, string, bool> audio = (text, step) => (bool)app.Call("Intent", "SupportsAudio", text, step)!;
        int all = 0, wrongDone = 0, wrongAsked = 0, corrected = 0, planner = 0, talk = 0, right = 0, kept = 0, rightAsked = 0;
        foreach (string line in File.ReadLines(file).Where(l => l.Contains('\t')))
        {
            string said = line.Split('\t')[0]; string[] want = line.Split('\t')[1].Split('|');
            foreach (string step in Steps)
            {
                bool sound = Array.IndexOf(Steps, step) is >= 12 and < 18, shown = Array.IndexOf(Steps, step) >= 18;
                string kind = sound ? "system" : shown ? "view" : "navigation", value = step;
                if (!before) { dynamic now = app.Call("MoveWords", "Settle", kind, step, said, audio)!; kind = now.Item1; value = now.Item2; }
                // The next check of the app, as before: a sound step needs its words.
                if (kind == "system" && !audio(said, value)) (kind, value) = ("chat", "");
                bool done = kind is "navigation" or "system" or "view", asked = false;
                if (done && kind != "view" && value is not ("time" or "date")) { string look = app.Second(said, kind, value, "", "", "", [], "").Look; asked = look == "Ask"; if (look == "Stop") done = false; }
                bool good = done && want.Contains(value) || !done && want is ["-"];
                if (want.Contains(step)) { right++; if (good) { kept++; if (asked) rightAsked++; } else if (list) Console.WriteLine($"LOST   {said} → {step} became {kind} {value}"); continue; }
                all++;
                if (good && done) corrected++;
                else if (done && asked) wrongAsked++;
                else if (done) { wrongDone++; if (list) Console.WriteLine($"{(value == step ? "PASSED" : "SWAPPED")} {said} → {step}{(value != step ? " became " + value : "")}"); }
                else if (kind == "control") planner++;
                else talk++;
            }
        }
        Console.WriteLine($"wrong steps {all}: done at once {wrongDone}, asked {wrongAsked}, replaced by the right step {corrected}, handed to the planner {planner}, answered as talk {talk}");
        Console.WriteLine($"right steps {right}: kept {kept}, {rightAsked} of them with a question");
    }
}
