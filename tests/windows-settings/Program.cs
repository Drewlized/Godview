using DrewOrbit;

// Pure checks of the request grammar and the page list. Nothing is opened.
int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception("FAIL "+name);
    Console.WriteLine("PASS "+name);passed++;
}
var pages=WindowsSettings.Pages.Value;
Check(pages.Length==97 && pages.Select(p=>p.Uri).Distinct().Count()==97,"97 distinct pages");
Check(pages.All(p=>System.Text.RegularExpressions.Regex.IsMatch(p.Uri,@"^ms-settings:[a-z-]+$")),"only plain Settings addresses");
var repeated=pages.SelectMany(p=>p.Phrases.Select(f=>(p.Uri,Phrase:WindowsSettings.Words(f)))).GroupBy(x=>x.Phrase)
    .Where(g=>g.Select(x=>x.Uri).Distinct().Count()>1).Select(g=>g.Key).ToArray();
Check(repeated.Length==0,"no phrase names two pages "+string.Join(", ",repeated));
foreach(var page in pages)
    Check(page.Phrases.Append(page.Title).Any(f=>WindowsSettings.Parse("open "+f+" settings",false)?.Page==page),"reachable by name: "+page.Title);

string Uri(string text,bool browser=false)=>WindowsSettings.Parse(text,browser)?.Page.Uri["ms-settings:".Length..]??"";
foreach(var (text,uri) in new[]{
    ("open display settings","display"),("open night light","nightlight"),("turn on night light","nightlight"),("turn night light off","nightlight"),
    ("open the Wi-Fi settings","network-wifi"),("show me wi fi settings","network-wifi"),("network settings","network-status"),
    ("open settings for bluetooth","bluetooth"),("go to windows settings for startup apps","startupapps"),("open startup apps","startupapps"),
    ("change my wallpaper","personalization-background"),("change the refresh rate","display-advanced"),("change my pin","signinoptions"),
    ("rename my pc","about"),("add a printer","printers"),("uninstall an app","appsfeatures"),
    ("turn on dark mode","personalization-colors"),("free up space","storagesense"),("test my mic","sound-defaultinputproperties"),
    ("open camera settings","camera"),("open language settings","regionlanguage"),("open notification settings","notifications"),
    ("open the taskbar settings","taskbar"),("open windows update","windowsupdate"),("mind opening the startup apps settings","startupapps"),("i want to change my wallpaper","personalization-background"),("open typing settings","typing"),("make windows text bigger","easeofaccess-display")})
    Check(Uri(text)==uri,$"{text} -> {uri} (was '{Uri(text)}')");

foreach(var text in new[]{
    "what is dark mode","how do i open display settings","don't open display settings","open chrome settings","open youtube settings",
    "open chrome privacy settings","open spotify settings","open start menu","open narrator","open phone link","open notifications","turn on captions",
    "open calculator","settings","open settings","turn off wifi","turn on bluetooth","open bluetooth settings on monitor 2","open the settings and then click display",
    "play a video about night light","i love dark mode","change the language","scale","storage","open the camera","search for display settings","display",
    "where do i change my default browser","where is the night light","find my wallpaper","open my default browser","open the on screen keyboard","open voice access","open clipboard history","open vpn","open my work account",
    "open wifi and bluetooth settings"})
    Check(Uri(text)=="","left alone: "+text+" (was '"+Uri(text)+"')");
Check(Uri("open privacy settings",true)=="" && Uri("open privacy settings")=="privacy" && Uri("open windows privacy settings",true)=="privacy",
    "a website's own privacy page wins unless Windows is named");
Check(Uri("open bluetooth settings",true)=="bluetooth","a Windows-only name still works over a browser");
foreach(var text in new[]{"add a user","add a language","remove an app","turn off notifications","link my phone"})
    Check(Uri(text,true)=="" && Uri(text)!="","a website can offer this too: "+text);
string Several(string text,bool browser=false)=>string.Join(",",(WindowsSettings.Several(text,browser)??[]).Select(p=>p.Uri["ms-settings:".Length..]));
foreach(var (text,uris) in new[]{("open wifi and bluetooth settings","network-wifi,bluetooth"),("open display settings and sound settings","display,sound"),("open network and internet settings",""),
    ("open date and time settings",""),("open wifi settings and chrome",""),("open wifi settings and then bluetooth settings","network-wifi,bluetooth"),("open the display settings, sound settings and wifi settings","display,sound,network-wifi"),("show me the camera settings and the microphone settings","camera,sound-defaultinputproperties"),("open night light and dark mode","nightlight,personalization-colors"),("don't open wifi and bluetooth settings",""),("open notepad and paint","")})
    Check(Several(text)==uris,$"two pages: {text} -> {uris} (was '{Several(text)}')");
Check(Several("open display and sound settings",true)=="display,sound" && Several("open privacy and notification settings",true)=="","over a website one Windows-only name is enough");
var pair=WindowsSettings.Several("open wifi and bluetooth settings",false)!;
Check(WindowsSettings.Choose("Bluetooth",pair)==pair[1] && WindowsSettings.Choose("the first one",pair)==pair[0] && WindowsSettings.Choose("open wifi",pair)==pair[0] &&
    WindowsSettings.Choose("yes",pair)==null && WindowsSettings.Choose("third",pair)==null,"only a named choice picks a page");
Check(WindowsSettings.Opening(WindowsSettings.Parse("turn on night light",false)!).Contains("haven’t changed anything"),"opening a page never claims a change");
Console.WriteLine($"Windows settings checks: {passed} passed.");
