using DrewOrbit;

// The window, the picture and the planner are scripted. Only their use is counted.
int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
const string Goal="switch to the Tools tab then click Filters";
SeenControl home=new(1,"TabItem","Home",true),tools=new(2,"TabItem","Tools"),filters=new(3,"Button","Filters");
async Task<Proposal?> Next(string goal,List<string> steps,params SeenControl[][] views){
    Fake.Views=new(views);Fake.Pictures=Fake.Catalogs=Fake.Plans=Fake.Reads=0;Fake.During=null;
    return await Operator.Next(new Brain(),goal,1,steps,default);
}
bool Cheap()=>Fake.Pictures==0 && Fake.Catalogs==0 && Fake.Plans==0;

var step=await Next(Goal,[],[home,tools,filters]);
Check(step is {Action:"click",Value:"2"} && step.View==Fake.Last,"the named tab is chosen from the view just read");
Check(Cheap(),$"choosing the tab takes no picture and no app list, took {Fake.Pictures} and {Fake.Catalogs}");
step=await Next(Goal,["Click TabItem Tools"],[home with{Selected=false},tools with{Selected=true},filters with{Id=9}]);
Check(step is {Action:"click",Value:"9"} && step.View==Fake.Last && Cheap(),"the named control is found again after the switch, just as cheaply");
step=await Next(Goal,["Click TabItem Tools"],[home,tools,filters],[home with{Selected=false},tools with{Selected=true},filters with{Id=7}]);
Check(step is {Action:"click",Value:"7"} && Fake.Reads==2 && step.View==Fake.Last && Cheap(),"a tab that opens late is waited for, and its new view is used");
step=await Next(Goal,[],[home,tools,tools with{Id=4}]);
Check(step is {Action:"stop"} && Cheap(),"two tabs with that name still ask, without a picture");
step=await Next(Goal,["Click TabItem Tools"],[tools with{Selected=true},filters,filters with{Id=4}]);
Check(step is {Action:"stop"} && Cheap(),"two controls with that name still ask");
step=await Next(Goal,[],[home]);
Check(Fake.Pictures==1 && Fake.Catalogs==1 && Fake.Plans==1,"no such tab still gets the full look");
step=await Next("open the menu and then show the help page",[],[home]);
Check(Fake.Pictures==1 && Fake.Plans==1,"another request still gets the full look");
// "Sort it by new": the list first, then the entry that was not there before. The list may take a moment to open.
{
    SeenControl sort=new(1,"Button","Sort by: Relevance"),make=new(2,"Button","New post"),fresh=new(8,"MenuItem","New"),hot=new(9,"MenuItem","Hot");
    var job=new LongTask();
    async Task<Proposal?> Two(List<string> steps,params SeenControl[][] views){Fake.Views=new(views);Fake.Pictures=Fake.Catalogs=Fake.Plans=Fake.Reads=0;return await Operator.Next(new Brain(),"sort it by new",1,steps,default,null,null,job);}
    step=await Two([],[sort,make]);
    Check(step is {Action:"click",Value:"1",Listed:false} && step.View==Fake.Last && Fake.Plans==0,"the button that opens the list is the first press");
    step=await Two(["Click Button “Sort by: Relevance” in Posts"],[sort,make],[sort,make],[sort,make,hot,fresh]);
    Check(step is {Action:"click",Value:"8",Listed:true} && step.View==Fake.Last && Fake.Plans==0,"the entry is the second press, also when the list opens late");
    step=await Two(["Click Button “Sort by: Relevance” in Posts","Click MenuItem “New” in Posts"],[sort,make]);
    Check(step?.Action!="click" && Fake.Plans==0,$"and then nothing more is pressed: {step?.Action} {step?.Value} {Fake.Plans} {job.Unlisted.Length}"); // The made-up window never changes, so it may only say what it pressed.
    job.Unlisted=["Button Sort by: Relevance"];
    step=await Two(["Click Button “Sort by: Relevance” in Posts"],[sort]);
    Check(Fake.Plans==1 && job.Unlisted.Length==0,"a list that did not open is left to the model, once, with the newest reading");
}
step=await Next("right-click Filters",[],[home,filters]);
Check(step is {Action:"stop"} && Cheap() && Fake.Reads==0,"a right-click that is switched off never becomes a plain click");
step=await Next(Goal,["Click TabItem Tools","Click Button Filters"],[tools with{Selected=true},filters]);
Check(Fake.Pictures==1 && Fake.Plans==1,"later steps still get the full look");

// The buttons of the window and the browser are no answer to a question about the page.
{
    SeenControl radio=new(1,"Hyperlink","Vintage radios"),find=new(2,"Button","Search"),reload=new(3,"Button","Reload",WindowOwn:true),small=new(4,"Button","Minimize",WindowOwn:true),tab=new(5,"TabItem","Shop",WindowOwn:true),shut=new(6,"Button","Close");
    SeenControl[] all=[radio,find,reload,small,tab,shut];
    string tree="Target: Shop\nText [row 1/5]: 3 Button up\n"+string.Join("\n",all.Select(c=>$"{c.Id} {c.Kind} {c.Name} [row 1/5]"));
    string For(string goal)=>WindowButtons.LeftOut(tree,all,goal);
    foreach(string goal in new[]{"find me an old radio","where can I park","show me the cheapest one"}){
        string left=For(goal);
        Check(!left.Contains("Reload") && !left.Contains("Minimize") && left.Contains("1 Hyperlink Vintage radios") && left.Contains("2 Button Search") && left.Contains("5 TabItem Shop") && left.Contains("6 Button Close") && left.Contains("Button up"),"only the page's own buttons for: "+goal);
    }
    foreach(string goal in new[]{"reload this","make this window smaller","minimize it","go back","load it again in the browser"})Check(For(goal)==tree,"nothing is left out for: "+goal);
    string native=WindowButtons.LeftOut("1 Button Restore Down\n2 Button Reload",[new(1,"Button","Restore Down",WindowOwn:true),new(2,"Button","Reload")],"show me the invoices");
    Check(native=="2 Button Reload","in another program only the title buttons are left out");
    SeenControl[] bin=[new(1,"Button","Restore"),new(2,"Button","Restore",WindowOwn:true)];
    Check(WindowButtons.LeftOut("1 Button Restore\n2 Button Restore",bin,"recover the file I deleted")=="1 Button Restore","the program's own Restore stays, the one of the frame goes");
    foreach(string named in new[]{"zoom in icon","gear","moon icon","bigger text icon","plus","expand icon"})Check(new[]{"Minimize","Maximize","Restore Down","Close"}.All(b=>WindowButtons.NotMeant(named,b,true)),"no button of the window is meant by: "+named);
    foreach(var (named,button) in new[]{("maximize icon","Maximize"),("minimise button","Minimize"),("full screen icon","Maximize"),("bigger","Maximize"),("the button that makes the window smaller","Minimize"),("x","Close"),("red cross","Close"),("close button","Close"),("exit","Close"),("restore","Restore")})
        Check(!WindowButtons.NotMeant(named,button,true),button+" can be meant by: "+named);
    Check(!WindowButtons.NotMeant("bring back icon","Restore",false) && !WindowButtons.NotMeant("zoom in icon","Zoom in",false) && !WindowButtons.NotMeant("shut menu icon","Close menu",false),"the program's own buttons stay");
}

// A switch further down the page. Its state counts before the press, and a second thing of that name brings a question.
foreach(var (on,twins,want) in new[]{(true,false,"done"),(true,true,"done"),(false,false,"click"),(false,true,"click")}){
    Fake.Far=true;Fake.On=on;Fake.Twins=twins;
    step=await Next("turn on email notifications",[],[home]);
    Check(step?.Action==want && (want=="done"?step.Value.Contains("already on"):step.Value=="4" && step.Unsure==twins && step.View==Fake.Last),$"further down, on={on}, twins={twins}: {step?.Action} {step?.Value} unsure={step?.Unsure}");
    Fake.Far=Fake.On=Fake.Twins=false;
}

// Stop during a slow read of the window. The read itself has to notice, not only the one waiting for it.
foreach(var (what,goal,steps,at) in new (string,string,List<string>,int)[]{("the first read",Goal,[],1),("a wait for the tab",Goal,["Click TabItem Tools"],2),("a second look for a link","click Filters",[],2)}){
    using var stop=new CancellationTokenSource();
    Fake.Views=new([[home,tools,filters],[home,tools,filters],[home,tools,filters]]);Fake.Pictures=Fake.Catalogs=Fake.Plans=Fake.Reads=0;Fake.Link=what.Contains("link");
    var noticed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    Fake.During=token=>{if(Fake.Reads!=at)return;stop.Cancel();noticed.TrySetResult(token.IsCancellationRequested);token.ThrowIfCancellationRequested();};
    bool stopped=false;
    try{await Operator.Next(new Brain(),goal,1,steps,stop.Token);}catch(OperationCanceledException){stopped=true;}
    bool heard=await Task.WhenAny(noticed.Task,Task.Delay(3000))==noticed.Task && noticed.Task.Result;
    await Task.Delay(50);
    Check(stopped && heard && Fake.Pictures==0 && Fake.Catalogs==0,$"stop reaches {what}, heard={heard}");
    Fake.Link=false;
}
Console.WriteLine(failed==0?$"All {passed} passed.":$"{failed} failed, {passed} passed.");
return failed==0?0:1;

static class Fake{
    internal static Queue<SeenControl[]> Views=new();
    internal static int Pictures,Catalogs,Plans,Reads;
    internal static bool Link,Far,Twins,On; // Far: the name stands further down. Twins: more than one has it. On: it is a switch that is on.
    internal static object? Last;
    internal static Action<CancellationToken>? During;
}
namespace System.Windows.Automation{public static class SelectionItemPattern{public static readonly object IsSelectedProperty=new();}public enum ToggleState{Off,On}public static class TogglePattern{public static readonly object ToggleStateProperty=new();}}
namespace DrewOrbit{
    internal sealed record Proposal(string Action,string Value,int X,int Y){public string? Image{get;init;}public object? View{get;init;}public bool Chosen{get;init;}public string To{get;init;}="";public bool Meant{get;init;}public bool More{get;init;}public bool Unsure{get;init;}public bool Listed{get;init;}}
    // None of these takes part in the choice of a tab and a control that are both named.
    static class LongerJobs{internal static bool On=>false;}
    internal sealed class LongTask{
        internal string[] Unlisted=[];
        internal static string Mark(string tree,string? image,string facts="")=>"";
        internal List<string>? Taken=null;internal string? Picture;internal string Opened="";internal bool Automatic=false;internal List<string> Notes=[];internal bool Late(string mark)=>false;
        internal void Shown(string tree,nint h){}internal void Read(nint h,string title,string tree,Func<string,string>? clean=null,string goal=""){}internal string? Earlier(nint h)=>null;
        internal void Saw(string mark){}internal bool? Changed=>null;internal bool NeedsProof=>false;
        internal List<string> Log()=>[];internal List<string> LogOf(nint h)=>[];internal bool Doubt(string s)=>false;internal bool MayRepeat(string a,string b,string c)=>false;
    }
    sealed record MouseWords(string Act,bool Whole){internal static MouseWords? Read(string s)=>s.StartsWith("right-click")?new("right",true):null;internal static bool Several(string s)=>false;}
    static class Took{internal static void Note(string s){}}
    static class PictureChange{internal static byte[]? Small(string? s)=>null;internal static bool Seen(byte[]? a,byte[]? b)=>false;}
    static class BestChoice{internal static string Short(string s,int most)=>s;}
    static class WholeJob{
        internal sealed record Saving(string Name);internal sealed record Choice(string Id,string Label);
        internal static bool Several(string s)=>false;internal static string[] Parts(string s)=>[s];internal static Saving? Save(string s)=>null;
        internal static Choice? NextNamed(string goal,IReadOnlyCollection<Choice> shown,IEnumerable<string> pressed)=>null;
        internal static string WithoutFrame(string tree,string goal,bool browser)=>tree;internal static string ListLines(string goal,string text)=>text;
    }
    static class HereFirst{internal static bool Stranger(string goal,string app)=>false;}
    static class SaidControl{internal static PickControl.Thing? Find(string goal,PickControl.Thing[] things,out bool sure){sure=false;return null;}}
    static class PickControl{internal static bool OpensOnly(string k,string g)=>false;
        internal const int TellMs=1500;internal sealed record Thing(int Id,string Name,string Kind="");internal sealed record Found(Thing Thing,bool More,bool Sure);
        internal static bool Possible(string goal)=>Fake.Far;
        internal static Task<Found?> Pick(string request,string title,string opened,Thing[] things,Func<string,string,string,int,CancellationToken,Task<string>> ask,CancellationToken t)=>Task.FromResult<Found?>(null);
    }
    static class SkillHint{internal static string Text=>"";}
    static class SmallIcon{
        internal static bool Together=>false;internal static Task<string> AskOnce(Brain b,string q,string? p,string g,int n,CancellationToken t,string r="")=>Task.FromResult("");internal static string Named(string s)=>"";internal static object? Placed(string s)=>null;
        internal static Task<Proposal?> Find(Brain b,nint h,string goal,string image,SeenControls seen,CancellationToken t,Task<Proposal?>? words=null)=>Task.FromResult<Proposal?>(null);
    }
    static class PaintSketch{internal static string ModelRules=>"";internal static System.Drawing.PointF[][]? FromModel(string s)=>null;}
    static class PlanAgain{
        internal sealed class Time{}internal const string Which="";
        internal static string? Without(string a,string b,string c)=>null;internal static string Label(string a,string b)=>"";internal static bool Better(string a,string b,string c)=>false;
        internal static Task<bool> OutOfPlace(Brain b,string goal,string label,CancellationToken t,Time time)=>Task.FromResult(false);
        internal static bool Uninvited(string a,string b)=>false;internal static string Whole(string plan,string tree,string goal,List<string> steps)=>plan;
    }
    public sealed class Brain{public bool OnlineVision=>false;internal Task<bool>? Before(nint h,CancellationToken t)=>null;internal sealed record Looked;internal Looked? Judge(nint h,bool all,CancellationToken t,Task<bool>? before=null)=>null;internal Task<string?> Help(string rules,string prompt,string? image,CancellationToken t,string about,Looked? view)=>Task.FromResult<string?>(null);internal object? Online=>null;internal Task<string> Short(string q,string? p,string g,int n,CancellationToken t,string r)=>Task.FromResult("");internal Task<string> PlanCheck(string rules,string prompt,CancellationToken t,string goal)=>Task.FromResult("{}");public Task<string> Plan(string rules,string prompt,string? image,CancellationToken t,string goal){Fake.Plans++;return Task.FromResult("{\"action\":\"stop\",\"value\":\"planner\"}");}}
    public sealed class DraftEvidence{public string? Context;public void Observe(string s){}internal static string Filter(string s)=>s;internal string? Value(string s)=>null;}
    static class Intent{internal static bool IsDiscussion(string s)=>false;}
    static class Actions{internal static string CommandText(string s)=>s;}
    static class Apps{internal static string Catalog(string s){Fake.Catalogs++;return "";}}
    static class ScreenText{internal static Task<string?> Observe(string image,CancellationToken t,string goal,params object?[] more)=>Task.FromResult<string?>(null);}
    static partial class Operator{
        const string Rules="";
        // The rules for one named place and for the end of a request have their own test, named-step.
        internal const string AlreadyDone="";
        static string Name(string step)=>System.Text.RegularExpressions.Regex.Match(step,@"^Click \w+ (?:“(?<n>.*?)”|(?<n>.+$))").Groups["n"].Value;
        static string Without(string view,string id)=>view;static List<string> Noted(List<string> steps,string? note)=>steps;
        static Proposal? NamedStep(string goal,SeenControl[] items)=>null;static Proposal? NamedLeft(string goal,SeenControl[] items,List<string> steps)=>null;static Proposal? Beside(string goal,SeenControl[] items,List<string> steps)=>null;
        static bool PressedAsAsked(string goal,List<string> steps)=>false;static bool OnceMore(string goal,List<string> steps,string again)=>false;static bool StartsSearch(string goal,List<string> steps)=>false;
        static bool MayBeFinished(string goal,List<string> steps,string step,bool allowed)=>false;
        static System.Text.RegularExpressions.Match? FindBox(string goal,System.Text.RegularExpressions.MatchCollection edits)=>null;
        static readonly Func<nint,string,string,CancellationToken,Task<Proposal?>>? Locate=null;
        static string Guide(string goal,string? view=null)=>"";
        static string Capture(nint h,bool native=false){Fake.Pictures++;return "picture";}
    }
    public static partial class Desktop{
        internal static bool SortChoice(string kind,string label,string goal)=>false;
        internal sealed record Further(PickControl.Thing[] Things,int Best);internal static Task<Further?> FindFurther(nint h,string goal,CancellationToken t)=>Task.FromResult(Fake.Far?new Further([new(1,"Email notifications","CheckBox")],9):null);internal static Task<bool> Several(nint h,Further f,PickControl.Thing t,CancellationToken c)=>Task.FromResult(Fake.Twins);
        internal static int NameFits(string goal,string name)=>Fake.Far?9:0;internal static bool FurtherFirst(int a,int b)=>Fake.Far;
        internal static int Reach(nint h,string goal,Further f,PickControl.Thing t,out SeenControls seen,CancellationToken c){seen=Fake.Far?new(Fake.Last=new object(),[]):SeenControls.None;return Fake.Far?4:0;}
        internal sealed class Element(bool selected){internal object GetCachedPropertyValue(object p,bool ignore)=>selected;}
        sealed record Item(string Kind,string Label,Element Element);
        sealed record View(List<Item> Items){internal List<Item> Captions=[];public HashSet<int> WindowOwn=new();}
        internal static string Take(nint h,string goal,PickControl.Thing thing,bool sure)=>Fake.Far?thing.Id.ToString():"";internal static bool Doubtful=>false;internal static bool OnlyUnnamed(string s)=>false;internal static bool AnsweredFor(nint h,string goal)=>false;internal static PickControl.Thing[] Pressable(nint h,string goal="")=>[];
        internal static string AlreadySo(nint h,string id,string goal)=>Fake.On && id=="4"?"“Email notifications” is already on.":"";internal static object? AskPress(nint h,string value,string goal)=>null;internal static bool LastingEffect(string s)=>false;
        internal static string Name(nint h)=>"";internal static string AskedLabel(string goal)=>goal;internal static string NamedView(string goal)=>goal;internal static bool RestIsHere(string goal,string link,(string,string)[] items,string[] texts)=>false;
        internal static string? PageWords(nint h)=>null;internal static Task<string> ReadPage(nint h,CancellationToken t)=>Task.FromResult("");internal static WholeJob.Choice[] Choices(nint h)=>[];
        internal static bool Automatic(nint h,string action,string value,string goal,string said)=>false;
        internal sealed record Blank(string Id,string Label,bool Focused);internal static List<Blank> BlankFields(nint h)=>[];
        // The real one also knows small words and spoken forms.
        internal static bool Unrelated(string goal,string label)=>!label.ToLowerInvariant().Split(' ').Intersect(goal.ToLowerInvariant().Split(' ')).Any();
        internal static string Agreed(nint h,string goal)=>"";
        internal static string Listed(nint h,string value)=>"";
        static string InspectCore(nint h,bool preview,string goal,out SeenControls seen,CancellationToken ct=default){
            Fake.Reads++;Fake.During?.Invoke(ct);
            var items=Fake.Views.Count>1?Fake.Views.Dequeue():Fake.Views.Peek();
            Fake.Last=new object();seen=new(Fake.Last,items);
            return "1 Button a\n2 Button b\n3 Button c";
        }
        internal static void InspectPointer(nint h){}
        internal static bool NothingBeside(string s)=>false;
        internal static bool ShowControl(nint h,string label,CancellationToken t)=>false;
        internal static Proposal? DirectMouse(nint h,MouseWords w)=>null;
        internal static (string,int,int) PointedTarget(nint h)=>("",0,0);
        internal static string GroundPoint(nint h,int x,int y,string goal)=>"";
        internal static bool AtPointer(string s)=>false;
        internal static bool Sensitive(string s)=>false;
        internal static string TabName(string s)=>s;
        internal static bool ClickComplete(string goal,string done)=>false;
        internal static string DirectLabel(string goal)=>Fake.Link?"filters":"";
        internal static string DirectClick(nint h,string goal,out string clarify){clarify="";return "";}
        internal static bool Browser(nint h)=>Fake.Link;
        internal static string WindowList()=>"";
        internal static string Describe(nint h,string action,string value,int x,int y)=>"";
    }
}
