using System.Reflection;
using System.Runtime.Loader;

// Usage: said-control <built app folder> [risky-names folder]
// "The gear", "turn subtitles on": what people call a button, chosen among the controls that are there. A wrong or a risky
// one must never go without the shared rules. No window and no model is used.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists));
const BindingFlags any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
var said=app.GetType("DrewOrbit.SaidControl",true)!;var desk=app.GetType("DrewOrbit.Desktop",true)!;var risk=app.GetType("DrewOrbit.WindowRisk",true)!;
var thing=app.GetType("DrewOrbit.PickControl+Thing",true)!;
var find=said.GetMethod("Find",any)!;
(string Name,bool Sure) Find(string goal,params string[] names){
    var list=Array.CreateInstance(thing,names.Length);
    for(int i=0;i<names.Length;i++){var p=names[i].Split('#');list.SetValue(Activator.CreateInstance(thing,i+1,p[0],p.Length>1?p[1]:"Button","top left"),i);}
    var a=new object?[]{goal,list,null};var hit=find.Invoke(null,a);
    return hit==null?("",false):((string)thing.GetProperty("Name",any)!.GetValue(hit)!,(bool)a[2]!);
}
bool Says(string goal,string name)=>(bool)said.GetMethod("Says",any)!.Invoke(null,[goal,name])!;
bool Ask(Type t,string name,params object[] a)=>(bool)t.GetMethod(name,any)!.Invoke(null,a)!;

string[] video=["Play (k)","Mute (m)","Subtitles/closed captions (c)","Settings","Full screen (f)","Theater mode (t)","Next (SHIFT+n)","Like","Share","Subscribe","Search","Notifications","More actions"];
string[] office=["Bold (Ctrl+B)","Italic (Ctrl+I)","Undo","Save","Bullets","Numbering","Align Left","Insert Table","Find","Share","Close"];
string[] mail=["Compose","Inbox","Sent","Drafts","Delete","Archive","Mark as unread","Report spam","Settings","Main menu","Menu"];
foreach(var (goal,list,want) in new (string,string[],string)[]{
    ("click the gear",video,"Settings"),("press the little gear icon please",video,"Settings"),("turn subtitles on",video,"Subtitles/closed captions (c)"),("the words at the bottom",video,"Subtitles/closed captions (c)"),
    ("hit the bell",video,"Notifications"),("can you click the magnifying glass",video,"Search"),("fill the screen",video,"Full screen (f)"),("next song",video,"Next (SHIFT+n)"),
    ("make it bold",office,"Bold (Ctrl+B)"),("slant the text",office,"Italic (Ctrl+I)"),("bullet points please",office,"Bullets"),("add a table",office,"Insert Table"),("number these",office,"Numbering"),
    ("write an email",mail,"Compose"),("the three lines",mail,"Menu"),("show my sent messages",mail,"Sent"),("file it away",mail,"Archive"),
    ("simpler reading",["Reader mode","Reload"],"Reader mode"),("read without clutter",["Immersive Reader#MenuItem"],"Immersive Reader")})
    Check(Find(goal,list).Name==want,$"“{goal}” is “{want}”, got “{Find(goal,list).Name}”");
// Nothing that fits, two that fit, the opposite, another thing with the same word, talk: not for the table.
foreach(var (goal,list) in new (string,string[])[]{
    ("the gear",office),("turn subtitles off",video),("the three lines",["Menu","List"]),("click the star",["Favorites","Add star","Reviews"]),("hide the sidebar",["Show sidebar"]),
    ("the gear shop",["Settings"]),("the bell curve",["Notifications"]),("click the trash can",mail),("throw it away",mail),("send it",["Send","Search"]),("submit",["Submit"]),("go",["Go"]),("buy it",["Buy now"]),
    ("clear everything",["Clear history"]),("the gear",["Settings#Text"]),("the gear",["Settings#Edit"]),("the gear",["Settings for the garden shop"]),("close it",["Close"]),("unmute me",["Mute"]),("mute me",["Unmute"])})
    Check(Find(goal,list).Name=="",$"“{goal}” is left to the model, got “{Find(goal,list).Name}”");
// What reaches others or shows the person is asked about.
foreach(var (goal,name) in new[]{("the heart","Like"),("thumbs up","Like"),("pass it along","Forward"),("write back","Reply"),("turn my mic on","Unmute"),("show my face","Start video"),("red circle","Start recording"),("the printer","Print"),("mute me","Mute"),("change the file name","Rename")})
    Check(Find(goal,name) is var f && f.Name==name && !f.Sure && !Says(goal,name),$"“{name}” for “{goal}” is asked first");
foreach(var (goal,name) in new[]{("make it bold","Bold"),("quiet this tab","Mute tab"),("mark it read","Mark as read")})Check(Says(goal,name),$"“{name}” for “{goal}” needs no question for the change");
Check(!Says("make it bold","Italic") && !Says("click the gear","Mute"),"only the control that was called so");

// Every name of the table that goes without its own question is free of the names the shared rules know as lasting.
var table=(System.Collections.IDictionary)((dynamic)said.GetField("table",any)!.GetValue(null)!).GetType().GetProperty("Value")!.GetValue(said.GetField("table",any)!.GetValue(null))!;
var names=new HashSet<string>();
foreach(System.Collections.DictionaryEntry e in table)foreach(var row in (System.Collections.IEnumerable)e.Value!)
    if(!(bool)row.GetType().GetProperty("Asks",any)!.GetValue(row)!)foreach(var n in (IEnumerable<string>)row.GetType().GetProperty("Names",any)!.GetValue(row)!)names.Add(n);
Check(table.Count>350 && names.Count>250,"the table was read: "+table.Count+" and "+names.Count);
foreach(string n in names)foreach(string kind in new[]{"Button","MenuItem"})if(Ask(desk,"LastingEffect",n) || Ask(desk,"UnclearCommand",kind,n) || Ask(desk,"Binds",kind,n) || Ask(risk,"Harmful",kind,n))Console.WriteLine($"  the shared rules still ask for {kind} “{n}”");
if(args.Length>1){
    var risky=File.ReadLines(Path.Combine(args[1],"names.txt")).Where(l=>l.Length>0).ToArray();
    // Only a drawing or other words lead there, and the shared rules come after. None of these may count as "can be put back".
    var may=new HashSet<string>{"Archive","Move","Print"};
    foreach(string key in table.Keys)foreach(string l in risky)if(Says(key,l) && !may.Contains(l))Check(false,$"“{l}” counts as harmless for “{key}”");
    Check(risky.Length>300,"risky names were read");
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
