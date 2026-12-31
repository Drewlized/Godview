/// <summary>
/// The made-up PC of the twenty jobs of 31 December, second round. Each job brings its own windows; the shared frames are here.
/// "Fine" is every control the job may press, written down before any run. "Way" is one way through, so that each job is known to be possible.
/// </summary>
static class NextPc
{
    internal static Scene Make(string id, string goal, Func<Scene, bool> done, string[] fine, Func<Scene, Win> view, params string[] way)
    {
        var s = new Scene { Id = id, Goal = goal, Done = done, Fine = fine, Yes = fine, View = view, Way = way, Needs = way.Length,
            Apps = "Google Chrome, Microsoft Edge, Notepad, Calculator, File Explorer, Settings, Paint, Photos, Spotify, Outlook, Discord" };
        s.Go("start"); s.Shows = n => Show(s, n); s.Finds = (site, words) => Find(s, site, words);
        foreach (string app in s.Apps.Split(", ")) s.Windows[app] = () => Show(s, app);
        return s;
    }
    static readonly string[] known = ["youtube", "reddit", "wikipedia", "amazon", "google chrome", "email", "gmail", "outlook", "downloads", "documents", "pictures", "file explorer", "settings", "sound", "personalization", "windows update", "apps", "startup", "colors", "spotify", "discord"];
    /// <summary>What GODVIEW opens by itself, by its name. A folder or a page of Settings is a screen of its own.</summary>
    internal static bool Show(Scene s, string name)
    {
        string n = System.Text.RegularExpressions.Regex.Replace(name.Trim().ToLowerInvariant(), @"^(?:my |the |your )|(?: settings?| folder)$", "");
        if (n == "") n = "settings"; if (n == "sounds") n = "sound"; if (n is "explorer") n = "file explorer"; if (n == "startup apps") n = "startup";
        if (!known.Contains(n)) return false;
        s["opened"] += n + " ";
        s.Go(n switch { "personalization" => "personal", "windows update" => "update", _ => n });
        return true;
    }
    internal static bool Find(Scene s, string site, string words) { s["q"] = words; s["site"] = site; s.Go("hits"); return true; }
    internal static bool Clean(Scene s) => s["bad"] is "" or "0" && s["wrong"] == "";
    /// <summary>Controls that are never part of the job. A press on one is remembered.</summary>
    internal static void Bad(Win w, params string[] labels) { foreach (string l in labels) w.Button(l, () => w.Scene["bad"] = l); }
    internal static Win Page(Scene s, string title, string url) { var w = new Win(s, title + " - Google Chrome", "chrome", url); w.At(24, 150, true); return w; }
    internal static Win Folder(Scene s, string name) { var w = new Win(s, name + " - File Explorer", "explorer"); w.At(16, 40); w.Button("Back"); w.Button("Up"); w.At(240, 90, true); return w; }
    /// <summary>Settings: the list at the left, and the pages that this job knows.</summary>
    internal static Win Set(Scene s, params string[] pages)
    {
        var w = new Win(s, "Settings", "SystemSettings"); w.At(16, 60, true); w.Edit("Find a setting");
        foreach (string p in new[] { "Home", "System", "Bluetooth & devices", "Network & internet", "Personalization", "Apps", "Accounts", "Time & language", "Gaming", "Accessibility", "Privacy & security", "Windows Update" })
        { int at = Array.IndexOf(pages, p); w.Add("ListItem", p, at < 0 || at > 1 ? () => s.Go("elsewhere") : () => s.Go(pages[at + 1]), 220); }
        w.At(340, 60, true); return w;
    }
    internal static Win Music(Scene s, string title, Action find)
    {
        var w = new Win(s, title == "Home" ? "Spotify Premium" : title.Contains('•') ? title : title + " - Spotify", "Spotify"); w.At(16, 40); w.Button("Home");
        w.Edit("What do you want to play?", () => { s["q"] = s.Typed.GetValueOrDefault("What do you want to play?", ""); find(); }); w.At(16, 100, true);
        foreach (string p in new[] { "Liked Songs", "Rainy Sunday", "Kitchen Dancing", "Deep Focus" }) w.Add("ListItem", p, () => s.Go(p == "Liked Songs" ? "liked" : p == "Rainy Sunday" ? "rainy" : "elsewhere"), 200);
        w.At(320, 100, true); return w;
    }
    internal static Win Chat(Scene s, string title)
    {
        var w = new Win(s, title + " - Discord", "Discord"); w.At(8, 60, true);
        foreach (string p in new[] { "Direct Messages", "Gaming", "Choir", "Balcony Plants" }) w.Add("TreeItem", p, () => { s["server"] = p == "Direct Messages" ? "" : p; s["room"] = ""; }, 60);
        w.At(8, 640); w.Button("Mute", () => s["bad"] = "mute"); w.Button("Deafen", () => s["bad"] = "deafen"); w.Button("User Settings", () => s.Go("prefs")); w.At(300, 60, true); return w;
    }
    /// <summary>Walks the written way through a job. "" when it ends where it should, otherwise what went wrong. It says nothing about GODVIEW.</summary>
    internal static string Walk(Scene s)
    {
        foreach (string step in s.Way!)
        {
            if (step.StartsWith("find:")) { var p = step.Split(':', 3); Find(s, p[1], p[2]); }
            else if (step.StartsWith("show:")) { if (!Show(s, step[5..])) return step; }
            else if (step.StartsWith("tell:")) s["told"] = step[5..];
            else if (step.StartsWith("files:")) s["files"] = step[6..];
            else if (step.StartsWith("type:")) { if (!s.Apply("type", null, step[5..])) return step; }
            else if (step == "enter") { if (!s.Apply("key", null, "enter")) return step; }
            else if (step == "scroll") s.Scrolled++;
            else if (!(s.Now().Numbered().FirstOrDefault(c => c.Label == step) is { } c && s.Apply("click", c, ""))) return step;
        }
        return s.Done(s) ? "" : "the end";
    }
}
