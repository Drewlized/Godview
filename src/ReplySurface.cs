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
    // About a letter: where it is in its line's picture, and when it comes.
    readonly record struct Part(int Left,int Width,double Start);
    readonly Bitmap[] lines;
    readonly Part[][] parts;
    readonly double em;
    readonly ReplyLook look;
    readonly int edge; // Space around the letters in a line's picture.
    internal readonly int Soft;
    internal ReplyPaint(ReplyText.Row[] rows,double scale,ReplyLook look){
        this.look=look;em=ReplyStyle.Font*scale;edge=(int)Math.Ceiling(em*.55);Soft=(int)Math.Ceiling(em*.8);
        int tall=(int)Math.Ceiling(ReplyStyle.Row*em)+2*edge;
        using var font=Font(scale);using var format=Format();
        parts=new Part[rows.Length][];
        lines=rows.Select((row,n)=>{
            var image=new Bitmap(Math.Max(1,(int)Math.Ceiling(row.Width))+2*edge,tall,PixelFormat.Format32bppPArgb);
            using var g=Graphics.FromImage(image);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.TextRenderingHint=TextRenderingHint.AntiAlias;
            float y=edge+(float)((ReplyStyle.Row*em-font.GetHeight(g))/2);
            using(var path=new GraphicsPath()){
                path.AddString(row.Text,font.FontFamily,(int)font.Style,font.Size,new PointF(edge,y),format);
                if(look.Halo.A>0){
                    // A soft glow, and a firm edge inside it.
                    foreach(var (wide,alpha) in new[]{(.82,16),(.66,26),(.52,40),(.38,70)})Outline(g,path,Color.FromArgb(alpha,look.Halo),wide);
                    Outline(g,path,look.Halo,.19);
                }
                using var ink=new SolidBrush(look.Text);g.FillPath(ink,path);
            }
            const int slices=64;int across=image.Width-2*edge;
            parts[n]=Enumerable.Range(0,slices).Select(k=>{int l=across*k/slices;return new Part(edge+l,across*(k+1)/slices-l,(k+.5)/slices);}).Where(p=>p.Width>0).ToArray();
            // The first and last part carry the soft edge at the ends.
            if(parts[n].Length>0){
                parts[n][0]=parts[n][0] with{Left=0,Width=parts[n][0].Width+edge};
                var last=parts[n][^1];parts[n][^1]=last with{Width=image.Width-last.Left};
            }
            return image;
        }).ToArray();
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
    internal Bitmap Frame(ReplyMotion m,double t){
        var size=Room(m);
        var image=new Bitmap(size.Width+2*Soft,size.Height+2*Soft,PixelFormat.Format32bppPArgb);
        try{
            var now=m.At(t);
            using var g=Graphics.FromImage(image);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(Soft,Soft);
            if(look.Plate.A>0 && now.Plate.Width>1 && now.Plate.Height>1){
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                using var path=Round(now.Plate,(float)Math.Min(Math.Min(now.Plate.Width,now.Plate.Height)/2,look.Corner*em));
                using var fill=new SolidBrush(look.Plate);
                if(now.Neck>0)Neck(g,fill,now);
                g.FillPath(fill,path);
                g.PixelOffsetMode=PixelOffsetMode.Default;
            }
            for(int i=0;i<lines.Length;i++)Line(g,m,i,t);
            if(now.Radius>.5){
                for(int i=look.Tail;i>0;i--){
                    var was=m.Dot(Math.Max(0,t-i*ReplyStyle.TailStep));double k=1-i/(look.Tail+1d);
                    if(ReplyTrip.Distance(was,now.Circle)>.1*em)Dot(g,was,now.Radius*k,k*.55);
                }
                Circle(g,new(now.Circle,now.Radius/m.Radius,0,0),now.Core);
            }
            if(now.Wiped>0)Wipe(image,now.Wiped);
            return image;
        }catch{image.Dispose();throw;}
    }
    // The link between the plate and the circle that slides out of it.
    void Neck(Graphics g,Brush fill,ReplyMotion.Frame now){
        float r=(float)now.Radius,cx=now.Circle.X,cy=now.Circle.Y,from=now.Plate.Right-r*.6f;
        if(cx-r<=from)return;
        float thick=(float)(r*.57*now.Neck),middle=(from+cx)/2;
        using var path=new GraphicsPath();
        path.AddBezier(from,cy-r*.95f,middle,cy-thick,middle,cy-thick,cx,cy-r*.85f);
        path.AddLine(cx,cy-r*.85f,cx,cy+r*.85f);
        path.AddBezier(cx,cy+r*.85f,middle,cy+thick,middle,cy+thick,from,cy+r*.95f);
        path.CloseFigure();g.FillPath(fill,path);
    }
    void Line(Graphics g,ReplyMotion m,int i,double t){
        var at=Point.Round(m.Text(i));var image=lines[i];
        for(int k=0;k<parts[i].Length;){
            var part=parts[i][k];double ink=m.Ink(i,part.Start,t);int width=part.Width,to=k+1;
            // Neighbours that look the same are drawn at once.
            while(to<parts[i].Length && Math.Abs(m.Ink(i,parts[i][to].Start,t)-ink)<.004)width+=parts[i][to++].Width;
            if(ink>.004){
                using var fade=ink>.996?null:new ImageAttributes();
                fade?.SetColorMatrix(new ColorMatrix{Matrix33=(float)ink});
                float x=at.X-edge+part.Left,y=at.Y-edge;
                g.DrawImage(image,[new(x,y),new(x+width,y),new(x,y+image.Height)],new RectangleF(part.Left,0,width,image.Height),GraphicsUnit.Pixel,fade);
            }
            k=to;
        }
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
        Circle(g,now,look.Core*em);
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
    // Everything left of the edge is gone.
    internal static void Wipe(Bitmap image,double part){
        int clear=(int)Math.Clamp(image.Width*part,0,image.Width);if(clear==0)return;
        using var g=Graphics.FromImage(image);g.CompositingMode=CompositingMode.SourceCopy;g.FillRectangle(Brushes.Transparent,0,0,clear,image.Height);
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
    public void Dispose(){foreach(var b in lines)b.Dispose();}
}
