using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
public static partial class Desktop{
    internal sealed record ControlIdentity(string RuntimeId,int Process,int Role,string Name,
        string AutomationId,double Left,double Top,double Width,double Height,string Destination);

    internal sealed partial record Pointing{
        internal Task<ControlIdentity?>? QueuedControl {get;init;}

        // UI Automation rechecks the original hotspot. Even slight drift can put
        // the current pointer on the next control while that original hit still matches.
        bool WithinQueuedControl(System.Drawing.Point current){
            if(QueuedControl==null)return true;
            if(!QueuedControl.IsCompletedSuccessfully || QueuedControl.Result is not {} c)return false;
            double right=c.Left+c.Width,bottom=c.Top+c.Height;
            bool Inside(System.Drawing.Point p)=>p.X>=c.Left && p.X<right && p.Y>=c.Top && p.Y<bottom;
            return double.IsFinite(right) && double.IsFinite(bottom) && Inside(Cursor) && Inside(current);
        }

        // A timed-out UIA call may still be running. It retains its slot until exit.
        static readonly SemaphoreSlim readers=new(2,2);
        internal async Task<ControlIdentity?> ObserveControl(CancellationToken token){
            if(!readers.Wait(0))return null;
            long start=Environment.TickCount64;
            const int budget=500;
            var work=Task.Run(()=>{
                try{
                    if(token.IsCancellationRequested || Environment.TickCount64-start>=budget)return null;
                    var identity=ReadControl(this);
                    return Environment.TickCount64-start<budget?identity:null;
                }catch(Exception){return null;}
                finally{readers.Release();}
            });
            try{return await work.WaitAsync(TimeSpan.FromMilliseconds(budget),token).ConfigureAwait(false);}
            catch(TimeoutException){return null;}
            catch(OperationCanceledException)when(token.IsCancellationRequested){return null;}
        }

        internal bool AcceptsControl(ControlIdentity? observed)=>
            QueuedControl==null || (observed!=null && QueuedControl.IsCompletedSuccessfully && QueuedControl.Result==observed);

        internal async Task<bool> VerifyQueuedControl(CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(QueuedControl==null)return true;
            var original=await QueuedControl.WaitAsync(token).ConfigureAwait(false);
            if(original==null)return false;
            var current=await ObserveControl(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return AcceptsControl(current);
        }
    }
}
