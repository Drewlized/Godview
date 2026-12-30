using System.Drawing;
using DrewOrbit;

int failed = 0, count = 0;
void Check(bool ok, string name) { count++; if (!ok) { failed++; Console.WriteLine("FAIL " + name); } }
byte[] Icon(Func<int, int, bool> ink, int noise = 0, int shiftX = 0)
{
    var r = new Random(4); var p = new byte[PictureSpot.Across * PictureSpot.Down];
    for (int y = 0; y < PictureSpot.Down; y++) for (int x = 0; x < PictureSpot.Across; x++)
        p[y * PictureSpot.Across + x] = (byte)Math.Clamp((ink(x - shiftX, y) ? 220 : 40) + r.Next(-noise, noise + 1), 0, 255);
    return p;
}
bool Play(int x, int y) => x >= 13 && x <= 19 && y >= 4 && y <= 12 && x - 13 <= 8 - Math.Abs(y - 8) * 2;
bool Pause(int x, int y) => y is >= 4 and <= 12 && x is 13 or 14 or 18 or 19;
Check(PictureSpot.Same(Icon(Play), Icon(Play, 5)), "picture noise is ignored");
Check(!PictureSpot.Same(Icon(Play), Icon(Pause)), "play turning into pause is noticed");
Check(!PictureSpot.Same(Icon(Play), Icon(Play, 0, 2)), "a button that moved is noticed");
Check(!PictureSpot.Same(Icon(Play), Icon((_, _) => false)), "a button that went away is noticed");
Check(!PictureSpot.Same([], []) && !PictureSpot.Same(Icon(Play), new byte[3]), "a missing picture never matches");
Check(PictureSpot.Empty(Icon((_, _) => false, 3)) && !PictureSpot.Empty(Icon(Play)), "an empty place is recognised");

(string, RectangleF)[] words = [("Buy", new(100, 20, 30, 16)), ("now", new(136, 20, 30, 16)), ("Library", new(300, 20, 60, 16)), ("Play", new(300, 60, 34, 16))];
Check(PictureSpot.Label(words, new(150, 28)) == "Buy now", "both words of a button are read");
Check(PictureSpot.Label(words, new(330, 28)) == "Library", "a word farther along the line is another button");
Check(PictureSpot.Label(words, new(310, 68)) == "Play", "the line below is another button");
Check(PictureSpot.Label(words, new(230, 28)) == "", "an icon has no name");
Check(PictureSpot.Nearby(words, new(200, 28)).Contains("now"), "words beside an icon are looked at");
Check(PictureSpot.Nearby(words, new(700, 300)) == "", "words far away are not");

foreach (var (origin, size) in new[] { (0, 1920), (-2560, 6400), (-1080, 5000), (0, 2560) })
    for (int p = origin; p < origin + size; p++)
        if ((int)((long)PictureSpot.Absolute(p, origin, size) * size / 65536) + origin != p) { Check(false, $"pixel {p} of {size}"); break; }
Check(true, "every pixel on several displays is reached exactly");
Console.WriteLine(failed == 0 ? $"All {count} picture spot checks passed." : failed + " failed.");
return failed;
