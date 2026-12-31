using System.Drawing;
using DrewOrbit;

// Night light's bytes, the choice of a device, the place of a window, the desktops. Nothing on this computer is read or changed.
int passed = 0, failed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }

// ---- Night light ----
static byte[] Hex(string s) => Convert.FromHexString(s.Replace(" ", ""));
byte[] off = Hex("43 42 01 00 0A 02 01 00 2A 06 F2 9B E4 A8 06 2A 2B 0E 10 43 42 01 00 C6 14 9A B8 D5 E9 D3 FE C0 ED 01 00 00 00 00");
byte[] on = Hex("43 42 01 00 0A 02 01 00 2A 06 F2 9B E4 A8 06 2A 2B 0E 12 43 42 01 00 10 00 C6 14 9A B8 D5 E9 D3 FE C0 ED 01 00 00 00 00");
var time = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
foreach (var (bytes, light, name) in new[] { (off, false, "off"), (on, true, "on") })
{
    var read = NightBlock.Read(bytes);
    Check(read != null && read.On == light, name + " is read");
    Check(read != null && read.Write().SequenceEqual(bytes), name + " is written back byte for byte");
    var other = read?.Switch(!light, time);
    var again = NightBlock.Read(other?.Write());
    Check(again != null && again.On == !light && again.Written == (ulong)time.ToUnixTimeSeconds() && again.Changed == (ulong)time.ToFileTime(), name + " is switched, with the new time");
    Check(NightBlock.Read(again?.Switch(light, time).Write())?.On == light, name + " is switched back");
}
byte[] extra = Hex("43 42 01 00 0A 02 01 00 2A 06 F2 9B E4 A8 06 2A 2B 0E 17 43 42 01 00 10 00 D0 0A 02 C6 14 9A B8 D5 E9 D3 FE C0 ED 01 C2 1E 01 00 00 00 00".Replace("0E 17", "0E 18"));
Check(NightBlock.Read(extra) is { On: true } e && e.Write().SequenceEqual(extra), "the two fields that only some PCs have stay as they are");
Check(NightBlock.Read(extra)?.Switch(false, time).Write() is { } dark && NightBlock.Read(dark) is { On: false, Before.Length: 3, After.Length: 4 }, "also when it is switched");
for (int cut = 1; cut < on.Length; cut++) Check(NightBlock.Read(on[..^cut]) == null, $"{cut} bytes missing is not read");
int wrong = 0;
for (int i = 0; i < on.Length; i++) { var bad = (byte[])on.Clone(); bad[i] ^= 0x40; if (NightBlock.Read(bad) is { } r && !r.Write().SequenceEqual(bad)) wrong++; }
Check(wrong == 0, "a changed byte is refused or kept, never lost");
Check(NightBlock.Read(null) == null && NightBlock.Read([]) == null && NightBlock.Read(new byte[41]) == null, "nothing, and forty-one zeros, are not read");

// ---- Changes on trial ----
{
    var trials = new ScreenTrials(); var went = new List<string>();
    void Back(string what) { lock (went) went.Add(what); }
    trials.Start("screens", () => Back("screens"), 60); await Task.Delay(400);
    Check(went.SequenceEqual(["screens"]) && !trials.End("screens"), "without a yes it goes back once");
    went.Clear(); trials.Start("screens", () => Back("screens"), 60); bool was = trials.End("screens"); await Task.Delay(400);
    Check(was && went.Count == 0, "“extend my screens” ends the trial, and nothing comes back over it");
    trials.Start("one", () => Back("old"), 60); var second = trials.Start("one", () => Back("new"), 60); await Task.Delay(400);
    Check(went.SequenceEqual(["new"]) && !second.End(), "a second try on one screen goes back only once, and only its own way");
    went.Clear(); trials.Start("one", () => Back("one"), 60); trials.Start("two", () => Back("two"), 60); trials.End("one"); await Task.Delay(400);
    Check(went.SequenceEqual(["two"]), "another screen keeps its own trial");
}

// ---- Devices ----
SystemPick.Device[] desk = [new("a", "Speakers (Realtek(R) Audio)", 1), new("b", "Headphones (WH-1000XM5 Stereo)", 3), new("c", "LG ULTRAGEAR (NVIDIA High Definition Audio)", 9), new("d", "Speakers (Yeti Stereo Microphone)", 1)];
string Pick(string said, SystemPick.Device[] all) => string.Join(",", SystemPick.Find(said, all).Select(d => d.Id));
foreach (var (said, want) in new[] { ("headphones", "b"), ("my headset", "b"), ("monitor", "c"), ("tv", "c"), ("LG", "c"), ("ultragear", "c"), ("realtek speakers", "a"), ("yeti", "d"), ("WH-1000XM5", "b"), ("wh 1000xm5", "b"), ("speakers", "a,d"), ("speakers (Realtek(R) Audio)", "a"), ("sony", ""), ("playlist", ""), ("the", "") })
    Check(Pick(said, desk) == want, $"“{said}” is {want}, got {Pick(said, desk)}");
SystemPick.Device[] mics = [new("m", "Microphone (Yeti Stereo Microphone)", 4), new("h", "Headset (AirPods Pro Hands-Free)", 5), new("w", "Microphone (HD Pro Webcam C920)", 4)];
foreach (var (said, want) in new[] { ("webcam", "w"), ("headset", "h"), ("airpods", "h"), ("yeti", "m"), ("camera", "w") })
    Check(Pick(said, mics) == want, $"microphone “{said}” is {want}, got {Pick(said, mics)}");
string[] nets = ["HomeNet-5G", "HomeNet", "Café Luna", "iPhone von Kim"];
Check(SystemPick.Network("home net", nets) == "HomeNet" && SystemPick.Network("cafe luna", nets) == null && SystemPick.Network("café luna", nets) == "Café Luna" && SystemPick.Network("iphone", nets) == "iPhone von Kim" && SystemPick.Network("home", nets) == null && SystemPick.Network("xy", nets) == null, "a saved network by its name, and none when two fit");
Check(SystemPick.Names([]) == "none" && SystemPick.Names(["a"]) == "a" && SystemPick.Names(["a", "b", "c"]) == "a, b and c", "a list in words");

// ---- Places ----
var work = new Rectangle(-1920, 0, 1921, 1040); var size = new Size(800, 600);
var left = SystemPick.Spot(work, "left", size); var right = SystemPick.Spot(work, "right", size);
Check(left == new Rectangle(-1920, 0, 960, 1040) && right == new Rectangle(-960, 0, 961, 1040) && left.Right == right.X && right.Right == work.Right, "two halves fill an odd width on a screen to the left");
Check(SystemPick.Spot(work, "top right", size) == new Rectangle(-960, 0, 961, 520) && SystemPick.Spot(work, "bottom left", size) == new Rectangle(-1920, 520, 960, 520), "corners");
Check(SystemPick.Spot(work, "top", size) == new Rectangle(-1920, 0, 1921, 520) && SystemPick.Spot(work, "bottom", size) == new Rectangle(-1920, 520, 1921, 520), "top and bottom");
Check(SystemPick.Spot(work, "center", size) == new Rectangle(-1360, 220, 800, 600) && SystemPick.Spot(work, "center", new(3000, 3000)) == work, "the center, also for a window that is too big");
Check(SystemPick.Placed(left, left with { Width = 967 }, work) == (true, true) && SystemPick.Placed(left, left with { Width = 1200 }, work) == (true, false) && !SystemPick.Placed(left, new(-1500, 100, 960, 900), work).Moved, "a window that can't get smaller is there, one that stayed is not");
Check(SystemPick.Placed(right, new(-1200, 0, 1201, 1040), work) == (true, false), "a wide window against the right edge is there");

// ---- Desktops ----
byte[] id(byte n) => Enumerable.Repeat(n, 16).ToArray();
Check(SystemPick.Desktop([.. id(1), .. id(2), .. id(3)], id(2)) == (2, 3) && SystemPick.Desktop(null, null) == (1, 1) && SystemPick.Desktop([], id(1)) == (1, 1) && SystemPick.Desktop([.. id(1), .. id(2)], null) == (0, 2) && SystemPick.Desktop([.. id(1), .. id(2)], id(9)) == (0, 2), "which desktop, and how many");

Check(NightBlock.Unused(null) && NightBlock.Unused(Convert.FromHexString("434201000A0201002A2A000000")) && NightBlock.Read(Convert.FromHexString("434201000A0201002A2A000000")) == null && !NightBlock.Unused(Convert.FromHexString("434201000A0201002A2B000000")), "night light that was never used");
var trial = new ScreenTrial();
Check(trial.End() && !trial.End(), "yes, no and the clock: only the first one decides");
Console.WriteLine($"System job checks: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
