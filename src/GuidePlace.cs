using System;
using System.Drawing;

namespace DrewOrbit;

// What the arrow points at: the window under its tip, and the item there when the
// app exposes one. Item is empty when it does not.
internal readonly record struct GuidePlace(nint Window,uint Process,Rectangle Bounds,Rectangle Item){
    // Hover effects can grow a control a little without moving it.
    const int Slack=6;
    internal bool Moved(GuidePlace? later){
        if(later is not {} now)return true;
        // Another window of the same app over the tip is a tooltip or a menu.
        if(now.Window!=Window)return now.Process!=Process;
        if(now.Bounds!=Bounds)return true;
        if(Item.IsEmpty)return false;
        if(now.Item.IsEmpty)return true;
        return Math.Abs(Item.Left+Item.Right-now.Item.Left-now.Item.Right)>2*Slack ||
               Math.Abs(Item.Top+Item.Bottom-now.Item.Top-now.Item.Bottom)>2*Slack;
    }
}
