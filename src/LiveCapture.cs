using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Owned by the dispatcher. A timeout ends the wait, not the native capture.
internal sealed class LiveCapture(TaskScheduler? scheduler=null){
    CancellationTokenSource? pending;
    Task? worker;
    bool awaiting;
    long generation;
    internal bool Busy=>awaiting || worker is { IsCompleted:false };
    internal void Invalidate(){
        generation++;
        pending?.Cancel();
    }
    internal long Generation=>generation;

    internal async Task<T?> Read<T>(Func<T> capture,TimeSpan timeout,CancellationToken token) where T:class{
        token.ThrowIfCancellationRequested();
        if(Busy)return null;
        long started=generation;
        using var admission=CancellationTokenSource.CreateLinkedTokenSource(token);
        pending=admission;
        awaiting=true;
        try{
            // Cancel queued work without pretending an in-flight native call stopped.
            var operation=Task.Factory.StartNew(capture,admission.Token,
                TaskCreationOptions.DenyChildAttach,scheduler??TaskScheduler.Default);
            // Keep no reference to a completed screenshot after the wait expires.
            worker=operation.ContinueWith(done=>{_ = done.Exception;},
                CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            var frame=await operation.WaitAsync(timeout,token);
            token.ThrowIfCancellationRequested();
            return started==generation?frame:null;
        }catch(OperationCanceledException)when(started!=generation && !token.IsCancellationRequested){
            return null;
        }finally{
            pending=null;
            admission.Cancel();
            awaiting=false;
        }
    }
}

public static partial class Desktop{
    internal sealed record Snapshot(IntPtr Window,uint Process,string Title,Rectangle Area,long At,string Image){
        internal bool CanPublish(IntPtr target,uint pid,string title,Rectangle bounds,bool minimized,long now)=>
            !minimized && pid!=0 && Window==target && Process==pid && Title==title &&
            Area==bounds && now-At is >=0 and <2000;
    }
}
