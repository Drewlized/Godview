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
    internal static string So(IReadOnlyList<string> pressed)=>pressed.Count==0?"":" Before that I clicked "+List(pressed)+".";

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

    internal static string Skill(FastResult r,int steps,FastNote[] notes,string tried=""){
        string at=notes.LastOrDefault(n=>n.What==FastEvent.HandedBack).Label??"";
        string name=at.Length>0?"“"+at+"”":"the next step";
        if(r.Finished){
            if(r.Confirmed)return "Done.";
            var open=notes.Where(n=>n.What==FastEvent.Changed && n.Label.Length>0).Select(n=>n.Label).Distinct().ToArray();
            return open.Length==0?"I did every step, but I couldn’t check the result.":"I did every step, but I couldn’t check the result of "+List(open)+".";
        }
        string why=r.Sent?r.Why==FastWhy.WindowChanged?$"I used {name}, but then another window came in front. I stopped there.":$"I used {name}, but didn’t see the result I expected. I stopped there.":r.Why switch{
            FastWhy.NotFound when tried.Length>0=>tried,
            FastWhy.NotFound=>$"I couldn’t find {name} in this window.",
            FastWhy.Ambiguous=>$"I see more than one {name} and can’t tell which one is right.",
            FastWhy.Unexpected=>"A window opened that I didn’t expect. Please look at it first.",
            FastWhy.WindowChanged=>"Another window came in front, so I stopped.",
            FastWhy.Person when tried.Length>0=>tried,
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
    // Tried: what was done to find a control, for the end of the job if today’s way can't find it either.
    readonly record struct KnownAnswer(string? Answer,Desktop.Activity Idle,IntPtr Window,string Tried="",bool Looked=false);

    // Only a list of at least two presses. One press has its own quick way already.
    bool WordPlan(string goal,IntPtr h)=>Desktop.FastDesk.PressesOn && !check && h!=0 && Navigate.IsChecked==true && FastAsked.Possible(goal) &&
        !Desktop.AtPointer(goal) && !DraftEvidence.IsDraft(goal) && !Intent.IsDiscussion(goal) &&
        !System.Text.RegularExpressions.Regex.IsMatch(goal,@"(?i)\b(?:double|triple|right|middle|left)[- ]?click|\b(?:drag|drop)\b");
    // One reading of the window serves the whole way from the words to the plan. It only says which names are
    // there. Before every press the loop looks for itself.
    const int GlimpseMs=2000;
    sealed record Glimpse(string Goal,IntPtr Window,long At,FastScreen Screen);
    // Kept only until the list is done, or is found to be none, and never longer than that: it holds words from the screen.
    Glimpse? glimpse;
    FastNames? names;
    // The question whether a longer text is a name or a headline, in NameAsk.cs. Without it such a request goes the ordinary way.
    partial void NameAsker(ref Func<string,string,string,CancellationToken,Task<string>>? ask);
    FastPlanner WordPlanner(Desktop.FastDesk desk,string goal,IntPtr h){
        bool first=true;
        Func<string,string,string,CancellationToken,Task<string>>? ask=null;NameAsker(ref ask);
        if(ask!=null){if(names?.For(goal)!=true)names=new(goal,ask,TimeProvider.System);ask=names.Ask;}
        return new(async token=>{
            // A second plan is made because the window was not as expected, so that one needs a new reading.
            if(first && glimpse is {} had && had.Goal==FastScope.Words(goal) && had.Window==h && Environment.TickCount64-had.At<GlimpseMs){first=false;return desk.From(had.Screen);}
            first=false;glimpse=null;
            long at=Environment.TickCount64;
            if(await desk.Screen(token) is not {} screen)return null;
            var mine=glimpse=new(FastScope.Words(goal),h,at,screen);
            _=Task.Delay(GlimpseMs,CancellationToken.None).ContinueWith(_=>Interlocked.CompareExchange(ref glimpse,null,mine),TaskScheduler.Default);
            return screen;
        },ask,Desktop.LastingEffect,TimeProvider.System,desk.Ways!=null);
    }
    // One press is enough when its button has to be looked for.
    static bool Several(FastPlanner planner,FastPlan? plan)=>plan is {Steps.Count:>1} || plan!=null && planner.Hidden;

    // Before the ordinary way asks its model. It only looks, and asks one short question when a name on the screen is longer than what was said.
    async Task<bool> KnownPresses(string goal,IntPtr h,CancellationToken token){
        if(!WordPlan(goal,h))return false;
        var idle=await Desktop.ReadyForRequest(token);
        if(idle.Window!=h || DeskFor(h,idle,null) is not {} desk)return false;
        var planner=WordPlanner(desk,goal,h);
        bool list=false;
        try{return list=Several(planner,await Task.Run(()=>planner.Next(goal,[],token),token));}
        finally{if(!list)glimpse=null;}
    }

    // The part of a job whose controls are known from the person's own words. It asks nothing: a step
    // that needs a question, or a control that can't be found, goes on in the ordinary way.
    async Task<KnownAnswer> KnownPart(string goal,IntPtr h,Desktop.Activity idle,List<string> steps,List<string> pressed,LongTask job,CancellationToken token,int traceId){
        if(!WordPlan(goal,h) || idle.Window!=h)return new(null,idle,h);
        // Without the reasons for today's questions, so an objection sends the step back.
        // A menu that is only opened to look in is never named in the request. The search is its reason.
        Desktop.FastDesk? desk=null;
        FastMay Judge(SecondCheck.Step s){
            var found=SecondCheck.Examine(goal,s,pressed,recent,askedOverSound);
            return found.Look==SecondCheck.Look.Fine || desk?.Looking==true && found.Look!=SecondCheck.Look.Stop && found.Why is "untraced" or "inferred" or "repeat"?FastMay.Go:FastMay.Ask;
        }
        desk=DeskFor(h,idle,new(goal,traceId,steps,Judge,
            Saw:tree=>job.Saw(LongTask.Mark(tree,null)),
            Refuse:(act,value,desc)=>{
                string? no=job.Refuse(act,desc)??(job.MayRepeat(act,value,desc)?null:"I stopped before repeating the last action.");
                if(no==null)workingTask?.Sending(desc);
                return no;
            },
            Did:(act,label,desc)=>{job.Did(act,desc);workingTask?.Finished(desc);if(act!="look")pressed.Add(label);}));
        if(desk==null)return new(null,idle,h);
        // One look decides whether this is such a request at all.
        var planner=WordPlanner(desk,goal,h);
        bool list=false;
        try{list=Several(planner,await Task.Run(()=>planner.Next(goal,[],token),token));}
        finally{if(!list)glimpse=null;}
        if(!list)return new(null,idle,h);
        Flow(traceId,"known presses");State(2,"Acting");
        int before=pressed.Count;
        FastResult result;
        var loop=new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System,desk.Ways);
        try{
            result=await Task.Run(()=>FastTask.Run(goal,WordPlanner(desk,goal,h),loop,new(),token),token);
        }catch(Desktop.FastStop limit){return new(limit.Message,desk.Idle,desk.Active);}
        finally{glimpse=null;}
        token.ThrowIfCancellationRequested();
        Flow(traceId,"known presses "+result.Why+" "+result.Done);
        if(result.Finished)HistoryComplete(traceId);
        var done=pressed.Skip(before).ToArray();
        if(loop.Solved>0)Flow(traceId,"another way "+loop.Solved);
        // Greyed out is the app's own no, so today's way can't do it either.
        if(!result.Finished && !result.Sent && loop.AppRefuses)return new(loop.Tried+KnownWords.So(done),desk.Idle,desk.Active);
        return done.Length==0 && !desk.Looked?new(null,idle,h,loop.Tried):new(done.Length==0?null:KnownWords.Presses(result,done),desk.Idle,desk.Active,loop.Tried,desk.Looked);
    }

    // Carries out steps that were written down beforehand, in a window that is open and in front.
    // The caller has found the skill in the person's request and filled in its words. That is the
    // reason for the steps. It allows none of them: every question of today is still asked.
    // Here is asked again right before every input, for steps that belong to one site or one document.
    internal async Task<KnownResult> RunKnown(string goal,IntPtr window,KnownStep[] steps,CancellationToken token,int traceId,Func<IntPtr,bool>? here=null,bool only=false){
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
            Asked:ms=>Interlocked.Add(ref asked,ms),AskAll:Navigate.IsChecked!=true,Clear:only,
            Ready:here==null?null:()=>{if(!here(window))throw new InvalidOperationException("This is not the page those steps are for.");}))!;
        Flow(traceId,"known steps "+steps.Length);State(2,"Acting");
        var notes=new FastNotes();
        try{
            var loop=new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System,only?null:desk.Ways); // Only: what shows now, without opening a menu to look for it.
            var r=await Task.Run(()=>loop.Carry(steps,true,notes,token),token);
            if(loop.Solved>0)Flow(traceId,"another way "+loop.Solved);
            token.ThrowIfCancellationRequested();
            Flow(traceId,"known steps "+r.Why+" "+r.Done);
            if(r is {Finished:true,Confirmed:true})HistoryComplete(traceId);
            return new(r.Why,r.Done,r.Sent,r.Confirmed,notes.Read(),KnownWords.Skill(r,steps.Length,notes.Read(),loop.Tried));
        }catch(Desktop.FastStop limit){
            var sofar=notes.Read();
            return new(FastWhy.Approval,sofar.Count(n=>n.What is FastEvent.Confirmed or FastEvent.Changed or FastEvent.Skipped),false,false,sofar,limit.Message);
        }
    }

    sealed record DeskJob(string Goal,int TraceId,List<string> Steps,Func<SecondCheck.Step,FastMay> Judge,Action<string>? Saw=null,Func<string,string,string,string?>? Refuse=null,
        Action<string,string,string>? Did=null,Action<long>? Asked=null,bool AskAll=false,Action? Ready=null,bool Clear=false);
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
        Judge:job?.Judge,AskAll:job?.AskAll==true,Clear:job?.Clear==true));
    sealed class Aside(Action end):IDisposable{public void Dispose()=>end();}
}
