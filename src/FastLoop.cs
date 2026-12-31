using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal enum FastAsk{StillWaiting,NewWindow}
internal sealed record FastQuestion(FastAsk Ask,string Label,Rectangle Area,long Version);
// The small model has no answer that presses, picks or allows anything. It can
// only make the loop wait or hand the task back.
internal enum FastAnswer{Wait,Ordinary,Strange}
internal interface IFastModel{Task<FastAnswer> Look(FastQuestion question,CancellationToken token);}

// What to look for. Any of the names will do. Role "" is a control of any kind, and with Text also plain text.
internal sealed record FastTarget(string[] Names,string Role="",string In="",bool Starts=false,bool Text=false,bool Switch=false);
internal readonly record struct FastSeen(SceneMatch Match,Rectangle Box=default,string Label=""){
    internal bool There=>Match is SceneMatch.Unique or SceneMatch.Ambiguous;
    // Several names for one thing. Two different places are two things.
    internal static FastSeen Join(IEnumerable<FastSeen> all){
        var hits=all.Where(h=>h.Match!=SceneMatch.Missing).DistinctBy(h=>(h.Match,h.Box)).ToArray();
        if(hits.Length==0)return new(SceneMatch.Missing);
        if(hits.Any(h=>h.Match==SceneMatch.Stale))return new(SceneMatch.Stale);
        return hits.Length==1?hits[0]:new(SceneMatch.Ambiguous);
    }
}
// Go: today's rules need no question. Ask: a question first. Person: only the person does this.
// Lost: the app's own way of finding controls does not find this one there.
internal enum FastMay{Go,Ask,Person,Lost}

// The loop's only way to reach the computer. The app supplies its own checks.
internal interface IFastWorld{
    Rectangle Area{get;}
    string Title{get;}
    // Starts change signals. Disposing must stop them. Called only while a plan runs.
    IDisposable Listen(Action<FastChange> changed);
    // Throws InputTakeoverException when the person used the mouse or keyboard.
    // False when another window is in front.
    bool SameWindow();
    // Returns at once unless the task is paused, held for typing or for a possible "stop".
    Task Hold(CancellationToken token);
    // Every look reads the window. Stale means that it could not be read in time.
    Task<FastSeen> Find(FastTarget target,CancellationToken token);
    // The same for another name, out of the look that was just taken. Stale when that look can't tell.
    FastSeen Also(FastTarget target)=>new(SceneMatch.Stale);
    // The same out of the reading that the plan was made from, when one short look says that the control is still at
    // that place. Never the last word: right before a press everything is read again.
    Task<FastSeen> Glance(FastTarget target,CancellationToken token)=>Task.FromResult(new FastSeen(SceneMatch.Stale));
    // Whether a control has exactly this name, also where it is scrolled out of view. Not knowing counts as yes.
    Task<bool> Anywhere(string name,CancellationToken token)=>Task.FromResult(false);
    // Whether the window shows other names now than right before the last press. Some windows, such as Settings, send no signal.
    Task<bool> Differs(CancellationToken token)=>Task.FromResult(false);
    // A page can bring up buttons by itself while it loads.
    bool Web=>false;
    // By name and kind alone, before anything is on the screen. Never the last word.
    FastMay Expected(KnownStep step);
    // Everything the app knows about this control or key now.
    Task<FastMay> May(KnownStep step,FastSeen at,CancellationToken token);
    // Repeats every check immediately before input. False means that nothing was sent.
    Task<bool> Act(KnownStep step,FastSeen at,CancellationToken token);
    // The state of a check box or the words in a field. Null when it can't be read.
    Task<(bool? On,string? Text)> State(KnownStep step,FastSeen at,CancellationToken token);
    // Whether the newest small window over this one only explains a button, and can't be used.
    bool OnlyTip()=>false;
    // The window with this title is in front, and this program opened it apart from its own window.
    bool Opened(string[] title)=>false;
    // The job is done and its last step chose something in a menu. Closes a menu that stayed open.
    void CloseMenu(){}
    // Puts a question to the person. Returns only after a yes. Anything else ends the task.
    Task Consent(string question,string button,CancellationToken token);
    // The person does the next step. Their input is no takeover until the result is disposed.
    IDisposable Person(string what);
}

// Watches one window while known steps run, and does each one when its control is there.
// It looks after a change, not on a fast timer.
internal sealed partial class FastLoop(IFastWorld world,IFastModel? model,Func<string,bool> lasting,TimeProvider clock,IFastWays? ways=null){
    // Signals can be lost, so it also looks this often without one.
    internal const int LookMs=600,FirstMs=1500,SteadyMs=120,StillMs=150,AskMs=400,NoChangeMs=2500,MotionMs=1200,ModelMs=1500,Gap=40;
    internal const int MaxAsks=3,MaxRefusals=2;
    FastInbox inbox=null!;
    CancellationToken token;
    int asks,running;
    long asked,held;
    // The next button was not there right before a press. When it shows, the press has worked.
    bool fresh;
    // It is there now, and since when. The next step starts from this look. Right before its press it looks again.
    (FastTarget For,FastSeen At,long Since)? ahead;
    bool questions;
    // The name or key that was in the question. A yes is good for that one only.
    readonly Dictionary<KnownStep,string> agreed=new(ReferenceEqualityComparer.Instance);
    // Waiting limits don't count the time a person held or paused the task.
    long Active=>inbox.Now-held;

    // A plan from the person's own words. It asks nothing: what needs a question goes back.
    internal Task<FastResult> Run(string request,FastPlan plan,FastNotes notes,CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        var why=FastScope.Judge(request,plan,lasting,notes.Pressed());
        if(why!=FastWhy.None){notes.Add(FastEvent.HandedBack,"",why);return Task.FromResult(new FastResult(why,0,false,false));}
        return Carry(plan.Steps.Select(s=>new KnownStep(KnownDo.Press,[s.Label],Not:FastAsked.Longer(request,s.Label) is {} longer && !plan.Steps.Any(o=>FastScope.Words(o.Label)==longer)?longer:"",Wait:s.WaitMs,
            Then:s.Expect.Length==0?null:s.Gone?new(Gone:[s.Expect]):new(See:[s.Expect]))).ToArray(),false,notes,ct);
    }

    // Steps that are known beforehand. The caller has judged that the person asked for this job.
    // Every step is still put to the app's own rules, and with ask to the person where those need it.
    internal async Task<FastResult> Carry(IReadOnlyList<KnownStep> steps,bool ask,FastNotes notes,CancellationToken ct){
        if(Interlocked.Exchange(ref running,1)!=0)throw new InvalidOperationException("One plan at a time.");
        try{
            ct.ThrowIfCancellationRequested();
            token=ct;asks=0;ahead=null;asked=-1;held=0;questions=ask;agreed.Clear();
            Tried="";AppRefuses=false;
            inbox=new(world.Area,clock);
            if(ask)await AskOnce(steps);
            using var ears=world.Listen(inbox.Add);
            bool confirmed=true;
            for(int i=0;i<steps.Count;i++){
                var step=steps[i];
                var next=i+1<steps.Count && Target(steps[i+1]) is {} t && steps[i+1] is {Maybe:false,Match:""}?t:null;
                if(step.Unless is {} unless && await Shows(unless)){notes.Add(FastEvent.Skipped,Label(step));continue;}
                if(i==0 && step is {Do:KnownDo.Press,Maybe:false} && Target(step) is {} begin && await Ready() && await world.Glance(begin,token) is {Match:SceneMatch.Unique} early)ahead=(begin,early,inbox.Now);
                var did=await Do(step,next,ask,notes,i==0);
                if(did.Why==FastWhy.None){
                    if(did.Skipped){notes.Add(FastEvent.Skipped,Label(step));continue;}
                    confirmed&=did.Checked;
                    notes.Add(did.Checked?FastEvent.Confirmed:FastEvent.Changed,did.Label);
                    continue;
                }
                notes.Add(FastEvent.HandedBack,did.Label,did.Why);
                return new(did.Why,i,did.Sent,false);
            }
            if(steps.Count>1 && steps[^1] is {Do:KnownDo.Press,Role:"MenuItem"} && await Ready())world.CloseMenu();
            return new(FastWhy.None,steps.Count,false,confirmed);
        }finally{Volatile.Write(ref running,0);}
    }

    // The same press in another form keeps the yes that the person gave to it.
    KnownStep Same(KnownStep said,KnownStep now){if(agreed.TryGetValue(said,out var name))agreed[now]=name;return now;}
    bool Agreed(KnownStep step,FastSeen at)=>agreed.TryGetValue(step,out var name) && (step.Do==KnownDo.Key || Ways.Plain(name)==Ways.Plain(at.Label));
    static string Label(KnownStep s)=>s.Do==KnownDo.Key?s.Key:s.Name?.FirstOrDefault()??"";
    static FastTarget? Target(KnownStep s)=>s.Name is {Length:>0} n?new(n,s.Role,s.In,s.Match=="starts",Switch:s.Do==KnownDo.Set):null;
    static FastTarget Words(string[] names)=>new(names,Text:true);
    async Task<bool> Shows(KnownCheck check)=>await Ready() && (await world.Find(Words(check.See!),token)).There;

    // One question for all the ordinary buttons that would each need one. It names every one of them.
    // Answers such as OK are asked when they are on the screen, because the question there matters. So are
    // keys: Enter answers whatever is in front by then.
    async Task AskOnce(IReadOnlyList<KnownStep> steps){
        var need=steps.Where(s=>s.Do is KnownDo.Press or KnownDo.Double or KnownDo.Right or KnownDo.Set && !FastScope.Answer(Label(s)) && world.Expected(s)==FastMay.Ask).ToArray();
        if(need.Length==0)return;
        static string Verb(KnownStep s)=>s.Do==KnownDo.Set?s.On==true?"turn on":"turn off":"press";
        string text=string.Join(", then ",need.Select((s,i)=>(i>0 && Verb(s)==Verb(need[i-1])?"":Verb(s)+" ")+"“"+Label(s)+"”"));
        await world.Consent(char.ToUpperInvariant(text[0])+text[1..]+"?",need.Any(s=>s.Do==KnownDo.Set)?"Go ahead":"Press",token);
        foreach(var s in need)agreed[s]=Label(s);
    }

    readonly record struct Did(FastWhy Why,string Label="",bool Sent=false,bool Checked=false,bool Skipped=false);
    async Task<Did> Do(KnownStep step,FastTarget? next,bool ask,FastNotes notes,bool first){
        var proof=new Proof(step.Then,step.Then==null && ask?next:null);
        if(step.Do==KnownDo.Wait)return new(await Settle(step,proof,0,true));
        if(step.Do==KnownDo.Yours)return await Personal(step,proof,step.Text);
        // Nothing was pressed before the first step, so nothing is on its way that would bring its control.
        int wait=ways!=null && first && !step.Maybe?Math.Min(step.Wait,FirstMs):step.Wait;
        bool search=ways!=null && !step.Maybe && Target(step)!=null;
        // In a window at rest it won't come by itself. One look then says whether it is further down or in a menu.
        // After a press it may still be on its way. So then only a control that is there and scrolled away is brought into view early.
        int soon=search && wait>LookMs?LookMs:wait;
        var (why,before,already,at)=await Reach(soon==step.Wait?step:Same(step,step with{Wait=soon}),next,proof,notes);
        bool looked=false;
        if(soon<wait && why==FastWhy.NotFound){
            if(inbox.QuietMs>=LookMs && (first || await ScrolledAway(step))){
                looked=true;
                ((why,before,already,at),step)=await Another(step,next,proof,notes,step.Wait-wait);
                looked=why!=FastWhy.NotFound || Went.Count>0;
            }
            if(!looked)(why,before,already,at)=await Reach(Same(step,step with{Wait=wait-soon}),next,proof,notes);
        }
        if(!looked && search && why is FastWhy.NotFound or FastWhy.Refused)
            ((why,before,already,at),step)=await Another(step,next,proof,notes,step.Wait-wait);
        string label=at.Label is {Length:>0}?at.Label:Label(step);
        switch(why){
            case FastWhy.None:break;
            case FastWhy.Skipped:return new(FastWhy.None,label,Skipped:true);
            case FastWhy.AlreadyDone:return new(FastWhy.None,label,Checked:true);
            // Only the person does this. They do it now, and the job goes on when the result shows.
            case FastWhy.Person when ask && proof.Any:return await Personal(step,proof,"Press “"+label+"” yourself, and I’ll go on.");
            case FastWhy.Person:return new(FastWhy.Approval,label);
            default:return new(why,label);
        }
        if(step.Do==KnownDo.Set && step.Role=="MenuItem"){
            (why,bool seen)=await ReadMenu(step,at);
            return new(why,label,true,seen);
        }
        if(step.Do is KnownDo.Set or KnownDo.Fill){
            why=await ReadBack(step,at);
            return new(why,label,true,true);
        }
        if(step.Then?.Unsure==true)return new(FastWhy.None,label);
        why=await Settle(step,already?new(null,null):proof,before,false,fresh?next:null);
        // The window says that it is still working on it. It only waits longer, and never presses again.
        if(why==FastWhy.NotConfirmed && ways!=null && await ways.Survey(token) is {Busy:true})
            why=await Settle(step with{Wait=Ways.BusyMs},already?new(null,null):proof,before,false);
        return new(why,label,true,!already && proof.Any);
    }

    async Task<Did> Personal(KnownStep step,Proof proof,string what){
        FastWhy why;
        bool yours=step.Do==KnownDo.Yours;
        // What was there before the person began shows nothing. Then the job ends with what is left to do.
        if(proof.Any && (!await Ready() || await Holds(proof)!=false))proof=default;
        if(!proof.Any && yours)Tried="The rest is yours: "+step.Text;
        using(world.Person(what))why=proof.Any?await Settle(step with{Wait=KnownSteps.LongestWait},proof,0,true):FastWhy.Person;
        if(why==FastWhy.NotConfirmed && yours)Tried="I waited for you, and didn’t see this happen: "+step.Text;
        return new(why==FastWhy.NotConfirmed?FastWhy.Person:why,Label(step),Checked:true);
    }

    async Task<bool> ScrolledAway(KnownStep step)=>await ways!.Survey(token) is {Busy:false} v &&
        v.Controls.Where(c=>Ways.Matches(step,c)).ToArray() is {Length:>0} all && all.All(c=>!c.Shown && c.Enabled);

    // What shows that a step worked.
    readonly record struct Proof(KnownCheck? Then,FastTarget? Next){
        internal bool Any=>Next!=null || Then is {Unsure:false};
    }
    // Yes, no, or null when the window could not be read.
    async Task<bool?> Holds(Proof p){
        if(p.Then?.Title is {Length:>0} title){
            string now=" "+FastScope.Words(world.Title)+" ";
            return title.Any(t=>now.Contains(" "+FastScope.Words(t)+" ",StringComparison.Ordinal));
        }
        bool gone=p.Then?.Gone is {Length:>0};
        var seen=await world.Find(p.Next??Words(gone?p.Then!.Gone!:p.Then!.See!),token);
        return seen.Match==SceneMatch.Stale?null:seen.There!=gone;
    }

    // Before every look. A pause may last minutes, so the person is checked after it.
    async Task<bool> Ready(){
        token.ThrowIfCancellationRequested();
        long from=inbox.Now;
        await world.Hold(token);
        held+=inbox.Now-from;
        token.ThrowIfCancellationRequested();
        return world.SameWindow();
    }
    async Task Consent(string question,string button){
        long from=inbox.Now;
        await world.Consent(question,button,token);
        held+=inbox.Now-from;
        token.ThrowIfCancellationRequested();
    }

    // Does the step once. Only the reading of the window decides where the control is.
    // Already: what the step should bring about was there before, or was not certainly
    // absent. Seeing it afterwards then proves nothing.
    async Task<(FastWhy Why,long Before,bool Already,FastSeen At)> Reach(KnownStep step,FastTarget? next,Proof proof,FastNotes notes){
        long start=Active,since=0,opened=inbox.Opened;
        int refusals=0;
        FastSeen at=default;
        var target=Target(step);
        bool replace=false;
        Task Still()=>Task.Delay(TimeSpan.FromMilliseconds(Math.Max(1,SteadyMs-(inbox.Now-since))),clock,token);
        (FastWhy,long,bool,FastSeen) No(FastWhy why)=>(why,0,false,at);
        while(Active-start<step.Wait){
            if(!await Ready())return No(FastWhy.WindowChanged);
            long seen=inbox.Version;
            if(target!=null){
                bool had=ahead is {} hint && ReferenceEquals(hint.For.Names,target.Names);
                var found=had?ahead!.Value.At:await world.Find(target,token);
                if(had){at=found;since=ahead!.Value.Since;}
                ahead=null;
                if(found.Match!=SceneMatch.Unique){
                    at=default;
                    if(found.Match==SceneMatch.Ambiguous && inbox.QuietMs>=AskMs)return No(FastWhy.Ambiguous);
                    // The job is already past this tip or first-run box.
                    if(step.Maybe && found.Match==SceneMatch.Missing && next!=null && inbox.QuietMs>=StillMs && (await world.Find(next,token)).There)return No(FastWhy.Skipped);
                    if(await Ask(FastAsk.StillWaiting,Label(step))==FastAnswer.Strange)return No(FastWhy.Unexpected);
                    await Next(seen,LookMs);
                    continue;
                }
                // Something still sliding into place is not ready.
                if(found!=at){at=found;since=inbox.Now;}
                // A question, a state or a text needs it still. For a press the app's own checks run meanwhile,
                // and the look right before the press then decides.
                if(inbox.Now-since<SteadyMs && (step.Do!=KnownDo.Press || inbox.Opened!=opened)){await Still();continue;}
            }
            // A window that no step opened may be asking for something.
            long now=inbox.Opened;
            if(now==opened+1 && world.OnlyTip())opened=now;
            if(now!=opened){
                var answer=await Ask(FastAsk.NewWindow,Label(step));
                if(answer is null && inbox.Version!=seen){await Next(inbox.Version,Gap);continue;}
                if(answer==FastAnswer.Wait){await Next(seen,LookMs);continue;}
                if(answer!=FastAnswer.Ordinary)return No(FastWhy.Unexpected);
                opened=now;
            }
            if(step.Do is KnownDo.Set or KnownDo.Fill){
                var (on,text)=await world.State(step,at,token);
                if(step.Do==KnownDo.Set?on==step.On:text==step.Text)return No(FastWhy.AlreadyDone);
                if(step.Do==KnownDo.Set?on==null:text==null){
                    if(++refusals>=MaxRefusals)return No(FastWhy.Refused);
                    await Next(seen,LookMs);
                    continue;
                }
                if(step.Do==KnownDo.Fill && text!.Trim().Length>0 && !replace){
                    if(!questions)return No(FastWhy.Approval);
                    await Consent("Replace the text in “"+at.Label+"”?","Replace");
                    replace=true;
                    continue;
                }
            }
            if(step.Not.Length>0 && !step.Not.EndsWith(" button",StringComparison.Ordinal) && await world.Anywhere(step.Not,token))return No(FastWhy.Ambiguous);
            long began=inbox.Now;
            var may=await world.May(step,at,token);
            // It may still have been sliding while it was read. That is no refusal, and nothing to ask about.
            if(target!=null && may!=FastMay.Go && began-since<SteadyMs && (may==FastMay.Lost || inbox.Now-since<SteadyMs+Gap)){
                if(inbox.Now-since<SteadyMs)await Still();
                if((await world.Find(target,token))!=at){await Next(seen,Gap);continue;}
                may=await world.May(step,at,token);
            }
            if(may==FastMay.Lost){
                if(++refusals>=MaxRefusals)return No(FastWhy.Refused);
                at=default;
                await Next(seen,LookMs);
                continue;
            }
            if(may==FastMay.Person)return No(FastWhy.Person);
            if(may!=FastMay.Go && !Agreed(step,at)){
                if(!questions)return No(FastWhy.Approval);
                await Consent((step.Do==KnownDo.Fill?"Write in “":"Press “")+(target==null?step.Key:at.Label)+"”?",step.Do==KnownDo.Fill?"Write":"Press");
                // Good for this one step. Everything is looked at again first.
                agreed[step]=target==null?step.Key:at.Label;at=default;
                continue;
            }
            bool already=proof.Any && await Holds(proof)!=false;
            if(target!=null && inbox.Now-since<SteadyMs)await Still();
            // The answers, or a pause, took time. All of this has to hold now.
            if(!await Ready())return No(FastWhy.WindowChanged);
            if(inbox.Opened!=opened || target!=null && await world.Find(target,token)!=at){
                at=default;
                await Next(seen,Gap);
                continue;
            }
            token.ThrowIfCancellationRequested();
            // "Photos page" was said, and it is there now too. A window that was still filling up had only "Photos" when the plan was made.
            if(step.Not.Length>0 && target!=null && world.Also(new([step.Not])).Match!=SceneMatch.Missing)return No(FastWhy.Ambiguous);
            // On a page that is still changing by itself, a new button may have nothing to do with the press.
            fresh=!proof.Any && (!world.Web || inbox.QuietMs>=StillMs) && step.Do==KnownDo.Press && next!=null && target!=null && world.Also(next).Match==SceneMatch.Missing;
            long before=inbox.Version;
            if(await world.Act(step,at,token)){
                notes.Add(FastEvent.Pressed,calls??(at.Label is {Length:>0}?at.Label:Label(step)));
                return (FastWhy.None,before,already,at);
            }
            if(++refusals>=MaxRefusals)return No(FastWhy.Refused);
            at=default;
            await Next(inbox.Version,LookMs);
        }
        return No(step.Maybe?FastWhy.Skipped:FastWhy.NotFound);
    }

    // The control itself says whether it worked.
    async Task<FastWhy> ReadBack(KnownStep step,FastSeen at){
        long start=Active;
        while(true){
            if(!await Ready())return FastWhy.WindowChanged;
            long seen=inbox.Version;
            var (on,text)=await world.State(step,at,token);
            if(step.Do==KnownDo.Set?on==step.On:text==step.Text)return FastWhy.None;
            if(Active-start>=Math.Min(step.Wait,NoChangeMs))return FastWhy.NotConfirmed;
            await Next(seen,StillMs);
        }
    }

    // An entry in a menu usually goes away with its menu. Its state was read before the press, so the press was right,
    // but then nothing shows the new state, and the result is not called checked.
    async Task<(FastWhy Why,bool Seen)> ReadMenu(KnownStep step,FastSeen at){
        long start=Active;
        while(true){
            long seen=inbox.Version,spent=Active-start;
            bool ready=await Ready();
            if(ready){
                bool? on=(await world.State(step,at,token)).On;
                if(on==step.On)return (FastWhy.None,true);
                if(on==null && spent>=StillMs)return (FastWhy.None,false);
            }
            if(spent>=Math.Min(step.Wait,NoChangeMs))return (ready?FastWhy.NotConfirmed:FastWhy.WindowChanged,false);
            await Next(seen,StillMs);
        }
    }

    // After the input. It only looks, and never presses again.
    async Task<FastWhy> Settle(KnownStep step,Proof proof,long before,bool waiting,FastTarget? coming=null){
        long start=Active,gone=-1;
        while(true){
            if(!await Ready()){
                if(proof.Then?.Title is not {Length:>0} opens)return FastWhy.WindowChanged;
                // Some windows get their title a moment after they are there.
                for(long left=inbox.Now+NoChangeMs;!world.Opened(opens);await Task.Delay(TimeSpan.FromMilliseconds(StillMs),clock,token))
                    if(inbox.Now>=left)return FastWhy.WindowChanged;
                return FastWhy.None;
            }
            long spent=Active-start,seen=inbox.Version;
            if(!proof.Any){
                if(coming!=null && (seen!=before || spent>=LookMs && !world.Web) && await world.Find(coming,token) is {Match:SceneMatch.Unique} there){
                    ahead=(coming,there,inbox.Now);
                    return FastWhy.None;
                }
                if(seen!=before && (inbox.QuietMs>=StillMs || spent>=MotionMs))return FastWhy.None;
                if(seen==before && spent>=NoChangeMs)return FastWhy.NoChange;
                if(seen==before && spent>=LookMs && await world.Differs(token))return FastWhy.None;
                await Next(seen,seen!=before?StillMs:spent<LookMs?(int)(LookMs-spent):(int)Math.Min(LookMs,Math.Max(1,NoChangeMs-(Active-start))));
                continue;
            }
            bool? holds=await Holds(proof);
            if(proof.Then?.Gone is {Length:>0}){
                // Reading can miss words for a moment, so two looks must agree.
                if(holds!=true)gone=-1;
                else if(gone<0)gone=inbox.Now;
                else if(inbox.Now-gone>=SteadyMs)return FastWhy.None;
            }else if(holds==true)return FastWhy.None;
            if(spent>=step.Wait)return waiting && step.Do==KnownDo.Wait?FastWhy.NotFound:FastWhy.NotConfirmed;
            if(await Ask(FastAsk.StillWaiting,Label(step))==FastAnswer.Strange)return FastWhy.Unexpected;
            await Next(seen,gone>=0?SteadyMs:LookMs);
        }
    }

    // At most one look per Gap, however fast the changes come.
    async Task Next(long seen,int ms){
        // Look once more when the window has just become still.
        long quiet=inbox.QuietMs;
        if(quiet<AskMs)ms=Math.Min(ms,(int)(AskMs-quiet));
        await inbox.Wait(seen,Math.Max(1,ms),token);
        if(inbox.Version!=seen)await Task.Delay(TimeSpan.FromMilliseconds(Gap),clock,token);
    }

    // Null is no answer: none was due, it came late, it failed, or the screen changed meanwhile.
    async Task<FastAnswer?> Ask(FastAsk kind,string label){
        long seen=inbox.Version;
        if(model==null || asks>=MaxAsks)return null;
        if(kind==FastAsk.StillWaiting && (asked==seen || inbox.QuietMs<AskMs))return null;
        asks++;asked=seen;
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);
        try{
            var work=model.Look(new(kind,label,world.Area,seen),end.Token);
            // Observed even when nobody waits for it any more.
            _=work.ContinueWith(t=>_=t.Exception,CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
            var answer=await work.WaitAsync(TimeSpan.FromMilliseconds(ModelMs),clock,end.Token);
            return inbox.Version==seen && Enum.IsDefined(answer)?answer:null;
        }catch(Exception) when(!token.IsCancellationRequested){asks=MaxAsks;return null;}
        finally{end.Cancel();}
    }
}

internal interface IFastPlanner{
    // Null when no step is left that the fast helper could do.
    Task<FastPlan?> Next(string request,FastNote[] notes,CancellationToken token);
}
// The slower planner decides what to do. The loop does it and reports back.
internal static class FastTask{
    internal const int MaxPlans=4;
    internal static async Task<FastResult> Run(string request,IFastPlanner planner,FastLoop loop,FastNotes notes,CancellationToken token){
        try{
            int done=0;
            bool confirmed=true;
            var unsure=new HashSet<string>();
            var last=FastWhy.BadPlan;
            for(int i=0;i<MaxPlans;i++){
                token.ThrowIfCancellationRequested();
                var plan=await planner.Next(request,notes.Read(),token).WaitAsync(token);
                token.ThrowIfCancellationRequested();
                if(plan==null)return new(last,done,unsure.Count>0,false);
                // A press with an unknown result is never sent again from here.
                if(plan.Steps.Any(s=>unsure.Contains(FastScope.Words(s.Label))))return new(FastWhy.Repeat,done,true,false);
                notes.Add(FastEvent.Planned);
                var result=await loop.Run(request,plan,notes,token);
                done+=result.Done;
                if(result.Finished){
                    confirmed&=result.Confirmed;
                    if(FastAsked.Finished(request,notes.Pressed()))return new(FastWhy.None,done,unsure.Count>0,confirmed && unsure.Count==0);
                    continue;
                }
                if(result.Sent)unsure.Add(FastScope.Words(plan.Steps[result.Done].Label));
                last=result.Why;
                // Every other way was tried already.
                if(loop.Tried.Length>0)return result with{Done=done,Sent=unsure.Count>0};
                // These are for the person or today's own path, not for another try.
                if(result.Why is FastWhy.NotAsked or FastWhy.Approval or FastWhy.WindowChanged)return result with{Done=done,Sent=unsure.Count>0};
            }
            return new(FastWhy.TooManyPlans,done,unsure.Count>0,false);
        }finally{notes.Clear();}
    }
}
