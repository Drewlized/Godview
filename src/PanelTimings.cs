using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

// Access under the display frame lock. Keep only recent capture durations.
internal sealed class PanelTimings{
    readonly Queue<long> durations=new();
    const int Capacity=60;
    internal long Busy {get;private set;}
    internal long Expired {get;private set;}
    internal long Failures {get;private set;}
    internal void Record(long elapsed){
        if(durations.Count==Capacity)durations.Dequeue();
        durations.Enqueue(Math.Max(0,elapsed));
    }
    internal void SkipBusy()=>Busy++;
    internal void SkipExpired()=>Expired++;
    internal void Fail()=>Failures++;
    internal long? P95(){
        if(durations.Count==0)return null;
        var sorted=durations.OrderBy(x=>x).ToArray();
        return sorted[(int)Math.Ceiling(sorted.Length*0.95)-1];
    }
    internal void Reset(){durations.Clear();Busy=Expired=Failures=0;}
}
