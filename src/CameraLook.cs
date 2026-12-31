using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace DrewOrbit;

/// <summary>The person's camera, on for as long as this object lives. Pictures only go into memory, and there is no sound.</summary>
internal sealed class CameraEye:IAsyncDisposable
{
    readonly MediaCapture camera=new();
    internal static async Task<CameraEye> Open(CancellationToken token)
    {
        if((await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture).AsTask(token)).Count==0)throw new InvalidOperationException("I don’t see a camera on this PC.");
        var eye=new CameraEye();
        try{
            await eye.camera.InitializeAsync(new MediaCaptureInitializationSettings{StreamingCaptureMode=StreamingCaptureMode.Video,PhotoCaptureSource=PhotoCaptureSource.Auto}).AsTask(token);
            return eye;
        }catch(Exception e){
            await eye.DisposeAsync();
            if(e is UnauthorizedAccessException)throw new InvalidOperationException("Windows doesn’t let me use the camera. Say “open camera settings” to allow it.");
            if(e is COMException)throw new InvalidOperationException("The camera didn’t start. Another program may be using it.");
            throw;
        }
    }
    public async Task<Bitmap> Look(CancellationToken token)
    {
        try{
            using var stream=new InMemoryRandomAccessStream();
            await camera.CapturePhotoToStreamAsync(ImageEncodingProperties.CreateJpeg(),stream).AsTask(token);
            using var bytes=new MemoryStream();
            using(var from=stream.GetInputStreamAt(0).AsStreamForRead())await from.CopyToAsync(bytes,token);
            bytes.Position=0;
            using var seen=new Bitmap(bytes);
            return new Bitmap(seen);
        }catch(COMException){throw new InvalidOperationException("The camera stopped. Another program may be using it.");}
    }
    public ValueTask DisposeAsync(){camera.Dispose();return default;}
}
internal static class PaperLook
{
    // How to look and how to switch off. Tests put their own pictures here, so they never need a camera.
    internal static Func<CancellationToken,Task<(Func<CancellationToken,Task<Bitmap>> Look,Func<ValueTask> Off)>> Eye=async token=>{var eye=await CameraEye.Open(token);return (eye.Look,eye.DisposeAsync);};
    /// <summary>
    /// Looks up to eight times, until two looks in a row read about the same and enough. The person needs a moment to hold it
    /// still. Every picture is dropped right after it was read.
    /// </summary>
    internal static async Task<string[]> Read(Func<Bitmap,CancellationToken,Task<string[]>> read,CancellationToken token)
    {
        string[] best=[],before=[];
        var (look,off)=await Eye(token);
        try{for(int i=0;i<8;i++){
            await Task.Delay(i==0?900:350,token);
            string[] now;
            using(var picture=await look(token))now=await read(picture,token);
            if(Size(now)>Size(best))best=now;
            // Steady: nearly as much as before, and no more to come.
            if(Size(now)>=12 && Size(before)>0 && Math.Abs(Size(now)-Size(before))<=Math.Max(4,Size(now)/12))break;
            before=now;
        }}finally{await off();}
        return best;
        static int Size(string[] lines)=>lines.Sum(l=>l.Count(char.IsLetterOrDigit));
    }
    internal static async Task<string[]> Words(Bitmap picture,CancellationToken token)
    {
        var words=new List<DetailReader.Word>();
        await DetailReader.Read(picture,"",token,false,words);
        return PaperText.Lines(words.Select(w=>(w.Text,w.Bounds)).ToArray());
    }
}
