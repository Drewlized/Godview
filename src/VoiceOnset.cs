using System;

namespace DrewOrbit;

// Holds the next action of a running task for a moment when a voice starts, before any
// word is known, so "stop" is not beaten by the action that comes just before it.
// The idea comes from MiniSkydive's soft pause (Apache-2.0). This is new code, and it adds
// limits: one short wait for each start of sound, and none at all in a noisy room.
// It only ever delays. What the words mean is decided where it always was.
internal sealed class VoiceOnset{
    const int Rate=16; // Samples in a millisecond.
    // A key press is shorter than StartMs. A pause between words is shorter than QuietMs.
    internal const int StartMs=96,QuietMs=400,HoldMs=1000,NoisyMs=20000,NoisyStarts=3;
    readonly object gate=new();
    readonly long[] starts=new long[NoisyStarts];
    int count,before;
    long until;
    bool armed=true;
    // Takes the two counters that the listener already keeps, in samples: sound in this phrase,
    // and quiet since the last sound. "Own" means Godview itself is speaking.
    internal void Hear(int voiced,int quiet,long now,bool acting,bool own){
        lock(gate){
            if(quiet>0 || voiced<before){
                before=quiet>0?voiced:0;
                if(quiet>=QuietMs*Rate)armed=true;
                if(quiet>0)return;
            }
            if(!acting || own){armed=false;return;}
            if(!armed || voiced-before<StartMs*Rate)return;
            armed=false;
            // A television or other people would slow every step. Words can still stop the task.
            if(count>=NoisyStarts && now-starts[count%NoisyStarts]<NoisyMs)return;
            starts[count%NoisyStarts]=now;
            count=count+1<2*NoisyStarts?count+1:NoisyStarts;
            until=now+HoldMs-StartMs;
        }
    }
    // Words arrived, so the usual rules know what to do.
    internal void Known(){lock(gate)until=0;}
    internal int Wait(long now){lock(gate)return (int)Math.Clamp(until-now,0,HoldMs);}
}
