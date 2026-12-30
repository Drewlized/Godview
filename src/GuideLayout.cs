using System;
using System.Drawing;
namespace DrewOrbit;

internal static class GuideLayout{
    internal static Rectangle Frame(Point target,Rectangle work,Rectangle display){
        // Taskbar controls can be outside the work area. Never shift the target.
        if(!display.Contains(target))return Rectangle.Empty;
        var area=Rectangle.Intersect(work,display);
        if(!area.Contains(target))area=display;
        int w=Math.Min(450,area.Width),h=Math.Min(200,area.Height);
        if(w<120 || h<160)return Rectangle.Empty;
        return new(Math.Clamp(target.X-w/2,area.Left,area.Right-w),
            Math.Clamp(target.Y-h/2,area.Top,area.Bottom-h),w,h);
    }

    internal static Rectangle Plate(Point tip,Size frame){
        int width=Math.Min(264,frame.Width-12);
        int x=Math.Clamp(tip.X-width/2,6,frame.Width-width-6);
        return new(x,tip.Y>=frame.Height/2?10:frame.Height-52,width,40);
    }
}
