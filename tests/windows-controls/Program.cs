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
    ("brightness 30","brightness set 30"),("turn the brightness down to 20","brightness set 20"),("max brightness",""),("set brightness to max","brightness set 100"),
    ("dim the screen to 25%","brightness set 25"),("set all monitors brightness to 50","brightness set 50 all"),("set laptop screen brightness to 60","brightness set 60 laptop"),
    ("turn up the brightness","brightness change 10"),("turn the brightness down","brightness change -10"),("brightness up","brightness change 10"),
    ("make the screen darker","brightness change -10"),("make my monitor a bit brighter","brightness change 10"),("um, turn on bluetooth","bluetooth on 0"),("mind turning off the wifi","wifi off 0"),("make the screen a little brighter","brightness change 10"),("make my monitor brighter","brightness change 10"),("dim the screen","brightness change -10"),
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

WindowsControl Get(string text)=>WindowsControl.Parse(text,Number)!;
Check(Get("turn off wifi").Warning!=null && Get("turn off bluetooth").Warning!=null && Get("set brightness to 5").Warning!=null,"ask before cutting the person off");
Check(Get("turn on wifi").Warning==null && Get("set brightness to 40").Warning==null && Get("pause the music").Warning==null,"ordinary changes happen straight away");
Check(WindowsControl.YesNo("Yes, do it.")==true && WindowsControl.YesNo("no thanks")==false && WindowsControl.YesNo("turn on wifi")==null && WindowsControl.YesNo("yes but not now")==null,"a clear reply only");
foreach(var text in new[]{"turn off wifi","turn off bluetooth","set brightness to 5"})
    // The microphone can hear GODVIEW's own question. It must not contain an answer.
    Check(WindowsSettings.Words(Get(text).Warning!).Split(' ').All(w=>w is not("yes" or "yeah" or "sure" or "ok" or "okay" or "confirm" or "approve")),"question can't approve itself: "+text);
Console.WriteLine($"Windows control checks: {passed} passed.");
