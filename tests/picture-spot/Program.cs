using System.Drawing;
using DrewOrbit;

int failed = 0, count = 0;
void Check(bool ok, string name) { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + name); } }
byte[] Icon(Func<int, int, bool> ink, int noise = 0, int shiftX = 0, (int R, int G, int B)? color = null)
{
    var r = new Random(4); var p = new byte[PictureSpot.Size]; var c = color ?? (220, 220, 220);
    for (int y = 0; y < PictureSpot.Down; y++) for (int x = 0; x < PictureSpot.Across; x++) for (int i = 0; i < 3; i++)
        p[3 * (y * PictureSpot.Across + x) + i] = (byte)Math.Clamp((ink(x - shiftX, y) ? i == 0 ? c.R : i == 1 ? c.G : c.B : 40) + r.Next(-noise, noise + 1), 0, 255);
    return p;
}
bool Play(int x, int y) => x >= 13 && x <= 19 && y >= 4 && y <= 12 && x - 13 <= 8 - Math.Abs(y - 8) * 2;
bool Pause(int x, int y) => y is >= 4 and <= 12 && x is 13 or 14 or 18 or 19;
Check(PictureSpot.Same(Icon(Play), Icon(Play, 5)), "picture noise is ignored");
Check(!PictureSpot.Same(Icon(Play), Icon(Pause)), "play turning into pause is noticed");
Check(!PictureSpot.Same(Icon(Play), Icon(Play, 0, 2)), "a button that moved is noticed");
Check(!PictureSpot.Same(Icon(Play), Icon((_, _) => false)), "a button that went away is noticed");
Check(!PictureSpot.Same(Icon(Play, color: (200, 30, 30)), Icon(Play, color: (120, 70, 20))), "an icon that only changed its color is noticed");
Check(PictureSpot.Empty(Enumerable.Range(0, PictureSpot.Size).Select(i => (byte)(i % 3 == 0 ? 200 : 30)).ToArray()), "a plain colored area is empty");
Check(!PictureSpot.Same([], []) && !PictureSpot.Same(Icon(Play), new byte[3]), "a missing picture never matches");
Check(PictureSpot.Empty(Icon((_, _) => false, 3)) && !PictureSpot.Empty(Icon(Play)), "an empty place is recognised");

(string, RectangleF)[] words = [("Buy", new(100, 20, 30, 16)), ("now", new(136, 20, 30, 16)), ("Library", new(300, 20, 60, 16)), ("Play", new(300, 60, 34, 16))];
Check(PictureSpot.Label(words, new(150, 28)) == "Buy now", "both words of a button are read");
Check(PictureSpot.Label(words, new(330, 28)) == "Library", "a word farther along the line is another button");
Check(PictureSpot.Label(words, new(310, 68)) == "Play", "the line below is another button");
Check(PictureSpot.Label(words, new(230, 28)) == "", "an icon has no name");
Check(PictureSpot.Nearby(words, new(200, 28)).Contains("now"), "words beside an icon are looked at");
Check(PictureSpot.Nearby(words, new(700, 300)) == "", "words far away are not");

(string, RectangleF)[] pair = [("Files", new(20, 20, 40, 16)), ("Merge", new(66, 20, 44, 16)), ("Watch", new(300, 20, 44, 16)), ("Bid", new(350, 20, 24, 16)), ("now", new(380, 20, 30, 16)), ("Rent", new(700, 20, 34, 16))];
Check(PictureSpot.Phrases(pair, new(90, 28)).Contains("Merge"), "a risky word beside another word is looked at alone");
Check(PictureSpot.Phrases(pair, new(362, 28)).Contains("Bid now"), "two words of a button are looked at without the word before them");
(string, RectangleF)[] bar = [("Open", new(268, 60, 70, 16)), ("Delete", new(468, 60, 66, 16)), ("Bid", new(700, 60, 24, 16)), ("now", new(750, 60, 30, 16))];
Check(!PictureSpot.Phrases(bar, new(315, 68)).Any(p => p.Contains("Delete")), "a risky button further along the bar doesn't speak for this one");
Check(PictureSpot.Phrases(bar, new(420, 68)).Contains("Delete"), "a risky button close to the spot still counts");
Check(PictureSpot.Phrases(bar, new(712, 68)).Contains("Bid now"), "words of one button with a wide space still belong together");
Check(PictureSpot.Phrases(pair, new(440, 28)).Contains("Bid now"), "the wide edge of a button still finds its words");
Check(!PictureSpot.Phrases(pair, new(90, 28)).Contains("Rent") && PictureSpot.Phrases(pair, new(500, 400)).Count == 0, "words far away stay out");

foreach (var (origin, size) in new[] { (0, 1920), (-2560, 6400), (-1080, 5000), (0, 2560) })
    for (int p = origin; p < origin + size; p++)
        if ((int)((long)PictureSpot.Absolute(p, origin, size) * size / 65536) + origin != p) { Check(false, $"pixel {p} of {size}"); break; }
Check(true, "every pixel on several displays is reached exactly");
Console.WriteLine(failed == 0 ? $"All {count} picture spot checks passed." : failed + " failed.");
return failed;
