using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DrewOrbit;

// From one finished text to another. A new size: the circle drags the lower right
// corner. A new look or color: it sweeps across, and the new look is behind it. A
// new place: it carries the text there. Owns both pictures.
internal sealed class ReplyMorph(string kind,Bitmap before,Point was,Bitmap after,Point now,ReplyLook look,double em,Point start):IDisposable{
    // look already carries the chosen speed.
    readonly double pace=look.Travel/Base(look).Travel;
    static ReplyLook Base(ReplyLook look)=>look.Name==ReplyStyle.Ink.Name?ReplyStyle.Ink:ReplyStyle.Trail;
    internal double Time=>pace*(kind=="carry"?ReplyStyle.Carry:kind=="size"?ReplyStyle.Resize:ReplyStyle.Restyle);
    internal (Bitmap Image,Point At,PointF Circle) At(double part){
        double u=ReplyMotion.Ease(part);
        double Mix(double a,double b)=>a+(b-a)*u;
        if(kind=="carry"){
            var way=ReplyTrip.Bend(was,now,look.Arc,u);var at=Point.Round(way);
            return(new Bitmap(after),at,new(at.X+start.X,at.Y+start.Y));
        }
        if(kind=="size"){
            var size=new Size(Math.Max(1,(int)Mix(before.Width,after.Width)),Math.Max(1,(int)Mix(before.Height,after.Height)));
            var at=new Point((int)Mix(was.X,now.X),(int)Mix(was.Y,now.Y));
            var image=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            using var g=Graphics.FromImage(image);g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            // The one that is larger is scaled down, so the letters stay sharp.
            g.DrawImage(after.Width>=before.Width?after:before,new Rectangle(Point.Empty,size));
            return(image,at,new((float)(at.X+size.Width-.8*em),(float)(at.Y+size.Height-.8*em)));
        }
        var box=Rectangle.Union(new(was,before.Size),new(now,after.Size));
        double x=box.Width*u;
        var both=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(both)){
            g.SetClip(new RectangleF(0,0,(float)x,box.Height));g.DrawImage(after,new Rectangle(now.X-box.X,now.Y-box.Y,after.Width,after.Height));
            g.SetClip(new RectangleF((float)x,0,box.Width,box.Height));g.DrawImage(before,new Rectangle(was.X-box.X,was.Y-box.Y,before.Width,before.Height));
        }
        return(both,box.Location,new((float)(box.X+x),box.Y+box.Height/2f));
    }
    public void Dispose(){before.Dispose();after.Dispose();}
}
