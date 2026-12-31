using System.Drawing;
using DrewOrbit;

// Usage: dotnet run --project tests/mouse-actions
// Runs every gesture against a made-up mouse. The real mouse is never moved.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
Point home = new(50, 60), from = new(300, 300), to = new(900, 700);
Task<bool> Yes() => Task.FromResult(true);
Exception? Try(Action a) { try { a(); return null; } catch (Exception e) { return e; } }

// A click that looks once more while the button is down.
{
    var m = new Fake(home); int looks = 0; MouseGesture.Click(m, from, 1, false, () => { }, default, new(300, 340), _ => looks++);
    Check(looks == 1 && m.Presses == 1 && m.ReleasedAt == from && m.At == home, "A click that is still right lets go on the spot");
    m = new Fake(home); var e = Try(() => MouseGesture.Click(m, from, 1, false, () => { }, default, new(300, 340), _ => throw new InvalidOperationException("other")));
    Check(e?.Message == "other" && m.Presses == 1 && m.Releases == 1 && m.ReleasedAt == new Point(300, 340) && m.At == home && !m.IsDown, "A click that is no longer right lets go beside it, and the mouse goes home");
    m = new Fake(home); e = Try(() => MouseGesture.Click(m, from, 1, false, () => { }, default, new(300, 340), b => { b.LetGoAt(new(420, 300)); throw new InvalidOperationException("other"); }));
    Check(e != null && m.ReleasedAt == new Point(420, 300) && m.At == home, "The other place can be chosen at the last moment");
}

// 0. Closed by force: the helper hears it from the pipe and lets go.
{
    var m = new Fake(home); MouseGesture.Drag(m, from, to, () => { }, Yes, default);
    Check(m.Told.SequenceEqual(["hold 0 300 300 1", "free"]), "The helper knows about the hold and about its end: " + string.Join(",", m.Told));
    Check(MouseGuard.Listen(new StringReader("hold 0 300 300 1\nfree\n")) == null && MouseGuard.Listen(new StringReader("")) == null, "Nothing held, nothing to do");
    Check(MouseGuard.Listen(new StringReader("hold 0 1 2 1\nfree\nhold 1 -30 40 77\n")) == new MouseGuard.Hold(true, new(-30, 40), 77) && MouseGuard.Hear("hold 0") == new MouseGuard.Hold(false, null) && MouseGuard.Hear("hold x") == null && MouseGuard.Hear("hold 0 a b") == null, "The last word counts");
    m = new Fake(home) { At = to, IsDown = true }; Check(MouseGuard.LetGo(m, new(false, from, 1)) && !m.IsDown && m.Cancelled != 0 && m.CancelledBefore == 0 && m.ReleasedAt == from, "A drag gets Esc first and is let go where it began");
    m = new Fake(home) { At = to, IsDown = true }; Check(MouseGuard.LetGo(m, new(false, null)) && !m.IsDown && m.Cancelled == 0 && m.ReleasedAt == to, "A line in a drawing just ends");
    m = new Fake(home) { At = to }; Check(MouseGuard.LetGo(m, new(false, from, 1)) && m.Sends == 0, "A button that is up already is left alone");
    m = new Fake(home) { At = to, IsDown = true, Locked = true }; Check(!MouseGuard.LetGo(m, new(false, from, 1), 3) && m.IsDown, "A locked PC takes no release"); m.Locked = false; Check(MouseGuard.LetGo(m, new(false, from, 1), 3) && !m.IsDown, "It is let go after that");
    m = new Fake(home) { At = to, IsDown = true, CoverAt = from }; Check(MouseGuard.LetGo(m, new(false, from, 1)) && !m.IsDown && m.ReleasedAt == to, "Another window lies there now: let go without moving");
    m = new Fake(home) { At = to, IsDown = true, Locked = true }; m.Before = n => { if (n == 2) m.Hidden = true; if (m.Clock > 500 && m.Hidden) { m.Hidden = m.Locked = false; m.At = new(900, 900); } }; Check(!MouseGuard.LetGo(m, new(false, from, 1)) && m.Sends < 10 && m.Releases == 0, "After a locked PC the person has the mouse again");
    m = new Fake(home) { RefusePress = true, At = from }; Try(() => new HeldButton(m, new Hand(from), false, from, 1000, default)); Check(m.Told.LastOrDefault() == "free", "A refused press is not held");
}

// 1. A drag that goes well.
{
    var m = new Fake(home); MouseGesture.Drag(m, from, to, () => { }, Yes, default);
    Check(m.Presses == 1 && m.Releases == 1 && m.PressedAt == from && m.ReleasedAt == to, "A drag presses once on the item and lets go once on the place");
    Check(m.At == home && !m.IsDown, "The mouse goes back to where it was");
    Check(m.Trail.Count > 20 && m.Trail.Zip(m.Trail.Skip(1)).All(p => Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y) < 120), "It really moves, in small steps");
}
foreach (var (right, count) in new[] { (false, 2), (true, 1) }) {
    var m = new Fake(home); MouseGesture.Click(m, from, count, right, () => { }, default);
    Check(m.Presses == count && m.Releases == count && m.Right == right && m.At == home && !m.IsDown, right ? "A right-click is one press of the right button" : "A double-click is two quick presses");
    if (!right) Check(m.Clock < 400, $"Both clicks fit in the double-click time ({m.Clock} ms)");
}

// 2. Something happens at every single moment of a drag: stop, the mouse, a key, another window, a refused move, a closed app.
var full = new Fake(home); MouseGesture.Drag(full, from, to, () => { }, Yes, default); int moments = full.Calls;
var kinds = new (string Name, Action<Fake, CancellationTokenSource> Do)[] {
    ("stop", (_, c) => c.Cancel()), ("your mouse", (m, _) => { m.Hand(new(1200, 200)); m.Person = true; }), ("a key", (m, _) => m.Key = true),
    ("another window in front", (m, _) => m.Window = 2), ("Windows refusing", (m, _) => m.RefuseMoves = true), ("your own click", (m, _) => m.IsDown = false) };
foreach (var (name, act) in kinds) {
    int bad = 0, dropped = 0, taken = 0; string first = "";
    for (int at = 1; at <= moments; at++) {
        var m = new Fake(home); using var cancel = new CancellationTokenSource(); bool fired = false;
        m.Before = n => { if (n == at && !fired) { fired = true; act(m, cancel); } };
        var error = Try(() => MouseGesture.Drag(m, from, to, () => { }, Yes, cancel.Token));
        if (m.IsDown || m.Presses > 1) { bad++; if (first == "") first = $"moment {at}: down={m.IsDown} presses={m.Presses}"; }
        // Finished on the place, or let go where it began. Never anywhere else.
        if (m.Presses == 1 && m.Releases > 0 && m.ReleasedAt != to && m.ReleasedAt != from && !m.RefuseMoves && name != "your own click") { dropped++; if (first == "") first = $"moment {at}: released at {m.ReleasedAt}"; }
        if (error != null && m.Presses == 1 && m.ReleasedAt == to && name != "your own click" && !m.LetGoFirst(to)) taken++;
        if (m.Person && error is InputTakeoverException && m.At != new Point(1200, 200)) { bad++; if (first == "") first = $"moment {at}: mouse not given back, at {m.At}"; }
    }
    Check(bad == 0 && dropped == 0 && taken == 0, $"{name} at each of {moments} moments: the button always comes up, only on the place or back at the start{(first == "" ? "" : " · " + first)}");
}

// The person's movement can come just before GODVIEW's own step, which would put the pointer back on its way and hide it.
{
    int missed = 0, tried = 0, slow = 0; string first = "";
    for (int at = 1; at <= moments; at++) {
        var m = new Fake(home); bool fired = false, held = false;
        m.Before = n => { if (n == at && !fired) { fired = true; held = m.IsDown; m.Hand(new(m.At.X + 140, m.At.Y - 60)); } };
        var e = Try(() => MouseGesture.Drag(m, from, to, () => { }, Yes, default));
        // The very last call is the release itself, together with its place.
        if (!held || m.Releases == 0) continue;
        tried++;
        if (e == null || m.ReleasedAt == to) { missed++; if (first == "") first = $"moment {at} of {moments}"; }
    }
    Check(tried > 400 && missed <= 1, $"One quick movement of your mouse at any of {tried} moments stops the drag, also when a step covers it ({missed} came with the release itself{(first == "" ? "" : ", " + first)})");
    foreach (int step in new[] { 1, 2, -1 }) {
        var m = new Fake(home); int began = 0; m.Before = n => { if (m.IsDown && n % 6 == 0) { began++; m.Hand(new(m.At.X + step, m.At.Y)); } };
        if (Try(() => MouseGesture.Drag(m, from, to, () => { }, Yes, default)) is not InputTakeoverException || began > 12) slow++;
    }
    Check(slow == 0, "A slow movement adds up and stops it too");
    var shaky = new Fake(home); shaky.Before = n => { if (n % 5 == 0) shaky.Hand(new(shaky.At.X + (n % 2 == 0 ? 1 : -1), shaky.At.Y)); };
    Check(Try(() => MouseGesture.Drag(shaky, from, to, () => { }, Yes, default)) == null && shaky.ReleasedAt == to, "A desk that shakes doesn't stop it");
    var wheel = new Fake(home); bool turned = false; wheel.Before = n => { if (n == 200 && !turned) { turned = true; wheel.Hand(wheel.At, true); } };
    Check(Try(() => MouseGesture.Drag(wheel, from, to, () => { }, Yes, default)) is InputTakeoverException && wheel.ReleasedAt == from, "The wheel or another button stops it");
    var deaf = new Fake(home) { Deaf = true }; MouseGesture.Drag(deaf, from, to, () => { }, Yes, default);
    Check(deaf.ReleasedAt == to && deaf.At == home, "Without that ear the position is still checked, and everything works");
}
// 3. The place changes, or the app hangs.
{
    var m = new Fake(home); var e = Try(() => MouseGesture.Drag(m, from, to, () => { }, () => Task.FromResult(false), default));
    Check(e is InvalidOperationException && m.ReleasedAt == from && m.At == home, "If the place changed, the item goes back where it was");
    m = new Fake(home); e = Try(() => MouseGesture.Drag(m, from, to, () => { }, () => new TaskCompletionSource<bool>().Task, default));
    Check(e is InvalidOperationException && m.ReleasedAt == from && m.Clock < 6000, "If the app doesn't answer, it waits a moment and puts it back");
    m = new Fake(home); e = Try(() => MouseGesture.Drag(m, from, to, () => throw new InvalidOperationException("covered"), Yes, default));
    Check(e?.Message == "covered" && m.Presses == 0 && m.At == home, "If the item is covered, no button is pressed");
    m = new Fake(home) { Key = true }; e = Try(() => MouseGesture.Drag(m, from, to, () => { }, Yes, default));
    Check(e is InputTakeoverException && m.Sends == 0, "While you hold a key, the mouse isn't touched at all");
    m = new Fake(home) { StuckReleases = 2 }; MouseGesture.Drag(m, from, to, () => { }, Yes, default);
    Check(!m.IsDown && m.Releases == 3, "A release that Windows didn't take is sent again");
    using var gone = new CancellationTokenSource(); gone.Cancel(); m = new Fake(home);
    Check(Try(() => MouseGesture.Drag(m, from, to, () => { }, Yes, gone.Token)) is OperationCanceledException && m.Sends == 0, "Stop before the start means nothing is touched");
}
// 4. The guard itself, without the code around it.
{
    var m = new Fake(home) { At = from }; using (var b = new HeldButton(m, new Hand(from), false, from, 60, default)) { m.RealTime = true; Thread.Sleep(400); Check(!m.IsDown && m.Releases == 1, "The watchdog lets go by itself when everything else hangs"); Check(Try(() => b.Move(to)) is OperationCanceledException && m.At == from, "Nothing can move after the release"); }
    Check(m.Releases == 1, "And it lets go only once");
    m = new Fake(home) { At = from, RefusePress = true };
    Check(Try(() => new HeldButton(m, new Hand(from), false, from, 1000, default)) != null && !m.IsDown, "A refused press leaves nothing held");
    m = new Fake(home) { At = from }; using var c = new CancellationTokenSource(); using (var b = new HeldButton(m, new Hand(from), false, from, 9000, c.Token)) { Task.Run(c.Cancel).Wait(); Check(!m.IsDown, "Stop from another thread lets go at once, not at the next step"); }
}
{
    var m = new Fake(home) { At = from }; using (var b = new HeldButton(m, new Hand(from), false, from, 9000, default)) { m.Locked = true; b.Abort(); Check(m.IsDown, "While the PC is locked, Windows takes no release"); m.Locked = false; for (int i = 0; i < 100 && m.IsDown; i++) Thread.Sleep(10); Check(!m.IsDown, "It is let go as soon as the PC is unlocked"); }
}
// 5. Drawing.
{
    var line = Enumerable.Range(0, 60).Select(i => new Point(300 + i * 5, 300 + (int)(40 * Math.Sin(i / 5d)))).ToArray();
    var m = new Fake(home); MouseGesture.Strokes(m, [line], () => { }, null, default);
    Check(m.PressedAt == line[0] && m.ReleasedAt == line[^1] && line.Skip(1).All(p => m.Trail.Contains(p)) && m.At == home, "A line goes through every point and ends on the last");
    m = new Fake(home); using var c = new CancellationTokenSource(); m.Before = n => { if (n == 150) c.Cancel(); };
    Try(() => MouseGesture.Strokes(m, [line], () => { }, null, c.Token));
    Check(!m.IsDown && m.ReleasedAt != line[0] && line.Contains(m.ReleasedAt!.Value), "A stopped line ends where it is, with no stray stroke back");
}
{
    Point[][] lines = [[new(300, 300), new(400, 300)], [new(300, 500), new(400, 500)], [new(700, 300), new(700, 420)]]; int told = 0;
    var m = new Fake(home); MouseGesture.Strokes(m, lines, () => { }, n => told++, default);
    Check(m.Presses == 3 && m.Releases == 3 && told == 3 && m.Trail.All(p => p.Y is 300 or 500 || p.X == 700) && m.At == home, "Three lines are three strokes, with nothing drawn between them");
    int calls = m.Calls, held = 0, lost = 0;
    for (int at = 1; at <= calls; at++) {
        m = new Fake(home); bool fired = false; m.Before = n => { if (n == at && !fired) { fired = true; m.Hand(new(1500, 900)); } };
        var e = Try(() => MouseGesture.Strokes(m, lines, () => { }, null, default)); if (m.IsDown) held++; if (e != null && m.At != new Point(1500, 900)) lost++;
    }
    Check(held == 0 && lost == 0, $"Taking the mouse at each of {calls} moments of a drawing lets go and leaves it with you");
}
// 6. Exact pixels on displays left of and above the main one.
foreach (var all in new[] { new Rectangle(0, 0, 1920, 1080), new Rectangle(-2560, -300, 6400, 2460), new Rectangle(0, 0, 7680, 4320) }) {
    int off = 0; for (int i = 0; i < 4000; i++) { var p = new Point(all.Left + i * 7919 % all.Width, all.Top + i * 104729 % all.Height); var (x, y) = MouseGesture.Absolute(p, all); if (all.Left + (int)((long)x * all.Width / 65536) != p.X || all.Top + (int)((long)y * all.Height / 65536) != p.Y) off++; }
    Check(off == 0, $"Every point lands exactly on a {all.Width}×{all.Height} desktop");
}

// 7. The words.
MouseWords? R(string s) => MouseWords.Read(s);
foreach (var (say, act, name) in new[] { ("double-click report", "double", "report"), ("double click on the Trip folder", "double", "Trip folder"), ("Doubleclick “Budget 2024.xlsx”.", "double", "Budget 2024.xlsx"),
    ("right click Downloads", "right", "Downloads"), ("write click on report", "right", "report"), ("right-click this", "right", ""), ("double click that file", "double", ""), ("double click here", "double", ""), ("right click", "right", "") })
    Check(R(say) is { } w && w.Act == act && w.Name == name && w.Whole, $"“{say}”");
bool Drop(string say, string a, string b) => R(say) is { Act: "drag" } w && w.Drops.Contains((a, b));
Check(Drop("drag report.pdf to Trip", "report.pdf", "Trip") && Drop("drag and drop the photo onto the canvas", "photo", "canvas") && Drop("drop budget into Archive", "budget", "Archive"), "Drag A to B");
Check(Drop("drag Welcome to Paris into Trips", "Welcome to Paris", "Trips") && Drop("drag songs in order to Mix", "songs in order", "Mix"), "Names may contain “to” and “in”");
Check(Drop("drag this into Trip", "", "Trip") && R("drag this to Trip")!.Pointed, "Drag this");
Check(R("right-click report and choose Rename") is { Name: "report", Rest: "choose Rename", Whole: false } && R("drag a.txt to Trip then open Trip") is { Rest: "open Trip" } t && t.Drops.Contains(("a.txt", "Trip")), "A step after it is kept for later");
Check(R("double-click Rock and Roll") is { Name: "Rock and Roll", Whole: true }, "A name may contain “and”");
foreach (string no in new[] { "don't double-click report", "never right-click Save", "how do I right click on a Mac", "what is a double click", "drag the volume slider to 50", "drag chrome to monitor 2", "drag this window to the left screen",
    "drag the window to the left", "drop the volume to 20", "drag the volume to 20 percent", "drop me a pin in maps", "drop it", "drag race videos", "drag", "click report", "open report", "I double-clicked it", "drag it to the right" })
    Check(R(no) == null, $"Leaves “{no}” alone");
Check(MouseWords.OnlyShows("report.pdf") == true && MouseWords.OnlyShows("setup.exe") == false && MouseWords.OnlyShows("run.bat") == false && MouseWords.OnlyShows("photo.jpg.lnk") == false && MouseWords.OnlyShows("macro.docm") == false && MouseWords.OnlyShows("invoice.pdf.exe") == false && MouseWords.OnlyShows("Trip") == null, "Only files that just show something open without a question");
Check(MouseWords.NamesPlace("put all the cat photos into trip", "trip") && !MouseWords.NamesPlace("put the photos in pictures into trip", "pictures") && !MouseWords.NamesPlace("sort my photos in pictures", "pictures") && MouseWords.NamesPlace("move every report to the folder archive", "archive") && !MouseWords.NamesPlace("clean up my desktop", "recycle bin") && !MouseWords.NamesPlace("move it to trips", "trip"), "Only a place that was named counts");
Check(MouseWords.Several("drag all photos to Trip") && !MouseWords.Several("drag report to Trip") && !MouseWords.Several("drag invoice 12 to Trip") && MouseWords.Several("drag the three photos to Trip") && MouseWords.Several("drag the first 3 to Trip"), "One yes covers more items only when more were asked for");
string[] onDisk = ["a.txt", "b.txt", "b.jpg", "Trip", "invoice.pdf.exe", "setup.exe", "notes.txt"];
Check(MouseWords.RealName("a", onDisk) == "a.txt" && MouseWords.RealName("Trip", onDisk) == "Trip" && MouseWords.RealName("notes.txt", onDisk) == "notes.txt", "A name without its ending leads to the one file behind it");
Check(MouseWords.RealName("b", onDisk) == null && MouseWords.RealName("c", onDisk) == null && MouseWords.RealName("", onDisk) == null, "Two files with the same name, or none, prove nothing");
Check(MouseWords.OnlyShows(MouseWords.RealName("invoice.pdf", onDisk)!) == false && MouseWords.RealName("invoice.pdf", [.. onDisk, "invoice.pdf"]) == null, "A program that looks like a PDF is seen as a program");
// Letting go after a lock, and with something else over the start.
{
    Point rest = new(10, 10), begin = new(300, 300), end = new(900, 700);
    var m = new Fake(rest); m.Before = n => { if (n == 200) m.Locked = true; };
    try { MouseGesture.Drag(m, begin, end, () => { }, () => Task.FromResult(true), default); } catch (Exception) { }
    Thread.Sleep(150); int early = m.Releases; Interlocked.Add(ref m.Clock, 900_000); m.Before = null; m.Locked = false;
    for (int i = 0; i < 200 && m.IsDown; i++) Thread.Sleep(5);
    Check(early == 0 && !m.IsDown && m.Releases == 1 && m.Cancelled == 1 && m.CancelledBefore == 0, "After a lock of any length the button still goes up, once, and the drag was cancelled long before");
    m = new(rest); m.Before = n => { if (n == 200) { m.Window = 2; m.CoverAt = begin; } };
    try { MouseGesture.Drag(m, begin, end, () => { }, () => Task.FromResult(true), default); } catch (Exception) { }
    Check(!m.IsDown && m.Releases == 1 && m.ReleasedAt != begin && m.Cancelled == 1 && m.CancelledBefore == 0, "Another window over the start never gets the item: the drag is cancelled first");
    m = new(rest); m.Before = n => { if (n == 200) m.Window = 2; };
    try { MouseGesture.Drag(m, begin, end, () => { }, () => Task.FromResult(true), default); } catch (Exception) { }
    Check(m.ReleasedAt == begin && m.Cancelled == 1 && m.CancelledBefore == 0, "Also when the start looks free the drag is cancelled first, because its list can have scrolled");
    // Locked at every moment, and another window lies over the start afterwards.
    int all = new Func<int>(() => { var plain = new Fake(rest); MouseGesture.Drag(plain, begin, end, () => { }, Yes, default); return plain.Calls; })(), stuck = 0, carried = 0, pulled = 0, twice = 0, tries = 0;
    for (int at = 1; at <= all; at += 9) {
        m = new(rest); bool shut = false; m.Before = n => { if (n == at && !shut) { shut = true; m.Locked = true; } };
        var e = Try(() => MouseGesture.Drag(m, begin, end, () => { }, Yes, default)); m.Before = null; if (!shut || m.Presses == 0) continue;
        tries++; int ups = m.Releases; m.CoverAt = begin; m.At = new(1500, 200); m.Locked = false;
        for (int i = 0; i < 100 && m.IsDown; i++) Thread.Sleep(5);
        if (m.IsDown) stuck++; if (e == null && ups == 0) carried++; if (m.At != new Point(1500, 200)) pulled++; if (m.Releases - ups > 1) twice++;
        if (m.Trail.Count > 3 && m.Cancelled == 0 && e != null) carried++;
    }
    Check(tries > 40 && stuck == 0 && carried == 0 && pulled == 0 && twice == 0, $"Locked at any of {tries} moments: the drag is cancelled at once, and after unlocking one release comes that doesn't move the pointer");
    // Windows takes no input, and meanwhile the person presses their own button.
    m = new(rest); m.Before = n => { if (n == 200) m.Locked = true; }; Try(() => MouseGesture.Drag(m, begin, end, () => { }, Yes, default)); m.Before = null;
    Thread.Sleep(300); m.Press(new(1400, 500)); int before = m.Releases; m.Locked = false; Thread.Sleep(250);
    Check(m.IsDown && m.Releases == before && m.At == new Point(1400, 500), "A late release never ends a press of the person's own");
    m = new(rest) { RefusePress = true }; Try(() => MouseGesture.Drag(m, begin, end, () => { }, Yes, default)); Thread.Sleep(150);
    Check(m.Releases == 0 && m.Presses == 0, "After a press that Windows refused nothing is let go, because nothing was held");
    Fake Owed(bool own=false, int stuck2 = 0) { var o = new Fake(rest) { OwnDrag = own, StuckReleases = stuck2 }; o.Before = n => { if (n == 200) o.Locked = true; }; Try(() => MouseGesture.Drag(o, begin, end, () => { }, Yes, default)); o.Before = null; return o; }
    m = Owed(); m.Turn(); Thread.Sleep(30); m.Locked = false; for (int i = 0; i < 100 && m.IsDown; i++) Thread.Sleep(5);
    Check(!m.IsDown, "Turning the wheel or another button doesn't end the release that is still owed");
    m = Owed(stuck2: 5); m.Locked = false; for (int i = 0; i < 800 && m.IsDown; i++) Thread.Sleep(5);
    Check(!m.IsDown && m.Releases == 6, $"A button that stays down is let go again and again, not only three times ({m.Releases})");
    m = Owed(own: true); m.At = new(1500, 200); m.Locked = false; for (int i = 0; i < 400 && (m.IsDown || m.At != new Point(1500, 200)); i++) Thread.Sleep(5); Thread.Sleep(20);
    Check(m.Cancelled == 0 && m.ReleasedAt == begin && m.At == new Point(1500, 200), "A program with its own kind of drag gets no Esc. After the lock the item goes back to its start, and the pointer to the person");
    m = Owed(own: true); m.CoverAt = begin; m.At = new(1500, 200); m.Locked = false; for (int i = 0; i < 100 && m.IsDown; i++) Thread.Sleep(5);
    Check(!m.IsDown && m.ReleasedAt != begin, "Never onto another window that lies over the start by then");
    // Esc could close a dialog while no drag has begun.
    int early2 = 0; for (int at = 1; at < 60; at++) { m = new(rest); bool shut = false; m.Before = n => { if (n == at && !shut) { shut = true; m.Window = 2; } }; Try(() => MouseGesture.Drag(m, begin, end, () => { }, Yes, default)); if (m.Cancelled != 0 && m.Trail.All(p => Math.Abs(p.X - begin.X) < 5 && Math.Abs(p.Y - begin.Y) < 5)) early2++; }
    Check(early2 == 0, "Before the item has really moved, no Esc is sent");
}
foreach (string said in new[] { "drag all the photos except beach to trip", "drag every photo to trip but not beach", "move all photos into trip but leave beach", "don't drag beach to trip", "all but beach", "drag all the photos but beach to trip", "drag all the photos with the exception of beach to trip", "drag all the photos to trip, exclude beach", "drag all photos to trip minus beach", "drag all the photos to trip, beach stays here", "drag everything to trip save beach" }) Check(MouseWords.LeavesOut(said), "Leaves something out: " + said);
foreach (string said in new[] { "drag beach to trip", "drag all the photos to trip", "drag notes to trip" }) Check(!MouseWords.LeavesOut(said), "Leaves nothing out: " + said);
foreach (string place in new[] { "onedrive", "google drive", "printer", "family group", "startup", "my drive", "nextcloud", "dropbox personal" }) Check(MouseWords.SendsAway(place), "May send it away: " + place);
Check(!MouseWords.SendsAway("trip") && !MouseWords.SendsAway("photos"), "An ordinary folder sends nothing");

{
    using var one = new HeldMouse(new Fake(home), default, watching: false);
    Check(Try(() => new HeldMouse(new Fake(home), default, watching: false)) is InvalidOperationException && Try(() => MouseGesture.Click(new Fake(home), from, 2, false, () => { }, default)) is InvalidOperationException, "Only one part of GODVIEW uses the mouse at a time");
    one.Dispose(); Check(Try(() => new HeldMouse(new Fake(home), default, watching: false).Dispose()) == null, "And the next one can, once it is done");
    var lost = new HeldMouse(new Fake(home), default, watching: false); Try(() => lost.Press(from, () => throw new InvalidOperationException("gone")));
    Check(Try(() => new HeldMouse(new Fake(home), default, watching: false).Dispose()) == null, "One that failed doesn't block the next one"); lost.Dispose();
    var m = new Fake(home); using var drop = new HeldMouse(m, default, watching: false); drop.Press(from, () => { }, back: true); drop.To(to, 80);
    Check(Try(() => drop.Release()) is InvalidOperationException && m.ReleasedAt == from && m.Cancelled == 1, "Something that can be dropped is never let go without a look at the place");
}
// Live mode: a click, a quick drag, and holding the button while following something.
string Why(Action a) { try { a(); return ""; } catch (Exception e) { return e.GetType().Name + ": " + e.Message; } }
{
    Point rest = new(10, 10), spot = new(200, 150);
    var m = new Fake(rest);
    using (var h = new HeldMouse(m, default, watching: false)) { h.Click(spot, () => { }); Check(m.PressedAt == spot && m.ReleasedAt == spot && m.Presses == 1 && m.Releases == 1 && !h.Holding, "Live: a click is one press and one release in one place"); }
    Check(m.At == rest && m.Clock < 100, $"Live: a click takes under a tenth of a second, and the mouse goes back ({m.Clock} ms)");
    m = new(rest);
    using (var h = new HeldMouse(m, default, watching: false)) {
        h.Press(spot, () => { }); h.To(new(400, 300), 200); long took = m.Clock; h.Release();
        Check(m.ReleasedAt == new Point(400, 300) && m.Releases == 1 && took is >= 190 and < 300 && m.Trail.Count > 20, $"Live: a drag of 200 ms glides there ({took} ms)");
    }
    m = new(rest);
    using (var h = new HeldMouse(m, default, watching: false)) {
        h.Press(spot, () => { });
        for (int i = 0; i < 100; i++) { h.To(new(200 + i * 3, 150 + i % 7)); m.Wait(30); h.Look(); }
        Check(h.Holding && m.Trail.Count == 100 && m.Releases == 0, "Live: it follows 100 new places in 3 seconds with one press");
        h.Release();
    }
    Check(m.Releases == 1 && m.At == rest, "Live: then it lets go once");
    m = new(rest);
    using (var h = new HeldMouse(m, default, watching: false)) {
        h.Press(spot, () => { }); int seen = 0; while (m.IsDown && seen++ < 400) { m.Wait(30); h.Look(); }
        Check(!m.IsDown && m.Clock is > 4900 and < 5200 && Why(() => h.To(spot)).Contains("as long as I may"), $"Live: nothing is held longer than five seconds ({m.Clock} ms)");
    }
    foreach (bool covered in new[] { false, true }) {
        m = new(rest);
        using (var h = new HeldMouse(m, default, watching: false)) {
            h.Press(spot, () => { }); h.To(new(250, 150)); m.Hand(new(290, 180)); if (covered) m.At = new(250, 150);
            h.Look(); Check(!m.IsDown && m.Releases == 1, covered ? "Live: a movement that a step covered lets go too" : "Live: the person's mouse lets go between two places");
            int sends = m.Sends; Check(Why(() => h.To(spot)).Contains("You moved") && Why(() => h.Press(spot, () => { })).Contains("You moved") && m.Sends == sends, "Live: after that nothing moves or presses again");
        }
        Check(m.At == new Point(290, 180), "Live: the mouse stays where the person has it");
    }
    using (var stop = new CancellationTokenSource()) {
        m = new(rest); using var h = new HeldMouse(m, stop.Token, watching: false);
        h.Press(spot, () => { }, back: true); h.To(new(500, 400)); stop.Cancel();
        Check(!m.IsDown && m.LetGoFirst(spot) && Why(() => h.To(spot)).StartsWith("OperationCanceled"), "Live: stop lets go at once, back where it began");
    }
    m = new(rest); using (var h = new HeldMouse(m, default, watching: false))
        Check(Why(() => h.Click(spot, () => throw new InvalidOperationException("The picture changed."))).Contains("The picture changed") && m.Presses == 0, "Live: a wrong picture means no press");
    Check(m.At == rest, "Live: and the mouse goes back");
    m = new(rest); using (var h = new HeldMouse(m, default, watching: false)) {
        h.Press(spot, () => { }, back: true); h.To(new(500, 400));
        Why(() => h.Release(() => throw new InvalidOperationException("Not the place."))); Check(m.LetGoFirst(spot) && m.Releases == 1, "Live: a wrong place to drop it means back where it began");
    }
    m = new(rest); using (var h = new HeldMouse(m, default, watching: false)) { h.Press(spot, () => { }); m.Window = 2; h.Look(); Check(!m.IsDown, "Live: another window in front lets go"); }
    m = new(rest); using (var h = new HeldMouse(m, default, watching: false)) { h.Press(spot, () => { }); m.Key = true; h.Look(); Check(!m.IsDown, "Live: a key lets go"); }
    m = new(rest) { Key = true }; Check(Why(() => new HeldMouse(m, default, watching: false)).Contains("held down") && m.Sends == 0, "Live: it doesn't start while the person holds a key");
    m = new(rest); using (var h = new HeldMouse(m, default, watching: false)) { h.Press(spot, () => { }); }
    Check(!m.IsDown && m.Releases == 1 && m.At == rest, "Live: forgetting to let go still lets go");
    // The real watch, with a mouse that moves while nobody asks.
    m = new(rest) { RealTime = true }; using (var h = new HeldMouse(m, default)) { h.Press(spot, () => { }); m.Hand(new(300, 300)); var time = System.Diagnostics.Stopwatch.StartNew(); while (m.IsDown && time.ElapsedMilliseconds < 1000) Thread.Sleep(1); Check(!m.IsDown && time.ElapsedMilliseconds < 250, "Live: the watch sees the person by itself"); }
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

sealed class Fake(Point home) : IMouseWire
{
    internal readonly List<string> Told = []; public void Guard(MouseGuard.Hold? hold) => Told.Add(MouseGuard.Say(hold));
    readonly object gate = new();
    internal Point At = home; internal bool IsDown, Right, Key, Person, RefuseMoves, RefusePress, RealTime, Locked, Hidden; internal nint Window = 1;
    internal int Presses, Releases, Sends, Calls, StuckReleases; internal long Clock; internal Point? PressedAt, ReleasedAt;
    internal List<Point> Trail = []; readonly List<Point> releases = []; internal Action<int>? Before;
    void Tick() { int n; lock (gate) n = ++Calls; Before?.Invoke(n); }
    internal bool LetGoFirst(Point p) => releases.Count > 0 && releases[0] == p;
    public Point? Where() { Tick(); return Hidden ? null : At; }
    public bool Down(bool right) { Tick(); return IsDown && right == Right; }
    public bool Others(bool? holding) { Tick(); return Key; }
    public nint Front() { Tick(); return Window; }
    public bool Send(Point? to, bool? press, bool right) {
        Tick();
        lock (gate) {
            Sends++;
            if (Locked) return false;
            if (RefuseMoves && press == null) return false;
            if (press == true && RefusePress) return false;
            if (to is { } p) { At = p; tally?.Own(p); if (IsDown) Trail.Add(p); }
            if (press == true) { IsDown = true; Right = right; Presses++; PressedAt = At; }
            if (press == false) { Releases++; releases.Add(At); ReleasedAt = At; if (StuckReleases-- <= 0) IsDown = false; }
            return true;
        }
    }
    public void Wait(int ms) { Tick(); Interlocked.Add(ref Clock, ms); if (RealTime) Thread.Sleep(ms); }
    public long Now => Interlocked.Read(ref Clock);
    // What the person's own mouse does, also between two steps that would cover it.
    MouseTally? tally; internal bool Deaf;
    internal nint Over = 1, Cancelled; internal int CancelledBefore = -1; internal Point? CoverAt;
    public nint Under(Point p) => Locked ? 0 : CoverAt == p ? 2 : Over;
    public void Cancel(nint window) { Cancelled = window; CancelledBefore = Releases; }
    internal void Hand(Point p, bool button = false) { tally?.Theirs(p.X - At.X, p.Y - At.Y, button); At = p; }
    public IDisposable? Listen(Point at) { tally = Deaf ? null : new(at); return null; }
    public Point? Taken() => tally?.Taken;
    public bool Pressed(bool right) => tally?.Pressed(right ? 2 : 1) == true;
    internal bool OwnDrag; public bool Dragging(nint window) => !OwnDrag && Cancelled == 0 && IsDown;
    internal void Turn() => tally?.Theirs(0, 0, true, 0);
    // The person presses their own button. Windows shows one state for both.
    internal void Press(Point p) { Hand(p, true); IsDown = true; }
}
