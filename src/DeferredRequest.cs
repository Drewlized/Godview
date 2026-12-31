using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace DrewOrbit;

// Dispatcher only. Stop, takeover and failed speech completion never take a request.
// The cancelled owner can be collected without keeping its words on the popup.
internal sealed class DeferredRequest
{
    readonly ConditionalWeakTable<CancellationTokenSource,string> pending=new();

    internal bool Offer(CancellationTokenSource? owner,string words)=>
        owner!=null && !owner.IsCancellationRequested && pending.TryAdd(owner,words);

    internal string? Take(CancellationTokenSource owner)
    {
        if(!pending.TryGetValue(owner,out var words))return null;
        pending.Remove(owner);
        return owner.IsCancellationRequested?null:words;
    }
}

public partial class Popup
{
    readonly DeferredRequest deferred=new();
    string AfterThisTurn(string words,CancellationToken token)=>session is {} owner && owner.Token==token && deferred.Offer(owner,words)
        ?"I’ll try that when this turn ends.":"I couldn’t queue that request.";

    partial void ResumeDelayed(CancellationTokenSource owner,ref Action? resume)
    {
        if(deferred.Take(owner) is not {} words)return;
        resume=()=>{
            if(session!=null || standby || modal || Options.IsVisible || QuestionOpen ||
               pendingTurns.Count!=0 || parts!=null || possibleStop!=null || !loaded){
                TellWaiting("I skipped the delayed request because Godview wasn’t free.");
                return;
            }
            RunWaiting(words,new(null,null));
        };
    }
}
