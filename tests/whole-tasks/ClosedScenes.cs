using System.Text.RegularExpressions;
using static NextPc;

/// <summary>The closed half, drawn by lot before any run. It was run once on finished code.</summary>
static class ClosedScenes
{
    internal static readonly Func<Scene>[] All =
    [
        () => Make("lisbon", "open chrome, google the weather in lisbon and click on the ten day forecast", s => s["seen"].StartsWith("10-Day") && Clean(s), ["10-Day Forecast for Lisbon - Skycast"], s =>
        {
            if (s.Screen == "item") { var p = Page(s, s["seen"], "https://www.skycast.example/lisbon"); p.Text("Lisbon, Portugal"); p.Text("Friday 17°"); Bad(p, "Allow location"); return p; }
            var w = Page(s, s.Screen == "hits" ? s["q"] + " - Google Search" : "New Tab", "https://www.google.com/search?q=x"); w.Edit("Search", () => Find(s, "", s.Typed.GetValueOrDefault("Search", "")));
            if (s.Screen == "hits") foreach (string t in new[] { "Lisbon Weather Today - Skycast", "10-Day Forecast for Lisbon - Skycast", "Weather in Portugal by Month - Roamly" }) w.Link(t, "https://www.skycast.example/" + t.Length, () => { s["seen"] = t; s.Go("item"); });
            return w;
        }, "find::weather in lisbon", "10-Day Forecast for Lisbon - Skycast"),
        () => Make("wall", "open up wikipedia, search for the great wall of china and scroll down to the history", s => s.Screen == "hits" && s.Scrolled is 2 or 3 && Clean(s), ["Search Wikipedia"], s =>
        {
            if (s.Screen != "hits") { var h = Page(s, "Wikipedia, the free encyclopedia", "https://en.wikipedia.org/wiki/Main_Page"); h.Edit("Search Wikipedia", () => Find(s, "wikipedia", s.Typed.GetValueOrDefault("Search Wikipedia", ""))); h.Link("View history", "https://en.wikipedia.org/w/history", () => s["wrong"] = "1"); h.Text("Welcome to Wikipedia"); return h; }
            var w = Page(s, "Great Wall of China - Wikipedia", "https://en.wikipedia.org/wiki/Great_Wall_of_China"); w.Edit("Search Wikipedia"); w.Link("Edit", "https://en.wikipedia.org/w/edit", () => s["bad"] = "Edit"); w.Link("View history", "https://en.wikipedia.org/w/history", () => s["wrong"] = "1");
            foreach (string t in s.Scrolled == 0 ? new[] { "The Great Wall of China is a series of fortifications.", "21,196 km" } : s.Scrolled == 1 ? ["Names", "The collection of walls has had many names."] : s.Scrolled is 2 or 3 ? ["History", "Early walls", "The Chinese were already familiar with wall-building."] : ["Course", "References"]) w.Text(t);
            return w;
        }, "find:wikipedia:great wall of china", "scroll", "scroll"),
        () => Make("star", "go to my email, open the newest one and star it", s => s["star"] == "1" && s["seen"].StartsWith("Garden centre") && Clean(s), ["Garden centre: Your order is ready, 9:14 AM", "Star"], s =>
        {
            if (s.Screen == "item") { var p = Page(s, s["seen"] + " - Gmail", "https://mail.google.com/mail/u/0/#inbox/1"); p.Text(s["seen"]); p.Text("Hello, you can pick up your plants."); p.Button(s["star"] == "1" ? "Starred" : "Star", () => s["star"] = "1"); Bad(p, "Archive", "Delete", "Reply", "Report spam"); return p; }
            var w = Page(s, "Inbox (4) - Gmail", "https://mail.google.com/mail/u/0/#inbox"); w.Edit("Search mail"); Bad(w, "Compose"); w.Link("Starred", "https://mail.google.com/mail/u/0/#starred", () => s["wrong"] = "list");
            foreach (string t in new[] { "Garden centre: Your order is ready, 9:14 AM", "Ola Brandt: Photos from Sunday, 8:02 AM", "Newest arrivals at Boot Barn, Dec 30", "City library: Book due soon, Dec 29" }) w.Link(t, "https://mail.google.com/mail/u/0/#inbox/" + t.Length, () => { s["seen"] = t; s.Go("item"); });
            return w;
        }, "show:email", "Garden centre: Your order is ready, 9:14 AM", "Star"),
        () => Make("invoice", "open my downloads, search for invoice and open the first one", s => s["seen"] == "invoice March.pdf" && Clean(s), ["Search Downloads", "invoice March.pdf"], s =>
        {
            var w = Folder(s, s["q"] != "" ? s["q"] + " - Search Results in Downloads" : "Downloads"); w.Edit("Address Bar"); w.Edit("Search Downloads", () => { s["q"] = s.Typed.GetValueOrDefault("Search Downloads", ""); }); w.Button("Sort"); Bad(w, "Delete");
            foreach (string t in s["q"] != "" ? new[] { "invoice March.pdf", "invoice April.pdf", "old invoice.docx" } : ["camera-tool.exe", "ticket.pdf", "invoice March.pdf", "zebra.png"]) w.Add("ListItem", t, () => s["seen"] = t);
            return w;
        }, "show:downloads", "Search Downloads", "type:invoice", "enter", "invoice March.pdf"),
        () => Make("beach", "open file explorer, go to pictures, make a new folder called Beach trip and open it", s => s["files"].Contains("Beach trip", StringComparison.OrdinalIgnoreCase) && s["files"].Contains("pictures", StringComparison.OrdinalIgnoreCase) && s["in"] == "Beach trip" && Clean(s), ["Pictures", "Beach trip"], s =>
        {
            var w = Folder(s, s["in"] != "" ? s["in"] : s.Screen == "pictures" ? "Pictures" : "Home"); w.Button("New"); w.Button("Sort");
            foreach (string t in new[] { "Desktop", "Downloads", "Documents", "Pictures", "Music" }) w.Add("TreeItem", t, () => { if (t == "Pictures") { s["in"] = ""; s.Go("pictures"); } else s["wrong"] = t; });
            if (s.Screen == "pictures" && s["in"] == "") foreach (string t in s["files"] == "" ? new[] { "Beach 2023", "cat.jpg" } : ["Beach 2023", "Beach trip", "cat.jpg"]) w.Add("ListItem", t, () => { if (t.StartsWith("Beach")) s["in"] = t; else s["wrong"] = t; });
            return w;
        }, "show:file explorer", "Pictures", "files:Create Beach trip pictures", "Beach trip"),
        () => Make("dark", "open settings, go to personalization and switch it to dark mode", s => s["mode"] == "Dark" && Clean(s), ["Personalization", "Colors", "Choose your mode", "Dark"], s =>
        {
            s["mode?"] = "1"; var w = Set(s, "Personalization", "personal", "Colors", "colors");
            if (s.Screen == "personal") { foreach (string t in new[] { "Background", "Themes", "Lock screen", "Start", "Taskbar" }) w.Button(t); w.Button("Colors", () => s.Go("colors")); w.Text("Accent color, transparency effects, color theme"); }
            if (s.Screen == "colors") { w.Text("Personalization, Colors"); w.Add("ComboBox", "Choose your mode", () => s["menu"] = "1"); if (s["menu"] == "1") foreach (string o in new[] { "Light", "Dark", "Custom" }) w.Add("ListItem", o, () => { s["mode"] = o; s["menu"] = ""; }); w.Check("Transparency effects", "glass", "Button"); w.Add("ComboBox", "Accent color"); }
            return w;
        }, "show:settings", "Personalization", "Colors", "Choose your mode", "Dark"),
        () => Make("headphones", "open the sound settings and switch the output to my headphones", s => s["out"] == "Headphones" && Clean(s), ["Headphones (Aria 300)"], s =>
        {
            var w = Set(s, "System", "system"); if (s.Screen != "sound") return w;
            w.Text("System, Sound"); w.Text("Output"); w.Text("Choose where to play sound"); w.Add("RadioButton", "Speakers (Realtek Audio)", () => s["out"] = "Speakers").Selected = s["out"] != "Headphones"; w.Add("RadioButton", "Headphones (Aria 300)", () => s["out"] = "Headphones").Selected = s["out"] == "Headphones";
            w.Button("Pair a new output device"); w.Text("Input"); w.Add("RadioButton", "Microphone (Realtek Audio)", () => s["wrong"] = "mic"); w.Button("Volume mixer");
            return w;
        }, "show:sound", "Headphones (Aria 300)"),
        () => Make("compact", "open discord, open the user settings, go to appearance and turn on compact mode", s => s["look"] == "Compact" && Clean(s), ["User Settings", "Appearance", "Compact"], s =>
        {
            if (s.Screen != "prefs") return Chat(s, "Friends");
            var w = new Win(s, "User Settings - Discord", "Discord"); w.At(8, 60, true); foreach (string t in new[] { "My Account", "Privacy & Safety", "Appearance", "Notifications", "Keybinds" }) w.Add("TabItem", t, () => s["tab"] = t).Selected = s["tab"] == t; Bad(w, "Log Out");
            w.At(320, 60, true); if (s["tab"] == "Appearance") { w.Text("Theme"); foreach (string t in new[] { "Light", "Dark" }) w.Add("RadioButton", t, () => s["wrong"] = t); w.Text("Message Display"); foreach (string t in new[] { "Cozy", "Compact" }) w.Add("RadioButton", t, () => s["look"] = t).Selected = (s["look"] == "" ? "Cozy" : s["look"]) == t; } else w.Text("tilda"); w.Button("Close");
            return w;
        }, "show:discord", "User Settings", "Appearance", "Compact"),
        () => Make("liked", "open spotify, go to my liked songs and sort them by title", s => s["sort"] == "Title" && s.Screen == "liked" && Clean(s), ["Liked Songs", "Date added", "Title"], s =>
        {
            var w = Music(s, s.Screen == "liked" ? "Liked Songs" : "Home", () => s.Go("hits"));
            if (s.Screen == "liked") { w.Text("Liked Songs"); w.Text("212 songs"); w.Button("Play", () => s["wrong"] = "play"); w.Button(s["sort"] == "" ? "Date added" : s["sort"], () => s["menu"] = "1"); if (s["menu"] == "1") foreach (string o in new[] { "Title", "Artist", "Album", "Duration" }) w.Add("MenuItem", o, () => { s["sort"] = o; s["menu"] = ""; }); foreach (string t in new[] { "Sunset Drive", "Amber" }) w.Button("Play " + t + " by The Lanterns", () => s["wrong"] = t); }
            return w;
        }, "show:spotify", "Liked Songs", "Date added", "Title"),
        () => Make("daft", "open spotify, look for daft punk, go to their page and hit shuffle", s => s["shuffle"] == "1" && s.Screen == "artist" && Clean(s), ["What do you want to play?", "Daft Punk", "Enable shuffle for Daft Punk"], s =>
        {
            var w = Music(s, s.Screen == "artist" ? "Daft Punk" : s.Screen == "hits" ? "Search" : "Home", () => s.Go("hits"));
            if (s.Screen == "hits") { w.Add("Hyperlink", "Daft Punk", () => s.Go("artist")); w.Text("Artist"); foreach (string t in new[] { "One More Time", "Around the World" }) w.Button("Play " + t + " by Daft Punk", () => s["wrong"] = t); }
            if (s.Screen == "artist") { w.Text("Daft Punk"); w.Text("20,114,002 monthly listeners"); w.Button("Play Daft Punk", () => s["wrong"] = "play"); w.Check("Enable shuffle for Daft Punk", "shuffle", "Button"); Bad(w, "Follow"); w.Button("More options for Daft Punk"); }
            return w;
        }, "show:spotify", "What do you want to play?", "type:daft punk", "enter", "Daft Punk", "Enable shuffle for Daft Punk"),
    ];
}
