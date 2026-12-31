// The order of thinking ahead and what a request gets from it, with a made-up window and a made-up model. No Windows needed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DrewOrbit;
using Room=DrewOrbit.ThinkAhead.Room;
using Question=DrewOrbit.ThinkAhead.Question;

int good=0,bad=0;
void Check(bool ok,string what){if(ok)good++;else{bad++;Console.WriteLine("FAILED: "+what);}}
static byte[] B(string s)=>Encoding.UTF8.GetBytes(s);
static async Task Until(Func<bool> done){var c=Stopwatch.StartNew();while(!done() && c.ElapsedMilliseconds<3000)await Task.Delay(2);}

// ---- Answers: only for the very same question
{
    var a=new AheadAnswers();int sent=0;
    Task<string> Send(CancellationToken t){sent++;return Task.FromResult("7");}
    Check(await a.Take(B("q"),default)==null,"nothing was asked ahead");
    Check(await a.Ask(B("list one"),Send,()=>false,default)=="7","asked ahead");
    Check(await a.Take(B("list one"),default)=="7","the same question gets it");
    Check(await a.Take(B("list one."),default)==null,"one letter more is another question");
    Check(await a.Ask(B("list one"),Send,()=>false,default)=="7" && sent==1,"known already, not sent again");
    Check(await a.Ask(B("list one."),Send,()=>false,default)==null && sent==1,"what a request asked itself isn't asked again");
    a.Fresh();
    Check(await a.Ask(B("list one."),Send,()=>false,default)=="7" && sent==2,"a new sentence may ask it");
    a.Forget();
    Check(await a.Take(B("list one"),default)==null,"nothing is left after stop");
    Check(a.Used==1,"used once");
}
{   // A request joins a question that is on its way, and whoever prepared it can't take it away then.
    var a=new AheadAnswers();var gate=new TaskCompletionSource<string>();using var stop=new CancellationTokenSource();CancellationToken seen=default;
    var ahead=a.Ask(B("q"),t=>{seen=t;return gate.Task;},()=>false,stop.Token);
    await Until(()=>seen.CanBeCanceled);
    var asked=a.Take(B("q"),default);stop.Cancel();await Task.Delay(20);
    Check(!asked.IsCompleted && !seen.IsCancellationRequested,"it goes on for the request");
    gate.SetResult("3");Check(await asked=="3","and the request gets it");
    await Task.WhenAny(ahead,Task.Delay(500));
}
{   // Another question of a request ends it at once.
    var a=new AheadAnswers();int sent=0;bool busy=false;
    async Task<string> Send(CancellationToken t){if(Interlocked.Increment(ref sent)==1)await Task.Delay(5000,t);return "ok";}
    var ahead=a.Ask(B("q"),Send,()=>Volatile.Read(ref busy),default);await Until(()=>sent==1);
    busy=true;var c=Stopwatch.StartNew();
    Check(await a.Take(B("other"),default)==null && c.ElapsedMilliseconds<200,"a request never waits for something else");
    await Task.Delay(80);Check(sent==1,"it waits while the request has the model");
    busy=false;Check(await ahead=="ok" && sent==2,"and is asked again afterwards");
}
{   // Stop while it runs, a failure, a request that is given up.
    var a=new AheadAnswers();bool on=false,ended=false;
    var ahead=a.Ask(B("q"),async t=>{on=true;try{await Task.Delay(5000,t);}finally{ended=true;}return "late";},()=>false,default);
    await Until(()=>on);var c=Stopwatch.StartNew();a.Forget();
    Check(await ahead==null && ended && c.ElapsedMilliseconds<300,"stop ends it");
    Check(await a.Take(B("q"),default)==null,"and keeps nothing");
    var b=new AheadAnswers();
    Check(await b.Ask(B("q"),t=>throw new InvalidOperationException(),()=>false,default)==null && await b.Take(B("q"),default)==null,"a failure is no answer");
    using var gone=new CancellationTokenSource();bool cut=false;on=false;
    var slow=b.Ask(B("w"),async t=>{on=true;try{await Task.Delay(5000,t);}catch(OperationCanceledException){cut=true;throw;}return "";},()=>false,default);
    await Until(()=>on);var take=b.Take(B("w"),gone.Token);gone.Cancel();
    bool threw=false;try{await take;}catch(OperationCanceledException){threw=true;}
    await Until(()=>cut);Check(threw && cut,"a request that is stopped stops the model too");
}
{   // Many at once: every answer belongs to its question.
    var a=new AheadAnswers();var r=new Random(7);bool wrong=false;int hits=0;
    var asks=Enumerable.Range(0,300).Select(i=>Task.Run(async()=>{string q="q"+i%20;await a.Ask(B(q),async t=>{await Task.Yield();return q;},()=>false,default);}));
    var takes=Enumerable.Range(0,300).Select(i=>Task.Run(async()=>{await Task.Delay(r.Next(8));string q="q"+i%25;var got=await a.Take(B(q),default);if(got!=null){Interlocked.Increment(ref hits);if(got!=q)wrong=true;}}));
    var all=Task.WhenAll(asks.Concat(takes));
    Check(await Task.WhenAny(all,Task.Delay(10000))==all,"nobody waits forever");Check(!wrong,"no mixed-up answer");
}

// ---- The order
async Task<(ThinkAhead T,Fake H)> Say(Action<Fake>? set,string careful,params string[] live){
    var h=new Fake();set?.Invoke(h);var t=new ThinkAhead(h);
    foreach(var w in live){t.Hear(1,w,false);await t.Work;}
    if(careful!="")t.Hear(1,careful,true);await t.Work;return(t,h);
}
string Log(Fake h)=>string.Join(" ",h.Log);
{
    var (_,h)=await Say(null,"","make the","make the page","make the page dark");
    Check(Log(h)=="look read:list private? read:rules+pic","while speaking it only reads: "+Log(h));
    (_,h)=await Say(null,"Make the page dark.","make the page dark");
    Check(Log(h)=="look read:list private? read:rules+pic pick1 pick2 private? plan+pic","then it asks what the request will ask: "+Log(h));
    (_,h)=await Say(f=>f.Fits=true,"Make the page dark.","make the page dark");
    Check(Log(h).EndsWith("pick1 pick2"),"a button fits, so no next step is planned: "+Log(h));
    (_,h)=await Say(f=>f.Settle=true,"Click settings.","click settings");
    Check(Log(h)=="look read:list","a name that is there needs no model: "+Log(h));
    (_,h)=await Say(f=>f.NamesFor=true,"Click the gear.","click the");
    Check(Log(h).EndsWith("pick1 pick2 names"),"names, then no plan: "+Log(h));
    (_,h)=await Say(f=>f.FormFor=true,"Add milk to my list.");
    Check(Log(h)=="form","an everyday kind needs no look at the window: "+Log(h));
}
// ---- What must never happen
{
    var (_,h)=await Say(f=>f.Private=true,"Make the page dark.","make the page dark");
    Check(Log(h)=="look look","a private window: nothing goes to the model: "+Log(h));
    (_,h)=await Say(f=>f.PrivatePicture=true,"Make the page dark.","make the page dark");
    Check(!Log(h).Contains("+pic") && Log(h).Contains("private? look"),"it became private: no picture: "+Log(h));
    (_,h)=await Say(f=>f.Card=Room.None,"Make the page dark.","make the page dark");
    Check(Log(h)=="","a game: nothing at all: "+Log(h));
    (_,h)=await Say(f=>f.Card=Room.Questions,"Make the page dark.","make the page dark");
    Check(Log(h)=="look pick1 pick2","a film: only the short questions at the pause: "+Log(h));
    (_,h)=await Say(f=>f.Want=false,"Make the page dark.","make the page dark");
    Check(Log(h)=="","look away, battery, microphone off: nothing at all");
    (_,h)=await Say(f=>f.Behind=true,"Make the page dark.");
    Check(Log(h)=="look pick1","the request is ahead, so it stops: "+Log(h));
    (_,h)=await Say(f=>f.Moved=true,"Make the page dark.");
    Check(!Log(h).Contains("pick"),"another page came: nothing is asked for the old one: "+Log(h));
}
// Stop at every point: after it nothing more reaches the model.
for(int at=0;at<12;at++){
    var h=new Fake{Slow=6};var t=new ThinkAhead(h);int n=at;int after=-1;
    h.Step=()=>{if(n--==0){t.Drop();h.Want=false;after=h.Sent;}};
    t.Hear(1,"make the page dark",false);await Task.Delay(15);t.Hear(1,"Make the page dark.",true);await t.Work;await Task.Delay(10);
    Check(after<0 || h.Sent==after,$"stop at step {at}: {h.Sent-after} more");
}
{   // The person speaks on after a pause: the questions for the half sentence end.
    var h=new Fake{Slow=40};var t=new ThinkAhead(h);
    t.Hear(1,"make the page",false);await t.Work;t.Hear(1,"Make the page.",true);await Until(()=>h.Log.Contains("pick1"));
    t.Hear(1,"make the page dark",false);await t.Work;Check(!h.Log.Contains("pick2") && !h.Log.Contains("plan+pic"),"half a sentence isn't followed up: "+Log(h));
    t.Hear(1,"Make the page dark.",true);await t.Work;Check(h.Log.Last()=="plan+pic","the whole one is: "+Log(h));
}
{   // The final words are others.
    var h=new Fake{Slow=40};var t=new ThinkAhead(h);
    t.Hear(1,"Make the page dark.",true);await Until(()=>h.Log.Contains("pick1"));t.Ended("Make the page bark.");await t.Work;
    Check(!h.Log.Contains("pick2"),"other final words end it");
    h=new Fake{Slow=10};t=new(h);t.Hear(1,"Make the page dark.",true);await Until(()=>h.Log.Contains("pick1"));t.Ended("Make the page dark.");await t.Work;
    Check(h.Log.Last()=="plan+pic","the same final words don't");
}
// ---- The card
Check(ThinkAhead.RoomFor(null,false)==Room.None && ThinkAhead.RoomFor(.9,false)==Room.None && ThinkAhead.RoomFor(.1,true)==Room.Questions && ThinkAhead.RoomFor(.1,false)==Room.All,"room on the card");
(string,double)[] film=[("pid_50_luid_0x0_0x1_phys_0_eng_5_engtype_VideoDecode",4)];
Check(OpeningPace.Video(film,9) && !OpeningPace.Video(film,50) && !OpeningPace.Video([("pid_50_luid_0x0_0x1_phys_0_eng_0_engtype_3D",80)],9),"a film");
Console.WriteLine($"{good} of {good+bad} checks passed");
return bad==0?0:1;

sealed class Fake:ThinkAhead.IHands,ThinkAhead.IScene
{
    internal readonly List<string> Log=[];
    internal bool Fits,Settle,NamesFor,FormFor,Private,PrivatePicture,Behind,Moved;internal volatile bool Want=true;internal Room Card=Room.All;internal int Slow;
    internal volatile int Sent;internal Action? Step;
    void Say(string s,bool sends=false){lock(Log)Log.Add(s);if(sends)Sent++;Step?.Invoke();}
    public bool Wanted()=>Want;
    Room ThinkAhead.IHands.Card()=>Card;
    public async Task<ThinkAhead.IScene?> Look(CancellationToken t){Say("look");if(Slow>0)await Task.Delay(Slow,t);return Private?null:this;}
    public async Task<string?> Ask(Question q,string? picture,string goal,CancellationToken t){t.ThrowIfCancellationRequested();Say(q.Rules+(picture!=null?"+pic":""),true);if(Slow>0)await Task.Delay(Slow,t);return Behind?null:"0";}
    public async Task<bool> Read(string rules,string? picture,CancellationToken t){t.ThrowIfCancellationRequested();Say("read:"+rules+(picture!=null?"+pic":""),true);if(Slow>0)await Task.Delay(Slow,t);return true;}
    public Question? Form(string w)=>FormFor?new("form",w):null;
    public bool FormFits(string a,string w)=>true;
    public bool Fresh=>true;public bool Same=>!Moved;
    public bool Settled(string w)=>Settle;
    public string? FirstList(string w)=>"list";
    public bool CanPick(string w)=>true;
    public async Task<bool> Pick(string w,Func<Question,CancellationToken,Task<string?>> ask,CancellationToken t){
        if(await ask(new("pick1",w),t)==null || await ask(new("pick2",w),t)==null)return false;return Fits;}
    public Question? Names(string w)=>NamesFor?new("names",w):null;
    public Question? Plan(string w)=>new(Log.Contains("pick1")?"plan":"rules",w);
    public Task<string?> Picture(CancellationToken t){Say("private?");return Task.FromResult(PrivatePicture?null:"pixels");}
}
