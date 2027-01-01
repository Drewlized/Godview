using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

internal static class ThumbnailTiming
{
    // The same clock governs recognition and the last check before input.
    internal static int FrameLifetime(bool slowModel)=>slowModel?40000:18000;
    // Only the model's copy is reduced. Full-resolution observation data
    // is still required for duration OCR, identity and the pre-click checks.
    internal static (int Width,int Height) PreviewSize(int width,int height){
        if(width<=0 || height<=0)throw new ArgumentOutOfRangeException();
        double scale=Math.Min(1.0,1280d/Math.Max(width,height));
        return (Math.Max(1,(int)Math.Round(width*scale)),Math.Max(1,(int)Math.Round(height*scale)));
    }
    internal static int ReadBudget(long age,bool slowModel){
        int limit=FrameLifetime(slowModel)-3000; // Allow a fresh observation and final UIA checks.
        return age<0 || age>=limit?0:limit-(int)age;
    }
}

public partial class Popup
{
    static async Task<T> ReadThumbnail<T>(Func<CancellationToken,Task<T>> read,long frameAt,bool slowModel,CancellationToken token){
        token.ThrowIfCancellationRequested();
        int remaining=ThumbnailTiming.ReadBudget(Environment.TickCount64-frameAt,slowModel);
        if(remaining==0)throw new PlanningTimeout();
        var proposal=await ControlPlan(read,token,remaining);
        if(ThumbnailTiming.ReadBudget(Environment.TickCount64-frameAt,slowModel)==0)throw new PlanningTimeout();
        return proposal;
    }
}
