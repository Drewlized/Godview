using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// A scripted desktop for the real Capture code. No real window or screen is read.
sealed class Scene{
    internal static Scene Now=new();
    internal Rectangle Window;
    internal Func<int,int,byte> Draw=(_,_)=>0,OnScreen=(_,_)=>0;
    internal readonly List<Rectangle> Behind=new();
    internal int Style,Backdrop=1,Copies;
    internal bool Shaped,BehindFails,Front=true;
    internal Exception? CopyError;
    internal Action? DuringCopy;
    internal Bitmap? Saved;
}
namespace DrewOrbit{
    // The scripted windows are drawn at their real size.
    static class WindowPicture{internal static Size Drawn(nint h,Size seen)=>seen;internal static void Enlarge(Bitmap small,Bitmap seen){}}
    static class Desktop{internal static bool Viewable(nint h)=>true;internal static nint TopAt(Point p)=>1;}
    static class OwnOverlay{internal static bool SeeThrough(nint h)=>false;internal static IDisposable LeaveOut()=>new MemoryStream();}
    static class TeachOverlay{internal static bool Owns(nint h)=>false;}
    internal static partial class Operator{
        struct Bounds{public int L,T,R,B;}
        static Rectangle At(nint h)=>h==1?Scene.Now.Window:Scene.Now.Behind[(int)h-2];
        static bool GetWindowRect(nint h,out Bounds r){
            r=default;if(h>1 && Scene.Now.BehindFails)return false;
            var b=At(h);r=new(){L=b.Left,T=b.Top,R=b.Right,B=b.Bottom};return true;
        }
        static nint GetWindow(nint h,uint way)=>way==2 && h<=Scene.Now.Behind.Count?h+1:0;
        static bool PrintWindow(nint h,nint dc,int flags){Graphics.Printing!.Paint(Scene.Now.Draw);return true;}
        static bool IsIconic(nint h)=>false;
        static bool IsWindowVisible(nint h)=>true;
        static nint GetForegroundWindow()=>Scene.Now.Front?1:9;
        static nint WindowFromPoint(Point p)=>1;
        static nint GetAncestor(nint h,uint flag)=>h;
        static int GetWindowLong(nint h,int index)=>Scene.Now.Style;
        static int GetWindowRgnBox(nint h,out Bounds box){box=default;return Scene.Now.Shaped?3:0;}
        static int GetClassName(nint h,System.Text.StringBuilder name,int length){name.Append("Fixture");return 7;}
        static int DwmGetWindowAttribute(nint h,int kind,out int value,int length){value=kind==38?Scene.Now.Backdrop:0;return 0;}
        static int DwmGetWindowAttribute(nint h,int kind,out Bounds value,int length)=>GetWindowRect(h,out value)?0:1;
    }
}
namespace System.Windows.Forms{static class SystemInformation{internal static Rectangle VirtualScreen=>new(0,0,1920,1080);}}
namespace System.Drawing{
    static class Brushes{internal static readonly object Black=new();}
    sealed class Graphics:IDisposable{
        internal static Bitmap? Printing;
        Bitmap to=null!;
        internal static Graphics FromImage(Bitmap b)=>new(){to=b};
        internal nint GetHdc(){Printing=to;return 1;}
        internal void ReleaseHdc(nint dc)=>Printing=null;
        internal void Clear(Color c)=>to.Paint((_,_)=>c.R);
        internal void CopyFromScreen(int x,int y,int toX,int toY,Size size){
            Scene.Now.Copies++;
            if(Scene.Now.CopyError is {} e)throw e;
            to.Paint(Scene.Now.OnScreen);Scene.Now.DuringCopy?.Invoke();
        }
        internal void FillRectangle(object brush,int x,int y,int w,int h){}
        public void Dispose(){}
    }
    sealed class Bitmap:IDisposable{
        internal readonly int Width,Height,Stride;
        readonly byte[] data;
        GCHandle pin;
        internal Size Size=>new(Width,Height);
        internal Bitmap(int w,int h,PixelFormat format){Width=w;Height=h;Stride=(w*3+3)/4*4;data=new byte[Stride*h];}
        internal Bitmap(Bitmap from,int w,int h):this(w,h,PixelFormat.Format24bppRgb)=>throw new NotSupportedException();
        internal void Paint(Func<int,int,byte> shade){for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)data.AsSpan(y*Stride+x*3,3).Fill(shade(x,y));}
        internal Color GetPixel(int x,int y){int i=y*Stride+x*3;return Color.FromArgb(data[i+2],data[i+1],data[i]);}
        internal BitmapData LockBits(Rectangle area,ImageLockMode mode,PixelFormat format){
            pin=GCHandle.Alloc(data,GCHandleType.Pinned);return new(){Scan0=pin.AddrOfPinnedObject(),Stride=Stride,Height=Height};
        }
        internal void UnlockBits(BitmapData d)=>pin.Free();
        internal void Save(Stream to,ImageFormat format)=>Scene.Now.Saved=this;
        public void Dispose(){}
    }
}
namespace System.Drawing.Imaging{
    enum PixelFormat{Format24bppRgb}
    enum ImageLockMode{ReadOnly,ReadWrite}
    enum ImageFormat{Jpeg}
    sealed class BitmapData{internal nint Scan0;internal int Stride,Height;}
}
