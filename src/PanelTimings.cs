using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

// Access under the display frame lock. Keep only recent capture durations.
internal sealed class PanelTimings{
    readonly Queue<long> durations=new();
    const int Capacity=60;
    internal long Published {get;private set;}
    internal long Skipped=>Busy+Expired;
    internal long Busy {get;private set;}
    internal long Expired {get;private set;}
    internal long Failures {get;private set;}
    // Called under frameGate. A retired worker must not affect a new session.
    internal bool CanCopy(long ageMs,int version,int epoch,bool cancelled){
        if(cancelled || version!=epoch)return false;
        if(Desktop.FreshPanel(ageMs))return true;
        SkipExpired();
        return false;
    }
    internal bool TryPublish(long started,long completed,long previous){
        long elapsed=completed-started;
        if(started<=previous || !Desktop.FreshPanel(elapsed)){
            SkipExpired();
            return false;
        }
        Published++;
        if(durations.Count==Capacity)durations.Dequeue();
        durations.Enqueue(elapsed);
        return true;
    }
    internal void SkipBusy()=>Busy++;
    internal void SkipExpired()=>Expired++;
    internal void Fail()=>Failures++;
    internal long? P95(){
        if(durations.Count==0)return null;
        var sorted=durations.OrderBy(x=>x).ToArray();
        return sorted[(int)Math.Ceiling(sorted.Length*0.95)-1];
    }
    internal void Reset(){durations.Clear();Published=Busy=Expired=Failures=0;}
}
