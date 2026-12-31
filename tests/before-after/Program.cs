using DrewOrbit;

// Usage: dotnet run --project tests/before-after
// The short before and after of a text.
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

// What changed?
string? Tell(params UndoStep[] steps) { UndoLog.Clear(); UndoLog.Begin("x"); foreach (var s in steps) UndoLog.Add(s); return BeforeAfter.Tell(UndoLog.LastChange()!); }
Same(Tell(new UndoStep("text", "the change to your text", Before: Days, After: Days.Replace("noon", "midnight"))), "“Monday noon.” is now “Monday midnight.”.", "A text");
Same(Tell(new UndoStep("text", "the change to your text", Before: "One. Two.", After: "One.")), "“One. Two.” is now “One.”.", "A sentence that is gone");
Check(Tell(new UndoStep("none", "deleted x", Why: "it is in the Recycle Bin")) == null, "Nothing to compare");
foreach (string q in new[] { "what changed?", "What did you change", "show me before and after", "show me the before and after, please", "what was it before?", "How were they before" }) Check(BeforeAfter.Asks(q), "Asks: " + q);
foreach (string q in new[] { "what changed in version 5", "show me the photos from before and after the trip", "what did you change your mind about", "what was that song before", "undo that" }) Check(!BeforeAfter.Asks(q), "Doesn't ask: " + q);

UndoLog.Clear(); UndoLog.Begin("a"); UndoLog.Add(new("text", "a", Before: "a", After: "b")); Check(UndoLog.IsLatest(UndoLog.LastChange()!), "Straight after the change");
UndoLog.Begin("b"); Check(!UndoLog.IsLatest(UndoLog.LastChange()!), "Not any more after another request");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
