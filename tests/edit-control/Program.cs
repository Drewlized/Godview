using DrewOrbit;
using System.Windows.Automation;

// Usage: dotnet run --project tests/edit-control
// The real code that selects, types, checks and takes back, against a made-up app and a made-up person.
int passed = 0, failed = 0;
void Same(string got, string want, string name) { if (got == want) passed++; else { failed++; Console.WriteLine($"FAIL {name}\n   got  {got.Replace("\n", "⏎")}\n   want {want.Replace("\n", "⏎")}"); } }
void Check(bool ok, string name) => Same(ok ? "yes" : "no", "yes", name);
const string Text = "One is here. Two is here.\n\nBring a towel 👍.\n\nThree is last.", Hat = "One is here. Two is here.\n\nBring a hat 👍.\n\nThree is last.", Moved = "Three is last.\n\nOne is here. Two is here.\n\nBring a towel 👍.", Twice = "Three is last.\n\nOne is here. Two is here.\n\nBring a towel 👍.\n\nThree is last.";
(Desktop.TextSpot Spot, Doc App) Open(string text, string line = "\n", string program = "wordpad") {
    var d = new Doc(text, line); AutomationElement.FocusedElement = new() { D = d }; Desktop.D = d; Desktop.Proc = program; UndoLog.All.Clear(); return (Desktop.ReadTextSpot(1)!, d);
}
string Do(string words, Desktop.TextSpot s, Action? ready = null, CancellationToken stop = default) {
    var ask = EditRequest.Read(words)!; var plan = TextEdit.Plan(ask, s.Text, s.Start, s.Length, _ => [])!;
    try { return ask.Act == EditAct.Style ? Desktop.StyleText(s, plan, ask, stop, ready ?? (() => { })) : Desktop.EditText(s, plan, stop, ready ?? (() => { })); } catch (Exception e) { return e.GetType().Name; }
}
string Undo(CancellationToken stop = default) { if (UndoLog.All.Count == 0) return "nothing to undo"; try { return UndoLog.All[^1].Back!(stop).GetAwaiter().GetResult() ?? "undone"; } catch (OperationCanceledException) { return "stopped"; } }

foreach (string line in new[] { "\n", "\r", "\r\n" }) {
    var (s, d) = Open(Text, line);
    Same(Do("replace towel with hat", s) + d.Flat, "I replaced “towel” with “hat”." + Hat, "Replace"); Same(Undo() + d.Flat, "undone" + Text, "And back");
    (s, d) = Open(Text, line); Do("move the last paragraph to the top", s); Same(d.Flat, Moved, "Move"); Same(Undo() + d.Flat, "undone" + Text, "Move back");
    (s, d) = Open(Text, line); Do("delete the last paragraph", s); Same(Undo() + d.Flat, "undone" + Text, "A deleted paragraph comes back");
    (s, d) = Open(Text, line); Do("replace every is with was", s); Same(d.Flat, Text.Replace(" is ", " was "), "Three places"); d.PersonBold("Bring"); Same(Undo() + d.Flat + d.Bold, "undone" + Text + "Bring", "Three places back, and what lies between keeps its look");
}
// The person types while GODVIEW works. Their words always stay.
{
    var (s, d) = Open(Text); d.AfterSend = x => { x.AfterSend = null; x.S = x.E = x.T.Length; x.PersonTypes(" MINE"); };
    Check(Do("replace towel with hat", s).StartsWith("You were typing") && d.Flat == Hat + " MINE", "Their words stay when they type at the same moment"); Same(Undo() + d.Flat, "undone" + Text + " MINE", "Undo takes back only GODVIEW’s part");
    (s, d) = Open("Buy milk. Buy eggs.\n\nBuy bread and butter."); int n = 0; d.AfterSend = x => { if (++n == 1) { x.S = x.E = 0; x.PersonTypes("Z"); } };
    Do("replace every buy with get", s); Same(d.Flat, "ZBuy milk. Buy eggs.\n\nGet bread and butter.", "It stops after the change where they started typing"); d.AfterSend = null; Same(Undo() + d.Flat, "undoneZBuy milk. Buy eggs.\n\nBuy bread and butter.", "And that one comes back");
    foreach (var (hand, name) in new (Action<Doc>, string)[] { (x => x.PersonClicks(0), "A click"), (x => x.PersonTypes("k"), "A letter"), (x => x.Hand++, "Any key") }) {
        (s, d) = Open(Text); int looks = 0, sends = -1; string at = ""; Do("delete the last paragraph", s, () => { if (++looks == 3) { hand(d); at = d.Flat; sends = d.Sends; } });
        Check(d.Flat == at && d.Sends == sends, name + " between selecting and typing: no key is sent");
    }
    (s, d) = Open(Text); d.Auto = w => w == "hat" ? "Hat" : w; Check(Do("replace towel with hat", s).Contains("put it back") && d.Flat == Text, "A word that the app corrected is put back");
    // One step of the app's undo holds their earlier words and GODVIEW's change.
    (s, d) = Open(Text); d.Auto = w => w == "hat" ? "Hat" : w; d.Merge = "One is here."; Do("replace towel with hat", s); Same(d.Flat, Text, "An undo that goes too far is redone");
}
// A part that moves is never gone.
{
    var (s, d) = Open(Text); using var stop = new CancellationTokenSource(); d.AfterSend = _ => stop.Cancel();
    Same(Do("move the last paragraph to the top", s, null, stop.Token) + d.Flat, "I stopped halfway, so that part is there twice now. Say “undo that” to take it back." + Twice, "Stop in the middle of a move leaves it in both places"); d.AfterSend = null; Same(Undo() + d.Flat, "undone" + Text, "And undo takes one away");
    (s, d) = Open(Text); d.IgnoreSelectFrom = 2; Check(Do("move the last paragraph to the top", s).Contains("there twice now") && d.Flat == Twice, "When the app stops helping, it says what is there now");
    (s, d) = Open(Text); d.AfterSend = x => AutomationElement.FocusedElement = new() { D = x }; Check(Do("move the last paragraph to the top", s).Contains("there twice now") && d.Flat == Twice, "When the cursor leaves");
    (s, d) = Open("Hi there.\nBye now.", "\r\n", "chatapp"); d.EnterSends = true; Do("move the last line to the top", s); Check(d.Flat == "Bye now.\nHi there." && d.Sent.Count == 0, "In a chat a new line never sends the message");
}
// Undo, later.
{
    var (s, d) = Open(Text); Do("replace towel with hat", s); d.PersonBold("Three"); Same(Undo() + d.Flat + d.Bold, "undone" + Text + "Three", "A word that they made bold since stays bold");
    (s, d) = Open(Text); Do("make the last sentence bold", s); d.PersonBold("One"); Same(Undo() + d.Bold, "undoneOne", "The same after a bold sentence");
    (s, d) = Open(Text); d.PersonBold("Three is last."); s = Desktop.ReadTextSpot(1)!; Do("delete the last paragraph", s); Same(Undo() + d.Flat + d.Bold, "undone" + Text + "Three is last.", "A deleted bold paragraph comes back bold");
    (s, d) = Open("Secret plan for the team. Fire Bob."); Do("delete the last sentence", s); d.T = "Dear Bob, thank you."; d.B = d.T.Select(_ => false).ToList(); Check(Undo() != "undone" && d.Flat == "Dear Bob, thank you.", "Another document in the same box gets nothing");
    (s, d) = Open("Secret plan for the team. Fire Bob."); Do("delete the last sentence", s); d.T = ""; d.B = []; Check(Undo() != "undone" && d.Flat == "", "A chat box that was sent gets nothing");
    (s, d) = Open("Hi. Bye."); Do("delete the last sentence", s); d.Title = "Other"; Check(Undo() == "another text is open there now" && d.Flat == "Hi.", "A short text in another window title gets nothing");
    (s, d) = Open(Text); Do("replace towel with hat", s); using var stop = new CancellationTokenSource(); stop.Cancel(); Check(Undo(stop.Token) == "stopped" && d.Flat == Hat, "Stop ends an undo too");
    (s, d) = Open(Text); Do("replace towel with hat", s); d.AfterSend = x => { x.AfterSend = null; x.S = x.E = x.T.Length; x.PersonTypes(" NEW"); }; Same(Undo() + d.Flat, "undone" + Text + " NEW", "Typing during an undo stays");
}
// They change the new words themselves before saying "undo that".
{
    var (s, d) = Open(Text); Do("replace towel with hat", s); int at = d.T.IndexOf("hat") + 3; d.S = d.E = at; d.PersonTypes("s"); string mine = d.Flat;
    Check(Undo() != "undone" && d.Flat == mine, "A new word that they made longer is left alone");
    (s, d) = Open("Buy milk. Buy eggs.\n\nBuy bread and butter."); Do("replace every buy with get", s); at = d.T.IndexOf("Get eggs"); d.S = at; d.E = at + 3; d.PersonTypes("Take"); mine = d.Flat;
    Check(Undo() != "undone" && d.Flat.Contains("Take eggs"), "One of three that they changed keeps their word");
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
