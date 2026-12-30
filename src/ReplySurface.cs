using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using F=System.Windows.Forms;

namespace DrewOrbit;

// A see-through window that never takes a click or the focus. LabelSurface leaves
// it out of screen copies before it is first shown.
internal class ReplySurface:LabelSurface{
    internal bool Frame(Bitmap image,Point where){DropGlyph();return ShowGlyph(image,where);}
    internal bool Frame(ReplyCanvas image,Point where,Rectangle? dirty,double alpha)=>ShowPicture(image.Dc,image.Size,where,dirty,(byte)Math.Round(255*Math.Clamp(alpha,0,1)));
    protected override void WndProc(ref F.Message m){
        if(m.Msg==0x84){m.Result=-1;return;} // Hit test: not here.
        if(m.Msg==0x21){m.Result=3;return;}  // Mouse activation: never.
        base.WndProc(ref m);
    }
}
// The small X. It is the only part that takes a click, and it is only there while
// the pointer rests on the reply. It never takes the focus.
internal sealed class ReplyClose:LabelSurface{
    internal event Action? Pressed;
    protected override F.CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle&=~0x20;return c;}}
    internal bool Frame(Bitmap image,Point where)=>ShowGlyph(image,where);
    protected override void WndProc(ref F.Message m){
        if(m.Msg==0x21){m.Result=3;return;}
        if(m.Msg==0x202){Pressed?.Invoke();return;}
        base.WndProc(ref m);
    }
}

// Paints what ReplyMotion and ReplyTrip describe, in the chosen look.
internal sealed class ReplyPaint:IDisposable{
    readonly (uint[] Pixels,int Width)[] lines; // One picture for each line of text.
    readonly int[] full;
    ReplyCanvas? canvas;
    double painted=double.NaN;
    readonly double em;
    readonly ReplyLook look;
    readonly int edge; // Space around the letters in a line's picture.
    internal readonly int Soft;
    internal ReplyPaint(ReplyText.Row[] rows,double scale,ReplyLook look){
        this.look=look;em=ReplyStyle.Font*scale;edge=(int)Math.Ceiling(em*.55);Soft=(int)Math.Ceiling(em*.8);
        int tall=ReplyStyle.RowHeight(em)+2*edge;
        using var font=Font(scale);using var format=Format();
        lines=rows.Select(row=>{
            using var image=new Bitmap(Math.Max(1,(int)Math.Ceiling(row.Width))+2*edge,tall,PixelFormat.Format32bppPArgb);
            using var g=Graphics.FromImage(image);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            // The letters stand on the edge of a pixel. That keeps them sharp.
            var face=font.FontFamily;
            float y=edge+ReplyStyle.Baseline(em)-font.Size*face.GetCellAscent(font.Style)/face.GetEmHeight(font.Style);
            using(var path=new GraphicsPath()){
                path.AddString(row.Text,font.FontFamily,(int)font.Style,font.Size,new PointF(edge,y),format);
                if(look.Halo.A>0){
                    // A soft glow, and a firm edge inside it.
                    foreach(var (wide,alpha) in new[]{(.82,16),(.66,26),(.52,40),(.38,70)})Outline(g,path,Color.FromArgb(alpha,look.Halo),wide);
                    Outline(g,path,look.Halo,.19);
                }
                using var ink=new SolidBrush(look.Text);g.FillPath(ink,path);
            }
            g.Flush(FlushIntention.Sync);
            var pixels=new uint[image.Width*image.Height];
            var data=image.LockBits(new(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try{for(int i=0;i<image.Height;i++)System.Runtime.InteropServices.Marshal.Copy(data.Scan0+i*data.Stride,(int[])(object)pixels,i*image.Width,image.Width);}
            finally{image.UnlockBits(data);}
            return (pixels,image.Width);
        }).ToArray();
        full=new int[lines.Length==0?0:lines.Max(l=>l.Width)];Array.Fill(full,256);
    }
    void Outline(Graphics g,GraphicsPath path,Color color,double wide){using var pen=new Pen(color,(float)(wide*em)){LineJoin=LineJoin.Round};g.DrawPath(pen,path);}
    static Font Font(double scale)=>new(ReplyStyle.Face,(float)(ReplyStyle.Font*scale),FontStyle.Regular,GraphicsUnit.Pixel);
    static StringFormat Format()=>new(StringFormat.GenericTypographic){FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoClip};
    internal static T Measured<T>(double scale,Func<Func<string,double>,T> use){
        using var sample=new Bitmap(1,1);using var g=Graphics.FromImage(sample);using var font=Font(scale);using var format=Format();
        g.TextRenderingHint=TextRenderingHint.AntiAlias;
        return use(t=>g.MeasureString(t,font,int.MaxValue,format).Width);
    }
    internal static Size Room(ReplyMotion m)=>new((int)Math.Ceiling(m.Size.Width+m.Room),(int)Math.Ceiling(m.Size.Height));
    internal Bitmap Frame(ReplyMotion m,double t){Paint(m,t);return new(canvas!.Image);}
    internal ReplyCanvas Canvas=>canvas!;
    // Brings the page's picture to this moment. Returns the part that is new.
    internal Rectangle Paint(ReplyMotion m,double t){
        var size=Room(m)+new Size(2*Soft,2*Soft);
        if(canvas==null || canvas.Size!=size){canvas?.Dispose();canvas=null;canvas=new(size);painted=double.NaN;}
        var now=m.At(t);int from=0,to=size.Height;
        if(!double.IsNaN(painted)){
            if(painted==t)return Rectangle.Empty;
            var was=m.At(painted);
            // Finished lines stay as they are, unless the plate behind them changes too.
            if(now.Wiped==0 && was.Wiped==0 && t>painted && painted>=m.Begins && (look.Plate.A==0 || now.Plate.Width==was.Plate.Width)){
                double row=m.Text(1).Y-m.Text(0).Y,high=m.Text(m.Unwritten(painted)).Y-edge-(look.Plate.A>0?row:0);
                foreach(double moment in new[]{t,painted})
                    for(int i=0;i<=look.Tail;i++)high=Math.Min(high,m.Dot(Math.Max(0,moment-i*ReplyStyle.TailStep)).Y-Math.Max(m.Radius*1.4,Math.Max(now.Radius,was.Radius)+1)-look.Rim*em-2);
                from=Math.Clamp((int)Math.Floor(high)+Soft,0,to);
            }
        }
        painted=double.NaN; // Until it is finished.
        canvas.Clear(from,to);
        using(var g=Graphics.FromImage(canvas.Image)){
            g.SetClip(new Rectangle(0,from,size.Width,to-from));
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(Soft,Soft);
            if(look.Plate.A>0 && now.Plate.Width>1 && now.Plate.Height>1){
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                using var path=Round(now.Plate,(float)Math.Min(Math.Min(now.Plate.Width,now.Plate.Height)/2,look.Corner*em));
                using var fill=new SolidBrush(look.Plate);
                if(now.Neck>0)Neck(g,fill,now);
                g.FillPath(fill,path);
                g.PixelOffsetMode=PixelOffsetMode.Default;
            }
            g.Flush(FlushIntention.Sync);
            for(int i=0;i<lines.Length;i++)Line(m,i,t,from,to);
            if(now.Radius>.5){
                for(int i=look.Tail;i>0;i--){
                    var was=m.Dot(Math.Max(0,t-i*ReplyStyle.TailStep));double k=1-i/(look.Tail+1d);
                    if(ReplyTrip.Distance(was,now.Circle)>.1*em)Dot(g,was,now.Radius*k,k*.55);
                }
                // The light center keeps its size while the dark ring around it opens.
                Circle(g,new(now.Circle,now.Radius/m.Radius,0,0),look.Slides?now.Core*m.Radius/now.Radius:now.Core);
            }
            g.Flush(FlushIntention.Sync);
        }
        if(now.Wiped>0)Wipe(now.Wiped);
        painted=t;
        return new(0,from,size.Width,to-from);
    }
    // Everything left of the edge is gone.
    internal void Wipe(double part){
        int clear=(int)Math.Clamp(canvas!.Size.Width*part,0,canvas.Size.Width);
        for(int y=0;y<canvas.Size.Height;y++)canvas.Pixels.Slice(y*canvas.Size.Width,clear).Clear();
        painted=double.NaN;
    }
    // The link between the plate and the circle that slides out of it.
    void Neck(Graphics g,Brush fill,ReplyMotion.Frame now){
        double part=1-now.Neck;
        float cx=now.Circle.X,cy=now.Circle.Y,from=now.Plate.Right-(float)(.2*em),middle=(now.Plate.Right+cx)/2;
        float thin=(float)(.36*em*now.Neck),wide=(float)(Math.Min(now.Plate.Height/2,look.Corner*em)*.62*(1-.75*part)),near=(float)(look.Circle*em/2*.85*(1-.6*part));
        using var path=new GraphicsPath();
        // A curve with one handle, written as one with two.
        void Curve(float x0,float y0,float x1,float y1,float x2,float y2)=>path.AddBezier(x0,y0,x0+(x1-x0)*2/3,y0+(y1-y0)*2/3,x2+(x1-x2)*2/3,y2+(y1-y2)*2/3,x2,y2);
        Curve(from,cy-wide,middle,cy-thin,cx,cy-near);
        path.AddLine(cx,cy-near,cx,cy+near);
        Curve(cx,cy+near,middle,cy+thin,from,cy+wide);
        path.CloseFigure();g.FillPath(fill,path);
    }
    void Line(ReplyMotion m,int i,double t,int from,int to){
        var at=Point.Round(m.Text(i))+new Size(Soft-edge,Soft-edge);var (pixels,width)=lines[i];
        if(at.Y+pixels.Length/width<=from || m.Ink(i,0,t)<=.004)return;
        ReadOnlySpan<int> level=full;
        if(m.Ink(i,1,t)<.996){
            // Every column fades in by itself, so the letters come up evenly.
            var some=new int[width];double across=Math.Max(1,width-2*edge);
            for(int x=0;x<width;x++)some[x]=(int)Math.Round(256*m.Ink(i,Math.Clamp((x-edge+.5)/across,0,1),t));
            level=some;
        }
        ReplyBlend.Put(canvas!.Pixels,canvas.Size.Width,from,to,pixels,width,at,level);
    }
    void Dot(Graphics g,PointF c,double radius,double alpha){
        using var b=new SolidBrush(Color.FromArgb((int)(255*alpha),look.Dot));
        g.FillEllipse(b,(float)(c.X-radius),(float)(c.Y-radius),(float)(2*radius),(float)(2*radius));
    }
    void Circle(Graphics g,ReplyTrip.Dot dot,double core){
        double full=look.Circle*em/2,r=full*dot.Size,rim=look.Rim*em*dot.Size;
        var state=g.Save();
        g.TranslateTransform(dot.At.X,dot.At.Y);
        if(dot.Stretch>.01){g.RotateTransform((float)(dot.Angle*180/Math.PI));g.ScaleTransform((float)(1+dot.Stretch),(float)(1-dot.Stretch*.6));}
        void Fill(Color c,double radius){using var b=new SolidBrush(c);g.FillEllipse(b,(float)-radius,(float)-radius,(float)(2*radius),(float)(2*radius));}
        if(rim>0)Fill(Color.White,r+rim);Fill(look.Dot,r);if(core>.5)Fill(look.Center,core/2*dot.Size);
        g.Restore(state);
    }
    // The circle on its way, with its tail. Returns the picture and its corner on the screen.
    internal (Bitmap Image,Point At) Moving(ReplyTrip trip,double t){
        var now=trip.At(t);double r=look.Circle*em/2;
        var tail=Enumerable.Range(1,look.Tail).Select(i=>(At:trip.At(Math.Max(0,t-i*ReplyStyle.TailStep)).At,K:1-i/(look.Tail+1d)))
            .Where(p=>ReplyTrip.Distance(p.At,now.At)>.1*em).Reverse().ToArray();
        var box=Around(tail.Select(p=>p.At).Append(now.At),2.2*r+.3*em);
        var image=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(-box.X,-box.Y);
        foreach(var p in tail)Dot(g,p.At,r*p.K,p.K*.55);
        // Without a rim it travels as a plain dark circle and opens where it writes.
        Circle(g,now,look.Slides?0:look.Core*em);
        return(image,box.Location);
    }
    internal (Bitmap Image,Point At) Still(PointF middle){
        var box=Around([middle],1.2*look.Circle*em);
        var image=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(-box.X,-box.Y);
        Circle(g,new(middle,1,0,0),look.Core*em);
        return(image,box.Location);
    }
    static Rectangle Around(IEnumerable<PointF> points,double room){
        var all=points.ToArray();
        return Rectangle.FromLTRB((int)Math.Floor(all.Min(p=>p.X)-room),(int)Math.Floor(all.Min(p=>p.Y)-room),(int)Math.Ceiling(all.Max(p=>p.X)+room),(int)Math.Ceiling(all.Max(p=>p.Y)+room));
    }
    // The ring and arrow, as far as they are drawn.
    internal Rectangle MarksBox(ReplyTrip trip)=>Around(trip.Arrow.Concat(trip.Ring).Concat(trip.Head.SelectMany(h=>h)),em*.5);
    internal Bitmap Marks(ReplyTrip trip,Rectangle box,double t){
        var image=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(-box.X,-box.Y);
        var strokes=new[]{ReplyTrip.Upto(trip.Arrow,trip.ArrowPart(t)),ReplyTrip.Upto(trip.Ring,trip.RingPart(t))}.Concat(trip.Head.Select(h=>ReplyTrip.Upto(h,trip.HeadPart(t)))).Where(s=>s.Length>1).ToArray();
        foreach(var (color,wide) in new[]{(Color.White,look.Line+.18),(look.Stroke,look.Line)}){
            using var pen=new Pen(color,(float)(wide*em)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
            foreach(var s in strokes)g.DrawLines(pen,s);
        }
        return image;
    }
    internal static Bitmap Faded(Bitmap image,double alpha){
        var faded=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(faded);using var fade=new ImageAttributes();
        fade.SetColorMatrix(new ColorMatrix{Matrix33=(float)Math.Clamp(alpha,0,1)});
        g.DrawImage(image,new Rectangle(0,0,image.Width,image.Height),0,0,image.Width,image.Height,GraphicsUnit.Pixel,fade);
        return faded;
    }
    internal static Bitmap Cross(double scale){
        int s=(int)Math.Round(24*scale);
        var b=new Bitmap(s,s,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(b);g.SmoothingMode=SmoothingMode.AntiAlias;
        using var rim=new SolidBrush(Color.White);g.FillEllipse(rim,0,0,s-1,s-1);
        using var fill=new SolidBrush(ReplyStyle.Dark);g.FillEllipse(fill,(float)(2*scale),(float)(2*scale),(float)(s-1-4*scale),(float)(s-1-4*scale));
        using var pen=new Pen(Color.White,(float)(1.8*scale)){StartCap=LineCap.Round,EndCap=LineCap.Round};
        float a=s*.35f,z=s*.63f;g.DrawLine(pen,a,a,z,z);g.DrawLine(pen,a,z,z,a);
        return b;
    }
    static GraphicsPath Round(RectangleF r,float radius){
        float d=Math.Max(1,radius*2);var p=new GraphicsPath();
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    public void Dispose(){canvas?.Dispose();canvas=null;}
}
