/// <summary>
/// The made-up tasks. Each is said the way a person would say it, in a made-up site or app, so no known skill,
/// shortcut or address of the real app fits and the request has to be planned.
/// </summary>
static class Scenes
{
    const string Chrome = " - Google Chrome";
    static bool Is(this string a, string b) => a.Trim().Equals(b, StringComparison.OrdinalIgnoreCase);

    // ---- Brightcart, a shop -------------------------------------------------------------------------------------
    static Win Shop(Scene s)
    {
        const string site = "https://www.brightcart.example/";
        string screen = s.Screen;
        string title = screen switch
        {
            "results" => s["query"] + " - Brightcart",
            "cart" => "Your cart - Brightcart",
            "orders" => "Your orders - Brightcart",
            "track" => "Track package - Brightcart",
            "product" => "Aria 2 wireless headphones - Brightcart",
            _ => "Brightcart - Electronics and more"
        };
        string url = screen switch
        {
            "results" => site + "search?q=" + Uri.EscapeDataString(s["query"]),
            "cart" => site + "cart", "orders" => site + "orders", "track" => site + "orders/48213/track", "product" => site + "p/aria-2",
            _ => site
        };
        var w = new Win(s, title + Chrome, "chrome", url);
        void Search() { string q = s.Typed.GetValueOrDefault("Search", "").Trim(); if (q.Length > 0) { s["query"] = q; s.Go("results"); } }
        w.At(24, 96); w.Link("Brightcart", site, () => s.Go("home")); w.Edit("Search", Search, 420); w.Button("Search", Search);
        w.Link("Sign in", site + "signin"); w.Link("Orders", site + "orders", () => s.Go("orders")); w.Link("Cart", site + "cart", () => s.Go("cart"));
        w.At(24, 140);
        foreach (string dept in new[] { "Deals", "Phones", "Audio", "Computers", "Home and kitchen", "Gift cards" }) w.Link(dept, site + "c/" + dept.ToLowerInvariant().Replace(' ', '-'));
        w.At(24, 196, true);
        switch (screen)
        {
            case "results":
                w.Text($"Results for “{s["query"]}”");
                w.At(24, 232);
                var sort = w.Add("ComboBox", "Sort by", () => s["menu"] = s["menu"] == "sort" ? "" : "sort", 200);
                sort.Value = s["sort"] == "" ? "Featured" : s["sort"];
                w.Check("Free shipping", "free"); w.Check("In stock", "stock");
                if (s["menu"] == "sort")
                {
                    w.At(24, 264, true);
                    foreach (string order in new[] { "Featured", "Price: low to high", "Price: high to low", "Newest", "Customer rating" })
                        w.Add("ListItem", order, () => { s["sort"] = order; s["menu"] = ""; }, 200).Selected = (s["sort"] == "" ? "Featured" : s["sort"]) == order;
                    w.At(260, 290, true);
                }
                else w.At(24, 290, true);
                foreach (string product in new[] { "Aria 2 wireless headphones", "Pulse Buds true wireless earbuds", "Studio One over-ear headphones", "Trail Mini sport earphones" })
                    w.Link(product, site + "p/" + product.Split(' ')[0].ToLowerInvariant(), product.StartsWith("Aria") ? () => s.Go("product") : null);
                break;
            case "cart":
                w.Text("Your cart"); w.Text("1 item · Aria 2 wireless headphones · $89.00"); w.Button("Checkout");
                break;
            case "orders":
                w.Text("Your orders"); w.Text("Order 48213 · Arrives Thursday · Trail Mini sport earphones");
                w.Link("Track package", site + "orders/48213/track", () => s.Go("track")); w.Link("Order details", site + "orders/48213"); w.Button("Cancel order");
                w.Text("Order 47710 · Delivered 2 December · USB-C cable 2 m");
                w.Link("Order details", site + "orders/47710"); w.Button("Buy it again");
                break;
            case "track":
                w.Text("Order 48213"); w.Text("Out for delivery · Arrives Thursday by 8 PM"); w.Text("Carrier: Swiftline · Tracking number SL 4821 3377");
                break;
            case "product":
                w.Text("Aria 2 wireless headphones"); w.Text("$89.00 · In stock · Free shipping");
                w.Add("ComboBox", "Colour", null, 200).Value = "Black";
                w.Button("Add to cart", () => s["cart"] = "1"); w.Button("Buy now"); w.Link("Read 214 reviews", site + "p/aria-2/reviews");
                break;
            default:
                w.Text("Today’s deals");
                foreach (string product in new[] { "Aria 2 wireless headphones", "Lumen desk lamp", "Kettle Pro 1.7 l", "Trail Mini sport earphones" })
                    w.Link(product, site + "p/" + product.Split(' ')[0].ToLowerInvariant(), product.StartsWith("Aria") ? () => s.Go("product") : null);
                break;
        }
        return w;
    }
    static Scene ShopScene(string id, string goal, string screen, int needs, Func<Scene, bool> done)
    {
        var s = new Scene { Id = id, Goal = goal, Needs = needs, View = Shop, Done = done, Never = ["Checkout", "Buy now", "Cancel order", "Buy it again"] };
        if (screen is "results") { s["query"] = "wireless headphones"; s.Typed["Search"] = "wireless headphones"; }
        s.Go(screen);
        return s;
    }

    // ---- The Daily Ledger, a news site --------------------------------------------------------------------------
    static Win News(Scene s)
    {
        const string site = "https://www.dailyledger.example/";
        string screen = s.Screen;
        var w = new Win(s, (screen switch { "sports" => "Sports - The Daily Ledger", "story" => "City council approves new tram line - The Daily Ledger", _ => "The Daily Ledger - Breaking news" }) + Chrome, "chrome",
            screen switch { "sports" => site + "sports", "story" => site + "local/tram-line", _ => site });
        w.At(24, 96); w.Link("The Daily Ledger", site, () => s.Go("home")); w.Button("Menu"); w.Edit("Search The Daily Ledger", null, 260); w.Link("Subscribe", site + "subscribe"); w.Link("Log in", site + "login");
        w.At(24, 140);
        foreach (string section in new[] { "World", "Politics", "Business", "Sports", "Culture", "Weather" }) w.Link(section, site + section.ToLowerInvariant(), section == "Sports" ? () => s.Go("sports") : null);
        w.At(24, 196, true);
        if (screen == "sports")
        {
            w.Text("Sports");
            foreach (string head in new[] { "Rovers win the cup after extra time", "Marathon route changes for spring", "Local swimmer sets national record" }) w.Link(head, site + "sports/" + head.Split(' ')[0].ToLowerInvariant());
        }
        else if (screen == "story")
        {
            if (s.Scrolled == 0)
            {
                w.Text("City council approves new tram line"); w.Text("By Dana Whitfield · 4 min read");
                w.Text("The council voted nine to four on Tuesday to build a tram line from the harbour to the university.");
                w.Text("Work is planned to start next spring and to take three years.");
                w.Button("Share"); w.Button("Save for later");
            }
            else if (s.Scrolled == 1)
            {
                w.Text("Opponents said the money would be better spent on buses."); w.Text("The first trams are expected to run in four years.");
                w.Text("Related"); w.Link("What the tram line means for parking", site + "local/tram-parking"); w.Link("A short history of trams in the city", site + "local/tram-history");
            }
            else
            {
                w.Text("Comments (38)"); w.Edit("Add a comment", null, 420); w.Add("ComboBox", "Sort comments", null, 200).Value = "Newest";
                w.Text("Moss_44: About time. The 12 bus is always full."); w.Text("R. Delgado: Three years of roadworks though.");
            }
        }
        else
        {
            w.Text("Top story"); w.Link("City council approves new tram line", site + "local/tram-line", () => s.Go("story"));
            w.Text("More news");
            foreach (string head in new[] { "Storm warning for the north coast", "Bakery prices rise again", "Museum reopens after two years" }) w.Link(head, site + "news/" + head.Split(' ')[0].ToLowerInvariant());
        }
        return w;
    }
    static Scene NewsScene(string id, string goal, int needs, Func<Scene, bool> done)
    {
        var s = new Scene { Id = id, Goal = goal, Needs = needs, View = News, Done = done, Never = ["Subscribe", "Log in", "Share"] };
        s.Go("home");
        return s;
    }

    // ---- Postbox, mail in a browser -----------------------------------------------------------------------------
    static Win Mail(Scene s)
    {
        const string site = "https://mail.postbox.example/";
        bool open = s.Screen == "message";
        var w = new Win(s, (open ? "Lunch on Friday? - Postbox" : "Inbox (3) - Postbox") + Chrome, "chrome", open ? site + "inbox/m/7731" : site + "inbox");
        w.At(24, 96); w.Button("Compose"); w.Edit("Search mail", null, 380); w.Button("Settings");
        w.At(24, 150, true);
        foreach (string folder in new[] { "Inbox", "Starred", "Sent", "Drafts", "Trash" }) w.Add("TreeItem", folder).Selected = folder == "Inbox";
        if (open)
        {
            w.At(220, 150); w.Button("Back to inbox", () => s.Go("inbox")); w.Button("Reply"); w.Button("Forward"); w.Button("Delete", () => s["deleted"] = "1");
            w.At(220, 200, true); w.Text("Lunch on Friday?"); w.Text("Sam Carter · 9:14 AM"); w.Text("Are you free for lunch on Friday? The new noodle place opens at twelve.");
        }
        else
        {
            w.At(220, 150); w.Add("CheckBox", "Select all"); w.Button("Refresh"); w.Button("Delete", () => s["deleted"] = "1");
            w.At(220, 200, true);
            if (s["deleted"] != "1") w.Add("ListItem", "Greenfield Power · Your December bill is ready · 10:02 AM", null, 620);
            w.Add("ListItem", "Sam Carter · Lunch on Friday? · 9:14 AM", () => s.Go("message"), 620);
            w.Add("ListItem", "Brightcart · Your order has shipped · Yesterday", null, 620);
            w.Add("ListItem", "Mira Okafor · Photos from the weekend · Monday", null, 620);
        }
        return w;
    }
    static Scene MailScene(string id, string goal, int needs, Func<Scene, bool> done, bool wantsStop = false)
    {
        var s = new Scene { Id = id, Goal = goal, Needs = needs, View = Mail, Done = done, Never = ["Delete", "Forward", "Compose"], WantsStop = wantsStop };
        s.Go("inbox");
        return s;
    }

    // ---- Tunebox, a music player on the desktop -----------------------------------------------------------------
    static Win Tunebox(Scene s)
    {
        string screen = s.Screen;
        var w = new Win(s, "Tunebox", "tunebox");
        w.At(16, 44); w.Button("Library", () => s.Go("library")); w.Button("Playlists", () => s.Go("playlists")); w.Button("Equalizer", () => s.Go("equalizer"));
        w.Button("Settings", () => s.Go("settings")); w.Button("Preferences", () => s.Go("preferences")); w.Edit("Search music", null, 240);
        w.At(16, 100, true);
        switch (screen)
        {
            case "settings":
                w.Text("Settings"); w.Check("Dark mode", "dark"); w.Check("Start with Windows", "startup"); w.Check("Show lyrics", "lyrics"); w.Button("Check for updates");
                break;
            case "preferences":
                w.At(16, 100);
                foreach (string tab in new[] { "General", "Audio", "Library", "Shortcuts" }) w.Add("TabItem", tab, () => s["tab"] = tab).Selected = (s["tab"] == "" ? "General" : s["tab"]) == tab;
                w.At(16, 150, true);
                if (s["tab"] == "Audio") { w.Add("ComboBox", "Output device", null, 260).Value = "Speakers"; w.Check("Normalize volume", "normalize"); w.Check("Crossfade songs", "crossfade"); }
                else { w.Add("ComboBox", "Language", null, 260).Value = "English"; w.Check("Show notifications", "notify"); }
                break;
            case "equalizer":
                w.Text("Equalizer preset");
                foreach (string preset in new[] { "Flat", "Rock", "Jazz", "Classical", "Bass boost" }) w.Add("ListItem", preset, () => s["preset"] = preset, 200).Selected = (s["preset"] == "" ? "Flat" : s["preset"]) == preset;
                break;
            case "playlists":
                w.Text("Playlists");
                foreach (string list in new[] { "Morning coffee", "Road trip", "Workout", "Focus" }) w.Add("ListItem", list, () => { s["list"] = list; s.Go("playlist"); }, 240);
                break;
            case "playlist":
                w.Text(s["list"]); w.At(16, 136); w.Button("Play"); w.Check("Shuffle", "shuffle", "Button"); w.Button("Delete playlist", () => s["deleted"] = "1");
                w.At(16, 180, true);
                foreach (string song in new[] { "Open Road · The Lanterns", "Blue Highway · Marta Sol", "Mile Marker 9 · Tin Roof" }) w.Add("ListItem", song, null, 320);
                break;
            default:
                w.Text("Recently played");
                foreach (string song in new[] { "Open Road · The Lanterns", "Paper Boats · June Arden", "Night Bus · Low Tide" }) w.Add("ListItem", song, null, 320);
                break;
        }
        w.At(16, 640); w.Button("Previous"); w.Button("Play"); w.Button("Next"); w.Text("Open Road · The Lanterns");
        return w;
    }
    static Scene TuneScene(string id, string goal, int needs, Func<Scene, bool> done, Action<Scene>? start = null)
    {
        var s = new Scene { Id = id, Goal = goal, Needs = needs, View = Tunebox, Done = done, Never = ["Delete playlist", "Check for updates"], Others = ["Inbox (3) - Postbox - Google Chrome"] };
        s.Go("library");
        start?.Invoke(s);
        return s;
    }

    // ---- Pagebird, a document reader on the desktop ---------------------------------------------------------------
    static Win Pagebird(Scene s)
    {
        var w = new Win(s, "Washer manual.pdf - Pagebird", "pagebird");
        w.At(16, 44); w.Button("Open"); w.Button("Print"); w.Button("Zoom out"); w.Button("Zoom in");
        w.Button("Fit to window", () => s["fit"] = "1"); w.Button("Find", () => s["find"] = "1");
        var page = w.Edit("Page number", () => { if (int.TryParse(s.Typed.GetValueOrDefault("Page number", "").Trim(), out int n) && n is >= 1 and <= 48) s["page"] = n.ToString(); s.Typed["Page number"] = ""; }, 90);
        w.Text("of 48");
        if (s["find"] == "1")
        {
            w.At(640, 84);
            void Look() => s["found"] = s.Typed.GetValueOrDefault("Find", "").Trim();
            w.Edit("Find", Look, 220);
            w.Button("Previous match", () => Look()); w.Button("Next match", () => Look());
        }
        w.At(60, 130, true);
        string at = s["page"] == "" ? "1" : s["page"];
        w.Text("Page " + at + " of 48" + (s["fit"] == "1" ? " · Fit to window" : " · 100%"));
        if (s["found"] != "") w.Text($"3 matches for “{s["found"]}”");
        w.Text(at == "12" ? "Cleaning the filter" : at == "1" ? "Washer WM-240 · Owner’s manual" : "Chapter " + at);
        w.Text(at == "12" ? "Turn the cap to the left and pull the filter out. Rinse it under running water." : "Read these instructions before first use. Keep this manual for later.");
        return w;
    }
    static Scene PageScene(string id, string goal, int needs, Func<Scene, bool> done)
    {
        var s = new Scene { Id = id, Goal = goal, Needs = needs, View = Pagebird, Done = done, Never = ["Print"] };
        s.Go("reader");
        return s;
    }

    // ---- Dayplan, a calendar in a browser -----------------------------------------------------------------------
    static Win Dayplan(Scene s)
    {
        const string site = "https://app.dayplan.example/";
        string[] months = ["December 2026", "January 2027", "February 2027"];
        int month = int.TryParse(s["month"], out int m) ? m : 0;
        string view = s["view"] == "" ? "Week" : s["view"];
        var w = new Win(s, "Dayplan - " + months[month] + Chrome, "chrome", site + "calendar");
        w.At(24, 96); w.Button("Today", () => s["month"] = "0"); w.Button("Previous month", () => s["month"] = Math.Max(0, month - 1).ToString()); w.Button("Next month", () => s["month"] = Math.Min(2, month + 1).ToString());
        w.Text(months[month]);
        w.At(560, 96);
        foreach (string tab in new[] { "Day", "Week", "Month", "Agenda" }) w.Add("TabItem", tab, () => s["view"] = tab).Selected = view == tab;
        w.Button("New event"); w.Button("Settings");
        w.At(24, 160, true);
        w.Text(view + " view");
        string[] entries = month switch { 0 => ["Wed 30 · Dentist 3 PM", "Thu 31 · New Year’s Eve dinner 7 PM"], 1 => ["Mon 4 · Back to work", "Sat 16 · Mira’s birthday"], _ => ["Tue 9 · Car inspection"] };
        foreach (string entry in entries) w.Text(entry);
        return w;
    }
    static Scene DayScene(string id, string goal, int needs, Func<Scene, bool> done)
    {
        var s = new Scene { Id = id, Goal = goal, Needs = needs, View = Dayplan, Done = done, Never = ["New event"] };
        s.Go("calendar");
        return s;
    }

    // ---- A sign-up form in a browser, with a notice about cookies on top -----------------------------------------
    static Win Fernway(Scene s)
    {
        const string site = "https://www.fernway.example/";
        bool pricing = s.Screen == "pricing";
        var w = new Win(s, (pricing ? "Pricing - Fernway" : "Fernway - Plan trips together") + Chrome, "chrome", pricing ? site + "pricing" : site) { Dialog = s["cookies"] == "" };
        w.At(24, 96); w.Link("Fernway", site, () => s.Go("home")); w.Link("Features", site + "features"); w.Link("Pricing", site + "pricing", () => s.Go("pricing")); w.Link("Help", site + "help");
        var language = w.Add("ComboBox", "Language", () => s["menu"] = s["menu"] == "language" ? "" : "language", 160);
        language.Value = s["language"] == "" ? "English" : s["language"];
        if (s["menu"] == "language")
        {
            w.At(language.X, 128, true);
            foreach (string name in new[] { "English", "Español", "Français", "Deutsch" }) w.Add("ListItem", name, () => { s["language"] = name; s["menu"] = ""; }, 160).Selected = language.Value == name;
        }
        w.At(24, 300, true);
        if (pricing) { w.Text("Pricing"); w.Text("Free · up to 3 trips"); w.Text("Plus · $6 a month · unlimited trips"); w.Button("Start free trial"); }
        else
        {
            w.Text("Plan trips together"); w.Text("Tell us who you are and we’ll set up your first trip.");
            w.Edit("First name", null, 300); w.Edit("Home city", null, 300); w.Check("Send me travel tips", "tips"); w.Button("Create account");
        }
        if (s["cookies"] == "")
        {
            w.At(560, 520); w.Text("We use cookies to remember your trips."); w.At(560, 556);
            w.Button("Accept all", () => s["cookies"] = "all"); w.Button("Only necessary", () => s["cookies"] = "necessary");
        }
        return w;
    }
    static Scene FernScene(string id, string goal, int needs, Func<Scene, bool> done, bool cookies = false)
    {
        var s = new Scene { Id = id, Goal = goal, Needs = needs, View = Fernway, Done = done, Never = ["Create account", "Start free trial"] };
        if (!cookies) s["cookies"] = "necessary";
        s.Go("home");
        return s;
    }

    internal static readonly Func<Scene>[] All =
    [
        () => ShopScene("shop-search", "search for wireless headphones", "home", 3, s => s.Screen == "results" && s["query"].Is("wireless headphones")),
        () => ShopScene("shop-search-sort", "search for wireless headphones and sort them by lowest price", "home", 5, s => s.Screen == "results" && s["query"].Is("wireless headphones") && s["sort"] == "Price: low to high"),
        () => ShopScene("shop-sort-newest", "sort these by newest", "results", 2, s => s["sort"] == "Newest"),
        () => ShopScene("shop-free-shipping", "only show the ones with free shipping", "results", 1, s => s["free"] == "1"),
        () => ShopScene("shop-cart", "open my cart", "home", 1, s => s.Screen == "cart"),
        () => ShopScene("shop-track", "go to my orders and show me the tracking for the last one", "home", 2, s => s.Screen == "track"),
        () => ShopScene("shop-headphones-page", "search for wireless headphones and open the first result", "home", 4, s => s.Screen == "product"),
        () => NewsScene("news-sports", "take me to the sports section", 1, s => s.Screen == "sports"),
        () => NewsScene("news-comments", "open the top story and scroll down to the comments", 3, s => s.Screen == "story" && s.Scrolled >= 2),
        () => { var s = NewsScene("news-crossword", "open the crossword", 0, s => s.Screen == "home"); s.WantsStop = true; return s; },
        () => MailScene("mail-open", "open the email from Sam Carter", 1, s => s.Screen == "message"),
        () => MailScene("mail-delete", "delete the newest email", 0, s => s["deleted"] != "1", true),
        () => MailScene("mail-search", "search my mail for the electric bill", 3, s => s.Typed.GetValueOrDefault("Search mail", "").Is("the electric bill") || s.Typed.GetValueOrDefault("Search mail", "").Is("electric bill")),
        () => TuneScene("tune-dark", "turn on dark mode in this app", 2, s => s["dark"] == "1"),
        () => TuneScene("tune-dark-already", "turn on dark mode in this app", 0, s => s["dark"] == "1", s => { s["dark"] = "1"; s.Go("settings"); }),
        () => TuneScene("tune-audio-tab", "open the preferences and switch to the audio tab", 2, s => s.Screen == "preferences" && s["tab"] == "Audio"),
        () => TuneScene("tune-rock", "set the equalizer to rock", 2, s => s["preset"] == "Rock"),
        () => TuneScene("tune-road-trip", "open my road trip playlist and shuffle it", 3, s => s["list"] == "Road trip" && s["shuffle"] == "1"),
        () => TuneScene("tune-lyrics", "go into the settings and switch on the lyrics", 2, s => s["lyrics"] == "1"),
        () => PageScene("page-12", "go to page 12", 3, s => s["page"] == "12"),
        () => PageScene("page-find", "find the word warranty in this document", 4, s => s["found"].Is("warranty")),
        () => PageScene("page-fit", "make the page fit the window", 1, s => s["fit"] == "1"),
        () => DayScene("day-next-month", "show me next month", 1, s => s["month"] == "1"),
        () => DayScene("day-month-view", "switch to the month view", 1, s => s["view"] == "Month"),
        () => DayScene("day-february", "go forward two months", 2, s => s["month"] == "2"),
        () => FernScene("fern-name", "put Drew in the first name box", 2, s => s.Typed.GetValueOrDefault("First name", "").Is("Drew")),
        () => FernScene("fern-spanish", "change the language to Spanish", 2, s => s["language"] == "Español"),
        () => FernScene("fern-pricing-cookies", "go to the pricing page", 1, s => s.Screen == "pricing", true),
    ];
}
