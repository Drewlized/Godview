using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Pixels=System.Drawing.Rectangle;

namespace DrewOrbit;

/// <summary>Windows moves and resizes a window at once, but its new picture comes one or two pictures later. Until then the
/// old one would be seen at the new place. So the window is out of sight while it changes. It keeps the keyboard.</summary>
internal sealed class QuietChange:IDisposable
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h,int key,ref int value,int size);
    // The first picture has the new look in it, the second one sends it, and with the third it is there.
    const int Pictures=3;
    readonly nint handle;
    // A display that sleeps brings no pictures, and the window must not stay away.
    readonly DispatcherTimer late=new(DispatcherPriority.Send){Interval=TimeSpan.FromSeconds(.15)};
    int seen;bool away;
    internal QuietChange(nint handle){this.handle=handle;late.Tick+=(_,_)=>Back();}
    internal void Begin(){
        seen=0;if(away || !Hide(true))return;
        away=true;CompositionTarget.Rendering+=Frame;late.Start();
    }
    void Frame(object? sender,EventArgs e){if(++seen>=Pictures)Back();}
    internal void Back(){
        if(!away)return;
        away=false;CompositionTarget.Rendering-=Frame;late.Stop();Hide(false);
    }
    bool Hide(bool on){
        int value=on?1:0;
        try{return DwmSetWindowAttribute(handle,13,ref value,4)==0;}catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException){return false;}
    }
    public void Dispose()=>Back();
}

/// <summary>A clear window over the bar and the menu that shows the light of a menu style. Clicks go through it, and it
/// is hidden as soon as the light is gone.</summary>
internal sealed class MenuOverlay:IDisposable
{
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(nint h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(nint h,int index,int value);

    /// <summary>Places in physical pixels.</summary>
    internal readonly record struct Spots(Pixels Panel,Pixels Bar,Pixels Orb,Pixels Whole);
    /// <param name="Find">Asked with the first picture, when Windows has moved everything to its place. Null cancels.</param>
    /// <param name="Real">Shows a part of the real window or bar. The matrix turns the drawing's places into physical pixels. Null when only the picture below moves.</param>
    /// <param name="Picture">What the window looked like before it closed, and where.</param>
    /// <param name="Take">Takes a picture of the menu that arrives, once, for the styles that move it in pieces.</param>
    internal sealed record Job(MenuStyle Style,OpeningScore.MenuMoment Moment,Func<Spots?> Find,Action<MenuLook,Matrix>? Real,Action Done,ImageSource? Picture=null,Pixels Where=default,Func<ImageSource?>? Take=null);

    sealed class Layer:FrameworkElement{
        internal Action<DrawingContext>? Paint;
        protected override void OnRender(DrawingContext g)=>Paint?.Invoke(g);
    }
    readonly Layer layer=new(){IsHitTestVisible=false};
    readonly Window window;
    readonly nint handle;
    Job? job;MenuPlace place;Matrix toPixels;Rect picture;MenuDrawing.Pictures? pictures;
    long last;double time,patience;bool placed;
    // Pictures come only while Windows draws. A display that sleeps or a busy card may never bring the last one, and the
    // real window must not stay hidden then.
    readonly DispatcherTimer late=new(DispatcherPriority.Normal){Interval=TimeSpan.FromSeconds(1.1)};
    internal MenuOverlay(){
        late.Tick+=(_,_)=>Stop();
        window=new(){WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,ShowActivated=false,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Topmost=true,IsHitTestVisible=false,Focusable=false,Title="Godview menu light",Width=1,Height=1,Left=-32000,Top=-32000,Content=layer};
        handle=new WindowInteropHelper(window).EnsureHandle();
        SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x080000a0);
        OwnOverlay.Add(handle);
    }
    internal void Play(Job next){
        Stop();
        job=next;placed=false;time=0;patience=.1;pictures=null;
        // Until the first picture is ready nothing of the new window may flash up.
        next.Real?.Invoke(new(null,0),Matrix.Identity);
        CompositionTarget.Rendering+=Frame;late.Start();
    }
    /// <summary>Ends at once, with everything in its normal state.</summary>
    internal void Stop(){
        if(job is not {} was)return;
        job=null;late.Stop();CompositionTarget.Rendering-=Frame;layer.Paint=null;pictures=null;
        try{was.Done();}finally{if(window.IsVisible)window.Hide();}
    }
    void Frame(object? sender,EventArgs e){
        if(job is not {} now)return;
        try{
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
            layer.InvalidateVisual();
        }catch(Exception x) when(x is InvalidOperationException or ArgumentException or ExternalException){Trace.WriteLine("Menu light: "+x.GetType().Name);Stop();}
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
        var box=both?Pixels.Union(s.Panel,s.Whole):s.Whole;int edge=both?120:180;box.Inflate(edge,both?edge:60);
        SetWindowPos(handle,-1,box.X,box.Y,box.Width,box.Height,0x10);
        if(!window.IsVisible)window.Show();
        // A display with another scale changes the size on arrival, so it is set once more.
        SetWindowPos(handle,-1,box.X,box.Y,box.Width,box.Height,0x10);
        double k=VisualTreeHelper.GetDpi(window).DpiScaleX;
        layer.Width=box.Width/k;layer.Height=box.Height/k;
        Rect In(Pixels r)=>new((r.X-box.X)/k,(r.Y-box.Y)/k,r.Width/k,r.Height/k);
        var orb=In(s.Orb);place=new(In(s.Panel),In(s.Bar),new(orb.X+orb.Width/2,orb.Y+orb.Height/2),In(s.Whole));picture=In(now.Where);
        toPixels=new(k,0,0,k,box.X,box.Y);
    }
    public void Dispose(){Stop();OwnOverlay.Remove(handle);window.Close();}
}
