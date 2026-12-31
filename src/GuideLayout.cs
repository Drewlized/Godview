using System;
using System.Drawing;
namespace DrewOrbit;

internal static class GuideLayout{
    // Sizes are for 100% scaling and grow with the display's scale.
    internal static int At(double scale,int size)=>(int)Math.Round(size*scale);
    internal static Rectangle Frame(Point target,Rectangle work,Rectangle display,double scale=1){
        // Taskbar controls can be outside the work area. Never shift the target.
        if(!display.Contains(target))return Rectangle.Empty;
        var area=Rectangle.Intersect(work,display);
        if(!area.Contains(target))area=display;
        int w=Math.Min(At(scale,450),area.Width),h=Math.Min(At(scale,200),area.Height);
        if(w<At(scale,120) || h<At(scale,160))return Rectangle.Empty;
        return new(Math.Clamp(target.X-w/2,area.Left,area.Right-w),
            Math.Clamp(target.Y-h/2,area.Top,area.Bottom-h),w,h);
    }

    internal static Rectangle Plate(Point tip,Size frame,double scale=1){
        int S(int size)=>At(scale,size);
        int width=Math.Min(S(264),frame.Width-S(12));
        int x=Math.Clamp(tip.X-width/2,S(6),frame.Width-width-S(6));
        return new(x,tip.Y>=frame.Height/2?S(10):frame.Height-S(52),width,S(40));
    }
}
