using System.Reflection;

// Usage: HereFirst <built app folder>
// Words that name something in the window in front come before small talk, browser tabs and directions. Windows here are only lists of names.
int failed = 0, ran = 0;
var app = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "Godview.dll")));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
var rule = app.GetType("DrewOrbit.HereFirst", true)!; var wish = rule.GetNestedType("Wish", Any)!;
object? Read(string q) => rule.GetMethod("Read", Any)!.Invoke(null, [q]);
bool Here(object? w, bool tab, string[] page, string[] strip) => w != null && (bool)rule.GetMethod("Here", Any)!.Invoke(null, [w, tab, page.Select(c => (c.Split(':', 2)[0], c.Split(':', 2)[1])).ToArray(), strip])!;
void Check(bool ok, string name) { ran++; if (!ok) { failed++; Console.WriteLine("FAIL " + name); } }

string[] guide = ["Hyperlink:Next: Installing the tools", "Hyperlink:Previous: Overview", "Hyperlink:Index", "Edit:Search"];
string[] list = ["Hyperlink:Mercury (planet)", "Hyperlink:Mercury (chemical element)", "Hyperlink:Main page", "Hyperlink:Airport parking lot"];
string[] shop = ["Hyperlink:Next page", "Hyperlink:Next day delivery", "Button:Add to cart", "Hyperlink:Price history", "TabItem:Reviews"];
string[] comic = ["Hyperlink:< Prev", "Hyperlink:Next >", "Hyperlink:Random", "Hyperlink:A Light in the Attic"];
string[] code = ["Hyperlink:Wiki 12", "Hyperlink:Releases", "Button:Settings"];
foreach (var (words, page) in new[] { ("next page", shop), ("next topic", guide), ("go to the next chapter", guide), ("previous topic", guide), ("take me to the chemical element", list), ("go to the main page", list),
    ("show me the price history", shop), ("open the reviews", shop), ("take me to releases", code), ("next page please", shop), ("go to the previous comic", comic), ("show me the next recipe", comic), ("more please, the next page of stories", comic), ("open the book called a light in the attic", comic) })
    Check(Here(Read(words), false, page, []), $"“{words}” is in the window");
foreach (var (words, page) in new[] { ("take me to the airport", list), ("take me to the train station", shop), ("next song", guide), ("next video", guide), ("next tab", shop), ("next time I will cook", shop), ("the next page is boring", shop),
    ("next day", shop), ("show me pictures of cats", shop), ("I read the next page yesterday", shop), ("don't go to the next page", shop), ("what is on the next page?", shop), ("previous page", shop), ("take me to history", shop), ("how are you", code), ("open spotify", code), ("the next comic is funny", comic), ("play the next song", comic), ("show me the next video", comic), ("go to the next window", comic), ("next time", comic), ("open the file called random", comic), ("open the app called random", comic) })
    Check(!Here(Read(words), false, page, []), $"“{words}” is not in the window");
object Tab(string name) => Activator.CreateInstance(wish, name, "", "", false)!;
Check(Here(Tab("wiki"), true, code, ["Inbox"]), "a tab of the page when no browser tab has the title");
Check(!Here(Tab("wiki"), true, code, ["Wiki"]), "a browser tab with exactly that title was meant");
Check(Here(Tab("reviews"), true, shop, ["Reviews"]), "a real tab on the page comes before a browser tab");
Check(!Here(Tab("price"), true, shop, []), "a part of a name is no tab");
// A control named as the tool, and a zoom or a step through something on the page. Plain "zoom in" and "go back" stay the browser's.
string[] map = ["Hyperlink:Zoom In", "Hyperlink:Zoom Out", "Button:Layers"], books = ["Hyperlink:previous", "Hyperlink:next", "Hyperlink:Travel"];
foreach (var (words, page) in new[] { ("zoom in on the map with the plus button", map), ("zoom out on the map", map), ("zoom in on the map please", map), ("go back one page of books with the previous button", books), ("go back one page of books", books), ("go forward one page of books", books), ("change the map using the layers button", map) })
    Check(Here(Read(words), false, page, []), $"“{words}” means the page's own button");
foreach (var words in new[] { "zoom in", "zoom out a bit", "zoom in on this page", "zoom in on the page", "zoom in on the text", "go back", "go back one page", "go back a page please", "scroll with the left mouse button", "I zoomed in on the map with the plus button", "don't zoom in on the map with the plus button" })
    Check(!Here(Read(words), false, [.. map, .. books], []), $"“{words}” stays as it was");
Check(!Here(Read("zoom in on the map"), false, books, []), "no zoom button on the page, so the browser zooms");
var said = app.GetType("DrewOrbit.SaidControl", true)!;
bool Says(string goal, string label) => (bool)said.GetMethod("Says", Any)!.Invoke(null, [goal, label])!;
Check(Says("zoom in on the map with the plus button", "Zoom In") && !Says("zoom in on the map with the plus button", "Zoom Out"), "the plus button is Zoom in");
Check(Says("go back one page of books with the previous button", "previous") && !Says("go back one page of books", "next"), "back is previous");
Check(!Says("finish it with the pay button", "Pay") && !Says("clear it with the delete button", "Delete") && !Says("answer with the send button", "Send"), "a button that pays, deletes or sends keeps its question");
// A thing by its name is no program with another name.
bool Stranger(string q, string program) => (bool)rule.GetMethod("Stranger", Any)!.Invoke(null, [q, program])!;
foreach (var (q, program) in new[] { ("open small tent", "Paint"), ("open the small tent", "Notepad"), ("show me the blue jacket", "Photos"), ("open the travel book", "Microsoft Edge"), ("open green backpack please", "Word") }) Check(Stranger(q, program), $"“{q}” is not {program}");
foreach (var (q, program) in new[] { ("open Paint", "Paint"), ("open paynt", "Paint"), ("open Chrome", "Google Chrome"), ("open the browser", "Google Chrome"), ("open something to draw with", "Paint"), ("I want to draw something", "Paint"), ("open my music app", "Spotify"), ("open the text editor", "Notepad"), ("open the calculator", "Calculator"), ("open Word", "Microsoft Word"), ("open file explorer", "File Explorer"), ("open my files", "File Explorer"), ("open the settings", "Settings"), ("open photoshop", "Adobe Photoshop"), ("open my mail", "Outlook"), ("open my pictures", "Photos"), ("open the spreadsheet", "Excel") }) Check(!Stranger(q, program), $"“{q}” can be {program}");
foreach (var (q, program) in new[] { ("open roadblocks", "Roblox"), ("open twitter", "X"), ("open insta", "Instagram"), ("open fort night", "Fortnite") }) Check(!Stranger(q, program), $"“{q}” still asks for {program}");
Check(Here(Read("open small tent"), false, ["Hyperlink:Small Tent, green, for two people", "Hyperlink:Large Tent"], []) && !Here(Read("open small tent"), false, ["Hyperlink:Large Tent"], []), "a product with a longer name is on the page");
Console.WriteLine(failed == 0 ? $"All {ran} checks passed." : $"{failed} of {ran} failed.");
return failed == 0 ? 0 : 1;
