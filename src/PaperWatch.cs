using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>How long the camera stays on, and that it goes off again. T is a picture. The tests have their own.</summary>
internal static class PaperWatch
{
    internal const string TooLong="The camera took too long, so I turned it off. Try again.",
        Unsure="The camera stopped answering, so I can’t tell whether it is off. Look at its light. Closing Godview ends it for sure.";
    /// <summary>
    /// Looks up to eight times, until two looks in a row read about the same and enough. The person needs a moment to hold it
    /// still. Every picture is dropped right after it was read. At the limit, or when the person stops it, the camera goes off
    /// at once, also while a look at it hangs.
    /// </summary>
    internal static async Task<string[]> Read<T>(Func<CancellationToken,Task<(Func<CancellationToken,Task<T>> Look,Func<ValueTask> Off)>> open,
        Func<T,CancellationToken,Task<string[]>> read,TimeSpan limit,CancellationToken token) where T:IDisposable
    {
        string[] best=[],before=[];
        using var own=CancellationTokenSource.CreateLinkedTokenSource(token);own.CancelAfter(limit);
        var stop=own.Token;
        var opening=Task.Run(()=>open(stop));
        (Func<CancellationToken,Task<T>> Look,Func<ValueTask> Off) eye;
        try{eye=await opening.WaitAsync(stop);}
        catch(OperationCanceledException){
            // It may still come on. Then it goes off again right away.
            _=opening.ContinueWith(async t=>{try{if(t.Status==TaskStatus.RanToCompletion)await t.Result.Off();else _=t.Exception;}catch(Exception){}},TaskScheduler.Default);
            token.ThrowIfCancellationRequested();throw new InvalidOperationException(Unsure); // Nobody knows yet whether it comes on.
        }
        var gate=new object();Task? off=null;
        // Asked for more than once, done once.
        Task Off(){lock(gate)return off??=Task.Run(async()=>await eye.Off());}
        bool late=false;
        using(stop.Register(()=>_=Off())){
            try{for(int i=0;i<8;i++){
                await Task.Delay(i==0?900:350,stop);
                string[] now;
                var looking=eye.Look(stop);
                T picture;
                try{picture=await looking.WaitAsync(stop);}
                catch(OperationCanceledException){_=looking.ContinueWith(t=>{if(t.Status==TaskStatus.RanToCompletion)t.Result.Dispose();else _=t.Exception;},TaskScheduler.Default);throw;}
                using(picture)now=await read(picture,stop).WaitAsync(stop);
                if(Size(now)>Size(best))best=now;
                // Steady: nearly as much as before, and no more to come.
                if(Size(now)>=12 && Size(before)>0 && Math.Abs(Size(now)-Size(before))<=Math.Max(4,Size(now)/12))break;
                before=now;
            }}catch(OperationCanceledException) when(!token.IsCancellationRequested){late=true;}
            finally{
                try{await Off().WaitAsync(TimeSpan.FromSeconds(2));}
                catch(TimeoutException){throw new InvalidOperationException(Unsure);}
            }
        }
        return late && Size(best)<3?throw new InvalidOperationException(TooLong):best;
        static int Size(string[] lines)=>lines.Sum(l=>l.Count(char.IsLetterOrDigit));
    }
}
