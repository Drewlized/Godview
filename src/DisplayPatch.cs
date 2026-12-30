using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Only visible BGR bytes participate. A partial bitmap lock can retain the
// parent image's stride, while a fresh crop has its own row padding.
internal static class DisplayPatch{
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
