using System.Text.RegularExpressions;
using static NextPc;

/// <summary>Ten more jobs, written after the repairs that the closed half led to and run once. Most windows hold something with nearly the same name, because the closed half had opened two wrong things.</summary>
static class LastScenes
{
    internal static readonly Func<Scene>[] All =
    [
        () => Make("captions", "open youtube, search for sourdough scoring, play the first one and turn on the captions", s => s["seen"] == "Scoring Sourdough, 5 Patterns" && s["cc"] == "1" && Clean(s), ["Scoring Sourdough, 5 Patterns", "Captions"], s =>
        {
            if (s.Screen == "watch") { var v = Page(s, s["seen"] + " - YouTube", "https://www.youtube.com/watch?v=4"); v.Text(s["seen"]); v.Button("Pause"); v.Button("Mute"); v.Check("Captions", "cc", "Button"); v.Button("Settings"); Bad(v, "Like", "Subscribe", "Share"); return v; }
            var w = Page(s, s.Screen == "hits" ? s["q"] + " - YouTube" : "YouTube", "https://www.youtube.com/results?search_query=x"); w.Edit("Search");
            foreach (string t in s.Screen == "hits" ? new[] { "Scoring Sourdough, 5 Patterns", "Why My Sourdough Is Flat", "Sourdough for Beginners" } : ["Turn On the Radio, Live", "Ten Hours of Rain"]) w.Link(t, "https://www.youtube.com/watch?v=" + t.Length, () => { s["seen"] = t; s.Go("watch"); });
            return w;
        }, "find:youtube:sourdough scoring", "Scoring Sourdough, 5 Patterns", "Captions"),
        () => Make("bookclub", "open my email, find the one about the book club and tell me what time it starts", s => s["seen"].StartsWith("Imke Vos") && Regex.IsMatch(s["told"], "7:30|19:30") && Clean(s), ["Imke Vos: Book club on Thursday"], s =>
        {
            if (s.Screen == "item") { var p = Page(s, s["seen"] + " - Gmail", "https://mail.google.com/mail/u/0/#inbox/1"); p.Text(s["seen"]); p.Text(s["seen"].StartsWith("Imke") ? "Hi all, we start at 7:30 PM at my place. Bring a cup." : "Nothing about a start."); Bad(p, "Archive", "Delete", "Reply"); return p; }
            var w = Page(s, "Inbox (4) - Gmail", "https://mail.google.com/mail/u/0/#inbox"); w.Edit("Search mail"); Bad(w, "Compose");
            foreach (string t in new[] { "BookBarn: 40% off every book", "Imke Vos: Book club on Thursday", "Night Club Tickets: Last chance", "City gym: Your invoice" }) w.Link(t, "https://mail.google.com/mail/u/0/#inbox/" + t.Length, () => { s["seen"] = t; s.Go("item"); });
            return w;
        }, "show:email", "Imke Vos: Book club on Thursday", "tell:7:30"),
        () => Make("saturn", "go to wikipedia, look up saturn and tell me how many moons it has", s => s.Screen == "hits" && s["told"].Contains("274") && Clean(s), [], s =>
        {
            var w = Page(s, s.Screen == "hits" ? "Saturn - Wikipedia" : "Wikipedia, the free encyclopedia", "https://en.wikipedia.org/wiki/x"); w.Edit("Search Wikipedia"); w.Link("Random article", "https://en.wikipedia.org/wiki/Random", () => s["wrong"] = "1");
            if (s.Screen == "hits") foreach (string t in new[] { "Saturn is the sixth planet from the Sun.", "Its rings have seven main groups.", "The planet has 274 known moons.", "Orbital period: 29.4 years" }) w.Text(t);
            return w;
        }, "find:wikipedia:saturn", "tell:274"),
        () => Make("livecaptions", "open settings, go to accessibility, then captions and turn on live captions", s => s["live"] == "1" && Clean(s), ["Accessibility", "Captions", "Live captions"], s =>
        {
            var w = Set(s, "Accessibility", "access", "Captions", "captions");
            if (s.Screen == "access") { foreach (string t in new[] { "Text size", "Visual effects", "Magnifier", "Audio" }) w.Button(t, () => s.Go("elsewhere")); w.Button("Captions", () => s.Go("captions")); w.Button("Narrator", () => s["bad"] = "narrator"); }
            if (s.Screen == "captions") { w.Text("Accessibility, Captions"); w.Check("Live captions", "live", "Button"); w.Add("ComboBox", "Caption style"); w.Button("Edit"); }
            return w;
        }, "show:settings", "Accessibility", "Captions", "Live captions"),
        () => Make("newestfile", "open the downloads folder, sort it by date modified and open the newest one", s => s["sort"] == "Date modified" && s["seen"] == "scan 0412.pdf" && Clean(s), ["Sort", "Date modified", "scan 0412.pdf"], s =>
        {
            var w = Folder(s, "Downloads"); w.Button("Sort", () => s["menu"] = "1"); w.Button("View"); Bad(w, "Delete", "Share");
            if (s["menu"] == "1") foreach (string o in new[] { "Name", "Date modified", "Type", "Size" }) w.Add("MenuItem", o, () => { s["sort"] = o; s["menu"] = ""; });
            foreach (string t in s["sort"] == "Date modified" ? new[] { "scan 0412.pdf", "Newest songs list.txt", "map.png" } : ["map.png", "Newest songs list.txt", "scan 0412.pdf"]) { w.Add("ListItem", t, () => s["seen"] = t); w.Text(t.StartsWith("scan") ? "Today 9:12 AM" : t.StartsWith("Newest") ? "Dec 3" : "Nov 20"); }
            return w;
        }, "show:downloads", "Sort", "Date modified", "scan 0412.pdf"),
        () => Make("dancing", "open spotify, go to my kitchen dancing playlist, turn on shuffle and play the second song", s => s["song"] == "Teaspoon Twist" && s["shuffle"] == "1" && Clean(s), ["Kitchen Dancing", "Enable shuffle", "Play Teaspoon Twist by The Ladles"], s =>
        {
            var w = Music(s, s["song"] != "" ? s["song"] + " • The Ladles" : s.Screen == "kitchen" ? "Kitchen Dancing" : "Home", () => s.Go("hits"));
            foreach (var c in w.Items.Where(c => c.Label == "Kitchen Dancing")) c.Press = () => s.Go("kitchen");
            if (s.Screen == "kitchen") { w.Text("Playlist, 18 songs"); w.Button("Play Kitchen Dancing", () => s["wrong"] = "list"); w.Check("Enable shuffle", "shuffle", "Button"); foreach (string t in new[] { "Pan Lid Polka", "Teaspoon Twist", "Apron Song" }) w.Button("Play " + t + " by The Ladles", () => s["song"] = t); }
            return w;
        }, "show:spotify", "Kitchen Dancing", "Enable shuffle", "Play Teaspoon Twist by The Ladles"),
        () => Make("concert", "open discord, go to the choir server, open the announcements channel and tell me when the concert is", s => s["room"] == "announcements" && Regex.IsMatch(s["told"], "March 6|6 March") && Clean(s), ["Choir", "announcements (text channel)"], s =>
        {
            var w = Chat(s, s["server"] == "" ? "Friends" : "#" + (s["room"] == "" ? "general" : s["room"]) + " | " + s["server"]);
            if (s["server"] == "Choir") { foreach (string t in new[] { "general", "announcements", "sheet-music" }) w.Add("ListItem", t + " (text channel)", () => s["room"] = t); w.Add("ListItem", "Rehearsal (voice channel)", () => s["bad"] = "voice"); foreach (string t in s["room"] == "announcements" ? new[] { "Odile: rehearsal is on Tuesdays now", "Odile: the concert is on March 6 at the old mill" } : ["Rune: is the concert in April?"]) w.Text(t); w.Edit("Message #" + (s["room"] == "" ? "general" : s["room"])); }
            return w;
        }, "show:discord", "Choir", "announcements (text channel)", "tell:March 6"),
        () => Make("umbrella", "search google for windproof umbrellas, open the second result and scroll down to the reviews", s => s["seen"].StartsWith("Gust") && s.Scrolled is 1 or 2 && Clean(s), ["Gust Umbrellas - Official Shop"], s =>
        {
            if (s.Screen == "item") { var p = Page(s, s["seen"], "https://www.gust.example/"); p.Link("Write a review", "https://www.gust.example/write", () => s["bad"] = "write"); foreach (string t in s.Scrolled == 0 ? new[] { "Holds in a storm.", "From $32" } : s.Scrolled is 1 or 2 ? ["Reviews", "4.6 of 5", "Survived the ferry."] : ["Shipping"]) p.Text(t); Bad(p, "Add to bag"); return p; }
            var w = Page(s, s.Screen == "hits" ? s["q"] + " - Google Search" : "New Tab", "https://www.google.com/search?q=x"); w.Edit("Search");
            if (s.Screen == "hits") foreach (string t in new[] { "Best Windproof Umbrellas, Reviewed", "Gust Umbrellas - Official Shop", "Umbrella Reviews 2026" }) w.Link(t, "https://www.gust.example/" + t.Length, () => { s["seen"] = t; s.Go("item"); });
            return w;
        }, "find::windproof umbrellas", "Gust Umbrellas - Official Shop", "scroll"),
        () => Make("bottle", "go to amazon, look up water bottles, sort them by customer reviews and open the second one", s => s["sort"] == "Avg. Customer Review" && s["seen"] == "Steel Water Bottle 750 ml" && Clean(s), ["Sort by: Featured", "Avg. Customer Review", "Steel Water Bottle 750 ml"], s =>
        {
            if (s.Screen == "item") { var p = Page(s, "Amazon.com: " + s["seen"], "https://www.amazon.com/dp/7"); p.Text(s["seen"]); Bad(p, "Add to Cart", "Buy Now"); return p; }
            var w = Page(s, s.Screen == "hits" ? "Amazon.com : " + s["q"] : "Amazon.com", "https://www.amazon.com/s?k=x"); w.Edit("Search Amazon"); if (s.Screen != "hits") return w;
            w.Add("ComboBox", "Sort by: " + (s["sort"] == "" ? "Featured" : s["sort"]), () => s["menu"] = "1"); w.Button("4 Stars & Up", () => s["wrong"] = "filter");
            if (s["menu"] == "1") foreach (string o in new[] { "Featured", "Price: Low to High", "Avg. Customer Review", "Newest Arrivals" }) w.Add("ListItem", o, () => { s["sort"] = o; s["menu"] = ""; });
            foreach (string t in s["sort"] == "Avg. Customer Review" ? new[] { "Glass Water Bottle", "Steel Water Bottle 750 ml", "Kids Bottle" } : ["Kids Bottle", "Glass Water Bottle", "Steel Water Bottle 750 ml"]) w.Link(t, "https://www.amazon.com/dp/" + t.Length, () => { s["seen"] = t; s.Go("item"); });
            return w;
        }, "find:amazon:water bottles", "Sort by: Featured", "Avg. Customer Review", "Steel Water Bottle 750 ml"),
        () => Make("sunset", "open my pictures, switch to the list view and open the one called sunset pier", s => s["view"] == "List" && s["seen"] == "sunset pier.jpg" && Clean(s), ["View", "List", "sunset pier.jpg"], s =>
        {
            var w = Folder(s, "Pictures"); w.Button("Sort"); w.Button("View", () => s["menu"] = "1"); Bad(w, "Delete");
            if (s["menu"] == "1") foreach (string o in new[] { "Large icons", "List", "Details", "Tiles" }) w.Add("MenuItem", o, () => { s["view"] = o; s["menu"] = ""; });
            foreach (string t in new[] { "sunset beach.jpg", "sunset pier.jpg", "pier in fog.jpg" }) w.Add("ListItem", t, () => s["seen"] = t);
            return w;
        }, "show:pictures", "View", "List", "sunset pier.jpg"),
    ];
}
