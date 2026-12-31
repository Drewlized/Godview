using System;
using System.Threading;

namespace DrewOrbit;

// The orb moves while Godview listens, works or speaks. Otherwise it coasts to
// a stop and keeps its last picture, so an idle bar costs no drawing at all.
internal sealed class OrbRest{
    const float Near=.003f,Stopped=.01f;
    // The time between two pictures, in seconds. On battery that is about 15 a second. Quick: it moves, and one looks at it.
    internal const double Fast=1/120d;
    internal static double Pause(bool reduced,bool half,bool saving,bool quick=false)=>saving?1/15d:reduced?1/24d:half?1/30d:quick?Fast:1/60d;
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

// Draws at an even pace. A picture belongs to every refresh of the display, every second one and so
// on. Counting milliseconds instead gives a picture after two refreshes, then three, then two, and
// that is seen as a stutter, above all on fast displays.
internal sealed class OrbPace{
    double refresh=1/60d,seen=double.NegativeInfinity,drawn=double.NegativeInfinity,odd;
    int odds;
    internal double Refresh=>refresh;
    // The time of this refresh, in seconds. False when it is one that was already announced.
    internal bool Next(double now){
        double gap=now-seen;
        if(gap==0)return false;
        seen=now;
        if(gap is <.002 or >.05)return true;
        if(Math.Abs(gap-refresh)<=.2*refresh){refresh+=(gap-refresh)*.1;odds=0;return true;}
        // Another display, or refreshes that were left out. The shortest of a few in a row counts.
        odd=odds==0?gap:Math.Min(odd,gap);
        if(++odds>=4){refresh=odd;odds=0;}
        return true;
    }
    // The quick pace is never exceeded: 300 a second gives 100, not 150.
    internal static int Every(double refresh,double pause)=>Math.Max(1,pause<=OrbRest.Fast?(int)Math.Ceiling(pause/refresh-.1):(int)(pause/refresh+.1));
    internal bool Due(double pause)=>seen-drawn>=(Every(refresh,pause)-.5)*refresh;
    // The time since the last picture.
    internal double Draw(){double gap=seen-drawn;drawn=seen;return gap;}
}

// Joins and leaves the per-frame callback. Windows Presentation Foundation keeps
// composing at the display rate for as long as anything is subscribed to it.
// Wake may come from any thread. Every other member belongs to the window thread.
internal sealed class RenderGate(Action<Action> post,Action join,Action leave){
    int changed,posted;
    volatile bool running;
    bool shown,failed,paused,away;
    internal bool Running=>running;
    internal bool Failed=>failed;
    internal void Show(bool on){
        shown=on;
        if(on)Start();else Stop();
    }
    internal void Fail(){failed=true;Stop();}
    // Another orb was chosen. It gets a chance of its own.
    internal void Retry(){if(!failed)return;failed=false;Interlocked.Exchange(ref changed,1);Start();}
    // The last picture stays. Afterwards the next one is always drawn.
    internal void Pause(bool on){
        if(paused==on)return;
        paused=on;
        if(on)Stop();else{Interlocked.Exchange(ref changed,1);Start();}
    }
    // The window can't be seen, such as behind a full-screen game.
    internal void Away(bool on){
        if(away==on)return;
        away=on;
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
        if(running || !shown || failed || paused || away)return;
        running=true;join();
    }
    void Stop(){
        if(!running)return;
        running=false;leave();
    }
}

// How often the window's own clocks look around, in milliseconds. Never for what the person waits for: whatever
// happens sets them to their quick pace first.
internal static class RestPace{
    internal const int Quick=240,Slow=1000,Moved=2000;
    // The small bar follows the mouse to another display. Nothing else moves it, and Windows says when the displays change.
    internal static int Dock(int displays,bool bar,long sinceMouse)=>displays<2 || !bar?Slow:sinceMouse<Moved?60:250;
    internal static int Clock(bool busy,bool words)=>busy || words?Quick:Slow;
    // The resting eye. Busy: nobody can see it look.
    internal static int Eye(bool busy,long sinceMouse)=>busy?Slow:sinceMouse<Moved?80:200;
}
