using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;

// Usage: small-traps <built app folder>
// Small things that went wrong without anybody seeing it: a disguised password box, two searches that look alike, a
// sentence that takes seconds to read, a changed list that counted as done, websites by the name people use.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists));
const BindingFlags any=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
// A method with a Windows type in it can't be looked at on another system. It isn't one of these.
bool Fits(MethodInfo m,object?[] a){try{return m.GetParameters() is var p && p.Length==a.Length && p.Zip(a).All(x=>x.Second==null || x.First.ParameterType.IsInstanceOfType(x.Second));}catch(FileNotFoundException){return false;}}
object? Call(string type,string method,params object?[] a)=>app.GetType("DrewOrbit."+type,true)!.GetMethods(any).Single(m=>m.Name==method && Fits(m,a)).Invoke(null,a);

foreach(string box in new[]{"Password","Password2","userPassword1","Pass\u200Bword","\uFF30\uFF21\uFF33\uFF33\uFF37\uFF2F\uFF32\uFF24","user_pin","PIN2","userPIN1","cardNumber2","newpasswordconfirm","OTP1"})
    Check(!(bool)Call("Desktop","OrdinaryField","chrome",box,box,"hello there")!,$"the box “{box}” isn't ordinary");
foreach(string box in new[]{"Notes","Spinning class","Comment 2","Message #general","Compass reading","Shopping list","Title1","Passage","iPhone model","Add a comment"})
    Check((bool)Call("Desktop","OrdinaryField","chrome",box,box,"hello there")!,$"the box “{box}” is ordinary");

foreach(var (a,b,same) in new[]{("C++ tutorial","c++ tutorial",true),("C++ tutorial","C# tutorial",false),("C tutorial","C# tutorial",false),("lofi, beats!","Lofi beats",true)})
    Check((bool)Call("VideoGoal","SameSearch",a,b)! == same,$"“{a}” and “{b}” are {(same?"one search":"two searches")}");

foreach(var (goal,terms,yes) in new[]{("find my password hunter2","hunter2",false),("search for the pin 4821","4821",false),("look up my api key abcd","abcd",false),
    ("search for cookie recipes","cookie recipes",true),})
    Check((bool)Call("Desktop","SearchRequested","Search",terms,goal)! == yes,$"“{goal}” {(yes?"is":"isn't")} searched at once");
foreach(string goal in new[]{"search for the best password manager","find the password settings","search for the secret in their eyes","find the pin board","search for my password manager"})
    Check(!(bool)Call("Desktop","NamesOwnSecret",goal)!,$"“{goal}” is about no secret of one's own");

foreach(var (said,site) in new[]{("open insta","Instagram"),("go to yt","YouTube"),("open g cal","Google Calendar"),("open wapo","Washington Post"),("take me to hulu","Hulu"),("open the new york times","New York Times"),("open disney plus","Disney Plus"),
    ("open best buy","Best Buy"),("open youtube music","YouTube Music"),("open youtube","YouTube"),("find walmart",null),("i need home depot",null),("open music",null),("open maps",null),("open news",null),("open notepad",null)})
    Check((string?)Call("Desktop","Destination",said)==site,$"“{said}” is {site??"no website"}, got {Call("Desktop","Destination",said)??"nothing"}");
Check((bool)Call("Intent","MentionsSite","pull up my insta","Instagram")! && !(bool)Call("Intent","MentionsSite","pull up my pictures","Instagram")!,"a website by its short name was said");

var things=app.GetType("DrewOrbit.SeveralThings",true)!;var fail=(System.Text.RegularExpressions.Regex)things.GetField("failed",any)!.GetValue(null)!;
foreach(string answer in new[]{"The video list changed. Please choose the video again.","The list changed.","The window changed."})Check(fail.IsMatch(answer),$"“{answer}” isn't done");
foreach(string answer in new[]{"Opened YouTube.","Changed the volume to 30%."})Check(!fail.IsMatch(answer),$"“{answer}” is done");

string stuck=string.Concat(Enumerable.Repeat("can you please ",18))+"window";
Call("SpokenRepair","Asks","open notepad");
var clock=Stopwatch.StartNew();Call("SpokenRepair","Interrupts",stuck);Call("SpokenRepair","IsConversation",stuck);Call("SpokenRepair","Asks",stuck);Call("SpokenRepair","Dangling",stuck);
Check(clock.ElapsedMilliseconds<500,$"a stuttered “can you please” is read at once, took {clock.ElapsedMilliseconds} ms");
Check((bool)Call("SpokenRepair","Asks","can you please open notepad")! && (bool)Call("SpokenRepair","Asks","would you just open notepad")!,"a polite request is still a request");

Console.WriteLine($"{passed} passed, {failed} failed.");
return failed==0?0:1;
