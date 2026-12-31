using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PixelBox=System.Drawing.Rectangle;

namespace DrewOrbit;

/// <summary>A clear window over the bar and the menu that shows the light of a menu style. Clicks go through it, and it
/// is hidden as soon as the light is gone.</summary>
internal sealed class MenuOverlay:IDisposable
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(nint h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(nint h,int index,int value);

    /// <summary>Places in physical pixels.</summary>
    internal readonly record struct Spots(PixelBox Panel,PixelBox Bar,PixelBox Orb,PixelBox Whole);
    /// <param name="Find">Asked with the first picture, when Windows has moved everything to its place. Null cancels.</param>
    /// <param name="Real">Shows a part of the real window or bar. The matrix turns the drawing's places into physical pixels. Null when only the picture below moves.</param>
    /// <param name="Picture">What the window looked like before it closed, and where.</param>
    /// <param name="Take">Takes a picture of the menu that arrives, once, for the styles that move it in pieces.</param>
    internal sealed record Job(MenuStyle Style,OpeningScore.MenuMoment Moment,Func<Spots?> Find,Action<MenuLook,Matrix>? Real,Action Done,ImageSource? Picture=null,PixelBox Where=default,Func<ImageSource?>? Take=null);

    sealed class Layer:FrameworkElement{
        internal Action<DrawingContext>? Paint;
        protected override void OnRender(DrawingContext g)=>Paint?.Invoke(g);
    }
    readonly Layer layer=new(){IsHitTestVisible=false};
    readonly Window window;
    readonly nint handle;
    Job? job;MenuPlace place;Matrix toPixels;Rect picture;MenuDrawing.Pictures? pictures;
    long last;double time,patience;bool placed;
    internal Action? Drawn {get;set;} // For measuring.
    // Pictures come only while Windows draws. A display that sleeps or a busy card may never bring the last one, and the
    // real window must not stay hidden then.
    readonly DispatcherTimer late=new(DispatcherPriority.Normal){Interval=TimeSpan.FromSeconds(1.1)};
    readonly DisplayBeat next;
    internal MenuOverlay(){
        late.Tick+=(_,_)=>Stop();
        next=new(layer.Dispatcher,()=>Frame(null,EventArgs.Empty));
        window=new(){WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,ShowActivated=false,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Topmost=true,IsHitTestVisible=false,Focusable=false,Title="Godview menu light",Width=1,Height=1,Left=-32000,Top=-32000,Content=layer};
        handle=new WindowInteropHelper(window).EnsureHandle();
        SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x080000a0);
        OwnOverlay.Add(handle);
    }
    internal void Play(Job wanted){
        Stop();
        job=wanted;placed=false;time=0;patience=.1;pictures=null;
        // Until the first picture is ready nothing of the new window may flash up.
        wanted.Real?.Invoke(new(null,0),Matrix.Identity);
        CompositionTarget.Rendering+=Frame;late.Start();
    }
    /// <summary>Ends at once, with everything in its normal state.</summary>
    internal void Stop(){
        if(job is not {} was)return;
        job=null;late.Stop();CompositionTarget.Rendering-=Frame;next.Stop();layer.Paint=null;pictures=null;
        try{was.Done();}finally{if(window.IsVisible)window.Hide();}
    }
    void Frame(object? sender,EventArgs e){
        if(job is not {} now)return;
        try{
            // Windows only tells when the first picture can come. Asking for every one would put the light before all clicks and
            // words, and they could wait for a quarter of a second. So the next ones stand in the same line as the clicks.
            // They come with the pictures of the display. A timer of Windows comes when it likes, and that is seen as a stutter.
            CompositionTarget.Rendering-=Frame;next.Start();
            if(!placed){if(now.Find() is not {} spots){Stop();return;}Place(now,spots);TakePicture(now);placed=true;last=Stopwatch.GetTimestamp();}
            // A pause while Windows is busy delays the light instead of skipping it, but not for long: a slow computer
            // shows fewer pictures and still finishes on time.
            long tick=Stopwatch.GetTimestamp();double step=Stopwatch.GetElapsedTime(last,tick).TotalSeconds,wait=Math.Min(patience,Math.Max(0,step-.04));
            patience-=wait;time+=step-wait;last=tick;double t=time;
            if(t>=MenuDrawing.Length(now.Style,now.Moment)){Stop();return;}
            var look=MenuDrawing.Look(now.Style,now.Moment,t,place);
            // Without its picture a menu that comes in pieces just fades in.
            bool moves=MenuDrawing.Moves(now.Style,now.Moment);if(moves && pictures==null && look.Opacity<1)look=new(null,Math.Clamp(t/MenuDrawing.Opens,0,1));
            now.Real?.Invoke(look,toPixels);
            layer.Paint=g=>{try{
                if(moves){if(pictures!=null)MenuDrawing.Pieces(g,now.Style,now.Moment,t,place,pictures,picture);}
                else if(now.Picture!=null && look.Opacity>0){
                    g.PushOpacity(look.Opacity);if(look.Shape!=null)g.PushClip(look.Shape);
                    g.DrawImage(now.Picture,picture);
                    if(look.Shape!=null)g.Pop();g.Pop();
                }
                MenuDrawing.Draw(g,now.Style,now.Moment,t,place);
            }catch(Exception x) when(x is InvalidOperationException or ArgumentException){Trace.WriteLine("Menu light: "+x.GetType().Name);layer.Dispatcher.BeginInvoke(()=>{if(job==now)Stop();});}};
            layer.InvalidateVisual();Drawn?.Invoke();
        }catch(Exception x) when(x is InvalidOperationException or ArgumentException or ExternalException){Trace.WriteLine("Menu light: "+x.GetType().Name);Stop();}
    }
    /// <summary>Shows only this part of the real window. A mask and not a clip: what is still hidden can already be clicked.</summary>
    internal static void Mask(FrameworkElement root,MenuLook look,Matrix toPixels){
        root.Opacity=look.Opacity;
        if(look.Shape==null){root.OpacityMask=null;return;}
        var origin=root.PointFromScreen(new(toPixels.OffsetX,toPixels.OffsetY));var unit=root.PointFromScreen(new(toPixels.OffsetX+1000,toPixels.OffsetY));
        double k=(unit.X-origin.X)/1000*toPixels.M11;
        var shape=look.Shape.CloneCurrentValue();shape.Transform=new MatrixTransform(k,0,0,k,origin.X,origin.Y);
        var all=new Rect(0,0,Math.Max(1,root.ActualWidth),Math.Max(1,root.ActualHeight));
        root.OpacityMask=new DrawingBrush(new GeometryDrawing(Brushes.Black,null,shape)){Viewbox=all,ViewboxUnits=BrushMappingMode.Absolute,Viewport=all,ViewportUnits=BrushMappingMode.Absolute};
    }
    void TakePicture(Job now){
        if(!MenuDrawing.Moves(now.Style,now.Moment))return;
        try{
            if(now.Picture==null)picture=place.Panel;
            if((now.Picture??now.Take?.Invoke()) is {} all)pictures=MenuDrawing.Prepare(now.Style,all);
        }catch(Exception e) when(e is InvalidOperationException or ArgumentException or COMException or OutOfMemoryException){pictures=null;}
    }
    void Place(Job now,Spots s){
        bool both=now.Moment is OpeningScore.MenuMoment.Open or OpeningScore.MenuMoment.Close;
        var box=both?PixelBox.Union(s.Panel,s.Whole):s.Whole;int edge=both?120:180;box.Inflate(edge,both?edge:60);
        SetWindowPos(handle,-1,box.X,box.Y,box.Width,box.Height,0x10);
        if(!window.IsVisible)window.Show();
        // A display with another scale changes the size on arrival, so it is set once more.
        SetWindowPos(handle,-1,box.X,box.Y,box.Width,box.Height,0x10);
        double k=VisualTreeHelper.GetDpi(window).DpiScaleX;
        layer.Width=box.Width/k;layer.Height=box.Height/k;
        Rect In(PixelBox r)=>new((r.X-box.X)/k,(r.Y-box.Y)/k,r.Width/k,r.Height/k);
        var orb=In(s.Orb);place=new(In(s.Panel),In(s.Bar),new(orb.X+orb.Width/2,orb.Y+orb.Height/2),In(s.Whole));picture=In(now.Where);
        toPixels=new(k,0,0,k,box.X,box.Y);
    }
    public void Dispose(){Stop();next.Dispose();OwnOverlay.Remove(handle);window.Close();}
}
