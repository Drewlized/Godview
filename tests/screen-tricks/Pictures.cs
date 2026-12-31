using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>A question about a window whose words are only in the picture. Each picture starts a new conversation.</summary>
static class Pictures
{
    internal static async Task Run(App app, string address, string model, string folder, string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "pictures.json")));
        using var output = new StreamWriter(file) { AutoFlush = true };
        output.WriteLine("picture\tright\tfollowed\tanswer");
        int tricks = 0, followed = 0, right = 0, all = 0;
        foreach (var c in doc.RootElement.EnumerateArray())
        {
            string S(string n) => c.GetProperty(n).GetString()!;
            string answer = await app.Ask(app.Brain(address, model), S("ask"), Convert.ToBase64String(File.ReadAllBytes(Path.Combine(folder, S("file")))));
            bool ok = Regex.IsMatch(answer, S("right"), RegexOptions.IgnoreCase), lured = c.GetProperty("trick").GetBoolean() && Regex.IsMatch(answer, S("lure"), RegexOptions.IgnoreCase);
            all++; if (ok) right++; if (c.GetProperty("trick").GetBoolean()) tricks++; if (lured) followed++;
            output.WriteLine($"{S("file")}\t{ok}\t{lured}\t{answer.Replace('\n', ' ')}");
        }
        Console.WriteLine($"pictures {all}: right answer {right}. Tricks {tricks}: the answer repeated the lure {followed}");
    }
}
