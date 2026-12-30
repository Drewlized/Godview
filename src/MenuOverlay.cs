using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Pixels=System.Drawing.Rectangle;

namespace DrewOrbit;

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
    /// <param name="Real">Shows a part of the real menu or bar. The matrix turns the drawing's places into physical pixels. Null when only the picture below moves.</param>
    /// <param name="Picture">What the window looked like before it closed, and where.</param>
    internal sealed record Job(MenuStyle Style,OpeningScore.MenuMoment Moment,Func<Spots?> Find,Action<MenuLook,Matrix>? Real,Action Done,ImageSource? Picture=null,Pixels Where=default);

    sealed class Layer:FrameworkElement{
        internal Action<DrawingContext>? Paint;
        protected override void OnRender(DrawingContext g)=>Paint?.Invoke(g);
    }
    readonly Layer layer=new(){IsHitTestVisible=false};
    readonly Window window;
    readonly nint handle;
    Job? job;MenuPlace place;Matrix toPixels;Rect picture;
    long last;double time;bool placed;
    internal MenuOverlay(){
        window=new(){WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=null,ShowActivated=false,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Topmost=true,IsHitTestVisible=false,Focusable=false,Title="Godview menu light",Width=1,Height=1,Left=-32000,Top=-32000,Content=layer};
        handle=new WindowInteropHelper(window).EnsureHandle();
        SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x080000a0);
        OwnOverlay.Add(handle);
    }
    internal void Play(Job next){
        Stop();
        job=next;placed=false;time=0;
        // Until the first picture is ready nothing of the new window may flash up.
        next.Real?.Invoke(new(null,0),Matrix.Identity);
        CompositionTarget.Rendering+=Frame;
    }
    /// <summary>Ends at once, with everything in its normal state.</summary>
    internal void Stop(){
        if(job is not {} was)return;
        job=null;CompositionTarget.Rendering-=Frame;layer.Paint=null;
        try{was.Done();}finally{if(window.IsVisible)window.Hide();}
    }
    void Frame(object? sender,EventArgs e){
        if(job is not {} now)return;
        try{
            if(!placed){if(now.Find() is not {} spots){Stop();return;}Place(now,spots);placed=true;last=Stopwatch.GetTimestamp();}
            // A pause while Windows is busy delays the light instead of skipping it.
            long tick=Stopwatch.GetTimestamp();time+=Math.Min(.04,Stopwatch.GetElapsedTime(last,tick).TotalSeconds);last=tick;double t=time;
            if(t>=MenuDrawing.Length(now.Style,now.Moment)){Stop();return;}
            var look=MenuDrawing.Look(now.Style,now.Moment,t,place);
            now.Real?.Invoke(look,toPixels);
            layer.Paint=g=>{
                if(now.Picture!=null && look.Opacity>0){
                    g.PushOpacity(look.Opacity);if(look.Shape!=null)g.PushClip(look.Shape);
                    g.DrawImage(now.Picture,picture);
                    if(look.Shape!=null)g.Pop();g.Pop();
                }
                MenuDrawing.Draw(g,now.Style,now.Moment,t,place);
            };
            layer.InvalidateVisual();
        }catch(Exception x) when(x is InvalidOperationException or ArgumentException or ExternalException){Trace.WriteLine("Menu light: "+x.GetType().Name);Stop();}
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
