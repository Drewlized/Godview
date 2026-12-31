using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace DrewOrbit;

// A mirrored photo, a new filter or the next slide changes no control and no text. Only the picture of the window shows it.
// Two pictures are compared small and grey, so a pressed button, a blinking cursor or a clock is not enough.
internal static class PictureChange
{
    const int Wide=48,High=27;
    /// <summary>Of 1,296 parts, this many have to look different: about one and a half percent of the window.</summary>
    internal const int Enough=20;
    const int Step=12;

    /// <summary>The window as a small grey picture, or null when there is none to read.</summary>
    internal static byte[]? Small(string? jpeg)
    {
        if(string.IsNullOrEmpty(jpeg))return null;
        try{
            using var stream=new MemoryStream(Convert.FromBase64String(jpeg));
            using var full=new Bitmap(stream);
            using var small=new Bitmap(Wide,High,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(small)){g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(full,new Rectangle(0,0,Wide,High));}
            var grey=new byte[Wide*High];
            for(int y=0;y<High;y++)for(int x=0;x<Wide;x++){var c=small.GetPixel(x,y);grey[y*Wide+x]=(byte)((c.R*3+c.G*6+c.B)/10);}
            return grey;
        }catch(Exception e)when(e is ArgumentException or FormatException or System.Runtime.InteropServices.ExternalException){return null;}
    }
    internal static bool Seen(byte[]? before,byte[]? after)
    {
        if(before==null || after==null || before.Length!=after.Length)return false;
        int moved=0;
        for(int i=0;i<before.Length;i++)if(Math.Abs(before[i]-after[i])>=Step)moved++;
        return moved>=Enough;
    }
}
