using System;
using System.Drawing;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace DrewOrbit;

/// <summary>Looks into one file on this PC. Pictures and PDFs are read by Windows' own readers. Nothing is kept or sent.</summary>
internal static class InsideFile
{
    const int Sharp=2200,Small=1024;
    // A file that is only in the cloud would be downloaded by reading it.
    const FileAttributes Away=(FileAttributes)0x400000|(FileAttributes)0x40000|FileAttributes.Offline;
    internal static Task<InsideText> Read(string path,CancellationToken token)=>Look(path,false,token);
    /// <summary>For a total, which often stands on the last page: the first two and the last two pages.</summary>
    internal static Task<InsideText> Whole(string path,CancellationToken token)=>Look(path,true,token);
    static async Task<InsideText> Look(string path,bool whole,CancellationToken token)
    {
        try{
            if((File.GetAttributes(path)&Away)!=0)return new("",Why:"it is only in the cloud, not on this PC");
            if(InsideDocument.Pdf(path))return await Pdf(path,whole,token);
            if(InsideDocument.Picture(path))return await Picture(path,token);
            return await Task.Run(()=>InsideDocument.Read(path,whole),token);
        }
        catch(IOException e) when((e.HResult&0xffff) is 32 or 33){return new("",Why:"another app has it open");}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return new("",Why:"Windows didn’t let me read it");}
        // Windows reports a damaged file, a missing reader and a password in many ways.
        catch(Exception e) when(e is COMException or ArgumentException or InvalidOperationException or OutOfMemoryException or ExternalException){return new("",Why:InsideDocument.Pdf(path)?"it is damaged or has a password":"Windows can’t open that picture");}
    }
    static async Task<InsideText> Pdf(string path,bool whole,CancellationToken token)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        if(file.Length==0)return new("",Why:"it is empty");
        using var from=file.AsRandomAccessStream();
        var pdf=await PdfDocument.LoadFromStreamAsync(from).AsTask(token);
        if(pdf.PageCount==0)return new("",Why:"it is empty");
        string words="";
        // The second page only when the first one is a cover or a picture.
        for(uint i=0;i<(whole?pdf.PageCount:Math.Min(2,pdf.PageCount)) && (whole || Letters(words)<40);i++){
            if(whole && i==2 && pdf.PageCount>4)i=pdf.PageCount-2;
            using var page=pdf.GetPage(i);
            using var stream=new InMemoryRandomAccessStream();
            double wide=page.Size.Width,high=page.Size.Height;
            bool lying=wide>high;
            await page.RenderToStreamAsync(stream,new PdfPageRenderOptions{DestinationWidth=lying?(uint)Sharp:0u,DestinationHeight=lying?0u:(uint)Sharp,BackgroundColor=Windows.UI.Color.FromArgb(255,255,255,255)}).AsTask(token);
            using var seen=new Bitmap(stream.AsStreamForRead());
            using var picture=new Bitmap(seen);
            words+=(words==""?"":"\n")+string.Join("\n",await PaperLook.Words(picture,token));
        }
        return new(words);
    }
    static int Letters(string s){int n=0;foreach(char c in s)if(char.IsLetter(c))n++;return n;}
    static async Task<InsideText> Picture(string path,CancellationToken token)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        if(file.Length==0)return new("",Why:"it is empty");
        using var from=file.AsRandomAccessStream();
        var decoder=await BitmapDecoder.CreateAsync(from).AsTask(token);
        string words;
        using(var sharp=await Copy(decoder,Sharp,token)){
            using var seen=new Bitmap(sharp.AsStreamForRead());using var picture=new Bitmap(seen);
            words=string.Join("\n",await PaperLook.Words(picture,token));
        }
        using var small=await Copy(decoder,Small,token);
        using var bytes=new MemoryStream();
        using(var read=small.GetInputStreamAt(0).AsStreamForRead())await read.CopyToAsync(bytes,token);
        return new(words,Convert.ToBase64String(bytes.GetBuffer(),0,(int)bytes.Length));
    }
    /// <summary>A copy in memory, no longer than most on its longer side, the way up the camera held it.</summary>
    static async Task<InMemoryRandomAccessStream> Copy(BitmapDecoder decoder,int most,CancellationToken token)
    {
        double by=Math.Min(1,most/(double)Math.Max(decoder.PixelWidth,decoder.PixelHeight));
        using var pixels=await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,
            new BitmapTransform{ScaledWidth=(uint)Math.Max(1,Math.Round(decoder.PixelWidth*by)),ScaledHeight=(uint)Math.Max(1,Math.Round(decoder.PixelHeight*by)),InterpolationMode=BitmapInterpolationMode.Fant},
            ExifOrientationMode.RespectExifOrientation,ColorManagementMode.DoNotColorManage).AsTask(token);
        var copy=new InMemoryRandomAccessStream();
        try{
            var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId,copy,new BitmapPropertySet{["ImageQuality"]=new BitmapTypedValue(.9,Windows.Foundation.PropertyType.Single)}).AsTask(token);
            encoder.SetSoftwareBitmap(pixels);
            await encoder.FlushAsync().AsTask(token);
            copy.Seek(0);
            return copy;
        }catch{copy.Dispose();throw;}
    }
}

/// <summary>Where the old names are kept for a week.</summary>
internal static class InsideStore
{
    [ModuleInitializer]
    internal static void Connect()
    {
        UndoKept.Store=(()=>Path.Combine(AppPaths.Home.Folder,"undo-names.bin"),
        data=>ProtectedData.Protect(data,null,DataProtectionScope.CurrentUser),data=>ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
        // Out of the way of the start.
        _=Task.Run(async()=>{await Task.Delay(TimeSpan.FromSeconds(20));UndoKept.Clean(DateTimeOffset.Now);});
    }
}
