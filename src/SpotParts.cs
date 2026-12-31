using System;
using System.Collections.Generic;
using System.Drawing;

namespace DrewOrbit;
// A window that is too large for one picture is shown to the model in parts at full size.
// Shrinking the whole window instead halves a 16 pixel icon on a 4K screen, and the model
// then points at the wrong place for most of them.
internal static partial class SpotFinder{
    // The largest part that was measured to work is 1920 by 1080. These leave room for the shared edge.
    internal const int MostPixels=2_400_000,LongestSide=2100;
    // Each part reaches this far past its share, so a control on a seam is whole in one of them.
    internal const int Shared=96;

    // The fewest parts of equal size that cover a picture of this size, in reading order.
    internal static Rectangle[] Parts(int width,int height){
        if(width<1 || height<1)return [];
        for(int count=1;count<=64;count++){
            (int Columns,int Rows)? grid=null;
            int shortest=int.MaxValue;
            for(int columns=1;columns<=count;columns++){
                if(count%columns!=0)continue;
                var (w,h)=PartSize(width,height,columns,count/columns);
                if((long)w*h>MostPixels || Math.Max(w,h)>LongestSide || Math.Max(w,h)>=shortest)continue;
                shortest=Math.Max(w,h);grid=(columns,count/columns);
            }
            if(grid is not {} g)continue;
            var (pw,ph)=PartSize(width,height,g.Columns,g.Rows);
            var parts=new List<Rectangle>();
            for(int row=0;row<g.Rows;row++)for(int column=0;column<g.Columns;column++)
                parts.Add(new Rectangle(Start(width,pw,g.Columns,column),Start(height,ph,g.Rows,row),pw,ph));
            return parts.ToArray();
        }
        return []; // Larger than any window that can be captured.
    }
    static (int Width,int Height) PartSize(int width,int height,int columns,int rows)=>
        (columns==1?width:Math.Min(width,(width+columns-1)/columns+Shared),rows==1?height:Math.Min(height,(height+rows-1)/rows+Shared));
    // The parts are spread evenly from the first edge to the last.
    static int Start(int whole,int part,int count,int index)=>count==1?0:(int)((long)(whole-part)*index/(count-1));

    // A spot in a part, 0 to 1000 across that part, as a spot in the whole picture, 0 to 1000 across it.
    // Both are read the way Desktop.ImagePoint reads them, so the press lands on the pixel the model meant.
    internal static (int X,int Y) Whole(Size picture,Rectangle part,(int X,int Y) at)=>
        (Grid(part.Left+Pixel(at.X,part.Width),picture.Width),Grid(part.Top+Pixel(at.Y,part.Height),picture.Height));
    internal static int Pixel(int grid,int length)=>(int)Math.Round(Math.Clamp(grid,0,1000)*(length-1)/1000d);
    static int Grid(int pixel,int length)=>length<=1?0:(int)Math.Round(pixel*1000d/(length-1));
}
