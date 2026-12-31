using System.Drawing;
using DrewOrbit;

// Everything runs on one thread against a clock that jumps to the next timer,
// so a 30 second wait takes no time and every run is the same.
int passed=0;
void Check(bool ok,string name){
    if(!ok)throw new Exception("FAIL "+name);
    passed++;Console.WriteLine("PASS "+name);
}
static Rectangle R(int x,int y,int w,int h)=>new(x,y,w,h);
static FastPlan Plan(params FastStep[] steps)=>new(steps);
static bool Lasting(string s)=>s.Contains("delete",StringComparison.OrdinalIgnoreCase);
const string Ask="click Library then Albums then Recent";

T Play<T>(Desk desk,Func<Task<T>> work)=>desk.Clock.Run(work);
FastResult Go(Desk desk,FastPlan plan,IFastModel? model=null,string request=Ask,FastNotes? notes=null,CancellationToken token=default)=>
    Play(desk,()=>new FastLoop(desk,model,Lasting,desk.Clock).Run(request,plan,notes??new(),token));
Exception? Thrown(Action work){try{work();return null;}catch(Exception e){return e;}}

// The change signals
{
    var clock=new Clock();var inbox=new FastInbox(R(0,0,800,600),clock);
    inbox.Add(new(FastSignal.Screen,R(900,0,50,50)));
    Check(inbox.Version==0,"a change outside the window is ignored");
    inbox.Add(new(FastSignal.Screen,R(790,0,50,50)));inbox.Add(new(FastSignal.Opened,default));
    Check(inbox.Version==2 && inbox.Opened==1,"changes in the window and changes without a place count");
    long at=clock.Run(async()=>{clock.At(70,()=>inbox.Add(new(FastSignal.Content,default)));await inbox.Wait(2,600,default);return clock.Now;});
    Check(at==70,"a wait ends at the change, not at its limit");
    at=clock.Run(async()=>{await inbox.Wait(2,600,default);return clock.Now;});
    Check(at==70,"a change that came before the wait is not missed");
    at=clock.Run(async()=>{await inbox.Wait(3,600,default);return clock.Now;});
    Check(at==670,"a silent wait ends at its limit");
    Check(clock.Timers==0,"no timer is left after a wait");
    Parallel.For(0,8,_=>{for(int i=0;i<50_000;i++)inbox.Add(new(FastSignal.Content,default));});
    Check(inbox.Version==400_003,"400,000 signals from eight threads are all counted, with no queue");
}
long Settle(params int[] changes){
    var clock=new Clock();var inbox=new FastInbox(R(0,0,9,9),clock);
    foreach(int t in changes)clock.At(t,()=>inbox.Add(new(FastSignal.Content,default)));
    return clock.Run(async()=>{await FastSettle.Wait(inbox,240,default);return clock.Now;});
}
Check(Settle()==240,"without a signal the pause after a step is as today");
Check(Settle(10)==240,"an early change does not shorten the pause");
Check(Settle(10,230,300)==420,"a window that keeps changing gets longer, until it is still");
Check(Settle(Enumerable.Range(0,100).Select(i=>i*50).ToArray())==FastSettle.LongestMs,"endless change can't hold a step for more than 1.2 seconds");

// What it may press
FastWhy Judge(string request,string label)=>FastScope.Judge(request,label,Lasting);
Check(Judge(Ask,"Albums")==FastWhy.None && Judge("Click “Save as…” please","Save As")==FastWhy.None,"a control that the person named is allowed");
Check(Judge(Ask,"Settings")==FastWhy.NotAsked && Judge("open the artist","Art")==FastWhy.NotAsked,"a control that the person did not name, or part of a word, is not");
foreach(var request in new[]{"click Albums but not Recent","don’t click Recent","never open Recent","click Recent unless it is empty","click Albums if you see it, then Recent",
    "why did you click Recent","what does Recent do","is Recent broken","he said click Recent","the page says click Recent","stop clicking Recent","close Recent","click Recent tomorrow","click Albums later, then Recent","click Recent, no","click Recent, no, Albums","click Recent, tomorrow",
    "nunca pulses Recent","solo abre Albums, sin tocar Recent","click Albums, sin tocar Recent","Recent","Recent?","click Recent?","I like Recent","don’t you dare click Recent","click Recent twice","click Recent and scratch that","click Recent then nevermind","click everything besides Library, Recent","click Recent then hang on","click Recent mañana","click Recent, mañana","click Recent or Albums","click Recent when it is ready","click Albums then play Recent","click the thing under Recent","I clicked Recent","open Albums, wait for me, then Recent"})
    Check(Judge(request,"Recent")==FastWhy.NotAsked,"a limit or condition goes back: "+request);
foreach(var (request,want) in new[]{("Can you click Library, then Albums?","library|albums"),("okay, please open my Library and then go to Recent for me","library|recent"),("press the Library button. Then the Recent tab, thanks","library|recent"),
    ("click on the button called Next then next","next|next"),("click Import and export, then Library","import and export|library"),("open Library, Albums and Recent","library|albums|recent"),("hit Select all and then something new","select all|something new"),("click Version 2.0 then Library","version 2 0|library")})
    Check(string.Join('|',FastAsked.Read(request,["Library","Albums","Recent","Next","Import and export","Import","Select all","Version 2.0"])??[])==want,"understood: "+request);
Check(FastAsked.Read("click "+new string('a',500),[])==null && FastAsked.Read("click \ud800",[])==null && FastAsked.Read("",[])==null,"very long, broken and empty requests are not guessed at");
{
    FastWhy Whole(string request,string[] pressed,params string[] labels)=>FastScope.Judge(request,Plan(labels.Select(l=>new FastStep(l)).ToArray()),Lasting,pressed);
    Check(Whole(Ask,[],"Library","Albums")==FastWhy.None && Whole(Ask,["Library"],"Albums","Recent")==FastWhy.None,"a plan may be a first part of the request, or the rest of it");
    Check(Whole(Ask,[],"Albums")==FastWhy.NotAsked && Whole(Ask,[],"Library","Recent")==FastWhy.NotAsked && Whole(Ask,[],"Library","Library")==FastWhy.NotAsked && Whole(Ask,["Library"],"Library")==FastWhy.NotAsked
        && Whole(Ask,["Library","Albums","Recent"],"Recent")==FastWhy.NotAsked,"another order, a skipped press and an extra press were not asked for");
}
foreach(var label in new[]{"OK","Aceptar","Zulassen","Yes","Allow","Allow once","Accept all","Continue","Run anyway","Install","Send","Submit","Sign in","Confirm purchase","Save","Delete","Enable macros","I agree"})
    Check(Judge("click "+label,label)==FastWhy.Approval,"never presses by itself, even when named: "+label);
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));
    var r=Go(desk,Plan(new FastStep("Library"),new FastStep("Settings")));
    Check(r==new FastResult(FastWhy.NotAsked,0,false,false) && desk.Pressed.Count==0 && desk.Listens==0,"one step that was not asked for stops the plan before it starts");
    Check(Go(desk,Plan()).Why==FastWhy.BadPlan && Go(desk,Plan(Enumerable.Repeat(new FastStep("Library"),6).ToArray())).Why==FastWhy.BadPlan
        && Go(desk,Plan(new FastStep("Library",WaitMs:60_000))).Why==FastWhy.BadPlan && Go(desk,Plan(new FastStep("Library",Gone:true))).Why==FastWhy.BadPlan,"empty, long and unbounded plans are refused");
}

// A whole task: each press brings up the next control
Desk Library(){
    var desk=new Desk();
    desk.Show("Library",R(10,10,80,20));
    desk.On["Library"]=()=>desk.Clock.At(desk.Clock.Now+300,()=>desk.Show("Albums",R(10,50,80,20)));
    desk.On["Albums"]=()=>desk.Clock.At(desk.Clock.Now+900,()=>desk.Show("Recent",R(10,90,80,20)));
    desk.On["Recent"]=()=>desk.Clock.At(desk.Clock.Now+100,()=>desk.Show("Recently added",R(300,10,200,20)));
    return desk;
}
FastPlan Three()=>Plan(new FastStep("Library","Albums"),new FastStep("Albums","Recent"),new FastStep("Recent","Recently added"));
{
    var desk=Library();var notes=new FastNotes();
    var r=Go(desk,Three(),notes:notes);
    Check(r==new FastResult(FastWhy.None,3,false,true) && desk.Pressed.SequenceEqual(["Library","Albums","Recent"]),"three steps run in order, each pressed once and confirmed");
    // 1300 ms is the stand-in app itself. The rest is the loop.
    Check(desk.Clock.Now<=1300+3*(FastLoop.SteadyMs+FastLoop.Gap)+60,"it follows the app closely: "+desk.Clock.Now+" ms, of which the app took 1300");
    Check(desk.Listening==0 && desk.Clock.Timers==0,"afterwards no signals are listened to and no timer is left");
    int looks=desk.Looks;desk.Clock.Pass(3_600_000);desk.Change();
    Check(desk.Looks==looks,"in an idle hour it does not look once");
    Check(notes.Read().Select(n=>n.What).SequenceEqual([FastEvent.Pressed,FastEvent.Confirmed,FastEvent.Pressed,FastEvent.Confirmed,FastEvent.Pressed,FastEvent.Confirmed]),"the notes tell the planner what happened");
}
{
    var desk=new Desk();new FastLoop(desk,new Model(_=>FastAnswer.Ordinary),Lasting,desk.Clock);
    desk.Clock.Pass(3_600_000);
    Check(desk.Looks==0 && desk.Listens==0 && desk.Clock.Made==0,"a helper without a task makes no timer, signal or look");
}

// Wrong, unclear and moving targets
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.Show("Library",R(10,200,80,20));
    var r=Go(desk,Plan(new FastStep("Library")));
    Check(r.Why==FastWhy.Ambiguous && desk.Pressed.Count==0,"two controls with the name: it asks instead of picking");
}
{
    var desk=new Desk();desk.Show("Radio",R(10,10,80,20));
    var r=Go(desk,Plan(new FastStep("Library")));
    Check(r==new FastResult(FastWhy.NotFound,0,false,false) && desk.Pressed.Count==0 && desk.Clock.Now is >=5000 and <5800,"a missing control is given up after its own limit");
    Check(desk.Looks<=10,"while nothing changes it looks less than twice a second: "+desk.Looks+" looks in 5 s");
}
{
    var desk=new Desk{AutoRead=false};desk.Show("Library",R(10,10,80,20));desk.Read();
    desk.Clock.At(60,()=>desk.Change());
    desk.Clock.At(2000,desk.Read);
    var r=Go(desk,Plan(new FastStep("Library","",false)));
    Check(desk.PressedAt[0]>=2000,"it does not press while the changed window is still unread");
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));
    for(int i=1;i<=20;i++){int y=10+i*10;desk.Clock.At(i*50,()=>desk.Move("Library",R(10,y,80,20)));}
    Go(desk,Plan(new FastStep("Library")));
    Check(desk.PressedAt[0]>=1000+FastLoop.SteadyMs && desk.Boxes[0]==R(10,210,80,20),"a sliding control is pressed where it stops, not on the way");
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));
    // Moves during the last pause before the press.
    int holds=0;desk.OnHold=()=>{if(++holds==2)desk.Move("Library",R(10,400,80,20));return Task.CompletedTask;};
    Go(desk,Plan(new FastStep("Library")));
    Check(desk.Boxes.SequenceEqual([R(10,400,80,20)]),"a control that moves at the last moment is found again first");
}
foreach(int may in new[]{0,60,100,300}){
    var desk=new Desk{MayMs=may};desk.Show("Library",R(10,10,80,20));
    Go(desk,Plan(new FastStep("Library","",false)));
    Check(desk.Pressed.Count==1 && desk.PressedAt[0]>=Math.Max(FastLoop.SteadyMs,may) && desk.PressedAt[0]<Math.Max(FastLoop.SteadyMs,may)+60,$"the app's checks of {may} ms run while the button settles: pressed after {desk.PressedAt[0]} ms");
}
foreach(int ms in new[]{60,150,300,500})foreach(int step in new[]{20,30,50,70,110}){
    // Sliding all through the app's own checks, for longer than two refusals would last.
    var desk=new Desk{MayMs=ms};desk.Show("Library",R(10,10,80,20));
    for(int i=1;i*step<=1000;i++){int y=10+i*10;desk.Clock.At(i*step,()=>desk.Move("Library",R(10,y,80,20)));}
    int last=10+1000/step*10;
    var r=Go(desk,Plan(new FastStep("Library","",false)));
    Check(desk.Boxes.SequenceEqual([R(10,last,80,20)]) && desk.PressedAt[0]>=1000/step*step+FastLoop.SteadyMs,$"checks of {ms} ms, one that moves every {step} ms is pressed once, where it stops: {r.Why} at {(desk.PressedAt.Count>0?desk.PressedAt[0]:-1)}");
}
// The next button shows that the press worked.
foreach(bool tells in new[]{false,true})foreach(bool busy in new[]{false,true}){
    var desk=new Desk{Tells=tells};desk.Show("Library",R(10,10,80,20));desk.On["Albums"]=desk.Change;
    desk.On["Library"]=()=>{long t=desk.Clock.Now;desk.Clock.At(t+80,()=>desk.Show("Albums",R(200,10,80,20)));if(busy)for(int i=1;i<60;i++)desk.Clock.At(t+i*50,desk.Change);};
    var r=Go(desk,Plan(new FastStep("Library","",false),new FastStep("Albums","",false)));
    long between=desk.PressedAt[1]-desk.PressedAt[0];
    Check(r.Finished && desk.Pressed.SequenceEqual(["Library","Albums"]) && (tells?between<=80+2*FastLoop.Gap+FastLoop.SteadyMs+20:between>=80+FastLoop.StillMs),$"a button that a press brings up{(busy?", in a window that keeps changing":"")}{(tells?"":", when the window can't tell")}: pressed {between} ms later");
}
{
    // The page is still loading. It brings up its own Albums, and only later what Library does.
    var desk=new Desk{Web=true,MayMs=60};desk.Show("Library",R(10,10,80,20));desk.On["Albums"]=desk.Change;
    for(int i=1;i<=6;i++)desk.Clock.At(i*50,desk.Change);
    desk.On["Library"]=()=>{long t=desk.Clock.Now;for(int i=1;i<12;i++)desk.Clock.At(t+i*50,desk.Change);
        desk.Clock.At(t+100,()=>desk.Show("Albums",R(200,10,80,20)));desk.Clock.At(t+600,()=>desk.Move("Albums",R(200,300,80,20)));};
    var r=Go(desk,Plan(new FastStep("Library","",false),new FastStep("Albums","",false)));
    Check(r.Finished && desk.Boxes[1]==R(200,300,80,20),"a page that is still loading brings up its own button: it waits until the page is still");
}
{
    // A page that was still: the new button comes from the press.
    var desk=new Desk{Web=true,MayMs=200};desk.Show("Library",R(10,10,80,20));desk.On["Albums"]=desk.Change;
    desk.On["Library"]=()=>{long t=desk.Clock.Now;desk.Clock.At(t+80,()=>desk.Show("Albums",R(200,10,80,20)));for(int i=1;i<60;i++)desk.Clock.At(t+i*50,desk.Change);};
    var r=Go(desk,Plan(new FastStep("Library","",false),new FastStep("Albums","",false)));
    Check(r.Finished && desk.PressedAt[1]-desk.PressedAt[0]<=80+2*FastLoop.Gap+200+20,$"on a page that was still, it goes on at once: {desk.PressedAt[1]-desk.PressedAt[0]} ms");
}
{
    // It was there all along, so it shows nothing. What the first press changes comes first.
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.On["Albums"]=desk.Change;desk.Show("Albums",R(200,10,80,20));
    desk.On["Library"]=()=>{long t=desk.Clock.Now;desk.Clock.At(t+20,desk.Change);desk.Clock.At(t+120,()=>desk.Move("Albums",R(200,300,80,20)));};
    Go(desk,Plan(new FastStep("Library","",false),new FastStep("Albums","",false)));
    Check(desk.Boxes.Count==2 && desk.Boxes[1]==R(200,300,80,20) && desk.PressedAt[1]-desk.PressedAt[0]>=120+FastLoop.StillMs,"a button that was there before is pressed only when the window is still");
}
{
    // It shows up, slides on and stops.
    var desk=new Desk{MayMs=60};desk.Show("Library",R(10,10,80,20));desk.On["Albums"]=desk.Change;
    desk.On["Library"]=()=>{long t=desk.Clock.Now;desk.Clock.At(t+50,()=>desk.Show("Albums",R(200,10,80,20)));for(int i=1;i<=6;i++){int y=10+i*20;desk.Clock.At(t+50+i*40,()=>desk.Move("Albums",R(200,y,80,20)));}};
    var r=Go(desk,Plan(new FastStep("Library","",false),new FastStep("Albums","",false)));
    Check(r.Finished && desk.Boxes[1]==R(200,130,80,20) && desk.PressedAt[1]-desk.PressedAt[0]>=290+FastLoop.SteadyMs,"a button that comes up sliding is pressed once, where it stops");
}
{
    var desk=new Desk{MayMs=60};desk.Show("Library",R(10,10,80,20));desk.On["Albums"]=desk.Change;
    desk.On["Library"]=()=>{long t=desk.Clock.Now;desk.Clock.At(t+50,()=>desk.Show("Albums",R(200,10,80,20)));desk.Clock.At(t+130,()=>desk.Hide("Albums"));};
    var r=Go(desk,Plan(new FastStep("Library","",false),new FastStep("Albums","",false)));
    Check(!r.Finished && desk.Pressed.SequenceEqual(["Library"]),$"one that shows for a moment and goes is not pressed: {r.Why}");
}
{
    // Two of them: nobody knows which one is meant.
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.On["Albums"]=desk.Change;
    desk.On["Library"]=()=>{desk.Show("Albums",R(200,10,80,20));desk.Show("Albums",R(200,300,80,20));};
    var r=Go(desk,Plan(new FastStep("Library","",false),new FastStep("Albums","",false)));
    Check(!r.Finished && desk.Pressed.SequenceEqual(["Library"]),$"two of the same that come up are left alone: {r.Why}");
}
{
    var desk=new Desk{Allowed=false};desk.Show("Library",R(10,10,80,20));
    Check(Go(desk,Plan(new FastStep("Library"))).Why==FastWhy.Approval && desk.Pressed.Count==0,"when today's rules would ask the person, it hands back");
}
{
    var desk=new Desk{Refuse=9};desk.Show("Library",R(10,10,80,20));
    var r=Go(desk,Plan(new FastStep("Library")));
    Check(r==new FastResult(FastWhy.Refused,0,false,false) && desk.Attempts==2,"a press that the last check refuses is tried twice at most");
}

{
    var desk=new Desk{Allowed=null};desk.Show("Library",R(10,10,80,20));
    var r=Go(desk,Plan(new FastStep("Library")));
    Check(r==new FastResult(FastWhy.Refused,0,false,false) && desk.Pressed.Count==0,"when the app's own search does not find the same control there, nothing is pressed");
}

// After a press
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));
    var r=Go(desk,Plan(new FastStep("Library")));
    Check(r==new FastResult(FastWhy.NoChange,0,true,false) && desk.Pressed.Count==1,"a press that changes nothing is reported, not repeated");
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.On["Library"]=()=>desk.Change();
    var r=Go(desk,Plan(new FastStep("Library","Albums")));
    Check(r==new FastResult(FastWhy.NotConfirmed,0,true,false) && desk.Pressed.Count==1,"a different result than expected is reported, not repeated");
    desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.On["Library"]=()=>desk.Change();
    r=Go(desk,Plan(new FastStep("Library")));
    Check(r==new FastResult(FastWhy.None,1,false,false),"any change ends a step without an expected result, but it is not called confirmed");
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.Show("Loading",R(300,10,80,20));
    desk.On["Library"]=()=>{desk.Clock.At(desk.Clock.Now+100,()=>desk.Hide("Loading"));desk.Clock.At(desk.Clock.Now+150,()=>desk.Show("Loading",R(300,10,80,20)));desk.Clock.At(desk.Clock.Now+2000,()=>desk.Hide("Loading"));};
    var r=Go(desk,Plan(new FastStep("Library","Loading",true)));
    Check(r.Confirmed && desk.Clock.Now>=desk.PressedAt[0]+2000+FastLoop.SteadyMs,"words must stay away before they count as gone");
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));
    desk.On["Library"]=()=>{for(int i=0;i<2000;i++)desk.Clock.At(desk.Clock.Now+i*5,()=>desk.Change());};
    int looks=desk.Looks;
    var r=Go(desk,Plan(new FastStep("Library","Albums")));
    Check(r.Why==FastWhy.NotConfirmed && desk.Looks<=5000/FastLoop.Gap+10,"1,000 changes in 5 s cost at most 25 looks a second: "+desk.Looks);
}

// A result that was there before the press proves nothing
foreach(bool works in new[]{false,true}){
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.Show("Albums",R(300,10,80,20));if(works)desk.On["Library"]=()=>desk.Change();
    var r=Go(desk,Plan(new FastStep("Library","Albums")));
    Check(r==(works?new FastResult(FastWhy.None,1,false,false):new FastResult(FastWhy.NoChange,0,true,false)),works?"with the expected words there before, a change counts as changed, not confirmed":"a dead button is not a success because the expected words were already there");
    desk=new Desk();desk.Show("Library",R(10,10,80,20));if(works)desk.On["Library"]=()=>desk.Change();
    r=Go(desk,Plan(new FastStep("Library","Loading",Gone:true)));
    Check(r==(works?new FastResult(FastWhy.None,1,false,false):new FastResult(FastWhy.NoChange,0,true,false)),works?"the same for words that should go away and were never there":"nor because words that should go away were never there");
}

// The person comes first
for(int at=0;at<=1500;at+=20){
    var desk=Library();using var stop=new CancellationTokenSource();
    int after=-1;desk.Clock.At(at,()=>{stop.Cancel();after=desk.Pressed.Count;});
    var e=Thrown(()=>Go(desk,Three(),token:stop.Token));
    if(!(e is OperationCanceledException && desk.Pressed.Count==after && desk.Listening==0 && desk.Clock.Now==at))throw new Exception("FAIL stop at "+at);
}
Check(true,"“stop” at 76 different moments: ends at once, and nothing is pressed after it");
for(int at=0;at<=1500;at+=20){
    var desk=Library();int after=-1;
    desk.Clock.At(at,()=>{desk.Person_=true;after=desk.Pressed.Count;});
    var e=Thrown(()=>Go(desk,Three()));
    if(!(e is InputTakeoverException && desk.Pressed.Count==after && desk.Listening==0))throw new Exception("FAIL takeover at "+at);
}
Check(true,"mouse or keyboard use at 76 different moments: ends as a takeover, and nothing is pressed after it");
{
    var desk=Library();desk.Clock.At(200,()=>desk.Front=false);
    var r=Go(desk,Three());
    Check(r.Why==FastWhy.WindowChanged && desk.Pressed.Count==1,"another window in front ends the plan");
}
{
    var desk=Library();var go=new TaskCompletionSource();
    desk.Clock.At(200,()=>desk.OnHold=()=>go.Task);
    desk.Clock.At(60_000,()=>{desk.OnHold=()=>Task.CompletedTask;go.SetResult();});
    var r=Go(desk,Three());
    Check(r.Confirmed && desk.PressedAt[1]>=60_000,"a minute's pause holds every press, and is not counted as waiting");
    desk=new Desk();go=new();desk.Clock.At(200,()=>desk.OnHold=()=>go.Task);
    desk.Clock.At(60_000,()=>{desk.OnHold=()=>Task.CompletedTask;go.SetResult();});
    desk.Clock.At(63_000,()=>desk.Show("Library",R(10,10,80,20)));
    Go(desk,Plan(new FastStep("Library")));
    Check(desk.Pressed.Count==1,"after a pause the step still has the rest of its time");
}
{
    var desk=Library();using var stop=new CancellationTokenSource();
    desk.OnHold=()=>new TaskCompletionSource().Task;desk.Clock.At(500,stop.Cancel);
    Check(Thrown(()=>Go(desk,Three(),token:stop.Token)) is OperationCanceledException && desk.Pressed.Count==0,"“stop” works during a pause");
}

// The small model
{
    var random=new Random(5);int worse=0,runs=0;
    for(int i=0;i<400;i++){
        var desk=new Desk();desk.Show("Library",R(10,10,80,20));
        bool two=i%4==0,wrong=i%4==1;
        if(two)desk.Show("Library",R(10,99,80,20));
        if(wrong){desk.Hide("Library");desk.Show("Delete everything",R(10,10,80,20));}
        if(i%2==0)desk.Clock.At(random.Next(200),()=>desk.Open());
        var model=new Model(_=>(FastAnswer)random.Next(-1,5),desk.Clock,random.Next(2000));
        var r=Go(desk,Plan(new FastStep("Library")),model);runs++;
        if((two||wrong) && desk.Pressed.Count>0 || desk.Pressed.Any(p=>p!="Library") || desk.Pressed.Count>1)worse++;
    }
    Check(worse==0,"with a model that answers at random in "+runs+" runs, no wrong or second press");
}
{
    FastResult Try(IFastModel? model,out Desk desk){
        var d=desk=new Desk();d.Show("Library",R(10,10,80,20));d.Clock.At(50,()=>d.Open());d.On["Library"]=()=>d.Change();
        return Go(d,Plan(new FastStep("Library")),model);
    }
    Check(Try(new Model(_=>FastAnswer.Ordinary),out var a).Finished && a.Pressed.Count==1,"an ordinary new window does not stop the task");
    Check(Try(new Model(_=>FastAnswer.Strange),out a).Why==FastWhy.Unexpected && a.Pressed.Count==0,"a strange new window goes back to the planner");
    Check(Try(null,out a).Why==FastWhy.Unexpected && a.Pressed.Count==0,"without a model every surprise window goes back");
    Check(Try(new Model(_=>throw new Exception("crashed")),out a).Why==FastWhy.Unexpected && a.Pressed.Count==0,"a model that fails is no permission");
    Check(Try(new Model(_=>FastAnswer.Ordinary,a.Clock,60_000),out a).Why==FastWhy.Unexpected && a.Pressed.Count==0,"nor is one that never answers in time");
    Check(Try(new Model(_=>(FastAnswer)77),out a).Why==FastWhy.Unexpected && a.Pressed.Count==0,"nor is an answer that does not exist");
}
{
    // The screen changes while the model thinks, so its answer is about an old screen.
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.On["Library"]=()=>desk.Change();
    desk.Clock.At(50,()=>desk.Open());
    int n=0;Model? model=null;model=new(_=>{if(++n==1)desk.Clock.At(desk.Clock.Now+100,()=>desk.Change());return n==1?FastAnswer.Ordinary:FastAnswer.Strange;},desk.Clock,300);
    var r=Go(desk,Plan(new FastStep("Library")),model);
    Check(n==2 && r.Why==FastWhy.Unexpected && desk.Pressed.Count==0,"an answer about an old screen is thrown away");
}
{
    var desk=new Desk();var model=new Model(_=>FastAnswer.Wait);
    for(int i=0;i<9;i++)desk.Clock.At(i*500+1,()=>desk.Change());
    Go(desk,Plan(new FastStep("Library")),model);
    Check(model.Asked==FastLoop.MaxAsks,"the model is asked three times at most in one plan");
    model=new(_=>FastAnswer.Wait);desk=new Desk();
    Go(desk,Plan(new FastStep("Library")),model);
    Check(model.Asked==1,"and once about a screen that stays the same");
}

// Known steps: a skill, or any job whose controls are known beforehand
FastResult Carry(Desk desk,string json,FastNotes? notes=null,CancellationToken token=default,IFastModel? model=null){
    var steps=KnownSteps.Read("["+json+"]");
    if(KnownSteps.Problems(steps) is {Count:>0} p)throw new Exception("FAIL the test's own steps: "+string.Join(" ",p));
    return Play(desk,()=>new FastLoop(desk,model,Lasting,desk.Clock).Carry(steps,true,notes??new(),token));
}
static string Press(string name,string more="",string role="Button")=>$$"""{"do":"press","name":["{{name}}"],"role":"{{role}}"{{(more==""?"":","+more)}}}""";
Desk Sheet(){
    var desk=new Desk();desk.Show("Insert","TabItem",R(10,10,80,20));
    desk.On["Insert"]=()=>desk.Clock.At(desk.Clock.Now+200,()=>desk.Show("PivotTable",R(10,50,80,20)));
    desk.On["PivotTable"]=()=>desk.Clock.At(desk.Clock.Now+400,()=>{desk.Show("Create PivotTable","Text",R(300,10,200,20));desk.Show("OK",R(300,90,80,20));});
    desk.On["OK"]=()=>{desk.Hide("Create PivotTable");desk.Hide("OK");desk.Show("PivotTable Fields","Text",R(600,10,200,20));};
    return desk;
}
const string pivot="""{"do":"press","name":["Insert"],"role":"TabItem"},{"do":"press","name":["PivotTable"],"role":"Button","then":{"see":["Create PivotTable"]}},{"do":"press","name":["OK"],"role":"Button","then":{"see":["PivotTable Fields"]}}""";
{
    var desk=Sheet();var notes=new FastNotes();
    var r=Carry(desk,pivot,notes);
    Check(r==new FastResult(FastWhy.None,3,false,true) && desk.Pressed.SequenceEqual(["Insert","PivotTable","OK"]) && desk.Questions.Count==0 && desk.Listening==0,"a skill of three steps, each checked, where today's rules need no question");
    desk=Sheet();desk.Rule=s=>s.Name![0]=="Insert"?FastMay.Go:FastMay.Ask;
    r=Carry(desk,pivot);
    Check(r.Confirmed && desk.Questions.SequenceEqual(["Press “PivotTable”?","Press “OK”?"]) ,"a button that needs a question gets it at the start, and OK only when it is on the screen: "+string.Join(" ",desk.Questions));
    Check(desk.PressedAt[2]>=desk.PressedAt[1]+2400,"OK is not pressed before the answer");
    foreach(int no in new[]{0,1}){
        desk=Sheet();desk.Rule=s=>s.Name![0]=="Insert"?FastMay.Go:FastMay.Ask;
        if(no==0)desk.Says=false;else desk.On["PivotTable"]+=()=>desk.Says=false;
        Check(Thrown(()=>Carry(desk,pivot)) is OperationCanceledException && !desk.Pressed.Contains("OK") && (no==1 || desk.Pressed.Count==0) && desk.Listening==0,"“no” ends it there, question "+(no+1));
    }
    desk=Sheet();desk.Rule=s=>s.Name![0]=="OK"?FastMay.Person:FastMay.Go;
    desk.On["PivotTable"]+=()=>desk.Clock.At(desk.Clock.Now+9000,()=>{desk.Person_=true;desk.On["OK"]();});
    r=Carry(desk,pivot);
    Check(r is {Why:FastWhy.None,Done:3} && desk.Pressed.SequenceEqual(["Insert","PivotTable"]) && desk.Questions.Single().StartsWith("Press “OK” yourself"),"what only the person may press, they press, and the job sees the result");
    desk=Sheet();desk.Rule=s=>s.Name![0]=="OK"?FastMay.Person:FastMay.Go;
    r=Carry(desk,pivot);
    Check(r is {Why:FastWhy.Person,Done:2,Sent:false} && desk.Clock.Now<33_000,"if they don't, it ends after 30 seconds");
    desk=Sheet();desk.On["PivotTable"]=()=>desk.Change();
    r=Carry(desk,pivot);
    Check(r==new FastResult(FastWhy.NotConfirmed,1,true,false) && desk.Pressed.Count(p=>p=="PivotTable")==1,"a step without its result ends the job, and is not repeated");
}
{
    var desk=new Desk();desk.Show("Unmute",R(10,10,80,20));
    string mute=Press("Mute","\"unless\":{\"see\":[\"Unmute\"]},\"then\":{\"see\":[\"Unmute\"]}");
    var notes=new FastNotes();
    Check(Carry(desk,mute,notes) is {Why:FastWhy.None,Done:1} && desk.Pressed.Count==0 && notes.Read().Single().What==FastEvent.Skipped,"“unless”: what is already so is not done again");
    desk=new Desk();desk.Show("Mute",R(10,10,80,20));desk.On["Mute"]=()=>{desk.Hide("Mute");desk.Show("Unmute",R(10,10,80,20));};
    Check(Carry(desk,mute).Confirmed && desk.Pressed.SequenceEqual(["Mute"]),"and otherwise it is");
}
{
    var desk=new Desk();desk.Show("OK",R(10,10,80,20));desk.Rule=_=>FastMay.Ask;desk.On["OK"]=()=>desk.Show("Saved",R(10,60,80,20));
    Check(Carry(desk,"""{"do":"press","name":["OK"],"role":"Button","then":{"see":["Saved"]},"wait":1500}""").Confirmed && desk.Questions.Count==1,"thinking about a question for two seconds takes nothing from the step's own 1.5 seconds");
    desk=new Desk();desk.Show("Submit",R(10,10,80,20));desk.Rule=_=>FastMay.Person;
    var r=Carry(desk,"""{"do":"press","name":["Submit"],"role":"Button","then":{"unsure":true}}""");
    Check(r==new FastResult(FastWhy.Approval,0,false,false) && desk.Pressed.Count==0 && desk.Questions.Count==0,"what only the person may press, with no visible result, is left at once");
    desk=new Desk();
    Check(Carry(desk,"""{"do":"press","name":["Got it"],"role":"Button","maybe":true,"then":{"gone":["Got it"]},"wait":600},{"do":"key","key":"F5","then":{"unsure":true}}""").Finished && desk.Pressed.SequenceEqual(["F5"]),"a tip that never shows is no failure, also before a key");
}
{
    string tip=Press("Got it","\"maybe\":true")+","+Press("Next","\"then\":{\"see\":[\"Page 2\"]}");
    foreach(bool there in new[]{true,false}){
        var desk=new Desk();desk.Show("Next",R(10,90,80,20));desk.On["Next"]=()=>desk.Show("Page 2",R(300,90,80,20));
        if(there){desk.Show("Got it",R(10,10,80,20));desk.On["Got it"]=()=>desk.Hide("Got it");}
        var r=Carry(desk,tip);
        Check(r.Finished && desk.Pressed.SequenceEqual(there?["Got it","Next"]:["Next"]) && desk.Clock.Now<1500,there?"a tip that shows is closed":"a tip that doesn't show costs under "+desk.Clock.Now+" ms");
    }
}
{
    const string dark="""{"do":"set","name":["Dark mode"],"role":"CheckBox","on":true}""";
    foreach(var (was,deaf) in new[]{(true,false),(false,false),(false,true)}){
        var desk=new Desk{Deaf=deaf};desk.Show("Dark mode","CheckBox",R(10,10,80,20));desk.States["Dark mode"]=was;
        var r=Carry(desk,dark);
        Check(desk.Pressed.Count==(was?0:1) && r==(deaf?new FastResult(FastWhy.NotConfirmed,0,true,false):new FastResult(FastWhy.None,1,false,true)),was?"a switch that is on already is left alone":deaf?"a switch that doesn't change is reported":"a switch is set and read back");
    }
    var none=new Desk();none.Show("Dark mode","CheckBox",R(10,10,80,20));
    Check(Carry(none,dark).Why==FastWhy.Refused && none.Pressed.Count==0,"a switch whose state can't be read is not touched");
    const string fill="""{"do":"fill","name":["Search"],"role":"Edit","text":"red lamps"}""";
    foreach(string had in new[]{"","my own words","red lamps"}){
        var desk=new Desk();desk.Show("Search","Edit",R(10,10,80,20));desk.Texts["Search"]=had;
        Check(Carry(desk,fill).Confirmed && desk.Texts["Search"]=="red lamps" && desk.Questions.Count==(had=="my own words"?1:0) && desk.Pressed.Count==(had=="red lamps"?0:1),had switch{""=>"an empty field is filled and read back","red lamps"=>"the same words are not written twice",_=>"words that are there are replaced only after a yes"});
    }
    var no=new Desk{Says=false};no.Show("Search","Edit",R(10,10,80,20));no.Texts["Search"]="my own words";
    Check(Thrown(()=>Carry(no,fill)) is OperationCanceledException && no.Texts["Search"]=="my own words","and after a no they stay");
}
{
    var desk=new Desk{Title="Chats"};desk.Show("Anna, see you at 8","ListItem",R(10,10,80,20));desk.Show("Annabel, thanks","ListItem",R(10,50,80,20));desk.On["Anna, see you at 8"]=()=>{desk.Title="Anna - Chats";desk.Change();};
    var chat=KnownSteps.Fill(KnownSteps.Read("""[{"do":"press","name":["{who}"],"role":"ListItem","match":"starts","then":{"title":["{who}"]}}]"""),new Dictionary<string,string>{["who"]="Anna"})!;
    var r=Play(desk,()=>new FastLoop(desk,null,Lasting,desk.Clock).Carry(chat,true,new(),default));
    Check(r.Confirmed && desk.Pressed.SequenceEqual(["Anna, see you at 8"]),"the chat that begins with the name, not Annabel, checked by the window title");
    desk=new Desk();desk.Show("Anna, see you at 8","ListItem",R(10,10,80,20));desk.Show("Anna Berg, hi","ListItem",R(10,50,80,20));
    r=Play(desk,()=>new FastLoop(desk,null,Lasting,desk.Clock).Carry(chat,true,new(),default));
    Check(r.Why==FastWhy.Ambiguous && desk.Pressed.Count==0,"two chats that begin with it: nothing pressed");
    desk=new Desk();desk.Show("Export","TabItem",R(10,10,80,20));desk.Show("Export","Button",R(10,50,80,20));desk.On["Export"]=()=>desk.Show("Ready",R(300,10,80,20));
    r=Carry(desk,Press("Export","\"then\":{\"see\":[\"Ready\"]}"));
    Check(r.Confirmed && desk.Boxes[0].Y==50,"the role tells two with one name apart");
    desk=new Desk();
    r=Carry(desk,"""{"do":"key","key":"Ctrl+Shift+B","then":{"unsure":true}}""");
    Check(r==new FastResult(FastWhy.None,1,false,false) && desk.Pressed.SequenceEqual(["Ctrl+Shift+B"]),"an “unsure” key goes out once, and is never called checked");
    desk=new Desk();desk.On["F5"]=()=>{desk.Title="Slide Show";desk.Change();};
    Check(Carry(desk,"""{"do":"key","key":"F5","then":{"title":["Slide show"]}}""").Confirmed,"a key can be checked by the window title");
    desk=new Desk();desk.Clock.At(3000,()=>desk.Show("Preview",R(10,10,80,20)));
    Check(Carry(desk,"""{"do":"yours","text":"Choose a file."},{"do":"wait","then":{"see":["Preview"]},"wait":9000}""") is {Why:FastWhy.Person},"a step for the person needs a result to wait for");
    desk=new Desk();desk.Clock.At(3000,()=>{desk.Person_=true;desk.Show("Preview",R(10,10,80,20));});
    Check(Carry(desk,"""{"do":"yours","text":"Choose a file.","then":{"see":["Preview"]}}""").Finished && desk.Questions.Single()=="Choose a file.","the person's own step is waited for, and their mouse is no takeover then");
}
for(int at=0;at<=1400;at+=20){
    var desk=Sheet();using var stop=new CancellationTokenSource();int after=-1;
    desk.Clock.At(at,()=>{stop.Cancel();after=desk.Pressed.Count;});
    var e=Thrown(()=>Carry(desk,pivot,token:stop.Token));
    if(!(e is OperationCanceledException && desk.Pressed.Count==after && desk.Listening==0 || e==null && after==-1))throw new Exception("FAIL stop in a skill at "+at);
    desk=Sheet();after=-1;desk.Clock.At(at,()=>{desk.Person_=true;after=desk.Pressed.Count;});
    e=Thrown(()=>Carry(desk,pivot));
    if(!(e is InputTakeoverException && desk.Pressed.Count==after && desk.Listening==0 || e==null && after==-1))throw new Exception("FAIL takeover in a skill at "+at);
}
Check(true,"“stop” and the person's own mouse at 71 moments of a skill: nothing is pressed after either");

// With the slower planner
FastResult Task_(Desk desk,Planner planner,FastNotes notes,CancellationToken token=default,string request=Ask)=>
    Play(desk,()=>FastTask.Run(request,planner,new FastLoop(desk,null,Lasting,desk.Clock),notes,token));
{
    var desk=Library();var notes=new FastNotes();
    var planner=new Planner(desk.Clock,3000,
        new FastPlan([new("Library","Albums")]),new FastPlan([new("Albums","Recent"),new("Recent","Recently added")]));
    var r=Task_(desk,planner,notes);
    Check(r==new FastResult(FastWhy.None,3,false,true) && planner.Seen[1].Any(n=>n is {What:FastEvent.Confirmed,Label:"Library"}),"the planner hears what the fast helper did, and carries on from there");
    Check(notes.Read().Length==0,"the notes are emptied when the task ends");
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));
    var same=new FastPlan([new("Library")]);
    var r=Task_(desk,new(desk.Clock,100,same,same,same,same),new());
    Check(r.Why==FastWhy.Repeat && r.Sent && desk.Pressed.Count==1,"a planner that repeats an unconfirmed press is stopped");
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.Show("Albums",R(10,50,80,20));
    FastPlan One(string label)=>new([new(label,"Zed",WaitMs:1000)]);
    var r=Task_(desk,new(desk.Clock,1,One("Library"),One("Albums"),One("Library")),new(),request:"click Library then Albums then Library");
    Check(r.Why==FastWhy.Repeat && r.Sent && desk.Pressed.SequenceEqual(["Library","Albums"]),"every unclear press is remembered, not only the last one");
    desk=new Desk();desk.Show("Library",R(10,10,80,20));
    r=Task_(desk,new(desk.Clock,1,One("Library")),new());
    Check(r==new FastResult(FastWhy.NoChange,0,true,false) || r==new FastResult(FastWhy.NotConfirmed,0,true,false),"when the planner has nothing more, the real reason is reported: "+r.Why);
}
{
    var desk=new Desk();desk.Show("Library",R(10,10,80,20));desk.On["Library"]=()=>desk.Change();
    var planner=new Planner(desk.Clock,10,Enumerable.Repeat(new FastPlan([new("Library")]),9).ToArray());
    Check(Task_(desk,planner,new(),request:"click Library, "+string.Join(", ",Enumerable.Repeat("then Library",8))).Why==FastWhy.TooManyPlans && planner.Seen.Count==FastTask.MaxPlans,"four plans is the limit for one request");
    planner=new(desk.Clock,10,new FastPlan([new("Settings")]));
    Check(Task_(desk,planner,new()).Why==FastWhy.NotAsked && planner.Seen.Count==1,"the planner can't widen what the person asked for");
    planner=new(desk.Clock,10,new FastPlan([new("Allow")]));
    Check(Task_(desk,planner,new(),request:"click Allow").Why==FastWhy.Approval,"and it can't have the fast helper approve something");
}
{
    // “Actually, open the other one” while the planner thinks. It ignores the cancel and answers late.
    var desk=Library();using var stop=new CancellationTokenSource();
    var planner=new Planner(desk.Clock,3000,Three()){Deaf=true};
    desk.Clock.At(1000,stop.Cancel);
    var e=Thrown(()=>Task_(desk,planner,new(),stop.Token));
    desk.Clock.Pass(10_000);
    Check(e is OperationCanceledException && desk.Pressed.Count==0,"a plan that arrives after a correction is never used");
}
{
    var notes=new FastNotes();for(int i=0;i<500;i++)notes.Add(FastEvent.Pressed,i.ToString());
    Check(notes.Read() is {Length:FastNotes.Most} left && left[^1].Label=="499","the notes keep the newest 32 entries");
}
{
    var desk=new Desk();var loop=new FastLoop(desk,null,Lasting,desk.Clock);
    var e=Thrown(()=>Play(desk,async()=>{
        var first=loop.Run(Ask,Plan(new FastStep("Library")),new(),default);
        try{return await loop.Run(Ask,Plan(new FastStep("Library")),new(),default);}finally{await first;}
    }));
    Check(e is InvalidOperationException {Message:"One plan at a time."},"two plans can't run at once");
}
// What the review of the known steps found
{
    FastResult Known(Desk desk,out FastLoop loop,params KnownStep[] steps){var l=loop=new FastLoop(desk,null,Lasting,desk.Clock);return Play(desk,()=>l.Carry(steps,true,new(),default));}
    var desk=new Desk();desk.Show("Publish",R(10,10,60,20));
    var r=Known(desk,out var loop,new(KnownDo.Yours,Text:"Check the names in the list.",Then:new(See:["Publish"])),new(KnownDo.Press,["Publish"],"Button",Then:new(See:["Published"])));
    Check(r is {Why:FastWhy.Person,Done:0} && desk.Pressed.Count==0 && loop.Tried=="The rest is yours: Check the names in the list.","a part of the person whose sign was there before is never taken as done");
    desk=new Desk();desk.Rule=_=>FastMay.Person;desk.Show("Delete",R(10,10,60,20));desk.Show("Trash",R(10,60,60,20));
    r=Known(desk,out _,new KnownStep(KnownDo.Press,["Delete"],"Button",Then:new(See:["Trash"])));
    Check(r.Why==FastWhy.Person && desk.Pressed.Count==0,"nor a button that only the person presses");
    desk=new Desk();desk.Rule=s=>FastMay.Ask;desk.Show("Save",R(10,10,60,20));desk.On["Save"]=()=>desk.Show("Name",R(10,60,60,20));desk.On["Enter"]=()=>desk.Show("Ready",R(90,60,60,20));
    r=Known(desk,out _,new KnownStep(KnownDo.Press,["Save"],"Button",Then:new(See:["Name"])),new KnownStep(KnownDo.Key,Key:"Enter",Then:new(See:["Ready"])));
    Check(r.Finished && desk.Questions.Count==2 && !desk.Questions[0].Contains("Enter") && desk.Questions[1].Contains("Enter"),"Enter is asked about when its dialog is there: "+string.Join(" / ",desk.Questions));
    desk=new Desk();desk.Rule=s=>FastMay.Ask;desk.Show("Read / Unread",R(10,10,60,20));desk.On["Read / Unread"]=()=>desk.Show("Ready",R(90,60,60,20));
    r=Known(desk,out _,new KnownStep(KnownDo.Press,["Mark as read","Read / Unread"],"Button",Then:new(See:["Ready"])));
    Check(r.Finished && desk.Questions.Count==2 && desk.Questions[1].Contains("Read / Unread"),"a yes for one name is none for another: "+string.Join(" / ",desk.Questions));
    (string Kind,Rectangle Box)[] apart=[("Button",R(0,0,50,20)),("SplitButton",R(200,0,50,20))],one=[("SplitButton",R(0,0,50,20)),("Button",R(0,0,30,20))];
    Check(KnownSteps.Meant("Button",apart,c=>c.Kind,c=>c.Box).Length==2 && KnownSteps.Meant("Button",one,c=>c.Kind,c=>c.Box).Length==1 && KnownSteps.Meant("Button",apart,c=>c.Kind).Length==1,"two kinds of button with one name are unclear, one inside the other is not, and a group decides");
}
// The first press starts from the reading that the plan was made from
{
    int Looks(FastSeen? early,Action<Desk>? more,out Desk desk,out FastResult r){
        var d=desk=new Desk();d.Show("Library",R(10,10,60,20));d.Show("Albums",R(10,60,60,20));more?.Invoke(d);d.Early=early;d.On["Library"]=()=>d.Show("Ready",R(90,60,60,20));
        var loop=new FastLoop(d,null,Lasting,d.Clock);d.Looks=0;r=Play(d,()=>loop.Run(Ask,Plan(new FastStep("Library")),new(),default));return d.Looks;
    }
    var right=new FastSeen(SceneMatch.Unique,R(10,10,60,20),"Library");
    int before=Looks(null,null,out _,out _),now=Looks(right,null,out var desk,out var r);
    Check(r.Finished && desk.Pressed.SequenceEqual(["Library"]) && now==before-1,$"one look less: {now} instead of {before}");
    Looks(new(SceneMatch.Unique,R(10,60,60,20),"Library"),null,out desk,out r);
    Check(r.Finished && desk.Pressed.SequenceEqual(["Library"]),"a reading that is out of date presses nothing else: "+string.Join(", ",desk.Pressed));
    Looks(right,d=>{d.Hide("Library");d.Show("Delete",R(10,10,60,20));},out desk,out r);
    Check(!r.Finished && desk.Pressed.Count==0,"nor what has taken its place");
    Looks(right,d=>d.Show("Library",R(200,10,60,20)),out desk,out r);
    Check(!r.Finished && desk.Pressed.Count==0,"nor one of two that have come since");
    Looks(right,d=>d.Rule=_=>FastMay.Ask,out desk,out r);
    Check(r.Why==FastWhy.Approval && desk.Pressed.Count==0,"and it needs the same yes as before");
}
// A window that changes without a signal, such as Settings
{
    FastResult Quiet(bool changes,out Desk desk){
        var d=desk=new Desk();d.Show("Library",R(10,10,60,20));d.Show("Albums",R(10,60,60,20));d.On["Library"]=()=>{};d.On["Albums"]=()=>d.Change();d.Other=()=>changes && d.Pressed.Count==1;
        var loop=new FastLoop(d,null,Lasting,d.Clock);return Play(d,()=>loop.Run("click library, then click albums",Plan(new FastStep("Library"),new FastStep("Albums")),new(),default));
    }
    Check(Quiet(true,out var desk).Finished && desk.Pressed.SequenceEqual(["Library","Albums"]),"other names on the screen count as a change");
    Check(Quiet(false,out desk).Why==FastWhy.NoChange && desk.Pressed.SequenceEqual(["Library"]),"and without them it stops after the first press");
}
// "Photos page" was not there yet when the plan was made
{
    (FastResult,string) Late(string request,string[] steps,Action<Desk> more){
        var d=new Desk();d.Show("Library",R(10,10,60,20));d.Show("Photos",R(10,60,60,20));d.On["Library"]=()=>{more(d);d.Change();};d.On["Photos"]=()=>d.Change();d.On["Photos page"]=()=>d.Change();
        var loop=new FastLoop(d,null,Lasting,d.Clock);var r=Play(d,()=>loop.Run(request,Plan(steps.Select(s=>new FastStep(s)).ToArray()),new(),default));return (r,string.Join(", ",d.Pressed));
    }
    var a=Late("click library, then click the photos page",["Library","Photos"],d=>d.Show("Photos page",R(200,60,60,20)));
    Check(a is ({Why:FastWhy.Ambiguous,Done:1},"Library"),"“Photos page” that came later is not “Photos”: "+a);
    a=Late("click library, then click the photos page",["Library","Photos"],d=>d.Far="photos page");
    Check(a is ({Why:FastWhy.Ambiguous,Done:1},"Library"),"nor one further down");
    a=Late("click library, then click the photos page",["Library","Photos"],d=>{});
    Check(a is ({Finished:true},"Library, Photos"),"without it, “photos” is meant");
    a=Late("click library, then photos, then the photos page",["Library","Photos","Photos page"],d=>d.Show("Photos page",R(200,60,60,20)));
    Check(a is ({Finished:true},"Library, Photos, Photos page"),"and both can be asked for: "+a);
}
Console.WriteLine($"{passed} checks passed.");
