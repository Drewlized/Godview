using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Point=System.Drawing.Point;
namespace DrewOrbit;

internal readonly record struct DockArea(nint Monitor, Rectangle Bounds, Rectangle Work, double Scale){
    internal (Rectangle Box,double Fit) Place(double width,double height,bool corner=false,double space=12){
        var work=Rectangle.Intersect(Bounds,Work);
        if(work.IsEmpty || work.Width<=0 || work.Height<=0 || Scale<=0 || width<=0 || height<=0)
            throw new ArgumentOutOfRangeException(nameof(Work));
        var fit=Math.Min(1,Math.Min(work.Width/(width*Scale),work.Height/(height*Scale)));
        int w=Math.Clamp((int)Math.Round(width*Scale*fit),1,work.Width);
        int h=Math.Clamp((int)Math.Round(height*Scale*fit),1,work.Height);
        if(corner){
            // The menu opens beside the tray, in the lower right corner.
            int gap=(int)Math.Round(space*Scale);
            return(new Rectangle(work.Right-w-Math.Min(gap,work.Width-w),work.Bottom-h-Math.Min(gap,work.Height-h),w,h),fit);
        }
        return(new Rectangle(work.Left+(work.Width-w)/2,work.Top+Math.Min(work.Height-h,(int)Math.Round(14*Scale)),w,h),fit);
    }
    [StructLayout(LayoutKind.Sequential)]struct Info{public int Size,L,T,R,B,X,Y,U,V,Flags;}
    [DllImport("user32.dll")]static extern nint MonitorFromPoint(Point point,uint flags);
    [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")]static extern bool ReadMonitor(nint h,ref Info info);
    [DllImport("user32.dll")]internal static extern bool GetCursorPos(out Point cursor);
    internal static DockArea? At(Point p){
        return Of(MonitorFromPoint(p,0));
    }
    internal static DockArea? Of(nint h){
        var info=new Info{Size=Marshal.SizeOf<Info>()};
        if(h==0 || !ReadMonitor(h,ref info))return null;
        var bounds=Rectangle.FromLTRB(info.L,info.T,info.R,info.B);
        var work=Rectangle.Intersect(bounds,Rectangle.FromLTRB(info.X,info.Y,info.U,info.V));
        if(work.Width<=0 || work.Height<=0)return null;
        return new DockArea(h,bounds,work,LabelSurface.ScaleAt(bounds));
    }
}
public partial class Popup{
    [DllImport("user32.dll",EntryPoint="SetWindowPos")]static extern bool DockMove(nint h,nint order,int x,int y,int w,int height,uint flags);
    readonly DispatcherTimer dockPoll=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(60)};
    (DockArea area,double width,double height)? dockLast;
    void SetupDock(){
        dockPoll.Tick+=(_,_)=>{PollDock();PaceDock();};
        IsVisibleChanged+=(_,_)=>{if(IsVisible){dockLast=null;PollDock();DockSoon();}else dockPoll.Stop();};
        DpiChanged+=(_,_)=>{dockLast=null;PlacesChanged(false);};
        SetupPlaces();
        Closed+=(_,_)=>dockPoll.Stop();
        if(IsVisible){PollDock();DockSoon();}
        WatchFilms();
    }
    void PollDock(bool initial=false){
        if((!initial && !IsVisible) || modal || WindowState!=WindowState.Normal || Mouse.Captured!=null ||
           Mouse.LeftButton==MouseButtonState.Pressed || Mouse.RightButton==MouseButtonState.Pressed ||
           Mouse.MiddleButton==MouseButtonState.Pressed || !DockArea.GetCursorPos(out var p))return;
        // The small bar follows the pointer to another display. The open menu stays.
        var here=!mini && dockLast is {} last?DockArea.Of(last.area.Monitor):null;
        if((here??AwayFromFilms(p)) is {} area)ApplyDock(area);
    }
    double designWidth;
    bool dockCorner;
    internal bool ApplyDock(DockArea area){
        // Native window resizes feed back into WPF Width and Height. Never reuse
        // those scaled values as the natural size on the next monitor.
        if(designWidth==0)designWidth=Width;
        double designHeight=mini?SmallHeight:552,scale=mini?barScale:1;
        if(dockLast==(area,designWidth*scale,designHeight*scale) && dockCorner==!mini)return false;
        var h=new WindowInteropHelper(this).Handle;
        if(h==0)return false;
        var (box,fit)=area.Place(designWidth*scale,designHeight*scale,!mini);dockCorner=!mini;fit*=scale;
        MaxWidth=fit<1?designWidth*fit:double.PositiveInfinity;
        MaxHeight=fit<1?designHeight*fit:double.PositiveInfinity;
        Width=designWidth*fit;
        Height=designHeight*fit;
        PanelRoot.LayoutTransform=fit!=1?new System.Windows.Media.ScaleTransform(fit,fit):System.Windows.Media.Transform.Identity;
        dockLast=(area,designWidth*scale,designHeight*scale);
        // Physical pixels, no activation, preserve z-order and owner.
        if(DockMove(h,0,box.X,box.Y,box.Width,box.Height,0x214)){MakeWay();waitBoard?.Corner();return true;}
        dockLast=null;
        return false;
    }
}
