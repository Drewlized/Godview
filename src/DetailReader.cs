using System;
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace DrewOrbit;

// Everything stays in image pixels until the final match. Never infer a click from OCR here.
internal static class DetailReader {
    internal readonly record struct Word(string Text,RectangleF Bounds);
    internal readonly record struct Result(string Text,int X,int Y,RectangleF MatchBounds=default) {
        /// <summary>The places that fit, when there is more than one. Still image pixels.</summary>
        internal RectangleF[]? Twins {get;init;}
        internal (string text,int x,int y) Normalized(Size s){
            if(X<0)return (Text,X,Y);
            return (Text,(int)Math.Round(X*1000d/Math.Max(1,s.Width-1)),
                         (int)Math.Round(Y*1000d/Math.Max(1,s.Height-1)));
        }
    }
    const int Pad=16;
    static readonly OcrSlots lanes=new();
    internal static IEnumerable<(Rectangle core,Rectangle tile)> Regions(Size size,int scale){
        // A bounded overlap lets words and short phrases span the artificial seams.
        int max=Math.Min(3072,(int)OcrEngine.MaxImageDimension)-Pad*2;
        if(scale is <1 or >2 || max/scale<=320)throw new InvalidOperationException("Unsupported OCR resolution.");
        int width=max/scale-320,height=max/scale-96;
        int cols=(size.Width+width-1)/width,rows=(size.Height+height-1)/height;
        for(int row=0;row<rows;row++)for(int col=0;col<cols;col++){
            var core=Rectangle.FromLTRB(col*size.Width/cols,row*size.Height/rows,
                (col+1)*size.Width/cols,(row+1)*size.Height/rows);
            var tile=Rectangle.Intersect(new Rectangle(Point.Empty,size),Rectangle.Inflate(core,160,48));
            yield return (core,tile);
        }
    }
    static SoftwareBitmap Prepare(Bitmap input,Rectangle tile,int scale){
        int w=tile.Width*scale+2*Pad,h=tile.Height*scale+2*Pad;
        using var frame=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        using(var dc=Graphics.FromImage(frame)){
            dc.Clear(input.GetPixel(tile.Left,tile.Top));
            dc.CompositingMode=CompositingMode.SourceCopy;
            dc.PixelOffsetMode=PixelOffsetMode.Half;
            dc.InterpolationMode=scale==1?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;
            dc.DrawImage(input,new Rectangle(Pad,Pad,w-2*Pad,h-2*Pad),tile,GraphicsUnit.Pixel);
        }
        int size=checked(w*h*4);
        byte[] pixels=ArrayPool<byte>.Shared.Rent(size);
        try{
            var bits=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try{
                if(bits.Stride!=w*4)throw new InvalidOperationException("Unexpected OCR stride.");
                Marshal.Copy(bits.Scan0,pixels,0,size);
            }finally{frame.UnlockBits(bits);}
            return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(0,size),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore);
        }finally{ArrayPool<byte>.Shared.Return(pixels,true);}
    }
    // Filled only by the live screen, which reads the front window before anybody asks. Without it this stays empty.
    static readonly WordMemory<OcrResult> memory=new();
    internal static void ForgetAhead()=>memory.Clear();
    static string KeyOf(Bitmap input,Rectangle tile,int scale){
        var bits=input.LockBits(tile,ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try{
            using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
            unsafe{for(int y=0;y<bits.Height;y++)hash.AppendData(new ReadOnlySpan<byte>((byte*)bits.Scan0+(nint)y*bits.Stride,checked(bits.Width*3)));}
            return WordMemory<OcrResult>.Key(hash.GetHashAndReset(),$"{scale} {tile.X} {tile.Y} {tile.Width} {tile.Height}");
        }finally{input.UnlockBits(bits);}
    }
    static async Task<OcrResult> Recognize(OcrEngine engine,Bitmap input,Rectangle tile,int scale,CancellationToken token){
        if(memory.Count>0 && memory.Find(KeyOf(input,tile,scale)) is {} known)
            try{return await known.WaitAsync(token).ConfigureAwait(false);}
            catch(Exception) when(!token.IsCancellationRequested){} // Read here instead.
        using var image=Prepare(input,tile,scale);
        token.ThrowIfCancellationRequested();
        return await engine.RecognizeAsync(image);
    }
    // Reads the picture the way a request for a named place does, part by part. A request that comes meanwhile
    // waits for one part at most. Returns how many parts were new.
    internal static async Task<int> Ahead(Bitmap input,Func<bool> current,CancellationToken token){
        int read=0;
        foreach(int scale in new[]{1,2})foreach(var (_,tile) in Regions(input.Size,scale)){
            token.ThrowIfCancellationRequested();
            if(!current())return read;
            string key=KeyOf(input,tile,scale);
            if(memory.Find(key)!=null)continue;
            await lanes.Run(()=>memory.Keep(key,async()=>{
                var engine=OcrEngine.TryCreateFromUserProfileLanguages()??throw new InvalidOperationException("Windows needs an OCR language pack.");
                using var image=Prepare(input,tile,scale);
                return await engine.RecognizeAsync(image);
            }),token).ConfigureAwait(false);
            read++;
        }
        return read;
    }
    static bool Same(RectangleF one,RectangleF other){
        var overlap=RectangleF.Intersect(one,other);
        return overlap.Width*overlap.Height>.55f*Math.Max(one.Width*one.Height,other.Width*other.Height);
    }
    internal static Task<Result> Read(Bitmap input,string label,CancellationToken token,bool detail=false,List<Word>? observations=null)=>
        lanes.Run(()=>ReadCore(input,label,token,detail,observations),token);

    internal sealed record DisplayRead(int X,int Y,Rectangle Crop,byte[] Pixels,byte[] Digest);

    // A transient per-request fingerprint lets unchanged monitors skip a
    // second OCR pass without holding full desktop images across awaits.
    internal static unsafe byte[] Fingerprint(Bitmap image,CancellationToken token){
        var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try{
            using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
            for(int y=0;y<bits.Height;y++){
                token.ThrowIfCancellationRequested();
                hash.AppendData(new ReadOnlySpan<byte>((byte*)bits.Scan0+y*bits.Stride,checked(bits.Width*3)));
            }
            return hash.GetHashAndReset();
        }finally{image.UnlockBits(bits);}
    }

    internal static Task<DisplayRead> ReadDisplay(
        Size size,Action<Graphics> capture,string label,CancellationToken token,DisplayRead? prior=null)=>
        lanes.Run(async()=>{
            using var image=new Bitmap(size.Width,size.Height,PixelFormat.Format24bppRgb);
            using(var g=Graphics.FromImage(image))capture(g);
            var digest=Fingerprint(image,token);
            if(prior!=null && digest.AsSpan().SequenceEqual(prior.Digest))return prior;
            if(prior!=null && !prior.Crop.IsEmpty &&
               !prior.Pixels.AsSpan().SequenceEqual(ReadDisplayPatch(image,prior.Crop)))
                return new DisplayRead(-1,-1,Rectangle.Empty,[],digest);
            var match=await ReadCore(image,DisplayPhrase.Key(label),token,false,null,display:true).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var crop=DisplayPatch.Context(match.MatchBounds,size,new Point(match.X,match.Y));
            var pixels=crop.IsEmpty?Array.Empty<byte>():ReadDisplayPatch(image,crop);
            return new DisplayRead(match.X,match.Y,crop,pixels,digest);
        },token);

    internal static byte[] ReadDisplayPatch(Bitmap image,Rectangle crop){
        var bits=image.LockBits(crop,ImageLockMode.ReadOnly,PixelFormat.Format24bppRgb);
        try{return DisplayPatch.Rows(bits.Scan0,bits.Stride,crop.Size);}
        finally{image.UnlockBits(bits);}
    }

    static async Task<Result> ReadCore(Bitmap input,string label,CancellationToken token,bool detail,List<Word>? observations,bool display=false){
        token.ThrowIfCancellationRequested();
        var engine=OcrEngine.TryCreateFromUserProfileLanguages()??throw new InvalidOperationException("Windows needs an OCR language pack.");
        RectangleF? hit=null,second=null;
        int matchedScales=0;
        var lines=new List<string>();
        bool search=display?DisplayPhrase.Searchable(label):label.Length>=2;
        foreach(int scale in search?new[]{1,2}:new[]{detail?2:1}){
            foreach(var (core,tile) in Regions(input.Size,scale)){
                token.ThrowIfCancellationRequested();
                var result=await Recognize(engine,input,tile,scale,token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                // Windows reports boxes in deskewed coordinates. Map each word back
                // around the padded tile center before comparing scales or tiles.
                double radians=(result.TextAngle??0)*Math.PI/180;
                double sin=Math.Sin(radians),cos=Math.Cos(radians);
                RectangleF Map(OcrWord w){
                    var r=w.BoundingRect;
                    double x=r.X+r.Width/2-(tile.Width*scale/2d+Pad),y=r.Y+r.Height/2-(tile.Height*scale/2d+Pad);
                    double cx=tile.Left+tile.Width/2d+(cos*x-sin*y)/scale;
                    double cy=tile.Top+tile.Height/2d+(sin*x+cos*y)/scale;
                    var width=(float)((Math.Abs(cos)*r.Width+Math.Abs(sin)*r.Height)/scale);
                    var height=(float)((Math.Abs(cos)*r.Height+Math.Abs(sin)*r.Width)/scale);
                    return new((float)cx-width/2,(float)cy-height/2,width,height);
                }
                foreach(var line in result.Lines){
                    var words=line.Words.ToArray();
                    var boxes=words.Select(Map).ToArray();
                    if(!search || scale==1){
                        // Assign words to disjoint cores only for reading, never for matching.
                        if(observations!=null && scale==1){
                            for(int i=0;i<words.Length && observations.Count<2000;i++){
                                var box=RectangleF.Intersect(boxes[i],new RectangleF(0,0,input.Width,input.Height));
                                if(!box.IsEmpty && core.Contains((int)(box.Left+box.Width/2),(int)(box.Top+box.Height/2)) &&
                                   !string.IsNullOrWhiteSpace(words[i].Text))
                                    observations.Add(new(words[i].Text,box));
                            }
                        }
                        var owned=words.Where((_,i)=>core.Contains((int)(boxes[i].Left+boxes[i].Width/2),
                            (int)(boxes[i].Top+boxes[i].Height/2))).ToArray();
                        if(owned.Length>0)lines.Add(owned.Length==words.Length?line.Text:string.Join(" ",owned.Select(w=>w.Text)));
                    }
                    if(!search)continue;
                    var displayLine=display?new DisplayPhrase(words.Select(w=>w.Text).ToArray()):null;
                    for(int start=0;start<words.Length;start++){
                        int last=displayLine?.MatchEnd(start,label)??-1;
                        if(display && last<0)continue;
                        var span=boxes[start];
                        string phrase="";
                        for(int end=start;end<words.Length;end++){
                            span=RectangleF.Union(span,boxes[end]);
                            if(display){
                                if(end!=last)continue;
                            }else{
                                phrase=VideoGoal.Clean(phrase+" "+words[end].Text);
                                if(phrase.Length>label.Length)break;
                                if(phrase!=label)continue;
                            }
                            // Reject words along interior tile edges. The cut can fall between two
                            // letters, so leave half a line of room. The overlap covers the rest.
                            float room=Math.Max(2,span.Height/2);
                            if((tile.Left>0 && span.Left<=tile.Left+room) || (tile.Top>0 && span.Top<=tile.Top+2) ||
                               (tile.Right<input.Width && span.Right>=tile.Right-room) ||
                               (tile.Bottom<input.Height && span.Bottom>=tile.Bottom-2))break;
                            if(hit is {} old && !Same(old,span) && !(second is {} other && Same(other,span)) &&
                               !(second==null && matchedScales==1 && scale==2 && DisplayPatch.SameCenter(old,span)))
                                return new(string.Join("\n",lines),-2,-2){Twins=second is {} third && !Same(third,span)?[old,third,span]:[old,span]};
                            if(scale==2 && (matchedScales&1)!=0)second??=span;
                            matchedScales|=scale;
                            hit??=span;
                            break;
                        }
                    }
                }
            }
        }
        token.ThrowIfCancellationRequested();
        string text=string.Join("\n",lines);
        if(hit is not {} r)return new(text,-1,-1);
        // Overlapping tiles from the same pass are not independent readings.
        if(display && matchedScales!=(1|2) && DisplayPhrase.NeedsAgreement(label))
            return new(text,-3,-3);
        return new(text,Math.Clamp((int)(r.Left+r.Width/2),0,input.Width-1),
            Math.Clamp((int)(r.Top+r.Height/2),0,input.Height-1),r);
    }
}
