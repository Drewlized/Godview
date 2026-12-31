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
        ?"Okay.":$"I couldn’t start “{words}”. Nothing was changed.";

    partial void ResumeDelayed(CancellationTokenSource owner,ref Action? resume)
    {
        if(deferred.Take(owner) is not {} words)return;
        resume=()=>{
            // The yes came before anything in pendingTurns, so that waits. A pause in listening doesn't take a yes back.
            if(session!=null || modal || Options.IsVisible || QuestionOpen || parts!=null || possibleStop!=null || !loaded){
                TellWaiting($"I didn’t do “{words}”, because something else was going on.");
                return;
            }
            RunWaiting(words,new(null,null));
        };
    }
}
