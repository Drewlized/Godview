using System;
using System.Buffers;
using System.Drawing;
using System.Linq;
using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace DrewOrbit;
internal static class PanelReader {
    static readonly object sync=new();
    static readonly System.Collections.Generic.Dictionary<string,(long time,long used,string text)> recent=new();
    static long accesses;
    static readonly System.Threading.Timer expire=new(_=>{lock(sync)Prune();},null,Timeout.Infinite,Timeout.Infinite);
    static long epoch;
    static void Prune(){
        foreach(var pair in recent)if(Environment.TickCount64-pair.Value.time>=3000)recent.Remove(pair.Key);
        if(recent.Count==0)expire.Change(Timeout.Infinite,Timeout.Infinite);
    }
    internal static void Clear(){lock(sync){epoch++;recent.Clear();expire.Change(Timeout.Infinite,Timeout.Infinite);}}
    internal static int Hits;
    static readonly SemaphoreSlim lanes=new(2);
    // Borrow the original pixels only while locked. No unmanaged references cross an await.
    static unsafe SoftwareBitmap? Prepare(Bitmap input,string language,long turn,CancellationToken token,
        out string key,out string cached){
        int w=input.Width,h=input.Height;
        var bits=input.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            if(bits.Stride!=w*4)throw new InvalidOperationException("Unexpected screen stride.");
            var pixels=new ReadOnlySpan<byte>((void*)bits.Scan0,checked(w*h*4));
            key=$"{w}:{h}:{language}:"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels));
            lock(sync){
                token.ThrowIfCancellationRequested();
                if(turn==epoch && recent.TryGetValue(key,out var last) && Environment.TickCount64-last.time<3000){
                    // Reuse never extends the original three-second freshness limit.
                    recent[key]=(last.time,++accesses,last.text);
                    Hits++;cached=last.text;return null;
                }
            }
            cached="";
            int pad=Math.Max(w,h)+32<=OcrEngine.MaxImageDimension?16:0;
            int pitch=checked((w+2*pad)*4),capacity=checked(pitch*(h+2*pad));
            var framed=ArrayPool<byte>.Shared.Rent(capacity);
            try{
                if(pad==0)pixels.CopyTo(framed);
                else{
                    for(int y=0;y<h;y++){
                        if((y&127)==0)token.ThrowIfCancellationRequested();
                        var line=framed.AsSpan((y+pad)*pitch,pitch);
                        line[..(4*pad)].Fill(pixels[y*w*4]);
                        pixels.Slice(y*w*4,w*4).CopyTo(line[(4*pad)..]);
                        line[((w+pad)*4)..].Fill(pixels[(y+1)*w*4-4]);
                    }
                    framed.AsSpan(0,pad*pitch).Fill(pixels[0]);
                    framed.AsSpan((h+pad)*pitch,pad*pitch).Fill(pixels[^4]);
                }
                token.ThrowIfCancellationRequested();
                var bitmap=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w+2*pad,h+2*pad,BitmapAlphaMode.Ignore);
                try{bitmap.CopyFromBuffer(framed.AsBuffer(0,capacity));return bitmap;}
                catch{bitmap.Dispose();throw;}
            }finally{ArrayPool<byte>.Shared.Return(framed,true);}
        }finally{input.UnlockBits(bits);}
    }
    internal static async Task<string> Read(Bitmap input,CancellationToken token){
        if(Math.Max(input.Width,input.Height)>OcrEngine.MaxImageDimension)
            return (await DetailReader.Read(input,"",token).ConfigureAwait(false)).Text;
        long turn;lock(sync)turn=epoch;
        await lanes.WaitAsync(token).ConfigureAwait(false);
        try{
            token.ThrowIfCancellationRequested();
            var engine=OcrEngine.TryCreateFromUserProfileLanguages()??throw new InvalidOperationException("Missing OCR language.");
            using var bitmap=Prepare(input,engine.RecognizerLanguage.LanguageTag,turn,token,out var key,out var cached);
            if(bitmap==null)return cached;
            token.ThrowIfCancellationRequested();
            var result=await engine.RecognizeAsync(bitmap);
            token.ThrowIfCancellationRequested();
            string text=string.Join("\n",result.Lines.Select(line=>line.Text));
            lock(sync){
                if(turn==epoch){
                    Prune();
                    if(recent.Count>=8 && !recent.ContainsKey(key))
                        recent.Remove(recent.MinBy(item=>item.Value.used).Key);
                    recent[key]=(Environment.TickCount64,++accesses,text);
                    if(recent.Count==1)expire.Change(1000,1000);
                }
            }
            return text;
        }finally{lanes.Release();}
    }
}

