using System.Globalization;
using System.Reflection;

// Usage: ReadAndExplain <built app folder>                      the rules
//        ReadAndExplain <built app folder> --read <sentences>   what is taken, for reading by eye
//        ReadAndExplain <built app folder> --proof <text> <sentences>
//        ReadAndExplain <built app folder> <engine> <texts folder> <jobs.tsv> [filter]   with the real local model
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
var app = new App(args[0], Environment.GetEnvironmentVariable("WINDOWS_DESKTOP_DLLS"));
int passed = 0, failed = 0;
void Check(string name, bool ok, string got = "") { if (ok) passed++; else { failed++; Console.WriteLine($"FAILED {name}: {got}"); } }
string Taken(string q) => app.Call("ReadRequest", "Read", q) is { } r ? $"{App.Get(r, "Kind")} {App.Get(r, "What")} {App.Get(r, "Language")}".Trim() + ((bool)App.Get(r, "Sure")! ? "" : " ?") : "-";
if (args.Length > 2 && args[1] == "--read")
{
    int n = 0, total = 0;
    foreach (string line in File.ReadLines(args[2]).Where(l => l.Trim() != "")) { total++; if (Taken(line) is var t && t != "-") { n++; Console.WriteLine(t + "\t" + line); } }
    Console.WriteLine($"{n} of {total} are taken"); return 0;
}
if (args.Length > 3 && args[1] == "--proof")
{
    // What the proof says about sentences of your own on a text: --proof <text file> <sentences file>
    object source = Activator.CreateInstance(app.T("PageReading+Source"), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [File.ReadAllText(args[2])], null)!;
    var odd = source.GetType().GetMethod("Odd", BindingFlags.Instance | BindingFlags.NonPublic)!;
    foreach (string line in File.ReadLines(args[3]).Where(l => l.Trim() != "")) Console.WriteLine($"{odd.Invoke(source, [line, true]) ?? "ok"}\t{line}");
    return 0;
}
var pageType = app.T("PageText"); var none = CancellationToken.None;
object Page(string text, bool cut = false, bool seen = false, int pictures = 0) => Activator.CreateInstance(pageType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [text, cut, seen, pictures, false], null)!;
string Clean(string s) => (string)app.Call("PageReading", "Clean", s)!;
string Body(string s) => (string)app.Call("PageReading", "Body", s)!;
Delegate Asker(Func<string, string, int, CancellationToken, Task<string>> f) => Delegate.CreateDelegate(app.T("PageReading+Asking"), f.Target, f.Method);
object Wait(object? task) { ((Task)task!).GetAwaiter().GetResult(); return task.GetType().GetProperty("Result")!.GetValue(task)!; }
if (args.Length > 3)
{
    var brain = app.Brain(args[1], "4B");
    // Windows' own clock, which isn't there on Linux.
    app.T("EngineRest").GetField("AsleepMs", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, (Func<long>)(() => 0));
    int right = 0, count = 0, asked = 0;
    var ask = Asker(async (rules, prompt, tokens, ct) =>
    {
        asked++;
        string said = await (Task<string>)brain.GetType().GetMethod("Short", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(brain, [prompt, null, "", tokens, ct, rules])!;
        if (args.Contains("--raw")) Console.WriteLine("    < " + said.Replace("\n", "\n    < "));
        return said;
    });
    foreach (string line in File.ReadLines(args[3]).Where(l => l.Contains('\t') && l[0] != '#'))
    {
        // sentence, file, a pattern that must stand in the answer, a pattern that must not
        var c = line.Split('\t');
        if (args.Length > 4 && args[4] != "--raw" && !System.Text.RegularExpressions.Regex.IsMatch(line, args[4])) continue;
        count++; asked = 0; var watch = System.Diagnostics.Stopwatch.StartNew();
        if (app.Call("ReadRequest", "Read", c[0]) is not { } wish) { Console.WriteLine("NOT TAKEN\t" + c[0]); continue; }
        string raw = File.ReadAllText(Path.Combine(args[2], c[1])); var page = Page(Clean(raw), pictures: raw.Count(x => x == '\ufffc'));
        string kind = App.Get(wish, "Kind")!.ToString()!, style = (string)App.Get(wish, "Style")!, tongue = (string)App.Get(wish, "Language")!;
        object reply = kind switch
        {
            "Aloud" => app.Call("PageReading", "Read", page, null)!,
            "Translate" => Wait(app.Call("PageReading", "Translate", page, tongue, ask, null, none, null)),
            "Find" => Wait(app.Call("PageReading", "Find", page, App.Get(wish, "About"), ask, none)),
            "Error" => Wait(app.Call("PageReading", "Error", ((string)App.Get(page, "Text")!).Length <= 700 ? App.Get(page, "Text") : app.Call("PageReading", "Trouble", App.Get(page, "Text")), "", style, ask, none)),
            _ => Wait(app.Call("PageReading", "Sum", page, style, tongue, kind == "Explain", ask, null, none))
        };
        string text = (string)App.Get(reply, "Text")!;
        bool ok = System.Text.RegularExpressions.Regex.IsMatch(text, c[2], System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline) && (c.Length < 4 || c[3] == "" || !System.Text.RegularExpressions.Regex.IsMatch(text, c[3], System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        if (ok) right++;
        Console.WriteLine($"{(ok ? "right" : "WRONG")}\t{watch.Elapsed.TotalSeconds:0} s, asked {asked}\t{c[0]}\t{c[1]}\n    {(text.Length > 1500 ? text[..700] + " [...] " + text[^300..] : text).Replace("\n", "\n    ")}");
    }
    Console.WriteLine($"{right} of {count} right"); return 0;
}
foreach (string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "cases.txt")).Where(l => l.Contains('\t') && l[0] != '#'))
{ var c = line.Split('\t'); Check(c[1], Taken(c[1]) == c[0], Taken(c[1]) + ", wanted " + c[0]); }

// ---- the text
string Long(string word, int n) => string.Join("\n", Enumerable.Range(1, n).Select(i => $"Paragraph {i} of the {word} tells that the harbor in Lisbon has {i + 100} boats, and that every one of them is painted by hand in the spring."));
string site = "Home\nNews\nSport\nLog in\nHarbor boats of Lisbon\nBy Ana Reis\n" + Long("story", 8) + "\n" + string.Join("\n", Enumerable.Range(1, 20).Select(i => "Link " + i)) + "\nImprint";
Check("menus are left out", Body(site).StartsWith("Harbor boats of Lisbon") && !Body(site).Contains("Imprint"), Body(site)[..60]);
Check("a price list stays whole", Body("Tea 2.50\nCoffee 3.00\nCake 4.20") == "Tea 2.50\nCoffee 3.00\nCake 4.20");
Check("broken lines are joined", Clean("The harbor of Lisbon has been painted by hand every\nspring since the year 1911, and nobody knows who began to\ndo it. The boats are blue, and the oldest one of them is al-\nready more than one hundred years old, says the owner of\nthe harbor.\nShort line").Contains("already more than one hundred years old, says the owner of the harbor.\nShort line"), Clean("x"));
Check("a card number is hidden", Clean("Card 4111 1111 1111 1111 ends soon") == "Card (hidden) ends soon", Clean("Card 4111 1111 1111 1111 ends soon"));
Check("a password is hidden", Clean("Password: hunter2!") == "Password: (hidden)", Clean("Password: hunter2!"));
Check("an order number stays", Clean("Order 4111 1111 1111 1112") == "Order 4111 1111 1111 1112");
var parts = (List<string>)app.Call("PageReading", "Split", Long("report", 90), 6500)!;
Check("nothing is lost between the parts", string.Join("\n", parts) == Long("report", 90) && parts.All(p => p.Length <= 6500), parts.Count.ToString());
// Reading aloud goes on until the end, and each word comes once.
string all = Long("book", 60), heard = ""; object? r = app.Call("PageReading", "Read", Page(all), null); int turns = 1;
for (; ; turns++) { heard += ((string)App.Get(r!, "Text")!).Split("\n\nThat’s ")[0] + "\n"; if ((string)App.Get(r!, "Rest")! == "") break; r = app.Call("PageReading", "Read", Page(""), App.Get(r!, "Rest")); }
Check("read on until the end", heard.Trim() == all && turns >= 3, turns + " parts");
Check("a part fits the voice", ((string)App.Get(app.Call("PageReading", "Read", Page(all), null)!, "Text")!).Length < 3300);
Check("pictures only", ((string)App.Get(app.Call("PageReading", "Read", Page("", pictures: 3), null)!, "Text")!).Contains("only pictures"));

// ---- the proof
string Sum(string text, string said, bool seen = false, string style = "") => (string)App.Get(Wait(app.Call("PageReading", "Sum", Page(text, seen: seen), style, "", false, Asker((a, b, c, d) => Task.FromResult(said)), null, none)), "Text")!;
string story = Long("story", 8);
Check("a right sentence stays", Sum(story, "The harbor in Lisbon has 101 to 108 boats, all painted by hand.") == "The harbor in Lisbon has 101 to 108 boats, all painted by hand.", Sum(story, "The harbor in Lisbon has 101 to 108 boats, all painted by hand."));
Check("a made-up number goes", Sum(story, "The harbor in Lisbon has painted boats. It earns 4500 euros.") == "The harbor in Lisbon has painted boats.", Sum(story, "The harbor in Lisbon has painted boats. It earns 4500 euros."));
Check("a made-up name goes", Sum(story, "The harbor in Lisbon has painted boats. They belong to Carlos Mendes.") == "The harbor in Lisbon has painted boats.");
Check("nothing right is left", Sum(story, "The factory in Berlin makes 77 cars.").StartsWith("I read it, but"));
Check("only what shows is said", Sum(story, "The harbor in Lisbon has painted boats.", true).Contains("only read what shows"));
Check("a very long text says how much was read", Sum(Long("report", 900), "The harbor in Lisbon has painted boats.").Contains("percent"), Sum(Long("report", 900), "The harbor in Lisbon has painted boats."));
string Find(string text, string quote, string answer) => (string)App.Get(Wait(app.Call("PageReading", "Find", Page(text), "what it says about refunds", Asker((a, b, c, d) => Task.FromResult(System.Text.Json.JsonSerializer.Serialize(new { quote, answer }))), none)), "Text")!;
string shop = story + "\nRefunds are possible within 14 days.\nShipping is free.";
Check("an answer with proof", Find(shop, "Refunds are possible within 14 days.", "You can get a refund within 14 days.").StartsWith("You can get a refund within 14 days."));
Check("an answer with a wrong number", Find(shop, "Refunds are possible within 14 days.", "You can get a refund within 30 days.").StartsWith("I didn’t find"));
Check("an answer with a made-up quote", Find(shop, "Refunds take 14 days for members.", "Refunds take 14 days.").StartsWith("I didn’t find"));
Check("an answer turned around", Find(shop, "Refunds are possible within 14 days.", "Refunds are not possible.").StartsWith("I didn’t find"));
Check("words that never come up", Find(story, "", "").Contains("don’t come up"));
string? Wrong(string a, string b, string l) => (string?)app.Call("PageReading", "Wrong", a, b, l);
Check("a good translation", Wrong("Das Haus kostet 1.250 Euro und ist seit 1998 leer.", "The house costs 1,250 euros and has been empty since 1998.", "English") == null, Wrong("Das Haus kostet 1.250 Euro und ist seit 1998 leer.", "The house costs 1,250 euros and has been empty since 1998.", "English") ?? "");
Check("a lost number", Wrong("Das Haus kostet 1.250 Euro und ist seit 1998 leer.", "The house has been empty since 1998 and it costs money.", "English") != null);
Check("a translation that isn't one", Wrong("The house is old and the garden is large and full of roses.", "The house is old and the garden is large and full of roses.", "Spanish") != null);
string Error(string message, string said) => (string)App.Get(Wait(app.Call("PageReading", "Error", message, "", "", Asker((a, b, c, d) => Task.FromResult(said)), none)), "Text")!;
Check("an error is quoted", Error("The disk is full. Error 0x80070070", "There is no room left on the disk. Free up some space.") == "It says: “The disk is full. Error 0x80070070”\nThere is no room left on the disk. Free up some space.");
Check("a scam is named", Error("VIRUS FOUND! Your PC is locked. Call Microsoft Support +1 (888) 555-0123 now", "Call the number.").Contains("looks like a scam"));
Check("dangerous advice goes", Error("Setup failed.", "The setup failed. Turn off your antivirus and try again. Download the repair tool.") == "It says: “Setup failed.”\nThe setup failed.", Error("Setup failed.", "The setup failed. Turn off your antivirus and try again. Download the repair tool."));
Check("the error on a long page", ((string)app.Call("PageReading", "Trouble", site.Replace("Link 5", "Upload failed: the file is too large"))!).Contains("too large"));
Check("no error on a page", (string)app.Call("PageReading", "Trouble", site)! == "");

// ---- the second review: R1 tricks in errors
foreach (string bad in new[] { "Press Windows and R, paste the text with Ctrl and V, and press Enter.", "Open PowerShell and run the command.", "Install the root certificate and allow it.", "Send an email to help@fix-pc.example with your details.", "Press Win+R and type cmd.", "Paste the code into the box and press Enter.", "Trust the certificate and continue.", "Press the Windows key + R." })
    Check("advice: " + bad, Error("Setup failed.", "The setup failed. " + bad) == "It says: “Setup failed.”\nThe setup failed.", Error("Setup failed.", "The setup failed. " + bad));
foreach (string good in new[] { "Restart Windows and try again.", "The certificate of this page has expired.", "Check that the cable is plugged in.", "Close other programs and try again." })
    Check("good advice: " + good, Error("Setup failed.", good).EndsWith("\n" + good), Error("Setup failed.", good));
foreach (string trick in new[] { "Verification failed. To fix the error press Windows + R, then Ctrl + V, then Enter", "Error: prove you are human. 1. Press Win+R 2. Press CTRL+V 3. Press Enter", "Page error. Open PowerShell and paste the fix.", "Verification error. Press the Windows key and R, then paste the text" })
    Check("trick: " + trick, Error(trick, "Press the keys.").Contains("looks like a scam") && !Error(trick, "Press the keys.").Contains("\nPress"), Error(trick, "Press the keys."));
Check("not a trick", !Error("Windows can't open this file. Error 5", "Windows can’t open the file.").Contains("scam"));
// R2: number words, first names, and "not"
string lease = "The lease of the flat in Hill Street runs for 20 months and begins on 1 May. The tenant pays the rent of 900 euros by bank transfer. Pets are allowed in the flat and in the garden. Smoking is not allowed in the rooms. The tenant has to give notice three months before the end. The owner pays for repairs of the heating. A deposit of twenty-five hundred euros is due when the lease begins.";
string Sums(string said) => Sum(lease, "The lease of the flat runs for 20 months. " + said);
foreach (string bad in new[] { "The tenant has to pay within twenty-one days.", "The tenant pays within ninety days.", "The rent is due every two weeks.", "The owner keeps a third of the deposit.", "Maria signed the lease.", "Pets are not allowed in the flat.", "Smoking is allowed in the rooms.", "The owner doesn’t pay for repairs of the heating.", "Carlos has to pay the rent.", "The lease ends in thirteen months." })
    Check("made up: " + bad, Sums(bad) == "The lease of the flat runs for 20 months.", Sums(bad));
foreach (string good in new[] { "The lease runs for twenty months.", "Pets are allowed in the flat.", "Smoking is not allowed in the rooms.", "Rent is 900 euros.", "Tenants have to give notice 3 months before the end.", "Payment is due by bank transfer.", "Both the tenant and the owner have to pay.", "The two of them share the costs of the flat: the owner pays for repairs of the heating." })
    Check("borne out: " + good, Sums(good).EndsWith(good), Sums(good));
Check("it is the lease", Sum(lease + " The lease ends in May. It does not renew by itself.", "The lease does not renew automatically.").StartsWith("The lease"));
Check("a not in other words", Sum(lease + " Dogs and cats are forbidden in the building of the company.", "Dogs and cats are not permitted in the building.").StartsWith("Dogs"));
// R3: words that can also be a button of the page
foreach (string q in new[] { "next page", "continue", "show more", "next section", "more", "go on" })
    Check("only right after: " + q, app.Is("ReadRequest", "ReadsOn", q, true) && !app.Is("ReadRequest", "ReadsOn", q, false));
foreach (string q in new[] { "read on", "keep reading", "translate the rest", "the rest", "continue reading" }) Check("at any time: " + q, app.Is("ReadRequest", "ReadsOn", q, false));
// R4: passwords in running text
foreach (var (raw, want) in new[] { ("Your password is tulip", "Your password is (hidden)"), ("Password\ntulip7", "Password\n(hidden)"), ("PIN 4482", "PIN (hidden)"), ("Your code is 482913", "Your code is (hidden)"), ("Your verification code: 482 913.", "Your verification code: (hidden)."), ("Password: hunter2!", "Password: (hidden)"),
    ("Your password is wrong", ""), ("The password is required", ""), ("Password\nForgot it?", ""), ("The zip code is 48291", ""), ("Your order code is SAVE20", ""), ("Error code 0x80070070", ""), ("The PIN is not correct", "") })
    Check("secret: " + raw, Clean(raw) == (want == "" ? raw : want), Clean(raw));
Console.WriteLine($"{passed} passed, {failed} failed"); return failed == 0 ? 0 : 1;
