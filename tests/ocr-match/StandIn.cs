// Stand-ins for GDI+ and Windows OCR. The tile rectangle travels in the first pixel bytes.
using System;using System.Collections.Generic;using System.Linq;using System.Runtime.InteropServices;using System.Threading.Tasks;
namespace System.Drawing.Imaging{ public enum PixelFormat{Format32bppRgb,Format24bppRgb} public enum ImageLockMode{ReadOnly}
 public class BitmapData{public nint Scan0;public int Stride,Width,Height;} }
namespace System.Drawing.Drawing2D{ public enum CompositingMode{SourceCopy} public enum PixelOffsetMode{Half} public enum InterpolationMode{NearestNeighbor,HighQualityBicubic} }
namespace System.Drawing{ using Imaging;using Drawing2D; public enum GraphicsUnit{Pixel}
 public class Bitmap:IDisposable{ public int Width,Height;public Rectangle Tile;public int Scale=1; nint mem; public static Func<Rectangle,int> Paint=_=>0; public Size Size=>new(Width,Height);
  public Bitmap(int w,int h,PixelFormat f=0){Width=w;Height=h;}
  public Color GetPixel(int x,int y)=>Color.White;
  public BitmapData LockBits(Rectangle r,ImageLockMode m,PixelFormat f){int bpp=f==PixelFormat.Format24bppRgb?3:4;int st=(r.Width*bpp+3)/4*4;mem=Marshal.AllocHGlobal(st*r.Height);unsafe{new Span<byte>((void*)mem,st*r.Height).Clear();}
   Marshal.Copy(new[]{Tile.X,Tile.Y,Tile.Width,Tile.Height,Scale},0,mem,5);Marshal.WriteInt32(mem,20,Paint(r));return new(){Scan0=mem,Stride=st,Width=r.Width,Height=r.Height};}
  public void UnlockBits(BitmapData d)=>Marshal.FreeHGlobal(d.Scan0); public void Dispose(){} }
 public class Graphics:IDisposable{ Bitmap b=null!; public static Graphics FromImage(Bitmap x)=>new(){b=x}; public void Clear(Color c){} public CompositingMode CompositingMode{set{}} public PixelOffsetMode PixelOffsetMode{set{}} public InterpolationMode InterpolationMode{set{}}
  public void DrawImage(Bitmap src,Rectangle d,Rectangle s,GraphicsUnit u){b.Tile=s;b.Scale=d.Width/s.Width;} public void Dispose(){} } }
namespace System.Runtime.InteropServices.WindowsRuntime{ public record Buf(byte[] Data); public static class X{public static Buf AsBuffer(this byte[] a,int o,int n)=>new(a[..Math.Min(n,64)]);} }
namespace Windows.Foundation{ public struct Rect{public double X,Y,Width,Height;} }
namespace Windows.Graphics.Imaging{ public enum BitmapPixelFormat{Bgra8} public enum BitmapAlphaMode{Ignore}
 public class SoftwareBitmap:IDisposable{public int PixelWidth,PixelHeight;public int[] H=new int[5];public void Dispose(){}
 public static SoftwareBitmap CreateCopyFromBuffer(System.Runtime.InteropServices.WindowsRuntime.Buf b,BitmapPixelFormat p,int w,int h,BitmapAlphaMode m){var s=new SoftwareBitmap{PixelWidth=w,PixelHeight=h};Buffer.BlockCopy(b.Data,0,s.H,0,20);return s;}} }
namespace Windows.Media.Ocr{ using Windows.Foundation;using Windows.Graphics.Imaging;using System.Drawing;
 public class OcrWord{public string Text="";public Rect BoundingRect;} public class OcrLine{public List<OcrWord> Words=new();public string Text=>string.Join(" ",Words.Select(w=>w.Text));}
 public class OcrResult{public double? TextAngle;public List<OcrLine> Lines=new();public string Text=>"";}
 public class OcrEngine{public static uint MaxImageDimension=10000;public static Func<int,Rectangle,IEnumerable<(string,RectangleF)>> Scene=null!;public static OcrEngine TryCreateFromUserProfileLanguages()=>new();
  public static int Reads; public Task<OcrResult> RecognizeAsync(SoftwareBitmap b){Reads++;var t=new Rectangle(b.H[0],b.H[1],b.H[2],b.H[3]);int s=b.H[4];var r=new OcrResult();
   foreach(var (w,x) in Scene(s,t)){var l=new OcrLine();l.Words.Add(new(){Text=w,BoundingRect=new(){X=(x.X-t.X)*s+16,Y=(x.Y-t.Y)*s+16,Width=x.Width*s,Height=x.Height*s}});r.Lines.Add(l);}return Task.FromResult(r);}} }
namespace DrewOrbit{ static class VideoGoal{internal static string Clean(string s)=>s.Trim().ToLowerInvariant();} }
