using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// Owned by the dispatcher. A timeout ends the wait, not the native capture.
internal sealed class LiveCapture(TaskScheduler? scheduler=null){
    // One dispatcher loop for panel and foreground sampling. Slow ticks skip time
    // instead of creating a queue of catch-up captures.
    internal static int DelayMs(int fps,long tickMs){
        int interval=1000/Math.Clamp(fps,5,10);
        return tickMs>=0 && tickMs<interval ? interval-(int)tickMs : interval;
    }

    internal sealed class WindowStats{
        long? start;
        int attempts,busy,published;
        long maxAge;
        internal void Reset(){start=null;attempts=busy=published=0;maxAge=0;}
        internal void Published(long age){published++;maxAge=Math.Max(maxAge,age);}
        internal string? Tick(long now,bool occupied){
            start??=now;
            long elapsed=now-start.Value;
            string? report=null;
            if(elapsed>=5000){
                report=$"window sample_ms={elapsed} attempts={attempts} busy={busy} frames={published} max_age_ms={maxAge}";
                Reset();start=now;
            }
            attempts++;
            if(occupied)busy++;
            return report;
        }
    }

    CancellationTokenSource? pending;
    Task? worker;
    bool awaiting;
    long generation;
    IntPtr observedTarget;
    // Observe every dispatcher tick, including those skipped while native capture is busy.
    // A return to the same HWND cannot undo an intervening target change.
    internal bool ObserveTarget(IntPtr target){
        if(target==observedTarget)return false;
        observedTarget=target;
        Invalidate();
        return true;
    }
    internal bool Busy=>awaiting || worker is { IsCompleted:false };
    internal void Invalidate(){
        generation++;
        pending?.Cancel();
        preview?.Cancel();
    }
    internal long Generation=>generation;

    // UI Automation can block inside a provider. Keep its slot until the native
    // call returns, but let the newest request replace any waiting refresh.
    internal const int LabelLifetimeMs=900;
    readonly SemaphoreSlim labelSlot=new(1,1);
    CancellationTokenSource? preview;
    internal async Task<string> ReadLabels(Func<CancellationToken,string> read,CancellationToken session){
        preview?.Cancel();
        using var owner=CancellationTokenSource.CreateLinkedTokenSource(session);
        preview=owner;
        owner.CancelAfter(LabelLifetimeMs);
        var token=owner.Token;
        try{
            var labels=await ReadOnce().WaitAsync(token);
            return token.IsCancellationRequested?"":labels;
        }catch(OperationCanceledException)when(token.IsCancellationRequested){return "";}
        finally{if(ReferenceEquals(preview,owner))preview=null;}

        async Task<string> ReadOnce(){
            await labelSlot.WaitAsync(token).ConfigureAwait(false);
            try{return await Task.Run(()=>read(token),token).ConfigureAwait(false);}
            catch{return "";}
            finally{labelSlot.Release();}
        }
    }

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
            var frame=await operation.WaitAsync(timeout,admission.Token);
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
