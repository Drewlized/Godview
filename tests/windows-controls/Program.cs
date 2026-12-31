using System.Text.RegularExpressions;
using DrewOrbit;

// Pure checks of what a request means. No radio, screen or player is touched.
int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception("FAIL "+name);
    Console.WriteLine("PASS "+name);passed++;
}
// A small stand-in for Actions.SpokenNumber.
int? Number(string s)=>int.TryParse(s,out int n)?n:s switch{"forty"=>40,"ten"=>10,"seventy five"=>75,"one hundred"=>100,_=>null};
string Read(string text)=>WindowsControl.Parse(text,Number) is {} c?$"{c.Kind} {c.Action} {c.Amount} {c.Scope}".Trim():"";
foreach(var (text,meaning) in new[]{
    ("turn off wifi","wifi off 0"),("turn off the Wi-Fi","wifi off 0"),("turn my wi fi back on","wifi on 0"),("switch bluetooth on","bluetooth on 0"),
    ("disable bluetooth","bluetooth off 0"),("enable wifi","wifi on 0"),("bluetooth on","bluetooth on 0"),("is my wifi on?","wifi read 0"),("is bluetooth turned off","bluetooth read 0"),
    ("set brightness to 40%","brightness set 40"),("set the brightness to forty percent","brightness set 40"),("set screen brightness to 75","brightness set 75"),
    ("brightness 30","brightness set 30"),("turn the brightness down to 20","brightness set 20"),("max brightness","brightness set 100"),("set brightness to max","brightness set 100"),
    ("dim the screen to 25%","brightness set 25"),("set all monitors brightness to 50","brightness set 50 all"),("set laptop screen brightness to 60","brightness set 60 laptop"),
    ("turn up the brightness","brightness change 10"),("turn the brightness down","brightness change -10"),("brightness up","brightness change 10"),
    ("make the screen darker","brightness change -10"),("make my monitor a bit brighter","brightness change 5"),("um, turn on bluetooth","bluetooth on 0"),("mind turning off the wifi","wifi off 0"),("make the screen a little brighter","brightness change 5"),("make my monitor brighter","brightness change 10"),("dim the screen","brightness change -10"),
    ("lower the brightness by 30%","brightness change -30"),("what's the brightness","brightness read 0"),("increase all screens brightness","brightness change 10 all"),
    ("pause the music","media pause 0"),("stop the music","media pause 0"),("pause spotify","media pause 0 spotify"),("resume the music on spotify","media play 0 spotify"),
    ("play music","media play 0"),("next song","media next 0"),("skip this song","media next 0"),("play the previous track","media previous 0"),
    ("what song is this?","media read 0"),("what's playing","media read 0"),("what's playing on spotify","media read 0 spotify")})
    Check(Read(text)==meaning,$"{text} -> {meaning} (was '{Read(text)}')");
foreach(var text in new[]{
    "don't turn off wifi","how do i turn off wifi","turn off wifi in ten minutes","turn off wifi and bluetooth","if it rains turn off wifi","open wifi settings","turn off the lights",
    "set the brightness slider to 40","set brightness to 140","set brightness to -5","set brightness to 5.5","brightness settings","set youtube brightness to 40","increase brightness by 0",
    "pause","play","next","play spotify","open spotify","play despacito","play the next video","pause the video","stop","stop spotify","play music by queen","mute the music",
    "turn down the music","why is the brightness so low","set volume to 40","\"turn off wifi\"","is the brightness of the sun high"})
    Check(Read(text)=="","left alone: "+text+" (was '"+Read(text)+"')");

foreach(var (text,meaning) in new[]{
    ("replay","media replay 0"),("Will you replay please.","media replay 0"),("replay this song","media replay 0"),("replay it from the beginning","media replay 0"),("restart the song","media replay 0"),("start this song over","media replay 0"),
    ("play it from the beginning","media replay 0"),("go back to the start of the episode","media replay 0"),("start over the podcast","media replay 0"),
    ("restart",""),("start over",""),("can you start over please",""),("restart it",""),("restart this",""),("restart the computer",""),("replay the last message",""),("replay what you said",""),("go to the beginning",""),
    ("resume the two towers","media play 0  the two towers"),("resume born to run","media play 0  born to run"),("resume harry potter book 5","media play 0  harry potter book 5"),
    ("resume",""),("resume it",""),("resume the video",""),("resume my download",""),("resume where I left off",""),("resume playing","")}){
    string got=WindowsControl.Parse(Regex.Replace(text,"(?i)^(?:will|can) you ",""),Number) is {} c?$"{c.Kind} {c.Action} {c.Amount} {c.Scope} {c.Title}".Trim():"";
    Check(got==meaning,$"{text} -> {meaning} (was '{got}')");
}
foreach(var (said,title,fits) in new[]{("born to run","Born to Run by Bruce Springsteen",true),("harry potter book 5","Harry Potter and the Order of the Phoenix",true),("the two towers","The Lord of the Rings: The Two Towers",true),
    ("born to run","Thunder Road by Bruce Springsteen",false),("the book","The Book of Love",false),("my essay","My Way by Frank Sinatra",false),("harry potter book 5","",false),("two","Two Hearts",true)})
    Check(WindowsControl.Fits(said,title)==fits,$"“{said}” {(fits?"is":"is not")} “{title}”");

WindowsControl Get(string text)=>WindowsControl.Parse(text,Number)!;
Check(Get("turn off wifi").Warning!=null && Get("turn off bluetooth").Warning!=null && Get("set brightness to 5").Warning!=null,"ask before cutting the person off");
Check(Get("turn on wifi").Warning==null && Get("set brightness to 40").Warning==null && Get("pause the music").Warning==null,"ordinary changes happen straight away");
Check(WindowsControl.YesNo("Yes, do it.")==true && WindowsControl.YesNo("no thanks")==false && WindowsControl.YesNo("turn on wifi")==null && WindowsControl.YesNo("yes but not now")==null,"a clear reply only");
// A plain yes or no in other everyday words is still the answer. Otherwise the question would close and the
// words would go on as a new request.
foreach(var yes in new[]{"Of course.","Yes, of course.","Absolutely.","Yes, absolutely.","Definitely.","Certainly.","Please do.","Yes, please do.","Go for it.",
    "Yeah, do it.","Yeah, go ahead.","Sure, go ahead.","Sure thing.","Yeah, sure.","Correct.","Exactly.","For sure.","That's right.","Yes, that's right.","Yes, yes.","Do it, please.","Please go ahead.","Okay, yes.","Um, yes.","Sure, thanks."})
    Check(WindowsControl.YesNo(yes)==true,"a yes in other words: "+yes);
foreach(var no in new[]{"Forget it.","No way.","Not yet.","Not right now.","No, no.","No, not now.","Absolutely not.","Definitely not.","Certainly not.","Of course not.",
    "Leave it alone.","Leave it open.","Keep it.","Keep it on.","Not really.","I don't.","No, I don't.","No, leave it.","Oh, no thanks."})
    Check(WindowsControl.YesNo(no)==false,"a no in other words: "+no);
// "Okay" only says the question was heard. A reply with anything more in it is a request of its own.
foreach(var other in new[]{"Okay.","Alright.","Right.","What?","Hmm.","Of course, but mute it first.","Absolutely everything.","Do it again.","Not that one.","No way to tell.",
    "Forget it and open Notepad.","Definitely the second one.","Go for a walk.","Please do the other one.","Yes or no?","Not yet done.","Leave it to me.",
    "Keep it up.","Yes, keep it.","Yeah, no.","Sure, but later.","Exactly ten.","Correct the spelling.","I do it myself.","Uh-huh.","Mm-hmm."})
    Check(WindowsControl.YesNo(other)==null,"not an answer: "+other);
foreach(var text in new[]{"turn off wifi","turn off bluetooth","set brightness to 5"})
    // The microphone can hear GODVIEW's own question. It must not contain an answer.
    Check(WindowsSettings.Words(Get(text).Warning!).Split(' ').All(w=>w is not("yes" or "yeah" or "sure" or "ok" or "okay" or "confirm" or "approve")),"question can't approve itself: "+text);
Console.WriteLine($"Windows control checks: {passed} passed.");
