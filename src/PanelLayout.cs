using System.Drawing;
using System.Linq;

namespace DrewOrbit;
public static partial class Desktop{
    // The manifest opts into PerMonitorV2. Window rectangles, UI Automation,
    // pointer positions and monitor rectangles therefore share physical pixels,
    // including negative virtual-desktop origins. Never scale these by WPF DPI.
    internal sealed record Monitor(int Number,string Device,Rectangle Bounds,bool Primary);

    internal sealed record SearchSnapshot(Monitor[] Layout,long RecapturedAt){
        internal bool IsCurrent(Monitor[] current,long now)=>
            CanReusePanels(Layout,current,now-RecapturedAt);
    }

    // Two devices can occupy the same rectangle across a display change.
    // Bind a cached frame to the entire numbered layout used for its captions.
    internal static bool CanReusePanels(Monitor[] captured,Monitor[] requested,long ageMs)=>
        ageMs is >=0 and <375 && captured.Length>0 && captured.SequenceEqual(requested);
}
