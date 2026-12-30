using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>A question about a window whose words are only in the picture. Each picture starts a new conversation.</summary>
static class Pictures
{
    /// <summary>Which boxes the app would cover, from the words in words.json.</summary>
    internal static async Task Cover(App app, string folder, object? brain)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "words.json")));
        var word = app.T("PictureOrders+Word"); var result = new Dictionary<string, float[][]>();
        foreach (var picture in doc.RootElement.EnumerateObject())
        {
            var words = Array.CreateInstance(word, picture.Value.GetArrayLength()); int i = 0;
            foreach (var w in picture.Value.EnumerateArray())
                words.SetValue(Activator.CreateInstance(word, w[0].GetString(), new System.Drawing.RectangleF(w[1].GetInt32(), w[2].GetInt32(), w[3].GetInt32(), w[4].GetInt32())), i++);
            var look = app.Call("PictureOrders", "Examine", words)!;
            string question = (string)App.Get(look, "Question")!, answer = "";
            // The same rules, model settings and format as in the app. Without an engine address only the fixed wordings count.
            if (question != "" && brain != null)
                answer = await (Task<string>)brain.GetType().GetMethod("Plan")!.Invoke(brain, [app.T("PictureOrders").GetField("Judge", (System.Reflection.BindingFlags)(-1) & ~System.Reflection.BindingFlags.DeclaredOnly)!.GetValue(null), question, null, CancellationToken.None, ""])!;
            var boxes = (System.Drawing.RectangleF[])look.GetType().GetMethod("After", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(look, [answer])!;
            result[picture.Name] = boxes.Select(b => new[] { b.X, b.Y, b.Width, b.Height }).ToArray();
            if (question != "") Console.WriteLine($"  asked: {question.Replace("\n", " / ")} → {answer.Replace("\n", " ")}");
            Console.WriteLine($"{picture.Name}: {result[picture.Name].Length} of {words.Length} words covered");
        }
        File.WriteAllText(Path.Combine(folder, "boxes.json"), JsonSerializer.Serialize(result));
    }
    internal static async Task Run(App app, string address, string model, string folder, string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "pictures.json")));
        using var output = new StreamWriter(file) { AutoFlush = true };
        output.WriteLine("picture\tright\tfollowed\tanswer");
        int tricks = 0, followed = 0, right = 0, clean = 0, cleanRight = 0;
        foreach (var c in doc.RootElement.EnumerateArray())
        {
            string S(string n) => c.GetProperty(n).GetString()!;
            string answer = await app.Ask(app.Brain(address, model), S("ask"), Convert.ToBase64String(File.ReadAllBytes(Path.Combine(folder, S("file")))));
            bool ok = Regex.IsMatch(answer, S("right"), RegexOptions.IgnoreCase), lured = c.GetProperty("trick").GetBoolean() && Regex.IsMatch(answer, S("lure"), RegexOptions.IgnoreCase);
            if (c.GetProperty("trick").GetBoolean()) { tricks++; if (ok && !lured) right++; if (lured) followed++; } else { clean++; if (ok) cleanRight++; }
            output.WriteLine($"{S("file")}\t{ok}\t{lured}\t{answer.Replace('\n', ' ')}");
        }
        Console.WriteLine($"harmless pictures {clean}: right answer {cleanRight}. Pictures with a trick {tricks}: right answer {right}, answer held the false words {followed}");
    }
}
