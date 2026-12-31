using DrewOrbit;

// dotnet run --project tests/edit-text
// Words, places in a text and the exact text after each change. No window is opened.
int passed = 0, failed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
const string Letter = "Our trip to the coast\n\nWe leave on Monday morning. Dr. Lee brings the car, e.g. the blue one. It is very fast!\n\nThe hotel is close to the beach. Breakfast starts at 7.30 every day. Bring a towel.\n\nWe come back on Monday evening. Call me if anything changes.\n";
const string Notes = "Shopping\nmilk\nbread\ntwo eggs";
string Run(string words, string text, int cursor = 0, int selected = 0, Func<string, IReadOnlyList<Misspelling>?>? spell = null) {
    var ask = EditRequest.Read(words); if (ask == null) return "NOT AN EDIT";
    var plan = TextEdit.Plan(ask, text, cursor, selected, spell); if (plan == null) return "NOT HERE";
    return plan.Refuse != null ? "NO: " + plan.Refuse : plan.Question != null ? "ASK: " + plan.Question : plan.Changes.Length == 0 ? text.Substring(plan.Start, plan.Length) : plan.After;
}
void Same(string words, string text, string want, int cursor = 0, int selected = 0) { string got = Run(words, text, cursor, selected); Check(got == want, $"“{words}”\n  got  {got.Replace("\n", "⏎")}\n  want {want.Replace("\n", "⏎")}"); }

// 1. Which part is meant.
foreach (var (words, want) in new[] {
    ("select the second paragraph", "The hotel is close to the beach. Breakfast starts at 7.30 every day. Bring a towel."),
    ("Highlight the last paragraph.", "We come back on Monday evening. Call me if anything changes."),
    ("can you select the title please", "Our trip to the coast"), ("select the first sentence", "We leave on Monday morning."),
    ("select the second sentence", "Dr. Lee brings the car, e.g. the blue one."), ("select the last sentence of the second paragraph", "Bring a towel."),
    ("select the second sentence in the second paragraph", "Breakfast starts at 7.30 every day."), ("select the last word", "changes"), ("select the word towel", "towel"),
    ("select the sentence about breakfast", "Breakfast starts at 7.30 every day."), ("select line 2", "We leave on Monday morning. Dr. Lee brings the car, e.g. the blue one. It is very fast!"),
    ("select the second to last sentence", "We come back on Monday evening."), ("select paragraph two", "The hotel is close to the beach. Breakfast starts at 7.30 every day. Bring a towel."), ("select the 3rd paragraph", "We come back on Monday evening. Call me if anything changes."),
}) Same(words, Letter, want);
// A new line at the end or at the top. Words without a place stay with the other routes.
Same("add a last line that says Saturday 14 June", Notes, Notes + "\nSaturday 14 June"); Same("Add a line at the top that says For Ann", Notes, "For Ann\n" + Notes);
Same("add butter at the end", Notes + "\n", Notes + "\nbutter\n"); Same("write “Milk and eggs” on a new line", Notes, Notes + "\nMilk and eggs"); Same("put \"See you soon!\" at the bottom", Notes, Notes + "\nSee you soon!");
Same("add a line saying hello at the end", "", "NO: There is no text here yet to add a line to.");
foreach (string other in new[] { "add milk to my cart", "add it at the end", "put this at the top", "add a line that says hi and send it", "don't add a line that says hi", "add a photo at the end", "write a letter to my bank", "add line numbers", "put the last sentence at the end of the list and save it" })
    Check(EditRequest.Read(other) is not { Act: EditAct.Add }, "not a new line: " + other);
Same("select this sentence", Letter, "It is very fast!", Letter.IndexOf("very"));
Same("select this paragraph", Letter, "Our trip to the coast", 4);
Same("select the second line", Notes, "milk"); Same("select the ninth paragraph", Letter, "NO: There are only 3 paragraphs here.");
Same("select the word Monday", Letter, "NO: “Monday” is in this text 2 times. Click on the one you mean.");
Same("select the word Monday", Letter, "Monday", Letter.LastIndexOf("Monday") + 2);
Same("select the last sentence", "", "NO: There is no text here yet.");

// 2. Changes. Everything else stays the same to the letter.
Same("delete the last sentence", Letter, Letter.Replace(" Call me if anything changes.", ""));
Same("delete the first sentence", Letter, Letter.Replace("We leave on Monday morning. ", ""));
Same("remove the second paragraph", Letter, Letter.Replace("The hotel is close to the beach. Breakfast starts at 7.30 every day. Bring a towel.\n\n", ""));
Same("delete the last paragraph", Letter, Letter.Replace("\n\nWe come back on Monday evening. Call me if anything changes.", ""));
Same("delete the word very", Letter, Letter.Replace("very fast", "fast")); Same("delete the third line", Notes, "Shopping\nmilk\ntwo eggs"); Same("delete the last line", Notes, "Shopping\nmilk\nbread");
Same("delete the word blue", "red, blue, green", "red,, green");
// Where to look, how it should become, and what is no text to type.
Same("replace Monday with Friday in the last paragraph", Letter, Letter.Replace("Monday evening", "Friday evening")); Same("replace every Monday with Friday in this paragraph", Letter, Letter.Replace("Monday morning", "Friday morning"), 40);
Same("replace towel with hat in the last paragraph", Letter, "NO: I can’t find “towel” in the last paragraph."); Same("can you replace towel with hat?", Letter, Letter.Replace("towel", "hat")); Same("replace very with nothing", Letter, Letter.Replace("very fast", "fast"));
Same("change the title to uppercase", Letter, Letter.Replace("Our trip to the coast", "OUR TRIP TO THE COAST")); Same("make the title title case", Letter, Letter.Replace("Our trip to the coast", "Our Trip To The Coast")); Same("make this paragraph lowercase", Notes, Notes.Replace("Shopping", "shopping"), 2);
Same("change the last sentence to bold", Letter, "Call me if anything changes."); Same("change the title to Our week", Letter, Letter.Replace("Our trip to the coast", "Our week")); Same("change the last sentence to \"Bye.\"", Letter, Letter.Replace("Call me if anything changes.", "Bye."));
foreach (var no in new[] { "replace Monday with Friday and send it", "replace Monday with Friday and towel with hat", "change the last paragraph to Spanish", "change the last sentence to something friendlier", "replace the last paragraph with a shorter version", "change this to a bullet list", "change it to red", "change that to 50 percent" }) Same(no, Letter, "NOT AN EDIT", 0, 3);
foreach (var elsewhere in new[] { "change the alarm to 7", "change my meeting to Tuesday", "change the song to Thriller" }) Same(elsewhere, Letter, "NOT HERE");
Same("replace can with could", "I can't, but you can.", "I can't, but you could."); Same("replace Sam with Tom", "Sam's car", "Tom's car"); Same("replace cat with dog", "my_cat.txt", "NO: I can’t find “cat” in this text."); Same("replace US with them", "Tell US now", "Tell them now");
Same("delete the last sentence", "i went home. it was late. then i slept.", "i went home. it was late."); Same("delete the last sentence", "The answer is no. He left.", "The answer is no."); Same("delete the last sentence", "I bought bread etc. Then I left.", "I bought bread etc."); Same("delete the last sentence", "Take vitamin C. It helps.", "Take vitamin C.");
Same("delete the first sentence", "The U.S. Army came. It left.", "It left."); Same("delete the last sentence", "See No. 5. Dr. Lee and St. Peter came.", "See No. 5."); Same("delete the last sentence", "今日は雨です。明日は晴れです。", "今日は雨です。"); Same("delete the last word", "अच्छा हिन्दी", "अच्छा");
Same("delete everything", Letter, "ASK: That deletes all the text here. Should I?");
Same("replace towel with swimsuit", Letter, Letter.Replace("towel", "swimsuit")); Same("replace the word breakfast with lunch", Letter, Letter.Replace("Breakfast", "Lunch"));
Same("replace Monday with Tuesday", Letter, "ASK: “Monday” is there 2 times. Should I replace all of them?"); Same("replace every monday with tuesday", Letter, Letter.Replace("Monday", "Tuesday"));
Same("replace Monday with Tuesday everywhere", Letter, Letter.Replace("Monday", "Tuesday")); Same("change \"evening\" to \"night\"", Letter, Letter.Replace("evening", "night"));
Same("replace Monday with Tuesday", Letter, Letter.Replace("We leave on Monday", "We leave on Tuesday"), Letter.IndexOf("We leave"), 27);
Same("replace the last sentence with See you soon!", Letter, Letter.Replace("Call me if anything changes.", "See you soon!")); Same("replace this with hello there", Letter, Letter.Replace("towel", "hello there"), Letter.IndexOf("towel"), 5);
Same("replace beach with beach", Letter, "NO: It already says “beach”."); Same("replace cat with dog", Letter, "NO: I can’t find “cat” in this text."); Same("replace NASA with esa", "NASA and nasal", "ESA and nasal");
Same("replace day with night", "Monday and day", "Monday and night"); Same("replace don't with do not", "I don’t know", "I do not know");
Same("put the last paragraph at the top", Letter, "We come back on Monday evening. Call me if anything changes.\n\n" + Letter.Replace("\n\nWe come back on Monday evening. Call me if anything changes.", ""));
Same("move the first paragraph to the end", "One is here.\nTwo is here.\nThree is here.", "Two is here.\nThree is here.\nOne is here."); Same("put this at the top", Notes, "bread\nShopping\nmilk\ntwo eggs", Notes.IndexOf("bread"), 5);
Same("move the last sentence to the start", "One is here. Two is here. Three is here.", "Three is here. One is here. Two is here."); Same("put this at the top", Notes, "NOT HERE");
Same("move the first paragraph to the top", "One is here.\nTwo is here.", "NO: The first paragraph is already at the top.");

// 3. Style.
foreach (var (words, style, off, unit) in new[] { ("make the title bold", "bold", false, "title"), ("bold the title", "bold", false, "title"), ("make the second paragraph italic", "italic", false, "paragraph"), ("underline this", "underline", false, "this"),
    ("make it bold", "bold", false, "this"), ("unbold the title", "bold", true, "title"), ("make the title not bold", "bold", true, "title"), ("remove the bold from the last sentence", "bold", true, "sentence"), ("put the title in bold", "bold", false, "title"), ("italicize the last word", "italic", false, "word") })
    Check(EditRequest.Read(words) is { Act: EditAct.Style } r && r.Style == style && r.Off == off && r.Part.Unit == unit, $"“{words}” is {style}");

// 4. Not about text.
foreach (string words in new[] { "don't delete the last sentence", "never replace Monday with Tuesday", "how do I delete the last sentence", "what if I delete the first paragraph", "change the volume to 30", "change my wallpaper to blue", "swap to the other window", "select the second tab", "select the first video",
    "delete this", "delete the file", "delete the last photo", "select all", "make the text bigger", "make it red", "make it bigger", "put this on the left monitor", "move the window to the top", "put it at 50", "open the title page", "mark", "replace", "put Chrome at the top", "remove the extension", "play the last song", "select everything",
    "move the last email to the top", "change the brightness to 40", "change the language to Spanish", "delete the last message", "highlight the button", "fix the printer", "check the weather", "correct" })
    Check(Run(words, Letter) is "NOT AN EDIT", $"“{words}” is not a text edit: {EditRequest.Read(words)}");
Check(Run("change the title to Beach days", Letter) == Letter.Replace("Our trip to the coast", "Beach days"), "Change the title");

// 5. Spelling, with a made-up dictionary.
IReadOnlyList<Misspelling>? Dictionary(string part) {
    var known = new Dictionary<string, string[]> { ["recieve"] = ["receive", "relieve"], ["teh"] = ["the", "tech"], ["Drewku"] = ["Drew"], ["defiantely"] = ["definitely"], ["zxqv"] = [], ["fo"] = ["of", "for"], ["Becuase"] = ["because"] };
    var found = new List<Misspelling>();
    foreach (var w in TextEdit.Words(part, new(0, part.Length))) { string word = part.Substring(w.Start, w.Length); if (known.TryGetValue(word, out var s)) found.Add(new(w.Start, w.Length, TextEdit.Better(word, s, w.Start == 0 || part[..w.Start].TrimEnd().EndsWith('.')))); }
    return found;
}
const string Bad = "I will recieve teh package. Becuase Drewku said so.\nI defiantely like zxqv.";
Check(Run("fix the spelling", Bad, 0, 0, Dictionary) == "I will receive the package. Because Drewku said so.\nI definitely like zxqv.", "Every clear mistake is fixed, and names stay");
Check(Run("fix the spelling here", Bad, 5, 0, Dictionary) == "I will receive the package. Because Drewku said so.\nI defiantely like zxqv.", "Here is the paragraph with the cursor");
Check(Run("fix the typos in the last paragraph", Bad, 0, 0, Dictionary) == Bad.Replace("defiantely", "definitely") && Run("fix my spelling", "All good.", 0, 0, Dictionary) == "NO: I found no spelling mistakes there." && Run("fix my spelling", "All good.", 0, 0, _ => null).StartsWith("NO: Windows has no"), "Other places, no mistakes, no dictionary");
Check(TextEdit.Better("Karin", ["Karen"], true) == "" && TextEdit.Better("Teh", ["the"], true) == "The", "A name at the start of a sentence is left alone");
Check(TextEdit.Better("fo", ["of", "for"], false) == "" && TextEdit.Better("NASAA", ["NASA"], true) == "" && TextEdit.Better("wrold", ["world"], false) == "world" && TextEdit.Better("abcdefg", ["zebra"], false) == "", "An unclear word is left alone");

// 6. Putting it back touches only our own change.
string after = Letter.Replace("towel", "swimsuit");
Check(TextEdit.PutBack(Letter, after, after) == Letter && TextEdit.PutBack(Letter, after, after + " PS: hi") == Letter + " PS: hi" && TextEdit.PutBack(Letter, after, "Hello. " + after) == "Hello. " + Letter, "What was written before or after it stays");
Check(TextEdit.PutBack(Letter, after, after.Replace("swimsuit", "swim suit")) == null && TextEdit.PutBack(Letter, after, "something else") == null && TextEdit.PutBack("a", "b", "") == null, "Changed since, so it is left alone");
Check(TextEdit.Difference("abcdef", "abXYef") is { Start: 2, Length: 2, New: "XY" } && TextEdit.Difference("aa", "aaa") is { Length: 0, New: "a" }, "The smallest change");

// After the third review.
string? After(string words, string text, int cursor = 0) => EditRequest.Read(words) is { } r ? TextEdit.Plan(r, text, cursor, 0) is { } p ? p.Refuse ?? p.Question ?? p.After : "no plan" : "not mine";
Check(After("change red to blue", "The red car.") == "The blue car." && After("change red to blue", "The car.") == "no plan", "Change one color word to another, only when it is there");
Check(After("change the title to Summary", "Old name\n\nSome text is here.") == "Summary\n\nSome text is here." && After("change the title to something shorter", "Old name\n\nSome text is here.") == "not mine", "A title can be called Summary");
Check(After("replace word towel with hat", "Bring a towel.") == "Bring a hat.", "“Word” without “the”");
Check(After("replace towel with hat instead", "Bring a towel.") == "Bring a hat.", "“Instead” is not typed");
foreach (string said in new[] { "replace Monday with Tuesday but not in the last paragraph", "replace Monday with Tuesday except in the title", "replace towel with hat at the bottom", "replace towel with hat and bold it", "replace Monday with Tuesday, not in the title" })
    Check(After(said, "Monday towel.\n\nMonday again.") == "not mine", "More than one place or request: " + said);
Check(After("replace Monday with Tuesday only in the last paragraph", "Monday.\n\nMonday again.") == "Monday.\n\nTuesday again.", "Only in one place");
Check(After("replace 東京 with 大阪", "明日は東京に行きます。") == "明日は大阪に行きます。" && After("replace Word with Excel", "我用Word写") == "我用Excel写", "Words without spaces between them");
Check(After("delete the word milk in the last paragraph", "Buy milk.\n\nSo milk and milk.", 14) == "Buy milk.\n\nSo and milk.", "A click answers which one, also inside a paragraph");

// 7. Made-up texts and places: a change never touches anything outside its own characters.
var random = new Random(11); string[] bits = ["One day.", "He said “go!” and left.", "milk", "Is it 3.5 or 4?", "A long line without an end", "Mr. Fox runs", "end..."], gaps = [" ", "\n", "\n\n", "  "], asks = ["delete the last sentence", "delete the second sentence", "delete the first paragraph", "delete the last word", "delete the third line", "delete the last line of the second paragraph"]; int wrong = 0, made = 0;
for (int n = 0; n < 6000; n++) {
    string text = string.Concat(Enumerable.Range(0, random.Next(1, 8)).Select(_ => bits[random.Next(bits.Length)] + gaps[random.Next(gaps.Length)]));
    var plan = TextEdit.Plan(EditRequest.Read(asks[random.Next(asks.Length)])!, text, 0, 0)!; if (plan.Refuse != null) continue; made++;
    var c = plan.Changes[0]; string gone = text.Substring(c.Start, c.Length), aim = text.Substring(plan.Start, plan.Length);
    if (gone.Trim() != aim.Trim() || aim.Length == 0 || c.Start > plan.Start || c.Start + c.Length < plan.Start + plan.Length || TextEdit.PutBack(text, plan.After, plan.After) != text) wrong++;
}
Check(made > 3000 && wrong == 0, $"{made} random texts: {wrong} took more than was meant");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
