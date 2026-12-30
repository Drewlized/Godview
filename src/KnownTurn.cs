using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Why: None when every step was done. Done: how many were. Sent: input went out and its result is
// unknown, so look before anything is pressed again. Checked: every step showed its result.
// Notes: what happened at each step. Text: the same for the person, in words.
internal sealed record KnownResult(FastWhy Why,int Done,bool Sent,bool Checked,FastNote[] Notes,string Text){
    internal bool Finished=>Why==FastWhy.None;
}

// What the person hears about known steps. It never claims more than was seen.
internal static class KnownWords{
    static string List(IReadOnlyList<string> names)=>names.Count<2?"“"+string.Concat(names)+"”":string.Join(", ",names.Take(names.Count-1).Select(n=>"“"+n+"”"))+" and “"+names[^1]+"”";
    static string So(IReadOnlyList<string> pressed)=>pressed.Count==0?"":" Before that I clicked "+List(pressed)+".";

    // A list of presses from the person's own words. Null when today's way may go on from here.
    internal static string? Presses(FastResult r,IReadOnlyList<string> pressed){
        if(r.Finished)return "Clicked "+List(pressed)+".";
        if(r.Sent && pressed.Count>0){
            var before=pressed.Take(pressed.Count-1).ToArray();
            return "I clicked “"+pressed[^1]+"”, but "+(r.Why==FastWhy.WindowChanged?"then another window came in front":"I couldn’t see that it did anything")+". I stopped there."+So(before);
        }
        if(pressed.Count>0 && r.Why==FastWhy.WindowChanged)return "Another window came in front, so I stopped."+So(pressed);
        return null;
    }

    internal static string Skill(FastResult r,int steps,FastNote[] notes){
        string at=notes.LastOrDefault(n=>n.What==FastEvent.HandedBack).Label??"";
        string name=at.Length>0?"“"+at+"”":"the next step";
        if(r.Finished){
            if(r.Confirmed)return "Done.";
            var open=notes.Where(n=>n.What==FastEvent.Changed && n.Label.Length>0).Select(n=>n.Label).Distinct().ToArray();
            return open.Length==0?"I did every step, but I couldn’t check the result.":"I did every step, but I couldn’t check the result of "+List(open)+".";
        }
        string why=r.Sent?r.Why==FastWhy.WindowChanged?$"I used {name}, but then another window came in front. I stopped there.":$"I used {name}, but didn’t see the result I expected. I stopped there.":r.Why switch{
            FastWhy.NotFound=>$"I couldn’t find {name} in this window.",
            FastWhy.Ambiguous=>$"I see more than one {name} and can’t tell which one is right.",
            FastWhy.Unexpected=>"A window opened that I didn’t expect. Please look at it first.",
            FastWhy.WindowChanged=>"Another window came in front, so I stopped.",
            FastWhy.Person=>at.Length>0?$"{name} is yours to do. I left it alone.":"I waited for you to do your part, and didn’t see it happen.",
            FastWhy.Approval=>$"{name} needs your okay, and I couldn’t ask for it.",
            FastWhy.Refused=>$"I couldn’t use {name} safely, so I left it alone.",
            _=>$"I stopped at {name}."
        };
        return why+(r.Done==0?r.Sent?"":" Nothing was changed.":$" {r.Done} of {steps} steps are done.");
    }
}

public partial class Popup{
    // Without an answer the ordinary way goes on, in this window and from this measurement.
    readonly record struct KnownAnswer(string? Answer,Desktop.Activity Idle,IntPtr Window);

    // Only a list of at least two presses. One press has its own quick way already.
    bool WordPlan(string goal,IntPtr h)=>Desktop.FastDesk.PressesOn && !check && h!=0 && Navigate.IsChecked==true && FastAsked.Possible(goal) &&
        !Desktop.AtPointer(goal) && !DraftEvidence.IsDraft(goal) && !Intent.IsDiscussion(goal) && !(LongerJobs.On && MouseWords.Read(Actions.CommandText(goal))!=null);
    static FastPlanner WordPlanner(Desktop.FastDesk desk)=>new(desk.Screen,null,Desktop.LastingEffect,TimeProvider.System);
    static bool Several(FastPlan? plan)=>plan is {Steps.Count:>1};

    // Before any model is asked. It only looks.
    async Task<bool> KnownPresses(string goal,IntPtr h,CancellationToken token){
        if(!WordPlan(goal,h))return false;
        var idle=await Desktop.ReadyForRequest(token);
        if(idle.Window!=h || DeskFor(h,idle,null) is not {} desk)return false;
        return Several(await Task.Run(()=>WordPlanner(desk).Next(goal,[],token),token));
    }

    // The part of a job whose controls are known from the person's own words. It asks nothing: a step
    // that needs a question, or a control that can't be found, goes on in the ordinary way.
    async Task<KnownAnswer> KnownPart(string goal,IntPtr h,Desktop.Activity idle,List<string> steps,List<string> pressed,LongTask job,CancellationToken token,int traceId){
        if(!WordPlan(goal,h) || idle.Window!=h)return new(null,idle,h);
        // Without the reasons for today's questions, so an objection sends the step back.
        FastMay Judge(SecondCheck.Step s)=>SecondCheck.Examine(goal,s,pressed,recent,askedOverSound).Look==SecondCheck.Look.Fine?FastMay.Go:FastMay.Ask;
        var desk=DeskFor(h,idle,new(goal,traceId,steps,Judge,
            Saw:tree=>job.Saw(LongTask.Mark(tree,null)),
            Refuse:(act,value,desc)=>job.Refuse(act,desc)??(job.MayRepeat(act,value,desc)?null:"I stopped before repeating the last action."),
            Did:(act,label,desc)=>{job.Did(act,desc);pressed.Add(label);}));
        if(desk==null)return new(null,idle,h);
        // One look decides whether this is such a request at all.
        if(!Several(await Task.Run(()=>WordPlanner(desk).Next(goal,[],token),token)))return new(null,idle,h);
        Flow(traceId,"known presses");State(2,"Acting");
        int before=pressed.Count;
        FastResult result;
        try{
            result=await Task.Run(()=>FastTask.Run(goal,WordPlanner(desk),new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System),new(),token),token);
        }catch(Desktop.FastStop limit){return new(limit.Message,desk.Idle,desk.Active);}
        token.ThrowIfCancellationRequested();
        Flow(traceId,"known presses "+result.Why+" "+result.Done);
        if(result.Finished)HistoryComplete(traceId);
        var done=pressed.Skip(before).ToArray();
        return done.Length==0?new(null,idle,h):new(KnownWords.Presses(result,done),desk.Idle,desk.Active);
    }

    // Carries out steps that were written down beforehand, in a window that is open and in front.
    // The caller has found the skill in the person's request and filled in its words. That is the
    // reason for the steps. It allows none of them: every question of today is still asked.
    // Here is asked again right before every input, for steps that belong to one site or one document.
    internal async Task<KnownResult> RunKnown(string goal,IntPtr window,KnownStep[] steps,CancellationToken token,int traceId,Func<IntPtr,bool>? here=null){
        KnownResult Not(FastWhy why,string text)=>new(why,0,false,false,[],text);
        if(!Desktop.FastDesk.SkillsOn || check)return Not(FastWhy.BadPlan,"Skills are switched off.");
        if(steps.Length>0 && KnownSteps.Problems(steps,true) is {Count:>0} wrong)return Not(FastWhy.BadPlan,"That skill has a mistake in it, so I didn’t start. "+wrong[0]);
        token.ThrowIfCancellationRequested();
        var idle=await Desktop.ReadyForRequest(token);
        if(window==0 || idle.Window!=window)return Not(FastWhy.WindowChanged,"Another window is in front, so I didn’t start.");
        if(steps.Length==0)return new(FastWhy.None,0,false,false,[],"");
        FastMay Judge(SecondCheck.Step s){
            var found=SecondCheck.Examine(goal,s,null,recent,askedOverSound);
            if(found.Look==SecondCheck.Look.Fine)return FastMay.Go;
            if(found.Look==SecondCheck.Look.Stop)return FastMay.Person;
            // The request never names the buttons in between. The skill is the reason for those.
            return found.Why is "untraced" or "inferred" or "repeat"?FastMay.Go:FastMay.Ask;
        }
        var taken=new List<string>();
        long started=Environment.TickCount64,asked=0;
        var desk=DeskFor(window,idle,new(goal,traceId,taken,Judge,
            Refuse:(_,_,_)=>Environment.TickCount64-started-Volatile.Read(ref asked)>=LongTask.LongestMs?"This job took ten minutes, so I paused it. Tell me what is left and I’ll go on from here.":null,
            Asked:ms=>Interlocked.Add(ref asked,ms),AskAll:Navigate.IsChecked!=true,
            Ready:here==null?null:()=>{if(!here(window))throw new InvalidOperationException("This is not the page those steps are for.");}))!;
        Flow(traceId,"known steps "+steps.Length);State(2,"Acting");
        var notes=new FastNotes();
        try{
            var r=await Task.Run(()=>new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System).Carry(steps,true,notes,token),token);
            token.ThrowIfCancellationRequested();
            Flow(traceId,"known steps "+r.Why+" "+r.Done);
            if(r is {Finished:true,Confirmed:true})HistoryComplete(traceId);
            return new(r.Why,r.Done,r.Sent,r.Confirmed,notes.Read(),KnownWords.Skill(r,steps.Length,notes.Read()));
        }catch(Desktop.FastStop limit){
            var sofar=notes.Read();
            return new(FastWhy.Approval,sofar.Count(n=>n.What is FastEvent.Confirmed or FastEvent.Changed or FastEvent.Skipped),false,false,sofar,limit.Message);
        }
    }

    sealed record DeskJob(string Goal,int TraceId,List<string> Steps,Func<SecondCheck.Step,FastMay> Judge,Action<string>? Saw=null,Func<string,string,string,string?>? Refuse=null,
        Action<string,string,string>? Did=null,Action<long>? Asked=null,bool AskAll=false,Action? Ready=null);
    // The window as the fast loop sees it. The loop runs away from this window's own thread, because
    // reading controls waits for the other app. Everything shown here goes through the dispatcher.
    Desktop.FastDesk? DeskFor(IntPtr h,Desktop.Activity idle,DeskJob? job)=>Desktop.FastDesk.For(h,idle,new(
        ct=>Dispatcher.InvokeAsync(()=>TaskCheckpoint(ct)).Task.Unwrap(),
        ()=>{RequireReadyToDispatch();job?.Ready?.Invoke();},
        async ct=>{
            var view=await Dispatcher.InvokeAsync(()=>ClearView.Begin(this,h,ct)).Task.Unwrap().ConfigureAwait(false);
            return new Aside(()=>Dispatcher.InvokeAsync(view.Dispose));
        },
        Consent:job==null?null:async (question,button,ct)=>{
            long since=Environment.TickCount64;
            await Dispatcher.InvokeAsync(()=>Agree(job.Goal,question,button,ct)).Task.Unwrap().ConfigureAwait(false);
            job.Asked?.Invoke(Environment.TickCount64-since);
        },
        Tell:job==null?null:what=>Dispatcher.InvokeAsync(()=>{Thread(job.Goal,what);if(Live)Caption(what);}),
        Saw:job?.Saw,Refuse:job?.Refuse,
        Did:job==null?null:(act,label,desc)=>{
            job.Steps.Add(desc);job.Did?.Invoke(act,label,desc);
            Dispatcher.InvokeAsync(()=>{HistoryStep(job.TraceId,desc);Thread(job.Goal,desc);});
        },
        Judge:job?.Judge,AskAll:job?.AskAll==true));
    sealed class Aside(Action end):IDisposable{public void Dispose()=>end();}
}
