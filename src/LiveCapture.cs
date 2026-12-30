using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Owned by the dispatcher. A timeout ends the wait, not the native capture.
internal sealed class LiveCapture{
    Task? worker;
    bool awaiting;
    long generation;
    internal bool Busy=>awaiting || worker is { IsCompleted:false };
    internal void Invalidate()=>generation++;
    internal long Generation=>generation;

    internal async Task<T?> Read<T>(Func<T> capture,TimeSpan timeout,CancellationToken token) where T:class{
        token.ThrowIfCancellationRequested();
        if(Busy)return null;
        long started=generation;
        awaiting=true;
        try{
            var operation=Task.Run(capture,token);
            // Keep no reference to a completed screenshot after the wait expires.
            worker=operation.ContinueWith(done=>{_ = done.Exception;},
                CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            var frame=await operation.WaitAsync(timeout,token);
            token.ThrowIfCancellationRequested();
            return started==generation?frame:null;
        }finally{awaiting=false;}
    }
}
