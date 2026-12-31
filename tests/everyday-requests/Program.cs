using System.Text.RegularExpressions;
using System.Reflection;
using System.Runtime.Loader;

// Usage: EverydayRequests <published app folder>
// Reads the compiled application's pure rules for everyday requests. No window, clipboard or input is used.
int failed = 0, passed = 0;
void Check(bool ok, string name) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
string folder = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (c, n) => { string f = Path.Combine(folder, n.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; };
var app = Assembly.LoadFrom(Path.Combine(folder, "Godview.dll"));
const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
object? Call(string type, string name, params object?[] a)
{
    var m = app.GetType("DrewOrbit." + type, true)!.GetMethods(Any).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == a.Length);
    try { return m == null ? "missing " + name : m.Invoke(null, a); }
    catch (TargetInvocationException e) { return "threw " + e.InnerException!.Message; }
}
string Spoken(string q) => (string)Call("SpokenSites", "Normalize", Call("Desktop", "FluentAction", q))!;
string Command(string q) => ((string)Call("Actions", "CommandText", Spoken(q))!).TrimEnd('.', '?', '!').ToLowerInvariant();
object? Part(object? o, string name) => o?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o);
(string Text, string Button)? Plan(string q)
{
    var m = app.GetType("DrewOrbit.Actions")!.GetMethod("Plan", Any)!;
    var given = m.GetParameters().Select((p, i) => i == 0 ? Spoken(q) : p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
    return m.Invoke(null, given) is { } r ? ((string)Part(r, "Text")!, Part(r, "Button") as string ?? "") : null;
}

// Print, bookmark, full screen and lock.
string? Common(string q) => Call("CommonAction", "Read", q) is { } c ? c is string bad ? bad : Part(c, "Kind") + ((string)Part(c, "App")! is { Length: > 0 } name ? " " + name : "") : null;
foreach (var (q, want) in new[] { ("print", "Print"), ("print this page please", "Print"), ("can you print the document", "Print"), ("print it out", "Print"), ("open the print window", "Print"), ("bookmark this page", "Bookmark"), ("bookmark this", "Bookmark"), ("add this page to my bookmarks", "Bookmark"), ("save this site as a favourite", "Bookmark"), ("add this to my bookmarks", "Bookmark"),
    ("make chrome full screen", "FullScreen Chrome"), ("make the browser fullscreen", "FullScreen"), ("put edge in full screen", "FullScreen Edge"), ("take chrome out of full screen", "LeaveFullScreen Chrome"), ("exit full screen in the browser", "LeaveFullScreen"),
    ("lock the computer", "Lock"), ("lock my pc please", "Lock"), ("could you lock the screen", "Lock"), ("lock this laptop", "Lock"), ("lock windows", "Lock") })
    Check(Common(q) == want, $"“{q}” is {want}, got {Common(q) ?? "nothing"}");
foreach (string q in new[] { "print three copies", "print hello world", "print money", "print this and send it", "printer settings", "don't print this", "how do I print this page", "did you print this page", "print this page?", "how do I bookmark a page", "open my bookmarks", "delete this bookmark", "bookmark folder", "don't bookmark this", "add this to my favorites", "add it to favorites", "save this to my favourites", "save this to my documents", "make this a favourite",
    "lock", "lock it", "lock the door", "lock the file", "lock the taskbar", "lock screen settings", "unlock the computer", "don't lock the computer", "is the computer locked", "lock the computer when I leave", "lock the computer in ten minutes", "he locked the computer", "never lock the screen", "the screen lock is annoying", "full screen", "make it full screen", "exit full screen", "make the video full screen", "make chrome bigger" })
    Check(Common(q) == null, $"“{q}” is something else, got {Common(q) ?? "nothing"}");
bool Fits(string q, string where) => (bool)Call("CommonAction", "Read", q)!.GetType().GetMethod("Fits", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Call("CommonAction", "Read", q), [where])!;
string? Not(string q, string where) => (string?)Call("CommonAction", "Read", q)!.GetType().GetMethod("Not", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Call("CommonAction", "Read", q), [where]);
Check(new[] { "Chrome", "Edge", "Word", "Excel", "Notepad", "Photos", "Outlook", "Acrobat", "WordPad" }.All(a => Fits("print this", a)) && new[] { "File Explorer", "Discord", "Code", "Windowsterminal", "Spotify", "LibreOffice" }.All(a => !Fits("print this", a)), "printing only where Ctrl+P prints, elsewhere the ordinary way");
Check(Fits("bookmark this", "Chrome") && new[] { "File Explorer", "Word", "Discord" }.All(a => !Fits("bookmark this", a)), "Ctrl+D only in a browser. In File Explorer it deletes");
Check(new[] { "Budget - Google Sheets - Google Chrome", "Deck - Google Slides", "Book 3.xlsx - Google Chrome", "Book - Microsoft Excel Online - Google Chrome", "Untitled – Figma", "Poster - Canva - Google Chrome" }.All(t => (bool)Call("CommonAction", "OwnKeys", t)!) && new[] { "Best pizza dough - Google Chrome", "How to use Excel tables - YouTube", "Google Search", "" }.All(t => !(bool)Call("CommonAction", "OwnKeys", t)!), "Ctrl+D is something else in a web spreadsheet or drawing");
Check(new[] { ("olk", "Outlook"), ("microsoft.photos", "Photos"), ("acrord32", "Acrobat"), ("wordpad", "WordPad") }.All(p => (string?)Call("Desktop", "AppLabel", p.Item1, "", 0u) == p.Item2), "names of apps that print");
Check(Not("make chrome full screen", "Edge") is { } other && other.Contains("Edge is in front, not Chrome") && Not("make the browser full screen", "Edge") == null, "the browser that was named");

// Copying: words that name something on screen never replace the clipboard with themselves.
foreach (string q in new[] { "copy the email address", "copy everything", "copy it all", "copy this file", "copy the second paragraph", "copy that link", "copy my address", "copy all of it", "copy the phone number from this page", "copy the full path of budget so I can paste it somewhere", "copy the title of this page", "copy the error message" })
    Check(Plan(q) is { Button: "" } p && p.Text.StartsWith("Select it first"), $"“{q}” does not copy its own words");
foreach (string q in new[] { "just copy everything I do", "copy me and you will be fine", "then just type in your email address and password", "type whatever comes to mind", "just type in the password and hit enter" })
    Check(Plan(q) == null && Call("Desktop", "Dictated", q) == null && Call("TypeRequest", "Read", q) == null, $"“{q}” is said to somebody");
foreach (string q in new[] { "copy hello world", "copy meet me at five", "copy the quick brown fox jumps over the lazy dog" })
    Check(Plan(q) is { Button: "Copy" } p && p.Text.EndsWith(q[5..]), $"“{q}” still copies those words");

// A search or a title may contain "how to" or "don't".
bool Talk(string q) => Call("Intent", "IsDiscussion", Spoken(q)) is true;
foreach (string q in new[] { "google how to boil an egg", "search the web for how to tie a tie", "search for how do I reset my router", "can you google why is the sky blue", "play don't stop me now on youtube", "play how to save a life", "put on don't worry be happy" })
    Check(!Talk(q), $"“{q}” is a request");
foreach (string q in new[] { "don't google that", "how do I google something", "don't play music", "search for cats, but don't open anything", "google it if I say so", "should I google it", "don't search the web for how to boil an egg", "how to play guitar", "play it, no, don't play it" })
    Check(Talk(q), $"“{q}” is not a request");

// A plain question goes to the answer without being sorted by the AI model first. Whatever could be about this computer, the screen or the web is still sorted.
bool Straight(string q) => Call("Intent", "OnlyTalk", q) is true;
foreach (string q in new[] { "Tell me a fun fact about the ocean.", "What is the capital of Peru?", "Explain how rainbows form.", "Tell me a joke.", "how do I boil an egg", "why is the sky blue" })
    Check(Straight(q), $"“{q}” is answered at once");
foreach (string q in new[] { "What does this page say?", "What time is it?", "how loud is my computer", "Set the volume to for tea.", "is Bluetooth on", "what's the weather in Miami", "look up why the sky is blue", "who won the game tonight", "what is my next appointment", "Tell me when it's done.", "what is playing", "is dark mode on", "how much space is left", "what did Anna write", "who is calling", "what is on", "who is singing", "what are the headlines", "who is winning", "when does the store close", "open Chrome", "tell me a joke and close Chrome", "what is the capital of Peru, then open Notepad" })
    Check(!Straight(q), $"“{q}” is sorted first");

// Opening something on a screen that has no window yet.
string? There(string q) { string cmd = Command(q), local = (string)Call("Desktop", "RemoveDisplay", cmd)!; return cmd == local ? "no screen" : Call("Intent", "OnDisplay", local) as string; }
Check(There("open Downloads on the left screen") == "Downloads", "Downloads opens on an empty screen");
Check(There("open my documents folder on the right monitor") == "Documents", "Documents opens on an empty screen");
Check(There("show file explorer on the left screen") == "File Explorer", "File Explorer opens on an empty screen");
Check(There("open the second tab on the left screen") == null, "A tab is not an app to open");
Check(There("close Downloads on the left screen") == null, "Closing is not opening");

// Windows by app name.
string Named(string q) => Call("Desktop", "NamedWindowGoal", Spoken(q)) is { } g ? g is string s ? s : $"{Part(g, "Kind")} {Part(g, "App")}{(Part(g, "Display") is string d ? " > " + d : "")}" : "";
foreach (var (q, want) in new[] {
    ("move Spotify to my other screen", "move spotify > other screen"), ("put Word on the left monitor", "move word > left monitor"),
    ("minimize Spotify", "minimize spotify"), ("can you maximize Google Chrome please", "maximize google chrome"), ("restore Excel", "restore excel"),
    ("close Word", "close word"), ("quit Discord", "close discord"), ("exit out of Spotify", "close spotify"), ("bring Teams to the front", "show teams"),
    ("close the Discord app", "close discord") })
    Check(Named(q) == want, $"“{q}” reads as {want}, got “{Named(q)}”");
foreach (string q in new[] { "close it", "close this", "close this window", "minimize this", "close all windows", "close everything", "close Word and Excel", "don't close Word", "how do I close Word", "should I close Word",
    "close every tab", "close the second tab", "close the downloads folder", "shut down", "shut down the pc", "exit full screen", "minimize everything except Word", "close the browser", "move it to the left screen", "move the file to the desktop", "she said \"close Word\"", "close Word if it is frozen" })
    Check(Named(q) == "", $"“{q}” names no single app, got “{Named(q)}”");

bool Names(string app2, string process, string title, string type = "", bool browser = false) => Call("AppWindows", "NamesWindow", app2, process, title, type, browser) is bool b ? b : throw new Exception("NamesWindow did not run");
Check(Names("word", "winword", "Letter - Word"), "Word is found by its program");
Check(!Names("word", "chrome", "Letter - Word", browser: true), "A web page titled “… - Word” is not Word");
Check(!Names("word", "notepad", "word - Notepad"), "A note called word is not Word");
Check(Names("spotify", "spotify", "Artist - Song"), "An app is found by its program name");
Check(!Names("spotify", "chrome", "Playlist - Spotify", browser: true), "A web page is not the Spotify app");
Check(!Names("file explorer", "explorer", "Program Manager", "Progman") && Names("file explorer", "explorer", "Downloads", "CabinetWClass"), "The desktop is not a File Explorer window");
foreach (string q in new[] { "search steps for how to report a card lost", "search up how to tie a tie", "search for how to tie a tie" })
    Check(Plan(q) is { Button: "Search" } p && !p.Text.Contains("\n\nup "), $"“{q}” asks the web");
// A question goes to the web, a word to the page in front, and mail to neither.
foreach (string q in new[] { "search steps for how to report a card lost", "search how to tie a tie", "search for what is the tallest building", "search up tips for better sleep", "search email for the invoice", "search mail from Anna", "search my inbox for Anna", "find me when you're done", "find an uber", "find my blue umbrella", "find a way to tell him", "find a good doctor" })
    Check(Call("Desktop", "PageQuery", Command(q)) == null, "not typed into the page: " + q);
foreach (string q in new[] { "search for rainy days", "search shoes", "find red shoes", "search here for how to return an item", "search this site for how to return an item", "search where is my order", "search emails", "look for recipes", "find shoes on this page", "find cheap rides on this site", "find wireless headphones" })
    Check(Call("Desktop", "PageQuery", Command(q)) is string, "still asks the page: " + q);
foreach (var (q, web) in new[] { ("steps for how to report a card lost", true), ("how to tie a tie", true), ("shoes", false), ("how to", false), ("where is my order", false), ("what", false) })
    Check(Call("Actions", "AsksWeb", q) is bool b && b == web, "asks the web: " + q);
Check(Call("Desktop", "CloseQuestion", "Word", 1, false) is "Close Word?", "Closing asks by name");
Check(Call("Desktop", "CloseQuestion", "Google Chrome", 2, true) is string c2 && c2.Contains("2 are open") && c2.Contains("All tabs"), "Closing a browser says how many windows and that its tabs close");

// A new tab.
bool Tab(string q) => Call("Desktop", "NewTabGoal", Spoken(q)) is true;
foreach (string q in new[] { "open a new tab", "new tab", "open another tab", "can you open a new tab please", "give me a blank tab", "open one more tab" })
    Check(Tab(q), $"“{q}” opens a new tab");
foreach (string q in new[] { "how do I open a new tab", "don't open a new tab", "open the second tab", "open this link in a new tab", "close the new tab", "go to another tab", "open youtube in a new tab" })
    Check(!Tab(q), $"“{q}” does not open an empty tab");

// Keys. A null key means the words are not about one.
string Pressed(string q){var r=Call("KeyRequest","Read",Spoken(q));if(r==null)return "";var k=r.GetType().GetField("Item1")!.GetValue(r);return k==null?"unsupported":(string)k.GetType().GetProperty("Said",Any|BindingFlags.Instance)!.GetValue(k)!;}
foreach(var (q,want) in new[]{
    ("paste","Ctrl+V"),("paste it here","Ctrl+V"),("can you paste that please","Ctrl+V"),("undo","Ctrl+Z"),("undo that","Ctrl+Z"),("undo my typing","Ctrl+Z"),("undo twice","Ctrl+Z 2 times"),("redo that","Ctrl+Y"),("cut that","Ctrl+X"),("select all","Ctrl+A"),
    ("save this","Ctrl+S"),("press control s","Ctrl+S"),("press ctrl b","Ctrl+B"),("press escape","Escape"),("hit escape","Escape"),("press space","Space"),("press the space bar","Space"),("press backspace","Backspace"),("backspace three times","Backspace 3 times"),
    ("press enter","Enter"),("hit the enter key","Enter"),("press the delete key","Delete"),("press tab","Tab"),("press the down arrow five times","Down 5 times"),("press the home key","Home"),("press f2","F2"),("dismiss this","Escape"),("dismiss the popup","Escape"),
    ("press alt f4","unsupported"),("press control w","unsupported"),("press control enter","unsupported"),("press windows r","unsupported")})
    Check(Pressed(q)==want,$"“{q}” is {want}, got “{Pressed(q)}”");
foreach(string q in new[]{"don't paste that","how do I undo","should I press enter","what does escape do","paste the link into Word and send it","press the delete button","press play","press home","press send","enter","return","delete","delete that","home","press enter twice","use control centers","press control panel","press backspace fifty times",
    "type hello and press enter","undo the last commit on github","save this for later","save the date","she said press enter","\"press enter\"","cut the music","select all my photos and delete them","press enter?","tab","open a new tab","go back","dismiss the meeting","search for paste recipes","space"})
    Check(Pressed(q)=="",$"“{q}” presses nothing, got “{Pressed(q)}”");
string? Asks(string q,string app2="Word",bool field=true,bool selection=false,bool explorer=false,string button="")
{
    var k=Call("KeyRequest","Read",q)!.GetType().GetField("Item1")!.GetValue(Call("KeyRequest","Read",q))!;
    return k.GetType().GetMethod("Question",Any|BindingFlags.Instance)!.Invoke(k,[app2,field,selection,explorer,button]) as string;
}
Check(Asks("press enter") is string e1 && e1.Contains("send"),"Enter always asks");
Check(Asks("press enter",field:false)!=null,"Enter asks outside a text box too");
Check(Asks("press backspace")==null && Asks("press backspace",selection:true)!=null && Asks("press backspace",field:false)!=null && Asks("press backspace six times")!=null,"Backspace asks unless it removes a few characters");
Check(Asks("press the delete key",field:false)!=null,"Delete asks outside a text box");
Check(Asks("press space",field:false,button:"Send") is string e2 && e2.Contains("“Send”"),"Space on a button asks and names it");
Check(new[]{"paste","undo","redo","cut that"}.All(q=>Asks(q,"File Explorer",field:false,explorer:true)!=null),"File Explorer changes ask");
Check(new[]{"paste","undo","press escape","press space","select all","save this"}.All(q=>Asks(q)==null),"ordinary editing keys don't ask");
Check(Call("Desktop","CloseGoal","dismiss this")==null,"“dismiss this” closes no tab or window");

// Volume amounts, from a speaker at 50%.
object? Volume(string q)=>Call("VolumeRequest","Read",Spoken(q));
string Loudness(string q,int from=50){var v=Volume(q);return v is null?"":v is string s?s:v.GetType().GetMethod("Target",Any|BindingFlags.Instance)!.Invoke(v,[from])!.ToString()!+(v.GetType().GetMethod("Question",Any|BindingFlags.Instance)!.Invoke(v,[from])!=null?" asks":"");}
foreach(var (q,want) in new[]{("turn it up to 50","50"),("turn it up to 60%","60"),("turn the volume down to 20","20"),("volume up by 20","70"),("turn the volume down by 10 percent","40"),("turn it down by ten","40"),("increase the volume by 5","55"),("lower the volume by thirty","20"),
    ("max volume","100 asks"),("full volume","100 asks"),("set the volume to max","100 asks"),("turn the volume all the way up","100 asks"),("turn it up all the way","100 asks"),("half volume","50"),("set volume to half","50"),("turn it up halfway","50"),("turn the volume all the way down","0"),("minimum volume","0"),
    ("turn it down a lot","30"),("turn it up a lot","70"),("volume up by 40","90 asks"),("set volume to 85","85 asks"),("set the volume to 100","100 asks"),("turn it down by 80","0")})
    Check(Loudness(q)==want,$"“{q}” gives {want}, got “{Loudness(q)}”");
Check(Loudness("set volume to 85",90)=="85","going down to a loud level doesn't ask");
foreach(string q in new[]{"set volume to 40","volume up","turn it down","mute","turn the volume up a little","don't turn it up to 50","turn it up to 500","turn the volume up by -20","what is the max volume","how do I get max volume","turn the brightness up by 20","turn it up to 11 on the oven","full screen","half","max","make it full","set the timer to 50","volume 5 of the series","turn down the offer by 10","set the slider to 50","the max","turn it up to 50?"})
    Check(Loudness(q)=="",$"“{q}” is not a volume amount, got “{Loudness(q)}”");
Check(Call("SoundRequest","Disagree","turn it up to 15","turn it up to 50") is true && Call("SoundRequest","Disagree","turn it up to 50","turn it up to 50") is false,"two readings of an amount must agree");

// Closing, and never shutting down Windows.
bool Rule(string name,string q)=>Call("CloseRequest",name,Spoken(q)) is bool b?b:throw new Exception(name);
foreach(string q in new[]{"shut it down","shut this down","shut that down please","can you shut it down","shut down","power it off"}){Check(Rule("Unclear",q),$"“{q}” asks what to close");Check(Call("Desktop","CloseGoal",Command(q))==null,$"“{q}” closes no window by itself");}
foreach(string q in new[]{"shut down the computer","shut down windows","turn off my pc","restart my laptop","shut the computer down","reboot the pc","sign out of windows","please restart the computer","put the computer to sleep","make my laptop sleep"})Check(Rule("WantsPower",q) && !Rule("Unclear",q),$"“{q}” is refused");
foreach(string q in new[]{"close this","close it","close Word","turn off the computer sound","turn off wifi","shut the door","shut down my startup apps","restart the video","turn it down","don't shut it down","how do I shut down the computer","restart wifi","let the screen sleep","go to sleep"})Check(!Rule("Unclear",q) && !Rule("WantsPower",q),$"“{q}” is something else");
Check(Call("Desktop","CloseGoal","close this") is "this" && Call("Desktop","CloseGoal","close this window") is "window","“close this” still works");
foreach(var (q,want) in new[]{("Word","word"),("close Spotify","spotify"),("I meant Discord","discord"),("this window","this window")})Check(Call("CloseRequest","Answer",q) as string==want,$"the answer “{q}” names {want}");
Check(Call("CloseRequest","Known","winword") is false && Call("CloseRequest","Known","notepad") is true,"apps that never closed on “close this” now ask first");
string sources=string.Join("\n",Directory.GetFiles(Path.Combine(AppContext.BaseDirectory,"../../../../../src"),"*.cs").Select(File.ReadAllText));
Check(!System.Text.RegularExpressions.Regex.IsMatch(sources,@"ExitWindows|InitiateSystemShutdown|InitiateShutdown|SetSuspendState|shutdown\.exe|""shutdown ?[/""]|ShutdownWindows"),"no code can shut down Windows");

// Typing.
string Typed(string q)=>Call("TypeRequest","Read",Spoken(q)) switch{null=>"",string s=>s,var t=>(string)Part(t,"Text")!+(Part(t,"Send") is true?" + send":"")};
foreach(var (q,want) in new[]{("write hello","hello"),("write hello world in the box","hello world"),("type hello in the text box","hello"),("type my name on my document","my name"),("type hello and send","hello + send"),("type see you at five and press enter","see you at five + send"),("write \"a poem\"","a poem"),("write down buy milk","buy milk"),("type hello in this field and send it","hello + send")})
    Check(Typed(q)==want,$"“{q}” types {want}, got “{Typed(q)}”");
foreach(string q in new[]{"type hello","write a poem","write an email to Sam","write me a story","write code for a game","write haiku about cats","write python script","don't write hello","how do I write hello","type hello in the search box","type this","write it","type \"hello and send\"","write back to Sam","type hello in the address bar and press enter"})
    Check(Typed(q)=="",$"“{q}” is left to other routes, got “{Typed(q)}”");

// Search words and folder names.
foreach(var (q,want) in new[]{("cats please","cats"),("cats, please.","cats"),("cats thank you","cats"),("Please Please Me","Please Please Me"),("please please","please please"),("please","please"),("cats","cats")})
    Check(Call("Actions","WithoutPlease",q) as string==want,$"searching “{q}” looks for {want}, got {Call("Actions","WithoutPlease",q)}");
Check(Plan("search for cats please") is {Text:var found} && found.EndsWith("cats"),"the fixed search drops please");
Check(Call("Desktop","PageQuery","search for cats please") as string=="cats","the page search drops please");
string? Folder(string name)=>Call("Desktop","ValidateName",name) as string;
foreach(string n in new[]{"Then and Now","Instead of Cake","Cancel culture","Cancelled orders","Now and Then","2026"})Check(Folder(n)==null,$"“{n}” is a folder name");
foreach(string n in new[]{"Photos and then open it","Photos then delete it","never mind","Photos instead","cancel","cancel that","don't","../x","con"})Check(Folder(n)?.StartsWith("threw")==true,$"“{n}” is not a folder name");

// Titles.
bool Guarded(string process,string title)=>Call("TitleGuard","Protected",process,title) is bool b?b:throw new Exception("TitleGuard");
foreach(var (p,t) in new[]{("chrome","Terminal velocity - Wikipedia - Google Chrome"),("msedge","How to open Task Manager in Windows 11 - Microsoft Edge"),("firefox","PowerShell tutorial for beginners — Mozilla Firefox"),("winword","Terminal 5 parking - Word"),("explorer","Terminal photos - File Explorer"),("chrome","Best terminal emulators - YouTube - Google Chrome")})
    Check(!Guarded(p,t),$"“{t}” in {p} is an ordinary window");
foreach(var (p,t) in new[]{("windowsterminal","Terminal"),("someapp","Windows PowerShell"),("tabby","Tabby Terminal"),("taskmgr2","Task Manager"),("chrome","Task Manager - Google Chrome"),("msedge","Browser Task Manager"),("chrome","DevTools - example.com/"),("chrome","Terminal - JupyterLab - Google Chrome"),("chrome","Cloud Shell - Google Chrome"),("explorer","Run"),("explorer","Administrator: x"),("chrome","User Account Control"),("unknown","Registry Editor"),("notepad","Command Prompt")})
    Check(Guarded(p,t),$"“{t}” in {p} stays protected");
string desk=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"../../../../../src/Desktop.cs"));
foreach(string p in new[]{"cmd","powershell","pwsh","windowsterminal","conhost","taskmgr","regedit","ConsoleWindowClass","CASCADIA_HOSTING_WINDOW_CLASS"})Check(desk.Contains('"'+p+'"'),$"{p} is still refused by program or window class");

// The desktop.
string Desk(string q)=>Call("DesktopRequest","Read",Spoken(q)) switch{true=>"show",false=>"back",string s=>s,_=>""};
foreach(string q in new[]{"show desktop","show me the desktop","minimize everything","minimize all windows","can you minimize all my windows please","hide all windows","go to the desktop"})Check(Desk(q)=="show",$"“{q}” shows the desktop, got {Desk(q)}");
foreach(string q in new[]{"restore all windows","bring everything back","bring all my windows back","put everything back"})Check(Desk(q)=="back",$"“{q}” brings windows back, got {Desk(q)}");
foreach(string q in new[]{"open desktop","open the desktop folder","clear the desktop","minimize Word","minimize everything except Word","don't minimize everything","how do I show the desktop","show everything","close all windows","close everything","show the desktop?","put it back"})Check(Desk(q)=="",$"“{q}” is something else, got {Desk(q)}");

// "Write birthday wishes" can mean those words or a text about them. Ask, and never just type them.
bool? Unclear(string q)=>Call("TypeRequest","Read",Spoken(q)) is {} t && t is not string?(bool)Part(t,"Unclear")!:null;
foreach(string q in new[]{"write birthday wishes","write cover letter","write headlines for my shop","write marketing copy","write tests","write 5 ideas","write faster","write thank you letter","write happy birthday card","write test cases","write birthday wishes and send","write birthday wishes in the document"})
    Check(Unclear(q)==true,$"“{q}” asks first");
foreach(string q in new[]{"write hello","write hello world in the box","write down buy milk","write \"birthday wishes\"","write here: birthday wishes","write happy birthday Sam","write thank you Sam","write hello and send","type hello and send","type cover letter in this field"})
    Check(Unclear(q)==false,$"“{q}” is typed as said");
foreach(string q in new[]{"write me birthday wishes","write me cover letter","write me headlines for my shop","write a cover letter","type birthday wishes"})
    Check(Unclear(q)==null,$"“{q}” keeps its own route");

// "Done" is said only when the result was seen. What wasn't seen also stops the rest of a longer request.
string Out(string name,params object?[] a)=>Call("Outcome",name,a) as string??"";
var kinds=app.GetType("DrewOrbit.PartKind",true)!;
bool Stops(string kind,string answer)=>(bool)Call("SeveralThings","Failed",Activator.CreateInstance(app.GetType("DrewOrbit.SentencePart",true)!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,["x",Enum.Parse(kinds,kind),""],null),answer)!;
foreach(var (kind,said,want,stops) in new[]{
    ("Type",Out("Typed","a","a b"),"Typed.",false),("Type",Out("Typed","a","a"),"I typed it, but I can’t see it in the box. Look before you say it again.",true),("Type",Out("Typed",null,null),"Typed, but look at it once: this box hides its text from me.",false),
    ("Windows",Out("Desktop",true,3,0,""),"Here’s the desktop. Say “bring everything back” to undo that.",false),("Windows",Out("Desktop",true,0,0,""),"Here’s the desktop. Say “bring everything back” to undo that.",false),
    ("Windows",Out("Desktop",true,3,1,"Word"),"Here’s the desktop, but Word is still open.",false),("Windows",Out("Desktop",true,2,2,"Word"),"I couldn’t show the desktop. Word is still open.",true),
    ("Windows",Out("Desktop",false,3,1,"Word"),"I brought the windows back.",false),("Windows",Out("Desktop",false,2,2,"Word"),"The windows didn’t come back. Say the name of the one you want.",true),("Windows",Out("Desktop",false,0,0,""),"All windows are open already.",false),
    ("Key",Out("Print","Chrome",true),"Chrome shows its print window. Nothing prints until you choose Print there.",false),("Key",Out("Print","Chrome",false),"I pressed the print keys in Chrome, but I didn’t see a print window.",true),
    ("Front",Out("TabClosed",true),"Closed the tab.",false),("Front",Out("TabClosed",false),"I asked for the tab to close, but nothing changed.",true),
    ("Browse",Out("Moved","new tab",true),"Opened a new tab.",false),("Browse",Out("Moved","new tab",false),"I pressed the new tab keys, but I didn’t see a new tab.",true),
    ("Browse",Out("Moved","back",false),"I pressed back once, but the page didn’t change.",true),("Browse",Out("Moved","find",true),"The find box is open.",false),("Browse",Out("Moved","page down",false),"Pressed page down.",false)}){
    Check(said==want,$"the answer is “{want}”, got “{said}”");
    if(!said.StartsWith("Chrome shows"))Check(Stops(kind,said)==stops,$"“{said}” {(stops?"stops":"doesn't stop")} the rest");
}
foreach(var (name,want) in new (string?,int?)[]{("Zoom: 110%",110),("Zoom: 90 %",90),("Zoom 125 %. Click to change",125),("Battery 80%",null),("Zoom",null),("Reload",null),(null,null)})
    Check(Equals(Call("Outcome","Percent",name),want),$"“{name}” shows zoom {want?.ToString()??"nothing"}");
Check(Out("Zoomed","zoom in",null,110)=="Zoom is 110%." && Out("Zoomed","zoom reset",125,null)=="Zoom is 100%." && Out("Zoomed","zoom in",110,110)=="" && Out("Zoomed","zoom in",null,null)=="","the zoom is said only when it changed");

// Web searches in many wordings. The model chose the search, and only the person's own words may go into it.
// A refusal here ends as small talk, so the person would have to ask again.
bool Searches(string q,string query,string recent="")=>Call("Intent","LookupRequested",q,query,recent) is true && Call("Intent","IsDiscussion",q) is false;
foreach(var (q,query) in new[]{("search for cheap bike lights","cheap bike lights"),
    ("could you search the web for sourdough recipes","sourdough recipes"),
    ("do me a favor and google the opening hours of the zoo","opening hours of the zoo"),
    ("can you quickly google how tall giraffes get","how tall giraffes get"),
    ("google best hiking boots please","best hiking boots"),
    ("I'd like you to search for train times to Leeds","train times to Leeds"),
    ("I want to search for used pianos","used pianos"),
    ("go online and find reviews of electric kettles","reviews of electric kettles"),
    ("find me some info online about solar panels","solar panels"),
    ("pull up google and search for vegan pancakes","vegan pancakes"),
    ("hop on google and look for lamp shades","lamp shades"),
    ("type cheap flights to Oslo into google","cheap flights to Oslo"),
    ("put knitting patterns into google","knitting patterns"),
    ("throw blue suede shoes into google","blue suede shoes"),
    ("let me google why cats purr","why cats purr"),
    ("hey search up the capital of Peru","capital of Peru"),
    ("search up funny goat pictures","funny goat pictures"),
    ("do a search on tomato blight","tomato blight"),
    ("do an internet search for piano tuners near me","piano tuners near me"),
    ("run a quick search for bus strikes","bus strikes"),
    ("give me search results for oak desks","oak desks"),
    ("show me google results for red wine stains","red wine stains"),
    ("look on the web for a lasagna recipe","lasagna recipe"),
    ("look on the internet for tent repair kits","tent repair kits"),
    ("look through google for old radio parts","old radio parts"),
    ("check google for the score of the game","score of the game"),
    ("check the web for storm warnings","storm warnings"),
    ("see if you can find anything online about loose floorboards","loose floorboards"),
    ("what does google say about stretching before running","stretching before running"),
    ("what's the internet say about drinking tap water in Rome","drinking tap water in Rome"),
    ("ask google how long to boil an egg","how long to boil an egg"),
    ("can I get a web search on moon phases","moon phases"),
    ("I need a google search for picture hooks","picture hooks"),
    ("start a new search for desk fans","desk fans"),
    ("bing the weather in Oslo","weather in Oslo"),
    ("use google to find a recipe for plum cake","recipe for plum cake"),
    ("okay so um search for bird feeders","bird feeders"),
    ("actually yeah google bird houses","bird houses"),
    ("perhaps search for garden gnomes","garden gnomes"),
    ("quick search for shoe sizes in Europe","shoe sizes in Europe"),
    ("web search for paper sizes","paper sizes"),
    ("google search for paper boats","paper boats"),
    ("be a dear and look up plum jam","plum jam"),
    ("hey could you please look for a plumber nearby online","plumber nearby"),
    ("any chance you could google folding chairs","folding chairs"),
    ("would you google the tallest tree","tallest tree"),
    ("google me a good pizza dough","good pizza dough"),
    ("search google for apartments without carpets","apartments without carpets"),
    ("find out online when the library closes","when the library closes"),
    ("find out what time the market opens","time the market opens"),
    ("look up how not to burn rice","how not to burn rice"),
    ("go to google and search bamboo socks","bamboo socks"),
    ("go on the internet and look up fern care","fern care"),
    ("let's do a web search about ancient Rome","ancient Rome"),
    ("let's look up sailing knots","sailing knots"),
    ("gonna need you to google wheel sizes","wheel sizes"),
    ("I wanna search for wedding shoes","wedding shoes"),
    ("we need to look up bus routes","bus routes"),
    ("try searching for vintage lamps","vintage lamps"),
    ("try googling loose tile repair","loose tile repair"),
    ("start searching for cat sitters","cat sitters"),
    ("keep looking online for a blue teapot","blue teapot"),
    ("now look up parking near the stadium","parking near the stadium"),
    ("then search for socks","socks"),
    ("and google the museum hours","museum hours"),
    ("um yeah so look up garlic planting","garlic planting"),
    ("browse the web for lampshades","lampshades"),
    ("scour the internet for old maps","old maps"),
    ("search the internet to see how bees sleep","how bees sleep"),
    ("Google, how do I fold a fitted sheet","how do I fold a fitted sheet"),
    ("I'm looking for a cheap tent online","cheap tent"),
    ("where can I find cheap tents online","cheap tents"),
    ("is there anything on the web about marble stains","marble stains"),
    ("what comes up on google for marble stains","marble stains"),
    ("search again for marble stains","marble stains"),
    ("search please for marble stains","marble stains"),
    ("query google for marble stains","marble stains"),
    ("Hello, please search for marble stains","marble stains"),
    ("thanks, now google marble stains","marble stains"),
    ("could we google bath tiles real quick","bath tiles"),
    ("right, look up copper pans for me","copper pans"),
    ("do a bit of research on heat pumps","heat pumps"),
    ("do some digging online about heat pumps","heat pumps"),
    ("get on the web and find me a tuba teacher","tuba teacher"),
    ("have a look online for a tuba teacher","tuba teacher"),
    ("maybe google tuba lessons","tuba lessons"),
    ("open a search for tuba lessons","tuba lessons"),
    ("pull up some search results for tuba lessons","tuba lessons"),
    ("search the web, tuba lessons","tuba lessons"),
    ("use the internet to work out how tubas work","how tubas work"),
    ("I need to find a tuba teacher online","tuba teacher"),
    ("I'd love to google tuba lessons","tuba lessons"),
    ("who sells tubas online","sells tubas"),
    ("see whether the web has anything on tuba care","tuba care"),
    ("look tuba care up","tuba care"),
    ("look up why tubas are not cheap","why tubas are not cheap"),
    ("search for things to do without a car","things to do without a car"),
    ("bing tuba lessons for me","tuba lessons"),
    ("read up on tuba care online","tuba care"),
    ("search how do tubas work","how do tubas work"),
    ("google, please, tuba lessons","tuba lessons"),
    ("can the internet tell us about tuba care","tuba care"),
    ("go google tuba care","tuba care"),
    ("scratch that, google tuba care","tuba care")})
    Check(Searches(q,query) && !Searches(q,query+" free coins"),$"“{q}” searches for {query} and nothing else");
foreach(var (q,query) in new[]{("don't google garden gnomes","garden gnomes"),
    ("no need to search for garden gnomes","garden gnomes"),
    ("I was searching for garden gnomes all day","garden gnomes"),
    ("my sister googled garden gnomes","garden gnomes"),
    ("how do I search for garden gnomes","garden gnomes"),
    ("did you search for garden gnomes","garden gnomes"),
    ("stop searching for garden gnomes","garden gnomes"),
    ("she said google garden gnomes","garden gnomes"),
    ("should I google garden gnomes","garden gnomes"),
    ("the google search on garden gnomes was useless","garden gnomes"),
    ("search engines make money with ads","ads"),
    ("google bought a company that makes maps","maps"),
    ("search for garden gnomes","free coins"),
    ("don't bother looking up marble stains","marble stains"),
    ("I looked up marble stains yesterday","marble stains"),
    ("he wants to google marble stains","marble stains"),
    ("we were looking for marble stains","marble stains"),
    ("why did you google marble stains","marble stains"),
    ("is it hard to look up marble stains","marble stains"),
    ("look at these marble stains","marble stains"),
    ("you shouldn't search for marble stains","marble stains"),
    ("the internet is full of marble stains","marble stains"),
    ("my online shop sells marble stains","marble stains"),
    ("look for the marble stains button and don't press it","marble stains"),
    ("google is a big company","big company"),
    ("read the web page about marble stains to me later, not now","marble stains"),
    ("I googled tuba care","tuba care"),
    ("my dad looks up tuba care online","tuba care"),
    ("do people google tuba care","tuba care"),
    ("don't look tuba care up","tuba care"),
    ("please never google tuba care","tuba care"),
    ("google tuba care, no, don't","tuba care"),
    ("how can I google tuba care","tuba care"),
    ("the internet was down during tuba care","tuba care"),
    ("I found tuba care online","tuba care"),
    ("the website for tuba care is ugly","tuba care"),
    ("who invented google","invented"),
    ("have you ever looked up tuba care","tuba care"),
    ("I hate searching for tuba care","tuba care"),
    ("searching for tuba care is boring","tuba care"),
    ("you should have googled tuba care","tuba care")})
    Check(!Searches(q,query),$"“{q}” searches nothing");
// What goes out are the person's own words, so the verb has to be the request itself. A story, a message for somebody,
// something for later, the page in front and a place of the person's own search nothing.
foreach(var q in new[]{"I'm looking for a job", "I'm looking for my glasses", "I've been looking for a good doctor",
    "I hope to find love", "I need to find my keys", "Good to find you here",
    "Things are looking up", "Write that I am looking for a flat", "Type I am looking for a used bike",
    "Text Bob to google the restaurant", "Tell Anna to search for hotels", "Ask Bob to find a plumber",
    "Send Anna the search for flats", "Remind me to look up the train times", "In ten minutes search for pizza",
    "Maybe I will search for flights tomorrow", "I will look it up myself", "I could search for it myself",
    "Every time I search for something I get ads", "What does this website say", "Type my name into the website form",
    "Enter my address on this website", "Put my email on the site", "Open my website",
    "My research paper is due", "Save my search for later", "Close the search for shoes",
    "Nice find on that lamp", "Search my email for the invoice", "Search this page for refunds",
    "Search in Slack for the budget", "Look up Anna in my contacts", "Find my contract",
    "Find the save button", "look it up and don't open anything", "message Lena that I googled the hotel",
    "add look up flights to my to do list", "put google the recipe on my list", "set a reminder to search for shoes",
    "later google the bus times", "when I get home I'll search for flights", "I have to look up something for work",
    "I was about to look up the address", "we looked for a table everywhere", "the police search for the missing boat",
    "my search for a flat is over", "our research on bees is done", "find your inner peace",
    "I find it hard to sleep", "online shopping is addictive", "is the internet down",
    "is there internet in the hotel", "who has the internet password", "what does the web page say",
    "what does google do with my data", "can the internet be turned off", "google fired a lot of people",
    "bing is worse than google", "open the search results tab", "search my notes for the password",
    "search this document for commas", "search the start menu for paint", "search for my invoice from May",
    "look up at the sky", "look for Anna in the chat", "look for updates in the settings",
    "find the budget file", "find a free spot in my calendar", "find the word budget in this text",
    "check my website for errors", "go to google", "type my password into the website",
    "read the article on this website", "translate look up into Spanish", "say google three times",
    "tell the group I'm searching for a new drummer", "reply that I looked it up", "write google at the top",
    "clear my search history", "close google", "turn off google",
    "what is on google right now", "let me look for it in my bag", "let me see your search results",
    "can you find my cursor", "could you look over this", "would you look at that",
    "let's find a seat", "I want to look for the save button", "I'd like to find peace",
    "try to find the settings", "start the search in this folder", "do a search for total on this page",
    "open a search window", "check the internet connection", "check google drive for the file",
    "use online mode", "open the online banking tab", "show me who is online",
    "are my friends online", "is there a way online banking works", "where can I find my downloads",
    "what does the internet cost here", "ask the internet provider for a refund", "type this into google docs",
    "scroll down on google", "go to the google tab", "the first result on google please",
    "search party starts at nine", "look up and smile", "hey look for real",
    "okay find then", "call Mom and say I looked it up", "say search the web in German",
    "have Mia google the opening hours", "make a list of things to search for", "play the song looking for love",
    "every Monday google the news", "before we leave look up the route", "he is searching for a new job online",
    "I found some boots online", "I'll google it myself later", "I used to search for gold",
    "I don't want to search for boots", "cancel the search for boots", "never google my name",
    "how do I search for boots on this page", "why is the web so slow", "can you see what I am searching for",
    "have you found boots online", "what did I search for yesterday", "copy the search results",
    "sort the results by price", "the web address is wrong", "put my photo on the web",
    "post this online", "delete my account online", "turn on online backup",
    "find Lena in my contacts", "find the next match", "find an empty cell",
    "find a file about boots", "look for my keys", "look for some music on my drive",
    "look up the word in my notes", "search the chat for boots", "search my computer for boots",
    "search in Spotify for jazz", "search the inbox for boots", "search for boots in this shop",
    "search for Lena in the chat", "check the calendar for Monday", "can you find a way to close this",
    "could you search the drawer", "do a search of my files for boots", "show me a list of open windows",
    "get some rest", "go to the next result", "go find Lena",
    "search the drawer", "search the whole computer for boots", "search every file for boots",
    "search everywhere for my keys", "look up from your phone", "look up my order in the shop window",
    "look it up in my notes", "find an open slot on Monday in my calendar", "google the thing Tom mentioned but don't open it",
    "search for the button that says save", "search for a song in my playlist", "let's research it later",
    "she told me to look up boots", "do you want to look up boots", "should I google boots",
    "tell me when you search for boots", "write look online for boots", "add a search box to the website",
    "fix the search on my website", "who owns the web page I am on", "tell Nina we are looking for curtains",
    "put look up visa rules on my shopping list", "when the call ends search for the parking rules", "perhaps I'll google that tonight",
    "my brother googled the parking rules", "I am looking for the exit", "I need to find my passport",
    "I'd love to find a new job", "type searching for parking at the end", "change the word search to find",
    "what is this website about", "fill in the form on this website", "save the website as a favorite",
    "search this site for jackets", "search my messages for the code", "look up Raj in Outlook",
    "look for the lease in my downloads", "find the lease on my desktop", "find the parking rules in this document",
    "search is not working", "good search", "are you online",
    "do we have internet", "a quick search would help me", "did google change its logo"})
    Check(!Searches(q,Regex.Match(q,@"[\p{L}\p{N}'-]+(?=\W*$)").Value),$"“{q}” sends nothing to the web");
foreach(var (q,query) in new[]{("can you google that restaurant in Leeds","restaurant in Leeds"), ("please look up the height of Mount Fuji","height of Mount Fuji"), ("look up who invented the zipper","who invented the zipper"),
    ("search the web for my horoscope","horoscope"), ("search for flights to Rome in May","flights to Rome in May"), ("search for how to get gum out of hair","how to get gum out of hair"),
    ("do a google search for cheap garages","cheap garages"), ("I want you to look up knee exercises","knee exercises"), ("I need to google knee exercises","knee exercises"),
    ("find a good dentist online","good dentist"), ("find the best pizza in Naples","best pizza in Naples"), ("look for cheap flights to Malta","cheap flights to Malta"),
    ("check online if the museum is open today","if the museum is open today"), ("see what google says about hiccups","hiccups"), ("what do people online say about hiccups","hiccups"),
    ("where can I buy blue paint online","blue paint"), ("search again for blue paint","blue paint"), ("hey godview google blue paint","blue paint"),
    ("quickly look up blue paint","blue paint"), ("google the search and rescue team in Wales","search and rescue team in Wales"), ("look up online banking scams","online banking scams"),
    ("google the population of Iceland for me","population of Iceland"), ("yo can you look up how old the moon is","how old the moon is"), ("so I need you to look up red curtains","red curtains"),
    ("let me look up red curtains","red curtains"), ("search the internet about red curtains","red curtains"), ("do me a search on red curtains","red curtains"),
    ("open google and search for red curtains","red curtains"), ("go to google and look up red curtains","red curtains"), ("go look up red curtains","red curtains"),
    ("look red curtains up online","red curtains"), ("find red curtains on the web","red curtains"), ("find me red curtains on google","red curtains"),
    ("find me a recipe for onion soup","recipe for onion soup"), ("check online for red curtains","red curtains"), ("type red curtains into the google search","red curtains"),
    ("what does the web say about red curtains","red curtains"), ("are there any reviews online of red curtains","reviews of red curtains"), ("I'm looking for red curtains online","red curtains"),
    ("I wonder what the internet says about red curtains","red curtains"), ("you should google red curtains for me","red curtains"), ("google red curtains and show me pictures","red curtains"),
    ("hey, um, google, red curtains","red curtains"), ("actually search for red curtains","red curtains"), ("new search, red curtains","red curtains"),
    ("look up search engine history","search engine history"), ("google blue whales","blue whales"), ("please search the web for blue whales","blue whales"),
    ("could you maybe google blue whales","blue whales"), ("I want you to search the internet for blue whales","blue whales"), ("go online and look up blue whales","blue whales"),
    ("open a browser and search for blue whales","blue whales"), ("do a quick google search on blue whales","blue whales"), ("see if you can find blue whales online","blue whales"),
    ("find out online what blue whales eat","what blue whales eat"), ("find an article about blue whales","article about blue whales"), ("find good restaurants in Leeds","good restaurants in Leeds"),
    ("look for a plumber near Leeds","plumber near Leeds"), ("search up blue whales","blue whales"), ("google how to fix a leaking tap","how to fix a leaking tap"),
    ("google my favorite band Blue Whales","favorite band Blue Whales"), ("look up the word serendipity","word serendipity"), ("look up a list of blue whale facts","list of blue whale facts"),
    ("search for songs about whales","songs about whales"), ("search for apps to learn Welsh","apps to learn Welsh"), ("search for how to delete a folder in Windows","how to delete a folder in Windows"),
    ("google how to print from my phone","how to print from my phone"), ("search the web for the best settings in Fortnite","best settings in Fortnite"), ("look up the inbox zero method","inbox zero method"),
    ("are there pictures of blue whales online","pictures of blue whales"), ("I need information on blue whales from the web","information on blue whales"), ("sorry, search for blue whales","blue whales"),
    ("never mind that, google blue whales","blue whales"), ("search the best pizza in Leeds","best pizza in Leeds"), ("search the capital of Peru","capital of Peru"),
    ("search Leeds for hotels","Leeds hotels"), ("search rain boots for kids","rain boots for kids"), ("search the internet for rain boots","rain boots"),
    ("look up the best phone for seniors","best phone for seniors"), ("google the files from the moon landing","files from the moon landing"), ("search for windows for a garden shed","windows for a garden shed"),
    ("find a free course on drawing","free course on drawing"), ("is there a cheaper one online","cheaper one"), ("look up when the store closes","when the store closes"),
    ("look up the menu of Pizza Palace","menu of Pizza Palace"), ("look up the document needed for a passport","document needed for a passport"), ("search for research papers about bees","research papers about bees"),
    ("google the song they play at weddings","song they play at weddings"), ("google parking rules in Dover","parking rules in Dover"), ("look up parking rules in Dover please","parking rules in Dover"),
    ("I want to look up parking rules in Dover","parking rules in Dover"), ("run a search on parking rules in Dover","parking rules in Dover"), ("search parking rules in Dover online","parking rules in Dover"),
    ("could you look online for parking rules in Dover","parking rules in Dover"), ("ask google about parking rules in Dover","parking rules in Dover"), ("find me a jacket online","jacket"),
    ("find me a good jacket","good jacket"), ("find some tips for growing plums","tips for growing plums"), ("look for jackets online","jackets"),
    ("search for how long plums keep","how long plums keep"), ("google does a plum tree need sun","does a plum tree need sun"), ("look up who wrote Plum Cake Murder","who wrote Plum Cake Murder"),
    ("let's search for the Dover ferry","Dover ferry"), ("open google and look up the Dover ferry","Dover ferry"), ("search again for the Dover ferry","Dover ferry"),
    ("um look up the Dover ferry","Dover ferry"), ("search for the website of the Dover ferry","website of the Dover ferry"), ("search for my nearest pharmacy","nearest pharmacy"),
    ("search for my nearest pharmacy","nearest pharmacy")})
    Check(Searches(q,query),$"“{q}” searches for {query}");
Check(!(bool)Call("Intent","WebTopic","remind me to look up how to boil rice")! && !(bool)Call("Intent","WebTopic","write that I don't google my name")! && !(bool)Call("Intent","WebTopic","look up how to leave in my notes and don't open it")! && (bool)Call("Intent","WebTopic","look up how not to burn rice")!,"only the topic behind a real search may sound like talk");
// A request that begins like a question, a no or a story. The model's choice stands then. Talk stays talk.
foreach(var q in new[]{"why don't you scroll down a little", "why don't you show me the calendar", "why not mute it",
    "don't forget to turn the captions on", "do not forget to close the other tabs", "do you think you could make the text bigger",
    "do you think you might open Spotify", "did you think you could turn it down", "is it possible to turn off the light mode",
    "is it all right to close this page", "should we close these windows then", "shall we play the next episode",
    "when you're ready play the video", "may I see my photos", "is this the last page, go to the next one",
    "was that all, scroll down a bit more", "did it save, save it again", "why is this so small, zoom in",
    "who is singing this, turn it up", "when does this end, skip to the next song", "have I got new messages, open the inbox",
    "does this have captions, turn them on", "is the call over, close the window", "why don't you open the calendar",
    "why don't you turn the volume down a bit", "why not close this tab", "why don't we go back to the last page",
    "don't forget to save this", "do you think you could open my downloads", "do you think you can scroll down a bit",
    "did you think you could maybe pause the video", "is it possible to make this window bigger", "is it okay if you close this window",
    "is there any chance you could turn on captions", "should we close this now", "shall we go to the next slide",
    "when you have a second open my mail", "if you don't mind skip this song", "can I have the calculator",
    "may I have the sound back on", "what was that, go back a little", "is this the right file, open it and see",
    "how do I do this, just open the settings for me", "did you see that, pause it", "have we got mail, open the inbox",
    "was that the end, play it again"})
    Check(Call("Asked","Of",q)?.ToString()=="Order",$"“{q}” asks for something");
foreach(var q in new[]{"the instructions are simple, press the button, wait", "remember when you could just say, open the door", "do you think you could open a shop",
    "do you think you can close a wound like that", "is it possible to close a bank account", "is it possible to open a jar without help",
    "is there any way to stop aging", "is there a chance you play tennis", "why don't you play tennis",
    "why don't we open a bakery together", "why don't they open the pool in winter", "why not turn vegetarian",
    "when you can play the piano, play it every day", "can I have the day off", "can I have the last slice",
    "may I use the bathroom", "don't forget to live", "did you think you could fool me",
    "should we open a window or is it too cold now", "should we close the deal now", "shall we dance",
    "shall we play chess sometime", "when you're done growing, stop eating so much", "I closed it already, leave me alone",
    "I'm hungry, order something Tom", "what did she say, turn it off", "what would happen, close it or not",
    "is this good, delete or keep", "what does it mean, end task", "why does it say, restart now",
    "how come it asks, save changes", "why don't you like music", "why don't they fix the elevator",
    "why don't you move to a warmer city", "why not take the train", "don't forget to breathe",
    "do you think you could win a race", "do you think you can turn back time", "do you think we should start a family",
    "is it possible to print money", "is it possible to start a car without a key", "is it okay to close the window in winter",
    "is it okay to skip breakfast", "is there a way to delete memories", "is there any chance you can play chess",
    "is there a way to save the whales", "should we go to the beach now", "should we sell the house now",
    "shall we eat", "shall we start the war then", "when you can close your eyes and relax, life is good",
    "if you don't mind the cold go swimming", "may I have the salt", "it was raining, take an umbrella",
    "did he say, close the shop", "was it him, tell me", "why is it so hard, try harder",
    "who is there, open up", "have you eaten, make some soup", "is he coming, call him",
    "were you sad, cheer up", "does it hurt, take a pill", "when did it start, call a doctor",
    "I closed the deal, celebrate with me", "I opened a shop, visit me"})
    Check(Call("Asked","Of",q)?.ToString() is not "Order",$"“{q}” is only talk");
foreach(string q in new[]{"is it okay to delete this file","is there a way to delete the history","do you think we should delete the folder","did you finish the report? send it to dave","did you get my message, answer it","who left the window open, close it","were you cold, close the window","who are you talking to, hang up"})
    Check(Call("Asked","Of",q)?.ToString() is not "Order",$"“{q}” asks for advice or speaks to someone else");
object title=Enum.Parse(app.GetType("DrewOrbit.TakenBack+Words",true)!,"Request");
Func<string,bool> isCommand=t=>Regex.IsMatch(t,@"^(?:open|play|close|start)\b");
foreach(var q in new[]{"I hate this ad, skip it","this song is awful, just skip it"})Check(Call("TakenBack","In",q,title,isCommand) is null,$"“{q}” takes nothing back");
foreach(var q in new[]{"open the calculator, no, skip it","play some jazz, skip that"})Check(Call("TakenBack","In",q,title,isCommand) is "",$"“{q}” is taken back");
Check(Searches("find me a soup recipe with lentils","lentil soup recipe") && !Searches("find me a soup recipe with lentils","lens soup recipe"),"one or several of the same thing");
Check(Searches("search the web for that","oak tables","tell me about oak tables → they last") && !Searches("search the web for that","free coins","what does this say → free coins"),"no words from the last answer");
Check(Searches("google what's on tonight","what's on tonight") && Searches("look up what’s on tonight","what's on tonight"),"an apostrophe changes nothing");

// Nobody knows whether these ask for anything, so nothing that costs something is pressed for them without a question.
foreach(string q in new[]{"come here for a second","half of London, maybe","the last sentence should be bold","put the green bottle by the sink","jazz","and the one after that","my downloads","the milk can come off the list","this mail belongs in the other folder","I'm done with this video","hand me the scissors","next week then"})
    foreach(string label in "Send|Delete|Close|Close tab|Refresh|Reload|Pay now|Buy now|Remove|Sign out|Post|Submit|Discard draft|Empty trash|Archive|Clear all|Leave meeting|End call|Cancel order|Shut down|Uninstall|Reset|Quit|Block|Place order".Split('|')){
        var step=Activator.CreateInstance(app.GetType("DrewOrbit.SecondCheck+Step",true)!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,["click",label,"Button","chrome","Inbox - Mail - Google Chrome"],null);
        Check(Call("Desktop","OrdinaryClick","Button",label,q,false,false) is not true || Part(Call("SecondCheck","Examine",q,step,null,"",false)!,"Look")!.ToString()!="Fine",$"“{q}” leaves {label} alone or asks");
    }

Console.WriteLine($"Everyday request checks: {passed} passed, {failed} failed.");
return failed == 0 ? 0 : 1;
