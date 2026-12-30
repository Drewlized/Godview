using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// UIA and OCR providers can outlive cancellation. Only the actual worker releases admission.
internal sealed class BoundedTextReader
{
    int busy;
    internal Task<string?> TryRead(Func<CancellationToken,string> read,TimeSpan budget,CancellationToken token)=>
        TryReadAsync(ct=>Task.FromResult(read(ct)),budget,token);

    internal async Task<string?> TryReadAsync(Func<CancellationToken,Task<string>> read,TimeSpan budget,CancellationToken token){
        token.ThrowIfCancellationRequested();
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(budget);
        var stop=deadline.Token;
        if(Interlocked.CompareExchange(ref busy,1,0)!=0)return null;
        var work=Task.Run(async ()=>{
            try{
                stop.ThrowIfCancellationRequested();
                return await read(stop).ConfigureAwait(false);
            }finally{Volatile.Write(ref busy,0);}
        });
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
