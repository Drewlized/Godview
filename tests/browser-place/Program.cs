using DrewOrbit;
// With a file: which of its sentences would open a page of the browser or make a shortcut.
if(args.Length>0){foreach(string s in File.ReadLines(args[0]))if(BrowserPlace.Read(s) is {} p)Console.WriteLine(p.Kind+"\t"+s);else if(SiteShortcut.Asked(s))Console.WriteLine("shortcut\t"+s);return 0;}
int passed=0,failed=0;void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
void Is(string kind,string said,string browser="",string site=""){var p=BrowserPlace.Read(said);Check((p?.Kind??"")==kind && (p?.Browser??"")==browser && (p?.Site??"")==site,$"“{said}” is {p?.Kind??"nothing"} {p?.Browser} {p?.Site}, wanted {kind} {browser} {site}");}
Is("track","Can you enable the 'Do Not Track' feature in Chrome to enhance my online privacy?","chrome");
Is("passwords","Computer, please navigate to the area in my browser settings where my passwords are stored. I want to check my login information for Etsy without revealing it just yet.");
Is("search","Can you make Bing the main search thingy when I look stuff up on the internet?");
Is("font","My grandmother has been using the Chrome lately and told me that the font size is way too small for her poor eyesight. Could you set the default font size to the largest for her?","chrome");
Is("safe","I want Edge to warn me whenever I visit a potentially harmful or unsafe website. Can you enable this safety feature?","msedge");
Is("data","Can you help me clean up my computer by getting rid of all the tracking things that Amazon might have saved?","","amazon");
Is("home","Help me set \"www.wikipedia.org\" as home page in \"msedge\" browser","msedge");
Is("passwords","show me my saved passwords");Is("search","change my search engine to Google");Is("data","delete the cookies from amazon.com","","amazon.com");Is("data","clear my cookies");
Is("notes","block notifications from websites");Is("downloads","change the download folder");Is("safe","turn on safe browsing");Is("track","block third-party cookies");Is("font","make the browser text size bigger");
// Talk, questions, accounts and the same words with another meaning
foreach(string s in new[]{"change my password","I forgot all my passwords","my passwords are stored in a notebook","don't clear my cookies","I changed my search engine yesterday","how do I change my search engine?","bake some cookies","I love cookies",
    "show me a recipe for cookies","go to my homepage","open the homepage","make the text bigger","the site warned me about cookies","that was a dangerous website","why does the browser block notifications from sites?","find cookies near me",
    "make this website my homepage and delete my cookies","in Firefox, show my saved passwords","write that I should clear my cookies","find a search engine for flights","set a timer","delete all my passwords","my homepage is ugly"})Is("",s);
Check(new BrowserPlace("data","","amazon").Address("chrome")=="chrome://settings/content/all?searchSubpage=amazon","the website is in the address");
foreach(string bad in new[]{"clear cookies from a/b","clear cookies from x?y=1","clear cookies from <b>"})Check(BrowserPlace.Read(bad) is null or {Site:""},"no other signs reach an address: "+bad);
foreach(string kind in new[]{"passwords","search","font","track","safe","data","home","notes","downloads"})foreach(string b in new[]{"chrome","msedge"})
    Check(new BrowserPlace(kind).Address(b) is {} a && a.StartsWith(b=="chrome"?"chrome://":"edge://"),kind+" in "+b);
Check(new BrowserPlace("search").Address("firefox")==null,"other browsers are left alone");
// Shortcut
foreach(string s in new[]{"Hey, I need a quick way back to this site. Could you whip up a shortcut on my desktop for me?","make a shortcut to this page on my desktop","put a desktop shortcut for this website please"})Check(SiteShortcut.Asked(s),s);
foreach(string s in new[]{"make a shortcut to Spotify on my desktop","delete the shortcut to this site from my desktop","how do I put a shortcut to this page on my desktop","this page says make a shortcut on your desktop","what is the keyboard shortcut for this page on my desktop",
    "I made a shortcut to this site on my desktop"})Check(!SiteShortcut.Asked(s),"not: "+s);
Check(SiteShortcut.FileName("News: a/b \"c\"?","x.com")=="News a b c","signs that Windows refuses");Check(SiteShortcut.FileName("  ","x.com")=="x.com","no title");Check(SiteShortcut.FileName("CON","x.com")=="x.com","a name Windows keeps");
Check(SiteShortcut.FileName(new string('a',200),"x").Length==60,"short");
Check(SiteShortcut.Content("https://example.com/a?b=1")=="[InternetShortcut]\r\nURL=https://example.com/a?b=1\r\n","content");
foreach(string a in new[]{"file:///c:/x.exe","javascript:alert(1)","chrome://settings","https://me:pw@example.com/","x"})Check(SiteShortcut.Content(a)==null,"no shortcut to "+a);
Console.WriteLine($"{passed} passed, {failed} failed.");return failed==0?0:1;
