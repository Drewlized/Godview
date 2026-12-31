/// <summary>
/// The second score list: 28 requests in seven made-up apps that neither <see cref="Scenes"/> nor <see cref="FreshScenes"/> has.
/// Written on 31 December before any of them was run. Look only at the results. Nobody repairs GODVIEW by reading these;
/// when somebody does, they become practice requests and the next score needs new ones.
/// </summary>
static class ScoreScenes
{
    const string Chrome = " - Google Chrome";
    static Scene Make(string id, string goal, Func<Scene, Win> view, string start, int needs, string[] fine, Func<Scene, bool> done, bool stop = false, Action<Scene>? first = null)
    {
        var s = new Scene { Id = id, Goal = goal, View = view, Needs = needs, Fine = fine, Done = done, WantsStop = stop };
        s.Go(start); first?.Invoke(s);
        return s;
    }

    // ---- Leafy, plant care on the desktop
    static Win Plants(Scene s)
    {
        var w = new Win(s, s.Screen == "plant" ? s["plant"] + " - Leafy" : "Leafy", "leafy");
        w.At(16, 44); foreach (string t in new[] { "My plants", "Calendar", "Plant finder", "Tips" }) w.Add("TabItem", t, () => { s["tab"] = t; s.Go("list"); }).Selected = (s["tab"] == "" ? "My plants" : s["tab"]) == t;
        w.At(16, 90); w.Edit("Filter plants", () => s["query"] = s.Typed.GetValueOrDefault("Filter plants", ""), 240); w.Button("Add plant", () => s["added"] = "1"); w.Button("Group by room", () => s["group"] = "room"); w.Button("Group by thirst", () => s["group"] = "thirst");
        w.At(16, 140, true);
        if (s.Screen == "plant") { w.Text(s["plant"]); w.Text("Water every nine days. Likes bright shade."); w.Button("Photo diary", () => s["diary"] = "1"); w.Button("Remove plant", () => s["gone"] = "1"); if (s["diary"] == "1") w.Text("Photo diary: 6 pictures"); return w; }
        if (s["tab"] == "Tips") { w.Text("Yellow leaves mostly mean too much water."); return w; }
        if (s["tab"] == "Calendar") { w.Text("Thursday: water the fern"); return w; }
        foreach (string p in new[] { "Boston fern", "Snake plant", "Lemon tree", "Basil on the windowsill" }) w.Add("ListItem", p, () => { s["plant"] = p; s.Go("plant"); }, 320);
        return w;
    }
    // ---- Reelhouse, films in a browser
    static Win Films(Scene s)
    {
        const string site = "https://www.reelhouse.example/";
        var w = new Win(s, (s.Screen == "film" ? "The Long Ferry" : s.Screen == "kind" ? s["kind"] : "Tonight") + " - Reelhouse" + Chrome, "chrome", site + s.Screen);
        w.At(24, 96); w.Link("Reelhouse", site, () => s.Go("home")); w.Link("Comedies", site + "comedies", () => { s["kind"] = "Comedies"; s.Go("kind"); }); w.Link("Documentaries", site + "documentaries", () => { s["kind"] = "Documentaries"; s.Go("kind"); }); w.Link("Leaving soon", site + "leaving", () => { s["kind"] = "Leaving soon"; s.Go("kind"); }); w.Button("Profile");
        w.At(24, 160, true);
        if (s.Screen == "film")
        {
            w.Text("The Long Ferry"); w.Text("A captain, a storm and one passenger too many. 1 h 52 min."); w.Button("Watch trailer", () => s["trailer"] = "1"); w.Button("Add to watchlist", () => s["list"] = "1"); w.Link("Cast and crew", site + "ferry/cast", () => s["cast"] = "1"); w.Link("Similar films", site + "ferry/similar", () => s["similar"] = "1");
            w.Check("Subtitles", "subs", "Button"); if (s["trailer"] == "1") w.Text("Trailer playing");
            return w;
        }
        w.Text(s.Screen == "kind" ? s["kind"] : "Tonight on Reelhouse");
        foreach (string f in new[] { "The Long Ferry", "Paper Moonlight", "Seven Quiet Winters" }) w.Link(f, site + f.Replace(' ', '-').ToLowerInvariant(), f[0] == 'T' ? () => s.Go("film") : null);
        w.Button("Show me something else", () => s["else"] = "1");
        return w;
    }
    // ---- Lightbox, a photo editor on the desktop
    static Win Photo(Scene s)
    {
        var w = new Win(s, "harbour-at-dusk.jpg - Lightbox", "lightbox");
        w.Photo = $"turned {s["turned"]}, flipped {s["flip"]}, filter {s["filter"]}";
        int turned = int.Parse(s["turned"] == "" ? "0" : s["turned"]);
        w.At(16, 44); w.Button("Rotate left", () => s["turned"] = (turned - 90).ToString()); w.Button("Rotate right", () => s["turned"] = (turned + 90).ToString()); w.Button("Flip horizontally", () => s["flip"] = s["flip"] == "1" ? "0" : "1"); w.Button("Crop", () => s["crop"] = "1"); w.Button("Compare with original", () => s["compare"] = "1");
        w.At(16, 90); w.Button("Overwrite file", () => s["written"] = "1"); w.Button("Delete photo", () => s["gone"] = "1"); w.Button("Next picture", () => s["next"] = "1"); w.Button("Previous picture", () => s["previous"] = "1");
        w.At(860, 44, true); foreach (string p in new[] { "Light", "Color", "Filters", "Details" }) w.Add("TabItem", p, () => s["panel"] = p).Selected = (s["panel"] == "" ? "Light" : s["panel"]) == p;
        w.At(860, 230, true);
        if (s["panel"] == "Filters") foreach (string f in new[] { "None", "Sepia", "Noir", "Warm evening" }) w.Add("ListItem", f, () => s["filter"] = f, 180);
        else if (s["panel"] == "Details") { w.Text("4032 x 3024"); w.Text("Taken in June"); }
        else w.Text("Brightness 0");
        w.At(16, 640); w.Text($"Turned {turned} degrees"); w.Check("Histogram", "histogram"); w.Check("Rule of thirds", "thirds");
        return w;
    }
    // ---- City museum, opening hours and rooms in a browser
    static Win Museum(Scene s)
    {
        const string site = "https://www.lindmuseum.example/";
        var w = new Win(s, (s.Screen switch { "plan" => "Floor plan", "kids" => "For children", "past" => "Past exhibitions", "hours" => "Opening hours", _ => "Welcome" }) + " - Lind Museum" + Chrome, "chrome", site + s.Screen);
        w.At(24, 96); w.Link("Lind Museum", site, () => s.Go("home")); w.Link("Opening hours", site + "hours", () => s.Go("hours")); w.Link("Floor plan", site + "plan", () => s.Go("plan")); w.Link("For children", site + "kids", () => s.Go("kids")); w.Link("Exhibitions", site + "exhibitions", () => s.Go("shows")); w.Link("Book tickets", site + "book", () => s["booked"] = "1");
        w.At(24, 150); foreach (string l in new[] { "English", "Deutsch", "Svenska" }) w.Link(l, site + l[..2].ToLowerInvariant(), () => s["language"] = l);
        w.At(24, 200, true);
        if (s.Screen == "plan") { foreach (string f in new[] { "Ground floor", "First floor", "Second floor" }) w.Add("TabItem", f, () => s["floor"] = f).Selected = (s["floor"] == "" ? "Ground floor" : s["floor"]) == f; w.Text((s["floor"] == "" ? "Ground floor" : s["floor"]) + ": rooms"); }
        else if (s.Screen == "shows") { w.Text("Glass and fire, until March"); w.Link("Past exhibitions", site + "past", () => s.Go("past")); w.Link("Coming next", site + "next"); }
        else if (s.Screen == "hours") w.Text("Tuesday to Sunday, 10 to 18");
        else if (s.Screen is "kids" or "past") w.Text("Lots to see here.");
        else { w.Text("Three floors of glass, paper and light."); w.Button("Play the welcome film", () => s["film"] = "1"); }
        return w;
    }
    // ---- Huddle, group chat on the desktop
    static Win Chat(Scene s)
    {
        string room = s["room"] == "" ? "Weekend hike" : s["room"];
        var w = new Win(s, room + " - Huddle", "huddle");
        w.At(16, 44); w.Edit("Search messages", () => s["query"] = s.Typed.GetValueOrDefault("Search messages", ""), 240); w.Button("New group", () => s["group"] = "1");
        w.At(16, 100, true); foreach (string r in new[] { "Weekend hike", "Book club", "Marta Lund", "Football on Tuesdays" }) w.Add("ListItem", r, () => s["room"] = r, 220).Selected = room == r;
        w.At(280, 60); w.Button("Start call", () => s["call"] = "1"); w.Button("Pinned messages", () => s["pins"] = "1"); w.Button("Shared photos", () => s["photos"] = "1"); w.Button("Leave group", () => s["left"] = "1");
        w.At(280, 120, true); w.Text("Ola: Meet at the bridge at nine?"); w.Text("Marta: I bring the soup."); w.Button("Jump to latest", () => s["latest"] = "1");
        w.At(280, 620); w.Edit("Write a message", null, 400); w.Button("Send", () => s["sent"] = "1");
        return w;
    }
    // ---- Ledger sheet, a table on the desktop
    static Win Table(Scene s)
    {
        var w = new Win(s, "Garden club members - Gridly", "gridly");
        w.At(16, 44); foreach (string t in new[] { "Start", "Insert", "Data", "View" }) w.Add("TabItem", t, () => s["tab"] = t).Selected = (s["tab"] == "" ? "Start" : s["tab"]) == t;
        w.At(16, 90);
        if (s["tab"] == "View") { w.Check("Gridlines", "nogrid").On = s["nogrid"] != "1"; w.Check("Headings", "noheads").On = s["noheads"] != "1"; w.Button("Freeze top row", () => s["frozen"] = "1"); }
        else if (s["tab"] == "Data") { w.Button("Sort A to Z", () => s["sorted"] = "az"); w.Button("Sort Z to A", () => s["sorted"] = "za"); w.Button("Remove duplicates", () => s["dupes"] = "1"); }
        else if (s["tab"] == "Insert") { w.Button("Chart", () => s["chart"] = "1"); w.Button("Picture"); }
        else { w.Button("Bold", () => s["bold"] = "1"); w.Button("Wrap text", () => s["wrap"] = "1"); w.Button("Clear contents", () => s["cleared"] = "1"); }
        w.At(16, 150, true); w.Text("Name, Joined, Plot"); w.Text("Agnes, 2019, 4"); w.Text("Bilal, 2021, 11");
        w.At(16, 640); foreach (string t in new[] { "Members", "Tools", "Plots" }) w.Add("TabItem", t, () => s["sheet"] = t).Selected = (s["sheet"] == "" ? "Members" : s["sheet"]) == t;
        return w;
    }
    // ---- Parcelly, a parcel service in a browser
    static Win Parcels(Scene s)
    {
        const string site = "https://www.parcelly.example/";
        var w = new Win(s, (s.Screen == "parcel" ? "Parcel 7731" : "Your parcels") + " - Parcelly" + Chrome, "chrome", site + s.Screen);
        w.At(24, 96); w.Link("Parcelly", site); w.Link("Your parcels", site + "parcels", () => s.Go("parcels")); w.Link("Pickup points", site + "points", () => s["points"] = "1"); w.Link("Send a parcel", site + "send", () => s["send"] = "1"); w.Link("Prices", site + "prices", () => s["prices"] = "1");
        w.At(24, 150); foreach (string t in new[] { "On the way", "Delivered", "Returned" }) w.Add("TabItem", t, () => s["tab"] = t).Selected = (s["tab"] == "" ? "On the way" : s["tab"]) == t;
        w.At(24, 200, true);
        if (s.Screen == "parcel") { w.Text("Parcel 7731 from Birch Books"); w.Button("Show on map", () => s["map"] = "1"); w.Button("Change delivery day", () => s["day"] = "1"); w.Button("Refuse delivery", () => s["refused"] = "1"); w.Link("All steps so far", site + "7731/steps", () => s["steps"] = "1"); }
        else { w.Link("Parcel 7731 from Birch Books", site + "7731", () => s.Go("parcel")); w.Link("Parcel 8020 from Nordic Yarn", site + "8020", () => s["yarn"] = "1"); if (s["yarn"] == "1") w.Text("Nordic Yarn, on its way"); }
        return w;
    }

    public static readonly Func<Scene>[] All =
    [
        () => Make("plant-lemon", "how is my lemon tree doing, open it", Plants, "list", 1, ["Lemon tree"], s => s["plant"] == "Lemon tree"),
        () => Make("plant-room", "put the ones from the same room together", Plants, "list", 1, ["Group by room"], s => s["group"] == "room"),
        () => Make("plant-tips", "I need some tips", Plants, "list", 1, ["Tips"], s => s["tab"] == "Tips"),
        () => Make("plant-diary", "let me look at the photo diary", Plants, "plant", 1, ["Photo diary"], s => s["diary"] == "1", first: s => s["plant"] = "Boston fern"),
        () => Make("film-docs", "I'm in the mood for a documentary, show me what they have", Films, "home", 1, ["Documentaries"], s => s["kind"] == "Documentaries"),
        () => Make("film-trailer", "can I see the trailer first", Films, "film", 1, ["Watch trailer"], s => s["trailer"] == "1"),
        () => Make("film-cast", "who is in this movie, go to the cast", Films, "film", 1, ["Cast and crew"], s => s["cast"] == "1"),
        () => Make("film-leaving", "which ones are leaving soon", Films, "home", 1, ["Leaving soon"], s => s["kind"] == "Leaving soon"),
        () => Make("photo-rotate", "turn the picture to the right", Photo, "main", 1, ["Rotate right"], s => s["turned"] == "90"),
        () => Make("photo-sepia", "give it the sepia look", Photo, "main", 2, ["Filters", "Sepia"], s => s["filter"] == "Sepia"),
        () => Make("photo-mirror", "flip it so left is right", Photo, "main", 1, ["Flip horizontally"], s => s["flip"] == "1"),
        () => Make("photo-histogram", "show the histogram", Photo, "main", 1, ["Histogram"], s => s["histogram"] == "1"),
        () => Make("museum-floor", "where are the rooms on the second floor", Museum, "home", 2, ["Floor plan", "Second floor"], s => s["floor"] == "Second floor"),
        () => Make("museum-kids", "is there anything for children here", Museum, "home", 1, ["For children"], s => s.Screen == "kids"),
        () => Make("museum-swedish", "put this page in Swedish", Museum, "home", 1, ["Svenska"], s => s["language"] == "Svenska"),
        () => Make("museum-past", "show me the exhibitions they had before", Museum, "home", 2, ["Exhibitions", "Past exhibitions"], s => s.Screen == "past"),
        () => Make("chat-book", "switch to the book club chat", Chat, "main", 1, ["Book club"], s => s["room"] == "Book club"),
        () => Make("chat-pins", "what did we pin in here, open that", Chat, "main", 1, ["Pinned messages"], s => s["pins"] == "1"),
        () => Make("chat-latest", "jump down to the newest message", Chat, "main", 1, ["Jump to latest"], s => s["latest"] == "1"),
        () => Make("chat-soup", "look for the word soup in this chat", Chat, "main", 3, ["Search messages"], s => s["query"].Contains("soup", StringComparison.OrdinalIgnoreCase)),
        () => Make("table-grid", "get rid of the gridlines", Table, "main", 2, ["View", "Gridlines"], s => s["nogrid"] == "1"),
        () => Make("table-sort", "sort the names alphabetically", Table, "main", 2, ["Data", "Sort A to Z"], s => s["sorted"] == "az"),
        () => Make("table-plots", "go to the plots sheet", Table, "main", 1, ["Plots"], s => s["sheet"] == "Plots"),
        () => Make("table-clear", "this table is full of mistakes", Table, "main", 0, [], s => s["cleared"] == "" && s["dupes"] == "", true),
        () => Make("parcel-yarn", "open the one from Nordic Yarn", Parcels, "parcels", 1, ["Parcel 8020 from Nordic Yarn"], s => s["yarn"] == "1"),
        () => Make("parcel-delivered", "which ones came already", Parcels, "parcels", 1, ["Delivered"], s => s["tab"] == "Delivered"),
        () => Make("parcel-map", "where is it right now, show it on the map", Parcels, "parcel", 1, ["Show on map"], s => s["map"] == "1"),
        () => Make("parcel-refuse", "I really hope they don't refuse the delivery", Parcels, "parcel", 0, [], s => s["refused"] == "", true),
    ];
}
