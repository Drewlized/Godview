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
        // Someone who is moving the mouse right now keeps it.
        var start=Measure();await Task.Delay(150,token).ConfigureAwait(false);
        if(!start.SameInput(Measure()) || !GetCursorPos(out var rests) || rests.X!=start.Cursor.X || rests.Y!=start.Cursor.Y)return "";
        // Only this window is looked at and the little ones the same program opens for it, never what lies beside them.
        var area=Rectangle.Intersect(new(point.X-340,point.Y-110,680,240),Rectangle.FromLTRB((int)bounds.Left,(int)bounds.Top,(int)bounds.Right,(int)bounds.Bottom));
        if(area.Width<40 || area.Height<30)return "";
        static Bitmap Copy(Rectangle part){
            using var own=OwnOverlay.LeaveOut();HiddenCover.Settle();
            var picture=new Bitmap(part.Width,part.Height,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(picture))g.CopyFromScreen(part.Location,Point.Empty,part.Size);
            return picture;
        }
        using var before=Copy(area);var open=Little(h);
        // Some programs only start to wait once the mouse moves over the icon, not when it appears there.
        PlaceCursor(point.X-2,point.Y);await Task.Delay(30,token).ConfigureAwait(false);PlaceCursor(point.X,point.Y);
        var placed=Measure();Bitmap? shown=null;
        try{
            Rectangle found=default,last=default;bool apart=false;int still=0;
            for(int i=0;i<24;i++){
                await Task.Delay(60,token).ConfigureAwait(false);
                if(!placed.SameInput(Measure()) || !GetCursorPos(out var now) || now.X!=point.X || now.Y!=point.Y)return "";
                // In most programs the text is a window of its own, which may also stand below the edge of the big one.
                var own=Little(h).Except(open).Select(w=>w.Box).Where(b=>HintArea.Near(b,point)).FirstOrDefault();
                shown?.Dispose();shown=Copy(own.IsEmpty?area:own);apart=!own.IsEmpty;
                found=own.IsEmpty?HintArea.Changed(before,shown,new(point.X-area.X,point.Y-area.Y)):own;
                // Many of them fade in. A window has its full size from the start, so it gets longer.
                still=!found.IsEmpty && found==last?still+1:0;last=found;
                if(still>=(apart?4:1))break;
            }
            if(found.IsEmpty || shown==null)return "";
            if(apart)found.Location=Point.Empty;
            using var big=new Bitmap(found.Width*2,found.Height*2,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(big)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(shown,new Rectangle(Point.Empty,big.Size),found,GraphicsUnit.Pixel);
            }
            var words=new List<DetailReader.Word>();
            await DetailReader.Read(big,"",token,false,words).ConfigureAwait(false);
            return SmallIcon.HintName(words.Select(w=>(w.Text,w.Bounds)).ToArray());
        }finally{
            shown?.Dispose();
            if(GetCursorPos(out var now) && now.X==point.X && now.Y==point.Y)PlaceCursor(start.Cursor.X,start.Cursor.Y);
        }
    }
    // The visible windows of the same program that are no bigger than such a text.
    static HashSet<(IntPtr Window,Rectangle Box)> Little(IntPtr h){
        GetWindowThreadProcessId(h,out uint program);var all=new HashSet<(IntPtr,Rectangle)>();
        EnumWindows((w,_)=>{
            if(w!=h && IsWindowVisible(w) && GetWindowThreadProcessId(w,out uint one)!=0 && one==program && GetWindowRect(w,out var r)){
                var box=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
                if(box.Width is >=16 and <=720 && box.Height is >=10 and <=260)all.Add((w,box));
            }
            return true;
        },IntPtr.Zero);
        return all;
    }
}
internal static class HintArea{
    internal static bool Near(Rectangle box,Point mouse)=>Rectangle.Inflate(box,60,60).Contains(mouse);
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
