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

// The loop's only way to reach the computer. The app supplies its own checks.
internal interface IFastWorld{
    Rectangle Area{get;}
    // Starts change signals. Disposing must stop them. Called only while a plan runs.
    IDisposable Listen(Action<FastChange> changed);
    // Throws InputTakeoverException when the person used the mouse or keyboard.
    // False when another window is in front.
    bool SameWindow();
    // Returns at once unless the task is paused, held for typing or for a possible "stop".
    Task Hold(CancellationToken token);
    // Every look reads the window. Stale means that it could not be read in time.
    Task<SceneFind> Find(string label,CancellationToken token);
    // The app's present rule for a press that needs no question. Null means that
    // its own way of finding controls does not find this one there.
    Task<bool?> Automatic(string label,Rectangle box,CancellationToken token);
    // Repeats every check immediately before input. False means that nothing was sent.
    Task<bool> Press(string label,Rectangle box,CancellationToken token);
}

// Watches one window while a plan from the slower planner runs, and presses each
// named control when it is there. It looks after a change, not on a fast timer.
internal sealed class FastLoop(IFastWorld world,IFastModel? model,Func<string,bool> lasting,TimeProvider clock){
    // Signals can be lost, so it also looks this often without one.
    internal const int LookMs=600,SteadyMs=120,StillMs=150,AskMs=400,NoChangeMs=1500,MotionMs=1200,ModelMs=1500,Gap=40;
    internal const int MaxAsks=3,MaxRefusals=2;
    FastInbox inbox=null!;
    CancellationToken token;
    int asks,running;
    long asked,held;
    // Waiting limits don't count the time a person held or paused the task.
    long Active=>inbox.Now-held;

    internal async Task<FastResult> Run(string request,FastPlan plan,FastNotes notes,CancellationToken ct){
        if(Interlocked.Exchange(ref running,1)!=0)throw new InvalidOperationException("One plan at a time.");
        try{
            ct.ThrowIfCancellationRequested();
            var why=FastScope.Judge(request,plan,lasting,notes.Pressed());
            if(why!=FastWhy.None){notes.Add(FastEvent.HandedBack,"",why);return new(why,0,false,false);}
            token=ct;asks=0;asked=-1;held=0;
            inbox=new(world.Area,clock);
            using var ears=world.Listen(inbox.Add);
            bool confirmed=true;
            for(int i=0;i<plan.Steps.Count;i++){
                var step=plan.Steps[i];
                (why,long before,bool already)=await Reach(step);
                if(why==FastWhy.None){
                    notes.Add(FastEvent.Pressed,step.Label);
                    why=await Settle(already?step with{Expect="",Gone=false}:step,before);
                    if(why==FastWhy.None){
                        bool shown=step.Expect.Length>0 && !already;
                        confirmed&=shown;
                        notes.Add(shown?FastEvent.Confirmed:FastEvent.Changed,step.Label);
                        continue;
                    }
                    notes.Add(FastEvent.HandedBack,step.Label,why);
                    return new(why,i,true,false);
                }
                notes.Add(FastEvent.HandedBack,step.Label,why);
                return new(why,i,false,false);
            }
            return new(FastWhy.None,plan.Steps.Count,false,confirmed);
        }finally{Volatile.Write(ref running,0);}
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

    // Presses the step's control once. Only the index decides where it is.
    // Already: what the step should bring about was there before the press, or was not
    // certainly absent. Seeing it afterwards then proves nothing.
    async Task<(FastWhy Why,long Before,bool Already)> Reach(FastStep step){
        long start=Active,since=0,opened=inbox.Opened;
        int refusals=0;
        Rectangle box=default;
        while(Active-start<step.WaitMs){
            if(!await Ready())return (FastWhy.WindowChanged,0,false);
            long seen=inbox.Version;
            var found=await world.Find(step.Label,token);
            if(found.Match!=SceneMatch.Unique){
                box=default;
                if(found.Match==SceneMatch.Ambiguous && inbox.QuietMs>=AskMs)return (FastWhy.Ambiguous,0,false);
                if(await Ask(FastAsk.StillWaiting,step.Label)==FastAnswer.Strange)return (FastWhy.Unexpected,0,false);
                await Next(seen,LookMs);
                continue;
            }
            // Something still sliding into place is not ready.
            if(found.Box!=box){box=found.Box;since=inbox.Now;}
            if(inbox.Now-since<SteadyMs){await Task.Delay(TimeSpan.FromMilliseconds(SteadyMs-(inbox.Now-since)),clock,token);continue;}
            // A window that no step opened may be asking for something.
            long now=inbox.Opened;
            if(now!=opened){
                var answer=await Ask(FastAsk.NewWindow,step.Label);
                if(answer is null && inbox.Version!=seen){await Next(inbox.Version,Gap);continue;}
                if(answer==FastAnswer.Wait){await Next(seen,LookMs);continue;}
                if(answer!=FastAnswer.Ordinary)return (FastWhy.Unexpected,0,false);
                opened=now;
            }
            if(await world.Automatic(step.Label,box,token) is not {} automatic){
                if(++refusals>=MaxRefusals)return (FastWhy.Refused,0,false);
                box=default;
                await Next(seen,LookMs);
                continue;
            }
            if(!automatic)return (FastWhy.Approval,0,false);
            bool already=step.Expect.Length>0 && (await world.Find(step.Expect,token)).Match is var shown &&
                (step.Gone?shown is not (SceneMatch.Unique or SceneMatch.Ambiguous):shown!=SceneMatch.Missing);
            // The answers, or a pause, took time. All of this has to hold now.
            if(!await Ready())return (FastWhy.WindowChanged,0,false);
            if(inbox.Opened!=opened || await world.Find(step.Label,token) is not {Match:SceneMatch.Unique} again || again.Box!=box){
                box=default;
                await Next(seen,Gap);
                continue;
            }
            token.ThrowIfCancellationRequested();
            long before=inbox.Version;
            if(await world.Press(step.Label,box,token))return (FastWhy.None,before,already);
            if(++refusals>=MaxRefusals)return (FastWhy.Refused,0,false);
            box=default;
            await Next(inbox.Version,LookMs);
        }
        return (FastWhy.NotFound,0,false);
    }

    // After the press. It only looks, and never presses again.
    async Task<FastWhy> Settle(FastStep step,long before){
        long start=Active,gone=-1;
        while(true){
            if(!await Ready())return FastWhy.WindowChanged;
            long spent=Active-start,seen=inbox.Version;
            if(step.Expect.Length==0){
                if(seen!=before && (inbox.QuietMs>=StillMs || spent>=MotionMs))return FastWhy.None;
                if(seen==before && spent>=NoChangeMs)return FastWhy.NoChange;
                await Next(seen,seen==before?(int)(NoChangeMs-spent):StillMs);
                continue;
            }
            var match=(await world.Find(step.Expect,token)).Match;
            if(!step.Gone && match is (SceneMatch.Unique or SceneMatch.Ambiguous))return FastWhy.None;
            if(step.Gone){
                // Reading can miss words for a moment, so two looks must agree.
                if(match!=SceneMatch.Missing)gone=-1;
                else if(gone<0)gone=inbox.Now;
                else if(inbox.Now-gone>=SteadyMs)return FastWhy.None;
            }
            if(spent>=step.WaitMs)return FastWhy.NotConfirmed;
            if(await Ask(FastAsk.StillWaiting,step.Expect)==FastAnswer.Strange)return FastWhy.Unexpected;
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
                // These are for the person or today's own path, not for another try.
                if(result.Why is FastWhy.NotAsked or FastWhy.Approval or FastWhy.WindowChanged)return result with{Done=done,Sent=unsure.Count>0};
            }
            return new(FastWhy.TooManyPlans,done,unsure.Count>0,false);
        }finally{notes.Clear();}
    }
}
