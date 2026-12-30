using System;

namespace DrewOrbit;

// One rule for every part that can fail by itself: after a few failures in a row the part
// rests, then it may try again. Each rest is longer, until the part has worked for a while.
internal sealed class PartHealth(TimeProvider clock,int allowed,params int[] waitSeconds)
{
    static readonly TimeSpan Apart=TimeSpan.FromMinutes(10),Healthy=TimeSpan.FromMinutes(10);
    readonly object gate=new();
    int failures,rests;
    DateTimeOffset failedAt,until,since;
    bool working;
    internal bool Resting{get{lock(gate)return clock.GetUtcNow()<until;}}
    internal DateTimeOffset Until{get{lock(gate)return until;}}

    /// <summary>True when a rest begins. That is the moment to restart the part and to say so, once.</summary>
    internal bool Failed(){
        lock(gate){
            var now=clock.GetUtcNow();
            if(now<until)return false; // Work that began before the rest.
            if(working && now-since>=Healthy)rests=0;
            // Failures hours apart are separate events.
            if(now-(until>failedAt?until:failedAt)>Apart)failures=0;
            working=false;failedAt=now;
            if(++failures<allowed)return false;
            until=now.AddSeconds(waitSeconds[Math.Min(rests,waitSeconds.Length-1)]);
            rests++;failures=allowed-1; // After a rest the first failure is enough.
            return true;
        }
    }
    internal void Worked(){
        lock(gate){
            var now=clock.GetUtcNow();
            if(now<until)return;
            if(!working){working=true;since=now;}
            failures=0;
        }
    }
}
