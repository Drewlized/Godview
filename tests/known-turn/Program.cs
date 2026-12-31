using System.Drawing;
using System.Text.RegularExpressions;
using DrewOrbit;

// Runs the real code between a request and the fast loop. The window, GODVIEW's own window and Windows are stand-ins.
int failed=0,count=0;
await Popup.Trials((ok,name)=>{count++;if(!ok)failed++;Console.WriteLine((ok?"PASS ":"FAIL ")+name);});
Console.WriteLine(failed==0?count+" checks passed.":failed+" of "+count+" failed.");
return failed;

namespace DrewOrbit{
    static class Actions{internal static string CommandText(string s)=>Regex.Replace(s.Trim(),"[.!?]+$","");}
    static class DraftEvidence{internal static bool IsDraft(string s)=>s.StartsWith("draft");}
    static class Intent{internal static bool IsDiscussion(string s)=>s.StartsWith("how ") || s.EndsWith("please thanks");}
    sealed class MouseWords{internal static MouseWords? Read(string s)=>Regex.IsMatch(s,"^(?:double|right)-click ")?new():null;}
    static class ClearView{internal static Task<IDisposable> Begin(object p,nint h,CancellationToken t)=>Task.FromResult<IDisposable>(new Nothing());sealed class Nothing:IDisposable{public void Dispose(){}}}
    public static partial class Desktop{
        internal readonly record struct Activity(int At,nint Window);
        internal static nint Front=7;
        internal static Task<Activity> ReadyForRequest(CancellationToken t)=>Task.FromResult(new Activity(1,Front));
        internal static bool AtPointer(string s)=>s.Contains("here");
        internal static bool LastingEffect(string s)=>Regex.IsMatch(s,"(?i)delete|send");
        // The screen the stand-in window shows.
        internal static readonly List<string> Shown=[];
        internal static readonly List<string> Did=[];
        internal static readonly Dictionary<string,Action> On=[];
        internal static readonly HashSet<string> Asks=new(StringComparer.OrdinalIgnoreCase);
        internal static int Screens;
        internal sealed class FastDesk(nint h,Activity idle,FastHost host):IFastWorld{
            internal static bool PressesOn=true,SkillsOn=true;
            internal static FastDesk? For(nint h,Activity idle,FastHost host)=>new(h,idle,host);
            internal Activity Idle{get;private set;}=idle;
            internal nint Active=>h;
            internal static IFastWays? Other;
            internal IFastWays? Ways=>Other;
            internal FastScreen From(FastScreen screen)=>screen;
            internal bool Looking,Looked;
            Action<FastChange>? ear;
            public Rectangle Area=>new(0,0,1000,1000);
            public string Title=>"Music";
            public IDisposable Listen(Action<FastChange> changed){ear=changed;return new End(()=>ear=null);}
            public bool SameWindow()=>Front==h;
            public Task Hold(CancellationToken token)=>host.Checkpoint(token);
            static Rectangle Box(int i)=>new(10,10+i*50,100,30);
            public Task<FastSeen> Find(FastTarget t,CancellationToken token){lock(Shown)return Task.FromResult(FastSeen.Join(t.Names.Select(n=>{
                int i=Shown.FindIndex(s=>FastScope.Words(s)==FastScope.Words(n));return i<0?new FastSeen(SceneMatch.Missing):new FastSeen(SceneMatch.Unique,Box(i),Shown[i]);})));}
            internal Task<FastScreen?> Screen(CancellationToken token){Screens++;lock(Shown)return Task.FromResult<FastScreen?>(new("music","Music",Shown.Select(s=>new FastControl(s,"Button")).ToArray()));}
            public FastMay Expected(KnownStep s)=>host.AskAll || Asks.Contains(s.Name![0])?FastMay.Ask:FastMay.Go;
            public Task<FastMay> May(KnownStep s,FastSeen at,CancellationToken token){
                lock(Shown)host.Saw?.Invoke(string.Join("\n",Shown.Select((x,i)=>i+" Button "+x)));
                var may=Expected(s);var second=host.Judge?.Invoke(new("click",at.Label,"Button","music","Music"))??FastMay.Go;
                return Task.FromResult(second>may?second:may);
            }
            public Task<bool> Act(KnownStep s,FastSeen at,CancellationToken token){
                string text="Click Button “"+at.Label+"” in Music";
                if(host.Refuse?.Invoke("click",at.Label,text) is {} why)throw new FastStop(why);
                try{host.RequireReady();}catch(InvalidOperationException){return Task.FromResult(false);}
                lock(Shown){Did.Add(at.Label);if(On.TryGetValue(at.Label,out var then))then();}
                Idle=new(Idle.At+1,h);host.Did?.Invoke("click",at.Label,text);
                ear?.Invoke(new(FastSignal.Content,default));
                return Task.FromResult(true);
            }
            public Task<(bool? On,string? Text)> State(KnownStep s,FastSeen at,CancellationToken token)=>Task.FromResult<(bool?,string?)>((null,null));
            public Task Consent(string q,string b,CancellationToken token)=>host.Consent!(q,b,token);
            public IDisposable Person(string what){host.Tell?.Invoke(what);return new End(()=>{});}
            sealed class End(Action end):IDisposable{public void Dispose()=>end();}
        }
    }
    // Menus that hold buttons, and buttons that are greyed out.
    sealed class Folded(Dictionary<string,string[]> inside,string[] grey):IFastWays{
        readonly HashSet<string> open=[];
        public Task<WayView?> Survey(CancellationToken t){lock(Desktop.Shown)return Task.FromResult<WayView?>(new("music",false,false,0,[..Desktop.Shown.Select(n=>new WayControl(n,"Button",Open:inside.ContainsKey(n)?open.Contains(n):null)),..grey.Select(n=>new WayControl(n,"Button",Enabled:false))]));}
        public Task<bool> Show(WayControl c,CancellationToken t)=>Task.FromResult(false);
        public Task<bool> Page(int part,bool first,string name,CancellationToken t)=>Task.FromResult(false);
        public Task Return(int part,CancellationToken t)=>Task.CompletedTask;
        public Task<bool> Open(WayControl c,CancellationToken t){open.Add(c.Name);lock(Desktop.Shown)Desktop.Shown.AddRange(inside[c.Name]);return Task.FromResult(true);}
        public Task<bool> Close(WayControl c,CancellationToken t){open.Remove(c.Name);lock(Desktop.Shown)foreach(string n in inside[c.Name])Desktop.Shown.Remove(n);return Task.FromResult(true);}
        public Task Clear(KnownStep f,CancellationToken t)=>Task.CompletedTask;
        public Task<string?> Front(WayControl c,CancellationToken t)=>Task.FromResult<string?>("");
    }
    public partial class Popup{
        sealed class Part{internal bool? IsChecked=true;}
        // What "continue" remembers has its own tests.
        sealed class Remembered{internal void Sending(string d){}internal void Finished(string d){}}
        readonly Remembered? workingTask=null;
        // The answer to "is this a name or a headline?", and what was asked.
        string? kind;readonly List<string> kinds=[];
        partial void NameAsker(ref Func<string,string,string,CancellationToken,Task<string>>? ask){if(kind!=null)ask=(_,prompt,_,_)=>{kinds.Add(prompt);return kind=="fails"?throw new IOException("no model"):Task.FromResult(kind);};}
        readonly Part Navigate=new();bool check=false,Live=false,askedOverSound=false;string recent="";
        readonly List<string> asked=[],said=[],history=[];int complete;
        Func<bool> yes=()=>true;
        sealed class Now{
            internal readonly struct Op(Task t){internal Task Task=>t;}
            internal readonly struct Op<T>(Task<T> t){internal Task<T> Task=>t;}
            internal Op InvokeAsync(Action a){a();return new(System.Threading.Tasks.Task.CompletedTask);}
            internal Op<T> InvokeAsync<T>(Func<T> f)=>new(System.Threading.Tasks.Task.FromResult(f()));
        }
        readonly Now Dispatcher=new();
        void Flow(int id,string s){} void State(int m,string s=""){} void Caption(string s){} void Thread(string q,string t)=>said.Add(t);
        void HistoryStep(int id,string s)=>history.Add(s); void HistoryComplete(int id)=>complete++;
        void RequireReadyToDispatch(){} Task TaskCheckpoint(CancellationToken t){t.ThrowIfCancellationRequested();return Task.CompletedTask;}
        Task Agree(string q,string text,string button,CancellationToken t){asked.Add(text);return yes()?Task.CompletedTask:Task.FromCanceled(new(true));}

        static Popup Fresh(params string[] shown){
            Desktop.Shown.Clear();Desktop.Shown.AddRange(shown);Desktop.Did.Clear();Desktop.On.Clear();Desktop.Asks.Clear();Desktop.Front=7;Desktop.Screens=0;
            Desktop.FastDesk.PressesOn=Desktop.FastDesk.SkillsOn=true;return new();
        }
        static void Opens(string button,string next)=>Desktop.On[button]=()=>Desktop.Shown.Add(next);
        static bool Did(params string[] what)=>Desktop.Did.SequenceEqual(what);
        internal static async Task Trials(Action<bool,string> Check){
            const string ask="click Library, then click Photos and then open Recent";
            List<string> steps=[],pressed=[];LongTask job=new(null,true);
            Task<KnownAnswer> Go(Popup p,string q,CancellationToken t=default){steps=[];pressed=[];job=new();return p.KnownPart(q,7,new(1,7),steps,pressed,job,t,1);}
            static KnownStep Press(string name,string? see=null)=>new(KnownDo.Press,[name],"Button",Then:see==null?null:new(See:[see]),Wait:800);

            var p=Fresh("Library");Opens("Library","Photos");Opens("Photos","Recent");Opens("Recent","Songs");
            Check(await p.KnownPresses(ask,7,default) && Did(),"a list of presses is known before a model is asked, and looking presses nothing");
            var a=await Go(p,ask);
            Check(a.Answer=="Clicked “Library”, “Photos” and “Recent”." && Did("Library","Photos","Recent"),"three presses, once each: "+a.Answer);
            Check(Desktop.Screens==1,"one reading of the window from the words to the plan: "+Desktop.Screens);
            Check(steps.Count==3 && job.Count==3 && pressed.Count==3 && p.history.Count==3 && p.complete==1 && a.Idle.At==4,"every press is counted for the whole job, in the history, and measured");
            // The same words again, later: the window is read again.
            Desktop.Did.Clear();Desktop.Shown.Clear();Desktop.Shown.Add("Library");Desktop.Screens=0;a=await Go(p,ask);
            Check(Desktop.Screens==1 && Did("Library","Photos","Recent"),"a second time it reads the window anew");
            // What was on the screen is not kept.
            bool Kept()=>typeof(Popup).GetField("glimpse",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(p)!=null;
            Check(!Kept(),"nothing read from the window is kept after the list");
            Desktop.Shown.Clear();Desktop.Shown.Add("Something else");
            Check(!await p.KnownPresses(ask,7,default) && !Kept(),"nor when it is no list for this window");
            Desktop.Shown.Clear();Desktop.Shown.Add("Library");
            bool list=await p.KnownPresses(ask,7,default),had=Kept();await Task.Delay(2300);
            Check(list && had && !Kept(),"nor when the list is not carried out");

            // A name on the screen that is longer than what was said.
            const string near="click recent and then click albums";
            foreach(var (kind,goes) in new[]{("name",true),("headline",false),("fails",false),((string?)null,false)}){
                p=Fresh("Recent songs","Albums");p.kind=kind;bool known=await p.KnownPresses(near,7,default);a=await Go(p,near);
                Check(known==goes && (goes?Did("Recent songs","Albums") && a.Answer=="Clicked “Recent songs” and “Albums”.":Did() && a.Answer==null),$"“recent” for “Recent songs”, the model says {kind??"nothing"}: {string.Join("|",Desktop.Did)} {a.Answer}");
                Check(p.kinds.All(k=>!k.Contains("click")),"the model never sees the request");
            }
            p=Fresh("Library","Albums");p.kind="name";await p.KnownPresses("click library and then click albums",7,default);Check(p.kinds.Count==0,"the exact name costs no question");
            p=Fresh("Library");Desktop.FastDesk.PressesOn=false;Opens("Library","Photos");Opens("Photos","Recent");
            Check(!await p.KnownPresses(ask,7,default) && (await Go(p,ask)).Answer==null && Did() && Desktop.Screens==0,"switched off: nothing is read or pressed");
            foreach(string q in new[]{"click Library","click Library here then Photos","how do I click Library then Photos","click Library then Photos please thanks","double-click Library then Photos","draft Library then Photos","play Library then Photos","don't click Library then Photos","click Library and then delete it","click Library then scrap that"}){
                p=Fresh("Library","Photos");Check(!await p.KnownPresses(q,7,default) && (await Go(p,q)).Answer==null && Did(),"stays on today's way: "+q);
            }
            p=Fresh("Library");p.Navigate.IsChecked=false;Check(!await p.KnownPresses(ask,7,default) && (await Go(p,ask)).Answer==null && Did(),"with automatic actions off, today's questions come");
            p=Fresh("Library");p.check=true;Check(!await p.KnownPresses(ask,7,default) && (await Go(p,ask)).Answer==null && Did(),"a request that is only checked presses nothing");
            p=Fresh("Library");Desktop.Front=8;Check(!await p.KnownPresses(ask,7,default) && Did(),"another window in front: nothing");

            p=Fresh("Library");Opens("Library","Photos");Desktop.Asks.Add("Photos");
            a=await Go(p,"click Library then click Photos");
            Check(a.Answer==null && Did("Library") && p.asked.Count==0 && steps.Count==1 && job.Count==1 && pressed.SequenceEqual(["Library"]) && a.Idle.At==2,"a step that needs a question goes on the ordinary way, which knows what was pressed");
            Check(p.complete==0,"a job that is not finished is not called complete");
            p=Fresh("Library");Desktop.On["Library"]=()=>Desktop.Front=9;
            a=await Go(p,"click Library then click Photos");
            Check(a.Answer?.Contains("another window")==true && Did("Library"),"another window came in front: stops and says so. "+a.Answer);
            p=Fresh("Library","Other");Desktop.On["Library"]=()=>{Desktop.Shown.Add("Photos");};Desktop.On["Photos"]=()=>Desktop.Front=9;
            a=await Go(p,"click Library then click Photos then click Recent");
            Check(a.Answer!=null && Did("Library","Photos") && p.complete==0,"the window changed after a later press: it doesn’t go on there. "+a.Answer);
            Check(KnownWords.Presses(new(FastWhy.WindowChanged,1,false,false),["Library"])=="Another window came in front, so I stopped. Before that I clicked “Library”.","a window that came in front between two presses ends it too");
            p=Fresh("Library","Photos");
            // Two looks alike in a row, and the job's own limits.
            job=new(null,true);steps=[];pressed=[];for(int i=0;i<LongTask.Most;i++){job.Saw("v"+i);job.Did("click","x"+i);}
            a=await p.KnownPart("click Library then click Photos",7,new(1,7),steps,pressed,job,default,1);
            Check(a.Answer?.Contains("the most I do for one job")==true && Did(),"the limit of the whole job counts here too");
            p=Fresh("Library");using(var stop=new CancellationTokenSource()){Desktop.On["Library"]=stop.Cancel;bool ended=false;
                try{await Go(p,ask,stop.Token);}catch(OperationCanceledException){ended=true;}
                Check(ended && Did("Library"),"“stop” ends it, with no answer and no further press");}

            Task<KnownResult> Skill(Popup x,string q,params KnownStep[] s)=>x.RunKnown(q,7,s,default,1);
            p=Fresh("Insert");Opens("Insert","Table");Opens("Table","Grid");
            var r=await Skill(p,"add a table",Press("Insert"),Press("Table","Grid"));
            Check(r is {Finished:true,Done:2,Checked:true,Text:"Done."} && Did("Insert","Table") && p.asked.Count==0 && p.complete==1,"a skill presses what the request never named");
            p=Fresh("Insert");Opens("Insert","Table");Desktop.Asks.Add("Insert");Desktop.Asks.Add("Table");Opens("Table","Grid");
            r=await Skill(p,"add a table",Press("Insert"),Press("Table","Grid"));
            Check(r.Finished && p.asked.SequenceEqual(["Press “Insert”, then “Table”?"]),"one question for both");
            p=Fresh("Insert");Desktop.Asks.Add("Insert");p.yes=()=>false;bool no=false;
            try{await Skill(p,"add a table",Press("Insert","Table"));}catch(OperationCanceledException){no=true;}
            Check(no && Did(),"without a yes nothing is pressed");
            p=Fresh("Insert");p.Navigate.IsChecked=false;Opens("Insert","Table");r=await Skill(p,"add a table",Press("Insert","Table"));
            Check(r.Finished && p.asked.Count==1,"with automatic actions off, a skill asks first");
            p=Fresh("Insert");r=await Skill(p,"add a table",Press("Insert","Table"));
            Check(r is {Finished:false,Sent:true,Done:0,Checked:false} && r.Text.Contains("didn’t see the result") && Did("Insert") && p.complete==0,"no result: said, and not pressed again. "+r.Text);
            p=Fresh("Home");r=await Skill(p,"add a table",Press("Insert","Table"));
            Check(r is {Why:FastWhy.NotFound,Sent:false} && r.Text=="I couldn’t find “Insert” in this window. Nothing was changed.","a missing button is named");
            p=Fresh("Insert");r=await Skill(p,"don't click insert",Press("Insert","Table"));
            Check(!r.Finished && Did(),"what the person ruled out is not pressed, whatever the skill says");
            p=Fresh("Insert");Desktop.FastDesk.SkillsOn=false;r=await Skill(p,"add a table",Press("Insert","Table"));
            Check(!r.Finished && Did(),"skills have their own switch");
            p=Fresh("Insert");r=await Skill(p,"add a table",new KnownStep(KnownDo.Press,["Insert"],"Button"));
            Check(r.Why==FastWhy.BadPlan && Did(),"a skill without a check does not start");
            p=Fresh("Insert");Desktop.Front=8;r=await Skill(p,"add a table",Press("Insert","Table"));
            Check(r.Why==FastWhy.WindowChanged && Did() && r.Text.Contains("didn’t start"),"another window in front: a skill does not start");
            p=Fresh("Insert","Other");Opens("Insert","Table");int looks=0;
            r=await p.RunKnown("add a table",7,[Press("Insert","Table"),Press("Other","Grid")],default,1,_=>looks++==0);
            Check(r is {Why:FastWhy.Refused,Done:1,Sent:false} && Did("Insert"),"steps that belong to one site stop when the site changes, and say at which step");
            p=Fresh("Insert");r=await Skill(p,"open settings");Check(r is {Finished:true,Checked:false,Text:""} && Did(),"a skill without steps claims nothing");

            // The other ways, when a button is not on the screen.
            p=Fresh("View","Library");Check(!await p.KnownPresses("click status bar",7,default),"without the switch, one press of a missing button is for today's way");
            Desktop.FastDesk.Other=new Folded(new(){["View"]=["Status bar"]},[]);Opens("Status bar","Bar");
            Check(await p.KnownPresses("click status bar",7,default) && Did(),"with it, that button is looked for, and asking presses nothing");
            Check(!await p.KnownPresses("open spotify",7,default) && !await p.KnownPresses("click library",7,default),"not for “open spotify”, and not for a button that is there");
            a=await Go(p,"click status bar");
            Check(a.Answer=="Clicked “Status bar”." && Did("Status bar") && p.complete==1,"found in a menu and pressed: "+a.Answer);
            Desktop.FastDesk.Other=new Folded(new(){["View"]=["Status bar"]},[]);p=Fresh("View","Library");a=await Go(p,"click crop picture");
            Check(a.Answer==null && a.Tried.StartsWith("I couldn’t find “crop picture”. I looked in “View”") && Did(),"nowhere: today's way goes on, and knows what was tried. "+a.Tried);
            Desktop.FastDesk.Other=new Folded(new(),["Rotate"]);p=Fresh("Library");Opens("Library","x");a=await Go(p,"click library, then click rotate");
            Check(a.Answer?.StartsWith("“rotate” is greyed out")==true && a.Answer.EndsWith("Before that I clicked “Library”.") && Did("Library"),"greyed out ends it with the reason: "+a.Answer);
            Desktop.FastDesk.Other=new Folded(new(){["View"]=["Status bar"]},[]);p=Fresh("View");r=await Skill(p,"crop it",Press("Crop","Cropped"));
            Check(r is {Why:FastWhy.NotFound,Sent:false} && r.Text=="I couldn’t find “Crop”. I looked in “View”, and it isn’t there. Nothing was changed.","a skill says what was tried: "+r.Text);
            Desktop.FastDesk.Other=null;
            p=Fresh("Insert");r=await Skill(p,"tidy up",new KnownStep(KnownDo.Yours,Text:"Check the names."));
            Check(r is {Why:FastWhy.Person,Sent:false} && r.Text.StartsWith("The rest is yours: Check the names."),"a job that ends with a part for the person says what is left: "+r.Text);
        }
    }
}
