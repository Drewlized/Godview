using System;
using System.Buffers;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace DrewOrbit;
internal static class PanelReader {
    static readonly object sync=new();
    static readonly System.Collections.Generic.Dictionary<string,(long time,string text)> recent=new();
    static readonly System.Threading.Timer expire=new(_=>{lock(sync)Prune();},null,Timeout.Infinite,Timeout.Infinite);
    static long epoch;
    static void Prune(){
        foreach(var pair in recent)if(Environment.TickCount64-pair.Value.time>=3000)recent.Remove(pair.Key);
        if(recent.Count==0)expire.Change(Timeout.Infinite,Timeout.Infinite);
    }
    internal static void Clear(){lock(sync){epoch++;recent.Clear();expire.Change(Timeout.Infinite,Timeout.Infinite);}}
    internal static int Hits;
    internal static int BitmapAllocations;
    static readonly SemaphoreSlim lanes=new(2);
    internal static async Task<string> Read(Bitmap input,CancellationToken token){
        if(Math.Max(input.Width,input.Height)>OcrEngine.MaxImageDimension)
            return (await DetailReader.Read(input,"",token).ConfigureAwait(false)).Text;
        long turn;lock(sync)turn=epoch;
        SoftwareBitmap? bitmap=null;
        await lanes.WaitAsync(token).ConfigureAwait(false);
        try{
            token.ThrowIfCancellationRequested();
            int w=input.Width,h=input.Height;
            var engine=OcrEngine.TryCreateFromUserProfileLanguages()??throw new InvalidOperationException("Missing OCR language.");
            int pad=Math.Max(w,h)+32<=OcrEngine.MaxImageDimension?16:0;
            string key;
            int size=checked(w*h*4);
            byte[] bytes=ArrayPool<byte>.Shared.Rent(size);
            try{
                var bits=input.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                try{
                    if(bits.Stride!=w*4)throw new InvalidOperationException("Unexpected screen stride.");
                    Marshal.Copy(bits.Scan0,bytes,0,size);
                    key=$"{w}:{h}:{engine.RecognizerLanguage.LanguageTag}:"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes.AsSpan(0,size)));
                    lock(sync){
                        token.ThrowIfCancellationRequested();
                        if(turn==epoch && recent.TryGetValue(key,out var last) && Environment.TickCount64-last.time<3000){
                            Hits++;
                            return last.text;
                        }
                    }

                }finally{input.UnlockBits(bits);}
                // A cache hit needs only the source pixels and language key.
                token.ThrowIfCancellationRequested();
                bitmap=new SoftwareBitmap(BitmapPixelFormat.Bgra8,w+2*pad,h+2*pad,BitmapAlphaMode.Ignore);
                Interlocked.Increment(ref BitmapAllocations);
                // Give edge text breathing room for OCR only. Input coordinates are unchanged.
                if(pad==0)bitmap.CopyFromBuffer(bytes.AsBuffer(0,size));
                else{
                    int pitch=(w+2*pad)*4,capacity=checked(pitch*(h+2*pad));
                    var framed=ArrayPool<byte>.Shared.Rent(capacity);
                    try{
                        for(int y=0;y<h;y++){
                            var line=framed.AsSpan((y+pad)*pitch,pitch);
                            line.Slice(0,4*pad).Fill(bytes[y*w*4]);
                            bytes.AsSpan(y*w*4,w*4).CopyTo(line.Slice(4*pad));
                            line.Slice((w+pad)*4).Fill(bytes[(y+1)*w*4-4]);
                        }
                        framed.AsSpan(0,pad*pitch).Fill(bytes[0]);
                        framed.AsSpan((h+pad)*pitch,pad*pitch).Fill(bytes[size-4]);
                        bitmap.CopyFromBuffer(framed.AsBuffer(0,capacity));
                    }finally{ArrayPool<byte>.Shared.Return(framed,true);}
                }
            }finally{ArrayPool<byte>.Shared.Return(bytes,true);}
            token.ThrowIfCancellationRequested();
            var result=await engine.RecognizeAsync(bitmap);
            // Windows puts the whole picture on one line in result.Text.
            string text=string.Join('\n',System.Linq.Enumerable.Select(result.Lines,l=>l.Text));
            token.ThrowIfCancellationRequested();
            lock(sync){
                if(turn==epoch){
                    Prune();
                    if(recent.Count>=8)recent.Clear();
                    recent[key]=(Environment.TickCount64,text);
                    if(recent.Count==1)expire.Change(1000,1000);
                }
            }
            return text;
        }finally{
            try{bitmap?.Dispose();}
            finally{lanes.Release();}
        }
    }
}

