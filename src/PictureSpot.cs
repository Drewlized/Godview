using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DrewOrbit;

// Rules for a place that can only be seen in the picture. Nothing here reads a window or sends input.
internal static class PictureSpot
{
    internal const int Across=32,Down=16;
    // Average brightness of a grid around the spot. Small enough to notice another icon,
    // coarse enough to ignore the noise of a compressed picture.
    internal static bool Same(byte[] before,byte[] now){
        if(before.Length!=Across*Down || now.Length!=before.Length)return false;
        int sum=0,most=0;
        for(int i=0;i<before.Length;i++){int d=Math.Abs(before[i]-now[i]);sum+=d;most=Math.Max(most,d);}
        return most<=24 && sum<=3*before.Length;
    }
    internal static bool Empty(byte[] patch)=>patch.Length==0 || patch.Max()-patch.Min()<10;

    // The words drawn at the spot, as one label. Words further along the same line join only when they touch.
    internal static string Label(IReadOnlyList<(string Text,RectangleF Box)> words,PointF spot){
        int at=-1;
        for(int i=0;i<words.Count && at<0;i++)
            if(RectangleF.Inflate(words[i].Box,8,6).Contains(spot))at=i;
        if(at<0)return "";
        var line=words.Where(w=>w.Box.Top<words[at].Box.Bottom && w.Box.Bottom>words[at].Box.Top).OrderBy(w=>w.Box.Left).ToList();
        int first=line.IndexOf(words[at]),last=first;
        float gap=words[at].Box.Height*.9f;
        while(first>0 && line[first].Box.Left-line[first-1].Box.Right<=gap)first--;
        while(last<line.Count-1 && line[last+1].Box.Left-line[last].Box.Right<=gap)last++;
        return string.Join(" ",line.Skip(first).Take(last-first+1).Select(w=>w.Text.Trim()));
    }
    // An icon without words can still sit beside its name, such as a bin next to "Delete".
    internal static string Nearby(IReadOnlyList<(string Text,RectangleF Box)> words,PointF spot)=>
        string.Join(" ",words.Where(w=>RectangleF.Inflate(w.Box,70,34).Contains(spot)).Select(w=>w.Text.Trim()));

    // Windows turns this back into a pixel by rounding down.
    internal static int Absolute(int pixel,int origin,int size)=>(int)(((long)(pixel-origin)*65536+size-1)/size);
}
