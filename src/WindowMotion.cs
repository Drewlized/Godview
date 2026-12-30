using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;

namespace DrewOrbit;

// Evidence for a description only. Never expose a predicted point to action routing.
internal static class WindowMotion
{
    const int Patch=16, Radius=48;
    static unsafe int Gray(BitmapData image,int x,int y){
        byte* p=(byte*)image.Scan0+y*image.Stride+x*3;
        return (p[0]+2*p[1]+p[2])/4;
    }

    // Reject repeated patterns even when one copy has a slightly lower JPEG error.
    static Point? Match(ReadOnlySpan<byte> patch,BitmapData image,int x,int y,CancellationToken token){
        Point? match=null;
        int best=int.MaxValue;
        for(int j=Math.Max(0,y-Radius);j<=Math.Min(image.Height-Patch,y+Radius);j++){
            token.ThrowIfCancellationRequested();
            for(int i=Math.Max(0,x-Radius);i<=Math.Min(image.Width-Patch,x+Radius);i++){
                // Four interior samples reject unrelated locations before the full sum.
                if(Math.Abs(patch[9]-Gray(image,i+2,j+2))+Math.Abs(patch[14]-Gray(image,i+12,j+2))+
                   Math.Abs(patch[49]-Gray(image,i+2,j+12))+Math.Abs(patch[54]-Gray(image,i+12,j+12))>180)continue;
                int error=0;
                for(int n=0;n<64 && error<=64*14;n++)
                    error+=Math.Abs(patch[n]-Gray(image,i+2*(n%8),j+2*(n/8)));
                if(error>64*14)continue;
                if(match is {} prior && (Math.Abs(prior.X-i)>2 || Math.Abs(prior.Y-j)>2))return null;
                if(error<best){best=error;match=new Point(i,j);}
            }
        }
        return best<=64*9?match:null;
    }

    internal static string Estimate(Bitmap earlier,Bitmap middle,Bitmap later,Rectangle area,
        long firstMs,long lastMs,CancellationToken token){
        token.ThrowIfCancellationRequested();
        if(earlier.Size!=middle.Size || later.Size!=middle.Size ||
           firstMs is <80 or >1000 || lastMs is <80 or >1000)return "";
        var full=new Rectangle(Point.Empty,middle.Size);
        area.Intersect(full);
        BitmapData Lock(Bitmap image)=>image.LockBits(full,ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        var a=Lock(earlier);
        try{
            var b=Lock(middle);
            try{
                var c=Lock(later);
                try{return Track(a,b,c,area,(double)lastMs/firstMs,token);}
                finally{later.UnlockBits(c);}
            }finally{middle.UnlockBits(b);}
        }finally{earlier.UnlockBits(a);}
    }

    static string Track(BitmapData a,BitmapData b,BitmapData c,Rectangle area,double ratio,CancellationToken token){
        Span<byte> patch=stackalloc byte[64];
        int tried=0,votes=0,dx=0,dy=0,anchorX=0,anchorY=0;
        for(int y=area.Top;y<=area.Bottom-Patch && tried<10;y+=Patch){
            token.ThrowIfCancellationRequested();
            for(int x=area.Left;x<=area.Right-Patch && tried<10;x+=Patch){
                int low=255,high=0,left=0,right=0;
                for(int n=0;n<64;n++){
                    int i=x+2*(n%8),j=y+2*(n/8);
                    int value=Gray(b,i,j);
                    patch[n]=(byte)value;
                    low=Math.Min(low,value);high=Math.Max(high,value);
                    left+=Math.Abs(value-Gray(a,i,j));
                    right+=Math.Abs(value-Gray(c,i,j));
                }
                if(high-low<65 || Math.Min(left,right)<64*20)continue;
                tried++;
                if(Match(patch,b,x,y,token)!=new Point(x,y) ||
                   Match(patch,a,x,y,token) is not {} start ||
                   Match(patch,c,x,y,token) is not {} end)continue;
                // Predict the held-out third observation, then check against actual pixels.
                int u=end.X-start.X,v=end.Y-start.Y;
                if(Math.Max(Math.Abs(u),Math.Abs(v))<8 ||
                   Math.Abs(x+(x-start.X)*ratio-end.X)>3 ||
                   Math.Abs(y+(y-start.Y)*ratio-end.Y)>3)continue;
                if(votes>0 && (Math.Abs(dx-u)>3 || Math.Abs(dy-v)>3))return "";
                if(votes==0){anchorX=x;anchorY=y;}
                dx=u;dy=v;votes++;
            }
        }
        if(votes<2)return "";
        // Distinct edges around a periodic interior are insufficient evidence.
        // Check both sides of the first match, independent of scan direction.
        for(int y=anchorY-64;y<=anchorY+64;y+=Patch){
            token.ThrowIfCancellationRequested();
            for(int x=anchorX-64;x<=anchorX+64;x+=Patch){
                if(x<Math.Abs(dx) || y<Math.Abs(dy) || x+Patch+Math.Abs(dx)>b.Width || y+Patch+Math.Abs(dy)>b.Height)continue;
                int error=0,low=255,high=0;
                for(int n=0;n<64 && error<=64*9;n++){
                    int i=x+2*(n%8),j=y+2*(n/8),value=Gray(b,i,j);
                    low=Math.Min(low,value);high=Math.Max(high,value);
                    error+=Math.Abs(value-Gray(b,i+dx,j+dy));
                }
                if(high-low>=65 && error<=64*9)return "";
            }
        }
        string horizontal=Math.Abs(dx)*2<Math.Abs(dy)?"":dx>0?"right":"left";
        string vertical=Math.Abs(dy)*2<Math.Abs(dx)?"":dy>0?"down":"up";
        return (vertical+" "+horizontal).Trim();
    }
}
