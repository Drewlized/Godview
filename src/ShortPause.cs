using System;
using System.Diagnostics;
using System.Threading;

namespace DrewOrbit;

// Replaces a fixed pause with a look at what the pause was for. Goes on once it is true
// twice in a row, and never waits longer than the old pause. It decides nothing: the
// checks that follow each pause are still made, also when the time ran out.
internal static class ShortPause
{
    internal static void Wait(Func<bool> ready,int limitMs,CancellationToken ct,int gapMs=20){
        var clock=Stopwatch.StartNew();
        bool before=false;
        while(true){
            long left=limitMs-clock.ElapsedMilliseconds;
            if(left<=0)return;
            if(ct.WaitHandle.WaitOne((int)Math.Min(gapMs,left)))ct.ThrowIfCancellationRequested();
            bool now;
            try{now=ready();}
            catch(Exception e) when(e is not OperationCanceledException){now=false;} // The page was busy.
            if(now && before)return;
            before=now;
        }
    }
}
