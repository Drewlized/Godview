using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Admit work before capturing a display. A cancelled waiter owns no bitmap.
// The decoder keeps its slot until it actually exits, even after a UI timeout.
internal sealed class OcrSlots{
    readonly SemaphoreSlim lanes=new(2,2);

    internal async Task<T> Run<T>(Func<Task<T>> work,CancellationToken token){
        await lanes.WaitAsync(token).ConfigureAwait(false);
        try{
            token.ThrowIfCancellationRequested();
            var result=await work().ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return result;
        }finally{lanes.Release();}
    }
}
