using DrewOrbit;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

using var file = File.OpenText(Path.Combine(AppContext.BaseDirectory, "icon-names.tsv"));
var names = new IconNames(file);
var rows = names.Entries;
Check(rows.Count >= 250, "Too few icons");
Check(rows.Select(r => (r.Category, r.Labels[0])).Distinct().Count() == rows.Count, "Duplicate icon");
foreach (var category in "browser video chat mail music office settings".Split())
    Check(rows.Count(r => r.Category == category) >= 25, category);

foreach (var row in rows)
{
    Check(row.Labels.Count >= 2 && row.Spoken.Count >= 2, row.Labels[0]);
    foreach (var alias in row.Labels.Concat(row.Spoken))
        Check(names.Lookup(alias).Count(match => match == row) == 1, alias);
}

Check(names.Lookup(" THE   three\tdots ").Single().Labels.Contains("More options"), "Normalization");
Check(names.Lookup("the gear").Count() >= 3, "Settings collision");
Check(names.Lookup("the magnifying glass").Any(r => r.Labels.Contains("Search")), "Search");
Check(names.Lookup("the little bell").Any(r => r.Labels.Contains("Notifications")), "Notifications");
Check(names.Lookup("red phone").Count() == 2, "Do not choose between decline and hang up");
foreach (var unknown in new[] { "", "    ", "don't send", "the", "gearbox", "send now please" })
    Check(!names.Lookup(unknown).Any(), unknown);

foreach (var (alias, risk) in new[] {
    ("paper plane", "send"), ("reply all", "send"), ("place order", "buy"),
    ("trash can", "delete"), ("empty trash", "delete"), ("go live", "publish"),
    ("post", "publish"), ("red phone", "end"), ("the x", "end"), ("little key", "sensitive") })
{
    var matches = names.Lookup(alias);
    Check(matches.Any() && matches.All(r => r.Risks.Contains(risk)), alias);
}

foreach (var bad in new[] { "bad header", "category\tlabels\tspoken\trisks\nchat\tSend\tplane\tsned",
    "category\tlabels\tspoken\trisks\nchat\tSend|\tplane\tsend" })
{
    try { _ = new IconNames(new StringReader(bad)); throw new Exception("Accepted malformed data"); }
    catch (InvalidDataException) { }
}
Console.WriteLine($"Passed {rows.Count} icons including {rows.Count(r => r.Risks.Count > 0)} flagged entries.");
