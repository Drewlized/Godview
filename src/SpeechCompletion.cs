using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
public partial class Popup{
    // Dispatcher-owned. Keep the task alive until a spoken pause is resolved.
    // Ending the turn cancels its pause gate and would otherwise run the queue.
    async Task FinishWithSpeech(CancellationTokenSource owner){
        if(session!=owner)return;
        long budget=voice.Language=="en"?3000:8000;
        long deadline=Now+budget;
        try{
            while(session==owner){
                owner.Token.ThrowIfCancellationRequested();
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
                break;
            }
        }catch(Exception ex){
            if(session!=owner)return;
            pendingTurns.Clear();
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
    void ContinueSpeech(){
        if(StrongHold && session==null){AbortUnresolved(possibleStop!,"task ended");return;}
        if(!Live || standby || session!=null || !pendingTurns.TryDequeue(out var next))return;
        if(Now-next.at>15000){pendingTurns.Clear();Caption("That request expired. Please repeat.");return;}
        Run(next.words,fromMic:true,point:next.point,turn:next.id);
    }
}
