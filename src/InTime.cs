using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// A question to another program, with an end. Windows can't take such a question back, so one that was given up keeps a
/// thread until the program answers. A program that hangs would collect one more with every request. So each window can have
/// two of them open at most. Until one comes back, no further question is asked there and the caller hears "no answer" at once.
/// </summary>
internal static class InTime
{
    internal const int Most=2;
    static readonly Dictionary<nint,int> late=[];
    /// <summary>Questions that were given up and are still open, over all windows.</summary>
    internal static int Open{get{lock(late){int all=0;foreach(int n in late.Values)all+=n;return all;}}}
    /// <summary>False when no answer came in time. A fault of the work itself comes as an AggregateException, as from Task.Wait.</summary>
    internal static bool Ask<T>(nint window,int ms,Func<T> work,out T answer,CancellationToken ct=default)
    {
        answer=default!;
        lock(late)if(late.GetValueOrDefault(window)>=Most)return false;
        var look=Task.Run(work);
        try{if(!look.Wait(ms,ct))return false;answer=look.Result;return true;}
        finally{if(!look.IsCompleted)Leave(window,look);}
    }
    static void Leave(nint window,Task look)
    {
        lock(late)late[window]=late.GetValueOrDefault(window)+1;
        // Runs at once when the answer came just now.
        look.ContinueWith(t=>{
            _=t.Exception;
            lock(late)if(--late[window]<=0)late.Remove(window);
        },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
    }
}
