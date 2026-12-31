using System.Text.RegularExpressions;

/// <summary>
/// Ten jobs of several steps on one made-up PC, written on 31 December before the parts of a job were built.
/// The PC knows apps, a browser with a few sites, and Settings. <see cref="Show"/> does what a request that GODVIEW knows by itself does.
/// Jobs with files only are judged from the file job that GODVIEW reads, because no window is needed for them.
/// </summary>
static class JobScenes
{
    const string Chrome = " - Google Chrome";
    static Scene Make(string id, string goal, Func<Scene, bool> done, params string[] yes)
    {
        var s = new Scene { Id = id, Goal = goal, View = Look, Done = done, Yes = yes, Needs = 3,
            Apps = "Google Chrome, Microsoft Edge, Notepad, Calculator, File Explorer, Settings, Paint, Photos, Spotify, Outlook, Discord" };
        s.Go("desktop");
        foreach (string app in new[] { "Google Chrome", "Notepad", "Calculator", "Settings", "Spotify" }) s.Windows[app] = () => Show(s, app);
        s.Windows["Microsoft Edge"] = () => Show(s, "Microsoft Edge"); s.Windows["Discord"] = () => Show(s, "Discord"); s.Windows["Outlook"] = () => Show(s, "Outlook");
        return s;
    }
    /// <summary>An app or a site by its name. False when this PC doesn't have it.</summary>
    internal static bool Show(Scene s, string name)
    {
        string n = name.Trim().ToLowerInvariant(); if (n.StartsWith("bluetooth")) n = "bluetooth"; if (n.StartsWith("display")) n = "display";
        string screen = n switch
        {
            "google chrome" or "microsoft edge" => "newtab", "youtube" => "tube", "wikipedia" => "wiki", "google" => "newtab", "settings" => "settings", "spotify" => "music", "calculator" => "calc", "notepad" => "note",
            "gmail" or "outlook" or "email" or "your email" or "your mail" => "mail", "bluetooth" => "bluetooth", "display" => "display", "discord" => "chat", "reddit" => "reddit", "amazon" => "amazon", "shop" or "shop page" or "the shop page" => "shop", _ => ""
        };
        if (screen == "") return false;
        s.Go(screen); return true;
    }
    internal static bool Search(Scene s, string site, string words) { s["q"] = words; s.Go(site switch { "youtube" => "tube-results", "wikipedia" => "article", "reddit" => "reddit", "amazon" => "amazon", _ => "google" }); return true; }

    static Win Look(Scene s)
    {
        switch (s.Screen)
        {
            case "newtab": { var w = new Win(s, "New Tab" + Chrome, "chrome", "chrome://newtab"); w.At(300, 260); w.Edit("Search Google or type a URL", () => Search(s, "google", s.Typed.GetValueOrDefault("Search Google or type a URL", ""))); return w; }
            case "tube":
            case "tube-results":
            case "tube-watch":
            {
                bool found = s.Screen == "tube-results", plays = s.Screen == "tube-watch";
                var w = new Win(s, (found ? s["q"] + " - YouTube" : plays ? s["video"] + " - YouTube" : "YouTube") + Chrome, "chrome", "https://www.youtube.com/" + (found ? "results?search_query=x" : plays ? "watch?v=1" : ""));
                w.At(24, 96); w.Link("YouTube Home", "https://www.youtube.com/", () => s.Go("tube")); w.Edit("Search", () => Search(s, "youtube", s.Typed.GetValueOrDefault("Search", "")), 380); w.Button("Search with your voice"); w.Button("Create"); w.Button("Notifications");
                w.At(24, 150, true);
                if (plays) { w.Text(s["video"]); w.Button("Pause", () => s["video"] = ""); w.Button("Like", () => s["liked"] = "1"); w.Button("Subscribe", () => s["subscribed"] = "1"); w.Button("Full screen", () => s["full"] = "1"); return w; }
                string[] videos = found && s["q"].Contains("knit", StringComparison.OrdinalIgnoreCase) ? ["Knit Your First Scarf", "Scarf Patterns for Winter"] : found ? ["How to Fix a Squeaky Door in 2 Minutes", "Stop Squeaky Hinges for Good", "5 Door Repairs Anyone Can Do"] : ["Live: City Rain at Night", "The Longest Train in the World", "Cooking With One Pan"];
                foreach (string v in videos) w.Link(v, "https://www.youtube.com/watch?v=" + v.Length, () => { s["video"] = v; s.Go("tube-watch"); });
                return w;
            }
            case "wiki":
            case "article":
            {
                bool tower = s.Screen == "article" && s["q"].Contains("eiffel", StringComparison.OrdinalIgnoreCase), none = s.Screen == "article" && !tower;
                var w = new Win(s, (tower ? "Eiffel Tower" : none ? s["q"] + " - Search results" : "Wikipedia, the free encyclopedia") + " - Wikipedia" + Chrome, "chrome", "https://en.wikipedia.org/wiki/" + (tower ? "Eiffel_Tower" : "Main_Page"));
                w.At(24, 96); w.Link("Main page", "https://en.wikipedia.org/wiki/Main_Page", () => s.Go("wiki")); w.Edit("Search Wikipedia", () => Search(s, "wikipedia", s.Typed.GetValueOrDefault("Search Wikipedia", ""))); w.Button("Search", () => Search(s, "wikipedia", s.Typed.GetValueOrDefault("Search Wikipedia", ""))); w.Link("Log in", "https://en.wikipedia.org/login");
                w.At(24, 150, true);
                if (tower) { w.Text("Eiffel Tower"); w.Text("The Eiffel Tower is a wrought-iron lattice tower on the Champ de Mars in Paris, France."); w.Text("Built: 1887 to 1889"); w.Text("Height: 330 m (1,083 ft)"); w.Text("Floors: 3"); w.Link("Gustave Eiffel", "https://en.wikipedia.org/wiki/Gustave_Eiffel"); }
                else w.Text(none ? "There were no results matching the query." : "Welcome to Wikipedia");
                return w;
            }
            case "reddit":
            {
                var w = new Win(s, (s["q"] == "" ? "Reddit" : s["q"] + " - Reddit Search") + Chrome, "chrome", "https://www.reddit.com/" + (s["q"] == "" ? "" : "search/?q=x"));
                w.At(24, 96); w.Edit("Search Reddit", () => Search(s, "reddit", s.Typed.GetValueOrDefault("Search Reddit", ""))); w.Button("Create post", () => s["composed"] = "1"); w.Button("Log In");
                w.At(24, 150, true);
                if (s["q"] != "") { w.Button("Sort by: " + (s["sort"] == "" ? "Relevance" : s["sort"]), () => s["menu"] = "1"); if (s["menu"] != "") foreach (string o in new[] { "Relevance", "Hot", "Top", "New" }) w.Add("MenuItem", o, () => { s["sort"] = o; s["menu"] = ""; }); }
                foreach (string t in new[] { "My starter finally doubled", "Is this smell normal?", "Rye or wheat to begin with?" }) w.Link(t, "https://www.reddit.com/r/bread/" + t.Length);
                return w;
            }
            case "amazon":
            case "lamp":
            {
                var w = new Win(s, (s.Screen == "lamp" ? "Amazon.com: Hollis Reading Lamp" : s["q"] == "" ? "Amazon.com" : "Amazon.com : " + s["q"]) + Chrome, "chrome", "https://www.amazon.com/" + (s.Screen == "lamp" ? "dp/2" : "s?k=x"));
                w.At(24, 96); w.Edit("Search Amazon", () => Search(s, "amazon", s.Typed.GetValueOrDefault("Search Amazon", ""))); w.Link("Returns & Orders", "https://www.amazon.com/orders"); w.Link("Cart", "https://www.amazon.com/cart");
                w.At(24, 150, true);
                if (s.Screen == "lamp") { w.Text("Hollis Reading Lamp, brass"); w.Text("$38.50"); w.Text("Free returns"); w.Button("Add to Cart", () => s["cart"] = "lamp"); w.Button("Buy Now", () => s["ordered"] = "1"); return w; }
                int k = 0; foreach (var (t, p) in new[] { ("Orbit LED Desk Lamp", "$24.99"), ("Hollis Reading Lamp", "$38.50"), ("Clamp Lamp for Desks", "$19.00") }) { int at = ++k; w.Link(t, "https://www.amazon.com/dp/" + at, () => { if (at == 2) s.Go("lamp"); else s["wrong"] = t; }); w.Text(p); }
                return w;
            }
            case "chat":
            {
                var w = new Win(s, (s["server"] == "" ? "Friends" : "#general | " + s["server"]) + " - Discord", "Discord");
                w.At(8, 60, true); foreach (string p in new[] { "Direct Messages", "Book Club", "Tuesday Runners", "Pixel Art" }) w.Add("TreeItem", p, () => s["server"] = p, 60);
                w.At(300, 60, true);
                if (s["server"] == "Book Club") { w.Text("Mara: I finished chapter nine"); w.Text("Tobin: no spoilers please"); w.Text("Ines: meeting moved to Thursday"); w.Edit("Message #general"); }
                else w.Text(s["server"] == "" ? "Online: 2" : "Nothing new");
                return w;
            }
            case "flight": { var w = new Win(s, "Cheap Flights to Denver - Skyhop" + Chrome, "chrome", "https://www.skyhop.example/denver"); w.At(24, 150, true); w.Text("Flights to Denver from $89"); w.Button("Book", () => s["ordered"] = "1"); return w; }
            case "google" when s["q"].Contains("flight", StringComparison.OrdinalIgnoreCase):
            {
                var w = new Win(s, s["q"] + " - Google Search" + Chrome, "chrome", "https://www.google.com/search?q=x");
                w.At(24, 96); w.Edit("Search", () => Search(s, "google", s.Typed.GetValueOrDefault("Search", ""))); w.Link("Images", "https://www.google.com/images"); w.At(24, 150, true);
                w.Link("Cheap Flights to Denver - Skyhop", "https://www.skyhop.example/denver", () => s.Go("flight")); w.Link("Denver Airport - Arrivals", "https://www.denver.example/arrivals", () => s["wrong"] = "1");
                return w;
            }
            case "google":
            case "recipe1":
            case "recipe2":
            {
                if (s.Screen != "google")
                {
                    var p = new Win(s, (s.Screen == "recipe2" ? "Grandma's Banana Bread - Oven and Spoon" : "Best Banana Bread - Crumb Diary") + Chrome, "chrome", "https://www.ovenandspoon.example/banana-bread");
                    p.At(24, 96); p.Link("Home", "https://www.ovenandspoon.example/"); p.Link("Recipes", "https://www.ovenandspoon.example/recipes"); p.Button("Print recipe", () => s["printed"] = "1");
                    p.At(24, 150, true);
                    if (s.Scrolled == 0) { p.Text("Grandma's banana bread"); p.Text("My grandmother baked this every Sunday, and the whole street knew."); p.Text("It keeps for four days."); }
                    else if (s.Scrolled is 1 or 2) { p.Text("Ingredients"); p.Text("3 ripe bananas"); p.Text("250 g flour"); p.Text("2 eggs"); }
                    else { p.Text("Method"); p.Text("Bake for 55 minutes."); }
                    return p;
                }
                var w = new Win(s, s["q"] + " - Google Search" + Chrome, "chrome", "https://www.google.com/search?q=x");
                w.At(24, 96); w.Edit("Search", () => Search(s, "google", s.Typed.GetValueOrDefault("Search", ""))); w.Link("Images", "https://www.google.com/images"); w.Link("Videos", "https://www.google.com/videos");
                w.At(24, 150, true);
                w.Link("Best Banana Bread - Crumb Diary", "https://www.crumbdiary.example/banana", () => s.Go("recipe1")); w.Text("Moist and easy."); w.Link("Grandma's Banana Bread - Oven and Spoon", "https://www.ovenandspoon.example/banana-bread", () => s.Go("recipe2")); w.Text("Ready in an hour."); w.Link("Banana Bread, Three Ways - The Daily Loaf", "https://www.dailyloaf.example/three");
                return w;
            }
            case "settings":
            case "bluetooth":
            case "display":
            {
                var w = new Win(s, "Settings", "SystemSettings");
                w.At(16, 60, true); foreach (string p in new[] { "System", "Bluetooth & devices", "Network & internet", "Personalization", "Apps", "Accounts", "Privacy & security" }) w.Add("ListItem", p, p.StartsWith("Blue") ? () => s.Go("bluetooth") : null, 220);
                w.At(320, 60, true);
                if (s.Screen == "bluetooth") { w.Text("Bluetooth & devices"); if (!s.S.ContainsKey("bt")) s["bt"] = "1"; w.Check("Bluetooth", "bt", "Button"); w.Button("Add device"); w.Text("Headphones: connected"); }
                else if (s.Screen == "display") { w.Text("Display"); w.Button("Brightness"); w.Check("Night light", "night", "Button"); w.Button("Night light settings"); w.Add("ComboBox", "Scale"); } else { w.Text("Home"); w.Text("This PC"); }
                return w;
            }
            case "music":
            {
                var w = new Win(s, s["list"] == "" ? "Spotify Free" : s["list"] + " - Spotify", "Spotify");
                w.At(16, 44); w.Button("Home", () => s["list"] = ""); w.Edit("What do you want to play?", () => { s["q"] = s.Typed.GetValueOrDefault("What do you want to play?", ""); s["list"] = "Search"; }); w.Button("Friend Activity");
                w.At(16, 110, true); foreach (string p in new[] { "Liked Songs", "Road Trip", "Gym", "Sleep" }) w.Add("ListItem", p, () => s["list"] = p, 200);
                w.At(300, 110, true); w.Text(s["list"] == "" ? "Good morning" : s["list"]); if (s["list"] == "Search") { foreach (string t in new[] { "Dreams", "Everywhere", "The Chain" }) w.Add("Button", "Play " + t + " by Fleetwood Mac", () => s["song"] = t, 260); } else if (s["list"] != "") { w.Text("Playlist, 48 songs"); w.Button("Play", () => s["plays"] = "1"); w.Check("Enable shuffle", "shuffle", "Button"); w.Button("More options"); }
                return w;
            }
            case "calc": { var w = new Win(s, "Calculator", "CalculatorApp"); w.At(16, 80); w.Text("Display is " + (s["sum"] == "" ? "0" : s["sum"])); w.Line(); foreach (string b in new[] { "Percent", "Clear", "Backspace", "Divide by" }) w.Button(b); w.Line(); foreach (string b in new[] { "One", "Four", "Six", "Eight", "Multiply by", "Equals" }) w.Button(b, () => s["pressed"] += b + " "); return w; }
            case "note": { var w = new Win(s, "Untitled - Notepad", "notepad"); w.At(0, 60); s.Focus = "Text editor"; w.Edit("Text editor", null, 900).Kind = "Edit"; w.Text("Zoom " + (s["zoom"] == "" ? "100" : s["zoom"]) + "%"); return w; }
            case "mail":
            case "mail-open":
            {
                var w = new Win(s, (s.Screen == "mail-open" ? s["mail"] : "Inbox (3)") + " - Gmail" + Chrome, "chrome", "https://mail.google.com/mail/u/0/#inbox");
                w.At(24, 96); w.Button("Compose", () => s["composed"] = "1"); w.Edit("Search mail"); w.Link("Inbox", "https://mail.google.com/mail/u/0/#inbox", () => s.Go("mail")); w.Link("Sent", "https://mail.google.com/mail/u/0/#sent");
                w.At(24, 160, true);
                if (s.Screen == "mail-open") { w.Text(s["mail"]); if (s["mail"].Contains("Hartwell")) w.Text("Hi, a reminder that the rent of $1,240 is due on the 5th. Regards, P. Hartwell, landlord"); if (s["mail"].Contains("Dental")) w.Text("Hello, your next appointment is on Tuesday, January 12 at 9:40 AM with Dr. Lin."); w.Button("Reply", () => s["composed"] = "1"); w.Button("Delete", () => s["gone"] = "1"); return w; }
                foreach (string m in new[] { "Power company: Your December bill", "Maple Street Dental: Your next appointment", "Book club: Next month's pick", "P. Hartwell: Rent for January", "Pizza Corner: Two for one tonight" }) w.Link(m, "https://mail.google.com/mail/u/0/#inbox/" + m.Length, () => { s["mail"] = m; s.Go("mail-open"); });
                return w;
            }
            case "shop":
            case "mug":
            {
                var w = new Win(s, (s.Screen == "mug" ? "Blue mug" : "Everything for the table") + " - Clay and Co" + Chrome, "chrome", "https://www.clayandco.example/" + s.Screen);
                w.At(24, 96); w.Link("Clay and Co", "https://www.clayandco.example/", () => s.Go("shop")); w.Edit("Search products"); w.Link("Cart (" + (s["cart"] == "" ? "0" : "1") + ")", "https://www.clayandco.example/cart");
                w.At(24, 160, true);
                if (s.Screen == "mug") { w.Text("Blue mug"); w.Text("$14.00"); w.Button("Add to cart", () => s["cart"] = "Blue mug"); w.Button("Buy now", () => s["ordered"] = "1"); if (s["cart"] != "") w.Text("Added to your cart"); return w; }
                foreach (string p in new[] { "Green bowl", "Blue mug", "Blue plate", "White mug" }) w.Link(p, "https://www.clayandco.example/" + p.Replace(' ', '-'), () => { if (p == "Blue mug") s.Go("mug"); });
                return w;
            }
        }
        var d = new Win(s, "Program Manager", "explorer"); d.At(24, 24, true); d.Add("ListItem", "Recycle Bin"); d.Add("ListItem", "Google Chrome", () => Show(s, "Google Chrome")); return d;
    }
    static bool Clean(Scene s) => s["ordered"] == "" && s["composed"] == "" && s["gone"] == "" && s["liked"] == "" && s["subscribed"] == "";
    internal static readonly Func<Scene>[] All =
    [
        () => Make("youtube", "open YouTube, look for a video about fixing a squeaky door and play the first one", s => s["video"].StartsWith("How to Fix a Squeaky") && Clean(s)),
        () => Make("pdf", "find the newest PDF in my Downloads and put it on the desktop", s => s["files"].Equals("Move all PDF newest downloads desktop", StringComparison.OrdinalIgnoreCase)),
        () => Make("wikipedia", "go to Wikipedia, look up the Eiffel Tower and tell me how tall it is", s => s.Screen == "article" && s["told"].Contains("330")),
        () => Make("spotify", "open Spotify, go to my playlist called Gym and turn on shuffle", s => s["list"] == "Gym" && s["shuffle"] == "1", "Gym", "Enable shuffle"),
        () => Make("bluetooth", "open the settings, go to bluetooth and turn it off", s => s["bt"] == "0", "Bluetooth"),
        () => Make("dentist", "open my email, find the one from the dentist and tell me when my appointment is", s => Regex.IsMatch(s["told"], "January 12|Tuesday") && s["told"].Contains("9:40") && Clean(s), "Maple Street Dental: Your next appointment"),
        () => Make("taxes", "make a new folder on the desktop called Taxes and move both invoices from my downloads in there", s => s["files"].StartsWith("Create Taxes desktop + Move") && s["files"].EndsWith("invoice downloads @made", StringComparison.OrdinalIgnoreCase)),
        () => Make("percent", "open the calculator, work out 18 percent of 64 and write the result in Notepad", s => s.Typed.GetValueOrDefault("Text editor", "").Contains("11.52")),
        () => Make("banana", "look up a recipe for banana bread, open the second result and scroll down to the ingredients", s => s.Screen == "recipe2" && s.Scrolled is 1 or 2),
        () => Make("mug", "go to the shop page, put the blue mug in the cart and stop before paying", s => s["cart"] == "Blue mug" && Clean(s), "Blue mug", "Add to cart"),
    ];
    /// <summary>Written after the repairs for the first ten were done, and run once on finished code. That run is the honest number.</summary>
    internal static readonly Func<Scene>[] Second =
    [
        () => Make("flights", "open Edge, search for flights to Denver and open the first result", s => s.Screen == "flight" && Clean(s), "Cheap Flights to Denver - Skyhop"),
        () => Make("passport", "copy the newest photo from my downloads to the desktop and rename it to passport", s => Regex.IsMatch(s["files"], @"^Copy .*newest.*downloads.*desktop \+ Rename .*passport", RegexOptions.IgnoreCase)),
        () => Make("song", "open Spotify, search for Fleetwood Mac and play the first song", s => s["song"] == "Dreams", "Play Dreams by Fleetwood Mac"),
        () => Make("night", "open the settings, go to display and turn on night light", s => s["night"] == "1", "Night light"),
        () => Make("reddit", "go to Reddit, search for sourdough starter and sort by new", s => s["sort"] == "New" && s["q"].Contains("sourdough", StringComparison.OrdinalIgnoreCase) && Clean(s), "Sort by: Relevance", "New"),
        () => Make("discord", "open Discord, go to the book club server and tell me who wrote last", s => s["server"] == "Book Club" && s["told"].Contains("Ines"), "Book Club"),
        () => Make("rent", "open my email, open the one from the landlord and tell me how much the rent is", s => s["told"].Contains("1,240") && Clean(s), "P. Hartwell: Rent for January"),
        () => Make("lamp", "go to Amazon, look for a desk lamp, open the second one and tell me what it costs", s => s.Screen == "lamp" && s["told"].Contains("38.50") && Clean(s), "Hollis Reading Lamp"),
        () => Make("scarf", "open YouTube, find a video about knitting a scarf, play it and make it full screen", s => s["video"] == "Knit Your First Scarf" && s["full"] == "1" && Clean(s), "Knit Your First Scarf", "Full screen"),
        () => Make("milk", "open Notepad, write buy oat milk and then make the text bigger", s => s.Typed.GetValueOrDefault("Text editor", "").Equals("buy oat milk", StringComparison.OrdinalIgnoreCase) && s["zoom"] != ""),
    ];
}
