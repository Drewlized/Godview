using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
// Finds what the person named by its look in a window that is too large for one picture.
// The request that asks the model for the spot is SmallIcon.Look. This file only chooses what it is shown.
internal static partial class SpotFinder{
    // The first part of the window in which the model sees what was named, as a spot in the whole window.
    // Prefer Each with a check of every spot: on a made-up 4K screen the first spot was the right icon
    // for 9 of 30 icons, and one of the spots was right for 16 of 30 (Qwen3-VL 4B).
    internal static async Task<(int X,int Y)?> First(Brain brain,IntPtr h,string named,CancellationToken token){
        await foreach(var spot in Each(brain,h,named,token))return spot;
        return null;
    }
    // One spot for each part in which the model sees it, in reading order. A part full of other icons
    // gave a spot for an icon it does not hold 44 of 60 times, so the caller checks each spot and asks
    // for the next when its check fails. The next part is only looked at when the next spot is asked for.
    // A window that cannot be captured throws what Operator.Capture throws.
    internal static async IAsyncEnumerable<(int X,int Y)> Each(Brain brain,IntPtr h,string named,[EnumeratorCancellation] CancellationToken token){
        // One picture for all parts, so they show the same moment.
        using var picture=await Task.Run(()=>Decode(Operator.Capture(h,native:true)),token);
        foreach(var part in Parts(picture.Width,picture.Height)){
            token.ThrowIfCancellationRequested();
            if(await SmallIcon.Look(brain,Cut(picture,part),named,token) is {} at)
                yield return Whole(picture.Size,part,at);
        }
    }
    static Bitmap Decode(string jpeg){
        using var stream=new MemoryStream(Convert.FromBase64String(jpeg));
        using var loaded=new Bitmap(stream);
        return new Bitmap(loaded); // A bitmap read from a stream needs that stream for as long as it lives.
    }
    static readonly ImageCodecInfo Jpeg=Array.Find(ImageCodecInfo.GetImageEncoders(),c=>c.FormatID==ImageFormat.Jpeg.Guid)!;
    // The part at its own size. The picture has been a JPEG once already, so this one loses little more.
    internal static string Cut(Bitmap picture,Rectangle part){
        using var cut=picture.Clone(part,PixelFormat.Format24bppRgb);
        using var stream=new MemoryStream();
        using var settings=new EncoderParameters(1);
        settings.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,92L);
        cut.Save(stream,Jpeg,settings);
        return Convert.ToBase64String(stream.GetBuffer(),0,checked((int)stream.Length));
    }
}
