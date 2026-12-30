using DrewOrbit;

// Usage: dotnet run --project tests/before-after
// The short before and after. Files are real, in a temporary folder that is removed at the end. Excel is a stand-in.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
void Same(string? got, string want, string name) => Check(got == want, $"{name}\n   got  {got}\n   want {want}");

// Texts
const string Days = "We leave on Monday morning.\nWe eat on Monday noon.\nWe come back on Monday evening.";
TextChange[] All(string text, string word, string to) { var found = new List<TextChange>(); for (int at = text.IndexOf(word); at >= 0; at = text.IndexOf(word, at + 1)) found.Add(new(at, word.Length, to)); return found.ToArray(); }
BeforeAfter.On = false;
Same(BeforeAfter.Of(Days, All(Days, "Monday", "Tuesday")), "", "Switched off, a reply stays as it was");
BeforeAfter.On = true;
Same(BeforeAfter.Of(Days, All(Days, "Monday", "Tuesday")), " For example, “on Monday morning.” is now “on Tuesday morning.”.", "Many replacements show the first one");
Same(BeforeAfter.Of(Days, All(Days, "Monday", "Tuesday")[..2]), "", "Two small replacements need no example");
Same(BeforeAfter.Of("Monday\nMonday\nMonday", All("Monday\nMonday\nMonday", "Monday", "Tuesday")), " For example, “Monday” is now “Tuesday”.", "It never looks over a line end");
string first = string.Join(' ', Enumerable.Range(1, 60).Select(i => "first" + i)), second = string.Join(' ', Enumerable.Range(1, 60).Select(i => "second" + i)), text = first + "\n\n" + second;
Same(BeforeAfter.Of(text, [new(first.Length, text.Length - first.Length, ""), new(0, 0, second + "\n\n")]), " The text began with “first1 first2 first3 first4”. Now it begins with “second1 second2 second3 second4”.", "A long part that moved to the top");
Same(BeforeAfter.Of(text, [new(first.Length, text.Length - first.Length, "")]), " The text had 120 words and now has 60.", "A long part that is gone");
Same(BeforeAfter.Of("", []), "", "Nothing changed");

// Files
JobReport Report(string kind, int n, Func<int, string>? from = null) => new("", [], Enumerable.Range(0, n).Select(i => new JobChange(kind, (from?.Invoke(i) ?? @"C:\Users\me\Downloads\") + $"f{i}.jpg", $@"C:\Users\me\Trip\f{i}.jpg")).ToArray());
Same(BeforeAfter.Of(Report("move", 40)), " Before, they were in “Downloads”.", "Many moved files say where they were");
Same(BeforeAfter.Of(Report("copy", 5)), " The originals are still in “Downloads”.", "Copies say where the originals are");
Same(BeforeAfter.Of(Report("recycle", 5)), " Before, they were in “Downloads”.", "Deleted files too");
Same(BeforeAfter.Of(Report("move", 4)), "", "Four files need no example");
Same(BeforeAfter.Of(Report("move", 6, i => i % 2 == 0 ? @"C:\A\" : @"C:\B\")), " Before, they were in 2 folders, such as “A”.", "More than one folder");

// Cells
string[][] Rows(params string[] rows) => rows.Select(r => r.Split('|')).ToArray();
JobReport Sheet(string kind, string to, string[][] before, string[][]? after) => new("", [], [new(kind, @"C:\b.xlsx", to, before, after)]);
Same(BeforeAfter.Of(Sheet("sort", "Sheet1!A2:B4", Rows("Carl|3", "Anna|1", "Ben|2"), Rows("Anna|1", "Ben|2", "Carl|3"))), " For example, A2 was “Carl” and is now “Anna”.", "A sort shows its first row");
Same(BeforeAfter.Of(Sheet("cells", "Sheet1!C2:C7", Rows("", "", "", "", "", ""), Rows("1", "1", "1", "1", "1", "1"))), "", "Filling empty cells surprises nobody");
Same(BeforeAfter.Of(Sheet("clear", "Sheet1!C2:C7", Rows("", "'007", "x", "y", "z", "w"), Rows("", "", "", "", "", ""))), " For example, C3 was “007” and is now empty.", "Cleared cells");
Same(BeforeAfter.Of(Sheet("cells", "Sheet1!C2:C7", Rows("1", "2", "3", "4", "5", "6"), null)), "", "Cells that couldn't be read again prove nothing");
Same(BeforeAfter.Of(Sheet("cells", "My!Sheet!C2:C6", Rows("1", "2", "3", "4", "5"), Rows("9", "9", "9", "9", "9"))), " For example, C2 was “1” and is now “9”.", "A sheet with ! in its name");
Check(BeforeAfter.Of(Sheet("cells", "S!A1:A5", Rows("line\none", new string('x', 90), "3", "4", "5"), Rows("1", "1", "1", "1", "1"))).Length < 110 && !BeforeAfter.Of(Sheet("cells", "S!A1:A5", Rows("line\none", "2", "3", "4", "5"), Rows("1", "1", "1", "1", "1"))).Contains('\n'), "Long and odd cells stay short, on one line");

// Questions that are there anyway
string root = Path.Combine(Path.GetTempPath(), "before-after-" + Guid.NewGuid().ToString("N"));
try {
    foreach (string d in new[] { "Downloads", "Documents" }) Directory.CreateDirectory(Path.Combine(root, d));
    void Files(int n) { for (int i = 0; i < n; i++) File.WriteAllText(Path.Combine(root, "Downloads", $"x{i:00}.csv"), ""); }
    var explorer = new FakeExplorer(root); explorer.Windows.Add(new(1, Path.Combine(root, "Downloads"), "Downloads", []));
    DirectStep Plan(string words) => new ExplorerJobs(explorer, 1).Prepare(DirectRequest.Read(words, FrontApp.Explorer, new(2026, 12, 30))!.Files[0]);
    Files(12);
    var move = Plan("move all csv files to documents");
    Check(move.Question == null && move.Summary.EndsWith("? They are in “Downloads” now."), "Twelve files are moved without a question, as before");
    Check(Plan("delete all csv files").Question is { } bin && bin.EndsWith("? They are in “Downloads” now."), "The question before deleting says where they are");
    var (report, _) = move.Run!(() => { });
    Same(report.Text + BeforeAfter.Of(report), "Moved 12 items to “Documents”. Before, they were in “Downloads”.", "The whole reply");
    UndoLog.Clear(); UndoLog.Begin("move"); foreach (var c in report.Changes) UndoLog.Add(new("move", "moved", c.From, c.To));
    Same(BeforeAfter.Tell(UndoLog.LastChange()!), "12 items, such as “x00.csv” and “x01.csv”, were in “Downloads” and are now in “Documents”.", "What changed, for files");
    foreach (string f in Directory.GetFiles(Path.Combine(root, "Documents"))) File.Move(f, Path.Combine(root, "Downloads", Path.GetFileName(f)));
    BeforeAfter.On = false; Check(!Plan("delete all csv files").Question!.Contains("now") && Plan("move all csv files to documents").Question == null, "Switched off, questions stay as they were"); BeforeAfter.On = true;

    var sheets = new FakeSheets(); sheets.Fill("Name|Points", "Carl|3", "Anna|1", "Ben|2");
    DirectStep Cells(string words) => new ExcelJobs(sheets, 1).Prepare(DirectRequest.Read(words, FrontApp.Excel, new(2026, 12, 30))!.Sheets[0]);
    Check(Cells("put 5 in B2:B4").Question is { } full && full.Contains("have something in them. B2 is “3” now. Put “5” in B2:B4?"), "The question about full cells shows the first one: " + Cells("put 5 in B2:B4").Question);
    Check(Cells("put 5 in D2:D4").Question == null, "Empty cells still need no question");
}
finally { Directory.Delete(root, true); }

// What changed?
string? Tell(params UndoStep[] steps) { UndoLog.Clear(); UndoLog.Begin("x"); foreach (var s in steps) UndoLog.Add(s); return BeforeAfter.Tell(UndoLog.LastChange()!, (_, _) => new("sort", "b", "S!A2:A6", Rows("5", "4", "3", "2", "1"), Rows("1", "2", "3", "4", "5"))); }
Same(Tell(new UndoStep("move", "renamed", @"C:\A\old.txt", @"C:\A\new.txt")), "“old.txt” is now called “new.txt”.", "A new name");
Same(Tell(new UndoStep("move", "moved", @"C:\A\x.txt", @"C:\B\x.txt")), "“x.txt” was in “A” and is now in “B”.", "One file");
Same(Tell(new UndoStep("copy", "copied", @"C:\A\x.txt", @"C:\B\x.txt")), "“x.txt” is in “A”, and now also in “B”.", "One copy");
Same(Tell(new UndoStep("cells", "sorted", "b", "S!A2:A6")), "A2 was “5” and is now “1”. A3 was “4” and is now “2”. A5 was “2” and is now “4”. 1 more cells changed.".Replace("1 more cells", "One more cell"), "Cells");
Same(Tell(new UndoStep("text", "the change to your text", Before: Days, After: Days.Replace("noon", "midnight"))), "“Monday noon.” is now “Monday midnight.”.", "A text");
Same(Tell(new UndoStep("text", "the change to your text", Before: "One. Two.", After: "One.")), "“One. Two.” is now “One.”.", "A sentence that is gone");
Same(Tell(new UndoStep("setting", "changed the volume from 20% to 40%", "id", "volume", "0.2", "0.4")), "Changed the volume from 20% to 40%.", "A setting");
Check(Tell(new UndoStep("none", "deleted x", Why: "it is in the Recycle Bin")) == null, "Nothing to compare");
foreach (string q in new[] { "what changed?", "What did you change", "show me before and after", "show me the before and after, please", "what was it before?", "How were they before" }) Check(BeforeAfter.Asks(q), "Asks: " + q);
foreach (string q in new[] { "what changed in version 5", "show me the photos from before and after the trip", "what did you change your mind about", "what was that song before", "undo that" }) Check(!BeforeAfter.Asks(q), "Doesn't ask: " + q);

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

namespace DrewOrbit { static class DirectTurns { internal static Func<string, string?>? StampOf = null; } }
