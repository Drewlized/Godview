using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using F=System.Windows.Forms;
namespace DrewOrbit;

// One layered window over the marks. LabelSurface makes it ignore activation and
// lets every click fall through. It is left out of screen captures.
internal sealed class TeachOverlay:LabelSurface{
    internal const int Lifetime=10*60*1000;
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(nint h,int index);
    static nint shown;
    // Drawings are see-through and not in captures, so they do not cover a window.
    internal static bool Owns(nint window)=>window!=0 && window==Volatile.Read(ref shown);

    readonly Bitmap image;
    readonly Rectangle extent;
    readonly long until=Environment.TickCount64+Lifetime;
    internal TeachOverlay(IReadOnlyList<TeachShape> shapes,Rectangle visible,double scale){
        extent=TeachLayout.Extent(shapes,visible,scale);
        if(extent.Width<1 || extent.Height<1 || (long)extent.Width*extent.Height>48000000)
            throw new InvalidOperationException("That drawing does not fit on this window.");
        image=PaintMarks(shapes,extent,scale);
    }
    internal bool Expired=>Environment.TickCount64>=until;
    internal void Present(){
        if(Visible)return;
        Volatile.Write(ref shown,Handle);
        ShowLayer(image,extent.Location,(int)Math.Clamp(until-Environment.TickCount64,300,Lifetime),false,extent);
        // Never leave a window up that could take the person's clicks.
        if(!ClickThrough()){Close();throw new InvalidOperationException("I couldn’t keep the drawing out of your way, so I removed it.");}
    }
    bool ClickThrough(){
        const int required=0x20|0x80000|0x08000000; // Transparent, layered, never activated.
        if((Style(Handle,-20)&required)!=required)return false;
        for(int i=1;i<6;i++)for(int j=1;j<6;j++)
            if(WindowFromPoint(new Point(extent.Left+extent.Width*i/6,extent.Top+extent.Height*j/6))==Handle)return false;
        return true;
    }
    protected override void WndProc(ref F.Message m){
        if(m.Msg==0x84){m.Result=-1;return;} // Hit test: not here.
        if(m.Msg==0x21){m.Result=3;return;}  // Mouse activation: never.
        base.WndProc(ref m);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            if(IsHandleCreated)Interlocked.CompareExchange(ref shown,0,Handle);
            image.Dispose();
        }
        base.Dispose(disposing);
    }

    internal static Color Ink(string name)=>name switch{
        "red"=>Color.FromArgb(255,82,82),"yellow"=>Color.Gold,"white"=>Color.White,"blue"=>Color.DeepSkyBlue,
        "green"=>Color.FromArgb(80,240,120),"orange"=>Color.Orange,"pink"=>Color.HotPink,_=>Color.FromArgb(85,239,254)};
    static Bitmap Label(string text,double scale,Color ink)=>Render(text,(int)Math.Round(18*scale),ink,false,(int)Math.Round(340*scale));
    internal static Size Measure(string text,double scale){using var label=Label(text,scale,Color.White);return label.Size;}
    internal static Bitmap PaintMarks(IReadOnlyList<TeachShape> shapes,Rectangle extent,double scale){
        var image=new Bitmap(extent.Width,extent.Height,PixelFormat.Format32bppPArgb);
        try{
            using var g=Graphics.FromImage(image);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(-extent.Left,-extent.Top);
            foreach(var shape in shapes){
                using var shadow=new Pen(Color.FromArgb(190,8,12,24),(float)(8*scale)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
                using var pen=new Pen(Ink(shape.Color),(float)(4*scale)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
                foreach(var p in new[]{shadow,pen}){
                    var r=Rectangle.Inflate(shape.Area,-(int)Math.Ceiling(4*scale),-(int)Math.Ceiling(4*scale));
                    if(shape.Kind=="circle" && r.Width>0 && r.Height>0)g.DrawEllipse(p,r);
                    if(shape.Kind=="box" && r.Width>0 && r.Height>0)g.DrawRectangle(p,r);
                    if(shape.Kind=="path")g.DrawCurve(p,shape.Line,.5f);
                    if(shape.Kind is "line" or "arrow")g.DrawLine(p,shape.Line[0],shape.Line[1]);
                    if(shape.Kind=="arrow"){
                        var (a,tip)=(shape.Line[0],shape.Line[1]);
                        double angle=Math.Atan2(tip.Y-a.Y,tip.X-a.X),size=15*scale;
                        PointF Wing(double turn)=>new((float)(tip.X-size*Math.Cos(angle+turn)),(float)(tip.Y-size*Math.Sin(angle+turn)));
                        g.DrawLines(p,new[]{Wing(.5),(PointF)tip,Wing(-.5)});
                    }
                }
            }
            foreach(var shape in shapes.Where(s=>!s.Plate.IsEmpty)){
                using var label=Label(shape.Caption,scale,Ink(shape.Color));
                g.DrawImage(label,new Rectangle(shape.Plate.Location,label.Size));
            }
            return image;
        }catch{image.Dispose();throw;}
    }
}
