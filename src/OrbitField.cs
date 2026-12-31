using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DrewOrbit;

public sealed class OrbitField : Image
{
    // Every setting can change the picture, so each one wakes a resting orb.
    float input;int theme,design,mode;
    bool acting,serious,held,demoHold,halo=true,reduced,still,floating,transparentPanel,showcase,parked,saving;
    void Set<T>(ref T field,T value) where T:struct,IEquatable<T>{
        if(field.Equals(value))return;
        field=value;gate.Wake();
    }
    // Sound levels arrive from the audio thread.
    public float Input {get=>input;set=>Set(ref input,value);}
    public int Theme {get=>theme;set=>Set(ref theme,value);}
    public int Design {get=>design;set{
        if(design==value)return;
        Set(ref design,value);
        if(broken!=null || gate.Failed){broken=null;software=false;gate.Retry();}
    }}
    // An orb that can't be drawn here. Original stands in for it, and the choice stays saved.
    int? broken;
    int Drawn=>broken==design?0:design;
    internal long Frames;
    internal double RenderMs;
    internal string Driver=>software?"software":"D3D11";
    public bool Acting {get=>acting;set=>Set(ref acting,value);}
    public bool Serious {get=>serious;set=>Set(ref serious,value);}
    float heat;
    internal bool Held {get=>held;set=>Set(ref held,value);}
    internal bool DemoHold {get=>demoHold;set=>Set(ref demoHold,value);}
    float lift,driftX,driftY;
    System.Drawing.Point? lastMouse;
    public bool Halo {get=>halo;set=>Set(ref halo,value);}
    public bool Reduced {get=>reduced;set=>Set(ref reduced,value);}
    public bool Still {get=>still;set=>Set(ref still,value);}
    public bool Floating {get=>floating;set=>Set(ref floating,value);}
    public bool TransparentPanel {get=>transparentPanel;set=>Set(ref transparentPanel,value);}
    // Always moving, for choosing a design in Settings.
    public bool Showcase {get=>showcase;set=>Set(ref showcase,value);}
    // Standby keeps the microphone on, but nothing is happening.
    internal bool Parked {get=>parked;set=>Set(ref parked,value);}
    // One of many small pictures. It keeps no graphics memory while it stands still.
    internal bool Tile {get;set;}
    // On battery.
    internal bool Saving {get=>saving;set=>Set(ref saving,value);}
    public int Mode {get=>mode;set=>Set(ref mode,value);}
    readonly OrbRest rest=new();
    readonly RenderGate gate;
    internal bool Resting=>!gate.Running;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly OrbPace pace=new();
    // The last picture before a rest is still being drawn.
    bool finishing;
    // The bitmap has another size and no picture yet. The old one stays until then.
    bool fresh;
    double looked=double.NegativeInfinity;
    OrbSight.Seen sight=new(true,0,false,false);
    // Looks whether the orb can be seen again.
    readonly System.Windows.Threading.DispatcherTimer back=new(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
    // A hidden orb gives its graphics memory back after a while.
    readonly System.Windows.Threading.DispatcherTimer idle=new(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(60)};
    readonly Glance glance=new(Random.Shared.NextDouble);
    System.Windows.Threading.DispatcherTimer? watching;
    float asleep;
    float phase=.32f, level, listening, thinking, speaking, review;
    WriteableBitmap? surface;
    Gpu? renderer;
    bool software;
    readonly record struct StillFrame(float Input,int Mode,int Theme,int Design,bool Acting,bool Serious,
        bool Halo,bool Floating,bool Transparent,double Width,double Height,double DpiX,double DpiY);
    StillFrame? renderedStill;
    public OrbitField(){
        gate=new(next=>Dispatcher.BeginInvoke(next),()=>CompositionTarget.Rendering+=Tick,()=>CompositionTarget.Rendering-=Tick);
        Source=new WriteableBitmap(140,90,96,96,PixelFormats.Pbgra32,null);Stretch=Stretch.Uniform; RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Fant);
        SnapsToDevicePixels=true;
        IsVisibleChanged+=(_,_)=>{gate.Show(IsVisible);Watch();idle.Stop();if(!IsVisible)idle.Start();};
        idle.Tick+=(_,_)=>{idle.Stop();if(!IsVisible)Free();};
        back.Tick+=(_,_)=>{if(unseen){back.Stop();return;}if(!IsVisible || !Hidden(0)){back.Stop();gate.Away(false);}};
        SizeChanged+=(_,_)=>gate.Wake();
        Unloaded+=(_,_)=>{GraphicsGuard.Changed-=GraphicsChanged;gate.Show(false);watching?.Stop();idle.Stop();back.Stop();gate.Away(false);Free();};
        Loaded+=(_,_)=>{GraphicsGuard.Changed-=GraphicsChanged;GraphicsGuard.Changed+=GraphicsChanged;FollowGraphics();gate.Show(IsVisible);Watch();};
    }
    // The eye still looks at the mouse and blinks while the orb rests. Asking is cheap, and
    // pictures are only drawn when there is something to see.
    bool Watches=>Drawn==OrbLooks.Eye && !Still && !Reduced && !Parked && !Tile;
    // The screen is locked or off. The window says so, and nothing has to look for it.
    internal bool Unseen {get=>unseen;set{
        if(unseen==value)return;
        unseen=value;looked=double.NegativeInfinity;back.Stop();
        gate.Away(unseen);Watch();
    }}
    bool unseen;
    // Something changed in front of it. Without this it would find out up to a second later.
    internal void LookNow(){
        if(unseen || !back.IsEnabled || IsVisible && Hidden(0))return;
        back.Stop();gate.Away(false);
    }
    // A film ended and its window is back. WPF didn't notice either of the two, so everything that decides about drawing begins again.
    internal void Again(){
        if(unseen || !IsVisible)return;
        looked=double.NegativeInfinity;renderedStill=null;back.Stop();
        gate.Away(true);gate.Away(false);InvalidateVisual();Watch();
    }
    System.Drawing.Point watched;long moved;
    void Watch(){
        if(unseen || !IsVisible || !Watches){watching?.Stop();return;}
        if(watching==null){
            watching=new(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(80)};
            watching.Tick+=(_,_)=>{
                if(gate.Running)return;
                bool busy=OrbSight.Busy(Look(1));
                var mouse=System.Windows.Forms.Cursor.Position;long at=Environment.TickCount64;
                if(mouse!=watched){watched=mouse;moved=at;}
                var pace=TimeSpan.FromMilliseconds(RestPace.Eye(busy,at-moved));
                if(watching.Interval!=pace)watching.Interval=pace;
                if(busy)return;
                if(glance.Due(clock.Elapsed.TotalSeconds,Toward()))gate.Wake();
            };
        }
        watching.Start();
    }
    (float X,float Y) Toward(){
        if(!Watches || PresentationSource.FromVisual(this)==null)return default;
        var middle=PointToScreen(new(ActualWidth/2,ActualHeight/2));var edge=PointToScreen(new(ActualWidth,ActualHeight));
        var mouse=System.Windows.Forms.Cursor.Position;
        return Glance.Toward(mouse.X-middle.X,mouse.Y-middle.Y,2*(edge.X-middle.X),2*(edge.Y-middle.Y));
    }
    // Asks Windows at most once in so many seconds.
    OrbSight.Seen Look(double every){
        double now=clock.Elapsed.TotalSeconds;
        if(now-looked<every)return sight;
        looked=now;
        return sight=OrbSight.Look((PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource)?.Handle??0);
    }
    bool Hidden(double every)=>OrbSight.Hidden(Look(every));
    void Free(){
        if(renderer?.Waiting>0)renderedStill=null; // Its picture never arrived.
        renderer?.Dispose();renderer=null;finishing=false;
    }
    void GraphicsChanged()=>Dispatcher.BeginInvoke(FollowGraphics);
    // After a driver problem the orb stands still, and Windows draws the rest of Godview
    // on the processor. Then the card gets another chance.
    void FollowGraphics(){
        bool paused=GraphicsGuard.Paused;
        if(paused){Free();software=false;}
        var mode=paused?System.Windows.Interop.RenderMode.SoftwareOnly:System.Windows.Interop.RenderMode.Default;
        if(RenderOptions.ProcessRenderMode!=mode)RenderOptions.ProcessRenderMode=mode;
        gate.Pause(paused);
    }
    protected override void OnDpiChanged(DpiScale before,DpiScale after){base.OnDpiChanged(before,after);gate.Wake();}
    // 60 pictures a second, or 30, look like a stutter on a fast display. The new orbs calculate more for each point, so while
    // the AI works on the same card, and while an orb comes to rest, half as many pictures are enough.
    double Pause{get{bool moves=OrbRest.Moving(Mode,Held||DemoHold,Showcase,Parked);return OrbRest.Pause(Reduced,software,Saving,moves && !(OrbLooks.Own(Drawn) && Mode==2) && !Tile);}}
    void Tick(object? sender,EventArgs e){
        double now=clock.Elapsed.TotalSeconds;
        // Windows Presentation Foundation can announce the same refresh twice.
        if(!pace.Next(e is RenderingEventArgs refresh?refresh.RenderingTime.TotalSeconds:now))return;
        if(!IsVisible || ActualWidth<2 || ActualHeight<2)return;
        if(!Still && Hidden(.5)){gate.Away(true);back.Start();return;}
        // Pictures are fetched when they are finished. The window never waits for the graphics card.
        try{
            if(renderer?.Waiting>0 && renderer.Collect(surface!)){
                Frames++;
                if(fresh){Source=surface;fresh=false;}
            }
        }catch(Exception ex){Failed(ex);return;}
        if(finishing){
            if(renderer?.Waiting>0)return;
            finishing=false;
            if(Still && Tile){renderer?.Dispose();renderer=null;}
            gate.Rest();return;
        }
        if(!pace.Due(Pause) || renderer?.Waiting==Gpu.Ahead)return;
        // Reading a new orb's program takes a moment, so that happens beside the window.
        if(!Gpu.Ready(Drawn,gate.Wake)){gate.Begin();if(!Gpu.Ready(Drawn,gate.Wake))gate.Rest();return;}
        Watch();
        float dt=(float)Math.Min(Saving?.07:.055,pace.Draw());
        gate.Begin();
        var dpi=VisualTreeHelper.GetDpi(this);
        var stillFrame=new StillFrame(Input,Mode,Theme,Design,Acting,Serious,Halo,Floating,TransparentPanel,
            ActualWidth,ActualHeight,dpi.DpiScaleX,dpi.DpiScaleY);
        if(Still && renderedStill==stillFrame){gate.Rest();return;}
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
        bool moving=OrbRest.Moving(Mode,Held||DemoHold,Showcase,Parked);
        // A last sound level can arrive after listening ends. It must not stay on the resting orb.
        float power=moving?Math.Clamp(Input,0,1):0;
        level=Ease(level,power,power>level?16:4.7f);
        listening=Ease(listening,Mode==1?1:0);
        thinking=Ease(thinking,Mode==2?1:0);
        speaking=Ease(speaking,Mode==3?1:0);
        review=Ease(review,Mode==4?1:0);
        heat=Reduced?(Serious?1:0):Ease(heat,Serious?1:0,10);
        if(heat<.001f)heat=0;
        bool settled=rest.Advance(dt,moving,[level-power,listening-(mode==1?1:0),thinking-(mode==2?1:0),
            speaking-(mode==3?1:0),review-(mode==4?1:0),lift,heat-(Serious?1:0),driftX,driftY]);
        asleep=Ease(asleep,Parked?1:0,4);
        if(asleep<.001f)asleep=0;
        settled&=MathF.Abs(asleep-(Parked?1:0))<.003f;
        if(Watches)settled&=glance.Step(now,dt,Toward());
        if(!Still)phase+=rest.Drive*dt*(Reduced?.22f:.72f+.21f*listening+.48f*level+.85f*thinking+.28f*speaking);
        int w=Math.Clamp((int)Math.Round(Math.Min(ActualWidth,ActualHeight*14/9)*Math.Max(2,dpi.DpiScaleX)),100,1400);
        // The star cloud is soft, so it needs fewer points. Without a graphics card every orb of this kind does.
        if(OrbLooks.Own(Drawn))w=Math.Min(w,software?300:Drawn==OrbLooks.StarCloud?720:1400);
        int h=(int)Math.Round(w*9.0/14);
        try{
            if(renderer==null || surface==null || w!=surface.PixelWidth || h!=surface.PixelHeight){
                renderer?.Dispose();renderer=null;
                renderer=new Gpu(w,h,software);
                fresh=true;surface=new WriteableBitmap(w,h,96*Math.Max(2,dpi.DpiScaleX),96*Math.Max(2,dpi.DpiScaleY),PixelFormats.Pbgra32,null);
            }
            long timestamp=Stopwatch.GetTimestamp();
            renderer.Begin(stackalloc float[]{phase,level,listening,thinking,speaking,review,(Acting?15:Theme)+16*Drawn,Floating?1:TransparentPanel?-1:0,w,h,Halo?1:0,1,lift,driftX,driftY,heat,
                Watches?glance.X:0,Watches?glance.Y:0,Watches?glance.Blink:0,asleep});
            if(Still)renderedStill=stillFrame;
            RenderMs+=Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;
            // The picture just begun stays on screen until something changes.
            finishing=settled || Still;
        }catch(Exception ex){Failed(ex);}
    }
    void Failed(Exception ex){
        Debug.WriteLine(ex);
        renderer?.Broken();Free();renderedStill=null;
        if(GraphicsGuard.Lost(ex)){FollowGraphics();return;}
        if(!software)software=true;
        else if(OrbLooks.Own(Drawn)){broken=design;software=false;}
        else gate.Fail();
    }
}
