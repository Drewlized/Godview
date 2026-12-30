using System.Drawing;
using DrewOrbit;

// Usage: dotnet run --project tests/paint-sketch [-- <folder for one text file of points per shape>]
// Checks words, lines and placement. Paint is not opened and nothing is drawn.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; if (!ok || args.Length == 0) Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
PaintSketch? R(string s, bool inPaint = false) => PaintSketch.Read(s, inPaint);
if (args.Length > 0) foreach (var n in PaintSketch.Names) File.WriteAllLines(Path.Combine(args[0], n + ".txt"), PaintSketch.Lines(n).Select(l => string.Join(" ", l.Select(p => FormattableString.Invariant($"{p.X:0.0},{p.Y:0.0}")))));

Check(R("open Paint and draw a red star") is { Known: ["star"], Ink: "red", Here: false }, "A star in a color, on a new canvas");
Check(R("draw a star in paint") is { Known: ["star"], Ink: "" } && R("in ms paint, draw me a big heart") is { Known: ["heart"], Size: > .9 } && R("open microsoft paint and then sketch a little house") is { Known: ["house"], Size: < .4 }, "Other ways to say it");
Check(R("draw a house and a tree in paint") is { Known: ["house", "tree"] } && R("draw a sun, a house and a tree in paint") is { Known: ["sun", "house", "tree"] }, "Several things side by side");
Check(R("draw a dragon in paint") is { Known: [], Subject: "dragon" } && R("draw a cat riding a bike in paint") is { Known: [], Subject: "cat riding a bike" }, "Anything else is left to the model to plan");
Check(R("draw a star") == null && R("draw a star", true) is { Here: false }, "Without Paint in the words or in front, it isn't about Paint");
Check(R("draw a star here", true) is { Here: true, Pointed: true } && R("draw a heart in this picture", true) is { Here: true, Pointed: false } && R("add a sun to my drawing", true) is { Known: ["sun"], Here: true } && R("draw a star in paint here") is { Here: true }, "Only “here” or “in this picture” uses the picture that is open");
foreach (string no in new[] { "don't draw a star in paint", "draw a star in paint and save it", "how do I draw a star in paint", "open paint", "draw a star in photoshop", "draw a star in paint then email it to Sam", "make a paint folder", "add milk to my list", "paint", "draw", "draw a star and send it in paint" })
    Check(R(no) == null, $"Leaves “{no}” alone");
Check(R("add a comment", true) == null && R("create a new file", true) == null && R("put it away", true) == null, "With Paint open, “add” and “create” need a place in the picture");

foreach (string n in PaintSketch.Names) {
    var lines = PaintSketch.Lines(n); var all = lines.SelectMany(l => l).ToArray();
    Check(all.All(p => p.X is >= -.5f and <= 100.5f && p.Y is >= -.5f and <= 100.5f) && lines.All(l => l.Length > 1) && all.Max(p => p.X) - all.Min(p => p.X) > 55, n + " fits its square");
}
// The model's drawing.
string good = """{"shapes":[["oval",50,40,20,15],["line",10,90,90,90],["box",20,60,60,90],["arc",50,50,20,20,0,180]]}""";
Check(PaintSketch.FromModel(good) is { Length: 4 }, "A good plan is used");
foreach (string bad in new[] { "", "{", "[]", "{}", """{"shapes":[]}""", """{"shapes":[["oval",50,40,200,15]]}""", """{"shapes":[["line",10,90,9000,90]]}""", """{"shapes":[["fill",50,40,20,15]]}""", """{"shapes":[["line",10,"90",90,90]]}""",
    """{"shapes":[["line",10,90,90]]}""", """{"shapes":[["oval",50,50,2,2]]}""", """{"shapes":[["oval",50,40,-20,15]]}""", good[..60], """{"shapes":"star"}""" })
    Check(PaintSketch.FromModel(bad) == null, "Refuses a bad plan: " + (bad.Length > 50 ? bad[..50] + "…" : bad));

// Where it fits: a window with a ribbon, a white canvas and a gray desk.
var canvas = new Rectangle(40, 180, 900, 500); var stain = new Rectangle(60, 200, 300, 300);
bool Empty(int x, int y) => canvas.Contains(x, y);
var room = PaintSketch.Blank(1200, 800, Empty);
Check(canvas.Contains(room) && room.Width > 880 && room.Height > 480, $"Finds the canvas ({room})");
var beside = PaintSketch.Blank(1200, 800, (x, y) => Empty(x, y) && !stain.Contains(x, y));
Check(canvas.Contains(beside) && !beside.IntersectsWith(stain) && beside.Width > 500, $"In a picture with something in it, takes the empty part ({beside})");
Check(PaintSketch.Blank(1200, 800, (x, y) => false).IsEmpty && PaintSketch.Blank(3, 3, (x, y) => true).IsEmpty, "No white, no canvas");
bool Inside(List<Point[]>? l, Rectangle r) => l != null && l.All(line => line.All(r.Contains));
int outside = 0; foreach (var n in PaintSketch.Names) foreach (double size in new[] { .35, .7, .92 }) if (!Inside(PaintSketch.Place([PaintSketch.Lines(n)], room, size), room)) outside++;
Check(outside == 0, "Every shape in every size stays on the canvas");
var three = PaintSketch.Place([PaintSketch.Lines("sun"), PaintSketch.Lines("house"), PaintSketch.Lines("tree")], room, .92);
Check(Inside(three, room), "Three drawings side by side stay on the canvas");
Check(PaintSketch.Place([PaintSketch.Lines("star")], room, .7, new Point(500, 400)) is { } at && Math.Abs(at[0].Average(p => p.X) - 500) < 25, "Here means around the pointer");
Check(PaintSketch.Place([PaintSketch.Lines("star")], room, .7, new Point(60, 200)) == null && PaintSketch.Place([PaintSketch.Lines("star")], beside, .7, new Point(200, 300)) == null, "Not over the edge, and not over something that is already there");
Check(PaintSketch.Place([PaintSketch.Lines("star")], new(0, 0, 80, 80), .7) == null, "Too little room means no drawing");
Check(PaintSketch.LooksLike("red", Color.FromArgb(237, 28, 36)) && PaintSketch.LooksLike("blue", Color.FromArgb(63, 72, 204)) && PaintSketch.LooksLike("", Color.Black) && !PaintSketch.LooksLike("red", Color.Black) && PaintSketch.LooksLike("green", Color.FromArgb(34, 177, 76)) && PaintSketch.LooksLike("purple", Color.FromArgb(163, 73, 164)), "It only claims a color that it can see");
// Classic Paint's palette as it looks at 1024 by 768: squares of 18 with a border, five of the ten in the first row.
Color Palette(int x, int y, bool red) { int n = x / 21, a = x % 21, b = y % 21; Color[] row = [Color.Black, Color.FromArgb(136, 0, 21), red ? Color.FromArgb(237, 28, 36) : Color.White, Color.FromArgb(255, 127, 39), Color.FromArgb(34, 177, 76)]; return n > 4 || y > 20 || a > 17 || b > 17 ? Color.White : a is 0 or 17 || b is 0 or 17 ? Color.Gray : row[n]; }
Check(PaintSketch.Swatch(120, 60, (x, y) => Palette(x, y, true), "red") is { X: >= 48 and <= 53, Y: >= 6 and <= 11 }, "Red is found in the middle of its square, not the dark red beside it");
Check(PaintSketch.Swatch(120, 60, (x, y) => Palette(x, y, false), "red") is null && PaintSketch.Swatch(120, 60, (x, y) => Palette(x, y, true), "blue") is null, "A color that isn't there is not guessed");
Check(new[] { "red", "orange", "yellow", "green", "blue", "purple", "pink", "brown", "gray" }.All(c => PaintSketch.Swatch(30, 30, (x, y) => c switch { "red" => Color.FromArgb(237, 28, 36), "orange" => Color.FromArgb(255, 127, 39), "yellow" => Color.FromArgb(255, 242, 0), "green" => Color.FromArgb(34, 177, 76), "blue" => Color.FromArgb(63, 72, 204), "purple" => Color.FromArgb(163, 73, 164), "pink" => Color.FromArgb(255, 174, 201), "brown" => Color.FromArgb(185, 122, 87), _ => Color.FromArgb(127, 127, 127) }, c) != null), "Every color name fits Paint's own square");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
