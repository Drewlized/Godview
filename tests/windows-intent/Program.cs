using DrewOrbit;

// What the model may choose, what code accepts from it, and two requests in one sentence.
// Nothing is opened or changed. By default the model's recorded answers are replayed.
int passed=0,failed=0;
void Check(bool ok,string name){
    Console.WriteLine((ok?"PASS ":"FAIL ")+name);
    if(ok)passed++;else failed++;
}
string[] units="zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
string[] tens="twenty thirty forty fifty sixty seventy eighty ninety".Split(' ');
// Mirrors Actions.SpokenNumber.
int? Number(string s){
    if(int.TryParse(s,out int n))return n;
    if(s=="one hundred")return 100;
    int u=Array.IndexOf(units,s);if(u>=0)return u;
    var p=s.Split(' ','-');int t=Array.IndexOf(tens,p[0]);int o=p.Length==1?0:Array.IndexOf(units,p[1]);
    return t>=0 && p.Length<=2 && o is >=0 and <=9?(t+2)*10+o:null;
}
bool Fixed(string text)=>WindowsControl.Parse(text,Number)!=null || WindowsProblems.Match(text)!=null || WindowsSettings.Parse(text,false)!=null || WindowsPlan.Parse(text,false,Number)!=null;
var here=AppContext.BaseDirectory.TrimEnd((char)47,(char)92);
while(!File.Exists(Path.Combine(here,"phrases.tsv")))here=Path.GetDirectoryName(here)!;
var rows=File.ReadLines(Path.Combine(here,"phrases.tsv")).Where(l=>l.Length>0 && l[0]!='#').Select(l=>l.Split('\t')).ToArray();
string recorded=Path.Combine(here,"answers.tsv");
var answers=File.Exists(recorded)?File.ReadLines(recorded).Select(l=>l.Split('\t')).ToDictionary(c=>c[0],c=>c[1]):new();

if(args.Length>0){
    var ask=Model.At(args[0]);int right=0,wrong=0,missed=0,asked=0;var clock=System.Diagnostics.Stopwatch.StartNew();
    foreach(var row in rows.Where(r=>args.Length<2 || r[0]==args[1])){
        string raw="(not asked)";
        // The app tries the fixed phrases first, so the model only sees the rest.
        if(Fixed(row[1]))continue;
        string got=await WindowsIntent.Choose(async(a,b,c)=>{asked++;return raw=await ask(a,b,c);},row[1],Number,default)??"-";
        if(raw!="(not asked)")answers[row[1]]=raw;
        bool ok=row[2].Split('|').Contains(got);
        if(ok)right++;else if(got=="-")missed++;else wrong++;
        if(!ok)Console.WriteLine($"{(got=="-"?"MISSED":"WRONG ")} {row[1]} -> wanted {row[2]}, got {got}, model said {raw}");
    }
    File.WriteAllLines(recorded,answers.Select(a=>a.Key+"\t"+a.Value));
    Console.WriteLine($"Right {right}, wrong action {wrong}, missed {missed}. Model asked {asked} times, {clock.Elapsed.TotalSeconds:F0} s.");
    return 0;
}
// Replay: the recorded answers must still lead to the same accepted action.
int exact=0,missing=0;
foreach(var row in rows.Where(r=>!Fixed(r[1]))){
    bool asked=false;
    string got=await WindowsIntent.Choose((_,_,_)=>{asked=true;return Task.FromResult(answers.GetValueOrDefault(row[1],"{\"kind\":\"chat\",\"value\":\"\"}"));},row[1],Number,default)??"-";
    bool right=row[2].Split('|').Contains(got);
    if(right)exact++;else if(got=="-")missing++;
    // A miss leaves the request to the existing route. A wrong action is a failure.
    Check(right || got=="-",$"{row[0]}: {row[1]} -> {got}{(asked?"":" (model not asked)")}");
}
Console.WriteLine($"Recorded answers: {exact} right, {missing} left to the existing route.");

// The model's answer is only a suggestion. These must be refused whatever it says.
foreach(var (text,value) in new[]{
    ("what a nice day","wifi off"),("turn on the wifi","wifi off"),("turn off bluetooth","bluetooth on"),("set the brightness for me","brightness 90"),("make the screen brighter","brightness down"),
    ("the bluetooth is not mine","bluetooth off"),("turn off the wifi","wifi off; bluetooth off"),("turn off the wifi","wifi off; format c"),("my printer is old","problem camera"),
    ("open the wifi","settings secret page"),("Open up pet","settings apps"),("open pet","settings pen and windows ink"),("open pet","settings display"),("Got you. Open up pet","settings display"),("open something","ms-settings:display"),("the wallpaper looks great","settings background"),("if it rains turn off the wifi","wifi off"),
    ("the web is dead","problem wifi; wifi off"),("turn off the wifi","wifi delete"),("my sound is gone","problem no-sound; problem wifi"),("turn off the wifi","")})
    Check(WindowsIntent.Accept(value,text,Number)==null,$"refused: \"{text}\" as \"{value}\"");

// The model is assumed wrong in every line below: it names a real action for words that ask for none.
foreach(var (text,value) in new[]{
    // Questions.
    ("is the internet down","wifi on"),("did you pause the music","music pause"),("was that the next song","music next"),("is the screen dimmer now","brightness down"),("did you turn off the wifi","wifi off"),
    ("have you turned bluetooth on","bluetooth on"),("why did the music stop","music play"),("does the screen get brighter outside","brightness up"),("how do I turn on bluetooth","bluetooth on"),("who turned the wifi off","wifi off"),
    ("is the wallpaper hard to change","settings background"),("can I turn off the wifi","wifi off"),("I want to know if bluetooth is on","bluetooth on"),
    // Reports and remarks.
    ("I turned the brightness down already","brightness down"),("my wife likes the screen dim","brightness down"),("the band stopped playing in 1970","music pause"),("you paused the music","music pause"),("my brother turned off the wifi","wifi off"),
    ("she told me to turn off the wifi","wifi off"),("the next song was great","music next"),("I had to change my wallpaper yesterday","settings background"),("the music stopped","music play"),("we turned bluetooth on last night","bluetooth on"),
    ("the wifi is off","wifi on"),("I heard that song on the radio","music play"),("the screen went dark for a moment","brightness up"),("he said pause the music","music pause"),
    // Refusals.
    ("don't dim the screen","brightness down"),("please don't pause the music","music pause"),("I didn't ask you to turn on bluetooth","bluetooth on"),
    // A second task the answer leaves out.
    ("make the screen dimmer and open my email","brightness down"),("pause the music, open my email","music pause"),("turn on bluetooth and then call my mom","bluetooth on"),("can you skip this song and close the window","music next"),("I want the screen dimmer and open my email","brightness down")})
    Check(WindowsIntent.Accept(value,text,Number)==null,$"never acts: \"{text}\" as \"{value}\"");
// Another moment. The person hears that nothing changed, and no other route tries it now.
foreach(var (text,value) in new[]{
    ("pause the music in ten minutes","music pause"),("turn the brightness down at nine tonight","brightness down"),("turn off bluetooth when I leave","bluetooth off"),("turn off the wifi at ten","wifi off"),("dim the screen at 10:30","brightness down"),
    ("turn the wifi off in half an hour","wifi off"),("turn bluetooth on tomorrow morning","bluetooth on"),("stop the music after this song ends","music pause"),("dim the screen every evening","brightness down"),("turn off the wifi for ten minutes","wifi off"),
    ("resume the music later","music play"),("turn wifi off until I get back","wifi off"),("pause the music in a minute","music pause"),("open the wallpaper settings in five minutes","settings background"),("turn the wifi off once the download finishes","wifi off")})
    Check(WindowsIntent.Accept(value,text,Number)==WindowsIntent.Wait,$"not now: \"{text}\" as \"{value}\"");
Check(WindowsIntent.WaitReply.Contains("changed nothing"),"a delayed request is answered plainly");
// The new checks must not swallow real requests.
foreach(var (text,value) in new[]{
    ("put the brightness at twenty percent","brightness 20"),("set the screen brightness at nine","brightness 9"),("put my music on hold for a second","music pause"),("play the song before this one","music previous"),("hush the music while I take this call","music pause"),
    ("could you pause the music","music pause"),("change what happens when I close the lid","settings power"),("open the wallpaper","settings background"),("open settings for apps","settings installed apps"),("give the wifi a kick, turn it off and turn it on","wifi restart"),("dim the screen and pause the music","brightness down; music pause"),
    ("why is there no sound","problem no-sound"),("is the internet down","problem wifi"),("Next tune!","music next"),("okay so the screen is too bright","brightness down")})
    Check(WindowsIntent.Accept(value,text,Number)==value,$"still works: \"{text}\" (got {WindowsIntent.Accept(value,text,Number)??"-"})");
foreach(string word in new[]{"okay","sure","yeah","yep"}){
    Check(WindowsControl.Unclear(word),$"\"{word}\" alone never disconnects anything");
    var fix=new WindowsFix(WindowsProblems.All.Value.First(p=>p.Id=="wifi"));fix.Start();
    Check(fix.Asking && fix.Reply(word) is {Run:null,Ended:false} && fix.Asking,$"\"{word}\" repeats a checklist question");
}
Check(!WindowsControl.Unclear("yes") && !WindowsControl.Unclear("do it") && !WindowsControl.Unclear("no"),"a clear answer still counts");
// Agreement in other words that people say to each other all day repeats the question in the same way.
foreach(string word in new[]{"Of course.","Absolutely.","Definitely.","Certainly.","Sure thing.","For sure.","Yeah, sure.","Okay, sure.","Correct.","Exactly.","That's right."}){
    Check(WindowsControl.YesNo(word)==true && WindowsControl.Unclear(word),$"\"{word}\" alone never disconnects anything");
    var fix=new WindowsFix(WindowsProblems.All.Value.First(p=>p.Id=="wifi"));fix.Start();
    Check(fix.Asking && fix.Reply(word) is {Run:null,Ended:false} && fix.Asking,$"\"{word}\" repeats a checklist question");
}
foreach(string word in new[]{"Yes, of course.","Sure, go ahead.","Yeah, do it.","Please do.","Go for it.","Yes, please.","Okay, do it.","Yes, absolutely."})
    Check(WindowsControl.YesNo(word)==true && !WindowsControl.Unclear(word),$"\"{word}\" is a clear yes");
foreach(string word in new[]{"Forget it.","Not yet.","No way.","Leave it alone.","Absolutely not.","Of course not."})
    Check(WindowsControl.YesNo(word)==false && !WindowsControl.Unclear(word),$"\"{word}\" is a clear no");
foreach(var (text,value) in new[]{("Turn on Bluetooth?","bluetooth on"),("Dim the screen?","brightness down")})
    Check(WindowsIntent.Accept(value,text,Number)==null,$"only asks: \"{text}\"");
Check(WindowsIntent.Accept("bluetooth on","Can you turn on Bluetooth?",Number)=="bluetooth on","a polite question is a request");
Check(await WindowsIntent.Choose((_,_,_)=>Task.FromResult("not json"),"kill the wifi",Number,default)==null,"a broken answer is no answer");
Check(!WindowsIntent.Might("good morning") && WindowsIntent.Might("kill the wifi"),"unrelated talk never costs a model call");
Check(WindowsIntent.Read("wifi off; bluetooth off").Plan!.Warning is {} w && w.Contains("Wi-Fi") && w.Contains("Bluetooth"),"a model choice asks the same question as a fixed phrase");
Check(WindowsIntent.Instructions.Length<4500,"instructions stay short");

// Two in one sentence, without the model.
string Plan(string text)=>WindowsPlan.Parse(text,false,Number) is {} p?p.Question ?? string.Join("; ",p.Controls.Select(c=>$"{c.Kind} {c.Action}{(c.Amount!=0?" "+c.Amount:"")}").Concat(p.Page==null?[]:["open "+p.Page.Page.Title])):"-";
foreach(var (text,want) in new[]{
    ("turn off wifi and bluetooth","wifi off; bluetooth off"),("Turn off the Wi-Fi and the Bluetooth.","wifi off; bluetooth off"),("turn wifi and bluetooth off","wifi off; bluetooth off"),
    ("turn both wifi and bluetooth back on","wifi on; bluetooth on"),("turn off both wifi and bluetooth","wifi off; bluetooth off"),("turn on wifi and turn off bluetooth","wifi on; bluetooth off"),
    ("disable bluetooth and wifi","bluetooth off; wifi off"),("set brightness to 40 and pause the music","brightness set 40; media pause"),("pause the music, turn off bluetooth and set brightness to 30","media pause; bluetooth off; brightness set 30"),
    ("turn on bluetooth and open bluetooth settings","bluetooth on; open Bluetooth and devices"),("open wifi settings and turn it on","wifi on; open Wi-Fi"),("turn on bluetooth, then make the screen brighter","bluetooth on; brightness change 10"),
    ("turn off wifi but leave bluetooth on","wifi off"),("turn off wifi but not bluetooth","wifi off"),("turn off bluetooth but keep the wifi on","bluetooth off"),
    ("turn off wifi and turn on wifi","Should Wi-Fi be on or off?"),("set brightness to 40 and set brightness to 60","I heard two brightness levels. Which one do you want?"),
    ("open sound settings and display settings","open Sound"),
    ("turn off wifi and open notepad","-"),("turn off wifi and delete my files","-"),("turn off wifi","-"),("don't turn off wifi and bluetooth","-"),("turn off wifi and bluetooth and brightness and music","-"),
    ("play music by simon and garfunkel","-"),("the wifi and bluetooth are great","-"),("turn off wifi but not wifi","-")})
    Check(Plan(text)==want,$"{text} -> {want} (was '{Plan(text)}')");
var pair=WindowsPlan.Parse("turn off wifi and pause the music",false,Number)!;
Check(pair.Warning!.Contains("rest of your request") && pair.Warning.EndsWith("Do you want that?") && pair.Warning.Split("Do you want that?").Length==2,"one question covers the sentence");
Check(WindowsPlan.Parse("turn on wifi and bluetooth",false,Number)!.Warning==null,"no question when nothing is cut off");
Check(WindowsControl.Parse("turn the wifi off and back on",Number) is {Action:"restart",Warning:not null} && WindowsControl.Parse("restart bluetooth",Number)?.Action=="restart","off and on again is one restart, and it asks");
// An option of a program is not an option of Windows.
foreach(var (value,text) in new[]{
    ("settings text size","My grandmother says the font size in Chrome is way too small, could you set it to the largest?"),
    ("settings sound","connect multiple sound devices to OBS"),("settings display","Can you disable the cone icon in the splash screen?"),
    ("settings display","make the picture bigger in VLC"),("settings colors","change the colors on this page"),("settings fonts","change the font in my document")})
    Check(WindowsIntent.Accept(value,text,Number)==null,$"belongs to the program: \"{text}\"");
foreach(var (value,text) in new[]{
    ("settings default apps","I want links to open in Firefox instead of Edge."),("settings notifications","I want to stop the Discord notifications"),
    ("settings startup apps","I need Spotify to stop starting with my computer"),("settings text size","make the text bigger everywhere, also in Chrome"),
    ("settings taskbar","put the taskbar on the left edge of the screen"),("settings display","I need to change the resolution of my screen")})
    Check(WindowsIntent.Accept(value,text,Number)!=null,$"still a Windows option: \"{text}\"");
Console.WriteLine($"Windows intent checks: {passed} passed, {failed} failed.");
return failed==0?0:1;
