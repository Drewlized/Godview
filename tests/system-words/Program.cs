using System.Reflection;
using System.Runtime.Loader;

// Usage: SystemWords <published app folder>
// What the app understands as a job in Windows itself, and what it must leave alone. Reads words only, changes nothing.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + name); } }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var read = app.GetType("DrewOrbit.SystemJob", true)!.GetMethod("Read", Any)!;
object? Part(object? o, string name) => o?.GetType().GetProperty(name, Any)?.GetValue(o);
string Job(string q)
{
    if (read.Invoke(null, [q]) is not { } j) return "none";
    string what = (string)Part(j, "What")!; int n = (int)Part(j, "Amount")!, s = (int)Part(j, "Second")!;
    return Part(j, "Kind") + ":" + Part(j, "Action") + (what == "" ? "" : ":" + what) + (n == 0 ? "" : ":" + n) + (s == 0 ? "" : "x" + s);
}
foreach (var (q, want) in new[] {
    ("open the start menu", "Panel:start"), ("completely disable the microphone", "Mic:mute"), ("set my computer's resolution to 1366X768", "Mode:size:1366x768"),
    ("connect my headphones", "Panel:bluetooth"),
    ("connect to my AirPods", "Panel:bluetooth"),
    ("disconnect my headphones", "Panel:bluetooth"),
    ("what bluetooth devices are connected", "Bluetooth:list"),
    ("what wifi am I on", "Wifi:read"),
    ("am I connected to the internet", "Wifi:read"),
    ("connect to the wifi called HomeNet", "Wifi:join:homenet"),
    ("disconnect from the wifi", "Wifi:leave"),
    ("show me the wifi networks", "Panel:networks"),
    ("switch the sound to my headphones", "Sound:use:headphones"),
    ("play the sound through the speakers", "Sound:use:speakers"),
    ("change the audio output to the monitor", "Sound:use:monitor"),
    ("use my headphones for sound", "Sound:use:headphones"),
    ("what speakers am I using", "Sound:read"),
    ("switch to the other speakers", "Sound:next"),
    ("which sound devices do I have", "Sound:list"),
    ("use my headset microphone", "Mic:use:headset"),
    ("switch the microphone to the webcam", "Mic:use:webcam"),
    ("which microphone am I using", "Mic:read"),
    ("mute my microphone", "Mic:mute"),
    ("turn my microphone off", "Mic:mute"),
    ("unmute my mic", "Mic:unmute"),
    ("set the microphone volume to 80", "Mic:level:80"),
    ("make my microphone louder", "Mic:change:15"),
    ("turn on night light", "Night:on"),
    ("turn night light off", "Night:off"),
    ("is night light on", "Night:read"),
    ("make the screen warmer", "Night:on"),
    ("turn off the blue light", "Night:on"),
    ("extend my screen", "Displays:extend"),
    ("duplicate my screen", "Displays:duplicate"),
    ("only use the second screen", "Displays:second"),
    ("only use the main screen", "Displays:first"),
    ("show the same thing on both screens", "Displays:duplicate"),
    ("change the resolution to 1920 by 1080", "Mode:size:1920x1080"),
    ("what resolution is my screen", "Mode:read"),
    ("set the refresh rate to 144", "Mode:rate:144"),
    ("how many screens do I have", "Displays:list"),
    ("make Chrome my default browser", "Default:set:Google Chrome|browser"),
    ("what is my default browser", "Default:read:browser"),
    ("open PDFs with Chrome", "Default:set:Google Chrome|pdf"),
    ("set VLC as my default video player", "Default:set:vlc|video"),
    ("turn on do not disturb", "Quiet:on"),
    ("turn off do not disturb", "Quiet:off"),
    ("is do not disturb on", "Quiet:read"),
    ("turn off notifications", "Quiet:on"),
    ("turn on notifications", "Quiet:off"),
    ("silence my notifications", "Quiet:on"),
    ("don't disturb me", "Quiet:on"),
    ("show my notifications", "Panel:notifications"),
    ("snap this window to the left", "Snap:left"),
    ("put this window on the right half", "Snap:right"),
    ("put Chrome on the left and Word on the right", "Pair:named:chrome|word"),
    ("put these windows side by side", "Pair:last"),
    ("snap this to the top left corner", "Snap:top left"),
    ("move this window to the left half of the screen", "Snap:left"),
    ("center this window", "Snap:center"),
    ("make a new desktop", "Desktops:new"),
    ("open a new virtual desktop", "Desktops:new"),
    ("go to the next desktop", "Desktops:next"),
    ("switch to desktop 2", "Desktops:go:2"),
    ("go back to the previous desktop", "Desktops:previous"),
    ("close this desktop", "Desktops:close"),
    ("show all my desktops", "Desktops:view"),
    ("show all my open windows", "Desktops:view"),
    ("move this window to the next desktop", "Desktops:carry"),
    ("which desktop am I on", "Desktops:read"),
    ("show my clipboard history", "Clipboard:show"),
    ("open the clipboard history", "Clipboard:show"),
    ("clear my clipboard history", "Clipboard:clear all"),
    ("clear the clipboard", "Clipboard:clear"),
    ("what is in my clipboard", "Clipboard:read"),
    ("paste the second last thing I copied", "Clipboard:paste:2"),
    ("paste what I copied before that", "Clipboard:paste:2"),
    ("turn on clipboard history", "Clipboard:on"),
    ("take a screenshot of this window", "Shot:window"),
    ("screenshot the left screen", "Shot:screen:on left screen"),
    ("take a screenshot of part of the screen", "Shot:area"),
    ("screenshot this and copy it", "Shot:screen:copy"),
    ("show me my last screenshot", "Shot:last"),
    ("record my screen", "Shot:record"),
    ("turn on dark mode", "Look:dark"),
    ("switch to light mode", "Look:light"),
    ("is dark mode on", "Look:read"),
    ("turn off transparency", "Look:solid"),
    ("hide the taskbar", "Taskbar:hide"),
    ("show hidden files", "Files:show hidden"),
    ("show file extensions", "Files:show endings"),
    ("keep my screen on", "Awake:on"),
    ("put the music on my headphones", "Sound:use:headphones"),
    ("turn off the screen", "Power:screen off"), ("make everything on the screen bigger", "Scale:up"), ("make everything smaller on my computer", "Scale:down"), ("make everything bigger", "Scale:up:bare"),
    ("set the scaling to 150%", "Scale:set:150"), ("what is my display scaling", "Scale:read"), ("clear my notifications", "Panel:clear notifications"), ("open quick settings", "Panel:quick"), ("dismiss all notifications", "Panel:clear notifications"), ("Can you turn on night light please?", "Night:on"),
    ("hey, mute my mic", "Mic:mute"),
    ("switch to dark mode", "Look:dark"),
    ("snap it to the left half", "Snap:left"),
    ("turn off dark mode", "Look:light") })
    Check(Job(q) == want, $"“{q}” is {want}, got {Job(q)}");

// Talk, questions about how, other subjects, two things in one, quotes, negations, and Settings pages.
foreach (string q in new[] { "don't turn on night light", "do not mute my microphone", "never turn off notifications", "what is night light", "is dark mode better for my eyes", "why would I turn on dark mode", "how do I record my screen",
    "how do I turn on do not disturb", "I love the night light in my room", "tell me about night light", "write a poem about dark mode", "explain the phrase \"turn on night light\"", "open night light and dark mode", "open the night light settings",
    "open notification settings", "show me the camera settings and the microphone settings", "put my music on hold for a second", "put the music on repeat", "put the music on shuffle", "play the sound of rain", "put the sound at 50", "turn the sound up",
    "switch to the other tab", "switch to Chrome", "move this to the left", "put the text on the left", "move the picture to the right half", "make it bigger", "center the text", "go to the next page", "switch to the last tab", "go to the previous video",
    "show the desktop", "clean up my desktop", "open the desktop folder", "create a new folder on the desktop", "copy this", "paste it", "paste the link", "clear the page", "clear my notifications from Facebook", "read my email", "read the page",
    "search YouTube for dark mode", "play a video about night light", "turn off the light", "turn off the mic in Zoom", "mute this tab", "mute the video", "connect the dots", "join the meeting", "switch to the network tab", "change the password of the wifi",
    "is the internet bad for kids", "what is the best resolution for a monitor", "what is a good default browser", "open Chrome", "open my photos in Photoshop", "open links", "make Chrome bigger", "use chrome", "set a timer for 60 seconds", "hide this window",
    "show me all my files", "show me the files", "hide the menu", "show the menu", "let me sleep", "put the computer to sleep", "go to sleep", "I want to sleep", "make the text bigger", "make the page bigger", "turn off the TV", "turn off the screen reader", "turn off the screen saver", "keep going", "keep it", "stay here", "open the last picture", "take a picture of my cat", "record a song", "take a break",
    "turn on night light when it gets dark", "if it is late turn on night light", "I turned on dark mode yesterday", "is my microphone good enough for singing", "turn off my alarm", "turn on the light in the kitchen" })
    Check(Job(q) == "none", $"“{q}” is no job in Windows, got {Job(q)}");

// Only what cuts the person off, takes a picture away or can't be taken back asks first.
string? Question(string q) => Part(read.Invoke(null, [q]), "Question") as string;
foreach (string q in new[] { "mute my microphone", "duplicate my screen", "only use the main screen", "clear my clipboard history", "disconnect from the wifi" }) Check(Question(q)?.Contains('?') == true, $"“{q}” asks first");
foreach (string q in new[] { "turn off the screen", "make everything on the screen bigger", "unmute my mic", "turn on night light", "extend my screen", "turn on do not disturb", "snap this window to the left", "make a new desktop", "clear the clipboard", "turn on dark mode", "hide the taskbar", "switch the sound to my headphones" }) Check(Question(q) == null, $"“{q}” is just done");

foreach (string q in new[] { "put this on the right half", "put it in the top right corner", "put this in the middle of the screen", "only show the first", "use only this", "only show the other", "just use the second", "open my pdf in Chrome", "use Arial as the default", "play the audio from the beginning", "move the music to the usb stick", "center this", "center it", "put this in the middle", "put it in the top left corner", "move this to the bottom right corner", "make the colors warmer", "make the 800 by 600", "change to 800 by 600", "open pdf in chrome",
    "use calibri as default", "set arial as the default", "only use this monitor" }) Check(Job(q) == "none", $"“{q}” is about something else, got {Job(q)}");
foreach (string q in new[] { "switch the music to jazz", "play everything from the beginning", "change the audio to spanish", "change the output to a table", "send the audio to Mike", "put the title on the left and the chart on the right", "put chart and table side by side", "snap the grid to the left", "switch to food network" }) Check(Part(read.Invoke(null, [q]), "InList") == null, $"“{q}” is never one of several things");
Check(Question("set my mic to 0") != null, "zero is the same as muted, so it asks first");
var keeps = app.GetType("DrewOrbit.HeardRequest")!.GetMethod("Keeps", BindingFlags.Static | BindingFlags.NonPublic)!;
foreach (var (said, yes) in new[] { ("keep it", true), ("yes, keep it", true), ("yeah keep it like this", true), ("don't keep it", false), ("keep playing", false) }) Check((bool)keeps.Invoke(null, [said])! == yes, $"“{said}” keeps a screen on trial: {yes}");

// Two things in one request: the second one only follows a first one that worked.
var things = app.GetType("DrewOrbit.SeveralThings", true)!; var know = things.GetMethod("Know", Any)!; Func<string, string?> none = _ => null;
var step = know.Invoke(null, [.. new object[] { "turn on night light", none }]);
Check(Part(step, "Kind")?.ToString() == "Control", "a job can be one of several things");
bool Wrong(string said) => (bool)things.GetMethod("Failed", Any)!.Invoke(null, [step, said])!;
foreach (string said in new[] { "Night light is on.", "Night light is on already.", "Do Not Disturb is on. Notifications wait quietly until you turn it off.", "Dark mode is on.", "The sound now comes out of Headphones.", "The microphone is at 80%.", "The screens are extended.",
    "The window is on the left half.", "Chrome is on the left, Word on the right.", "You’re on a new desktop. That makes 2.", "The clipboard is cleared.", "The clipboard history is cleared. Pinned items stay.", "Clipboard history is on. Say “show my clipboard history” to see what you copied.", "Hidden files are shown now.",
    "The taskbar hides by itself now. Move the mouse to that edge to see it.", "Here are your notifications.", "Copied the screenshot. It’s also saved in C:\\Pictures." }) Check(!Wrong(said), "done: " + said);
foreach (string said in new[] { "Night light didn’t change.", "I can’t switch night light directly on this PC, so I opened its page. The switch is at the top.", "I don’t see “headphones” now. There is Speakers.", "Which one do you mean? A and B.", "I asked Windows for it, but I didn’t see it open.",
    "Windows didn’t change the screens.", "I need two open windows for that.", "Click the window you mean first, then ask again.", "This screen doesn’t offer that. It offers 1920 by 1080.", "That window is in full screen. Leave full screen first.",
    "There isn’t another one, only Speakers.", "There isn’t a desktop after this one.", "Windows didn’t change the sound output.", "I can’t do the last press, Windows leaves it to you. I opened Chrome’s page: press “Set default” at the top.", "The clipboard history doesn’t go back that far. It has only 1.", "I can’t find a microphone.", "Everything can’t get bigger on this screen. It’s at 200%.", "The size didn’t change.", "I can’t close the only desktop.", "There isn’t another desktop. Say “make a new desktop”.", "There isn’t a desktop before this one.", "The clipboard history doesn’t hold anything yet.", "Clipboard history isn’t on. Say “turn on clipboard history”. It keeps only what you copy after that." }) Check(Wrong(said), "not done: " + said);

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
