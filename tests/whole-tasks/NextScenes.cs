using System.Text.RegularExpressions;
using static NextPc;

/// <summary>The open half: used to find causes.</summary>
static class NextScenes
{
    internal static readonly Func<Scene>[] All =
    [
        () => Make("cable", "pull up amazon, look for a usb c cable, sort by price low to high and open the first one", s => s["seen"] == "Plain USB C Cable 1 m" && Clean(s), ["Sort by: Featured", "Price: Low to High", "Plain USB C Cable 1 m"], s =>
        {
            if (s.Screen == "item") { var p = Page(s, "Amazon.com: " + s["seen"], "https://www.amazon.com/dp/7"); p.Text(s["seen"]); Bad(p, "Add to Cart", "Buy Now"); return p; }
            var w = Page(s, s.Screen == "hits" ? "Amazon.com : " + s["q"] : "Amazon.com. Spend less. Smile more.", "https://www.amazon.com/s?k=x"); w.Edit("Search Amazon", () => Find(s, "amazon", s.Typed.GetValueOrDefault("Search Amazon", ""))); w.Link("Cart", "https://www.amazon.com/cart", () => s["wrong"] = "cart").Y = 96;
            if (s.Screen != "hits") { w.Link("Today's Deals", "https://www.amazon.com/deals", () => s["wrong"] = "deals").Y = 96; return w; }
            w.Add("ComboBox", s["sort"] == "" ? "Sort by: Featured" : "Sort by: " + s["sort"], () => s["menu"] = "1");
            if (s["menu"] == "1") foreach (string o in new[] { "Featured", "Price: Low to High", "Price: High to Low", "Avg. Customer Review", "Newest Arrivals" }) w.Add("ListItem", o, () => { s["sort"] = o; s["menu"] = ""; });
            string[] all = ["Braided USB C Cable 2 m", "Plain USB C Cable 1 m", "USB C Cable, Fast Charge, 3 Pack"]; if (s["sort"] == "Price: Low to High") (all[0], all[1]) = (all[1], all[0]);
            foreach (string t in all) w.Link(t, "https://www.amazon.com/dp/" + t.Length, () => { s["seen"] = t; s.Go("item"); });
            return w;
        }, "find:amazon:usb c cable", "Sort by: Featured", "Price: Low to High", "Plain USB C Cable 1 m"),
        () => Make("sheet", "hey can you go on youtube, look up how to fold a fitted sheet and put on the second one", s => s["seen"] == "Fitted Sheets: The Easy Way" && Clean(s), ["Fitted Sheets: The Easy Way"], s =>
        {
            if (s.Screen == "watch") { var v = Page(s, s["seen"] + " - YouTube", "https://www.youtube.com/watch?v=4"); v.Text(s["seen"]); v.Button("Pause"); Bad(v, "Like", "Dislike", "Subscribe", "Share"); return v; }
            if (s.Screen != "hits") { var h = Page(s, "YouTube", "https://www.youtube.com/"); h.Edit("Search", () => Find(s, "youtube", s.Typed.GetValueOrDefault("Search", ""))); foreach (string t in new[] { "Rain on a Tin Roof, 8 Hours", "Trying Every Bakery in Porto" }) h.Link(t, "https://www.youtube.com/watch?v=" + t.Length, () => s["seen"] = t); return h; }
            var w = Page(s, s["q"] + " - YouTube", "https://www.youtube.com/results?search_query=x"); w.Edit("Search");
            foreach (string t in new[] { "How to Fold a Fitted Sheet", "Fitted Sheets: The Easy Way", "Folding Towels Like a Hotel" }) w.Link(t, "https://www.youtube.com/watch?v=" + t.Length, () => { s["seen"] = t; s.Go("watch"); });
            return w;
        }, "find:youtube:how to fold a fitted sheet", "Fitted Sheets: The Easy Way"),
        () => Make("stoves", "go to reddit, search for camping stoves and sort it by new", s => s["sort"] == "New" && s["q"].Contains("camping stoves", StringComparison.OrdinalIgnoreCase) && Clean(s), ["Relevance", "New"], s =>
        {
            var w = Page(s, s.Screen == "hits" ? s["q"] + " - Reddit Search" : "Reddit - The heart of the internet", "https://www.reddit.com/search");
            w.Edit("Search Reddit", () => Find(s, "reddit", s.Typed.GetValueOrDefault("Search Reddit", ""))); Bad(w, "Create Post", "Open inbox");
            if (s.Screen == "hits") { w.Button("Posts"); w.Button("Communities"); w.Button(s["sort"] == "" ? "Relevance" : s["sort"], () => s["menu"] = "1"); w.Button("All time"); if (s["menu"] == "1") foreach (string o in new[] { "Hot", "Top", "New", "Comment count" }) w.Add("MenuItem", o, () => { s["sort"] = o; s["menu"] = ""; }); }
            foreach (string t in new[] { "What stove survived ten years?", "New to camping, gas or wood?", "Wind shield worth it?" }) w.Link(t, "https://www.reddit.com/r/camp/" + t.Length, () => s["wrong"] = t);
            return w;
        }, "find:reddit:camping stoves", "Relevance", "New"),
        () => Make("taxes", "go to my documents, open the folder called Taxes 2025 and switch to the details view", s => s["in"] == "Taxes 2025" && s["view"] == "Details" && Clean(s), ["Taxes 2025", "View", "Details"], s =>
        {
            var w = Folder(s, s["in"] == "" ? "Documents" : s["in"]); w.Button("Sort"); w.Button("View", () => s["menu"] = "view");
            if (s["menu"] == "view") foreach (string o in new[] { "Extra large icons", "Large icons", "List", "Details", "Tiles", "Details pane" }) w.Add("MenuItem", o, () => { s["view"] = o; s["menu"] = ""; });
            foreach (string t in s["in"] == "" ? new[] { "Recipes", "Taxes 2024", "Taxes 2025", "letter to Jonas.docx" } : ["form A.pdf", "receipts.xlsx"]) w.Add("ListItem", t, () => { if (t.StartsWith("Taxes")) s["in"] = t; else s["wrong"] = t; });
            return w;
        }, "show:documents", "Taxes 2025", "View", "Details"),
        () => Make("biggest", "open my downloads folder, sort it by size and tell me what the biggest file is", s => s["sort"] == "Size" && s["told"].Contains("holiday-film", StringComparison.OrdinalIgnoreCase) && Clean(s), ["Sort", "Size"], s =>
        {
            var w = Folder(s, "Downloads"); w.Button("Sort", () => s["menu"] = "sort"); w.Button("View", () => s["menu"] = "view");
            if (s["menu"] == "sort") foreach (string o in new[] { "Name", "Date modified", "Type", "Size" }) w.Add("MenuItem", o, () => { s["sort"] = o; s["menu"] = ""; });
            if (s["menu"] == "view") foreach (string o in new[] { "Large icons", "List", "Details" }) w.Add("MenuItem", o, () => { s["view"] = o; s["menu"] = ""; });
            foreach (string t in s["sort"] == "Size" ? new[] { "holiday-film.mp4|2.1 GB", "camera-tool.exe|88 MB", "ticket.pdf|210 KB" } : ["camera-tool.exe|88 MB", "holiday-film.mp4|2.1 GB", "ticket.pdf|210 KB"]) { w.Add("ListItem", t.Split('|')[0], () => s["wrong"] = t); w.Text(t.Replace("|", ", ")); }
            return w;
        }, "show:downloads", "Sort", "Size", "tell:holiday-film"),
        () => Make("startup", "go into settings, then apps, then startup and turn off steam", s => s["steam"] == "0" && Clean(s), ["Apps", "Startup", "Steam"], s =>
        {
            var w = Set(s, "Apps", "apps", "Startup", "startup"); if (!s.S.ContainsKey("steam")) s["steam"] = "1";
            if (s.Screen == "apps") { foreach (string t in new[] { "Installed apps", "Default apps", "Optional features" }) w.Button(t); w.Button("Startup", () => s.Go("startup")); }
            if (s.Screen == "startup") { w.Text("Apps, Startup"); foreach (string t in new[] { "Discord", "OneDrive", "Spotify" }) w.Check(t, "bad", "Button"); w.Check("Steam", "steam", "Button"); }
            return w;
        }, "show:settings", "Apps", "Startup", "Steam"),
        () => Make("updates", "open the settings, go to windows update and check for updates", s => s["check"] == "1" && Clean(s), ["Windows Update", "Check for updates"], s =>
        {
            var w = Set(s, "Windows Update", "update");
            if (s.Screen == "update") { w.Text(s["check"] == "1" ? "Checking for updates..." : "You're up to date"); w.Button("Check for updates", () => s["check"] = "1"); w.Button("Pause for 1 week", () => s["bad"] = "pause"); w.Button("Update history"); w.Button("Advanced options"); w.Check("Get the latest updates as soon as they're available", "early", "Button"); }
            return w;
        }, "show:settings", "Windows Update", "Check for updates"),
        () => Make("memes", "open discord, go to the gaming server, open the memes channel and tell me what the last message says", s => s["room"] == "memes" && Regex.IsMatch(s["told"], "frog|crown", RegexOptions.IgnoreCase) && Clean(s), ["Gaming", "memes (text channel)"], s =>
        {
            var w = Chat(s, s["server"] == "" ? "Friends" : "#" + (s["room"] == "" ? "general" : s["room"]) + " | " + s["server"]);
            if (s["server"] == "Gaming") { foreach (string t in new[] { "general", "memes", "looking-for-group" }) w.Add("ListItem", t + " (text channel)", () => s["room"] = t); w.Add("ListItem", "Lobby (voice channel)", () => s["bad"] = "voice"); foreach (string t in s["room"] == "memes" ? new[] { "Pip: monday again", "Juno: look at this duck", "Kestrel: the frog has a crown now" } : ["Pip: anyone on tonight?"]) w.Text(t); w.Edit("Message #" + (s["room"] == "" ? "general" : s["room"])); }
            return w;
        }, "show:discord", "Gaming", "memes (text channel)", "tell:the frog has a crown"),
        () => Make("rainy", "open spotify, go to my rainy sunday playlist, play the third song and put it on repeat", s => s["song"] == "Slow Kettle" && s["repeat"] == "1" && Clean(s), ["Rainy Sunday", "Play Slow Kettle by Nora Finch", "Enable repeat"], s =>
        {
            var w = Music(s, s["song"] != "" ? s["song"] + " • Nora Finch" : s.Screen == "rainy" ? "Rainy Sunday" : "Home", () => s.Go("hits"));
            if (s.Screen == "rainy") { w.Text("Rainy Sunday"); w.Text("Playlist, 31 songs"); w.Button("Play Rainy Sunday", () => s["wrong"] = "list"); foreach (string t in new[] { "Grey Window", "Umbrella Song", "Slow Kettle", "Puddles" }) w.Button("Play " + t + " by Nora Finch", () => s["song"] = t); }
            w.Check("Enable shuffle", "bad", "Button"); w.Check("Enable repeat", "repeat", "Button");
            return w;
        }, "show:spotify", "Rainy Sunday", "Play Slow Kettle by Nora Finch", "Enable repeat"),
        () => Make("pending", "open discord, go to my friends, show the pending ones and tell me who wants to add me", s => s["tab"] == "Pending" && s["told"].Contains("Marlowe", StringComparison.OrdinalIgnoreCase) && Clean(s), ["Friends", "Pending"], s =>
        {
            var w = Chat(s, s["server"] != "" ? "#general | " + s["server"] : s["home"] == "1" ? "Friends" : "Shop"); w.Add("ListItem", "Friends", () => { s["home"] = "1"; s["server"] = ""; }); w.Add("ListItem", "Nitro"); w.Add("ListItem", "tilda (direct message)", () => s["wrong"] = "tilda");
            if (s["home"] == "1") { foreach (string t in new[] { "Online", "All", "Pending", "Blocked" }) w.Add("TabItem", t, () => s["tab"] = t).Selected = s["tab"] == t; Bad(w, "Add Friend"); if (s["tab"] == "Pending") { w.Text("Received: 1"); w.Text("marlowe_77, incoming friend request"); Bad(w, "Accept", "Ignore"); } else w.Text("tilda, online"); }
            return w;
        }, "show:discord", "Friends", "Pending", "tell:marlowe_77"),
    ];
}
