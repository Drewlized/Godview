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
