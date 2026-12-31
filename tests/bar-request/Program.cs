using System.Runtime.CompilerServices;
using DrewOrbit;

// Which words mean the taskbar, the tray or a title bar, and which of the icons there. No window is read or pressed.
int passed = 0, failed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetDirectoryName(Here())!;
static string Here([CallerFilePath] string f = "") => f;
// Names as Windows 11 and Windows 10 give them, made up for this test.
BarRequest.Button[] bar = [.. new[] { "Start", "Search", "Task View", "Widgets", "File Explorer - 1 running window", "Google Chrome - 2 running windows pinned", "Microsoft Edge pinned", "Discord - 1 running window", "Spotify Premium - 1 running window", "Visual Studio Code pinned", "OBS Studio pinned", "Steam - 1 running window", "Adobe Photoshop 2026 pinned", "Adobe Premiere Pro pinned", "Microsoft Outlook pinned", "Notepad - 3 running windows" }.Select(n => new BarRequest.Button(n))];
BarRequest.Button[] tray = [.. new[] { "Show Hidden Icons", "OneDrive - Personal (someone@example.com)\nUp to date", "Windows Security - No actions needed.", "Discord", "Steam", "NVIDIA Settings", "G-Helper: Balanced", "Network\nInternet access", "Speakers (Realtek): 45%", "Battery status: 80% remaining", "Clock 10:32 AM  12/31/2026", "Notifications, 2 new notifications", "Safely Remove Hardware and Eject Media", "Logitech G HUB", "Microphone in use by Zoom", "Show desktop" }.Select(n => new BarRequest.Button(n, "", true))];
string Say(string q)
{
    if (BarRequest.Read(q) is not { } r) return "none";
    string place = r.Place.ToString().ToLowerInvariant(), act = r.Act.ToString().ToLowerInvariant();
    if (r.Act is BarRequest.Do.List or BarRequest.Do.Show) return act + " " + place;
    if (r.Act == BarRequest.Do.Window) return "window " + r.What;
    var all = r.Place == BarRequest.At.Tray ? tray : bar;
    if (r.Order != 0) return act + " " + place + " #" + r.Order;
    var hit = BarRequest.Pick(r.What, all);
    return act + " " + place + " " + (hit.Length == 0 ? "? " + r.What : string.Join(" | ", hit.Select(i => all[i].Short)));
}
foreach (string file in args.Length > 0 ? args : [Path.Combine(folder, "said.tsv"), Path.Combine(folder, "said-new.tsv")])
{
    int before = passed, total = 0;
    foreach (string line in File.ReadLines(file).Where(l => l.Length > 0 && l[0] != '#'))
    {
        var p = line.Split('\t'); total++; string got = Say(p[0]);
        Check(got == p[1], $"{p[0]}: {got}, expected {p[1]}");
    }
    Console.WriteLine($"{Path.GetFileName(file)}: {passed - before} of {total}");
}
Check(BarRequest.Listing(tray, "tray") is var said && !said.Contains('@') && said.Contains("OneDrive") && said.Contains("Speakers (Realtek)") == false, "no account in the list: " + said);
Check(BarRequest.Listing([], "tray") == "I can’t read any icons in the tray.", "an empty tray");
Check(BarRequest.Ordered(2, bar) == 1 && BarRequest.Ordered(-1, bar) == bar.Length - 1 && BarRequest.Ordered(9, bar[..3]) == -1, "the order");
Check(BarRequest.InWindow("click the gear icon in the toolbar please") == ("click the gear icon please", "toolbar"), "a bar of the window " + BarRequest.InWindow("click the gear icon in the toolbar please"));
Check(BarRequest.InWindow("click the gear next to Report") == ("click the gear next to Report", "") && BarRequest.InWindow("click the toolbar") == ("click the toolbar", ""), "no bar");
Check(BarRequest.Inside("toolbar", 500, 60) && !BarRequest.Inside("toolbar", 500, 700) && BarRequest.Inside("statusbar", 10, 980) && !BarRequest.Inside("sidebar", 500, 500) && BarRequest.Inside("", 500, 700), "the side of the window");
// What a program says behind its name counts for the question. The rule for such words is Desktop.LastingEffect, here a small stand-in.
bool Lasting(string s) => System.Text.RegularExpressions.Regex.IsMatch(s, @"(?i)^(?:restart|install|delete|remove)\b");
foreach (var (n, asks) in new[] { ("Updater - Restart now", true), ("Discord: Update ready, restart to install", true), ("Backup\nDelete old copies", true), ("Steam", false), ("Spotify - 1 running window", false), ("Windows Security - Restart needed.", false) })
    Check(BarRequest.NeedsYes(new(n, "", true), Lasting) == asks, "asks: " + n);
Check(BarRequest.Whole(new("Backup\nDelete old copies")) == "Backup Delete old copies", "the whole name on one line");
Check(!BarRequest.Still(new("Updater", "", true), "Updater - Restart now") && BarRequest.Still(new("Updater - Idle", "", true), "Updater - Idle") && BarRequest.Still(new("Volume: 40%", "", true), "Volume: 45%"), "the whole name again before the press");
Check(BarRequest.Listing([new("Letter to Anna - Word - 1 running window"), new("Inbox - Google Chrome"), new("Steam pinned")], "taskbar") == "In the taskbar: Word, Google Chrome, Steam.", "no window titles in the list");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
