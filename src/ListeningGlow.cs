using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Box=System.Drawing.Rectangle;
using Screen=System.Windows.Forms.Screen;

namespace DrewOrbit;
internal sealed class ListeningGlow : IDisposable
{
    [DllImport("user32.dll")] static extern nint MonitorFromPoint(System.Drawing.Point p,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint h,int type,out uint x,out uint y);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint z,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(nint h,int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(nint h,int i,int v);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint h,uint a);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out NativeBox r);
    [StructLayout(LayoutKind.Sequential)] struct NativeBox {public int L,T,R,B;}
    readonly List<(Window win,nint h,Box box)> bands=new();
    string layout="";
    long retry;
    internal static int Depth(Box b,double scale)=>Math.Clamp((int)Math.Round(19*scale),1,Math.Max(1,Math.Min(b.Height,b.Width)/4));
    internal static Box[] Edges(Box b,int d)=>new[]{
        new Box(b.Left,b.Top,b.Width,d),new Box(b.Right-d,b.Top,d,b.Height),
        new Box(b.Left,b.Bottom-d,b.Width,d),new Box(b.Left,b.Top,d,b.Height)};
    internal static (string id,Box b,int d)[] Panels()=>Screen.AllScreens.Select(s=>{
        var b=s.Bounds;
        var m=MonitorFromPoint(new(b.Left+b.Width/2,b.Top+b.Height/2),0);
        double scale=GetDpiForMonitor(m,0,out uint dpi,out _)==0?dpi/96.0:1;
        return (s.DeviceName,b,Depth(b,scale));
    }).ToArray();
    internal static Color[] Palette(bool serious){
        string[] colors=serious
            ? ["#FF162E","#9C0218","#130005","#B90020","#FF452E","#FF0B2C","#35000B","#090104","#9A001C","#FF162E"]
            : ["#32DFFF","#286AFF","#7945FF","#F661DE","#FF4278","#FF9953","#FF395F","#A94EFF","#436DFF","#32DFFF"];
        return colors.Select(c=>(Color)ColorConverter.ConvertFromString(c)).ToArray();
    }
    static T Pace<T>(T animation) where T:Timeline{
        Timeline.SetDesiredFrameRate(animation,24);
        return animation;
    }
    static Color Rim(bool serious)=>serious?Color.FromArgb(96,255,34,46):Color.FromArgb(154,255,255,255);
    internal static System.Windows.Controls.Grid Surface(int side,Box panel,bool slow,bool serious=false){
        double w=panel.Width,h=panel.Height,cycle=2*(w+h);
        double start=new[]{0,w,w+h,2*w+h}[side]/cycle;
        double length=(side%2==0?w:h)/cycle;
        Point[] corners={new(0,0),new(1,0),new(1,1),new(0,1)};
        var a=corners[side];var b=corners[(side+1)%4];var c=corners[(side+3)%4];
        // A continuous spectral wave follows the physical perimeter clockwise.
        var color=new LinearGradientBrush{StartPoint=a,EndPoint=b,SpreadMethod=GradientSpreadMethod.Repeat};
        var colors=Palette(serious);
        for(int i=0;i<colors.Length;i++)color.GradientStops.Add(new(colors[i],i/(colors.Length-1.0)));
        Point At(double u)=>new(a.X+(b.X-a.X)*u,a.Y+(b.Y-a.Y)*u);
        color.StartPoint=At(-start/length);color.EndPoint=At((1-start)/length);
        var duration=TimeSpan.FromSeconds(serious?5.6:8.8);
        if(!slow)for(int i=0;i<2;i++){
            double t=(i-start)/length;
            color.BeginAnimation(i==0?LinearGradientBrush.StartPointProperty:LinearGradientBrush.EndPointProperty,
                Pace(new PointAnimation(At(t),At(t+1/length),duration){RepeatBehavior=RepeatBehavior.Forever}));
        }
        var mask=new LinearGradientBrush{StartPoint=a,EndPoint=c};
        foreach(var (x,alpha) in new[]{(0d,255),(.065,248),(.13,160),(.31,78),(.62,25),(1d,0)})
            mask.GradientStops.Add(new(Color.FromArgb((byte)alpha,255,255,255),x));
        var grid=new System.Windows.Controls.Grid{Background=color,OpacityMask=mask};
        var shine=new LinearGradientBrush{StartPoint=a,EndPoint=c};
        shine.GradientStops.Add(new(Rim(serious),0));
        shine.GradientStops.Add(new(Colors.Transparent,.095));
        grid.Children.Add(new System.Windows.Controls.Border{Background=shine});
        if(slow)grid.Opacity=.78;
        else grid.BeginAnimation(UIElement.OpacityProperty,Pace(new DoubleAnimation(.66,.91,TimeSpan.FromSeconds(serious?1.15:1.85)){
            AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}}));
        return grid;
    }
    static bool Fits(nint h,Box b)=>GetWindowRect(h,out var r)&&r.L==b.Left&&r.T==b.Top&&r.R==b.Right&&r.B==b.Bottom;
    bool red;
    GlowStage? stage;string staged="";
    // The graphics card draws the moving light beside the window. Only without a card, or when it stands still, do the windows below do it.
    internal static GlowStage.Band[] Bands(Box panel,int depth){
        double w=panel.Width,h=panel.Height,all=2*(w+h);double[] from=[0,w,w+h,2*w+h];
        return Edges(panel,depth).Select((b,i)=>new GlowStage.Band(b,i,(float)(from[i]/all),(float)((i%2==0?w:h)/all))).ToArray();
    }
    bool Staged((string id,Box b,int d)[] panels,bool serious){
        if(GlowStage.Unable || GraphicsGuard.Paused || panels.Length==0){EndStage();return false;}
        string key=string.Join("|",panels);
        if(stage is {Alive:true} now && staged==key){now.Red=serious;return true;}
        EndStage();stage=new(panels.SelectMany(p=>Bands(p.b,p.d)).ToArray(),serious);staged=key;return true;
    }
    void EndStage(){stage?.End();stage=null;staged="";}
    public void Sync(bool enabled,bool slow,bool serious=false,System.Drawing.Rectangle[]? quiet=null){
        if(!enabled){Dispose();return;}
        if(Environment.TickCount64<retry)return;
        try{
            var panels=Panels().Where(p=>quiet?.Any(q=>q.Left==p.b.Left && q.Top==p.b.Top)!=true).ToArray();
            if(!slow && Staged(panels,serious)){if(bands.Count>0)CloseBands();return;}
            if(slow)EndStage();
            string key=slow+string.Join("|",panels);
            if(layout==key&&bands.All(x=>Fits(x.h,x.box))){
                if(red!=serious){
                    var stops=Palette(serious);
                    for(int j=0;j<bands.Count;j++){
                        var grid=(System.Windows.Controls.Grid)bands[j].win.Content;
                        var gradient=(LinearGradientBrush)grid.Background;
                        for(int k=0;k<stops.Length;k++){
                            var s=gradient.GradientStops[k];var before=s.Color;s.Color=stops[k];
                            if(!slow)s.BeginAnimation(GradientStop.ColorProperty,new ColorAnimation(before,s.Color,TimeSpan.FromMilliseconds(290)){FillBehavior=FillBehavior.Stop});
                        }
                        var rim=(LinearGradientBrush)((System.Windows.Controls.Border)grid.Children[0]).Background;
                        rim.GradientStops[0].Color=Rim(serious);
                    }
                    red=serious;
                }
                return;
            }
            Dispose();
            foreach(var p in panels){
                var edges=Edges(p.b,p.d);
                for(int i=0;i<4;i++){
                    var box=edges[i];
                    var win=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
                        ShowInTaskbar=false,ShowActivated=false,Focusable=false,IsHitTestVisible=false,Topmost=true,
                        ResizeMode=ResizeMode.NoResize,Width=1,Height=1,Content=Surface(i,p.b,slow,serious)};
                    nint h=new WindowInteropHelper(win).EnsureHandle();
                    bands.Add((win,h,box));
                    SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000a0);
                    if((GetWindowLong(h,-20)&0x08000020)!=0x08000020)throw new InvalidOperationException("Click-through unavailable");
                    SetWindowDisplayAffinity(h,0x11);
                    if(!slow)win.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(210)){FillBehavior=FillBehavior.Stop});
                    win.Show();
                    for(int pass=0;pass<2&&!Fits(h,box);pass++)
                        SetWindowPos(h,-1,box.X,box.Y,box.Width,box.Height,0x10);
                    if(!Fits(h,box))throw new InvalidOperationException("Glow alignment failed on "+p.id);
                }
            }
            layout=key;red=serious;
        }catch(Exception ex){Dispose();retry=Environment.TickCount64+3000;System.Diagnostics.Trace.WriteLine(ex.Message);}
    }
    public void Dispose(){EndStage();CloseBands();}
    void CloseBands(){foreach(var x in bands){x.win.Content=null;x.win.Close();}bands.Clear();layout="";}
}
