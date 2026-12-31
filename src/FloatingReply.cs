using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Threading;
using F=System.Windows.Forms;

namespace DrewOrbit;

// The floating reply as the rest of Godview sees it. The reply itself lives on a
// thread of its own, so it keeps moving evenly while the window is busy.
internal sealed class FloatingReply:IDisposable{
    // Where and beside what. Work is the usable part of one display. Ring is drawn
    // around the thing when it is on the screen right now. ArrowOnly leaves the ring away.
    internal sealed record Scene(Rectangle Work,double Scale,Rectangle? About,Rectangle[] KeepClear,ReplyPlace.Cover[] Windows,
        Rectangle? Ring=null,Func<Rectangle,int>? Busy=null,Func<Size,Point>? Spot=null,bool ArrowOnly=false);
    const int Patience=2000;
    readonly F.Control door=new();
    readonly ManualResetEventSlim open=new();
    ReplyStage? stage;Exception? failed;
    bool gone;
    volatile bool closed;
    // The person took the last answer away with its X. It does not come back.
    internal bool Closed=>closed;
    // The person's choice. It counts from the next reply on.
    internal ReplyLook Style{get;set;}=ReplyStyle.Trail;
    internal double Speed{get;set;}=1;
    internal double TextSize{get;set;}=1;

    // closable: false while Godview works. The X takes clicks and could be in its way.
    internal FloatingReply(Func<bool> closable){
        var thread=new Thread(()=>{
            try{_=door.Handle;stage=new(closable){Closed=()=>closed=true};}
            catch(Exception e){failed=e;}
            finally{open.Set();}
            if(failed==null)F.Application.Run();
        }){IsBackground=true,Name="Floating reply",Priority=ThreadPriority.AboveNormal};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
        if(!open.Wait(Patience) || failed!=null){gone=true;throw new InvalidOperationException("The floating reply could not start.",failed);}
    }
    ReplyStage.Seen Now=>gone?ReplyStage.Nothing:stage!.State;
    internal bool Visible=>Now.Visible;
    internal string Text=>Now.Text;
    // Where the text starts, to keep it there when only its look changes.
    internal Point? Corner=>Now.Corner;
    internal Rectangle? Where=>Now.Where;

    // False when there is no good place. The caller then shows the words elsewhere.
    internal bool Show(string words,Scene where,bool again=false){closed=false;return Ask(s=>s.Show(words,where,again));}
    // Shows the finished text in another look, size or place. Null when the words
    // are not up any more. Size is the biggest one that fits, up to the asked one.
    internal double? Change(ReplyLook style,double size,Scene where,bool carry){
        var got=Ask(s=>s.Change(style,size,where,carry));
        if(got is {} fits)(Style,TextSize)=(style,fits);
        return got;
    }
    internal void Stop()=>Tell(s=>s.Stop());
    internal void Clear()=>Tell(s=>s.Clear());
    internal void HideCross()=>Tell(s=>s.HideCross());
    // Windows moved things about. The same picture goes to its place once more.
    internal void Again()=>Tell(s=>s.Again());
    internal void DropMarks()=>Tell(s=>s.DropMarks());
    internal void Measure(Action<double,double> drew)=>Tell(s=>s.Drew=drew);
    internal void Drop()=>Tell(s=>s.Drop());

    void Tell(Action<ReplyStage> what){
        if(gone)return;
        door.BeginInvoke(()=>{
            try{what(stage!);stage!.Tell();}
            catch(Exception e){Trace.WriteLine("Floating reply: "+e.GetType().Name);try{stage!.Drop();stage.Tell();}catch(Exception x) when(x is InvalidOperationException or System.Runtime.InteropServices.ExternalException){}}
        });
    }
    T Ask<T>(Func<ReplyStage,T> what){
        if(gone)throw new InvalidOperationException("The floating reply has ended.");
        var (style,speed,size)=(Style,Speed,TextSize);
        T answer=default!;ExceptionDispatchInfo? error=null;int state=0; // 1: started, 2: nobody waits any more.
        var done=new ManualResetEventSlim(); // Not disposed: a late answer may still set it.
        door.BeginInvoke(()=>{
            if(Interlocked.CompareExchange(ref state,1,0)!=0)return;
            try{(stage!.Style,stage.Speed,stage.TextSize)=(style,speed,size);answer=what(stage);}
            catch(Exception e){error=ExceptionDispatchInfo.Capture(e);}
            done.Set();
        });
        // Waiting forever would freeze Godview for a line of text.
        if(!done.Wait(Patience)){
            if(Interlocked.CompareExchange(ref state,2,0)==0)throw new InvalidOperationException("The floating reply did not answer.");
            // It began and hangs. Go on without it, and let it end when it can.
            if(!done.Wait(Patience)){Dispose();throw new InvalidOperationException("The floating reply hangs.");}
        }
        error?.Throw();
        return answer;
    }
    public void Dispose(){
        if(gone)return;
        gone=true;
        door.BeginInvoke(()=>{
            try{stage!.Dispose();door.Dispose();}
            finally{F.Application.ExitThread();}
        });
    }
}
