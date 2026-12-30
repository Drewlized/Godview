using System.Drawing;
using System.Linq;

namespace DrewOrbit;
public static partial class Desktop{
    // The manifest opts into PerMonitorV2. Window rectangles, UI Automation,
    // pointer positions and monitor rectangles therefore share physical pixels,
    // including negative virtual-desktop origins. Never scale these by WPF DPI.
    internal sealed record Monitor(int Number,string Device,Rectangle Bounds,bool Primary);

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
