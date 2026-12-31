using DrewOrbit;
using static DrewOrbit.PrivateWindow;

int passed=0;
void Is(Answer want,string process,string title,Signs signs,string what){
    var got=Judge(process,title,signs);
    if(got!=want)throw new Exception($"FAIL {what}: {got}, not {want}");
    passed++;
}
void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}
Signs Root(string name,string profile="")=>new([name],profile,"");

// A page in Incognito has the same title as any other page.
const string page="secret two - Google Chrome";
Is(Answer.Private,"chrome",page,Root(page+" (Incognito)"),"Chrome names it only on its own element");
Is(Answer.Private,"chrome",page,Root(page,"Incognito"),"the button is enough");
Is(Answer.Normal,"chrome",page,Root(page,"Drew"),"a normal page");
Is(Answer.Normal,"chrome",page,Root(page+" - Drew","Drew"),"a second profile");
Is(Answer.Normal,"chrome",page,Root(page+" - Drew (Work)","Drew (Work)"),"a profile with brackets");
Is(Answer.Normal,"chrome",page,Root("secret two - Audio playing - Google Chrome"),"a page that plays sound");
Is(Answer.Private,"chrome",page,Root("secret two - Audio playing - Google Chrome (Incognito)"),"the same in Incognito");
Is(Answer.Private,"chrome",page,Root(page+" (Guest)","Guest"),"a guest window leaves nothing behind either");
Is(Answer.Private,"chrome",page,Root(page+" (Nové slovo)"),"brackets in a language that isn't listed");
Is(Answer.Normal,"chrome","What is Incognito mode (2026) - Google Chrome",Root("What is Incognito mode (2026) - Google Chrome","You"),"a page about it");
Is(Answer.Normal,"chrome",page,Root(page,"Victor"),"a name that holds “tor”");
// No proof, no reading.
Is(Answer.Unsure,"chrome",page,None,"Chrome didn't answer");
Is(Answer.Unsure,"chrome",page,new([],"Drew",""),"the element wasn't found");
Is(Answer.Unsure,"chrome",page,Root("Something else"),"a name that can't be compared");
Is(Answer.Unsure,"chrome","",Root(page),"no title");

// Every language that Chromium ships, both signs separately.
var rows=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"incognito.tsv")).Where(l=>!l.StartsWith('#')).Select(l=>l.Split('\t')).ToArray();
Check(rows.Length>50,"all languages are there");
foreach(var row in rows)foreach(var (process,title) in new[]{("chrome",page),("brave","secret two - Brave")}){
    Is(Answer.Private,process,title,Root(row[1].Replace("$1",title)),row[0]+" window name");
    Is(Answer.Private,process,title,Root(title,row[2].Replace("#","2")),row[0]+" button “"+row[2]+"”");
}
Is(Answer.Private,"brave","Mail - Brave",Root("Mail - Brave (Private)"),"Brave");
Is(Answer.Private,"brave","Mail - Brave",Root("Mail - Brave","Tor"),"Brave with Tor");
Is(Answer.Normal,"brave","Mail - Brave",Root("Mail - Brave"),"normal Brave");
Is(Answer.Private,"msedge","secret two - [InPrivate] - Microsoft\u200b Edge",None,"Edge says it in the title");
Is(Answer.Normal,"msedge","News - Personal - Microsoft\u200b Edge",Root("News - Personal - Microsoft\u200b Edge"),"normal Edge");
Is(Answer.Unsure,"msedge","News - Personal - Microsoft\u200b Edge",None,"Edge without an answer");

Signs Group(string? group)=>new([],"",group);
Is(Answer.Private,"firefox","News — Mozilla Firefox",Group("308046B0AF4A39CB;PrivateBrowsingAUMID"),"Firefox by its taskbar group, in any language");
Is(Answer.Private,"firefox","News — Mozilla Firefox Private Browsing",Group(""),"Firefox by its title");
Is(Answer.Private,"firefox","News — Mozilla Firefox Private Browsing",None,"also when Windows doesn't answer");
Is(Answer.Normal,"firefox","News — Mozilla Firefox",Group(""),"normal Firefox");
Is(Answer.Normal,"firefox","News — Mozilla Firefox",Group("308046B0AF4A39CB"),"normal Firefox with a group");
Is(Answer.Unsure,"firefox","News — Mozilla Firefox",None,"Firefox without an answer");
Is(Answer.Unsure,"firefox","News — Mozilla Firefox xyz",Group(""),"Firefox with words that aren't listed");
Is(Answer.Private,"firefox","News — Tor Browser",Group(""),"Tor Browser runs as firefox");
foreach(var other in new[]{"vivaldi","opera","librewolf","zen"})Is(Answer.Unsure,other,"News - Browser",Root("News - Browser"),other+" has no sign that was checked");

Check(Applies("chrome","") && Applies("somefork","MozillaWindowClass") && !Applies("thunderbird","MozillaWindowClass") && !Applies("slack","Chrome_WidgetWin_1") && !Applies("winword","OpusApp"),"only browsers are asked");
Check(Refusal("Chrome",Answer.Normal)==null && Refusal("Chrome",Answer.Unsure)!.Contains("can’t tell") && Refusal("Chrome",Answer.Private)!.Contains("private browsing"),"the reasons");
Console.WriteLine($"PASS {passed} private window checks");
