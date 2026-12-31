using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using F=System.Windows.Forms;

namespace DrewOrbit;

/// <summary>
/// A still picture of the screens, on which the person drags over the part they want. Windows' own tool asks a question
/// about privacy the first time, and this needs no other program. Nothing is kept except the part that was picked.
/// </summary>
internal sealed class AreaPick:F.Form
{
    /// <summary>Anything smaller was a click, not a drag.</summary>
    internal const int Least=6;
    internal static Rectangle Between(Point a,Point b)=>Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));

    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    readonly Bitmap clear,dim;
    readonly Rectangle place;
    readonly TaskCompletionSource<Rectangle?> done=new(TaskCreationOptions.RunContinuationsAsynchronously);
    Point? from;Rectangle now;
    protected override bool ShowWithoutActivation=>true;
    // Top-most, not in the task bar, and it never takes the keyboard: the app in front stays in front.
    protected override F.CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000088;return c;}}
    protected override void WndProc(ref F.Message m)
    {
        if(m.Msg==0x21){m.Result=3;return;}
        // It covers screens with different scaling, and must not change its size for one of them.
        if(m.Msg==0x2E0)return;
        // The picture shows screens that are no longer like that.
        if(m.Msg==0x7E)done.TrySetResult(null);
        base.WndProc(ref m);
    }
    AreaPick(Bitmap screens,Rectangle place)
    {
        clear=screens;this.place=place;dim=new Bitmap(screens);
        Text="Godview picture";AutoScaleMode=F.AutoScaleMode.None;FormBorderStyle=F.FormBorderStyle.None;ShowInTaskbar=false;StartPosition=F.FormStartPosition.Manual;
        Bounds=place;DoubleBuffered=true;Cursor=F.Cursors.Cross;
        using var g=Graphics.FromImage(dim);
        using(var shade=new SolidBrush(Color.FromArgb(110,0,0,0)))g.FillRectangle(shade,0,0,dim.Width,dim.Height);
        foreach(var s in F.Screen.AllScreens){
            // As large as other words on that screen, and never wider than it.
            double scale=LabelSurface.ScaleAt(s.Bounds);
            using var words=LabelSurface.Render("Drag over the part you want. Right-click to cancel.",(int)Math.Round(20*scale),Color.White,false,Math.Min((int)(900*scale),s.Bounds.Width-40));
            g.DrawImageUnscaled(words,s.Bounds.X-place.X+(s.Bounds.Width-words.Width)/2,s.Bounds.Y-place.Y+(int)(48*scale));
        }
    }
    protected override void OnShown(EventArgs e){base.OnShown(e);SetWindowPos(Handle,-1,place.X,place.Y,place.Width,place.Height,0x10);}
    protected override void OnPaintBackground(F.PaintEventArgs e){}
    protected override void OnPaint(F.PaintEventArgs e)
    {
        var part=e.ClipRectangle;
        e.Graphics.DrawImage(dim,part,part,GraphicsUnit.Pixel);
        if(now.Width<1 || now.Height<1)return;
        e.Graphics.DrawImage(clear,now,now,GraphicsUnit.Pixel);
        using var edge=new Pen(Color.White,2);
        e.Graphics.DrawRectangle(edge,now.X-1,now.Y-1,now.Width+2,now.Height+2);
    }
    protected override void OnMouseDown(F.MouseEventArgs e){if(e.Button==F.MouseButtons.Left){from=e.Location;Capture=true;}else done.TrySetResult(null);}
    protected override void OnMouseMove(F.MouseEventArgs e)
    {
        if(from is not {} start)return;
        var old=now;now=Rectangle.Intersect(Between(start,e.Location),new(Point.Empty,place.Size));
        var both=old.IsEmpty?now:Rectangle.Union(old,now);both.Inflate(4,4);Invalidate(both);
    }
    protected override void OnMouseUp(F.MouseEventArgs e)
    {
        if(e.Button!=F.MouseButtons.Left || from is not {} start)return;
        from=null;
        var picked=Rectangle.Intersect(Between(start,e.Location),new(Point.Empty,place.Size));
        if(picked.Width>=Least && picked.Height>=Least)done.TrySetResult(picked);
        else{now=Rectangle.Empty;Invalidate();}
    }
    protected override void OnFormClosed(F.FormClosedEventArgs e){base.OnFormClosed(e);done.TrySetResult(null);}
    protected override void Dispose(bool all){if(all)dim.Dispose();base.Dispose(all);}

    /// <summary>The part inside the picture, or null when the person called it off or did nothing for a minute. On the window's own thread.</summary>
    internal static async Task<Rectangle?> Pick(Bitmap screens,Rectangle place,CancellationToken token,int wait=60000)
    {
        token.ThrowIfCancellationRequested();
        using var form=new AreaPick(screens,place);
        using var stop=token.Register(()=>form.done.TrySetCanceled(token));
        form.Show();
        try{
            for(int more=60;;more--){
                try{return await form.done.Task.WaitAsync(TimeSpan.FromMilliseconds(wait));}
                // A drag that is under way may end.
                catch(TimeoutException)when(form.from!=null && more>0){wait=1000;}
            }
        }catch(TimeoutException){return null;}
        finally{form.Close();}
    }
}

public static partial class Desktop
{
    /// <summary>All screens as they are now.</summary>
    internal static (Bitmap Picture,Rectangle Place) AllScreens(CancellationToken ct)
    {
        var place=Monitors().Select(m=>m.Bounds).Aggregate(Rectangle.Union);
        ct.ThrowIfCancellationRequested();
        HiddenCover.Settle();
        var picture=new Bitmap(place.Width,place.Height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(picture))g.CopyFromScreen(place.Location,Point.Empty,place.Size);
        return (picture,place);
    }
    internal static string SavePart(Bitmap screens,Rectangle part)
    {
        string path=PictureFile("Screenshot");
        using var cut=screens.Clone(part,PixelFormat.Format24bppRgb);
        cut.Save(path,ImageFormat.Png);
        return path;
    }
}
