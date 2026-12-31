using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace DrewOrbit;

public static partial class Desktop
{
    [StructLayout(LayoutKind.Sequential)] struct Edges{internal int Left,Top,Right,Bottom;}
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int VisibleEdges(nint h,int attribute,out Edges value,int length);

    /// <summary>Puts a window on the left or right half of the display it is on, and checks that it is there.</summary>
    internal static string HalfWindow(nint h,bool left,CancellationToken ct)
    {
        if(h==0 || !Viewable(h) || !Candidate(h))return "I don’t see a window to move.";
        string process=ProcessName(Check(h));
        var work=System.Windows.Forms.Screen.FromHandle(h).WorkingArea;
        var goal=Half(work,left);
        ct.ThrowIfCancellationRequested();
        if(IsZoomed(h)){
            ShowWindowAsync(h,9);
            if(!SpinWait.SpinUntil(()=>!IsZoomed(h),700))return "Windows didn’t let me move that window.";
            ct.WaitHandle.WaitOne(120);ct.ThrowIfCancellationRequested();
        }
        // A window has an unseen edge for the mouse. What is seen has to fill the half.
        var whole=Bounds(h);
        var place=VisibleEdges(h,9,out var seen,Marshal.SizeOf<Edges>())==0?
            Around(goal,whole,Rectangle.FromLTRB(seen.Left,seen.Top,seen.Right,seen.Bottom)):goal;
        if(ProcessName(Check(h))!=process || !SetWindowPos(h,0,place.X,place.Y,place.Width,place.Height,0x14))return "Windows didn’t let me move that window.";
        string side=left?"left":"right";
        return SpinWait.SpinUntil(()=>{ct.ThrowIfCancellationRequested();return Math.Abs(Bounds(h).X-place.X)<=2 && Math.Abs(Bounds(h).Width-place.Width)<=2;},900)?$"It’s on the {side} half.":
            // Some windows have a smallest size.
            Math.Abs(Bounds(h).X-place.X)<=2?$"It’s on the {side}, but it can’t get that narrow.":"I couldn’t verify the new position.";
    }
    internal static Rectangle Half(Rectangle work,bool left)=>left?new(work.X,work.Y,work.Width/2,work.Height):new(work.X+work.Width/2,work.Y,work.Width-work.Width/2,work.Height);
    internal static Rectangle Around(Rectangle goal,Rectangle whole,Rectangle seen)
    {
        int l=seen.Left-whole.Left,t=seen.Top-whole.Top,r=whole.Right-seen.Right,b=whole.Bottom-seen.Bottom;
        // Numbers that make no sense for an edge are left out.
        return l is <0 or >40 || t is <0 or >40 || r is <0 or >40 || b is <0 or >40?goal:Rectangle.FromLTRB(goal.Left-l,goal.Top-t,goal.Right+r,goal.Bottom+b);
    }
}
