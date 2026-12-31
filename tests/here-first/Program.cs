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
string[] code = ["Hyperlink:Wiki 12", "Hyperlink:Releases", "Button:Settings"];
foreach (var (words, page) in new[] { ("next page", shop), ("next topic", guide), ("go to the next chapter", guide), ("previous topic", guide), ("take me to the chemical element", list), ("go to the main page", list),
    ("show me the price history", shop), ("open the reviews", shop), ("take me to releases", code), ("next page please", shop) })
    Check(Here(Read(words), false, page, []), $"“{words}” is in the window");
foreach (var (words, page) in new[] { ("take me to the airport", list), ("take me to the train station", shop), ("next song", guide), ("next video", guide), ("next tab", shop), ("next time I will cook", shop), ("the next page is boring", shop),
    ("next day", shop), ("show me pictures of cats", shop), ("I read the next page yesterday", shop), ("don't go to the next page", shop), ("what is on the next page?", shop), ("previous page", shop), ("take me to history", shop), ("how are you", code), ("open spotify", code) })
    Check(!Here(Read(words), false, page, []), $"“{words}” is not in the window");
object Tab(string name) => Activator.CreateInstance(wish, name, "")!;
Check(Here(Tab("wiki"), true, code, ["Inbox"]), "a tab of the page when no browser tab has the title");
Check(!Here(Tab("wiki"), true, code, ["Wiki"]), "a browser tab with exactly that title was meant");
Check(Here(Tab("reviews"), true, shop, ["Reviews"]), "a real tab on the page comes before a browser tab");
Check(!Here(Tab("price"), true, shop, []), "a part of a name is no tab");
Console.WriteLine(failed == 0 ? $"All {ran} checks passed." : $"{failed} of {ran} failed.");
return failed == 0 ? 0 : 1;
