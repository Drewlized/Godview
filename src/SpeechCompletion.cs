using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
public partial class Popup{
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
        long budget=voice.Language=="en"?3000:8000;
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
            EndTurn();
            if(ex is not OperationCanceledException)
                Caption(ex is TimeoutException?"Voice check timed out. Please repeat.":"Voice check failed. Please repeat.");
            return;
        }
        if(session!=owner)return;
        EndTurn();
        ContinueSpeech();
    }
    readonly Queue<(string words,Desktop.Pointing? point,long at,int id)> pendingTurns=new();
    void ClearQueuedSpeech(){
        // The last accepted follow-up may now be retried with fresh audio.
        if(pendingTurns.Count==0)return;
        pendingTurns.Clear();
        lastLive="";
        issuedAt=0;
    }
    bool ExpireQueuedSpeech(long now){
        if(!pendingTurns.TryPeek(out var first) || now-first.at<=15000)return false;
        // Later steps may depend on the expired one. Keep the sequence together.
        ClearQueuedSpeech();
        Caption("Queued requests expired. Please repeat the sequence.");
        return true;
    }
    void SubmitSpeech(string words,Desktop.Pointing? point,int id){
        string transcript=words;
        var correction=Regex.Match(words,@"^(?:actually|no[, ]+i meant|correction|scratch that|instead)\b",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(correction.Success){
            ResetTurns();
            EndTurn();
            words=Regex.Replace(words[correction.Length..],@"^[\s,:]+","");
            // A retraction without a replacement must never become a new request.
            if(Regex.IsMatch(words,@"^[\s,:.!?;…—–-]*$")){
                Flow(id,"correction without replacement");
                if(Live)State(1,"Listening");
                Caption("Request cleared. What should I do next?");
                return;
            }
            // Strip sentence delimiters only when followed by whitespace.
            words=Regex.Replace(words,@"^(?:[.!?;…—–]+\s+)+","");
        }
        if(session!=null && mode==2){
            QueueSpeech(words,point,id);
            return;
        }
        issuedAt=Now;lastLive=transcript;
        Run(words,fromMic:true,point:point,turn:id);
    }
    void QueueSpeech(string words,Desktop.Pointing? point,int id){
        long now=Now;
        if(ExpireQueuedSpeech(now)){
            Flow(id,"follow-up declined after queue expiry");
            return;
        }
        if(pendingTurns.Count>=3){
            Flow(id,"follow-up declined at capacity");
            Caption("Three tasks queued. I didn’t add that request. Please repeat it later.");
            return;
        }
        if(point!=null && Desktop.NeedsControlIdentity(words))
            point=point with{QueuedControl=point.ObserveControl(session!.Token)};
        pendingTurns.Enqueue((words,point,now,id));
        issuedAt=now;lastLive=words;
        Flow(id,"follow-up queued depth="+pendingTurns.Count);
        Caption("Next · "+words);
    }
    void ContinueSpeech(){
        if(StrongHold && session==null){AbortUnresolved(possibleStop!,"task ended");return;}
        if(!Live || standby || session!=null || ExpireQueuedSpeech(Now) || !pendingTurns.TryDequeue(out var next))return;
        if(next.point?.QueuedControl is {} control && (!control.IsCompletedSuccessfully || control.Result==null)){
            ClearQueuedSpeech();
            lastLive="";issuedAt=0;
            Flow(next.id,"queued control could not be identified");
            Caption("I couldn’t identify that control. Please point again.");
            return;
        }
        // Do not let Run acquire a new pointer for an old spoken reference.
        if(Desktop.RequiresQueuePoint(next.words) && next.point?.Matches(Desktop.PointNow())!=true){
            ClearQueuedSpeech();
            lastLive="";
            issuedAt=0;
            Flow(next.id,"queued pointer unavailable or changed");
            Caption("The pointer or window changed. Please point again and repeat the request.");
            return;
        }
        Run(next.words,fromMic:true,point:next.point,turn:next.id);
    }
}
