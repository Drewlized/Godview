using System;
using System.Drawing;
using System.Threading;

namespace DrewOrbit;

/// <summary>
/// One short piece of live mouse work: press, follow something for a few seconds, let go. Or a quick click. The one who uses it
/// decides where the mouse goes next, so this watches the person's mouse, the keys and the window in front in between as well.
/// The button is let go exactly once, whatever happens. Dispose gives the mouse back. Pure code, except for the wire.
/// </summary>
internal sealed class HeldMouse:IDisposable
{
    internal const int Longest=5000;
    const int Beat=8;
    readonly IMouseWire wire;readonly CancellationToken token;readonly int longest;
    readonly object gate=new();
    readonly nint front;readonly Point home;readonly Hand hand;
    readonly IDisposable? listening;readonly Timer? watch;
    HeldButton? button;long until;bool moved,ended,drops;readonly IDisposable turn;Exception? fault;

    /// <param name="watching">Off only in a test, which calls Look itself.</param>
    internal HeldMouse(IMouseWire wire,CancellationToken token,int longestMs=Longest,bool watching=true){
        this.wire=wire;this.token=token;longest=Math.Clamp(longestMs,50,Longest);
        token.ThrowIfCancellationRequested();
        if(wire.Others(null))throw new InputTakeoverException("A key or mouse button is held down, so I didn’t start.",StopReason.HeldKey);
        turn=OneMouse.Take();
        try{
            front=wire.Front();
            home=wire.Where()??throw new InputTakeoverException("I couldn’t check for a takeover. I stopped.");
            hand=new(home);
            listening=wire.Listen(home);
        }catch{turn.Dispose();throw;}
        if(watching)watch=new(_=>Look(),null,Beat,Beat);
    }
    internal bool Holding{get{lock(gate)return button!=null;}}

    /// <summary>Goes there and presses. <paramref name="check"/> looks at the place again with the mouse on it, and throws when it is wrong.</summary>
    /// <param name="back">For something that could be dropped: when it is stopped, let go where it began.</param>
    internal void Press(Point at,Action check,bool right=false,bool back=false){
        lock(gate){
            if(button!=null)throw new InvalidOperationException("The mouse button is already held.");
            Require();
            moved=true;
            if(!wire.Send(at,null,right))throw End(new InvalidOperationException("Windows blocked that action."));
            hand.At=at;wire.Wait(Beat);
        }
        // The look can take a moment, so the watch goes on meanwhile.
        try{check();}catch(Exception e){lock(gate)throw End(e);}
        lock(gate){
            Require();
            try{
                drops=back;
                button=new(wire,hand,right,back?at:null,longest,token);
                until=wire.Now+longest;
                for(int i=0;i<12 && !wire.Down(right);i++)wire.Wait(5);
                button.Check();
            }catch(Exception e){throw End(e);}
        }
    }
    /// <summary>The next place, with the button down. With a time it glides there, without one it is there at once.</summary>
    internal void To(Point p,int ms=0){
        Point from;lock(gate)from=hand.At;
        int steps=Math.Max(1,Math.Min(ms,longest)/Beat);
        for(int i=1;i<=steps;i++){
            lock(gate){
                Require();
                if(button==null)throw new InvalidOperationException("The mouse button isn’t held.");
                double t=(double)i/steps;t=t*t*(3-2*t);
                try{button.Move(i==steps?p:new((int)Math.Round(from.X+(p.X-(double)from.X)*t),(int)Math.Round(from.Y+(p.Y-(double)from.Y)*t)));}
                catch(Exception e){throw End(e);}
            }
            if(ms>0)wire.Wait(Beat);
        }
    }
    /// <summary>Lets go right here. <paramref name="check"/> is for a drop: when it throws, nothing is dropped here.</summary>
    internal void Release(Action? check=null){
        if(check==null)lock(gate)if(drops && button!=null)throw End(new InvalidOperationException("I need to look at the place before I drop something there."));
        if(check!=null)try{lock(gate)Require();check();}catch(Exception e){lock(gate)throw End(e);}
        lock(gate){
            Require();
            if(button==null)throw new InvalidOperationException("The mouse button isn’t held.");
            try{button.Finish();}catch(Exception e){throw End(e);}
            button.Dispose();button=null;
        }
    }
    internal void Click(Point at,Action check,bool right=false){
        Press(at,check,right);
        wire.Wait(Beat*3); // Games look at the button once for every picture they draw.
        Release();
    }
    /// <summary>One look at the person's mouse, the keys and the window in front. The next call says what was wrong.</summary>
    internal void Look(){
        if(!Monitor.TryEnter(gate))return; // A step is busy, and it looks too.
        try{if(!ended && fault==null)Require();}catch(Exception){}finally{Monitor.Exit(gate);}
    }
    void Require(){
        if(fault!=null)throw fault;
        ObjectDisposedException.ThrowIf(ended,this);
        try{
            token.ThrowIfCancellationRequested();
            if(button!=null){
                if(wire.Now>=until)throw new OperationCanceledException("I held the mouse button as long as I may, so I let go.");
                button.Check();
            }else if(moved){
                if(wire.Taken()!=null || !MouseGesture.Near(wire.Where(),hand.At))throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
                if(wire.Others(null))throw new InputTakeoverException("You pressed a key or button, so I stopped.",StopReason.HeldKey);
            }else if(wire.Taken()!=null)throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
            if(wire.Front()!=front)throw new InputTakeoverException("Another window came to the front, so I stopped.",StopReason.NotInFront);
        }catch(Exception e){throw End(e);}
    }
    // The first reason stays the reason. The button goes up before anyone hears about it.
    Exception End(Exception e){
        fault??=e;
        GiveBack();
        return fault;
    }
    // After a mistake nothing more can be done with this one, so the mouse is free for others, also when it isn't disposed.
    void GiveBack(){
        button?.Abort();button?.Dispose();button=null;
        if(moved && !hand.Theirs){
            // If the person has the mouse, it stays where they put it, also when a step of ours had covered that.
            if(wire.Taken() is {} theirs)wire.Send(theirs,null,false);
            else if(MouseGesture.Near(wire.Where(),hand.At) && !wire.Others(null))wire.Send(home,null,false);
        }
        moved=false;turn.Dispose();
    }
    public void Dispose(){
        watch?.Dispose();
        lock(gate){
            if(ended)return;
            GiveBack();ended=true;
        }
        listening?.Dispose();
    }
}
