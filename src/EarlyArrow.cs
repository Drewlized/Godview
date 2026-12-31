using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// The arrow sets off as soon as a place in the picture is known, while the last checks still run. It is only a drawing:
// nothing is pressed here, the real mouse stays where it is, and every check before the click stays the same.
public static partial class Desktop{
    sealed class Lead(Point to){internal readonly Point To=to;internal volatile bool Arrived;}
    static Lead? lead;
    static bool Near(Point a,Point b)=>Math.Abs((long)a.X-b.X)<=3 && Math.Abs((long)a.Y-b.Y)<=3;
    static Point TripStart(Monitor[] layout,Point mouse,Point end){
        lock(pointerLock)return Near(mouse,end)?end:
            lastPointer is Point last && Environment.TickCount64-lastPointerTime<6500 && layout.Any(m=>m.Bounds.Contains(last))?last:Project(layout,mouse);
    }
    internal static void LeadPointer(IntPtr h,int x,int y,CancellationToken token){
        if(!SmallIcon.Together || PointerFeedback==null)return;
        Point to;
        try{to=ImagePoint(Bounds(h),x,y);if(TopAt(to)!=h)return;}catch(Exception){return;}
        var mine=new Lead(to);
        lock(pointerLock){if(lead is {} now && Near(now.To,to))return;lead=mine;}
        _=Task.Run(()=>{
            try{Run(mine,token);}catch(Exception){/* Without it the arrow sets off at the click, as always. */}
            finally{lock(pointerLock)if(lead==mine)lead=null;}
        });
    }
    static void Run(Lead mine,CancellationToken token){
        var layout=Monitors();
        if(!layout.Any(m=>m.Bounds.Contains(mine.To)) || !GetCursorPos(out var mouse))return;
        var watch=new PointerGlide.Watch(mouse,InputHeld());
        var glide=Glide(layout,LabelSurface.ScaleAt,TripStart(layout,mouse,mine.To),mine.To,Pace);
        var clock=Stopwatch.StartNew();Point? previous=null;double shown=-100;
        // It waits at the place for the checks, but not for long. A question or a stop takes over from here.
        while(clock.Elapsed.TotalMilliseconds is var elapsed && elapsed<glide.Duration+glide.Rest+3000){
            // Whoever takes the mouse has the screen. The request itself decides whether that stops it.
            if(token.IsCancellationRequested || watch.Check(GetCursorPos(out var now)?now:null,InputHeld())!=null)return;
            var point=glide.At(elapsed);
            lock(pointerLock){
                if(lead!=mine)return;
                // A resting arrow is drawn again now and then, because it fades by itself.
                if(point!=previous || elapsed-shown>=80){
                    PointerFeedback?.Invoke(point,false,token);
                    lastPointer=point;lastPointerTime=Environment.TickCount64;previous=point;shown=elapsed;
                }
            }
            if(elapsed>=glide.Duration+glide.Rest)mine.Arrived=true;
            token.WaitHandle.WaitOne(8);
        }
    }
    // While a question is open the arrow points at nothing.
    internal static void EndLead(){lock(pointerLock)lead=null;}
    // The trip to the click: is the arrow already on its way there? One that goes elsewhere ends here.
    static bool Leading(Point end){
        lock(pointerLock){
            if(lead is not {} now)return false;
            if(Near(now.To,end) && !now.Arrived)return true;
            lead=null;return false;
        }
    }
}
