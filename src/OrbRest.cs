using System;
using System.Threading;

namespace DrewOrbit;

// The orb moves while Godview listens, works or speaks. Otherwise it coasts to
// a stop and keeps its last picture, so an idle bar costs no drawing at all.
internal sealed class OrbRest{
    const float Near=.003f,Stopped=.01f;
    // The shortest time between two pictures, in seconds. On battery that is about 15 a second.
    internal static double Gap(bool reduced,bool software,bool saving)=>saving?.06:reduced?.041:software?.033:.005;
    // Eased, so that starting and stopping never show as a jump.
    internal float Drive {get;private set;}=1;
    internal static bool Moving(int mode,bool held,bool showcase,bool parked)=>
        held || showcase || !parked && mode is 1 or 2 or 3;
    // Call once for each picture. True means that nothing more would change.
    internal bool Advance(float dt,bool moving,ReadOnlySpan<float> gaps){
        float goal=moving?1:0;
        Drive=goal+(Drive-goal)*MathF.Exp(-(moving?7f:2.2f)*dt);
        if(moving || Drive>=Stopped)return false;
        foreach(float gap in gaps)if(!(MathF.Abs(gap)<Near))return false;
        Drive=0;
        return true;
    }
}

// Joins and leaves the per-frame callback. Windows Presentation Foundation keeps
// composing at the display rate for as long as anything is subscribed to it.
// Wake may come from any thread. Every other member belongs to the window thread.
internal sealed class RenderGate(Action<Action> post,Action join,Action leave){
    int changed,posted;
    volatile bool running;
    bool shown,failed,paused;
    internal bool Running=>running;
    internal void Show(bool on){
        shown=on;
        if(on)Start();else Stop();
    }
    internal void Fail(){failed=true;Stop();}
    // The last picture stays. Afterwards the next one is always drawn.
    internal void Pause(bool on){
        if(paused==on)return;
        paused=on;
        if(on)Stop();else{Interlocked.Exchange(ref changed,1);Start();}
    }
    internal void Wake(){
        // A full fence, paired with the one in Rest. A change is either seen by
        // the picture being drawn or starts the next one. It is never lost.
        Interlocked.Exchange(ref changed,1);
        if(running || Interlocked.Exchange(ref posted,1)!=0)return;
        post(()=>{Interlocked.Exchange(ref posted,0);Start();});
    }
    // Before reading the values to draw.
    internal void Begin()=>Interlocked.Exchange(ref changed,0);
    internal void Rest(){
        Stop();
        Interlocked.MemoryBarrier();
        if(Volatile.Read(ref changed)!=0)Start();
    }
    void Start(){
        if(running || !shown || failed || paused)return;
        running=true;join();
    }
    void Stop(){
        if(!running)return;
        running=false;leave();
    }
}
