using DrewOrbit;
int passed=0;var failed=new List<string>();
void Check(bool ok,string what){if(ok)passed++;else failed.Add(what);}
void Has(string? got,string want,string what)=>Check(got?.Contains(want)==true,$"{what}: “{got}”");
SeenFile F(string n,long s,bool web=false)=>new(n,s,n[..1],web);

// ---- the sentence
void Reads(string q,WheneverKind? kind,string app,params string[] acts){
    var a=WheneverAsk.Read(q);
    Check(a!=null && a.Kind==kind && a.App.Equals(app,StringComparison.OrdinalIgnoreCase) && WheneverAsk.Parts(a.Act).SequenceEqual(acts),$"“{q}” → {a?.Kind} “{a?.App}” [{(a==null?"null":string.Join("|",WheneverAsk.Parts(a.Act)))}]");
}
Reads("Every time I open Spotify, set the volume to 30",WheneverKind.Opens,"Spotify","set the volume to 30");
Reads("every time i open spotify set the volume to 30",WheneverKind.Opens,"spotify","set the volume to 30");
Reads("whenever Discord opens, mute",WheneverKind.Opens,"Discord","mute");
Reads("Whenever I launch Visual Studio Code, open Spotify and set the volume to 20.",WheneverKind.Opens,"Visual Studio Code","open Spotify","set the volume to 20");
Reads("Can you open Discord every time I open Spotify?",WheneverKind.Opens,"Spotify","open Discord");
Reads("open Discord and Spotify whenever I start OBS",WheneverKind.Opens,"OBS","open Discord","open Spotify");
Reads("From now on, when I open Spotify, set the volume to 30",WheneverKind.Opens,"Spotify","set the volume to 30");
Reads("when I open Spotify, always set the volume to 30",WheneverKind.Opens,"Spotify","set the volume to 30");
Reads("each time I close OBS, unmute",WheneverKind.Closes,"OBS","unmute");
Reads("any time I quit Discord show the desktop please",WheneverKind.Closes,"Discord","show the desktop");
Reads("whenever a download finishes, open the folder",WheneverKind.Download,"","open the folder");
Reads("every time a download is done, tell me",WheneverKind.Download,"","tell me");
Reads("open my downloads folder every time I download something",WheneverKind.Download,"","open my downloads folder");
Reads("every time I start Paint, open Spotify",WheneverKind.Opens,"Paint","open Spotify");
Reads("I want you to pause the music every time I open the OBS app",WheneverKind.Opens,"OBS","pause the music");
Reads("every time I get an email, open Discord",null,"","open Discord");
Reads("whenever I open a file, open Discord",null,"","open Discord");
Reads("every time I start the computer, open Discord",null,"","open Discord");
Reads("every time I open Word it crashes, open Notepad instead",null,"","open Notepad instead");
foreach(string q in new[]{"when I open Spotify, set the volume to 30","Every time I open Spotify it crashes","open Spotify","why does Spotify crash every time I open it","set the volume to 30","remember that I always use Chrome","when the download is done, open the folder",
    "every time","tell me when the download is done","I open Spotify every day","always use Chrome","search for a song called every time I open my eyes","from now on answer briefly","play Every Time You Go Away","search for every time I die","write every time I open the door it squeaks","listen to every time I open my eyes","every time I open Spotify it starts playing","every time I open Photo Scan","every time I open Discord people join the call","every time I open Word I read the news"})Check(WheneverAsk.Read(q)==null,$"“{q}” is something else: {WheneverAsk.Read(q)}");
void Command(string q,string? action,string name=""){var c=WheneverCommand.Read(q);Check(c?.Action==action && (c==null || c.Name==name),$"“{q}” → {c}");}
Command("Stop doing that every time.","last","sure");Command("stop doing that","last");Command("don't do that anymore","last");Command("stop doing that every time I open Spotify","stop","spotify");Command("don't do that when Discord opens","stop","discord");
Command("stop doing that every time a download is done","stop","a download");Command("delete the Spotify rule","stop","spotify");Command("stop all automatic things","stop");Command("what do you do every time?","list");Command("what do you do automatically","list");
foreach(string q in new[]{"stop","stop the timer","delete the file","what do you remember","stop watching","don't do it now, open Spotify instead"})Command(q,null);

// ---- an app that opens
{
    var p=Popup.Fresh();string? r=await p.Every("Every time I open Spotify, set the volume to 30");
    Has(r,"From now on, every time Spotify opens, set the volume to 30.","it says it back");Has(r,"until Godview closes","and how long");Has(r,"stop doing that","and how to end it");
    Check(p.Ran.Count==0 && p.Rules.Length==1 && p.Runs,"nothing is done now");
    await p.Go(5);Check(p.Ran.Count==0,"nothing happens by itself");
    Popup.There.Add("Spotify");await p.Go(1);Check(p.Ran is ["set the volume to 30"] && p.Reply=="Did set the volume to 30","it opens: "+string.Join("|",p.Ran));
    await p.Go(20);Check(p.Ran.Count==1,"once");
    Popup.There.Clear();await p.Go(2);Popup.There.Add("Spotify");await p.Go(20);Check(p.Ran.Count==1,"a window that flickers didn’t open again");
    Popup.There.Clear();await p.Go(5);Popup.There.Add("Spotify");await p.Go(2);Check(p.Ran.Count==2,"every time: "+p.Ran.Count);
    // Restarting over and over.
    for(int i=0;i<4;i++){Popup.There.Clear();await p.Go(3);Popup.There.Add("Spotify");await p.Go(1);}
    Check(p.Ran.Count<=4,"not faster than every ten seconds: "+p.Ran.Count);
}
{ // open already
    var p=Popup.Fresh("Spotify");await p.Every("whenever I open Spotify, mute");await p.Go(10);Check(p.Ran.Count==0,"an app that is open already doesn’t count");
}
{ // several things, one after the other, never while busy
    var p=Popup.Fresh();await p.Every("whenever I open OBS, open Discord and set the volume to 20");Check(p.Rules[0].App=="OBS Studio","the version isn’t said: "+p.Rules[0].App);
    p.Free=false;Popup.There.Add("OBS Studio");await p.Go(5);Check(p.Ran.Count==0 && p.Due==2,"not while they work");
    p.Free=true;await p.Go(1);Check(p.Ran is ["open Discord"],"the first");await p.Go(1);Check(p.Ran is ["open Discord","set the volume to 20"],"then the second");
}
{ // too late
    var p=Popup.Fresh();await p.Every("whenever I open Spotify, mute");p.Free=false;Popup.There.Add("Spotify");await p.Go(310);p.Free=true;await p.Go(5);
    Check(p.Ran.Count==0 && p.Told.Count==1 && p.Told[0].Contains("busy"),"after five minutes it is told, not done: "+string.Join("|",p.Told));
}
{ // closing
    var p=Popup.Fresh("Spotify");Has(await p.Every("every time I close Spotify, open Spotify"),"never stay closed","a circle");Check(p.Rules.Length==0,"no circle");
    await p.Every("every time I close Spotify, show the desktop");Popup.There.Clear();await p.Go(2);Check(p.Ran.Count==0,"wait and see");await p.Go(2);Check(p.Ran is ["show the desktop"],"closed: "+string.Join("|",p.Ran));
}
// ---- the question is never skipped
{
    var p=Popup.Fresh();Has(await p.Every("every time I open Spotify, set the volume to 100"),"I’ll ask you first each time","it says that it asks");
    for(int i=1;i<=3;i++){Popup.There.Add("Spotify");await p.Go(2);Check(p.Ran.Count==0 && p.Open?.Each?.Question.Contains("That is loud. Should I?")==true,$"asked, time {i}");p.Open=null;Popup.There.Clear();await p.Go(12);}
    p=Popup.Fresh();p.Navigate.IsChecked=false;Has(await p.Every("every time I open Spotify, mute"),"I’ll ask you first each time","automatic actions off");
    Popup.There.Add("Spotify");await p.Go(2);Check(p.Ran.Count==0 && p.Open?.Each?.Question=="Spotify opened. Should I mute?","it asks: "+p.Open?.Each?.Question);
    Check(await p.Open!.Each!.Run(CancellationToken.None)=="Did mute" && p.Ran is ["review"],"and a yes still needs the button");
    foreach(string act in new[]{"send Smith a message","delete my downloads","buy a coffee","close Discord","type hello","click Save","reply with thanks","open Discord and send hello","attach the budget file to the email","take a screenshot and attach it to my reply","read what I'm holding up","circle the search box","remember that my volume is 30","join the call","remind me to stretch","give me a timer for ten minutes"}){
        p=Popup.Fresh();Has(await p.Every($"every time I open Spotify, {act}"),"I set nothing up","never by itself: "+act);Check(p.Rules.Length==0 && p.Ran.Count==0,"nothing kept: "+act);
    }
    p=Popup.Fresh();p.Allow=false;Check(await p.Every("every time I open Spotify, mute",sound:true)==null && p.Rules.Length==0 && p.Reviews is ["From now on, every time Spotify opens, mute?"],"while something else plays it needs a click");
    p.Allow=true;Has(await p.Every("every time I open Spotify, mute",sound:true),"From now on","with the click");
}
{ // what it can't notice
    var p=Popup.Fresh();Has(await p.Every("every time I get an email, open Discord"),"I can’t notice that","an email");Has(await p.Every("every time I open Blender, mute"),"I don’t know an app called “Blender”","an app that isn’t there");Check(p.Rules.Length==0,"nothing kept");
    Has(await p.Every("every time I open Spotify, open Blender"),"I don’t know what “Blender” is","an app to open that isn’t there");
    Check(await p.Every("every time I open Spotify, dance around")==null && await p.Every("don't open Discord every time I open Spotify")==null,"other sentences go on");
    Popup.There.Add("Blender");Has(await p.Every("every time I open Blender, mute"),"From now on","an app that isn’t in the list but is open");
}
// ---- downloads
{
    var p=Popup.Fresh();var e=WatchEyes.Last;e.Files=[F("old.zip",5)];Has(await p.Every("whenever a download finishes, open the folder"),"every time a download is done, open the folder","downloads");
    await p.Go(10);Check(e.Did.Count==0,"an old file is no download");
    e.Files=[F("old.zip",5),F("b.crdownload",3)];await p.Go(6);Check(e.Did.Count==0,"it runs");
    e.Files=[F("old.zip",5),F("b.pdf",9)];await p.Go(10);Check(e.Did is ["folder /made-up/Downloads"],"the folder: "+string.Join("|",e.Did));
    e.Files=[..e.Files,F("c.crdownload",3)];await p.Go(20);e.Files=[F("old.zip",5),F("b.pdf",9),F("c.pdf",9)];await p.Go(20);Check(e.Did.Count==2,"the next one too: "+e.Did.Count);
    e.Files=[..e.Files,F("d.crdownload",3)];await p.Go(6);e.Files=e.Files.Where(f=>f.Name!="d.crdownload").ToList();await p.Go(20);Check(e.Did.Count==2 && p.Told.Count==0,"a cancelled one does nothing");
    p=Popup.Fresh();e=WatchEyes.Last;e.Files=null;Has(await p.Every("whenever a download finishes, tell me"),"can’t read your Downloads folder","no folder");Check(p.Rules.Length==0,"nothing kept");
    p=Popup.Fresh();e=WatchEyes.Last;await p.Every("whenever a download finishes, tell me");e.Files=[F("a.crdownload",3)];await p.Go(4);e.Files=[F("a.exe",3)];p.Free=false;await p.Go(10);Check(p.Told is ["The download is done."],"telling needs no pause: "+string.Join("|",p.Told));
    p=Popup.Fresh();e=WatchEyes.Last;Has(await p.Every("whenever a download finishes, open it"),"I’ll ask you first each time","a file never opens by itself");
    for(int i=1;i<=2;i++){
        string part=$"{i}p.crdownload",whole=$"{i}p.xlsm";e.Files=[..e.Files,F(part,3)];await p.Go(6);e.Files=[..e.Files.Where(f=>f.Name!=part),F(whole,3)];await p.Go(12);
        Check(e.Did.Count==0 && p.Open?.Each?.Question==$"The download is done. Open “{whole}”?",$"asked with its name, time {i}: {p.Open?.Each?.Question} {string.Join("|",e.Did)}");p.Open=null;
    }
    e.Files=[..e.Files,F("q.crdownload",3)];await p.Go(6);e.Files=[..e.Files.Where(f=>f.Name!="q.crdownload"),F("q.exe",3)];await p.Go(12);
    Has(p.Open?.Each==null?null:await p.Open.Each.Run(CancellationToken.None),"I only open documents","a program is never started, also after a yes");
}
// ---- the list, and ending it
{
    var p=Popup.Fresh();Has(await p.Every("what do you do every time?"),"Nothing","empty");Check(await p.Every("stop doing that")==null && await p.Every("stop doing that every time")==null,"without a rule the words go on");
    await p.Every("every time I open Spotify, mute");await p.Every("every time I open Discord, set the volume to 20");
    Has(await p.Every("what do you do every time?"),"Every time Spotify opens, mute.\nEvery time Discord opens, set the volume to 20.","the list");
    Has(await p.Every("every time I open Spotify, set the volume to 40"),"That replaces","told again");Check(p.Rules.Length==2,"still two");
    Has(await p.Every("stop doing that every time I open Discord"),"Discord opens","one of them");Check(p.Rules is [{App:"Spotify"}],"the other stays");
    Popup.There.Add("Discord");await p.Go(3);Check(p.Ran.Count==0,"it is over");
    p.Free=false;Popup.There.Add("Spotify");await p.Go(2);Check(p.Due==1,"waits");Has(await p.Every("stop doing that"),"I no longer do this","just made");p.Free=true;await p.Go(3);Check(p.Ran.Count==0 && p.Rules.Length==0 && !p.Runs,"also what was due");
    await p.Every("every time I open Paint, mute");await p.Go(200);Check(await p.Every("stop doing that")==null && p.Rules.Length==1,"later these words can mean something else");Has(await p.Every("stop doing that every time"),"Paint","the whole sentence always works");
    p.Shut();p=Popup.Fresh();await p.Every("every time I open Paint, mute");
    Check(await p.Every("don't do that",asked:Popup.nothingOpen with{Each=new("Should I attach it?",_=>Task.FromResult("")) })==null && p.Rules.Length==1,"a no to a question leaves the rule");
    Has(await p.Every("don't do that"),"I no longer do this","right after it was made");
    await p.Every("every time I open Paint, mute");await p.Every("open Spotify");Check(await p.Every("don't do that")==null && p.Rules.Length==1,"after another request it is about that one");await p.Every("stop doing that every time");
    for(int i=0;i<Popup.WheneverMost;i++){Popup.There.Add("App"+i);await p.Every($"every time I open App{i}, mute");}
    Has(await p.Every("every time I open Paint, mute"),"I already do 10","ten at most");Has(await p.Every("stop all automatic things"),"App9","all");Check(p.Rules.Length==0,"none");
}
// ---- after a restart: only when timers are kept too
{
    Popup.Home=Directory.CreateTempSubdirectory().FullName;string file=Path.Combine(Popup.Home,"every-time.bin");
    var p=Popup.Fresh();p.Load();await p.Every("every time I open Spotify, mute");Check(!File.Exists(file),"not kept unless they asked");
    p=Popup.Fresh();p.waitingFile.Enabled=true;p.Load();string? r=await p.Every("every time I open Spotify, mute");Check(r?.Contains("until Godview closes")==false && File.Exists(file) && !File.ReadAllText(file).Contains("Spotify"),"kept, and not readable");
    var q=Popup.Fresh();q.waitingFile.Enabled=true;q.Load();Check(q.Rules is [{App:"Spotify",Acts:["mute"]}] && q.Runs,"back after a restart");await q.Go(2);Popup.There.Add("Spotify");await q.Go(2);Check(q.Ran is ["mute"],"and it works");
    q.waitingFile.Enabled=false;q.Save();Check(!File.Exists(file),"switched off, it is deleted");
    q.waitingFile.Enabled=true;q.Save();await q.Every("stop doing that every time");Check(!File.Exists(file),"ended, it is deleted");
    File.WriteAllText(file,"nonsense");q=Popup.Fresh();q.waitingFile.Enabled=true;q.Load();Check(q.Rules.Length==0 && q.Told.Count==1,"a damaged file does nothing");Directory.Delete(Popup.Home,true);
}
foreach(string f in failed)Console.WriteLine("FAIL "+f);
Console.WriteLine($"{(failed.Count==0?"PASS":"FAILED")} {passed} passed, {failed.Count} failed");
return failed.Count==0?0:1;
