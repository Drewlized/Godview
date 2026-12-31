using System.Drawing;
using System.Reflection;

// Usage: YesAndWindows <published app folder>
// Which spoken yes may count over another app's sound, which words name a window to close, and which window is meant when
// none is in front. Only rules of the compiled application on made-up words and screens. No window, sound or input is used.
int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
const BindingFlags all=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
var app=Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0],"Godview.dll")));
object? Call(string type,string name,params object[] a){
    try{return app.GetType("DrewOrbit."+type)?.GetMethod(name,all) is {} m?m.Invoke(null,a):"missing";}
    catch(TargetInvocationException e){return "threw "+e.InnerException!.GetType().Name;}
}
bool True(string type,string name,params object[] a)=>Call(type,name,a) is true;
bool False(string type,string name,params object[] a)=>Call(type,name,a) is false;

// A near or repeated yes over a video is enough for these.
foreach(string s in new[]{"close window settings","close windows settings","close the setting","close this","close it","close Chrome","close the Discord window","minimize Word","open Notepad","scroll down","turn the volume down"})
    Check(True("SpokenYes","Harmless",s),$"“{s}” is harmless");
// These keep the click, whoever says yes.
foreach(string s in new[]{"delete the note","close my account","close the bank account","close the position","delete this file","empty the recycle bin","uninstall Discord","remove the folder","discard changes","send it","send the email","buy it","pay now",
    "open Notepad and send it to Anna","close the poll","go to checkout and pay","erase everything","show my password","move the file to the trash","turn off the wifi","restart the computer","cancel my subscription","start a transfer","play it and post it"})
    Check(False("SpokenYes","Harmless",s),$"“{s}” keeps its click");
foreach(var (said,means) in new[]{("Say yes.","yes"),("I said yes","yes"),("I said yes already","yes"),("okay, say yes","yes"),("I said no","no"),("yes","yes"),("say yes to the dress in chrome","say yes to the dress in chrome"),("say hello","say hello"),("I said close it","I said close it")})
    Check(Call("SpokenYes","Answer",said) is string got && got.Equals(means,StringComparison.OrdinalIgnoreCase),$"“{said}” means “{means}”");
// Both readers name the same window, so nothing has to be asked.
bool? Asks(string live,string full)=>Call("HeardRequest","SameClose",full,live,full) is bool same?!same:null;
foreach(var (live,full) in new[]{("close window settings","Close windows settings."),("close the settings","Close window settings."),("close the chrome window","Close Chrome."),("close this window","Close the window.")})
    Check(Asks(live,full)==false,$"“{live}” and “{full}” are one request");
foreach(var (live,full) in new[]{("close word","Close Chrome."),("don't close windows settings","Close window settings."),("close the tab","Close the window."),("delete the boat","Delete the note."),("no close chrome","Close the Chrome window.")})
    Check(Asks(live,full)==true,$"“{live}” and “{full}” still ask");
foreach(var (said,open,want) in new[]{("spotifi",new[]{"Spotify","Chrome"},"Spotify"),("diskord",new[]{"Discord","Chrome"},"Discord"),("window calculater",new[]{"Calculator","Word"},"Calculator"),
    ("sidebar",new[]{"Spotify","Chrome"},null),("chat",new[]{"Chrome","Word"},null),("banana",new[]{"Paint"},null),("photo",new[]{"Photos","Photo"},"Photo")})
    Check(Call("CloseName","Heard",said,open) as string==want,$"“{said}” among {string.Join(", ",open)} is {want??"none"}");
foreach(string s in new[]{"close it","close this window","close this tab","press enter","type hello","click send","click delete","delete this","send it","buy it","press delete","submit","save this"})
    Check(True("WindowInMind","NeedsChoice",s),$"“{s}” asks which window when none is selected");
foreach(string s in new[]{"delete report","send hello to Sam","reply with ok","buy two tickets","post a comment","clear history","move it to the trash","rename it","rename it to test","sign me out","accept","block him","install it","fill in my name","replace cat with dog","play it and post it","make this bold","attach the report","save it as a png","crop this"})
    Check(True("WindowInMind","NeedsChoice",s),$"“{s}” changes something, so it asks which window");
foreach(string s in new[]{"move it to the left","move this window to screen 2","make it bigger","zoom in","play the video","skip this ad","what time is it","set a timer for 5 minutes","turn the volume down","open Notepad and type hello","the pizza is here","I already deleted it","remind me to call mom","select all","scroll to the bottom","next tab","summarize this","turn on wifi"})
    Check(False("WindowInMind","NeedsChoice",s),$"“{s}” changes nothing in a window, so it goes on");
foreach(string s in new[]{"obs64","discord","windowsterminal","zoom","robloxplayerbeta",""})
    Check(False("CloseRequest","LosesNothing",s),$"“{s}” may be recording, calling or working");
foreach(string s in new[]{"winword","chrome","notepad","systemsettings"})
    Check(True("CloseRequest","LosesNothing",s),$"“{s}” asks about unsaved work itself");
foreach(string s in new[]{"scroll down","what does this page say","click next","close Chrome","close windows settings","minimize Word","press page down","close this window on screen 2","go back","read this","open Notepad"})
    Check(False("WindowInMind","NeedsChoice",s),$"“{s}” needs no question");

// Three screens of 1920 by 1080, and windows with the one used last first.
var seen=app.GetType("DrewOrbit.WindowInMind+Seen");
if(seen==null)Check(false,"Windows in view are chosen from");
else{
    object W(int handle,int screen,int width=1200,int height=800,bool min=false,bool helper=false)=>
        Activator.CreateInstance(seen,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,[(nint)handle,(nint)screen,new Rectangle((screen-1)*1920+50,50,width,height),new Rectangle((screen-1)*1920,0,1920,1080),min,helper],null)!;
    void Picks(int want,int mouse,int closed,string name,params object[] windows){
        var list=Array.CreateInstance(seen,windows.Length);for(int i=0;i<windows.Length;i++)list.SetValue(windows[i],i);
        Check(Call("WindowInMind","Choose",list,(nint)mouse,(nint)closed) is nint got && got==want,name);
    }
    Picks(2,2,1,"the top window on the mouse's screen",W(1,1),W(2,2),W(3,3),W(4,2));
    Picks(3,2,3,"no window there: the screen of the closed one",W(1,1),W(3,3),W(4,3));
    Picks(1,2,2,"neither screen has one: the one used last",W(1,1),W(3,3));
    Picks(4,2,1,"a small player over everything is passed by",W(2,2,320,200),W(4,2),W(1,1));
    Picks(2,2,1,"unless it is the only one there",W(2,2,320,200),W(1,1));
    Picks(4,2,1,"minimized windows are not in view",W(2,2,min:true),W(4,2),W(1,1));
    Picks(4,2,1,"tool windows are nobody's",W(2,2,helper:true),W(4,2),W(1,1));
    Picks(0,1,1,"nothing in view is nothing",W(1,1,min:true),W(2,1,40,20));
    Picks(0,1,1,"no windows at all");
    Picks(1,0,0,"unknown screens: the one used last",W(1,3),W(2,2));
}
Console.WriteLine(failed==0?"All checks passed.":failed+" failed.");
return failed;
