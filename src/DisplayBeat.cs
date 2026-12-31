using System;
using System.Threading;
using System.Windows.Threading;

namespace DrewOrbit;

/// <summary>Calls the window once for every picture of the display, up to about 120 times a second, in the same line as clicks and
/// keys. It never asks twice: a window that is busy gets the next picture when it is ready. Stopped, its thread sleeps.</summary>
internal sealed class DisplayBeat:IDisposable{
    readonly Dispatcher window;readonly Action frame;
    readonly AutoResetEvent go=new(false),drawn=new(false);
    readonly ReplyPace pace=new(){Least=8};
    volatile bool on,gone;Thread? thread;
    internal DisplayBeat(Dispatcher window,Action frame){this.window=window;this.frame=frame;}
    internal void Start(){
        if(on || gone)return;
        on=true;
        if(thread==null){thread=new(Run){IsBackground=true,Name="Display beat",Priority=ThreadPriority.AboveNormal};thread.Start();}
        go.Set();
    }
    internal void Stop()=>on=false;
    void Run(){
        while(true){
            if(!on){pace.Rest();go.WaitOne();}
            if(gone)return;
            if(!on)continue;
            pace.Wait();
            if(!on)continue;
            try{window.BeginInvoke(DispatcherPriority.Input,()=>{
                try{if(on){double start=ReplyPace.Moment;frame();pace.Worked(start);}}finally{drawn.Set();}
            });}catch(InvalidOperationException){return;}
            // A window that closes never answers.
            while(!drawn.WaitOne(500))if(gone || window.HasShutdownStarted)return;
        }
    }
    public void Dispose(){on=false;gone=true;go.Set();}
}
