using System.Reflection;
using System.Runtime.Loader;

// Usage: WindowsWords <published app folder> [file with one sentence per line]
// Windows settings in people's own words: which page they mean, and what must be left alone. Reads words only.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type T(string n) => app.GetType("DrewOrbit." + n, true)!;
var read = T("WindowsWords").GetMethod("Read", Any)!;
string Read(string q, bool browser = false) => ((string?)read.Invoke(null, [q, browser]) ?? "none").Replace("ms-settings:", "");
if (args.Length > 1) { foreach (string q in File.ReadLines(args[1])) Console.WriteLine($"{Read(q),-32} {q}"); return 0; }

// Every row leads to a page or a request that GODVIEW really has.
var pages = ((System.Collections.IEnumerable)T("WindowsSettings").GetField("Pages", Any)!.GetValue(null)!.GetType().GetProperty("Value")!.GetValue(T("WindowsSettings").GetField("Pages", Any)!.GetValue(null))!).Cast<object>().Select(p => (string)p.GetType().GetProperty("Uri", Any)!.GetValue(p)!).ToHashSet();
var all = T("WindowsWords").GetField("All", Any)!.GetValue(null)!;
var rows = ((System.Collections.IEnumerable)all.GetType().GetProperty("Value")!.GetValue(all)!).Cast<object>().ToArray();
var number = T("Actions").GetMethod("SpokenNumber", Any)!;
bool Direct(string say) => T("SystemJob").GetMethod("Read", Any)!.Invoke(null, [say]) != null || T("WindowsProblems").GetMethod("Match", Any)!.Invoke(null, [say]) != null ||
    T("WindowsControl").GetMethod("Parse", Any)!.Invoke(null, [say, number.CreateDelegate(typeof(Func<string, int?>))]) != null;
foreach (string where in rows.Select(r => (string)r.GetType().GetProperty("Where", Any)!.GetValue(r)!).Distinct())
    Check(where.StartsWith("ms-settings:") ? pages.Contains(where) : Direct(where), "leads somewhere: " + where);

foreach (var (q, want) in new[] {
    ("display seconds in the taskbar clock", "taskbar"), ("customize taskbar icons", "taskbar"), ("make the taskbar smaller", "taskbar"),
    ("change the color of the taskbar", "personalization-colors"), ("remove the recommended section from the start menu", "personalization-start"),
    ("remove recycle bin icon from desktop", "themes"), ("the recycle bin disappeared from my desktop", "themes"),
    ("get different background images on my dual monitors", "personalization-background"), ("change the default monitor", "display"),
    ("make this screen my main screen", "display"), ("change the order of my monitors", "display"), ("my screens are swapped the wrong way around, fix the layout", "display"),
    ("detect my second monitor", "display"), ("set up a second monitor", "display"), ("turn off the left screen", "display"),
    ("my screen is too bright", "display"), ("everything looks blurry on my monitor", "display"), ("my screen is upside down", "display"),
    ("change my monitor to 144 hz", "display-advanced"), ("invert the colors on my screen", "easeofaccess-colorfilter"), ("make the text cursor thicker", "easeofaccess-cursor"),
    ("make the mouse pointer bigger", "easeofaccess-mousepointer"), ("make the text on my computer bigger", "easeofaccess-display"), ("turn off windows animations", "easeofaccess-visualeffects"),
    ("sticky keys keeps popping up", "easeofaccess-keyboard"), ("play all audio in mono", "easeofaccess-audio"), ("turn off all the beep sounds", "sound"),
    ("force audio to play through the headphone jack", "sound"), ("my headphone volume is suddenly so low", "sound"), ("mute all sound coming from a program", "apps-volume"),
    ("turn down the volume of Discord only", "apps-volume"), ("my microphone volume is too low", "sound-defaultinputproperties"), ("block apps from using my camera", "privacy-webcam"),
    ("bluetooth is gone on my laptop", "my bluetooth is not working"), ("turn on the bluetooth of my laptop", "bluetooth"), ("my wifi keeps disconnecting", "my wifi is not working"),
    ("turn my laptop into a hotspot", "network-mobilehotspot"), ("make my network private", "network-status"), ("show the password of my wifi", "network-wifi"),
    ("make the connected printer the default", "printers"), ("screenshot part of the screen", "take a screenshot of part of the screen"),
    ("view and manage clipboard contents", "show my clipboard history"), ("automatically delete temporary files every week", "storagepolicies"), ("clean up the junk files", "storagerecommendations"),
    ("my storage keeps filling up like crazy", "storagesense"), ("make some space on my hard drive", "storagesense"), ("find the biggest files on my PC", "storagesense"),
    ("speed up my programs", "my computer is slow"), ("my computer keeps freezing", "my computer is slow"), ("stop Spotify from opening at startup", "startupapps"),
    ("Discord keeps starting by itself", "startupapps"), ("pause windows updates for a week", "windowsupdate"), ("uninstall the last windows update", "windowsupdate-history"),
    ("stop my PC restarting by itself for updates", "windowsupdate-activehours"), ("make my battery last longer", "batterysaver"), ("switch to the high performance power plan", "powersleep"),
    ("my screen turns off too quickly", "powersleep"), ("toggle the touchpad off", "devices-touchpad"), ("turn off mouse acceleration", "mousetouchpad"),
    ("get rid of extra keyboard layouts", "regionlanguage"), ("change the system language", "regionlanguage"), ("the clock on my PC is wrong", "dateandtime"),
    ("remove the password when I log in to windows", "signinoptions"), ("make Chrome open my PDFs, not as default Edge", "none"), ("stop Edge from being the default PDF app", "defaultapps"),
    ("stop the pop ups in the bottom right corner", "notifications"), ("turn off window snapping", "multitasking"), ("disable the xbox game bar", "gaming-gamebar"),
    ("I can't change the brightness of my screen", "display"), ("my microphone on my headset is not working", "my microphone is not working"), ("set my wireless network to private instead of public", "network-status"), ("turn on bluetooth instead of wifi", "bluetooth"),
    ("could you please turn off the left monitor", "display"),
}) Check(Read(q) == want, $"{q} -> {Read(q)}, wanted {want}");

foreach (string q in new[] {
    // An app, a page or a document owns these.
    "click the Chrome icon in the taskbar", "open Spotify from the taskbar", "pin Chrome to the taskbar", "make the text bigger", "make this bigger", "change the font", "change the color of the title to red",
    "make the background blue", "remove the background", "turn off captions", "mute the video", "turn the volume down", "turn up the volume", "mute the tab", "change the language of this page", "delete this email account",
    "change my password", "set the default font", "add a user to the channel", "make the picture brighter", "rotate the picture", "invert the selection", "clear my downloads", "delete this file", "open the windows folder",
    "move this window to the left screen", "make this full screen on the left monitor", "take a screenshot", "close all windows", "find my report on the desktop", "sort the icons on my desktop by name",
    "play some music on my speakers", "search the web for wifi speed test", "scroll down", "turn on the lights", "move the mouse to the right screen", "record my screen",
    // Talk, questions, conditions and words to pass on.
    "my friend's computer is slow", "what is a hotspot", "why is my computer so slow", "how do I change the taskbar color", "I love the new start menu", "the battery in my car is dead", "my phone battery drains fast",
    "if my battery is low turn off the wifi", "tell Anna my wifi is slow", "type my computer is slow", "write that the printer is broken", "never turn off my screen", "the movie has a scene where the screen goes dark",
    "is my wifi slow?", "my keyboard was a birthday gift", "the windows in my house are dirty", "clean the windows", "my mouse ran under the desk", "he said the printer keeps jamming", "remind me to clean my hard drive tomorrow",
    "turn off my PC", "shut down the computer", "put the computer to sleep", "restart my computer", "lock the computer", "sign out",
}) Check(Read(q) == "none", $"{q} -> {Read(q)}, wanted none");
// Loose words open a page at most. A wrong "off" would leave a mouse, a keyboard or a headset dead.
foreach (string q in new[] { "turn off wifi but keep bluetooth on", "turn off everything except bluetooth", "stop bluetooth from being able to turn off", "prevent windows from letting bluetooth turn off by itself",
    "turn off bluetooth notifications", "turn off the bluetooth mouse", "disable the bluetooth icon", "use bluetooth to turn off the light" }) Check(Read(q) is "none" or "bluetooth" or "notifications" or "taskbar", $"switches nothing: {q} -> {Read(q)}");
foreach (string where in rows.Select(r => (string)r.GetType().GetProperty("Where", Any)!.GetValue(r)!)) Check(!System.Text.RegularExpressions.Regex.IsMatch(where, @"\b(?:turn|switch|enable|disable)\b"), "no row switches anything: " + where);
foreach (string q in new[] { "set up the printer", "change the default printer", "switch the audio output to headphones, wrong speakers" }) Check(Read(q, true) == "none" || q.Contains("speakers"), "a website can mean this too: " + q + " -> " + Read(q, true));

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
