using System;
using System.Drawing;
using System.Threading;
using System.Drawing.Drawing2D;
using Forms=System.Windows.Forms;
namespace DrewOrbit;
// Producers may run on a worker. Drain and Close run on the UI thread.
internal sealed class PointerFrames(Action<Action> post,Action<Point,bool> render,Func<long>? clock=null)
{
    const int MaxFrameAgeMs=100;
    long Now=>clock?.Invoke()??Environment.TickCount64;
    readonly object gate=new();
    bool closed,queued;
    (Point Position,bool Arrived,CancellationToken Token,long At) latest;

    internal void Offer(Point position,bool arrived,CancellationToken token){
        if(token.IsCancellationRequested)return;
        lock(gate){
            if(closed)return;
            latest=(position,arrived,token,Now);
            if(queued)return;
            queued=true;
        }
        post(Drain);
    }
    void Drain(){
        (Point Position,bool Arrived,CancellationToken Token,long At) frame;
        lock(gate){
            if(closed)return;
            frame=latest;
            latest=default;
            queued=false;
        }
        if(!frame.Token.IsCancellationRequested && Now-frame.At<=MaxFrameAgeMs)
            render(frame.Position,frame.Arrived);
    }
    internal void Close(){
        lock(gate){closed=true;latest=default;}
    }
}

internal sealed class OrbitPointer : LabelSurface {
    readonly Forms.Timer refresh=new(){Interval=200};
    readonly Bitmap sprite=new(23,23,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
    internal static readonly Point Hotspot=new(2,2);
    public OrbitPointer(){
        Size=sprite.Size;
        using var graphics=Graphics.FromImage(sprite);
        Draw(graphics,0,false);
        refresh.Tick+=(_,_)=>{refresh.Stop();Hide();};
    }
    internal void Track(Point p,bool atTarget){
        refresh.Stop();
        if(!ShowGlyph(sprite,new Point(p.X-Hotspot.X,p.Y-Hotspot.Y)))return;
        refresh.Interval=atTarget?380:180;
        refresh.Start();
    }
    internal static void Draw(Graphics g,int elapsed,bool settled){
        using var shape=new GraphicsPath();
        shape.AddBezier(2.1f,5.3f,1.4f,2.9f,3.2f,1.3f,5.5f,2.1f);
        shape.AddLine(5.5f,2.1f,16.15f,5.9f);
        shape.AddBezier(16.15f,5.9f,19.4f,7.1f,18.8f,10.9f,16f,11.6f);
        shape.AddLine(16,11.6f,12.8f,12.3f);
        shape.AddBezier(12.8f,12.3f,12.2f,12.4f,12,12.9f,11.9f,13.4f);
        shape.AddLine(11.9f,13.4f,11.3f,16.6f);
        shape.AddBezier(11.3f,16.6f,10.6f,19.8f,6.7f,19.7f,5.9f,16.7f);
        shape.CloseFigure();
        // Subpixel alignment for the thin outline at the native 18 by 19 pixel size.
        using var alignment=new Matrix();
        alignment.Translate(.3f,.3f);
        shape.Transform(alignment);
        using var outline=new Pen(Color.White,1.1f){LineJoin=LineJoin.Round};
        using var body=new SolidBrush(Color.Black);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.FillPath(body,shape);g.DrawPath(outline,shape);
    }
    protected override void Dispose(bool disposing){if(disposing){refresh.Dispose();sprite.Dispose();}base.Dispose(disposing);}
}
