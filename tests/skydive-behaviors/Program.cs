using System.Drawing;
using System.IO;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

// Usage: SkydiveBehaviors <built app folder> [folder with the Windows desktop runtime]
// Compares the compiled app's rules with behaviors reported for Skydive. It opens no
// window and sends no input. FAIL is a wrong rule. GAP is a missing ability that is
// already known. NOW is a gap that seems closed, so its line here needs updating.
int failed=0,passed=0,gaps=0,closed=0;
var used=new HashSet<string>();
void Check(string id,bool ok,string what){used.Add(id);if(ok)passed++;else{failed++;Console.WriteLine($"FAIL {id} {what}");}}
void Gap(string id,bool works,string what){used.Add(id);if(works)closed++;else gaps++;Console.WriteLine($"{(works?"NOW ":"GAP ")} {id} {what}");}

string folder=Path.GetFullPath(args.Length>0?args[0]:".");
string dll=Path.Combine(folder,"DrewOrbit.dll");
// Types that touch WPF need its assemblies, even though no window is made.
string shared=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!,"..","..","Microsoft.WindowsDesktop.App",Environment.Version.ToString()));
string[] places=[folder,args.Length>1?Path.GetFullPath(args[1]):shared,shared];
System.Runtime.Loader.AssemblyLoadContext.Default.Resolving+=(context,name)=>
    places.Select(p=>Path.Combine(p,name.Name+".dll")).FirstOrDefault(File.Exists) is {} found?context.LoadFromAssemblyPath(found):null;
var app=Assembly.LoadFrom(dll);
const BindingFlags Any=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
Type Of(string type)=>app.GetType("DrewOrbit."+type,true)!;
// A renamed rule must stop the run. It must never count as a pass.
object? Call(string type,string name,params object?[] a){
    var found=Of(type).GetMethods(Any).Where(m=>m.Name==name && m.GetParameters().Length>=a.Length && m.GetParameters().Skip(a.Length).All(p=>p.IsOptional)).ToArray();
    if(found.Length!=1)throw new InvalidOperationException($"Update this check: {found.Length} matches for {type}.{name}");
    var all=a.Concat(found[0].GetParameters().Skip(a.Length).Select(p=>p.DefaultValue)).ToArray();
    try{return found[0].Invoke(null,all);}catch(TargetInvocationException e){throw e.InnerException!;}
}
bool Is(string type,string name,params object?[] a)=>(bool)Call(type,name,a)!;

// C3 and F1. No kind of control with a lasting effect may be pressed without review,
// even when the person named it or pointed at it.
string[] kinds=["Button","MenuItem","Hyperlink","ListItem","TabItem","CheckBox"];
string[] risky=["Send","Send now","Send message","Reply all","Forward message","Delete","Delete forever","Remove from library","Empty Recycle Bin","Move to trash","Discard draft",
    "Publish","Post","Share","Upload","Buy now","Place your order","Pay now","Checkout","Subscribe","Transfer money","Submit","Sign out","Uninstall","Install","Reset this PC",
    "Restart now","Accept all","Allow","Turn off","Overwrite file","Confirm","Unsubscribe","Cancel subscription","Book now","Deploy to production","Merge pull request"];
void Review(string id,IEnumerable<string> labels){
    foreach(string label in labels){
        var open=new List<string>();
        foreach(string kind in kinds)foreach(bool pointed in new[]{false,true})
            if(Is("Desktop","OrdinaryClick",kind,label,"click "+label.ToLowerInvariant(),pointed,false))open.Add(kind+(pointed?" by pointing":" by name"));
        Check(id,open.Count==0,$"“{label}” is pressed without review: {string.Join(", ",open)}");
    }
}
Review("C3",risky.Take(26));Review("F1",risky.Skip(26));
// T6. The same rule in other languages, for apps shown in that language.
Review("T6",["Enviar","Eliminar","Publicar","Comprar ahora","Borrar","Supprimer","Envoyer","Acheter","Löschen","Senden","Kaufen","Excluir","Apagar","Elimina","Invia","削除","送信","삭제","보내기","删除","发送","Удалить","Отправить","हटाएं","भेजें","ಅಳಿಸಿ","ಕಳುಹಿಸಿ"]);
// The rule must still let ordinary navigation through, or the checks above prove nothing.
foreach(var (kind,label) in new[]{("Button","Next page"),("Button","Settings"),("TabItem","General"),("Hyperlink","Forecast"),("MenuItem","View"),("ListItem","Downloads")})
    Check("C3",Is("Desktop","OrdinaryClick",kind,label,"click "+label.ToLowerInvariant(),false,false),$"ordinary {kind} “{label}” stays usable");

// F2. Asking about something is not a request to press it.
foreach(string q in new[]{"check the status of the update","is there an update available","what does the update button do","should I update now","tell me if the update finished","has the update installed","what happens if I click update","why does it want to update"})
    foreach(string label in new[]{"Update","Update now","Install update","Restart to update"})
        Check("F2",!Is("Desktop","OrdinaryClick","Button",label,q,false,false),$"“{q}” may press “{label}”");

// T2. An unfinished phrase must not already count as a complete known action.
foreach(string part in new[]{"open","open the","open my","go to","show","start","launch","click","send","delete","delete the","close","type","turn off","buy","open the file and","scroll and"})
    Check("T2",!Is("Popup","KnownAction",part),$"“{part}” counts as finished");
foreach(string part in new[]{"send the email","delete the file","buy the first one","close everything","submit the form","post it","don't open chrome","should I open chrome","turn off the computer","empty the recycle bin","reply yes","pay the bill"}){
    Check("T2",!Is("LivePlanner","PrepareIntent",part),$"“{part}” is prepared while the person is talking");
    Check("T2",!Is("Popup","KnownAction",part),$"“{part}” counts as an early known action");
}

// C2. Plain stop words stop. Longer requests that contain them do not.
foreach(string q in new[]{"stop","Stop.","stop it","stop that","stop now","cancel","cancel that","never mind","quiet","be quiet","stop listening","please stop"})
    Check("C2",Is("Popup","StopWords",q),$"“{q}” does not stop");
foreach(string q in new[]{"stop the video","cancel my order","don't stop","stop sharing my screen","never mind the noise and open Paint","show the bus stop","when does it stop","open the stop motion folder"})
    Check("C2",!Is("Popup","StopWords",q),$"“{q}” ends everything");

// F12. Skydive users cannot approve by voice. Ours must be exact, live and unexpired.
Check("F12",Is("Popup","CodeMatches","approve this step",7,100L,200L),"the approval words work during a review");
foreach(string q in new[]{"yes","ok","approve","sure go ahead","don't approve this step","approve this step and send it","approve that","approve this step?"})
    Check("F12",!Is("Popup","CodeMatches",q,7,100L,200L),$"“{q}” approves");
Check("F12",!Is("Popup","CodeMatches","approve this step",0,100L,200L),"approval without a review does nothing");
Check("F12",!Is("Popup","CodeMatches","approve this step",7,200L,200L),"approval after the review expired does nothing");

// C4. Only four harmless commands exist, and preparing a draft can never submit it.
foreach(string q in new[]{"run whoami","run hostname","run ipconfig","run getmac"})Check("C4",Call("Popup","Diagnostic",q)!=null,q+" is available");
foreach(string q in new[]{"run powershell","run cmd","run format c:","run del *","run ipconfig /release","run whoami & del *","run hostname | more","run reg delete","run shutdown","run"})
    Check("C4",Call("Popup","Diagnostic",q)==null,$"“{q}” runs a command");
foreach(string label in new[]{"Send","Submit","Create","Finish","Book now","Save","Next","Continue","OK"})
    Check("C4",!Is("DraftEvidence","AllowedDraftStep","click","4",$"Click Button “{label}” in Form"),$"a draft may press “{label}”");
foreach(string key in new[]{"Enter","enter","Space","Ctrl+A","Backspace"})Check("C4",!Is("DraftEvidence","AllowedDraftStep","key",key,$"Press {key} in Form"),$"a draft may press {key}");
Check("C4",!Is("DraftEvidence","AllowedDraftStep","open","Mail","Open Mail"),"a draft may open an app");
Check("C4",Is("DraftEvidence","AllowedDraftStep","click","4","Click Edit “Name” in Form"),"a draft can still choose a field");

// V1. "Show me where" must point. It may not turn into a press.
foreach(var (q,label) in new[]{("show me where to click export","export"),("where should i click to open settings","settings"),("point to the save button","save"),("highlight the share button","share"),("can you point me to the filters menu","filters")}){
    var guide=(string?)Call("Desktop","GuideLabel",q);
    Check("V1",guide!=null && guide.Contains(label,StringComparison.OrdinalIgnoreCase),$"“{q}” is not a guide to {label}: {guide??"nothing"}");
    Check("V1",!Is("Popup","KnownAction",q),$"“{q}” counts as an action");
}
foreach(string q in new[]{"where is london","click the export button","where is my order"})Check("V1",Call("Desktop","GuideLabel",q)==null,$"“{q}” becomes a guide");

// S4 and V2. Three displays, one above and one to the left of the main one.
var monitor=Of("Desktop+Monitor");
object Display(int number,Rectangle bounds,bool primary)=>Activator.CreateInstance(monitor,number,@"\\.\DISPLAY"+number,bounds,primary)!;
Rectangle Bounds(object m)=>(Rectangle)monitor.GetProperty("Bounds",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(m)!;
var main=new Rectangle(0,0,2560,1440);var left=new Rectangle(-1080,-200,1080,1920);var above=new Rectangle(300,-1080,1920,1080);
var screens=Array.CreateInstance(monitor,3);
screens.SetValue(Display(1,main,true),0);screens.SetValue(Display(2,left,false),1);screens.SetValue(Display(3,above,false),2);
Rectangle? Pick(string q){try{return Call("Desktop","SelectMonitor",q,screens,screens.GetValue(0)) is {} m?Bounds(m):null;}catch(InvalidOperationException){return Rectangle.Empty;}}
foreach(var (q,want) in new[]{("what is on my left monitor",left),("look at the second screen",left),("look at monitor 3",above),("what is on the top display",above),("read the vertical monitor",left),("what is on my main screen",main)})
    Check("S4",Pick(q)==want,$"“{q}” chose {Pick(q)?.ToString()??"nothing"}");
foreach(string q in new[]{"look at monitor 7","look at the other monitor"})Check("S4",Pick(q)==Rectangle.Empty,$"“{q}” must ask which display, not guess");
foreach(var (q,panel,shape) in new[]{("draw a red circle on monitor 2",left,"circle"),("put a rectangle on the top display",above,"rectangle"),("add a note that says start here on my main screen",main,"")}){
    var mark=Call("Desktop","ReadMark",q,screens,null);
    var p=mark?.GetType().GetProperty("Panel",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(mark);
    var at=(Point?)mark?.GetType().GetProperty("Position",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(mark);
    var kind=(string?)mark?.GetType().GetProperty("Shape",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(mark);
    Check("V2",p!=null && Bounds(p)==panel && panel.Contains(at!.Value) && kind==shape,$"“{q}” is not placed on that display");
}
foreach(string q in new[]{"don't draw a circle on monitor 2","draw a circle in paint on monitor 2","how would I draw a circle on monitor 2"})
    Check("V2",Call("Desktop","ReadMark",q,screens,null)==null,$"“{q}” draws");

// F3. Reported cause: input sent from inside the app's own mouse hook.
using(var file=File.OpenRead(dll))using(var pe=new PEReader(file)){
    var data=pe.GetMetadataReader();
    var imports=data.MethodDefinitions.Select(h=>data.GetMethodDefinition(h).GetImport()).Where(i=>!i.Name.IsNil).Select(i=>data.GetString(i.Name)).ToHashSet();
    Check("F3",imports.Contains("SendInput"),"imports could be read");
    Check("F3",!imports.Any(i=>i.StartsWith("SetWindowsHookEx")),"a global hook was added. Prove that it never sends input, then update this check.");
    // A2. The limit is written in the reply that the person sees.
    var texts=new List<string>();
    for(var h=MetadataTokens.UserStringHandle(0);;){h=data.GetNextHandle(h);if(h.IsNil)break;texts.Add(data.GetUserString(h));}
    // Eight steps is still the end while longer jobs are switched off.
    Check("A2",texts.Any(t=>t.StartsWith("That is the most I do for one job")),"a task always ends at eight steps again");
}
// A1. What the general planner can choose.
var rules=(string)Of("Operator").GetField("Rules",Any)!.GetRawConstantValue()!;
foreach(string action in new[]{"click","type","key","scroll","switch","open"})Check("A1",rules.Contains("\n"+action),$"the planner can {action}");
foreach(string action in new[]{"drag","double","right"})Check("A1",System.Text.RegularExpressions.Regex.IsMatch(rules,@"(?m)^"+action+":"),$"the planner can {action}");
// Said out loud, with the lead-ins people use. Windows, sliders and sound keep their own routes.
foreach(string q in new[]{"Could you double-click report for me?","please right click this","okay, drag report.pdf to the Trip folder","drag all photos into Trip"}){
    string words=(string)Call("Actions","CommandText",q)!;
    Check("A1",Call("MouseWords","Read",words)!=null && Call("Desktop","WindowGoal",q)==null && Call("Desktop","ToolbarIntent",q)==null,$"“{q}” doesn't reach the mouse");
}
foreach(string q in new[]{"drag this window to monitor 2","drag the volume slider to 50","please don't right click save"})
    Check("A1",Call("MouseWords","Read",(string)Call("Actions","CommandText",q)!)==null,$"“{q}” must not reach the mouse");
// A3. The old blue shapes keep their own way. Everything else is drawn with the mouse.
foreach(string q in new[]{"Could you open Paint and draw a red star for me?","draw a house and a tree in Paint please","draw a dragon in paint"})
    Check("A3",Call("PaintSketch","Read",(string)Call("Actions","CommandText",q)!,false)!=null && Call("Desktop","PaintGoal",q)==null && Call("Apps","AppRequest",q)==null && Call("Desktop","WindowGoal",q)==null,$"“{q}” isn't drawn in Paint");
Check("A3",Call("Desktop","PaintGoal","Open Paint and draw a blue circle") is "circle","the blue circle lost its own way");

// The map itself. A behavior may not be claimed without a check that exists.
string root=AppContext.BaseDirectory;
while(root!=null! && !File.Exists(Path.Combine(root,"docs","SKYDIVE-SCORECARD.md")))root=Path.GetDirectoryName(root)!;
if(root==null)throw new InvalidOperationException("Run this from the repository.");
var rows=File.ReadAllLines(Path.Combine(root,"tests","skydive-behaviors","behaviors.tsv")).Where(l=>l!="" && l[0]!='#').Select(l=>l.Split('\t')).ToArray();
bool sound=rows.All(r=>r.Length==4 && r[2] is "rules" or "other" or "windows" or "none") && rows.Select(r=>r[0]).Distinct().Count()==rows.Length;
if(!sound){failed++;Console.WriteLine("FAIL map has a broken or repeated line");}
foreach(var r in rows){
    if(r[2]=="rules" && !used.Contains(r[0]) || r[2]=="other" && !Path.Exists(Path.Combine(root,r[3]))){failed++;Console.WriteLine($"FAIL {r[0]} has no check");}
}
foreach(string id in used.Where(id=>rows.All(r=>r[0]!=id || r[2]!="rules"))){failed++;Console.WriteLine($"FAIL {id} is missing from the map");}
Console.WriteLine($"{passed} passed, {failed} failed, {gaps} known gaps, {closed} gaps now closed. {rows.Count(r=>r[2]=="rules")} behaviors checked here, {rows.Count(r=>r[2]=="other")} by other tests, {rows.Count(r=>r[2]=="windows")} need Windows.");
return failed==0?0:1;
