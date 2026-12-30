using System;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;
public static partial class Desktop{
    // The manifest opts into PerMonitorV2. Window rectangles, UI Automation,
    // pointer positions and monitor rectangles therefore share physical pixels,
    // including negative virtual-desktop origins. Never scale these by WPF DPI.
    internal sealed record Monitor(int Number,string Device,Rectangle Bounds,bool Primary);

    // Preserve the window's relative position within the usable desktop area.
    // Work areas exclude taskbars and can have negative virtual-screen origins.
    internal static Rectangle FitOnDisplay(Rectangle window,Rectangle sourceWork,Rectangle destinationWork){
        if(window.Width<=0 || window.Height<=0 || destinationWork.Width<=0 || destinationWork.Height<=0)
            return Rectangle.Empty;
        int width=Math.Min(window.Width,destinationWork.Width),height=Math.Min(window.Height,destinationWork.Height);
        static int Position(int position,int sourceStart,int sourceSize,int windowSize,int destinationStart,int destinationSize,int fittedSize){
            double available=(double)sourceSize-windowSize;
            double fraction=available>0?Math.Clamp(((double)position-sourceStart)/available,0,1):0.5;
            return destinationStart+(int)Math.Round(fraction*(destinationSize-fittedSize),MidpointRounding.AwayFromZero);
        }
        return new Rectangle(Position(window.Left,sourceWork.Left,sourceWork.Width,window.Width,destinationWork.Left,destinationWork.Width,width),
            Position(window.Top,sourceWork.Top,sourceWork.Height,window.Height,destinationWork.Top,destinationWork.Height,height),width,height);
    }

    // An app resizes itself when it reaches a display with different scaling, so
    // the first placement may not hold. Wait until its bounds settle, then pull
    // an overgrown window back inside the work area once. The second move stays on
    // the same display and does not change scaling again.
    // Pause throws on "stop". Once ours is false the person has taken the window
    // or it has left the display, so it is never touched again.
    /// <summary>Where a window goes when it is put at a spot: its middle there, all of it on that screen.</summary>
    internal static Rectangle Around(Rectangle window,Point spot,Rectangle work)
    {
        int w=Math.Min(window.Width,work.Width),h=Math.Min(window.Height,work.Height);
        return new(Math.Clamp(spot.X-w/2,work.Left,work.Right-w),Math.Clamp(spot.Y-h/2,work.Top,work.Bottom-h),w,h);
    }
    internal static void KeepInWorkArea(Rectangle work,Func<Rectangle> read,Action<Rectangle> move,Action pause,Func<Rectangle,bool> ours){
        var now=read();
        for(int i=0,same=0;i<12 && same<4;i++){
            pause();
            var next=read();
            if(!ours(next))return;
            same=next==now?same+1:0;
            now=next;
        }
        var fitted=FitOnDisplay(now,work,work);
        if(!fitted.IsEmpty && fitted!=now)move(fitted);
    }

    // Compare twice the physical center to retain half-pixel differences.
    // A vertical stack has no unique horizontal middle.
    internal static Monitor? MiddleMonitor(Monitor[] screens){
        if(screens.Length%2==0)return null;
        static long Center(Monitor m)=>2L*m.Bounds.Left+m.Bounds.Width;
        var middle=screens.OrderBy(Center).ElementAt(screens.Length/2);
        return screens.Count(m=>Center(m)==Center(middle))==1?middle:null;
    }

    internal sealed record SearchSnapshot(Monitor[] Layout,long RecapturedAt){
        internal bool IsCurrent(Monitor[] current,long now)=>
            CanReusePanels(Layout,current,now-RecapturedAt);
    }

    // Two devices can occupy the same rectangle across a display change.
    // Bind a cached frame to the entire numbered layout used for its captions.
    internal static bool FreshPanel(long ageMs)=>ageMs is >=0 and <375;
    internal static bool CanReusePanels(Monitor[] captured,Monitor[] requested,long ageMs)=>
        FreshPanel(ageMs) && captured.Length>0 && captured.SequenceEqual(requested);
}
