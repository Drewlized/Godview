using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>The few things a gesture needs from Windows, so that it can be tested without any.</summary>
internal interface IMouseWire
{
    Point? Where();
    /// <summary>Whether Windows sees this button as down.</summary>
    bool Down(bool right);
    /// <summary>Any other key or button than the one the gesture holds.</summary>
    bool Others(bool? holding);
    nint Front();
    /// <summary>Moves first, then presses or releases, as one call. False when Windows refused it.</summary>
    bool Send(Point? to,bool? press,bool right);
    void Wait(int ms);
    long Now {get;}
    /// <summary>Starts to listen for the person's own mouse. Every one of their movements counts, also one that GODVIEW's next step would cover.</summary>
    IDisposable? Listen(Point at);
    /// <summary>The window at that place, or 0 when Windows doesn't say, for example while the PC is locked.</summary>
    nint Under(Point p);
    /// <summary>Tells the program behind this window to end its drag without a drop. No key is pressed, so no other window gets it.</summary>
    void Cancel(nint window);
    /// <summary>Where the person has the mouse, once they used it since Listen. Otherwise null.</summary>
    Point? Taken();
    /// <summary>Whether the person pressed or let go of this same button on their own mouse since Listen. The wheel and the other buttons end nothing.</summary>
    bool Pressed(bool right);
    /// <summary>Whether Windows' own drag is running in the program behind this window. Only then does Esc have something to end.</summary>
    bool Dragging(nint window);
    /// <summary>Tells the helper that lets go when GODVIEW is closed by force. Null when nothing is held.</summary>
    void Guard(MouseGuard.Hold? hold){}
}

/// <summary>There is one mouse. Whoever moves it for GODVIEW holds this until they are done.</summary>
internal static class OneMouse
{
    static readonly object gate=new();static object? user;
    internal static IDisposable Take(){
        lock(gate){
            if(user!=null)throw new InvalidOperationException("I’m already using the mouse for something else.");
            var turn=new Turn();user=turn;return turn;
        }
    }
    sealed class Turn:IDisposable{public void Dispose(){lock(gate)if(user==this)user=null;}}
}

/// <summary>
/// Adds up what the person's own mouse did between GODVIEW's steps. Looking only at the position misses a slow movement,
/// because each step puts the pointer back on its way. A desk that shakes moves a mouse to and fro, which adds up to nothing.
/// </summary>
internal sealed class MouseTally(Point at)
{
    internal const int Enough=8;
    readonly object gate=new();
    Point last=at;long x,y;Point? taken;int pressed;
    internal void Own(Point p){lock(gate)last=p;}
    /// <param name="which">1 for the left button and 2 for the right one. Neither for the wheel and all others.</param>
    internal void Theirs(int dx,int dy,bool button,int which=1){
        lock(gate){
            if(button)pressed|=which;
            x+=dx;y+=dy;last=new(last.X+dx,last.Y+dy);
            if(taken!=null || button || Math.Abs(x)>Enough || Math.Abs(y)>Enough)taken=last;
        }
    }
    internal Point? Taken{get{lock(gate)return taken;}}
    internal bool Pressed(int which){lock(gate)return (pressed&which)!=0;}
}

/// <summary>Where GODVIEW left the pointer, and whether the person has taken it since.</summary>
internal sealed class Hand(Point at)
{
    internal Point At=at;
    internal bool Theirs;
}

/// <summary>
/// Holds a mouse button and lets go exactly once, whatever happens: the end, stop, the person's own mouse, an error,
/// a program that hangs, or GODVIEW closing. Every movement goes through here, so none can follow the release.
/// </summary>
internal sealed class HeldButton:IDisposable
{
    readonly IMouseWire wire;
    readonly bool right;
    Point? safe;
    readonly object gate=new();
    readonly CancellationTokenRegistration stop;
    readonly Timer watchdog;
    readonly EventHandler closing;
    readonly UnhandledExceptionEventHandler crashing;
    readonly Hand hand;
    nint began;
    static object? debt; // The release that Windows hasn't taken yet. A newer press ends an older debt.
    bool held,dragging,ended;

    /// <param name="safe">Where an unfinished drag is let go: back where it began, so nothing lands on the way.
    /// Null for drawing, where the line just ends.</param>
    internal HeldButton(IMouseWire wire,Hand hand,bool right,Point? safe,int longestMs,CancellationToken token){
        this.wire=wire;this.hand=hand;this.right=right;this.safe=safe;
        if(safe is {} start)began=wire.Under(start);
        closing=(_,_)=>Abort();
        crashing=(_,_)=>Abort();
        watchdog=new(_=>Abort(),null,Timeout.Infinite,Timeout.Infinite);
        AppDomain.CurrentDomain.ProcessExit+=closing;
        AppDomain.CurrentDomain.UnhandledException+=crashing;
        try{
            lock(gate){
                token.ThrowIfCancellationRequested();
                Volatile.Write(ref debt,null);
                wire.Guard(new(right,safe,began));
                // A refused press never went down, so nothing is owed. A release then could only end a press of the person's own.
                if(!wire.Send(null,true,right)){wire.Guard(null);throw new InvalidOperationException("Windows blocked that action.");}
                held=true;
            }
            watchdog.Change(longestMs,Timeout.Infinite);
            stop=token.Register(Abort);
        }catch{Dispose();throw;}
    }
    /// <summary>Moves with the button down. It stops when the pointer is not where it was left, because then the person moved it.</summary>
    internal void Move(Point to){
        lock(gate){
            RequireMine();
            if(!wire.Send(to,null,right))throw new InvalidOperationException("Windows blocked that action.");
            hand.At=to;
            // Lists start a drag after a few pixels. Before that there is nothing to cancel, and Esc could close a dialog.
            if(safe is {} start && (Math.Abs(to.X-start.X)>4 || Math.Abs(to.Y-start.Y)>4))dragging=true;
        }
    }
    internal void Check(){lock(gate)RequireMine();}
    /// <summary>Another place to let go if this press isn't finished. A button acts when it is let go on it, so beside it nothing happens.</summary>
    internal void LetGoAt(Point beside){var window=wire.Under(beside);lock(gate){safe=beside;began=window;}}
    void RequireMine(){
        if(!held)throw new OperationCanceledException("The drag was stopped.");
        const string moved="You moved the mouse, so I let go and stopped.";
        if(!MouseGesture.Near(wire.Where(),hand.At))throw new InputTakeoverException(moved,StopReason.YourInput);
        if(!wire.Down(right))throw new InputTakeoverException("You used the mouse button, so I stopped.",StopReason.YourInput);
        if(wire.Others(right))throw new InputTakeoverException("You pressed a key or button, so I let go and stopped.",StopReason.HeldKey);
        // Last, so that nothing slow lies between this and GODVIEW's own step.
        if(wire.Taken()!=null)throw new InputTakeoverException(moved,StopReason.YourInput);
    }
    /// <summary>The intended end: let go right here, if everything is still as it should be.</summary>
    internal void Finish(){
        // The place and the release are one call. A nudge of the mouse in between can't move the drop.
        lock(gate){
            RequireMine();held=false;
            var at=hand.At;nint place=dragging?wire.Under(at):0;
            for(int i=0;i<4 && (!dragging || wire.Under(at)==place);i++)if(Up(()=>at,1)){wire.Guard(null);return;}
            // Not taken, for example because the PC was just locked. Nobody knows what lies there later, so nothing is dropped.
            Undrag();
            if(Up(()=>null,3))wire.Guard(null);else Owe();
            throw new InvalidOperationException("Windows didn’t let me finish that with the mouse, so I stopped.");
        }
    }
    /// <summary>
    /// Any other end. A drag is always ended with Esc first, so the release drops nothing, whatever lies there by now. The release
    /// still goes back to the start when that is free, for a program that drags in its own way and doesn't listen to Esc.
    /// </summary>
    internal void Abort(){
        lock(gate){
            if(!held)return;
            held=false;
            var at=hand.At;
            var now=wire.Where();
            bool took=wire.Taken()!=null;
            // A step of ours can have covered their movement. Then this is where it was going.
            if(took && (now==null || MouseGesture.Near(now,at)))now=wire.Taken();
            Undrag();
            bool back=false;
            // Looked at again before every try, because a try can come after something else has moved there.
            Point? Back(){back=safe is {} begin && (began==0 && !dragging || began!=0 && wire.Under(begin)==began);return back?safe:null;}
            if(!Up(Back,4)){Owe();return;}
            wire.Guard(null);
            if(back)hand.At=safe!.Value;
            // The person moved it. Give it back where they have it, not where the drag began.
            if(now is {} theirs && (took || !MouseGesture.Near(theirs,at))){
                hand.Theirs=true;
                if(back || took)wire.Send(theirs,null,right);
            }
        }
    }
    void Undrag(){
        // A program can start its drag a moment late, so this is asked again before a late release.
        if(!dragging || !wire.Dragging(began))return;
        wire.Cancel(began);
        wire.Wait(60);
        ended=true;
    }
    // True when the button is up. A locked PC says that no button is down, so only a release that Windows really took counts.
    bool Up(Func<Point?> to,int tries){
        for(int i=0;i<tries;i++){
            if(!wire.Send(to(),false,right) || wire.Where()==null)continue;
            // Windows can take a few ms to show it. Another release is only right when this one had no effect.
            for(int look=0;look<10;look++){
                if(!wire.Down(right) || wire.Pressed(right))return true;
                wire.Wait(5);
            }
        }
        return false;
    }
    // A locked PC or an administrator question takes no input. The release is still owed, however long that lasts.
    // It names no place, so it never pulls the pointer away. Only for a program that drags in its own way and doesn't know Esc,
    // the release goes back to where the item was, and the pointer is given back at once.
    void Owe(){
        var mine=new object();Volatile.Write(ref debt,mine);
        _=Task.Run(()=>{
            using var listening=wire.Listen(hand.At);
            // A newer press has its own word with the helper.
            void Paid(){if(Volatile.Read(ref debt)==mine)wire.Guard(null);}
            for(int sent=0,round=0;sent<300 && Volatile.Read(ref debt)==mine;round++){
                // Their own click has already ended what GODVIEW held.
                if(wire.Pressed(right)){Paid();return;}
                Undrag();
                Point? start=dragging && !ended && safe is {} begin && began!=0 && wire.Under(begin)==began?safe:null,theirs=wire.Where();
                if(wire.Send(start,false,right) && wire.Where()!=null){
                    if(start!=null && theirs!=null)wire.Send(theirs,null,right);
                    sent++;
                    for(int look=0;look<10;look++){
                        if(!wire.Down(right)){Paid();return;}
                        wire.Wait(5);
                    }
                }
                // Quick at first. A button that stays down is asked for again and again, but slowly.
                wire.Wait(sent>=3?2000:round>=100?500:100);
            }
        });
    }
    public void Dispose(){
        Abort();
        watchdog.Dispose();
        stop.Dispose();
        AppDomain.CurrentDomain.ProcessExit-=closing;
        AppDomain.CurrentDomain.UnhandledException-=crashing;
    }
}

/// <summary>
/// Double-click, right-click, drag and drawing. These need the real mouse, so GODVIEW borrows it for a moment, watches it
/// on every step and puts it back. If the person moves it, it stays theirs. Pure code.
/// </summary>
internal static class MouseGesture
{
    internal const int Slack=3;
    internal static bool Near(Point? a,Point b)=>a is {} p && Math.Abs((long)p.X-b.X)<=Slack && Math.Abs((long)p.Y-b.Y)<=Slack;

    /// <summary>One or two clicks in one place. <paramref name="check"/> looks at the target again with the mouse already there.</summary>
    /// <summary>With <paramref name="stay"/> the pointer is left there: a menu that opens while the mouse is over it closes when the mouse goes.</summary>
    /// <param name="beside">Where the button is let go when the click isn't finished: stopped, or no longer right. Null is on the spot.</param>
    /// <param name="again">Looks once more while the button is down, directly before it is let go. When it throws, nothing gets a click.</param>
    internal static void Click(IMouseWire wire,Point at,int count,bool right,Action check,CancellationToken token,Point? beside=null,Action<HeldButton>? again=null,bool stay=false){
        Borrow(wire,at,check,token,(front,hand)=>{
            for(int i=0;i<count;i++){
                if(i>0)Rest(wire,at,front,70,token);
                using var button=new HeldButton(wire,hand,right,beside,1500,token);
                AwaitDown(wire,button,right);
                Pause(wire,button,front,25,token);
                if(again!=null){again(button);Pause(wire,button,front,0,token);}
                button.Finish();
            }
        },stay);
    }
    /// <summary>Takes something from one place to another. <paramref name="target"/> must still be right just before letting go.</summary>
    internal static void Drag(IMouseWire wire,Point from,Point to,Action check,Func<Task<bool>> target,CancellationToken token){
        Borrow(wire,from,check,token,(front,hand)=>{
            var path=Path(from,to);
            using var button=new HeldButton(wire,hand,false,from,path.Count*Longest+6000,token);
            AwaitDown(wire,button,false);
            Pause(wire,button,front,90,token); // Lists only start a drag after a short hold.
            foreach(var p in path)Step(wire,button,p,front,token);
            // Apps decide where something will land on a move, so make a tiny one on the target and give them a moment.
            Step(wire,button,new(to.X+1,to.Y),front,token);
            Step(wire,button,to,front,token);
            Pause(wire,button,front,220,token);
            // The app may be slow to answer. Keep watching the person's mouse meanwhile, and don't wait long.
            var answer=target();
            for(long end=wire.Now+1500;!answer.IsCompleted && wire.Now<end;)Pause(wire,button,front,10,token);
            if(!answer.IsCompletedSuccessfully || !answer.Result)throw new InvalidOperationException("The place to drop it changed, so I put it back.");
            Pause(wire,button,front,0,token);
            button.Finish();
        });
    }
    /// <summary>Draws lines, lifting between them. An interrupted line ends where it is. <paramref name="drawn"/> runs after each one.</summary>
    internal static void Strokes(IMouseWire wire,IReadOnlyList<Point[]> lines,Action check,Action<int>? drawn,CancellationToken token){
        if(lines.Count==0 || lines.Any(l=>l.Length<2))throw new ArgumentException("A line needs two points.");
        Borrow(wire,lines[0][0],check,token,(front,hand)=>{
            for(int n=0;n<lines.Count;n++){
                var points=lines[n];
                if(n>0){
                    // With the button up, so this leaves no mark.
                    foreach(var p in Path(hand.At,points[0],60)){
                        Rest(wire,hand.At,front,0,token);
                        if(!wire.Send(p,null,false))throw new InvalidOperationException("Windows blocked that action.");
                        hand.At=p;wire.Wait(Beat);
                    }
                    Rest(wire,hand.At,front,20,token);
                }
                var path=new List<Point>();
                for(int i=1;i<points.Length;i++)path.AddRange(Path(points[i-1],points[i],14));
                using(var button=new HeldButton(wire,hand,false,null,path.Count*Longest+3000,token)){
                    AwaitDown(wire,button,false);
                    foreach(var p in path)Step(wire,button,p,front,token);
                    Pause(wire,button,front,15,token);
                    button.Finish();
                }
                drawn?.Invoke(n);
            }
        });
    }

    const int Beat=8,Longest=24; // Windows can stretch a short wait to two of its ticks.
    static void Borrow(IMouseWire wire,Point start,Action check,CancellationToken token,Action<nint,Hand> work,bool stay=false){
        token.ThrowIfCancellationRequested();
        if(wire.Others(null))throw new InputTakeoverException("A key or mouse button is held down, so I didn’t start.",StopReason.HeldKey);
        using var turn=OneMouse.Take();
        var front=wire.Front();
        var home=wire.Where()??throw new InputTakeoverException("I couldn’t check for a takeover. I stopped.");
        var hand=new Hand(start);
        bool mine=false;
        using var listening=wire.Listen(home);
        try{
            if(!wire.Send(start,null,false))throw new InvalidOperationException("Windows blocked that action.");
            mine=true;
            wire.Wait(30);
            if(wire.Taken()!=null || !Near(wire.Where(),start))throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
            check();
            Rest(wire,start,front,0,token);
            work(front,hand);
            if(stay)mine=false;
        }
        finally{
            // If the person has the mouse, it stays where they put it, also when a step of ours had covered that.
            if(mine && !hand.Theirs && wire.Taken() is {} theirs)wire.Send(theirs,null,false);
            else
            if(mine && !hand.Theirs && wire.Taken()==null && Near(wire.Where(),hand.At) && !wire.Others(null))wire.Send(home,null,false);
        }
    }
    static void Rest(IMouseWire wire,Point at,nint front,int ms,CancellationToken token){
        long end=wire.Now+ms;
        do{
            if(ms>0)wire.Wait(Beat);
            token.ThrowIfCancellationRequested();
            if(wire.Taken()!=null || !Near(wire.Where(),at))throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
            if(wire.Others(null))throw new InputTakeoverException("You pressed a key or button, so I stopped.",StopReason.HeldKey);
            RequireFront(wire,front);
        }while(wire.Now<end);
    }
    static void Pause(IMouseWire wire,HeldButton button,nint front,int ms,CancellationToken token){
        long end=wire.Now+ms;
        do{
            if(ms>0)wire.Wait(Beat);
            token.ThrowIfCancellationRequested();
            button.Check();
            RequireFront(wire,front);
        }while(wire.Now<end);
    }
    static void Step(IMouseWire wire,HeldButton button,Point to,nint front,CancellationToken token){
        token.ThrowIfCancellationRequested();
        RequireFront(wire,front);
        button.Move(to);
        wire.Wait(Beat);
    }
    static void RequireFront(IMouseWire wire,nint front){
        if(wire.Front()!=front)throw new InputTakeoverException("Another window came to the front, so I stopped.",StopReason.NotInFront);
    }
    static void AwaitDown(IMouseWire wire,HeldButton button,bool right){
        for(int i=0;i<12 && !wire.Down(right);i++)wire.Wait(5);
        button.Check();
    }
    /// <summary>Windows counts 65,536 steps over all displays together. Rounded up, so it lands on the exact pixel.</summary>
    internal static (int X,int Y) Absolute(Point p,Rectangle all)=>(
        (int)Math.Ceiling(((double)p.X-all.Left)*65536/Math.Max(1,all.Width)),
        (int)Math.Ceiling(((double)p.Y-all.Top)*65536/Math.Max(1,all.Height)));
    /// <summary>Points on the way, slow at both ends. The last one is the target itself.</summary>
    internal static List<Point> Path(Point from,Point to,int stride=0){
        double dx=(double)to.X-from.X,dy=(double)to.Y-from.Y,length=Math.Sqrt(dx*dx+dy*dy);
        int n=stride>0?(int)Math.Clamp(Math.Ceiling(length/stride),1,400):(int)Math.Clamp(18+length/16,18,110);
        var path=new List<Point>(n);
        for(int i=1;i<=n;i++){
            double t=(double)i/n;
            if(stride==0)t=t*t*(3-2*t);
            path.Add(i==n?to:new((int)Math.Round(from.X+dx*t),(int)Math.Round(from.Y+dy*t)));
        }
        return path;
    }
}
