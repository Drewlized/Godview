using System.Diagnostics;
using System.Threading;
namespace DrewOrbit;

// The screen keeps showing a hidden window until it is drawn again. Anything that
// copies the screen calls Settle first, so it never copies Godview over the page.
internal static class HiddenCover{
    internal const int Ms=85;
    static long at; // 0 until a window was hidden.
    internal static void Note()=>Interlocked.Exchange(ref at,Stopwatch.GetTimestamp());
    internal static int Left(){
        long then=Interlocked.Read(ref at);
        if(then==0)return 0;
        double left=Ms-Stopwatch.GetElapsedTime(then).TotalMilliseconds;
        return left<=0?0:(int)System.Math.Ceiling(left);
    }
    internal static void Settle(){if(Left() is >0 and var left)Thread.Sleep(left);}
}
