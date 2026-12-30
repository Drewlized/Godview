using System.Drawing;
using DrewOrbit;

// Usage: dotnet run --project tests/pointer-glide [-- <file with one phrase per line>]
// Checks the pure rules of the assistant's own arrow: path, time, takeover and spoken speeds. No window or input is used.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; if (!ok || args.Length == 0) Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }

if (args.Length > 0) {
    foreach (string line in File.ReadLines(args[0])) if (PointerPaceRequest.Read(line, PointerPace.Normal) is { } p) Console.WriteLine($"{p}: {line}");
    return 0;
}

// Two displays side by side at 100% and 200%, and one that starts lower with a gap before it.
var left = new Rectangle(0, 0, 1920, 1080); var right = new Rectangle(1920, 0, 3840, 2160); var far = new Rectangle(-2000, 700, 1900, 1000);
Rectangle[] all = [left, right, far];
double Scale(Point p) => right.Contains(p) ? 2 : 1;
Point Place(Point p) => all.Any(b => b.Contains(p)) ? p : all.Select(b => new Point(Math.Clamp(p.X, b.Left, b.Right - 1), Math.Clamp(p.Y, b.Top, b.Bottom - 1)))
    .MinBy(q => (long)(q.X - p.X) * (q.X - p.X) + (long)(q.Y - p.Y) * (q.Y - p.Y));
PointerGlide Trip(Point a, Point b, PointerPace pace = PointerPace.Normal) => new(a, b, pace, Place, Scale);
double Length(Point a, Point b) => Math.Sqrt(Math.Pow((double)a.X - b.X, 2) + Math.Pow((double)a.Y - b.Y, 2));

var across = Trip(new(100, 100), new(1700, 900));
Check(across.At(0) == new Point(100, 100) && across.At(across.Duration) == new Point(1700, 900) && across.At(99999) == new Point(1700, 900), "Starts at the start and ends exactly on the target");
Check(across.Duration is > 900 and <= 1200, $"Normal takes about a second across a display ({across.Duration:0} ms)");
Check(Trip(new(100, 100), new(200, 100)).Duration is > 300 and < 500, "Normal is visible for a short trip");
Check(Trip(new(100, 100), new(1700, 900), PointerPace.Slow).Duration > across.Duration * 1.5, "Slow is slower than normal");
Check(Trip(new(100, 100), new(1700, 900), PointerPace.Fast).Duration is > 200 and < 500, "Fast is a short glide");
var instant = Trip(new(100, 100), new(1700, 900), PointerPace.Instant);
Check(instant.Duration == 0 && instant.Rest == 0 && instant.At(0) == new Point(1700, 900), "Instant is on the target at once");
Check(Trip(new(50, 50), new(51, 50)) is { Duration: 0, Rest: 0 }, "Already there: no wait");
Check(Trip(new(0, 0), new(5759, 2159), PointerPace.Slow).Duration <= 2300, "The longest slow trip is still short");

// Frames about 8 ms apart never jump, in the size a person sees.
foreach (var (a, b, name) in new[] {
    (new Point(100, 100), new Point(1700, 900), "one display"), (new Point(1000, 500), new Point(4500, 1500), "100% to 200%"),
    (new Point(4500, 1500), new Point(1000, 500), "200% to 100%"), (new Point(1910, 500), new Point(1930, 520), "a short trip over the edge") }) {
    var glide = Trip(a, b); var spots = Enumerable.Range(0, (int)(glide.Duration / 8) + 2).Select(i => glide.At(i * 8)).ToArray();
    var seen = spots.Skip(1).Zip(spots, (p, q) => Length(p, q) / Math.Max(Scale(p), Scale(q))).ToArray();
    double total = seen.Sum(), average = total / seen.Length;
    Check(seen.Max() <= average * 1.7 + 2, $"No jump on {name} (largest step {seen.Max():0.0}, average {average:0.0})");
    Check(seen[0] <= average + 1.5 && seen[^2] <= average + 1.5, $"Starts and stops gently on {name}");
    Check(spots.All(p => all.Any(d => d.Contains(p))), $"Stays on a display on {name}");
    Check(spots.Skip(1).Zip(spots, (p, q) => Length(p, b) <= Length(q, b) + 1.5).All(x => x), $"Never turns back on {name}");
    Check(spots[^1] == b, $"Arrives on {name}");
}
// Half of the visible path takes half of the time, wherever the scaling changes.
var mixed = Trip(new(960, 500), new(3840, 500));
Check(Math.Abs(mixed.At(mixed.Duration / 2).X - 1920) < 25, $"960 px at 100% look as long as 1920 px at 200% ({mixed.At(mixed.Duration / 2)})");
var gap = Trip(new(-500, 1600), new(1000, 200));
var gapSpots = Enumerable.Range(0, (int)(gap.Duration / 8) + 2).Select(i => gap.At(i * 8)).ToArray();
Check(gapSpots.All(p => all.Any(d => d.Contains(p))) && gapSpots[^1] == new Point(1000, 200), "Crosses a gap between displays without leaving them");
int still = 0, longest = 0; for (int i = 5; i < gapSpots.Length - 5; i++) { still = gapSpots[i] == gapSpots[i - 1] ? still + 1 : 0; longest = Math.Max(longest, still); }
Check(longest <= 4, $"Does not wait at the gap ({longest} equal frames)");

// Takeover: only the real cursor and keys count, and they count at once.
string? After(Point start, bool heldAtStart, params (Point? At, bool Held)[] frames) { var w = new PointerGlide.Watch(start, heldAtStart); foreach (var f in frames) if (w.Check(f.At, f.Held) is { } s) return s; return null; }
Point hand = new(400, 300);
Check(After(hand, false, Enumerable.Range(0, 200).Select(_ => ((Point?)hand, false)).ToArray()) == null, "A still mouse never stops the arrow, however far the arrow goes");
Check(After(hand, false, (hand, false), (new(404, 300), false)) == "You moved the mouse. I stopped.", "Moving the real mouse stops on that frame");
Check(After(hand, false, (new(402, 299), false), (new(398, 302), false)) == null, "A resting hand is not a takeover");
Check(After(hand, false, (new(402, 300), false), (new(403, 300), false), (new(404, 300), false)) != null, "Slow movement adds up from the start");
Check(After(hand, false, (hand, true)) == "You pressed a key or button. I stopped.", "A key or click stops");
Check(After(hand, true, (hand, true), (hand, true)) == null, "A key that was already down does not");
Check(After(hand, true, (hand, true), (hand, false), (hand, true)) != null, "Pressing it again does");
Check(After(hand, false, (null, false)) != null, "An unreadable cursor stops");

// Spoken speeds.
void Says(PointerPace? want, PointerPace now, params string[] lines) { foreach (string q in lines) { var got = PointerPaceRequest.Read(q, now); Check(got == want, $"“{q}” from {now} gives {want?.ToString() ?? "nothing"}, got {got?.ToString() ?? "nothing"}"); } }
Says(PointerPace.Slow, PointerPace.Instant, "Set the mouse speed to slow.", "make the pointer slow", "move the mouse slowly", "can you move the mouse slowly please", "mouse speed slow", "change your cursor speed to slow", "Godview, make your mouse go slowly", "use a slow pointer");
Says(PointerPace.Normal, PointerPace.Slow, "set the pointer speed back to normal", "pointer speed normal", "make the mouse move at normal speed", "put the mouse on default", "set pointer speed to medium");
Says(PointerPace.Fast, PointerPace.Slow, "make the mouse fast", "set mouse speed to fast", "move your pointer quickly");
Says(PointerPace.Instant, PointerPace.Slow, "make the mouse instant", "use an instant pointer", "set the pointer speed to instant", "make the mouse jump");
Says(PointerPace.Slow, PointerPace.Normal, "make the mouse slower", "make the mouse a bit slower", "slow down the mouse", "slow the pointer down", "could you slow down the mouse a little?", "the mouse moves too fast", "the mouse is moving way too fast",
    "you move the mouse too quickly", "don't move the mouse so fast", "stop moving the mouse so fast", "please make the cursor move slower", "reduce the pointer speed", "use a slower mouse");
Says(PointerPace.Fast, PointerPace.Normal, "make the mouse faster", "make the mouse snappier", "speed up the pointer", "speed the mouse up", "the pointer is too slow", "increase the pointer speed", "move the mouse faster");
Says(PointerPace.Slow, PointerPace.Slow, "make the mouse slower"); Says(PointerPace.Instant, PointerPace.Instant, "make the pointer faster");
Says(null, PointerPace.Normal, "open mouse settings", "change the mouse speed", "make my mouse faster", "my mouse is too slow", "set the Windows mouse speed to fast", "make the mouse pointer bigger", "move the mouse to the left screen", "move the mouse slowly to the search box",
    "how do I make the mouse faster?", "is the mouse too fast?", "why is the mouse so slow", "type make the mouse faster", "search for a fast mouse", "make the video faster", "slow down", "speed up the video", "click slow", "talk slower", "set mouse speed to 10", "make the text cursor slower",
    "the mouse is not working", "make \"the mouse\" faster", "don't make the mouse faster", "make the mouse faster and open Chrome");

// The saved choice.
Check(PointerPaceRequest.Effective(null, 1, false) == PointerPace.Normal, "New people get normal");
Check(PointerPaceRequest.Effective(null, 2, false) == PointerPace.Fast && PointerPaceRequest.Effective(null, .5, false) == PointerPace.Slow, "The old slider carries over");
Check(PointerPaceRequest.Effective(null, 1, true) == PointerPace.Instant, "Reduced motion does not glide by itself");
Check(PointerPaceRequest.Effective(PointerPace.Slow, 1, true) == PointerPace.Slow, "A choice wins over reduced motion");
Check(PointerPaceRequest.Saved("Fast") == PointerPace.Fast && PointerPaceRequest.Saved(null) == null && PointerPaceRequest.Saved("9") == null && PointerPaceRequest.Saved("warp") == null, "Only known names are read from the settings file");
Check(PointerPaceRequest.Reply(PointerPace.Normal, PointerPace.Slow) == "My pointer now glides slowly. Your own mouse is unchanged.", "The reply says whose pointer changed");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
