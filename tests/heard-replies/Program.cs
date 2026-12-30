using System.Reflection;

// Usage: HeardReplies <published app folder>
// Replies to an open question, read by the compiled application. No window, sound or input is used.
int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
var rules=Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0],"DrewOrbit.dll"))).GetType("DrewOrbit.HeardRequest",true)!;
bool Ask(string name,params object[] a)=>rules.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic) is { } m && (bool)m.Invoke(null,a)!;

foreach(string text in new[]{"don't close it","Don’t close it.","No no, don't close it.","wait, do not delete that","I said don't close Chrome","never remove this","please don't you dare close it","oh no, don't close it",
    "I don't want it closed","hold on, don't delete the file","don't empty the recycle bin",
    "don't exit this window","don't quit Spotify","no, don't dismiss it","please don't shut it","don't clear my history"})
    Check(Ask("Refuses",text),$"“{text}” is a refusal");
foreach(string text in new[]{"close it","why don't you close it","don't forget to close it","type don't close it","search for don't close the door","close this tab, I don't need it anymore","close Chrome, not Edge",
    "open Notepad and don't close it","don't open it","not now","no","close it without saving",
    "don't shut up","not clear to me","it's not clear","I can't exit","don't forget to quit Spotify"})
    Check(!Ask("Refuses",text),$"“{text}” is not a refusal to close");
foreach(var (reply,asked) in new[]{("yeah, close it","Close Spotify"),("Close it.","Close Spotify"),("yes, close Spotify","Close Spotify"),("yeah go ahead and close it","Quit Spotify"),("yep, shut it down","Close Spotify"),
    ("sure, go ahead","Close Spotify"),("yep, do it","Close Spotify"),("yeah, come on, yes","Close Spotify"),("can you close it please","Close Spotify"),("yes, delete it","Delete the note"),
    ("yes, turn it off","Turn off the Wi-Fi"),("turn it off","Turn off the Wi-Fi"),("yes, please turn off the wifi","Turn off the Wi-Fi"),("yes, both","Turn off the Wi-Fi and the Bluetooth"),
    ("yeah, press it","Press Enter"),("yes, press enter","Press Enter"),("yes, ninety","Turn it up to ninety"),("yeah, turn it up","Turn it up to ninety")})
    Check(Ask("Agrees",reply,new[]{asked}),$"“{reply}” agrees to “{asked}?”");
foreach(var (reply,asked) in new[]{("yeah, close Notepad","Close Spotify"),("close this window","Close Spotify"),("close this","Close Spotify"),("close Spotify","Close Spotify"),("don't close it","Close Spotify"),
    ("no, close it later","Close Spotify"),("close it?","Close Spotify"),("yeah, open it","Close Spotify"),("yeah","Close Spotify"),("okay","Close Spotify"),("sure","Close Spotify"),("yeah yeah","Close Spotify"),
    ("yes, turn off the Wi-Fi","Turn off the Wi-Fi and the Bluetooth"),("turn it down","Turn it up to ninety"),("yes, sixty","Turn it up to ninety"),("yes but not yet","Close Spotify"),("yes and then open Paint","Close Spotify"),
    ("is it closed","Close Spotify"),("thanks","Close Spotify"),("","Close Spotify"),("it","Close Spotify")})
    Check(!Ask("Agrees",reply,new[]{asked}),$"“{reply}” does not agree to “{asked}?”");
foreach(var (said,request) in new[]{("don't delete the note","delete the note"),("no, don't close Spotify","close Spotify"),("don't quit Spotify please","exit Spotify"),("don't delete that report file","delete the report")})
    Check(Ask("RefusesNamed",said,request),$"“{said}” names “{request}”");
foreach(var (said,request) in new[]{("don't close it","close Spotify"),("don't delete the note","delete the report"),("don't close this window","close the window"),("don't close Spotify","open Paint")})
    Check(!Ask("RefusesNamed",said,request),$"“{said}” does not name “{request}”");
Console.WriteLine(failed==0?"All reply checks passed.":failed+" failed.");
return failed;
