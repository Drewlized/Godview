namespace DrewOrbit;

internal static class MotionPolicy{
    internal static bool Follow(bool? saved)=>saved??true;
    internal static bool Still(bool followWindows,bool windowsAnimations)=>followWindows && !windowsAnimations;
    internal static bool Reduced(bool slow,bool followWindows,bool windowsAnimations)=>slow || Still(followWindows,windowsAnimations);
}
