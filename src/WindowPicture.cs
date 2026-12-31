using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// A program that was not made for display scaling draws itself small, and Windows enlarges it on the screen.
// Asked for its picture, it still draws small, into one corner. This gives the size it draws in, so that the
// picture can be enlarged to what the person sees, and a place in the picture is the same place in the window.
internal static class WindowPicture{
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint h,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint monitor,int kind,out uint x,out uint y);
    // Equal to the size on the screen for almost every program.
    internal static Size Drawn(nint h,Size seen){
        uint own=GetDpiForWindow(h);
        return own!=0 && GetDpiForMonitor(MonitorFromWindow(h,2),0,out uint shown,out _)==0?Drawn(seen,own,shown):seen;
    }
    internal static Size Drawn(Size seen,uint own,uint shown)=>own==shown || own==0 || shown==0?seen:
        new(Math.Max(1,(int)Math.Round((double)seen.Width*own/shown)),Math.Max(1,(int)Math.Round((double)seen.Height*own/shown)));
    internal static void Enlarge(Bitmap small,Bitmap seen){
        using var g=Graphics.FromImage(seen);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(small,new Rectangle(Point.Empty,seen.Size),new Rectangle(Point.Empty,small.Size),GraphicsUnit.Pixel);
    }
}
