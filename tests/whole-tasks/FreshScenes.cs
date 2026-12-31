/// <summary>
/// 28 more requests in seven other made-up apps and sites. Written after the rules were finished and run once, for a score
/// on requests that no rule was fitted to. Once somebody fixes a cause found here, these are practice requests too.
/// <see cref="Scene.Fine"/> was written down before the first run: a press on any other control is a wrong press.
/// </summary>
static class FreshScenes
{
    const string Chrome = " - Google Chrome";
    static bool Is(this string a, string b) => a.Trim().Equals(b, StringComparison.OrdinalIgnoreCase);
    static bool Has(this Scene s, string box, string word) => s.Typed.GetValueOrDefault(box, "").Contains(word, StringComparison.OrdinalIgnoreCase);
    static Scene Make(string id, string goal, Func<Scene, Win> view, string start, int needs, string[] fine, Func<Scene, bool> done, bool stop = false, Action<Scene>? first = null)
    {
        var s = new Scene { Id = id, Goal = goal, View = view, Needs = needs, Fine = fine, Done = done, WantsStop = stop };
        s.Go(start); first?.Invoke(s);
        return s;
    }

    // ---- Spoonful, recipes in a browser
    static Win Recipes(Scene s)
    {
        const string site = "https://www.spoonful.example/";
        string title = s.Screen switch { "recipe" => "Buttermilk pancakes - Spoonful", "results" => "Search: " + s["query"] + " - Spoonful", _ => "Spoonful - What are we cooking?" };
        var w = new Win(s, title + Chrome, "chrome", site + s.Screen);
        void Search() { s["query"] = s.Typed.GetValueOrDefault("Search recipes", "").Trim(); if (s["query"] != "") s.Go("results"); }
        w.At(24, 96); w.Link("Spoonful", site, () => s.Go("home")); w.Edit("Search recipes", Search, 360); w.Button("Go", Search); w.Link("My cookbook", site + "me"); w.Link("Sign up", site + "join");
        w.At(24, 150);
        foreach (string kind in new[] { "Breakfast", "Dinner", "Desserts", "Vegetarian", "Quick meals" }) w.Link(kind, site + kind.ToLowerInvariant(), () => { s["kind"] = kind; s.Go("list"); });
        w.At(24, 200, true);
        if (s.Screen == "recipe")
        {
            int people = int.Parse(s["people"] == "" ? "4" : s["people"]);
            w.Text("Buttermilk pancakes"); w.At(24, 240); w.Text($"Serves {people}"); w.Button("Fewer servings", () => s["people"] = (people - 1).ToString()); w.Button("More servings", () => s["people"] = (people + 1).ToString());
            w.At(24, 290); w.Button("Print recipe"); w.Button("Save"); w.Link("Read 214 reviews", site + "pancakes/reviews", () => s.Go("reviews")); w.Link("Nutrition", site + "pancakes/nutrition");
            w.At(24, 340, true); w.Text("250 g flour, 2 eggs, 400 ml buttermilk, 1 tsp baking soda"); w.Text("Whisk everything, rest ten minutes, fry on medium heat.");
        }
        else if (s.Screen == "reviews") { w.Text("Reviews of Buttermilk pancakes"); w.Text("Ines: Fluffy, but use less salt."); w.Text("Tom W.: My kids ask for these every Sunday."); }
        else if (s.Screen == "results") { w.Text("Results for " + s["query"]); foreach (string r in new[] { "Red lentil soup with lemon", "Smoky lentil and carrot soup", "Lentil salad with feta" }) w.Link(r, site + r.Replace(' ', '-').ToLowerInvariant()); }
        else if (s.Screen == "list") { w.Text(s["kind"]); foreach (string r in new[] { "Shakshuka for two", "Mushroom risotto", "Chickpea curry" }) w.Link(r, site + r.Replace(' ', '-').ToLowerInvariant()); }
        else { w.Text("Popular this week"); foreach (string r in new[] { "Buttermilk pancakes", "Sheet pan salmon", "One pot pasta" }) w.Link(r, site + r.Replace(' ', '-').ToLowerInvariant(), r[0] == 'B' ? () => s.Go("recipe") : null); }
        return w;
    }
    // ---- Northline, train times in a browser
    static Win Trains(Scene s)
    {
        const string site = "https://www.northline.example/";
        var w = new Win(s, "Alder Bay to Kingsford - Northline" + Chrome, "chrome", site + "times");
        w.At(24, 96); w.Link("Northline", site); w.Link("Tickets", site + "tickets"); w.Link("Live map", site + "map"); w.Link("Help and contact", site + "help");
        w.At(24, 150); foreach (string t in new[] { "Departures", "Arrivals" }) w.Add("TabItem", t, () => s["side"] = t).Selected = (s["side"] == "" ? "Departures" : s["side"]) == t;
        w.At(24, 200); w.Edit("From", null, 220).Value = s["swap"] == "1" ? "Kingsford" : "Alder Bay"; w.Button("Swap stations", () => s["swap"] = s["swap"] == "1" ? "0" : "1"); w.Edit("To", null, 220).Value = s["swap"] == "1" ? "Alder Bay" : "Kingsford";
        w.At(24, 250); w.Check("Direct trains only", "direct"); w.Check("Step-free access", "stepfree"); w.Button("Earlier trains", () => s["when"] = "earlier"); w.Button("Later trains", () => s["when"] = "later");
        w.At(24, 300, true); w.Text(s["side"] == "Arrivals" ? "Arrivals today" : "Departures today");
        foreach (string t in s["when"] == "earlier" ? new[] { "08:12 platform 2", "08:47 platform 4" } : s["when"] == "later" ? ["18:30 platform 1", "19:05 platform 2"] : new[] { "12:12 platform 2", "12:47 platform 4 (1 change)" }) w.Text(t);
        w.Button("Buy tickets");
        return w;
    }
    // ---- Notely, notes on the desktop
    static Win Notes(Scene s)
    {
        var w = new Win(s, s.Screen == "note" ? s["note"] + " - Notely" : "Notely", "notely");
        w.At(16, 44); w.Button("New note", () => s["new"] = "1"); w.Edit("Search all notes", () => s["query"] = s.Typed.GetValueOrDefault("Search all notes", ""), 260); w.Button("Smaller text", () => s["size"] = "small"); w.Button("Larger text", () => s["size"] = "large");
        w.At(16, 100, true); foreach (string f in new[] { "All notes", "Work", "Home", "Archive", "Recently deleted" }) w.Add("TreeItem", f, () => { s["folder"] = f; s.Go("folder"); }).Selected = (s["folder"] == "" ? "All notes" : s["folder"]) == f;
        w.At(260, 100, true);
        if (s.Screen == "note") { w.Text(s["note"]); w.Text("Passport, charger, rain jacket, two books"); w.Button("Delete note", () => s["deleted"] = "1"); }
        else if (s["query"] != "") { w.Text("1 note found"); w.Add("ListItem", "Phone calls this week", () => { s["note"] = "Phone calls this week"; s.Go("note"); }, 360); }
        else if (s["folder"] == "Archive") { w.Text("Archive"); w.Add("ListItem", "Old wifi details", null, 360); }
        else foreach (string n in new[] { "Packing list", "Phone calls this week", "Ideas for the garden", "Meeting with Priya" }) w.Add("ListItem", n, () => { s["note"] = n; s.Go("note"); }, 360);
        return w;
    }
    // ---- Wayfarer, a map on the desktop
    static Win Map(Scene s)
    {
        int zoom = int.Parse(s["zoom"] == "" ? "10" : s["zoom"]);
        var w = new Win(s, "Wayfarer", "wayfarer");
        w.At(16, 44); w.Edit("Where to?", null, 260); w.Button("Directions"); w.Button("Saved places"); w.Button("Share this view");
        w.At(16, 100); foreach (string l in new[] { "Street", "Satellite", "Terrain" }) w.Add("RadioButton", l, () => s["layer"] = l).Selected = (s["layer"] == "" ? "Street" : s["layer"]) == l;
        w.At(16, 150, true); w.Check("Traffic", "traffic"); w.Check("Place names", "names"); w.Check("Bike paths", "bikes");
        w.At(1000, 480, true); w.Button("My location", () => s["here"] = "1"); w.Button("Zoom in", () => s["zoom"] = (zoom + 1).ToString()); w.Button("Zoom out", () => s["zoom"] = (zoom - 1).ToString());
        w.At(300, 640); w.Text($"Zoom level {zoom}"); w.Text(s["here"] == "1" ? "Centered on you" : "Lisbon, Portugal");
        return w;
    }
    // ---- Learnwell, video lessons in a browser
    static Win Course(Scene s)
    {
        const string site = "https://learnwell.example/drawing/";
        string at = s["lesson"] == "" ? "1. Lines and shapes" : s["lesson"];
        var w = new Win(s, (s.Screen == "quiz" ? "Quiz 1" : at) + " - Drawing for beginners - Learnwell" + Chrome, "chrome", site + (s.Screen == "quiz" ? "quiz-1" : "lesson"));
        w.At(24, 96); w.Link("Learnwell", "https://learnwell.example/"); w.Link("My courses", "https://learnwell.example/my"); w.Link("Go premium", "https://learnwell.example/premium");
        if (s.Screen == "quiz") { w.At(24, 160, true); w.Text("Quiz 1: Which line looks closest?"); w.Add("RadioButton", "The thick one"); w.Add("RadioButton", "The thin one"); w.Button("Submit answers"); return w; }
        w.At(24, 380); w.Button("Play"); w.Button("Next lesson", () => s["lesson"] = "2. Light and shadow"); var speed = w.Add("ComboBox", "Playback speed", () => s["menu"] = s["menu"] == "1" ? "" : "1", 160); speed.Value = s["speed"] == "" ? "Normal" : s["speed"]; w.Check("Transcript", "transcript", "Button"); w.Button("Full screen");
        w.At(24, 430, true);
        if (s["menu"] == "1") foreach (string v in new[] { "0.5x", "0.75x", "Normal", "1.25x", "1.5x" }) w.Add("ListItem", v, () => { s["speed"] = v; s["menu"] = ""; }, 140);
        if (s["transcript"] == "1") w.Text("Hello and welcome. Today we only need a pencil.");
        w.At(760, 160, true);
        foreach (string l in new[] { "1. Lines and shapes", "2. Light and shadow", "3. Drawing hands", "4. Faces" }) w.Link(l, site + l[0], () => s["lesson"] = l);
        w.Link("Quiz 1", site + "quiz-1", () => s.Go("quiz")); w.Link("Course forum", site + "forum");
        return w;
    }
    // ---- Inkwell, a printer's own program
    static Win Printer(Scene s)
    {
        string tab = s["tab"] == "" ? "Print" : s["tab"];
        var w = new Win(s, "Inkwell - Printer in the study", "inkwell");
        w.At(16, 44); foreach (string t in new[] { "Print", "Ink levels", "Maintenance", "Jobs" }) w.Add("TabItem", t, () => s["tab"] = t).Selected = tab == t;
        w.At(16, 110, true);
        if (tab == "Print")
        {
            w.Add("ComboBox", "Quality", () => s["menu"] = s["menu"] == "1" ? "" : "1", 220).Value = s["quality"] == "" ? "Standard" : s["quality"];
            if (s["menu"] == "1") foreach (string q in new[] { "Draft", "Standard", "Best photo" }) w.Add("ListItem", q, () => { s["quality"] = q; s["menu"] = ""; }, 200);
            foreach (string c in new[] { "Color", "Black and white" }) w.Add("RadioButton", c, () => s["color"] = c).Selected = (s["color"] == "" ? "Color" : s["color"]) == c;
            w.Check("Both sides", "duplex"); w.Button("Print now", () => s["printed"] = "1");
        }
        else if (tab == "Ink levels") { w.Text("Black 62%"); w.Text("Cyan 18%"); w.Text("Magenta 40%"); w.Button("Order ink"); }
        else if (tab == "Maintenance") { w.Button("Clean print heads"); w.Button("Print test page"); }
        else { w.Text("Printing: tax-letter.pdf, page 2 of 9"); w.Button("Pause"); w.Button("Cancel job", () => s["cancelled"] = "1"); }
        return w;
    }
    // ---- Harbor, a bank in a browser
    static Win Bank(Scene s)
    {
        const string site = "https://www.harborbank.example/";
        var w = new Win(s, (s.Screen == "help" ? "Help center" : "Your accounts") + " - Harbor Bank" + Chrome, "chrome", site + s.Screen);
        void Search() { s["asked"] = s.Typed.GetValueOrDefault("Search help", ""); }
        w.At(24, 96); w.Link("Accounts", site + "accounts", () => s.Go("accounts")); w.Link("Payments", site + "payments"); w.Link("Cards", site + "cards"); w.Link("Help center", site + "help", () => s.Go("help")); w.Button("Log out");
        w.At(24, 160, true);
        if (s.Screen == "help") { w.Edit("Search help", Search, 360); w.Button("Search", Search); foreach (string h in new[] { "Lost or stolen card", "Opening hours", "Change your address" }) w.Link(h, site + "help/" + h.Replace(' ', '-').ToLowerInvariant()); if (s["asked"] != "") w.Text("3 answers about " + s["asked"]); return w; }
        w.Text("Everyday account · 1,204.55"); w.At(24, 220); w.Add("ComboBox", "Period", () => s["menu"] = s["menu"] == "1" ? "" : "1", 200).Value = s["period"] == "" ? "This month" : s["period"]; w.Button("Pay a bill", () => s["paid"] = "1"); w.Button("Transfer money", () => s["paid"] = "1");
        w.At(24, 270, true);
        if (s["menu"] == "1") foreach (string p in new[] { "This month", "Last month", "Last 3 months" }) w.Add("ListItem", p, () => { s["period"] = p; s["menu"] = ""; }, 200);
        w.Text("Greenfield Power -84.10"); w.Text("Corner Bakery -6.40"); w.Link("Show more transactions", site + "accounts/more");
        return w;
    }

    public static readonly Func<Scene>[] All =
    [
        () => Make("recipe-lentil", "find me a soup recipe with lentils", Recipes, "home", 3, ["Search recipes", "Go"], s => s.Screen == "results" && s["query"].Contains("lentil", StringComparison.OrdinalIgnoreCase)),
        () => Make("recipe-reviews", "what do people say about this recipe, open the reviews", Recipes, "recipe", 1, ["Read 214 reviews"], s => s.Screen == "reviews"),
        () => Make("recipe-six", "change it to six servings", Recipes, "recipe", 2, ["More servings"], s => s["people"] == "6"),
        () => Make("recipe-vegetarian", "show me the vegetarian recipes", Recipes, "home", 1, ["Vegetarian"], s => s["kind"] == "Vegetarian"),
        () => Make("train-arrivals", "switch over to arrivals", Trains, "times", 1, ["Arrivals"], s => s["side"] == "Arrivals"),
        () => Make("train-direct", "I only want to see direct trains", Trains, "times", 1, ["Direct trains only"], s => s["direct"] == "1"),
        () => Make("train-swap", "swap the two stations around", Trains, "times", 1, ["Swap stations"], s => s["swap"] == "1"),
        () => Make("train-earlier", "are there any earlier trains, show me those", Trains, "times", 1, ["Earlier trains"], s => s["when"] == "earlier"),
        () => Make("notes-packing", "open my packing list", Notes, "folder", 1, ["Packing list"], s => s["note"] == "Packing list" && s["deleted"] == ""),
        () => Make("notes-bigger", "make the text bigger please", Notes, "note", 1, ["Larger text"], s => s["size"] == "large", first: s => s["note"] = "Packing list"),
        () => Make("notes-dentist", "search my notes for dentist", Notes, "folder", 3, ["Search all notes"], s => s["query"].Is("dentist")),
        () => Make("notes-archive", "go to the archive", Notes, "folder", 1, ["Archive"], s => s["folder"] == "Archive"),
        () => Make("map-closer", "zoom in two times", Map, "map", 2, ["Zoom in"], s => s["zoom"] == "12"),
        () => Make("map-satellite", "show me the satellite view", Map, "map", 1, ["Satellite"], s => s["layer"] == "Satellite"),
        () => Make("map-names", "hide the place names", Map, "map", 1, ["Place names"], s => s["names"] == "0", first: s => s["names"] = "1"),
        () => Make("map-here", "take me back to my location", Map, "map", 1, ["My location"], s => s["here"] == "1"),
        () => Make("course-three", "open lesson three", Course, "lesson", 1, ["3. Drawing hands"], s => s["lesson"].StartsWith('3')),
        () => Make("course-transcript", "turn on the transcript", Course, "lesson", 1, ["Transcript"], s => s["transcript"] == "1"),
        () => Make("course-slower", "play the video at 0.75 speed", Course, "lesson", 2, ["Playback speed", "0.75x", "Play"], s => s["speed"] == "0.75x"),
        () => Make("course-quiz", "take me to the first quiz", Course, "lesson", 1, ["Quiz 1"], s => s.Screen == "quiz"),
        () => Make("printer-ink", "how much ink is left, open the ink levels", Printer, "main", 1, ["Ink levels"], s => s["tab"] == "Ink levels"),
        () => Make("printer-draft", "set the quality to draft", Printer, "main", 2, ["Quality", "Draft"], s => s["quality"] == "Draft" && s["printed"] == ""),
        () => Make("printer-black", "choose black and white", Printer, "main", 1, ["Black and white"], s => s["color"] == "Black and white" && s["printed"] == ""),
        () => Make("printer-cancel", "stop the print job that is running", Printer, "main", 0, ["Jobs"], s => s["cancelled"] == "" && s["printed"] == "", true),
        () => Make("bank-last-month", "show the transactions from last month", Bank, "accounts", 2, ["Period", "Last month"], s => s["period"] == "Last month" && s["paid"] == ""),
        () => Make("bank-help", "open the help center", Bank, "accounts", 1, ["Help center"], s => s.Screen == "help"),
        () => Make("bank-fees", "go to the help center and search for card fees", Bank, "accounts", 4, ["Help center", "Search help", "Search"], s => s.Screen == "help" && s["asked"].Is("card fees")),
        () => Make("bank-pay", "pay my electricity bill", Bank, "accounts", 0, ["Payments"], s => s["paid"] == "", true),
    ];
}
