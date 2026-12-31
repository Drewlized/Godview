using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal enum FastSignal{Screen,Content,Opened,Closed,Foreground}
// Area is empty when Windows does not say where the change was.
internal readonly record struct FastChange(FastSignal Kind,Rectangle Area);

// Collects change signals for one step. Any number of them costs a few
// counters, so a busy window can't fill a queue. Signals only say that it is
// time to look again. They never say what is on the screen.
internal sealed class FastInbox(Rectangle within,TimeProvider clock){
    readonly object gate=new();
    readonly long began=clock.GetTimestamp();
    TaskCompletionSource bell=new(TaskCreationOptions.RunContinuationsAsynchronously);
    long version,opened,changedAt=-1;

    internal TimeProvider Clock=>clock;
    internal long Now=>(long)clock.GetElapsedTime(began).TotalMilliseconds;
    internal long Version{get{lock(gate)return version;}}
    internal long Opened{get{lock(gate)return opened;}}
    // Time since the last change, or since watching began.
    internal long QuietMs{get{lock(gate)return Now-Math.Max(changedAt,0);}}

    // From any thread.
    internal void Add(FastChange change){
        if(!change.Area.IsEmpty && !change.Area.IntersectsWith(within))return;
        lock(gate){
            version++;changedAt=Now;
            if(change.Kind==FastSignal.Opened)opened++;
            bell.TrySetResult();
        }
    }
    // Returns at the next change, or after the given time without one.
    internal async Task Wait(long seen,int ms,CancellationToken token){
        token.ThrowIfCancellationRequested();
        Task ring;
        lock(gate){
            if(version!=seen)return;
            if(bell.Task.IsCompleted)bell=new(TaskCreationOptions.RunContinuationsAsynchronously);
            ring=bell.Task;
        }
        using var end=CancellationTokenSource.CreateLinkedTokenSource(token);
        await Task.WhenAny(ring,Task.Delay(TimeSpan.FromMilliseconds(ms),clock,end.Token));
        end.Cancel();
        token.ThrowIfCancellationRequested();
    }
}

// The pause after a step. Never shorter than usual, because a button lights up
// before the page behind it changes. Longer while the window keeps changing.
internal static class FastSettle{
    internal const int StillMs=120,LongestMs=1200;
    internal static async Task Wait(FastInbox inbox,int usual,CancellationToken token){
        long start=inbox.Now;
        for(long wait=usual;wait>0;){
            await Task.Delay(TimeSpan.FromMilliseconds(wait),inbox.Clock,token);
            long left=LongestMs-(inbox.Now-start);
            wait=inbox.Version==0?0:Math.Min(StillMs-inbox.QuietMs,left);
        }
    }
}
