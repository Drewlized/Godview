using System.Drawing;
using DrewOrbit;

// The window, its message queue and both displays are scripted. No real window moves.
int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}

Window.Start(maximized:true);
Check(Desktop.Place(1,"right",default)=="Moved to display 2." && Window.EndsMaximized,"a maximized window moves and stays maximized");
Window.Start(maximized:true,restoreDelayMs:1100);
Check(Desktop.Place(1,"right",default)=="Windows did not restore that window." && Window.EndsMaximized,"a slow restore still ends maximized");
Window.Start(maximized:true);Window.FailBounds=2;
bool threw=false;try{Desktop.Place(1,"right",default);}catch(InvalidOperationException){threw=true;}
Check(threw && Window.EndsMaximized,"an unreadable restored window is maximized again");
Window.Start(maximized:false);
Check(Desktop.Place(1,"right",default)=="Moved to display 2." && !Window.EndsMaximized,"an ordinary window is never maximized");
var rightWork=new Rectangle(1920,0,1920,1040);
// "Move this over there": the middle of the window goes to the spot, and all of it stays on that screen.
Window.Start(maximized:false);
Check(Desktop.Place(1,"right",default,new Point(2900,520))=="Moved to display 2." && Math.Abs(Window.Box.X+Window.Box.Width/2-2900)<3 && rightWork.Contains(Window.Box),"a window goes to the spot on the other screen "+Window.Box);
Window.Start(maximized:false);
Check(Desktop.Place(1,"right",default,new Point(3835,5))=="Moved to display 2." && rightWork.Contains(Window.Box),"a spot in the corner keeps the window whole "+Window.Box);
Window.Start(maximized:false);var before=Window.Box;
Check(Desktop.Place(1,"left",default,new Point(1100,600))=="Moved it there." && Window.Box!=before && Window.Box.Size==before.Size,"a window moves on its own screen "+Window.Box);
Window.Start(maximized:true);
Check(Desktop.Place(1,"left",default,new Point(1100,600)).StartsWith("Already on display 1") && Window.EndsMaximized,"a maximized window stays when the spot is on its own screen");
Window.Start(maximized:true);
Check(Desktop.Place(1,"right",default,new Point(2900,520))=="Moved to display 2." && Window.EndsMaximized,"a maximized window fills the other screen");
foreach(double scale in new[]{1.25,1.5,2}){
    Window.Start(maximized:false,scale:scale);
    Check(Desktop.Place(1,"right",default)=="Moved to display 2." && rightWork.Contains(Window.Box),$"at {scale:P0} the window ends inside the work area");
}
Window.Start(maximized:false,scale:.5);
Check(Desktop.Place(1,"right",default)=="Moved to display 2." && Window.Box.Size==new Size(600,400) && Window.Moves==1,"a smaller scaled window keeps the size the app chose");
Window.Start(maximized:false);
Desktop.Place(1,"right",default);
Check(Window.Moves==1 && Window.Box.Size==new Size(1200,800),"equal scaling moves only once");
Window.Start(maximized:false,scale:2,resizeDelayMs:120);
Desktop.Place(1,"right",default);
Check(rightWork.Contains(Window.Box),"a late resize is still corrected");
Window.Start(maximized:true,scale:2);
Desktop.Place(1,"right",default);
Check(rightWork.Contains(Window.Box) && Window.EndsMaximized,"a maximized window also gets a usable restored size");
// Review finding 5. "Stop" and the person both win over the second move.
foreach(int after in new[]{10,120,180}){
    Window.Start(maximized:false,scale:2);
    using var stop=new CancellationTokenSource();
    Window.AfterMove=()=>stop.CancelAfter(after);
    bool stopped=false;try{Desktop.Place(1,"right",stop.Token);}catch(OperationCanceledException){stopped=true;}
    Thread.Sleep(250);
    Check(stopped && Window.Moves==1,$"stop {after} ms after the move prevents a second one");
}
Window.Start(maximized:true,scale:2);
using(var stop=new CancellationTokenSource()){
    Window.AfterMove=()=>stop.CancelAfter(100);
    try{Desktop.Place(1,"right",stop.Token);}catch(OperationCanceledException){}
    Check(Window.Moves==1 && Window.EndsMaximized,"stop still leaves a maximized window maximized");
}
Window.Start(maximized:false,scale:2);
Window.AfterMove=()=>Window.Later(120,()=>Window.Box=new(-200,50,2400,1600));
Desktop.Place(1,"right",default);
Check(Window.Moves==1 && Window.Box.X==-200,"a window the person drags to another display stays there");
Window.Start(maximized:false,scale:2);
Window.AfterMove=()=>{Window.Later(80,()=>{Window.Held=true;Window.Box.X+=40;});Window.Later(140,()=>Window.Held=false);};
Desktop.Place(1,"right",default);
Check(Window.Moves==1,"a drag on the same display is left alone after release");
Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed==0?0:1;

static class Window{
    internal static readonly Rectangle Left=new(0,0,1920,1080),Right=new(1920,0,1920,1080);
    internal static Rectangle Box;
    internal static double Scale;
    internal static int FailBounds,Moves;
    internal static bool Held;
    internal static Action? AfterMove;
    static readonly List<(long due,Action act)> later=new();
    internal static void Later(int ms,Action act)=>later.Add((Environment.TickCount64+ms,act));
    internal static void Pass(){foreach(var x in later.Where(x=>x.due<=Environment.TickCount64).ToArray()){later.Remove(x);x.act();}}
    static int reads,delay,resizeDelay;
    static (long due,Size size)? pending;
    static bool maximized;
    static readonly List<(long due,int command)> queue=new();
    internal static void Start(bool maximized,int restoreDelayMs=10,double scale=1,int resizeDelayMs=0){
        Window.maximized=maximized;delay=restoreDelayMs;Scale=scale;resizeDelay=resizeDelayMs;pending=null;Held=false;AfterMove=null;later.Clear();FailBounds=0;reads=0;Moves=0;queue.Clear();
        Box=new(100,100,1200,800);
    }
    // Requests are handled in the order they were posted.
    internal static void Post(int command){
        long due=Environment.TickCount64+delay;
        if(queue.Count>0)due=Math.Max(due,queue[^1].due);
        queue.Add((due,command));
    }
    static void Handle(long now){while(queue.Count>0 && queue[0].due<=now){maximized=queue[0].command==3;queue.RemoveAt(0);}}
    internal static bool Maximized{get{Handle(Environment.TickCount64);return maximized;}}
    internal static bool EndsMaximized{get{Handle(long.MaxValue);return maximized;}}
    internal static Rectangle Read(){
        Pass();
        if(++reads==FailBounds)throw new InvalidOperationException("Window not available.");
        if(pending is {} p && Environment.TickCount64>=p.due){Box.Size=p.size;pending=null;}
        return Box;
    }
    internal static bool Move(Rectangle to){
        bool crosses=Right.Contains(to.Location)!=Right.Contains(Box.Location);
        Box=to;Moves++;
        // The app accepts the size Windows suggests for the new scaling.
        if(crosses)pending=(Environment.TickCount64+resizeDelay,new((int)(to.Width*Scale),(int)(to.Height*Scale)));
        AfterMove?.Invoke();AfterMove=null;
        return true;
    }
}
namespace DrewOrbit{
    public static partial class Desktop{
        static bool Viewable(nint h)=>true;
        static bool Candidate(nint h)=>true;
        static uint Check(nint h)=>1;
        static bool InputHeld(){Window.Pass();return Window.Held;}
        static string ProcessName(uint pid)=>"fixture";
        static Rectangle Bounds(nint h)=>Window.Read();
        static Monitor[] Monitors()=>[new(1,"LEFT",Window.Left,true),new(2,"RIGHT",Window.Right,false)];
        static Monitor? SelectMonitor(string q,Monitor[] all,Monitor? current)=>q=="left"?all[0]:all[1];
        static Monitor? Dominant(Monitor[] all,Rectangle b)=>all.MaxBy(m=>{var r=Rectangle.Intersect(m.Bounds,b);return r.Width*r.Height;});
        static bool PlacementStillMatches(Monitor[] a,Monitor[] b,Rectangle box,Monitor? wanted)=>a.SequenceEqual(b) && Dominant(b,box)==wanted;
        static bool IsZoomed(nint h)=>Window.Maximized;
        static void ShowWindowAsync(nint h,int command)=>Window.Post(command);
        static bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags)=>Window.Move(new(x,y,w,height));
    }
}
namespace System.Windows.Forms{
    sealed record Screen(Rectangle WorkingArea){
        internal static Screen FromRectangle(Rectangle b){
            var r=b.Left+b.Width/2>=1920?Window.Right:Window.Left;
            return new(new Rectangle(r.X,r.Y,r.Width,r.Height-40));
        }
    }
}
