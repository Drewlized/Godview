using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;
public static partial class Desktop{
    // What the program itself calls the place: the mouse rests there, the little text that appears is read, and the
    // mouse goes back. Nothing is pressed. Empty when no text comes, or when the person touches the mouse or a key.
    internal static async Task<string> Hint(IntPtr h,int x,int y,CancellationToken token){
        var bounds=RequireView(h).Bounds;var point=ImagePoint(bounds,x,y);
        if(Target(0)!=h || TopAt(point)!=h || InputHeld())return "";
        var start=Measure();
        // Only this window is looked at, never what lies beside it.
        var area=Rectangle.Intersect(new(point.X-340,point.Y-110,680,240),Rectangle.FromLTRB((int)bounds.Left,(int)bounds.Top,(int)bounds.Right,(int)bounds.Bottom));
        if(area.Width<40 || area.Height<30)return "";
        Bitmap Copy(){
            using var own=OwnOverlay.LeaveOut();
            var picture=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(picture))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            return picture;
        }
        using var before=Copy();
        // Some programs only start to wait once the mouse moves over the icon, not when it appears there.
        PlaceCursor(point.X-2,point.Y);await Task.Delay(30,token).ConfigureAwait(false);PlaceCursor(point.X,point.Y);
        var placed=Measure();Bitmap? shown=null;
        try{
            Rectangle found=default,last=default;
            for(int i=0;i<24;i++){
                await Task.Delay(60,token).ConfigureAwait(false);
                if(!placed.SameInput(Measure()) || !GetCursorPos(out var now) || now.X!=point.X || now.Y!=point.Y)return "";
                shown?.Dispose();shown=Copy();
                found=HintArea.Changed(before,shown,new(point.X-area.X,point.Y-area.Y));
                // It stands still when two looks agree. Many of them fade in.
                if(!found.IsEmpty && found==last)break;
                last=found;
            }
            if(found.IsEmpty || shown==null)return "";
            using var big=new Bitmap(found.Width*2,found.Height*2,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(big)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(shown,new Rectangle(Point.Empty,big.Size),found,GraphicsUnit.Pixel);
            }
            var words=new List<DetailReader.Word>();
            await DetailReader.Read(big,"",token,false,words).ConfigureAwait(false);
            return DrewOrbit.Spot.HintName(words.Select(w=>(w.Text,w.Bounds)).ToArray());
        }finally{
            shown?.Dispose();
            if(GetCursorPos(out var now) && now.X==point.X && now.Y==point.Y)PlaceCursor(start.Cursor.X,start.Cursor.Y);
        }
    }
}
internal static class HintArea{
    // Where the picture changed, without the icon under the mouse, which often lights up.
    internal static Rectangle Changed(Bitmap before,Bitmap after,Point mouse){
        int w=before.Width,h=before.Height;byte[] a=Bytes(before),b=Bytes(after);int stride=a.Length/h,left=w,top=h,right=-1,bottom=-1,count=0;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            if(Math.Abs(x-mouse.X)<24 && Math.Abs(y-mouse.Y)<24)continue;
            int i=y*stride+x*3;
            if(Math.Abs(a[i]-b[i])<24 && Math.Abs(a[i+1]-b[i+1])<24 && Math.Abs(a[i+2]-b[i+2])<24)continue;
            count++;left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        return count<60 || right-left<16 || bottom-top<9?default:Rectangle.FromLTRB(left,top,right+1,bottom+1);
    }
    static byte[] Bytes(Bitmap picture){
        var data=picture.LockBits(new(Point.Empty,picture.Size),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try{var all=new byte[data.Stride*picture.Height];System.Runtime.InteropServices.Marshal.Copy(data.Scan0,all,0,all.Length);return all;}finally{picture.UnlockBits(data);}
    }
}
