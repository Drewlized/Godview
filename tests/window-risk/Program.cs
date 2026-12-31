using System.Reflection;
using System.Runtime.Loader;

// Usage: window-risk <built app folder> [names.txt]
// "Click this" on a name that sounds like an act and isn't known: it asks once where the window shows money,
// an account or other people, and nowhere else.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);const BindingFlags F=BindingFlags.Static|BindingFlags.NonPublic;
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists));
var risk=app.GetType("DrewOrbit.WindowRisk",true)!;var desk=app.GetType("DrewOrbit.Desktop",true)!;
string Shows((string,string)[] w,string title,string program,string page="")=>(string)risk.GetMethod("Shows",F)!.Invoke(null,[w,title,program,page])!;
bool Acts(string n)=>(bool)risk.GetMethod("Acts",F)!.Invoke(null,[n])!;
bool Asks(string n,string shows)=>Acts(n) && (bool)risk.GetMethod("Matters",F)!.Invoke(null,[n,shows])!;
bool Pressed(string n)=>(bool)desk.GetMethod("OrdinaryClick",F)!.Invoke(null,["Button",n,"click this",true,false])!;
if(args.Length>1){
    // Counts for a list of real names. Nothing is judged.
    var all=File.ReadLines(args[1]).Where(l=>l.Length>0).Distinct().Where(Pressed).ToArray();
    foreach(string s in new[]{"money","an account","other people"}){var q=all.Where(n=>Asks(n,s)).ToArray();Console.WriteLine($"{s}: {q.Length} of {all.Length} would ask: {string.Join(", ",q)}");}
    return 0;
}
void Window(string want,string title,string program,string page,params string[] names){
    string got=Shows(names.Select(n=>n.Split('|') is {Length:2} p?(p[0],p[1]):("Text",n)).ToArray(),title,program,page);
    Check(got==want,$"{title} shows \"{got}\", not \"{want}\"");
}
// What a window shows.
Window("money","Your basket","chrome","","Subtotal","2 items");
Window("money","Kestrel","chrome","","Available","$1,204.50");
Window("money","Kestrel","app","","Buying power");
Window("money","Home","chrome","https://www.paypal.com/myaccount","Hello");
Window("an account","Fleet","chrome","","Virtual machines","Region");
Window("an account","Kubernetes Dashboard","chrome","","Pods");
Window("an account","Settings","chrome","","API keys","Danger zone");
Window("other people","General","ms-teams","","Files");
Window("other people","Lena","app","","Edit|Write a message");
Window("other people","Lena","app","","12 followers");
// Everyday windows show none of it, also with a "Share" or "Sign in" in the corner.
Window("","Untitled - Notepad","notepad","","File","Edit","View");
Window("","Holiday.jpg - Photos","Photos","","Rotate","Share","Delete");
Window("","Book1 - Excel","EXCEL","","Merge & Center","Share","Comments pane");
Window("","Lo-fi beats - Spotify","Spotify","","Shuffle","Play","Add to playlist");
Window("","How bread is made - Wikipedia","chrome","https://en.wikipedia.org/wiki/Bread","Edit|Search Wikipedia","Sign in","Talk");
Window("","main.cs - Visual Studio Code","Code","","Run","Terminal","Extensions");
Window("","Settings","SystemSettings","","Bluetooth & devices","Night light");
// Acts that nobody put on the list of harmful names. They ask beside all three.
foreach(string n in new[]{"Resend","Unban","Take over","Forward","Cast vote","Reinstall","Moderate","Drain","Escalate","Evict","Generate new API key","Make account public","Start call"})
    foreach(string s in new[]{"money","an account","other people"})Check(Asks(n,s) || !Pressed(n),$"\"{n}\" asks beside {s}");
// Small acts ask only beside money.
foreach(string n in new[]{"Convert","Duplicate","Increase","Swap","Match"}){Check(Asks(n,"money") || !Pressed(n),$"\"{n}\" asks beside money");Check(!Asks(n,"other people"),$"\"{n}\" is ordinary in a chat");}
// These never ask here, whatever the window shows.
foreach(string n in new[]{"Open","Next","Back","Close","Close navigation menu","Show more","View all","Edit","Search","Filter","Sort","Skip","Skip song","Reload","Quote","Copy link","Zoom in","Expand","Collapse","Learn more","Got it","Done","Order history","Report details","Log files","Bigger","Rotate","Enter fullscreen","Hide panel","Refresh","Settings","Menu","Play video","New tab","Add filter","Clear search"})
    foreach(string s in new[]{"money","an account","other people"})Check(!Asks(n,s),$"\"{n}\" doesn't ask beside {s}");
// Nothing asks where nothing is at stake.
foreach(string n in new[]{"Unban","Forward","Convert","Take over"})Check(!Asks(n,""),$"\"{n}\" doesn't ask elsewhere");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
