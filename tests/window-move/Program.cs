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
Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed==0?0:1;

static class Window{
    internal static readonly Rectangle Left=new(0,0,1920,1080),Right=new(1920,0,1920,1080);
    internal static Rectangle Box;
    internal static double Scale;
    internal static int FailBounds,Moves;
    static int reads,delay;
    static bool maximized;
    static readonly List<(long due,int command)> queue=new();
    internal static void Start(bool maximized,int restoreDelayMs=10,double scale=1){
        Window.maximized=maximized;delay=restoreDelayMs;Scale=scale;FailBounds=0;reads=0;Moves=0;queue.Clear();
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
    internal static Rectangle Read()=>++reads==FailBounds?throw new InvalidOperationException("Window not available."):Box;
    internal static bool Move(Rectangle to){
        bool crosses=Right.Contains(to.Location)!=Right.Contains(Box.Location);
        Box=to;Moves++;
        // The app accepts the size Windows suggests for the new scaling.
        if(crosses)Box.Size=new((int)(to.Width*Scale),(int)(to.Height*Scale));
        return true;
    }
}
namespace DrewOrbit{
    public static partial class Desktop{
        static bool Viewable(nint h)=>true;
        static bool Candidate(nint h)=>true;
        static uint Check(nint h)=>1;
        static string ProcessName(uint pid)=>"fixture";
        static Rectangle Bounds(nint h)=>Window.Read();
        static Monitor[] Monitors()=>[new(1,"LEFT",Window.Left,true),new(2,"RIGHT",Window.Right,false)];
        static Monitor? SelectMonitor(string q,Monitor[] all,Monitor? current)=>all[1];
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
