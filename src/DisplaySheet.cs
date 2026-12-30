using System;
using System.Drawing;

namespace DrewOrbit;

// The image rectangle is in composite pixels; Native is in physical desktop pixels.
internal sealed record DisplayTile(Rectangle Native,Rectangle Image)
{
    internal bool ToDesktop(Point imagePoint,out Point desktop)
    {
        desktop=Point.Empty;
        if(!Image.Contains(imagePoint) || Native.Width<=0 || Native.Height<=0)return false;
        desktop=new Point(Native.Left+(int)(((imagePoint.X-Image.Left)+.5)*Native.Width/Image.Width),
            Native.Top+(int)(((imagePoint.Y-Image.Top)+.5)*Native.Height/Image.Height));
        return true;
    }
    internal bool ToImage(Point desktop,out Point imagePoint)
    {
        imagePoint=Point.Empty;
        if(!Native.Contains(desktop) || Image.Width<=0 || Image.Height<=0)return false;
        imagePoint=new Point(Image.Left+(int)((double)(desktop.X-Native.Left)*Image.Width/Native.Width),
            Image.Top+(int)((double)(desktop.Y-Native.Top)*Image.Height/Native.Height));
        return true;
    }
}

internal static class DisplaySheet
{
    internal static Size Fit(Size source,int width,int height)
    {
        if(source.Width<=0 || source.Height<=0 || width<=0 || height<=0)return Size.Empty;
        double ratio=Math.Min((double)width/source.Width,(double)height/source.Height);
        return new Size(Math.Max(1,(int)Math.Round(source.Width*ratio)),Math.Max(1,(int)Math.Round(source.Height*ratio)));
    }
    internal static DisplayTile Tile(Rectangle native,int index,int cellWidth,int cellHeight)
    {
        var size=Fit(native.Size,cellWidth,cellHeight);
        if(index<0 || size.IsEmpty)throw new ArgumentException("Invalid display sheet geometry.");
        return new DisplayTile(native,new Rectangle(checked(index*cellWidth+(cellWidth-size.Width)/2),
            (cellHeight-size.Height)/2,size.Width,size.Height));
    }
}
