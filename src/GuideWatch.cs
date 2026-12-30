using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace DrewOrbit;

// Runs on worker threads. A slow app only delays the next look.
internal sealed class GuideWatch{
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h,uint flag);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint process);
    readonly Point tip;
    readonly AutomationElement? item;
    readonly GuidePlace start;
    GuideWatch(Point p){
        tip=p;
        var window=Window(p);
        if(window==null)return;
        var box=Rectangle.Empty;
        try{item=AutomationElement.FromPoint(new(p.X,p.Y));box=Edges(item);}catch(Exception){item=null;}
        if(box.IsEmpty)item=null;
        start=window.Value with{Item=box};
    }
    // Null when nothing is there to follow. The arrow then keeps its usual time limit.
    internal static GuideWatch? Begin(Point tip){var watch=new GuideWatch(tip);return watch.start.Window==0?null:watch;}
    internal bool Moved(){
        var now=Window(tip);
        if(now is {} here && item!=null){
            // Any failure means the item is gone, or that it can no longer be vouched for.
            try{now=here with{Item=item.Current.IsOffscreen?Rectangle.Empty:Edges(item)};}catch(Exception){return true;}
        }
        return start.Moved(now);
    }
    static Rectangle Edges(AutomationElement e){
        var r=e.Current.BoundingRectangle;
        return r.IsEmpty || double.IsInfinity(r.Width) || r.Width<1 || r.Height<1?Rectangle.Empty:
            Rectangle.FromLTRB((int)r.Left,(int)r.Top,(int)r.Right,(int)r.Bottom);
    }
    static GuidePlace? Window(Point p){
        nint h=GetAncestor(WindowFromPoint(p),2);
        if(h==0 || IsIconic(h) || !GetWindowRect(h,out var r))return null;
        GetWindowThreadProcessId(h,out uint process);
        return new(h,process,Rectangle.FromLTRB(r.L,r.T,r.R,r.B),Rectangle.Empty);
    }
}
