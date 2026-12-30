using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Only visible BGR bytes participate. A partial bitmap lock can retain the
// parent image's stride, while a fresh crop has its own row padding.
internal static class DisplayPatch{
    // Deskew can inflate the height of a long word at one OCR scale.
    // Only reconcile coincident centers and comparable widths across scales.
    internal static bool SameCenter(RectangleF a,RectangleF b)=>
        Math.Abs(a.Left+a.Right-b.Left-b.Right)<=3 && Math.Abs(a.Top+a.Bottom-b.Top-b.Bottom)<=3 &&
        Math.Min(a.Width,b.Width)>=.85f*Math.Max(a.Width,b.Width) &&
        Math.Min(a.Height,b.Height)>=.5f*Math.Max(a.Height,b.Height);

    internal static Rectangle Context(RectangleF box,Size image,Point center){
        if(Crop(box,image,center).IsEmpty)return Rectangle.Empty;
        // Include neighboring glyphs, e.g. a sign or unit added outside the
        // recognized ink while another display is still being read.
        return Crop(RectangleF.Inflate(box,Math.Clamp(box.Height,4,64),2),image,center);
    }

    internal static Rectangle Crop(RectangleF box,Size image,Point center){
        if(!float.IsFinite(box.Left) || !float.IsFinite(box.Top) ||
           !float.IsFinite(box.Right) || !float.IsFinite(box.Bottom) || box.IsEmpty)
            return Rectangle.Empty;
        var clipped=RectangleF.Intersect(box,new RectangleF(Point.Empty,image));
        if(clipped.IsEmpty)return Rectangle.Empty;
        var crop=Rectangle.FromLTRB((int)Math.Floor(clipped.Left),(int)Math.Floor(clipped.Top),
            (int)Math.Ceiling(clipped.Right),(int)Math.Ceiling(clipped.Bottom));
        return crop.Contains(center)?crop:Rectangle.Empty;
    }

    internal static byte[] Rows(IntPtr origin,int stride,Size size){
        int row=checked(size.Width*3);
        if(origin==IntPtr.Zero || row<=0 || size.Height<=0 || Math.Abs((long)stride)<row)
            throw new ArgumentException("Invalid display crop.");
        byte[] bytes=new byte[checked(row*size.Height)];
        for(int y=0;y<size.Height;y++)
            Marshal.Copy(IntPtr.Add(origin,checked(y*stride)),bytes,y*row,row);
        return bytes;
    }
}
