using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace DrewOrbit;

// Only immutable descriptions leave the UI Automation apartment. A new observation
// replaces a waiting read, never speech, user input, or a pending operation.
internal sealed class LiveControlReader : IDisposable
{
    sealed record Work(Desktop.Snapshot Frame, CancellationToken Session, TaskCompletionSource<string> Result);
    readonly Channel<Work> pending=Channel.CreateBounded<Work>(
        new BoundedChannelOptions(1){
            SingleReader=true,SingleWriter=true,AllowSynchronousContinuations=false,
            FullMode=BoundedChannelFullMode.DropOldest
        },dropped=>dropped.Result.TrySetResult(""));

    readonly Func<IntPtr,CancellationToken,string> readLabels;
    internal LiveControlReader(Func<IntPtr,string>? read=null){
        readLabels=read==null?Desktop.VisibleLabels:(h,_)=>read(h);
        var worker=new Thread(Read){IsBackground=true,Name="Godview visible controls"};
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }

    internal async Task<string> Observe(Desktop.Snapshot frame,CancellationToken session){
        long age=Environment.TickCount64-frame.At;
        if(session.IsCancellationRequested || age is <0 or >=900)return "";
        using var expiry=CancellationTokenSource.CreateLinkedTokenSource(session);
        expiry.CancelAfter(TimeSpan.FromMilliseconds(900-age));
        session=expiry.Token;
        var done=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        // Native UIA can outlive this view. Release speech waiters immediately.
        using var retirement=session.Register(static state=>((TaskCompletionSource<string>)state!).TrySetResult(""),done);
        if(!pending.Writer.TryWrite(new(frame,session,done)))done.TrySetResult("");
        return await done.Task.ConfigureAwait(false);
    }

    void Read(){
        while(pending.Reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult()){
            if(!pending.Reader.TryRead(out var job))continue;
            bool Current()=>!job.Session.IsCancellationRequested && !job.Result.Task.IsCompleted &&
                Environment.TickCount64-job.Frame.At is >=0 and <900 && Desktop.Current(job.Frame);
            string labels="";
            try{
                if(Current()){
                    var value=readLabels(job.Frame.Window,job.Session);
                    if(Current())labels=value;
                }
            }catch(Exception){ /* An inaccessible provider leaves this observation unknown. */ }
            job.Result.TrySetResult(labels);
        }
    }

    // Never wait for a third-party UIA provider during WPF shutdown.
    public void Dispose()=>pending.Writer.TryComplete();
}
