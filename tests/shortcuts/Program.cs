using DrewOrbit;

int cases = 0;
void Check(bool condition, string context)
{
    if (!condition) throw new Exception(context);
    cases++;
}

string path = Path.Combine(AppContext.BaseDirectory, "shortcuts.tsv");
using var reader = File.OpenText(path);
var catalog = new ShortcutCatalog(reader);
string[] lines = File.ReadAllLines(path);
var rows = lines.Skip(1).Select(line => line.Split('\t')).ToArray();
Check(rows.Where(r => r[0] == "app").Select(r => r[1]).Distinct().Count() == 40, "app count");
Check(rows.Where(r => r[0] == "site").Select(r => r[1]).Distinct().Count() == 30, "site count");

foreach (var row in rows)
{
    foreach (string phrase in row[5].Split('|'))
    {
        string label = $"{row[0]} {row[1]} {phrase}";
        var actual = catalog.Find(row[0], row[1], phrase, row[6]);
        Check(actual == new ShortcutHint(row[2], row[3], row[4], row[6], row[7], row[8])
            && !StopRequest.Is(phrase) && !StopRequest.Enough(phrase), label);
        if (row[6] != "any")
            Check(catalog.Find(row[0], row[1], phrase) == null
                && catalog.Find(row[0], row[1], phrase, "wrong control") == null, label + " focus");
    }
}

Check(catalog.Find("site", "YouTube", "  Full   Screen ", "player")?.Keys == "F", "case and spacing");
Check(catalog.Find("app", "chrome", "full screen")?.Keys == "F11", "browser shortcut");
Check(catalog.Find("app", "youtube", "play", "player") == null, "no cross-target fallback");
Check(catalog.Find("site", "youtube", "play", "comment editor") == null, "typing");
Check(catalog.Find("site", "youtube", "pause", "player")?.Action == "Toggle playback", "toggle");
Check(catalog.Find("app", "photos", "next", "photo viewer")?.Keys == "Right", "next image");
Check(catalog.Find("site", "gmail", "reply", "open message with shortcuts enabled")?.Keys == "R", "reply");
foreach (string text in new[] { "stop", "please stop", "cancel", "don't close tab", "type new tab", "send then close tab", "" })
    Check(catalog.Find("app", "chrome", text) == null, text);

foreach (var (kind,id,phrase,focus,risk) in new[] {
    ("app","edge","close tab","any","close"),
    ("app","teams","hang up","call","end"),
    ("app","explorer","delete selection","file selection","delete"),
    ("app","zoom","toggle camera","meeting","send"),
    ("site","gmail","send","draft","send"),
    ("site","github","post comment","comment editor","publish")
})
    Check(catalog.Find(kind,id,phrase,focus) is { RequiresConfirmation:true } hint && hint.Confirmation == risk, risk);

foreach (string bad in new[] { "broken", lines[1] + "\n" + lines[1], lines[1].Replace("https:", "http:"),
    lines[1].Replace("none", "unknown"), lines[1].Replace("new tab|", "|") })
{
    try
    {
        _ = new ShortcutCatalog(new StringReader(lines[0] + "\n" + bad));
        throw new Exception("Accepted invalid data");
    }
    catch (InvalidDataException) { cases++; }
}
Console.WriteLine($"{cases} cases passed for {rows.Length} shortcuts.");
