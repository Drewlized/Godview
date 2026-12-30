using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// A call into another app can ignore cancellation. The caller stops waiting at
// the deadline or on cancellation, and no second read starts until the first
// worker has really returned. Null means busy or out of time.
internal sealed class BoundedReader
{
    int busy;
    internal async Task<T?> TryRead<T>(Func<CancellationToken,T> read,TimeSpan budget,CancellationToken token) where T:class{
        token.ThrowIfCancellationRequested();
        if(Interlocked.CompareExchange(ref busy,1,0)!=0)return null;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        var stop=deadline.Token;
        deadline.CancelAfter(budget);
        var work=Task.Run(()=>{
            try{
                stop.ThrowIfCancellationRequested();
                return read(stop);
            }finally{Volatile.Write(ref busy,0);}
        });
        // Observe a failure that arrives after the caller has left.
        _=work.ContinueWith(t=>{_=t.Exception;},CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        try{
            var value=await work.WaitAsync(stop).ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            return value;
        }catch(OperationCanceledException)when(stop.IsCancellationRequested && !token.IsCancellationRequested){
            return null;
        }
    }
}
