using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DrewOrbit;

public sealed class OrbitField : Image
{
    public volatile float Input;
    public volatile int Theme,Design;
    internal long Frames;
    internal double RenderMs;
    internal string Driver=>software?"software":"D3D11";
    public volatile bool Acting,Serious;
    float heat;
    internal bool Held,DemoHold;
    float lift,driftX,driftY;
    System.Drawing.Point? lastMouse;
    public volatile bool Halo=true, Reduced,Still,Floating,TransparentPanel;
    public int Mode;
    readonly Stopwatch clock=Stopwatch.StartNew();
    double last;
    float phase=.32f, level, listening, thinking, speaking, review;
    WriteableBitmap? surface;
    Gpu? renderer;
    bool software;
    readonly record struct StillFrame(float Input,int Mode,int Theme,int Design,bool Acting,bool Serious,
        bool Halo,bool Floating,bool Transparent,double Width,double Height,double DpiX,double DpiY);
    StillFrame? renderedStill;
    public OrbitField(){
        Source=new WriteableBitmap(140,90,96,96,PixelFormats.Pbgra32,null);Stretch=Stretch.Uniform; RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Fant);
        SnapsToDevicePixels=true;
        IsVisibleChanged+=(_,_)=>{
            CompositionTarget.Rendering-=Tick;
            if(IsVisible)CompositionTarget.Rendering+=Tick;
        };
        Unloaded+=(_,_)=>{CompositionTarget.Rendering-=Tick;renderer?.Dispose();renderer=null;};
    }
    void Tick(object? sender,EventArgs e){
        double now=clock.Elapsed.TotalSeconds;
        if(!IsVisible || ActualWidth<2 || ActualHeight<2 || now-last<(Reduced?.041:software?.033:.005))return;
        float dt=(float)Math.Min(.055,now-last);
        last=now;
        var dpi=VisualTreeHelper.GetDpi(this);
        var stillFrame=new StillFrame(Input,Mode,Theme,Design,Acting,Serious,Halo,Floating,TransparentPanel,
            ActualWidth,ActualHeight,dpi.DpiScaleX,dpi.DpiScaleY);
        if(Still && renderedStill==stillFrame)return;
        if(!Still)renderedStill=null;
        float Ease(float x,float goal,float rate=8)=>Still?goal:goal+(x-goal)*MathF.Exp(-rate*dt);
        if(Held && System.Windows.Input.Mouse.LeftButton!=System.Windows.Input.MouseButtonState.Pressed)Held=false;
        var pointer=Held?System.Windows.Forms.Cursor.Position:default;
        var old=lastMouse??pointer;
        float inv=(float)(1/Math.Max(.005,dt))/1400f;
        driftX=Still?0:Ease(driftX,DemoHold?.6f:Held?Math.Clamp((pointer.X-old.X)*inv,-1,1):0,8);
        driftY=Still?0:Ease(driftY,DemoHold?-.28f:Held?Math.Clamp((pointer.Y-old.Y)*inv,-1,1):0,8);
        lastMouse=Held?pointer:null;
        lift=Ease(lift,(Held||DemoHold)&&!Reduced?1:0,Held||DemoHold?10:5);
        if(lift<.001f)lift=0;
        float power=Math.Clamp(Input,0,1);
        level=Ease(level,power,power>level?16:4.7f);
        listening=Ease(listening,Mode==1?1:0);
        thinking=Ease(thinking,Mode==2?1:0);
        speaking=Ease(speaking,Mode==3?1:0);
        review=Ease(review,Mode==4?1:0);
        heat=Reduced?(Serious?1:0):Ease(heat,Serious?1:0,10);
        if(heat<.001f)heat=0;
        if(!Still)phase+=dt*(Reduced?.22f:.72f+.21f*listening+.48f*level+.85f*thinking+.28f*speaking);
        int w=Math.Clamp((int)Math.Round(Math.Min(ActualWidth,ActualHeight*14/9)*Math.Max(2,dpi.DpiScaleX)),100,1400);
        int h=(int)Math.Round(w*9.0/14);
        try{
            if(renderer==null || surface==null || w!=surface.PixelWidth || h!=surface.PixelHeight){
                renderer?.Dispose();renderer=null;
                renderer=new Gpu(w,h,software);
                Source=surface=new WriteableBitmap(w,h,96*Math.Max(2,dpi.DpiScaleX),96*Math.Max(2,dpi.DpiScaleY),PixelFormats.Pbgra32,null);
            }
            long timestamp=Stopwatch.GetTimestamp();
            renderer.Render(surface,stackalloc float[]{phase,level,listening,thinking,speaking,review,(Acting?15:Theme)+16*Design,Floating?1:TransparentPanel?-1:0,w,h,Halo?1:0,1,lift,driftX,driftY,heat});
            if(Still)renderedStill=stillFrame;
            Frames++;RenderMs+=Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;
            
        }catch(Exception ex){
            renderedStill=null;
            Debug.WriteLine(ex);
            renderer?.Dispose();renderer=null;
            if(software)CompositionTarget.Rendering-=Tick;
            software=true;
        }
    }
}



