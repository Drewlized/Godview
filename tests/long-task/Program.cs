using DrewOrbit;

// Usage: dotnet run --project tests/long-task
// Runs whole jobs against a made-up window. No model, window or input is used.
LongerJobs.On = true;
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
const string Next = "Click Button “Next” in Photos", Save = "Click Button “Save” in Photos";

// The same loop as Popup.Operate: look, plan, refuse or act. Returns the steps done and why it ended.
(int Steps, string Why, LongTask Job) Run(Func<int, string> view, Func<int, (string Act, string Value, string Text)?> plan, Func<long>? clock = null) {
    var job = new LongTask(clock);
    for (int i = 0; i <= LongTask.Most; i++) {
        job.Saw(view(i));
        if (plan(i) is not { } next) return (job.Count, "done", job);
        if (job.Refuse(next.Act, next.Text) is { } why) return (job.Count, why, job);
        if (!job.MayRepeat(next.Act, next.Value, next.Text)) return (job.Count, "repeat", job);
        job.Did(next.Act, next.Text);
    }
    return (job.Count, "bound", job);
}
(string, string, string)? Click(string name) => ("click", "1", $"Click ListItem “{name}” in Photos");

Check(Run(i => "v" + i, i => i == 20 ? null : Click("item " + i)) is { Steps: 20, Why: "done" }, "A job of 20 steps that all change something finishes");
Check(Run(i => "v" + i, i => i == 8 ? null : Click("item " + i)) is { Steps: 8, Why: "done" }, "A job of eight steps is as before");
Check(Run(i => "v" + i, i => Click("item " + i)) is { Steps: 40 } most && most.Why.Contains("most I do"), "A job that never says done ends at 40 steps");
Check(Run(i => "same", i => Click("item " + i)) is { Steps: 3 } still && still.Why.Contains("changed nothing"), "Three steps with no visible result end it");
Check(Run(i => "v" + i % 2, i => Click(i % 2 == 0 ? "A" : "B")) is { Steps: 2 } circle && circle.Why.Contains("same screen"), "Going back and forth between two screens ends at the second round");
Check(Run(i => "v" + i % 5, i => Click("s" + i % 5)) is { Steps: 5 }, "A circle of five screens ends when it starts again");
Check(Run(i => "v" + i / 3, i => Click("item " + i)) is { Steps: 8 } slow && slow.Why.Contains("Too few"), "Past eight steps it goes on only while most steps change something");
long time = 0;
Check(Run(i => "v" + i, i => { time += 60_000; return Click("item " + i); }, () => time) is { Steps: 9 } late && late.Why.Contains("ten minutes"), "A job ends after ten minutes");
time = 0;
{
    var job = new LongTask(() => time); job.Saw("a"); long asked = job.Now; time += 3_600_000; job.Waited(asked);
    Check(job.Refuse("click", Next) == null, "Waiting an hour for your approval doesn't use up the job's time");
}

// Repeats.
Check(Run(i => "v" + i, i => i == 12 ? null : ("click", "3", Next)) is { Steps: 12, Why: "done" }, "Next can be pressed again while it moves the view");
Check(Run(i => i < 4 ? "v" + i : "end", i => ("click", "3", Next)) is { Steps: 5 }, "Next is not pressed again once nothing moves");
Check(Run(i => "v" + i, i => ("click", "3", Save)) is { Steps: 1, Why: "repeat" }, "Save is never pressed twice in a row");
Check(Run(i => "v" + i, i => ("type", "hi", "Type “hi” in Notes")) is { Steps: 1, Why: "repeat" }, "Text is never typed twice in a row");
Check(Run(i => "v" + i, i => ("key", "Enter", "Press Enter in Notes")) is { Steps: 1, Why: "repeat" }, "Enter is never pressed twice in a row");
Check(Run(i => "v" + i, i => i == 10 ? null : ("key", "Down", "Press Down in Notes")) is { Steps: 10 }, "Down can repeat while it moves");
Check(Run(i => "v" + i, i => ("click", "3", "Click Button “Next payment” in Bank")) is { Steps: 1 }, "Only a plain Next counts, not “Next payment”");
Check(Run(i => "v" + i, i => ("click", "3", "Click CheckBox “Next” in Photos")) is { Steps: 1 }, "A check box called Next doesn't repeat");
Check(Run(i => "v" + i, i => ("click", "3", "Click Button “Save” in “next” in Photos")) is { Steps: 1 }, "A window title can't pretend to be Next");
Check(Run(i => i < 3 ? "v" + i : "end", i => ("scroll", "down", "Scroll down in Notes")) is { Steps: 6 }, "Scrolling at the end of a page stops");
Check(Run(i => i == 0 ? "a" : "b", i => i == 6 ? null : ("type", "t" + i, $"Type “t{i}” in Notes")) is { Steps: 6 }, "Typing that this check can't see doesn't end the job");

// What counts as a change.
string Tree(string body) => "Target: Photos\r\nCaptured window: x\r\nOpen windows: other (3)\r\nAccessible controls indexed: 3.\r\n" + body;
string rows = "1 Button Next [row 1/5]\r\n2 ListItem Cat [row 2/5]\r\n3 ListItem Dog [row 2/5]\r\n";
Check(LongTask.Mark(Tree(rows), "x") == LongTask.Mark(Tree(rows), "y"), "The picture doesn't matter when there are controls to read");
Check(LongTask.Mark("1 Pane Game\n", "x") != LongTask.Mark("1 Pane Game\n", "y"), "The picture matters when there are almost none");
Check(LongTask.Mark(Tree(rows), null) == LongTask.Mark(Tree(rows).Replace("other (3)", "other (4)"), null), "Another window's title is not a change");
Check(LongTask.Mark(Tree(rows + "Text: 10:41"), null) == LongTask.Mark(Tree(rows + "Text: 10:42"), null), "A clock is not a change");
bool Moved(string act, string before, string after) { var j = new LongTask(); j.Saw(LongTask.Mark(before, null)); j.Did(act, "x"); j.Saw(LongTask.Mark(after, null)); return j.Changed == true; }
Check(!Moved("drag", Tree(rows), Tree(rows.Replace("Dog [row", "Dog [focused] [selected] [row"))), "A drag that only selected the row moved nothing");
Check(Moved("key", Tree(rows), Tree(rows.Replace("Dog [row", "Dog [selected] [row"))), "The Down key that selects the next row did something");
Check(!Moved("click", Tree(rows), "Target: Photos\nSome controls unavailable. Use the image.\n"), "A window that can't be read is not progress");
LongerJobs.On = false;
{
    var j = new LongTask(); int n = 0; string end = "";
    for (; n < 40; n++) { j.Saw("view " + n); if (j.Refuse("click", "Click " + n) is { } why) { end = why; break; } j.Did("click", "Click " + n); }
    Check(n == 8 && end.StartsWith("Stopped at eight steps") && !j.NeedsProof, "Switched off, a job ends at eight steps as before");
    j = new(); j.Saw("a"); j.Did("click", Next); j.Saw("b"); Check(!j.MayRepeat("click", "1", Next) && j.MayRepeat("scroll", "down", Next), "Switched off, nothing but scrolling repeats");
}
LongerJobs.On = true;
Check(LongTask.Mark(Tree(rows), null) != LongTask.Mark(Tree(rows.Replace("Dog [row", "Dog [selected] [row")), null), "A new selection is a change");
Check(LongTask.Mark(Tree(rows), null)is { Length: 129 } mark && !mark.Contains("Dog"), "Only a fingerprint is kept, not what the window says");

// What the planner and the person are told.
{
    Check(LongTask.Unfinished(["Click Library."], "Why.") == "I did one step: Click Library. The rest isn’t done. Why.", "A model that fails after one step");
    Check(LongTask.Unfinished(["A", "B", "C", "D"], "Why.") == "I did 4 steps. The last ones: B; C; D. The rest isn’t done. Why.", "And after several");
    var job = new LongTask(); job.Saw("a"); job.Did("click", Next); job.Saw("a");
    Check(job.Log()[0] == Next + " (nothing visible changed)", "The planner hears that a step showed nothing");
    Check(job.Doubt("Photo 9 is left.") && job.Log()[^1].Contains("Photo 9") && !job.Doubt("Still."), "One second try after a doubtful finish, then it says so");
    Check(!job.NeedsProof && Run(i => "v" + i, i => i == 9 ? null : Click("item " + i)).Job.NeedsProof, "Only a long job is asked to prove it is finished");
    Check(Run(i => "v" + i, i => i == 9 ? null : Click("item " + i)).Job.Title == "Long job   /   step 10 of at most 40", "A long job shows its step");
}

// A step that failed: one other way, and then plain words.
{
    var job = new LongTask(); job.Saw("a"); job.Did("open", "Open Paint"); job.Saw("b");
    Check(job.TryAnother("This didn’t work: Click “Red”.") && job.Log()[^1].StartsWith("This didn’t work") && job.Log().Count == 2, "The planner hears what failed and may try one other way");
    Check(!job.TryAnother("Again."), "Not twice at the same point");
    Check(job.Plainly("There is no red") == "There is no red. I looked again for another way and found none. One step was done before that. The last one: Open Paint", "The end is plain: " + job.Plainly("There is no red"));
    job.Did("click", "Click “Colors”"); Check(!job.Log().Any(l => l.Contains("didn’t work")), "After another step the note is gone");
    Check(!job.Plainly("Gone.").Contains("looked again"), "It only says so when it was so");
    Check(job.TryAnother("x"), "A second one later"); job.Did("click", "c"); Check(job.TryAnother("x"), "And a third"); job.Did("click", "d"); Check(!job.TryAnother("x"), "Three second looks in one job at most");
}
{
    // Nothing changes at all: a second look gives one more step, not an endless job.
    int steps = 0, looks = 0; var job = new LongTask();
    for (int i = 0; i < 100; i++) { job.Saw("same"); if (job.Refuse("click", "Click item " + i) != null) { if (!job.TryAnother("stuck")) break; looks++; continue; } job.Did("click", "Click item " + i); steps++; }
    Check(steps == 6 && looks == 3, $"A dead window ends soon, {steps} steps and {looks} looks");
    job = new LongTask(); for (int i = 0; i < LongTask.Most; i++) { job.Saw("v" + i); job.Did("click", "i" + i); } job.Saw("z");
    Check(!job.CanTry && job.Refuse("click", "more") != null, "No second look goes past the end of a job");
    job = new LongTask(); job.Saw("a"); job.Did("click", Save); job.Saw("a"); job.TryAnother("x"); Check(job.Refuse("click", Save) != null, "The same step on the same screen stays refused after a second look");
}
{
    // The program says "Are you sure?" and the person says no: nothing goes on by itself.
    var there = new HashSet<nint> { 1, 2 };
    bool Open(nint h) => there.Contains(h);
    LongTask Deleted(string after, nint window) {
        var job = new LongTask(); job.Saw("a"); job.Shown("Target: Photos\n1 Button “Delete”\n2 Button “Next”", 1);
        job.Did("click", "Click Button “Delete” in Photos"); job.Stepped("click", true, 1, Open); job.Saw("b"); job.Shown(after, window); return job;
    }
    const string Quiet = "Target: Photos\n1 Button “Delete”\n2 Button “Next”", Asks = "Target: Photos\n1 Button “Yes, delete”\n2 Button “No”";
    var job = Deleted(Asks, 2);
    Check(job.Lasted && !job.CanTry && !job.TryAnother("It wasn’t deleted.") && !job.Plainly("It wasn’t deleted.").Contains("looked again"), "After a step that lasts there is no second way");
    foreach (string act in new[] { "scroll", "key", "switch", "open" }) { job.Did(act, act); job.Stepped(act, false, 2, Open); Check(job.Lasted && !job.CanTry, "“Are you sure?” is still remembered after " + act); }
    job.Stepped("click", false, 2, Open); Check(job.Lasted, "A tick in the question itself does not answer it");
    job.Shown(Quiet, 1); job.Stepped("click", false, 1, Open); Check(job.Lasted, "Work in another window does not answer it");
    there.Remove(2); job.Stepped("click", false, 1, Open); Check(!job.Lasted && job.CanTry, "Its window is gone and an ordinary step was taken");
    there.Add(2);
    job = Deleted(Asks, 1); job.Stepped("click", false, 1, Open); Check(job.Lasted, "A question inside the page counts too");
    job.Shown(Quiet, 1); Check(job.Lasted, "Only a step ends it"); job.Stepped("click", false, 1, Open); Check(!job.Lasted, "The question is gone and an ordinary step was taken");
    job = Deleted(Quiet, 1); job.Stepped("click", false, 1, Open); Check(!job.Lasted, "No question came, and the step after it is ordinary");
    job = Deleted("A dialog is visible. Do not dismiss it.\n" + Quiet, 1); job.Stepped("click", false, 1, Open); Check(job.Lasted, "A dialog whose buttons are not listed is a question too");
    job = Deleted("Target: Photos\n1 Button Delete [row 3/5]\n2 Button Next [row 1/5]\n3 Button OK [focused] [row 2/5]", 1); job.Stepped("click", false, 1, Open); Check(job.Lasted, "Buttons as the window lists them");
    job = Deleted("Target: Photos\nSome controls unavailable.", 1); job.Stepped("click", false, 1, Open); Check(job.Lasted, "A window that can’t be read may still ask");
    job = Deleted(Asks, 2); job.Did("click", "Yes"); job.Stepped("click", true, 2, Open); job.Shown(Asks, 2); job.Stepped("type", false, 2, Open); Check(job.Lasted, "A second question with the same words is new");
    foreach (string b in new[] { "Yes", "OK", "Continue anyway", "Don’t save", "Delete" }) Check(LongTask.SaysYes(b), "Says yes: " + b);
    foreach (string b in new[] { "No", "Cancel", "Okra", "Next" }) Check(!LongTask.SaysYes(b), "Does not: " + b);
}
foreach (var (why, look) in new[] { ("There is no button called Red", true), ("I can't find the list", true), ("Which Maria do you mean?", false), ("Please sign in first", false), ("It asks for a password", false), ("This needs your approval", false), ("The order button was not pressed", false), ("A warning is open", false), ("The message was not sent", false), ("It was not deleted", false) })
    Check(LongTask.MayLookAgain(why) == look, "Looks again: " + why);
{
    LongerJobs.On = false; var job = new LongTask(); Check(!job.TryAnother("x") && job.Plainly("Stop.") == "Stop.", "Switched off, nothing changes"); LongerJobs.On = true;
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
