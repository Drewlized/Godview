using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Automation;

namespace DrewOrbit;

// Chrome shows a link's address and tab previews in small windows of its own that ignore
// the mouse. One over the middle of a control is no reason to give up while another part
// of that control is free. The free part still has to pass every ordinary check.
public static partial class Desktop{
    const int BubbleGap=3;
    internal static Point BesideBubble(IntPtr h,AutomationElement control,Point point){
        var top=GetAncestor(WindowFromPoint(point),2);
        if(top==h || top==IntPtr.Zero || !Browser(h) || !PopupOf(h,top) || (NativeStyle(top,-20)&0x20)==0)return point;
        var name=new StringBuilder(80);
        GetClassName(top,name,name.Capacity);
        if(!name.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return point;
        var box=control.Current.BoundingRectangle;
        if(box.IsEmpty)return point;
        var area=Rectangle.FromLTRB((int)Math.Ceiling(box.Left),(int)Math.Ceiling(box.Top),(int)Math.Floor(box.Right),(int)Math.Floor(box.Bottom));
        foreach(var free in FreeParts(area,Bounds(top)))
            if(GetAncestor(WindowFromPoint(free),2)==h && Receives(control,free))return free;
        return point; // Fully covered, so the usual check refuses it.
    }
    // The middle of each part left over around the bubble, largest first.
    internal static IEnumerable<Point> FreeParts(Rectangle control,Rectangle bubble){
        bubble.Inflate(BubbleGap,BubbleGap);
        var parts=new List<Rectangle>{
            Rectangle.FromLTRB(control.Left,control.Top,control.Right,Math.Min(control.Bottom,bubble.Top)),
            Rectangle.FromLTRB(control.Left,Math.Max(control.Top,bubble.Bottom),control.Right,control.Bottom),
            Rectangle.FromLTRB(control.Left,control.Top,Math.Min(control.Right,bubble.Left),control.Bottom),
            Rectangle.FromLTRB(Math.Max(control.Left,bubble.Right),control.Top,control.Right,control.Bottom)};
        parts.RemoveAll(p=>p.Width<6 || p.Height<6);
        parts.Sort((a,b)=>((long)b.Width*b.Height).CompareTo((long)a.Width*a.Height));
        foreach(var part in parts)yield return new(part.Left+part.Width/2,part.Top+part.Height/2);
    }
}
