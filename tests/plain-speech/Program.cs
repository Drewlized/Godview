// Runs on any system: dotnet run --project tests/plain-speech
using DrewOrbit;
string[] names=["Google Chrome","Microsoft Edge","Notepad","Calculator","Paint","File Explorer","Spotify","Discord","Downloads","Documents","Settings","Word","YouTube","Wikipedia","Google","Gmail","Reddit"];
string? Name(string s)=>s.ToLowerInvariant() switch{"chrome"=>"Google Chrome","edge"=>"Microsoft Edge",var k=>names.FirstOrDefault(n=>n.Replace(" ","").Equals(k.Replace(" ",""),StringComparison.OrdinalIgnoreCase))};
if(args is ["--show",var file]){
    foreach(var l in File.ReadLines(file).Where(l=>l.Length>0 && l[0]!='#')){
        var c=l.Split('\t');if(args.Length>0 && int.Parse(c[0])%3==0)continue;
        Console.WriteLine($"{c[0]} {c[1]} | {c[2]} | want {c[3]} | {(PlainSpeech.Restart(c[2],Name) is var t && PlainSpeech.Read(t,Name) is {} r?string.Join(" + ",r):PlainSpeech.Remark(t)?"(remark)":t==c[2]?"-":"~ "+t)}");
    }
    return 0;
}

int failed=0,count=0;
void Check(bool ok,string what){count++;if(!ok){failed++;Console.WriteLine("FAIL "+what);}}
string Said(string s){var t=PlainSpeech.Restart(s,Name);return PlainSpeech.Read(t,Name) is {} r?string.Join(" + ",r):t==s?"":t;}
void Finds(string s,string want)=>Check(Said(s).TrimEnd('.','!','?').Equals(want,StringComparison.OrdinalIgnoreCase),$"“{s}”: wanted “{want}”, got “{Said(s)}”");
// Stays as it was said, so the rules and the model see every word.
void Leaves(string s)=>Check(Said(s)=="",$"“{s}” was changed to “{Said(s)}”");

Finds("um, can you, like, open Chrome real quick, bro?","open Google Chrome");
Finds("go to, go to the third tab","go to the third tab");
Finds("set the volume to, to twenty five","set the volume to twenty five");
Finds("open the, uh, open Paint","open Paint");
Finds("I'm bored, so open YouTube","open YouTube");
Finds("I need to write something down so open Notepad","open Notepad");
Finds("I gotta do some math real quick so open the calculator","open Calculator");
Finds("scroll down because I want to read the rest of it","scroll down");
Finds("turn the volume down and then open Spotify","turn the volume down + open Spotify");
Finds("open Notepad. What did you say, babe?","open Notepad");
Finds("turn it down. Sorry, I was talking to my computer.","turn the volume down");
Finds("okay, pause the music, please","pause the music");
Finds("close this tap","close this tab");
Finds("open crome","open Google Chrome");
Finds("search on YouTube for how to play chess","search YouTube for how to play chess");
Finds("look up cat videos on YouTube","search YouTube for cat videos");
Finds("search for how to use Google on YouTube","search YouTube for how to use Google");
Finds("open Word, no, I'm sorry, Notepad","open Word, no, Notepad");
Finds("search Google for hotels in Rome, no, on YouTube","search YouTube for hotels in Rome");

foreach(var s in new[]{
    // Someone else's words, another time, a condition, a question, a refusal.
    "he said, open Chrome","my mom said turn it down","Simon says, scroll down","the sign says close this tab","when I'm done, close this tab","if it crashes, open Notepad",
    "tomorrow, open Chrome","open Chrome tomorrow","remind me to open Chrome","don't open Chrome","please don't close this tab","I don't want you to open Chrome","never mute it","should I open Edge?",
    "why did you open Chrome?","do you know how to open Paint?","open Chrome?","maybe I should open YouTube","before you open Chrome, wait",
    // The rest matters: another request, or a request taken back.
    "open Notepad. Type buy milk.","open Notepad and type buy milk","open Chrome. Close Spotify.","close this tab, not that one","open Chrome, but not yet","open Paint, my bad, Calculator","turn it up. No, stop.",
    "open Chrome. Wait.","open Chrome. Actually, never mind.","open Edge and close this tab","open the door","open pandora's box","close the window","delete this file so I can start again","mute that","mute the video",
    // Text to write or to look up is never edited.
    "type um, open Chrome","type hello, hello there","write so, I was thinking, open the door","say go to, go to the third tab","search YouTube for open Chrome",
    "google Chrome themes","google maps","search \"on YouTube for cats\"","send I'm bored, so open YouTube","google why is the sky blue",
    "search for please please me","turn off the Wi-Fi","delete it","shut down the computer"})Leaves(s);

foreach(var s in new[]{"hey Sam, come look at this","turn off the oven, please","can you open the door for me, honey?","pass me the remote, bro","close your eyes, it's a surprise","tell him to scroll down on his phone",
    "I love how fast Chrome opens","you already opened Notepad","not now, I'm thinking","in the video they say go to the second tab","Chrome is so slow today","uh huh, yeah, okay"})Check(PlainSpeech.Remark(s),"a remark: "+s);
foreach(var s in new[]{"open Chrome","close the window","turn off the light","it's too loud","I can't hear anything","the mouse is so slow","the text is so small","yes","okay","go back","go to the last page","search for door handles","I need somewhere to jot this down",
    "open the door game","I want to watch something","hey Godview, open Chrome","can you hear me","look at this","give me the weather"})Check(!PlainSpeech.Remark(s),"not a remark: "+s);

// Found in review: words that take the request back, someone else's words, and titles.
foreach(var s in new[]{"close this tab, I guess not","close this tab, I don't think so","close this tab, I'm joking","close this tab, I still need it","close this tab, I'm not done with it","close this tab, I take that back","Close this tab. Not.",
    "press enter, I'm not sure","select all, I'm not sure","press enter, it's too early","close this tab because that would be stupid","Close this tab. That's what she wants.","Close this tab. Ha, got you.",
    "she's like, close this tab","the guy on TV goes, open Chrome","my mom always yells, turn it down","He shouted. Close this tab.","The guy goes. Mute it.","the next step is, press enter","I can't, close this tab","I refuse to, close this tab","The instructions are simple. Press enter.",
    "google how to say please","search YouTube for some nights","search Google for thank you","search Google for like a virgin"})Leaves(s);
Finds("search YouTube for some lofi beats","search YouTube for lofi beats");
Finds("close this tab, I'm done with it","close this tab");
Finds("search Google for pasta please","search Google for pasta");
// Recognizers drop the comma of "No, Edge". Without it the words still correct what was just asked.
string Next(string said,string prior){var t=SpokenRepair.Resolve(PlainSpeech.Restart(said,Name),prior,false,false);return t.Kind==SpokenRepair.Kind.Replace?t.Text.ToLowerInvariant():"";}
foreach(var (s,want) in new[]{("No edge.","open edge"),("no notepad please","open notepad"),("nope calculator","open calculator"),("no I meant edge","open edge"),("no open edge","open edge"),("no turn it down","turn it down"),("no way",""),("no music",""),("no problem",""),("no idea",""),("no close this tab","")})Check(Next(s,"open Chrome")==want,$"after “open Chrome”, “{s}”: wanted “{want}”, got “{Next(s,"open Chrome")}”");
foreach(var s in new[]{"not now, quit","not now, close it","this was a nice, no, forget about it","that was funny, no, not that one","not now, open Chrome"})Check(!PlainSpeech.Remark(s),"the end is more than a remark: "+s);
// A reason, a thought or somebody's words around a request that can lose work.
foreach(var s in new[]{"press enter because the page says so","close this tab because he said so","select all because the instructions say so","close this tab since I'm finished but keep it open","press enter because I said so","close this tab because it's boring","close this tab since you keep asking","the page is long so close this tab","we should close this tab","maybe we should close this tab","you could press enter","I have to press enter","I need to close this tab","time to close this tab","they go, open YouTube","she's screaming, turn it down","close that tab","mute it, he sang","open Chrome, my ass","open Chrome, that'd be the day","open YouTube because he told me","I'm done, don't, press enter","I'm finished, don't. Close this tab.","I'm done, please don't, undo that","I'm done but wait, close this tab","I've read that you can, press enter","now you can press enter","then you can press enter","you can just press enter"})Leaves(s);
foreach(var (s,want) in new[]{("could you press enter","press enter"),("I want you to close this tab","close this tab"),("close this tab because I'm done","close this tab"),("You can close this tab, I already read it","close this tab"),("I'm done, close this tab","close this tab"),("I'm done so close this tab","close this tab"),("scroll down because I want to read the rest","scroll down"),("we should open YouTube","open YouTube"),("my eyes hurt so turn the brightness to twenty","set the brightness to twenty")})Finds(s,want);
foreach(var s in new[]{"I might, no, stop","not now, stop","I hate that, no, stop","this was so weird, never mind","you already opened it, no, cancel","open the door, no wait, stop","Chrome is so slow, forget it","not now, no, stop it"})Check(!PlainSpeech.Remark(s),"a stop inside a remark: "+s);

Console.WriteLine($"{count-failed} of {count} passed");
return failed==0?0:1;
