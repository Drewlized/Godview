using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DrewOrbit;

// Runs the bar's real rules, and reads the source for captions that still ask for a repeat.
int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAILED: "+what);passed++;}
BarNow At(long time,int mode=1,bool live=true,bool standby=false,string health="Listening",bool starting=false)=>new(time,mode,live,standby,health,starting);

// A request from the first word to the end.
var bar=new BarStory();
Check(bar.Show(At(0),null) is {Kind:BarKind.Listening,Title:"Listening",Level:true},"the level shows while it listens");
bar.Hear("open",100);Check(bar.Show(At(120),null) is {Title:"open",Level:true,Tail:true},"the first word appears");
bar.Hear("open chrome",300);Check(bar.Show(At(320),null)?.Title=="open chrome","so does the next one");
bar.Hear("  ",350);Check(bar.Show(At(360),null)?.Title=="open chrome","an empty reading doesn't clear the words");
Check(bar.Show(At(300+BarStory.WordsMs),null)?.Title=="Listening","old words leave");
bar.Begin("Open Chrome.",false);Check(bar.Show(At(400,2),null) is {Kind:BarKind.Working,Title:"Doing it: open Chrome",Level:false},"then it says what it is doing");
Check(bar.Show(At(410,2,starting:true),null)?.Title=="My AI is starting","a slow start is named");
bar.Hear("stop",500);Check(bar.Show(At(510,2),null)?.Title=="stop","words during a task show too");
// A slow PC must not look like one that hears nothing.
Check(bar.Slow(400+BarStory.SlowMs-1,null,0,true)==null,"the first seconds need no extra line");
Check(bar.Slow(400+BarStory.SlowMs,null,0,true)=="This takes a while. Say “stop” to end it" && bar.Slow(400+BarStory.SlowMs,null,0,false)=="This takes a while. Esc ends it","then it says how to end it");
Check(bar.Slow(1000,"open Notepad",0,true)=="Next: “open Notepad”" && bar.Slow(1000,"open Notepad",2,true)=="Next: “open Notepad”, and 2 more","what was said meanwhile stays in view");
bar.Answer("Opened Chrome.",900,true);Check(bar.Slow(99999,"open Notepad",0,true)==null,"and it goes with the task");
Check(bar.Show(At(910),null) is {Kind:BarKind.Done,Title:"Done"},"then Done");
Check(bar.Show(At(900+BarStory.DoneMs),null)?.Title=="Listening","and it listens again");
bar.Begin("my password is x",true);Check(bar.Show(At(1,2),null)?.Title=="Doing it","private words stay off the bar");
bar.End();Check(!bar.Working && bar.Show(At(2,0,live:false),null)==null,"with the microphone off the bar is as before");
bar.Begin("I need a timer",false);Check(bar.Show(At(1,2),null)?.Title=="Doing it: I need a timer","I stays I");
bar.Begin("YouTube please",false);Check(bar.Show(At(1,2),null)?.Title=="Doing it: YouTube please","a name like YouTube keeps its form");

// "Done" needs proof, or something GODVIEW reads back by itself.
foreach(var text in new[]{"Copied.","Copied the text at your pointer.","Copied your words."})
    Check(BarStory.Ending(text)==(BarKind.Done,"Done"),"read back: "+text);
foreach(var text in new[]{"I clicked Save, and it was saved.","Opened Notepad."})
    Check(BarStory.Ending(text,true)==(BarKind.Done,"Done"),"seen: "+text);
foreach(var (text,title) in new[]{("Opened Notepad.","Opened Notepad"),("Clicked Save.","Clicked Save"),("Opening Notepad.","Opening Notepad"),("Turned the volume up.","Turned the volume up"),("Done.","Windows got the command"),("I clicked Save.","I clicked Save")})
    Check(BarStory.Ending(text)==(BarKind.Said,title),"no proof, own words: "+text);
foreach(var (text,title) in new[]{("Clicked Save, but nothing visible changed.","Nothing visible changed"),("Moved 2 of 3 files.","Moved 2 of 3 files"),("Closed 1 window. 2 could not be closed.","2 could not be closed"),
    ("Turned on Wi-Fi. It is not connected yet.","It is not connected yet"),("Changed nothing.","Changed nothing"),("Selected text is empty.","Selected text is empty"),("Opened Chrome. I couldn’t confirm it.","I couldn’t confirm it"),
    ("I clicked Save. I can’t confirm it was saved.","I can’t confirm it was saved"),("Clicked Save, but I couldn’t confirm it.","I couldn’t confirm it")})
    foreach(bool seen in new[]{false,true})Check(BarStory.Ending(text,seen)==(BarKind.Problem,title),"the doubt shows: "+text);
foreach(var text in new[]{"Stopped · The control is covered.","I couldn’t find that button.","No action taken.","Couldn't open source.","That took too long","I sent the browser request once but couldn’t verify the result. I didn’t repeat it."})
    Check(BarStory.Ending(text)?.Item1==BarKind.Problem,"not done: "+text);
foreach(var text in new[]{"Dinner is at seven.","Speed is distance over time.","Based on the page, it costs $5.","Which window do you mean?","Thinking…","","Playing chess is a good way to train your memory."})
    Check(BarStory.Ending(text)==null,"just an answer: "+text);
var quietEnd=new BarStory();quietEnd.Answer("Typed hunter2.",0,false,true);Check(quietEnd.Show(At(1),null)?.Title=="I tried that","a private request ends without its words");
foreach(var text in new[]{"my pin is 4821","my code is four eight two one","the door code is nine","type passcode","my bank pin","four eight two one"})Check(BarStory.Private(text),"private: "+text);
foreach(var text in new[]{"pin Chrome to the taskbar","open VS Code","open the second tab","set a timer for twenty five minutes","volume fifteen","go to monitor two","open report 2026"})Check(!BarStory.Private(text),"not private: "+text);

// Only the app's own read-back counts as done. A longer sentence of the model is a claim.
foreach(var text in new[]{"Copied the files to D.","Copied your address to the form."})Check(BarStory.Ending(text)?.Item1==BarKind.Said,"a claim, not done: "+text);
foreach(var text in new[]{"Opened Still Life.","Opened But I'm a Cheerleader."})Check(BarStory.Ending(text)?.Item1==BarKind.Said && BarStory.Ending(text,true)==(BarKind.Done,"Done"),"a name is no doubt: "+text);
Check(BarStory.Ending("Opened Chrome. Nothing else changed.",true)?.Item1==BarKind.Problem,"a doubt at the start of a sentence counts");

// Words come in calmly.
{
    var b=new BarStory();string? Bar(long at)=>b.Show(At(at),null)?.Title;
    b.Hear("Open",0);b.Hear("Open the",300);b.Hear("Open the spotty",600);
    Check(Bar(610)=="Open the spotty" && b.Edits==0,"new words join at once");
    b.Hear("Open the Spotify app",900);Check(Bar(910)=="Open the spotty","one different reading changes nothing");
    b.Hear("Open the Spotify app and",1200);Check(Bar(1210)=="Open the Spotify app and" && b.Edits==1,"two that agree do, once");
    b.Hear("Open the Spotify app, and play",1500);Check(Bar(1510)=="Open the Spotify app, and play" && b.Edits==1,"commas and capitals are no change");
    b.Hear("Hope in this body",1800);b.Hear("Open the Spotify app and play music",2100);
    Check(Bar(2110)=="Open the Spotify app and play music" && b.Edits==1,"one wrong reading in between never shows");
    b.Hear("Open the Spotify app",2400);Check(Bar(2410)=="Open the Spotify app and play music","a shorter reading waits too");
    b.Hear("Open the Spotify app",2700);Check(Bar(2710)=="Open the Spotify app","until it comes twice");
    b.Hear("Open Spotify and play jazz",3000,true,true);Check(Bar(3010)=="Open Spotify and play jazz" && b.Edits==3,"the whole sentence is final");
    b.Hear("Close",3300,true);Check(Bar(3310)=="Close" && b.Edits==3,"the next sentence starts fresh");
    b.Hear("",3400,true);Check(Bar(3410)=="Listening","no words after all: nothing wrong stays");
    b.Hear("close it",3500);b.Hear("",3600);Check(Bar(3610)=="close it","silence from the quick reader removes nothing");
    b.Hear("What",3600+BarStory.WordsMs,true);Check(Bar(3610+BarStory.WordsMs)=="What","after a while a new sentence starts");
    // The careful reader shows only what it read twice, so its words need no third reading.
    b=new();b.Hear("In store",0,true);b.Hear("Install Audacity",300,true);Check(Bar(310)=="Install Audacity" && b.Edits==1,"the careful reader corrects at once");
    b.Hear("Install",600,true);Check(Bar(610)=="Install Audacity" && b.Edits==1,"and takes nothing away while it isn't sure of the rest");
    b.Why(HearReason.QueueFull,"x",9000);Check(b.Show(At(9010,4),null)==null,"a reason never covers a question");
}

// Every reason: short, plain, and never a request to repeat.
foreach(var reason in Enum.GetValues<HearReason>()){
    string text=BarStory.Text(reason);
    Check(text.Length is >5 and <=42 && !text.EndsWith('.') && !Regex.IsMatch(text,@"(?i)repeat|again|try|please"),"reason: "+reason);
    Check(reason==HearReason.Unclear || text!=BarStory.Text(HearReason.Unclear),"own words for "+reason);
    var b=new BarStory();b.Hear("close the tab",0);b.Why(reason,"close the tab",10);
    bool sure=reason is not (HearReason.Unsure or HearReason.NoWords or HearReason.ReadingsDiffer or HearReason.CheckFailed or HearReason.NotSpeech or HearReason.TooShort);
    Check(b.Show(At(20),null)?.Title==text && b.Heard==(sure?"I heard “close the tab”":null),"it shows "+reason+", and quotes only words that are sure");
    Check(b.Show(At(10+BarStory.ReasonMs),null)?.Title=="Listening",reason+" leaves by itself");
}
var why=new BarStory();why.Why(HearReason.TooQuiet,null,0);Check(why.Heard==null,"no made-up words");
why.Hear("open",50);Check(why.Show(At(60),null)?.Title=="open","new words replace an old reason");
why.Why(HearReason.QueueFull,new string('a',200),100);Check(why.Heard!.Length<90,"long words are cut");
why=new();why.Begin("open chrome",false);why.Why(HearReason.AlreadyDoing,"open chrome",0);
Check(why.Show(At(10,2),null)?.Title=="Already doing that" && why.Show(At(2100,2),null)?.Title=="Doing it: open chrome","a second request keeps the task on the bar");

// Noise in the room stays calm.
var room=new BarStory();room.Why(HearReason.NotSpeech,null,1000);
Check(room.Show(At(1100),null)?.Title=="That was background sound" && room.Show(At(1000+BarStory.AmbientMs),null)?.Title=="Listening","noise shows briefly");
room.Why(HearReason.NotSpeech,null,5000);Check(room.Show(At(5100),null)?.Title=="Listening","and not again right away");
room.Why(HearReason.NotSpeech,null,1000+BarStory.AmbientEveryMs);Check(room.Show(At(1100+BarStory.AmbientEveryMs),null)?.Kind==BarKind.Problem,"later it may");
room=new();room.Answer("Opened Chrome.",0,true);room.Why(HearReason.TooShort,null,100);Check(room.Show(At(200),null)?.Title=="Done","noise never covers Done");
room.Why(HearReason.SoundedLikeMe,"dinner is at seven",300);Check(room.Show(At(400),null)?.Title==BarStory.Text(HearReason.SoundedLikeMe),"heard words always show");

var secret=new BarStory();secret.Hear("my password",0);secret.HearPrivate();
Check(secret.Show(At(100),null) is {Title:"Listening",Level:true},"private words leave the bar, the level stays");
// Too loud is a setting to change. It waits for a quiet moment.
var loud=new BarStory();loud.Begin("open Chrome",false);
Check(loud.Loud(1000) && !loud.Loud(1001),"too loud is noted once");
Check(loud.Show(At(1100,mode:2),null)?.Title=="Doing it: open Chrome","too loud doesn't cover the work");
loud.Answer("Opened Chrome.",1200,true);Check(loud.Show(At(1300),null)?.Title=="Done","nor Done");
Check(loud.Show(At(1200+BarStory.DoneMs),null)?.Title==BarStory.Text(HearReason.TooLoud),"then it shows");
loud.Hear("new tab",3000);Check(loud.Show(At(3100),null)?.Title=="new tab","new words come first");
Check(!loud.Loud(60000),"and it stays away for a while");
Check(new BarStory().Show(At(0,health:"Getting ready"),null) is {Title:"Getting ready",Kind:BarKind.Setup},"getting ready is no problem");

// The microphone itself.
foreach(var (health,text) in new[]{("Starting mic","Getting ready"),("Mic stalled","The microphone stopped"),("Low input","No sound from the microphone")})
    Check(new BarStory().Show(At(0,health:health),null) is {Level:false} v && v.Title==text,health);
var gate=new BarStory();gate.Hear("open Chrome",1000);
Check(gate.Show(At(60000,health:"Low input"),null) is {Kind:BarKind.Listening,Title:"Listening"},"silence between sentences is no problem");
Check(gate.Show(At(302000,health:"Low input"),null)?.Title=="No sound from the microphone","but five silent minutes are news");
var hidden=new BarStory();hidden.Understood(1000);hidden.HearPrivate();
Check(hidden.Show(At(60000,health:"Low input"),null)?.Title=="Listening","also when the words were not shown");
Check(new BarStory().Show(At(0,standby:true),null)==null && new BarStory().Show(At(0,4),null)==null && new BarStory().Show(At(0,3),null)==null,"standby, questions and speaking keep their own title");
Check(BarStory.Microphone(unchecked((int)0x8889000A),"")==HearReason.MicrophoneInUse && BarStory.Microphone(0,"AlreadyAllocated calling waveInOpen")==HearReason.MicrophoneInUse,"in use");
Check(BarStory.Microphone(unchecked((int)0x80070005),"")==HearReason.MicrophoneBlocked && BarStory.Microphone(0,"Selected microphone moved or disconnected.")==HearReason.MicrophoneLost && BarStory.Microphone(0,"No microphone packets received.")==null,"blocked, unplugged, unknown");

// Long sentences keep the newest words.
double Width(string s)=>s.Length*7;
string tail=BarStory.Tail("move the browser to my left screen and make it smaller",140,Width);
Check(tail.StartsWith('…') && tail.EndsWith("make it smaller") && Width(tail)<=140,"newest words stay: "+tail);
Check(BarStory.Tail("open chrome",140,Width)=="open chrome" && BarStory.Tail(new string('x',90),140,Width).Length==90,"short text and one long word are left alone");

// The level.
var meter=new HearMeter();
for(int i=0;i<30;i++)Check(!meter.Step(i*33),"silence draws nothing");
meter.Offer(.8f);for(int i=30;i<36;i++)meter.Step(i*33);
Check(meter.Bars.Max()>.7,"a voice raises it within 200 ms: "+meter.Bars.Max());
meter.Offer(0);for(int i=36;i<90;i++)meter.Step(i*33);
Check(meter.Bars.All(b=>b==HearMeter.Rest) && !meter.Step(90*33),"it falls back and rests");
meter.Offer(float.NaN);meter.Step(3100);meter.Offer(9);for(int i=0;i<40;i++)meter.Step(3200+i*33);
Check(meter.Bars.All(b=>b is >=HearMeter.Rest and <=1),"bad readings stay inside the bar");

// The download, from the messages that setup sends today, in three number styles.
foreach(var culture in new[]{"en-US","de-DE","fr-FR"}){
    CultureInfo.CurrentCulture=new(culture);
    long mib=1048576,runtime=30*mib,small=2813*mib,big=13421*mib;
    var tally=new SetupTally([runtime,small,big]);
    string M(int step,string name,string stage,string file,long a,long b)=>$"{step}/3 · {name} · {stage} {file} · {a/1048576d:N0} / {b/1048576d:N0} MiB";
    tally.Read("1/3 · Windows runtime · Checking files…",0);Check(tally.Done==0,"starts at nothing");
    tally.Read(M(1,"Windows runtime","Verifying","runtime.zip",30*mib,30*mib),100);
    tally.Read("2/3 · 4B · Checking files…",200);Check(tally.Done==runtime,"a finished step counts, even one that was already here");
    for(int i=0;i<=20;i++)tally.Read(M(2,"4B","Downloading","model-4B.gguf",i*20*mib,2381*mib),1000+i*500);
    Check(tally.Done==runtime+400*mib && Math.Abs(tally.Speed-40*mib)<3*mib,$"{culture}: speed {tally.Speed/1e6:F1}");
    Check(tally.Title=="Setting up my AI: 2%" && tally.Line.EndsWith("7 min left"),culture+": "+tally.Title+" | "+tally.Line);
    tally.Read(M(2,"4B","Verifying","model-4B.gguf",16*mib,2381*mib),12000);Check(tally.Line.EndsWith("checking the files") && tally.Done==runtime+2381*mib,"checking: "+tally.Line);
    tally.Read(M(2,"4B","Downloading","vision-4B.gguf",0,432*mib),12100);Check(tally.Done==runtime+2381*mib,"the next file adds to the first");
    tally.Read("3/3 · 27B · Checking files…",13000);Check(tally.Done==runtime+small,"never less than the finished steps");
    tally.Read("nonsense",13100);Check(tally.Done==runtime+small,"other text changes nothing");
}
{
    // The faster downloader's own line.
    CultureInfo.CurrentCulture=new("de-DE");
    var tally=new SetupTally([31_000_000,2_950_000_000,14_070_000_000]);
    tally.Read("3/3 · 27B · Downloading · 2.10 of 14.07 GB · 8.0 MB/s · about 25 min left",0);
    CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
    Check(tally.Done==5_081_000_000 && tally.Line=="5.1 of 17.1 GB, 8 MB/s, 25 min left",tally.Line);
    tally.Read("3/3 · 27B · Verifying model-27B.gguf · 1.00 of 13.15 GB",500);Check(tally.Done==5_081_000_000 && tally.Line.EndsWith("checking the files"),"checking keeps the amount");
    tally.Read("3/3 · 27B · Reconnecting · 2.10 of 14.07 GB",900);Check(tally.Line.EndsWith("waiting for the server"),"a lost line is named");
}
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
Check(SetupTally.Describe(2_500_000_000,17_000_000_000,32e6,false)=="2.5 of 17.0 GB, 32 MB/s, 8 min left","the line");
Check(SetupTally.Describe(1,17_000_000_000,600e3,false).EndsWith("600 KB/s, about 8 hours left"),"slow");
Check(SetupTally.Describe(1,2,0,false).EndsWith("waiting for the server"),"stalled");
Check(SetupTally.Percent(5,5)==99,"100% only comes with “ready”");

// The source.
string src=Path.Combine(Path.GetDirectoryName(Here())!,"..","..","src");
string All(string f)=>File.ReadAllText(Path.Combine(src,f));
foreach(var file in new[]{"SpeechCompletion.cs","NoiseRecovery.cs","BarStory.cs","ListeningBar.cs"})
    Check(!Regex.IsMatch(All(file),@"(?i)""[^""\n]*\bplease (?:repeat|say)\b"),file+" never asks for a repeat");
Check(Regex.Matches(All("ListeningBar.cs"),@"new DispatcherTimer|meterTimer=new").Count==1 && All("ListeningBar.cs").Contains("if(!on){meterTimer?.Stop()"),"one timer, and it stops with the level");
Check(Regex.IsMatch(All("Live.cs"),@"SyncCard\(\);\s+TellBar\([^;]*\);\s+\}\s+void Caption"),"the bar is told last");
Console.WriteLine($"{passed} checks passed");
static string Here([CallerFilePath] string path="")=>path;
