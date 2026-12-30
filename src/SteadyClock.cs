using System;
using System.Threading;
using System.Windows.Threading;

namespace DrewOrbit;

// A tick on the window's own thread, once a second. A DispatcherTimer lives on Windows' timer messages, and those
// only come when nothing else is left in the queue. This one is posted like all other work, so it always gets its turn.
internal sealed class SteadyClock{
    readonly Dispatcher home=Dispatcher.CurrentDispatcher;
    readonly Timer timer;
    int waiting;
    volatile bool on;
    internal bool On=>on;
    internal SteadyClock(Action tick){
        timer=new(_=>{
            // One that is still waiting for its turn is enough.
            if(!on || Interlocked.Exchange(ref waiting,1)!=0)return;
            home.BeginInvoke(DispatcherPriority.Normal,()=>{Volatile.Write(ref waiting,0);if(on)tick();});
        });
    }
    internal void Start(){if(on)return;on=true;timer.Change(1000,1000);}
    internal void Stop(){on=false;timer.Change(Timeout.Infinite,Timeout.Infinite);}
}
