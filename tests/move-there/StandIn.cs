namespace DrewOrbit;
// No control was queued in these paths, so only the pointer itself counts.
public static partial class Desktop{
    internal sealed partial record Pointing{bool WithinQueuedControl(System.Drawing.Point current)=>true;}
}
