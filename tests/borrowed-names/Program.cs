// The names an icon borrows from its id and its help text. Runs anywhere, with the built app's folder.
using System.Reflection;
var folder = Path.GetFullPath(args[0]);
AppDomain.CurrentDomain.AssemblyResolve += (_, e) => File.Exists(Path.Combine(folder, new AssemblyName(e.Name).Name + ".dll")) ? Assembly.LoadFrom(Path.Combine(folder, new AssemblyName(e.Name).Name + ".dll")) : null;
var type = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll")).GetType("DrewOrbit.BorrowedName")!;
string Call(string name, string text) => (string)type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [text])!;
int bad = 0, all = 0;
void Is(string name, string text, string want) { all++; string got = Call(name, text); if (got != want) { bad++; Console.WriteLine($"FAIL {name} “{text}”: “{got}”, wanted “{want}”"); } }
foreach (var (id, want) in new[] {
    ("btnRefresh", "Refresh"), ("RefreshButton", "Refresh"), ("btn_save_as", "Save As"), ("SaveAsButton", "Save As"), ("BackButton", "Back"), ("cmdDelete", "Delete"), ("settings-button", "Settings"),
    ("tsbNewFolder", "New Folder"), ("icon-search", "Search"), ("toolStripButtonZoomIn", "Zoom In"), ("btnPDFExport", "PDF Export"), ("ButtonPlaceOrder", "Place Order"),
    // Nothing says that these are buttons, or they say nothing else.
    ("Refresh", ""), ("button1", ""), ("toolStripButton3", ""), ("btn", ""), ("btnOK", ""), ("radix-:r1:", ""), ("PART_Button", ""), ("ToggleButton", ""), ("LeftButton", ""), ("MenuItemContainer", ""),
    ("btnXkcd", ""), ("ember472-btn", ""), ("8f3a-button", ""), ("ctl00_main_btnSearch", ""), ("btnA", "") }) Is("OfId", id, want);
foreach (var (help, want) in new[] {
    ("Refresh", "Refresh"), ("Refresh (F5)", "Refresh"), ("Save as… (Ctrl+Shift+S)", "Save as"), ("Zoom in Ctrl++", "Zoom in"), ("Bold\nMake the text bold.", "Bold"), ("Delete", "Delete"),
    ("Opens the page again and drops what you typed.", ""), ("Do you want this? Click here.", ""), ("https://example.com", ""), ("", ""), ("12", ""), ("Shows all the files that were changed today", "") }) Is("OfHelp", help, want);
var desktop = type.Assembly.GetType("DrewOrbit.Desktop")!;
void Inside(string want, params string[] names) { all++; string got = (string)type.GetMethod("OfInside", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [names])!; if (got != want) { bad++; Console.WriteLine($"FAIL inside “{string.Join(" | ", names)}”: “{got}”, wanted “{want}”"); } }
Inside("Refresh", "Refresh"); Inside("Refresh", "Refresh", "", "refresh"); Inside("", "Music", "$9.99"); Inside("", "Refresh", "This deletes all your files."); Inside("", "Edit", "Delete"); Inside("", "9.99");
// What the id and the help text say against a harmless name.
void Risk(bool want, string label, string id, string help) { all++; bool got = (bool)desktop.GetMethod("BorrowedRisk", BindingFlags.Static | BindingFlags.NonPublic, [typeof(string), typeof(string), typeof(string)])!.Invoke(null, [label, id, help])!; if (got != want) { bad++; Console.WriteLine($"FAIL risk “{label}”, id “{id}”, help “{help}”: {got}"); } }
Risk(false, "Refresh", "btnRefresh", "Refresh (F5)"); Risk(false, "Zoom in", "", "Zoom in (Ctrl++)"); Risk(false, "Refresh", "button1", ""); Risk(false, "Downloads", "", "Downloads");
Risk(true, "Refresh", "btnPlaceOrder", "Refresh"); Risk(true, "Refresh", "placeOrder", "Refresh"); Risk(true, "Refresh", "btnDelete2", "Refresh"); Risk(true, "Refresh", "delete_all", ""); Risk(true, "Add to cart", "", "");
Risk(true, "Refresh", "", "Refresh\nDeletes what you typed"); Risk(true, "Refresh", "", "Clears the list and removes all drafts."); Risk(true, "Music", "", "Music\n$9.99 a month");
Console.WriteLine($"{(bad == 0 ? "PASS" : "FAIL")} borrowed names {all - bad} of {all}"); return bad == 0 ? 0 : 1;
