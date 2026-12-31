using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using F=System.Windows.Forms;
namespace DrewOrbit;

internal unsafe class LabelSurface:F.Form {
    [StructLayout(LayoutKind.Sequential)] struct Edges{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Layer{public int Size;public nint Target,Position,Extent,Source,Origin;public uint Key;public nint Blend;public uint Flags;public nint Dirty;}
    [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindowIndirect(nint h,ref Layer layer);
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    struct Blend {public byte Op,Flags,Alpha,Format;}
    [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(nint h,nint dest,ref Point position,ref Size size,nint source,ref Point origin,uint key,ref Blend blend,uint flags);
    [DllImport("user32.dll")]static extern bool SetWindowDisplayAffinity(nint h,uint mode);
    [DllImport("gdi32.dll")]static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")]static extern nint SelectObject(nint dc,nint obj);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(nint dc);
    protected override bool ShowWithoutActivation=>true;
    protected override F.CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x080800A8;return c;}}
    // Nothing drawn here may take the keyboard away from the program the person works in. A form with TopMost set
    // takes the focus when WinForms shows it, so the style above says top-most (8) and the property stays off.
    // 0x46 is WM_WINDOWPOSCHANGING, 0x21 WM_MOUSEACTIVATE.
    protected override void WndProc(ref F.Message m){
        if(m.Msg==0x46 && m.LParam!=0){int at=nint.Size*2+16;Marshal.WriteInt32(m.LParam,at,Marshal.ReadInt32(m.LParam,at)|0x10);}
        if(m.Msg==0x21){m.Result=3;return;}
        // Each picture is made for the display it is on. The size Windows suggests for another one would move it.
        if(m.Msg==0x02E0){m.Result=0;return;}
        base.WndProc(ref m);
    }
    internal static bool Reduced;
    /// <summary>Displays with a full-screen game or film. Captions stay off them.</summary>
    internal static Rectangle[] Quiet=[];
    readonly F.Timer pulse=new(){Interval=15};
    nint dc,bits,prior;
    Point location;
    Size extent;
    long start,expires;
    bool transient;
    internal LabelSurface(){
        Text="Godview words"; // Never shown. Always left out of captures.
        AutoScaleMode=F.AutoScaleMode.None;FormBorderStyle=F.FormBorderStyle.None;
        ShowInTaskbar=false;StartPosition=F.FormStartPosition.Manual;
        pulse.Tick+=(_,_)=>{if(!PaintLayer())Hide();};
        VisibleChanged+=(_,_)=>{if(!Visible){pulse.Stop();Free();}};
    }
    internal static Bitmap Render(string text,int size,Color ink,bool underline,int maxWidth,int state=-1){
        using var font=new Font("Segoe UI Semibold",size,FontStyle.Regular,GraphicsUnit.Pixel);
        using var fmt=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisWord};
        using var sample=new Bitmap(1,1);
        using var measure=Graphics.FromImage(sample);
        measure.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        int pad=Math.Max(14,size*3/5),side=state>=0?18:0,inner=Math.Max(32,maxWidth-2*pad-side-12);
        var s=measure.MeasureString(text,font,inner,fmt);
        int w=Math.Min(inner,(int)Math.Ceiling(s.Width)+4)+pad*2+side+12;
        int h=(int)Math.Ceiling(s.Height)+Math.Max(18,size*3/4)+12+(underline?6:0);
        var image=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using var path=new GraphicsPath();
        int d=Math.Min(h-13,Math.Max(30,size+14));
        path.AddArc(6,6,d,d,180,90);path.AddArc(w-6-d,6,d,d,270,90);
        path.AddArc(w-6-d,h-6-d,d,d,0,90);path.AddArc(6,h-6-d,d,d,90,90);path.CloseFigure();
        for(int i=5;i>=1;i--){using var soft=new Pen(Color.FromArgb(8,0,0,0),i*2);g.DrawPath(soft,path);}
        using var black=new SolidBrush(Color.Black);
        using var hairline=new Pen(Color.FromArgb(43,255,255,255));
        g.FillPath(black,path);g.DrawPath(hairline,path);
        if(state>=0){
            using var dot=new SolidBrush(state==3?Color.FromArgb(192,164,255):state==2?Color.Cyan:Color.FromArgb(99,255,201));
            g.FillEllipse(dot,pad+6,h/2f-4,8,8);
        }
        using var brush=new SolidBrush(ink);
        // Lines are taller below the letters than above them. Seen from the letters,
        // the space above and below is equal.
        fmt.LineAlignment=StringAlignment.Near;
        g.MeasureString(text,font,new SizeF(inner,9999),fmt,out _,out int lines);
        var letters=Letters(font,fmt,size,Math.Max(1,lines));
        float middle=(h-(underline?6:0))/2f,start=middle-(letters.Top+letters.Bottom)/2f;
        g.DrawString(text,font,brush,new RectangleF(6+pad+side,(float)Math.Round(start),w-12-2*pad-side,h-12-(underline?6:0)),fmt);
        if(underline){using var line=new Pen(Color.Gold,3){StartCap=LineCap.Round,EndCap=LineCap.Round};g.DrawLine(line,6+pad,h-16,w-6-pad,h-16);}
        return image;
    }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<(int Size,int Lines),(int Top,int Bottom)> heights=new();
    // From the top of the first capital to the foot of the last one, as Windows really draws them.
    static (int Top,int Bottom) Letters(Font font,StringFormat fmt,int size,int lines)=>heights.GetOrAdd((size,lines),_=>{
        using var image=new Bitmap(size*3,size*2*(lines+1),PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.DrawString(string.Join("\n",System.Linq.Enumerable.Repeat("H",lines)),font,Brushes.White,new RectangleF(0,0,image.Width,image.Height),fmt);
        }
        int top=-1,bottom=0;
        for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++)if(image.GetPixel(x,y).A>127){if(top<0)top=y;bottom=y+1;break;}
        return (Math.Max(0,top),bottom);
    });
    [DllImport("user32.dll")] static extern nint MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint monitor,int kind,out uint x,out uint y);
    internal static double ScaleAt(Rectangle area){
        var h=MonitorFromPoint(new Point(area.Left+area.Width/2,area.Top+area.Height/2),0);
        return h!=0 && GetDpiForMonitor(h,0,out uint dpi,out _)==0?Math.Clamp(dpi/96d,1,4):1;
    }
    internal static Point Place(Rectangle area,Size size,Point target,bool follow,double scale){
        if(size.Width>area.Width || size.Height>area.Height)throw new InvalidOperationException("The label is too large for this display.");
        int y=target.Y-size.Height/2;
        if(follow){
            int gap=(int)Math.Round(32*scale);
            y=target.Y+gap+size.Height<=area.Bottom?target.Y+gap:target.Y-gap-size.Height;
        }
        return new(Math.Clamp(target.X-size.Width/2,area.Left,area.Right-size.Width),
                   Math.Clamp(y,area.Top,area.Bottom-size.Height));
    }
    internal static (Point pos,byte alpha) Frame(Rectangle limit,Point target,Size size,long age,long left,bool reduced){
        double enter=reduced?1:Math.Clamp(age/180d,0,1);
        double leave=reduced?1:Math.Clamp(left/200d,0,1);
        double opacity=Math.Min(1-Math.Pow(1-enter,3),leave*leave*(3-2*leave));
        int travel=(int)Math.Round(6*Math.Pow(1-enter,3));
        return(new Point(target.X,Math.Clamp(target.Y+travel,limit.Top,limit.Bottom-size.Height)),
               (byte)Math.Clamp(Math.Round(255*opacity),1,255));
    }
    Rectangle limit;
    Point from;
    long moveAt;
    Point lastPosition;
    protected void ShowLayer(Bitmap image,Point where,int lifetime,bool closeAtEnd,Rectangle bounds){
        bool entering=!Visible || limit!=bounds;
        long now=Environment.TickCount64;
        limit=bounds;
        from=entering?where:new Point(Math.Clamp(lastPosition.X,bounds.Left,bounds.Right-image.Width),
            Math.Clamp(lastPosition.Y,bounds.Top,bounds.Bottom-image.Height));
        moveAt=now;
        Free();dc=CreateCompatibleDC(0);
        bits=image.GetHbitmap(Color.FromArgb(0));prior=SelectObject(dc,bits);
        location=where;extent=image.Size;transient=closeAtEnd;
        if(entering){start=now;Bounds=new Rectangle(where,extent);}
        expires=Environment.TickCount64+lifetime;
        if(!PaintLayer()){Free();throw new InvalidOperationException("Windows could not display the caption.");}
        if(entering){SetWindowDisplayAffinity(Handle,17);Show();PaintLayer();}
        pulse.Start();
    }
    bool PaintLayer(){
        long now=Environment.TickCount64;
        if(now>=expires){pulse.Stop();if(transient)Close();else Hide();return true;}
        double t=Reduced?1:Math.Clamp((now-moveAt)/125d,0,1);
        double mix=1-Math.Pow(1-t,3);
        var target=new Point((int)Math.Round(from.X+(location.X-from.X)*mix),
                             (int)Math.Round(from.Y+(location.Y-from.Y)*mix));
        var (pos,alpha)=Frame(limit,target,extent,now-start,expires-now,Reduced);
        lastPosition=pos;
        var origin=Point.Empty;
        var blend=new Blend{Alpha=alpha,Format=1};
        pulse.Interval=!Reduced && (now-start<180 || t<1 || expires-now<240)?15:
            (int)Math.Clamp(expires-now-(Reduced?0:220),15,500);
        bool success=UpdateLayeredWindow(Handle,0,ref pos,ref extent,dc,ref origin,0,ref blend,2);
        return success;
    }
    // Position a small cached glyph in physical screen pixels. No caption easing
    // here. The desktop motion planner has already eased the hotspot.
    protected bool ShowGlyph(Bitmap image,Point where,byte alpha=255){
        if(dc==0){
            extent=image.Size;
            dc=CreateCompatibleDC(0);
            if(dc==0)return false;
            bits=image.GetHbitmap(Color.FromArgb(0));
            if(bits==0){Free();return false;}
            prior=SelectObject(dc,bits);
            if(prior==0){Free();return false;}
        }
        Point origin=Point.Empty;
        var blend=new Blend{Alpha=alpha,Format=1};
        if(!UpdateLayeredWindow(Handle,0,ref where,ref extent,dc,ref origin,0,ref blend,2)){
            Hide();Free();return false;
        }
        if(!Visible){
            SetWindowDisplayAffinity(Handle,17);
            Show();
            // WinForms may apply initial bounds or a suggested DPI rectangle on Show.
            if(!UpdateLayeredWindow(Handle,0,ref where,ref extent,dc,ref origin,0,ref blend,2)){
                Hide();Free();return false;
            }
        }
        return true;
    }
    bool Send(nint picture,Size size,Point where,Rectangle? dirty,byte alpha){
        var origin=Point.Empty;var blend=new Blend{Alpha=alpha,Format=1};var part=dirty??default;
        var changed=new Edges{Left=part.Left,Top=part.Top,Right=part.Right,Bottom=part.Bottom};
        var layer=new Layer{Size=sizeof(Layer),Position=(nint)(&where),Extent=(nint)(&size),Source=picture,Origin=(nint)(&origin),
            Blend=(nint)(&blend),Flags=2,Dirty=part.IsEmpty?0:(nint)(&changed)};
        return UpdateLayeredWindowIndirect(Handle,ref layer);
    }
    // A picture that Windows reads directly. Only the part in dirty is new.
    protected bool ShowPicture(nint picture,Size size,Point where,Rectangle? dirty,byte alpha){
        if(!Send(picture,size,where,Visible?dirty:null,alpha) && !Send(picture,size,where,null,alpha)){Hide();return false;}
        if(!Visible){
            SetWindowDisplayAffinity(Handle,17);Show();
            if(!Send(picture,size,where,null,alpha)){Hide();return false;}
        }
        return true;
    }
    protected void DropGlyph()=>Free();
    void Free(){if(dc!=0){SelectObject(dc,prior);DeleteObject(bits);DeleteDC(dc);dc=bits=prior=0;}}
    protected override void Dispose(bool disposing){if(disposing){pulse.Dispose();Free();}base.Dispose(disposing);}
}
