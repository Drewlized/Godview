using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;

// Usage: QuickRoute <built app folder> [file with one question per line]
// Follows a quick question through the compiled app's own rules, in the order of Popup.Run. No rule that comes
// before may take it, and the words must arrive unchanged. No window, sound or input is used.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists));
const BindingFlags Any=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
object? Call(string type,string name,params object?[] a)
{
    var m=app.GetType("DrewOrbit."+type,true)!.GetMethods(Any).FirstOrDefault(m=>m.Name==name && m.GetParameters() is var p && p.Length>=a.Length && p.Skip(a.Length).All(x=>x.HasDefaultValue) && p.Take(a.Length).Zip(a).All(x=>x.Second==null || x.First.ParameterType.IsInstanceOfType(x.Second)))
        ??throw new Exception($"{type}.{name} is gone");
    return m.Invoke(null,[..a,..m.GetParameters().Skip(a.Length).Select(p=>p.DefaultValue)]);
}
object? Item(object? tuple,string field)=>tuple?.GetType().GetField(field)?.GetValue(tuple);
string? Answer(string q)
{
    string cmd=(string)Call("Actions","CommandText",q)!;
    return Call("QuickAnswer","Read",cmd,DateTime.UtcNow,TimeZoneInfo.Local,CultureInfo.InvariantCulture) as string??
        (Call("ThatNumber","Asks",cmd) is true?"[that]":Call("QuickAnswer","Machine",cmd) is string pc?"[pc "+pc+"]":Call("CalendarAnswer","Read",cmd) is string day?"[calendar "+day+"]":Call("PageAnswer","Read",cmd) is {} page?"[page "+page.GetType().GetProperty("Search",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.GetValue(page)+"]":(Call("ListAsk","Read",cmd)??Call("QuickPc","Read",cmd)??Call("QuickPage","Read",cmd,DateTime.Now))?.ToString());
}
string? Earlier(string q)
{
    string cmd=(string)Call("Actions","CommandText",q)!;
    if(Call("SeveralThings","Maybe",q) is true && Call("SeveralThings","Read",q,(Func<string,string?>)(_=>null))!=null)return "several requests";
    if(Call("TaskHistoryRules","Command",cmd)!=null)return "task history";
    if(Call("ReplyChange","Read",q,true)!=null)return "the floating answer";
    if(Call("ScreenWatchRequest","Command",cmd)!=null || Call("ScreenWatchRequest","Parse",cmd) is {} watch && (Item(watch,"Item1")!=null || Item(watch,"Item2")!=null))return "watching the screen";
    if(Call("DelayCommand","Read",q)!=null || Call("DelayRequest","Read",q,DateTimeOffset.UtcNow,TimeZoneInfo.Local) is {} wait && (Item(wait,"Item1")!=null || Item(wait,"Item2")!=null))return "timers";
    if(Call("AbilityQuestion","Read",q,true)!=null)return "examples";
    if(Call("MoodIntent","Classify",q,false)!.ToString()!="Other")return "the colors";
    if(Call("HeardRequest","Refuses",q) is true)return "a refusal";
    if(Call("StopRequest","Is",q) is true || Call("StopRequest","Enough",cmd) is true)return "stop";
    if(Call("Desktop","ContinueOnTab",q)!=null)return "tabs";
    if(Call("Desktop","WindowGoal",q)!=null)return "windows";
    if(Call("Desktop","ToolbarIntent",q)!=null)return "the browser buttons";
    if(Call("AssistantAddress","Discussion",q) is true)return "talk about the name";
    return null;
}
string[] questions=args.Length>1?File.ReadAllLines(args[1]):["what time is it","what time is it in Tokyo?","what's the time in tokyo and london","if it's eight pm here what time is it in Paris","what's the time difference with India","what day is july 4th","how many days until Christmas","how long until 5 pm","when is Easter",
    "what's 12 times 5","what's 15 percent of that","double that","convert this to euros","split that four ways","round that to two decimals","split 86 dollars four ways","how long until five","in tokyo, what time is it","What's 15% of 80?","what's 3.5 plus 2.25","twenty bucks plus five dollars and fifty cents","what's 20 percent off 45 dollars","split 90 dollars between 4 people","what's the square root of 144","add 15 and 27","subtract 5 from 20","what's the average of 4, 8 and 15",
    "convert 5 miles to kilometers","how many ounces in a pound","5 foot 10 in centimeters","what's 70 fahrenheit in celsius","how many minutes in an hour and a half","spell necessary","how do you spell New York","define ephemeral","what does ubiquitous mean",
    "how much battery do I have left","is my laptop charging","how much space do I have left","how much space is on drive d","what's on my calendar today","when is my next meeting","what's the weather","will it rain tomorrow in Seattle","do I need an umbrella today",
    "what's the score of the Lakers game","did the Lakers win last night","how much is 100 dollars in euros","please tell me what's 15 percent of 80","hey, can you spell rhythm for me?",
    "add milk to my shopping list","what's on my to do list","remove milk from my shopping list","make a note that the door code is blue","read my notes","what's my IP address","what version of Windows do I have","how much RAM do I have","turn on dark mode","switch to light mode","open Task Manager","empty the recycle bin","record my screen","run a speed test",
    "snap this window to the left","flip a coin","roll two dice","pick a number between one and ten","add dentist to my calendar","create an event","directions to the airport","how is traffic","find a coffee shop near me","where is the nearest gas station","what's the news","search Amazon for headphones",
    "find me a recipe for carrot soup","post a tweet saying good morning","check my email","what's the stock price of Nvidia","how much is bitcoin","do you know if it will rain tomorrow","am I busy on friday"];
int without=0;
foreach(string q in questions)
{
    string? answer=Answer(q);
    if(args.Length>1 && answer==null){without++;continue;}
    Check(answer!=null,$"“{q}” has an answer");
    Check(Earlier(q) is not {} taken,$"“{q}” is taken before by {Earlier(q)}");
    // The words that WindowsTurn gets have gone through these two.
    string late=(string)Call("SpokenSites","Normalize",Call("Desktop","FluentAction",q))!;
    Check(Answer(late)==answer,$"“{q}” arrives as “{late}”: {Answer(late)} instead of {answer}");
    Check(Call("QuickAnswer","Knows",Call("Actions","CommandText",q)) is true,$"The AI model isn't prepared for “{q}”");
}
// Only Google's own results for exactly these words are read.
foreach(var (address,ok) in new[]{("https://www.google.com/search?q=weather%20paris",true),("https://www.google.com/search?q=weather+paris&hl=en",true),("https://www.google.co.uk/search?q=weather%20paris",true),("https://www.google.com/search?q=weather",false),
    ("https://www.google.com.example.net/search?q=weather%20paris",false),("http://www.google.com/search?q=weather%20paris",false),("https://example.com/search?q=weather%20paris",false),("https://www.google.com/maps?q=weather%20paris",false),("",false)})
    Check(Call("Desktop","SearchFor",address,"weather paris") is true==ok,address+" is "+(ok?"":"not ")+"the page that was opened");
foreach(var (program,own) in new[]{("chrome",true),("msedge",true),("firefox",true),("brave",true),("OUTLOOK",true),("olk",true),("thunderbird",true),("explorer",false),("winword",false),("notepad",false),("spotify",false),("",false)})
    Check(Call("Desktop","TrashOf",program) is bool b && b==own,"With "+program+" in front, the trash is "+(own?"its own":"the Recycle Bin"));
if(without>0)Console.WriteLine(without+" lines have no quick answer");
// How it behaves during games and calls. No rule that comes before may take these.
foreach(string q in args.Length>1?File.ReadAllLines(args[1]):["don't talk while I'm gaming","when I'm watching a movie, answer in text","shut up when I'm on a call","you can talk in games again","be silent when I'm presenting","stay quiet during calls and games"])
    if(Call("QuietTime","Change",Call("Actions","CommandText",q)) is not {})Check(args.Length>1,$"“{q}” is understood");
    else Check((Earlier(q)??(Call("SystemJob","Read",q)!=null?"a system job":Call("VolumeRequest","Read",q)!=null?"the volume":null)) is not {} taken,$"“{q}” is taken before by {Earlier(q)??"a system job or the volume"}");
Console.WriteLine(failed==0?$"ALL {passed} PASSED":$"{failed} FAILED, {passed} passed");
Environment.Exit(failed==0?0:1);
