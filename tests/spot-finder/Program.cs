using System.Drawing;
using DrewOrbit;

int checks=0;
void Check(bool ok,string what){
    checks++;
    if(!ok)throw new Exception("FAIL "+what);
}
// The press lands where Desktop.ImagePoint puts a spot of the whole picture.
static int Lands(int grid,int length)=>(int)Math.Round(grid*(length-1)/1000d);

// How many parts each common screen needs.
(int W,int H,int Parts)[] screens=[(1280,720,1),(1920,1080,1),(1920,1200,1),(1080,1920,1),(2000,1100,1),(2560,1440,2),(3440,1440,3),
    (3840,2160,4),(2160,3840,4),(5120,1440,4),(5120,2880,8),(7680,2160,8)];
foreach(var (w,h,count) in screens){
    var parts=SpotFinder.Parts(w,h);
    Check(parts.Length==count,$"{w} by {h} is cut into {parts.Length} parts, expected {count}");
    foreach(var p in parts){
        Check(p.Left>=0 && p.Top>=0 && p.Right<=w && p.Bottom<=h,$"{w} by {h}: part {p} lies inside the picture");
        Check((long)p.Width*p.Height<=SpotFinder.MostPixels && Math.Max(p.Width,p.Height)<=SpotFinder.LongestSide,$"{w} by {h}: part {p} is small enough to be read at full size");
    }
    // A control of up to the shared width is whole in at least one part, wherever it lies.
    foreach(var (length,spans) in new[]{(w,parts.Select(p=>(p.Left,p.Right)).Distinct().ToArray()),(h,parts.Select(p=>(p.Top,p.Bottom)).Distinct().ToArray())}){
        int size=Math.Min(SpotFinder.Shared,length);
        for(int start=0;start+size<=length;start++)
            if(!spans.Any(s=>s.Item1<=start && start+size<=s.Item2))Check(false,$"{w} by {h}: a control at {start} is cut by every part");
        checks++;
    }
    // A perfect answer in a part lands within a few pixels of the pixel it meant.
    int worst=0;
    foreach(var p in parts)
        for(int x=p.Left;x<p.Right;x+=5)for(int y=p.Top;y<p.Bottom;y+=97){
            var asked=((int)Math.Round((x-p.Left)*1000d/(p.Width-1)),(int)Math.Round((y-p.Top)*1000d/(p.Height-1)));
            var (gx,gy)=SpotFinder.Whole(new Size(w,h),p,asked);
            worst=Math.Max(worst,Math.Max(Math.Abs(Lands(gx,w)-x),Math.Abs(Lands(gy,h)-y)));
        }
    int allowed=(int)Math.Ceiling((Math.Max(w,h)-1)/2000d+(SpotFinder.LongestSide-1)/2000d)+1;
    Check(worst<=allowed,$"{w} by {h}: a perfect answer lands {worst} pixels off, allowed {allowed}");
    Console.WriteLine($"{w} by {h}: {parts.Length} part{(parts.Length==1?"":"s")} of {parts[0].Width} by {parts[0].Height}, a perfect answer lands at most {worst} pixels off");
}
// One part that is the whole picture changes nothing.
for(int g=0;g<=1000;g+=7)Check(SpotFinder.Whole(new Size(1920,1080),new Rectangle(0,0,1920,1080),(g,1000-g))==(g,1000-g),"a spot in the whole picture stays where it is");
Check(SpotFinder.Parts(0,0).Length==0,"no picture, no parts");

#if PICTURES
// The whole path on a made-up 4K picture: one full-size picture, cut into parts, each shown to a stand-in
// for the model that finds a red square of 16 pixels. No model and no window are needed.
(int X,int Y)[] squares=[(382,52),(3700,60),(40,2100),(3790,2130),(1912,1072),(1000,1076),(1915,400),(2600,1500)];
foreach(var (sx,sy) in squares){
    Operator.Picture=()=>Made(3840,2160,sx,sy);
    SmallIcon.Seen.Clear();
    var first=SpotFinder.First(new Brain(),0,"red square",default).GetAwaiter().GetResult();
    Check(first!=null,$"the square at {sx},{sy} is found");
    int px=Lands(first!.Value.X,3840),py=Lands(first.Value.Y,2160);
    Check(Math.Abs(px-(sx+8))<=4 && Math.Abs(py-(sy+8))<=4,$"the square at {sx},{sy} is found at {px},{py}");
    Check(SmallIcon.Seen.All(s=>(long)s.Width*s.Height<=SpotFinder.MostPixels),"every part reaches the model at full size");
    var all=new List<(int X,int Y)>();
    var each=SpotFinder.Each(new Brain(),0,"red square",default).GetAsyncEnumerator();
    while(each.MoveNextAsync().AsTask().GetAwaiter().GetResult())all.Add(each.Current);
    each.DisposeAsync().AsTask().GetAwaiter().GetResult();
    Check(all.Count>=1 && all.All(a=>Math.Abs(Lands(a.X,3840)-(sx+8))<=4 && Math.Abs(Lands(a.Y,2160)-(sy+8))<=4),$"every part that shows the square at {sx},{sy} gives the same place");
    Console.WriteLine($"square at {sx},{sy}: found at {px},{py}, seen in {all.Count} part{(all.Count==1?"":"s")}");
}
Operator.Picture=()=>Made(3840,2160,-1,-1);
SmallIcon.Seen.Clear();
Check(SpotFinder.First(new Brain(),0,"red square",default).GetAwaiter().GetResult()==null && SmallIcon.Seen.Count==4,"a picture without the square gives no spot after all four parts");
Operator.Picture=()=>Made(1600,900,700,500);
SmallIcon.Seen.Clear();
Check(SpotFinder.First(new Brain(),0,"red square",default).GetAwaiter().GetResult() is {} small && Math.Abs(Lands(small.X,1600)-708)<=3 && SmallIcon.Seen.Count==1 && SmallIcon.Seen[0]==new Size(1600,900),
    "a small window is shown once, whole");
Console.WriteLine($"PASS spot finder: {checks} checks");

static string Made(int w,int h,int sx,int sy){
    using var b=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
    using(var g=Graphics.FromImage(b)){
        g.Clear(Color.FromArgb(38,39,43));
        if(sx>=0)g.FillRectangle(Brushes.Red,sx,sy,16,16);
    }
    using var stream=new MemoryStream();
    b.Save(stream,System.Drawing.Imaging.ImageFormat.Jpeg);
    return Convert.ToBase64String(stream.ToArray());
}
#else
Console.WriteLine($"PASS spot finder arithmetic: {checks} checks. Cutting the picture needs Windows.");
#endif

#if PICTURES
namespace DrewOrbit{
    sealed class Brain{}
    static class Operator{
        internal static Func<string> Picture=()=>"";
        public static string Capture(IntPtr h,bool native=false)=>native?Picture():throw new Exception("The finder must ask for the picture at full size");
    }
    // Stands in for the model: the middle of the red pixels in the picture it is shown, or nothing.
    static class SmallIcon{
        internal static readonly List<Size> Seen=new();
        internal static Task<(int X,int Y)?> Look(Brain brain,string picture,string named,CancellationToken token){
            using var stream=new MemoryStream(Convert.FromBase64String(picture));
            using var loaded=new Bitmap(stream);
            using var b=loaded.Clone(new Rectangle(0,0,loaded.Width,loaded.Height),System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            Seen.Add(b.Size);
            var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            var bytes=new byte[data.Stride*b.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
            b.UnlockBits(data);
            long sumX=0,sumY=0,n=0;
            for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){
                int i=y*data.Stride+x*3; // Blue, green, red.
                if(bytes[i+2]>150 && bytes[i+1]<110 && bytes[i]<110){sumX+=x;sumY+=y;n++;}
            }
            // Less than a quarter of the square is no control to press.
            if(n<64)return Task.FromResult<(int X,int Y)?>(null);
            return Task.FromResult<(int X,int Y)?>(((int)Math.Round(sumX*1000d/n/(b.Width-1)),(int)Math.Round(sumY*1000d/n/(b.Height-1))));
        }
    }
}
#endif
