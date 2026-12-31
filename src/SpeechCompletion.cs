using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
// "Hey, so, can you please open the calculator for me?" is carried out as "open Calculator". What was said is still
// what the person sees: above the answer, in the task history and while the request waits. Only showing, never acting.
internal sealed class AsSaid{
    readonly Dictionary<(int Turn,string Short),(string Words,bool Part)> kept=new();
    readonly HashSet<string> forms=new();
    string? said;
    /// <summary>A request that will run in a shorter form than it was said.</summary>
    /// <param name="part">Not the only request in the sentence. While it waits, it is called by its own name.</param>
    internal void Keep(int turn,string shorter,string words,bool part=false){
        if(shorter==words)return;
        if(kept.Count>32)kept.Clear(); // Requests that were dropped before they ran.
        kept[(turn,shorter)]=(words,part);
    }
    internal string Waiting(int turn,string request)=>kept.TryGetValue((turn,request),out var own) && !own.Part?own.Words:request;
    /// <summary>A request begins. From now on its forms are shown as it was said.</summary>
    internal void Begin(int turn,string? request){
        forms.Clear();said=null;
        if(request!=null && kept.Remove((turn,request),out var own)){said=own.Words;forms.Add(request);}
    }
    /// <summary>The same request, written once more for the rules.</summary>
    internal string Form(string request){if(said!=null)forms.Add(request);return request;}
    /// <summary>A title or anything else that isn't this request stays as it is.</summary>
    internal string Show(string text)=>said!=null && forms.Contains(text)?said:text;
    internal string? Said=>said;
}

public partial class Popup{
    readonly AsSaid asSaid=new();
    // Already accepted follow-ups may depend on the interrupted action.
    // Invalidate in-flight decoders too, without stopping the microphone.
    bool EndForTakeover(CancellationTokenSource owner){
        if(session!=owner)return false;
        ResetTurns();
        EndTurn();
        return true;
    }

    // Dispatcher-owned. Keep the task alive until a spoken pause is resolved.
    // Ending the turn cancels its pause gate and would otherwise run the queue.
    async Task FinishWithSpeech(CancellationTokenSource owner){
        if(session!=owner)return;
        // The words were spoken before the task ended. On a busy PC they can take a while to read.
        long budget=12000;
        long deadline=Now+budget;
        try{
            while(session==owner){
                owner.Token.ThrowIfCancellationRequested();
                // The final callback is stamped with this owner. Ending the
                // task now would discard it and could start queued input.
                // ExpireStopHold already bounds the wait for either prefix.
                if(possibleStop is {} hold && holdOwner==owner){
                    await hold.Task.WaitAsync(owner.Token);
                    continue;
                }
                var tail=speakerTail;
                if(mode==2 && !tail.IsCompletedSuccessfully){
                    long remaining=deadline-Now;
                    if(remaining<=0)throw new TimeoutException();
                    await tail.WaitAsync(TimeSpan.FromMilliseconds(remaining),owner.Token);
                    continue;
                }
                if(pausedTask is {} pause){
                    await pause.Task.WaitAsync(owner.Token);
                    if(session!=owner)return;
                    if(pausedTask==pause)pausedTask=null;
                    // Waiting for the user is outside the decoder budget.
                    deadline=Now+budget;
                    continue;
                }
                // EndTurn cancels the owner of every initial UIA read. Drain the
                // bounded observations, then recheck for speech or a new pause.
                Task? reading=null;
                foreach(var queued in pendingTurns){
                    if(queued.point?.QueuedControl is {IsCompleted:false} work){
                        reading=work;
                        break;
                    }
                }
                if(reading==null)break;
                await reading.WaitAsync(owner.Token);
            }
        }catch(Exception ex){
            if(session!=owner)return;
            ClearQueuedSpeech();
            Flow(phrase,"voice completion "+ex.GetType().Name);
            // A cancelled decoder is different from the user stopping this turn.
            bool stopped=owner.IsCancellationRequested;
            EndTurn();
            string done="";PartsCutOff(ref done);
            if(!stopped && done.Length==0)
                NotHeard(ex is TimeoutException?HearReason.ComputerBusy:HearReason.CheckFailed);
            if(done.Length>0)Caption(done.TrimStart());
            return;
        }
        if(session!=owner)return;
        // Only successful completion can release a confirmed delayed request.
        Action? resume=null;
        ResumeDelayed(owner,ref resume);
        EndTurn();
        resume?.Invoke();
        ContinueSpeech();
    }
    partial void ResumeDelayed(CancellationTokenSource owner,ref Action? resume);
    readonly Queue<(string words,Desktop.Pointing? point,long at,int id)> pendingTurns=new();
    const int TypedLifetimeMs=10*60*1000;
    void ClearQueuedSpeech(){
        priorSpeech="";replacementExpected=false;
        // The last accepted follow-up may now be retried with fresh audio.
        if(pendingTurns.Count==0)return;
        pendingTurns.Clear();
        lastLive="";
        issuedAt=0;
    }
    bool ExpireQueuedSpeech(long now){
        // A task often takes longer than 15 seconds, and the request still counts then. Only words about
        // what was on the screen, or a lasting change, are too old by that time. A typed request waits longer.
        var first=pendingTurns.FirstOrDefault(x=>now-x.at>(x.id<0?TypedLifetimeMs:
            x.point!=null && Desktop.RequiresQueuePoint(x.words) || AboutNow(x.words)?15000:QueueLife));
        if(first.words==null)return false;
        // Later steps may depend on the expired one. Keep the sequence together.
        ClearQueuedSpeech();
        NotHeard(HearReason.QueueExpired,first.words);
        return true;
    }
    const int QueueLife=120000,MostQueued=8;
    static bool AboutNow(string words)=>Regex.IsMatch(words,
        @"\b(?:this|that|these|those|it|them|here|there|close|delete|remove|erase|discard|uninstall|empty|exit|quit|send|submit|post|enter|type|paste|replace|click|press|undo|redo|save|buy|pay|order|reply|rename|move|restart|shut|(?:log|sign) out)\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // The last spoken request. A correction may name only the part that changes.
    string priorSpeech="";
    long priorAt;
    bool replacementExpected,micMuted;
    partial void DropWindowsQuestion();
    partial void StartNextPart(ref bool started);
    partial void MoreOfList(ref string words);
    partial void PartsCutOff(ref string message);
    partial void SettleEarly(string? finished);
    partial void ThinkLive(string words,float[] samples,CancellationToken token);
    partial void ThoughtEnded(string words);
    partial void StopsThinking(string words);
    partial void DropThinking();
    /// <summary>True when the last two minutes say what these words are about. See Conversation.</summary>
    partial void Remembered(string words,ref bool known);
    partial void FixesPress(string words,ref bool fixes);
    static bool NewScreen(string words,string prior){const string screen=@"(?i)\b(?:screen|monitor|display)\b|\bon (?:youtube|google)\W*$";return Regex.IsMatch(words,screen) && !Regex.IsMatch(prior,screen);}
    partial void DropLateWindowsAnswer(long spokenAt);
    partial void AnswerWindowsTurn(string words,ref string prior);
    partial void AsksAboutRoutine(ref bool asks);
    partial void StopsRoutine(string words,ref bool stopped);
    partial void RoutineTakenBack();
    // Stop everything pending, but remember what a bare target would replace.
    void TakeBackSpeech(){
        string prior=priorSpeech;interruptedTask=null;
        RoutineTakenBack();
        CutReply();
        ResetTurns();
        EndTurn();
        priorSpeech=prior;priorAt=Now;replacementExpected=prior.Length>0;
    }
    partial void CorrectsRunning(string words,ref bool corrects);
    bool liveModeRuns;long liveHeldAt=long.MinValue/2;
    void SubmitSpeech(string words,Desktop.Pointing? point,int id){
        ThoughtEnded(words);
        string transcript=words;
        MoreOfList(ref words);
        if(session!=null && Steering.EndsTask(words)){Cancel(this,new());return;}
        bool stopped=false;StopsRoutine(words,ref stopped);if(stopped)return;
        // While live mode runs, the microphone also hears the PC's own voices. Only stopping gets through.
        if(liveModeRuns && id>=0){if(StopWords(words) || EndsLiveMode(words))Cancel(this,new());else Flow(id,"not used while live mode runs");return;}
        // Typed requests have negative ids. They also wait behind a step review,
        // and never answer it.
        bool active=session!=null && (mode==2 || id<0 && mode==4);
        // A pause before the target is short. A finished request stays correctable a little longer.
        string prior=Now-priorAt<=(SpokenRepair.Dangling(priorSpeech)?8000:12000) || active && !SpokenRepair.Dangling(priorSpeech)?priorSpeech:"";
        // "No" to an open Windows question is its answer, not a correction of the request.
        if(!active)AnswerWindowsTurn(words,ref prior);
        // The answer to an open question is compared with the question, so it stays as it was said.
        bool answering=false;Answering(ref answering);
        // An open question about a routine hears the words as they were said. Only hesitations are taken out.
        bool asks=false;if(!active)AsksAboutRoutine(ref asks);
        string once=answering || asks?words:PlainSpeech.Restart(words,PlainName);
        var turn=asks?SpokenRepair.Resolve(words):SpokenRepair.Resolve(once,prior,active,replacementExpected);
        if(asks && turn.Kind!=SpokenRepair.Kind.Rewritten)turn=new(SpokenRepair.Kind.Same,words);
        // "Open the second tab. Open the second tab." is one request. Restart has joined it already, so Resolve finds nothing left
        // to repair and the joined words would be lost. "Next, next" is meant twice, and Resolve never joined that.
        if(turn.Kind==SpokenRepair.Kind.Same && once!=words && SpokenRepair.Resolve(words,prior,active,replacementExpected).Kind==SpokenRepair.Kind.Rewritten)turn=turn with{Kind=SpokenRepair.Kind.Rewritten};
        replacementExpected=false;
        // "Don't send it, save it as a draft": what is under way ends first, and the second half is done instead.
        bool corrects=false;if(active && id>=0 && turn.Kind is SpokenRepair.Kind.Rewritten or SpokenRepair.Kind.Same)CorrectsRunning(words,ref corrects);
        if(corrects)turn=turn with{Kind=SpokenRepair.Kind.Replace};
        // "No, the second monitor" is clear when it is known what was just opened.
        // After "open Notepad" it is about the window. "Open the second monitor" is never meant.
        // Asked only when it matters, because it looks at the open windows.
        bool known=false;if(!active && turn.Kind is SpokenRepair.Kind.Unclear or SpokenRepair.Kind.Replace)Remembered(words,ref known);
        // "No, not that" and "I meant the other one" after a press: the words are kept, because they say what was wrong.
        bool fixes=false;if(!active && !answering && !asks)FixesPress(words,ref fixes);
        if(fixes)turn=new(SpokenRepair.Kind.Same,words);
        if(known && !active && (turn.Kind==SpokenRepair.Kind.Unclear || turn.Kind==SpokenRepair.Kind.Replace && NewScreen(words,prior)))turn=new(SpokenRepair.Kind.Same,words);
        switch(turn.Kind){
            // A retraction without a replacement must never become a new request.
            case SpokenRepair.Kind.Withdrawn:
            case SpokenRepair.Kind.Unclear:
                TakeBackSpeech();
                SettleEarly(null);
                Flow(id,turn.Kind==SpokenRepair.Kind.Withdrawn?"correction without replacement":"correction unclear");
                if(Live)State(1,"Listening");
                Caption(turn.Kind==SpokenRepair.Kind.Withdrawn?"Request cleared. What should I do next?":
                    "I wasn’t sure what to change, so I stopped.");
                return;
            case SpokenRepair.Kind.Unfinished:
                DropWindowsQuestion();
                priorSpeech=turn.Text;priorAt=Now;
                Flow(id,"waiting for the rest of the request");
                Caption(turn.Text+"… go on");
                return;
            case SpokenRepair.Kind.Replace:
                ResetTurns();
                EndTurn();
                break;
        }
        if(turn.Kind!=SpokenRepair.Kind.Same){
            words=turn.Text;
            Flow(id,turn.Kind==SpokenRepair.Kind.Replace?"earlier request replaced":"self-repair applied");
        }
        // What was said around the request goes. A second and third request wait for the first.
        string[] next=[];
        if(!answering && PlainSpeech.Read(words,PlainName) is {Length:>0} plain && !OnVideoPage(plain) && !HasParts(plain,words)){words=plain[0];next=plain[1..];Flow(id,"request found in the sentence");}
        asSaid.Keep(id,words,transcript,part:next.Length>0);foreach(var later in next)asSaid.Keep(id,later,transcript,part:true);
        priorSpeech=next.Length>0?next[^1]:words;priorAt=Now;
        SettleEarly(words);
        // A slow look at the screen steps aside for a simple request. It is answered afterwards.
        bool first=false;if(active && session!=null && pendingTurns.Count==0 && next.Length==0)GoesFirst(words,ref first);
        if(active && session!=null && !first){
            QueueSpeech(words,point,id);
            foreach(var later in next)QueueSpeech(later,null,id);
            return;
        }
        issuedAt=Now;lastLive=transcript;
        Run(words,fromMic:id>=0,point:point,turn:id);
        foreach(var later in next)if(session!=null)QueueSpeech(later,null,id);else Run(later,fromMic:id>=0,point:null,turn:id);
    }
    partial void GoesFirst(string words,ref bool first);
    // On a YouTube page, "play X" can name a video that is in view.
    partial void KnownVideoPage(ref bool yes);
    bool OnVideoPage(string[] plain){bool yes=false;if(plain.Length==1 && plain[0].StartsWith("play ",StringComparison.Ordinal))KnownVideoPage(ref yes);return yes;}
    // The rule for several things in one sentence also waits for each window and reports what was done.
    partial void KnownParts(string words,bool one,ref bool yes);
    bool HasParts(string[] plain,string words){bool yes=false;KnownParts(words,plain.Length==1,ref yes);return yes;}
    partial void Answering(ref bool answering);
    static partial void KnownName(string said,ref string? name);
    static string? PlainName(string said){string? name=null;KnownName(said,ref name);return name;}
    void QueueSpeech(string words,Desktop.Pointing? point,int id){
        long now=Now;
        // What was just said is new. Only a step that builds on the skipped ones goes with them.
        string prior=priorSpeech;
        if(ExpireQueuedSpeech(now) && AboutNow(words)){
            Flow(id,"follow-up declined after queue expiry");
            return;
        }
        priorSpeech=prior; // It counts, so "wait, 30" can still correct it.
        if(pendingTurns.Count>=MostQueued){
            priorSpeech="";replacementExpected=false;
            Flow(id,"follow-up declined at capacity");
            NotHeard(HearReason.QueueFull,words);
            return;
        }
        if(point!=null && Desktop.NeedsControlIdentity(words))
            point=point with{QueuedControl=point.ObserveControl(session!.Token)};
        pendingTurns.Enqueue((words,point,now,id));
        issuedAt=now;lastLive=words;
        Flow(id,"follow-up queued depth="+pendingTurns.Count);
        Caption("Next · "+asSaid.Waiting(id,words));
    }
    void ContinueSpeech(){
        if(StrongHold && session==null){AbortUnresolved(possibleStop!,"task ended");return;}
        // The next part of the last sentence comes before anything that was said later.
        bool part=false;StartNextPart(ref part);
        if(part)return;
        // Accepted requests still run after the microphone was switched off.
        bool mayRun=Live || micMuted || pendingTurns.TryPeek(out var first) && first.id<0;
        if(!mayRun || standby || session!=null || ExpireQueuedSpeech(Now) || !pendingTurns.TryDequeue(out var next))return;
        if(next.point?.QueuedControl is {} control && (!control.IsCompletedSuccessfully || control.Result==null)){
            ClearQueuedSpeech();
            lastLive="";issuedAt=0;
            Flow(next.id,"queued control could not be identified");
            Caption("I couldn’t tell which button you pointed at, so I skipped “"+next.words+"”.");
            return;
        }
        // Do not let Run acquire a new pointer for an old spoken reference.
        if(Desktop.RequiresQueuePoint(next.words) && next.point?.Matches(Desktop.PointNow())!=true){
            ClearQueuedSpeech();
            lastLive="";
            issuedAt=0;
            Flow(next.id,"queued pointer unavailable or changed");
            NotHeard(HearReason.PointerMoved,next.words);
            return;
        }
        DropLateWindowsAnswer(next.at);
        Run(next.words,fromMic:next.id>=0,point:next.point,turn:next.id);
    }
}
