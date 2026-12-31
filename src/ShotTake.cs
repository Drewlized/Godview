using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage.Streams;

namespace DrewOrbit;

/// <summary>A picture or a short clip that was just taken. It is only in memory until the person says yes.</summary>
internal sealed record ShotMedia(byte[] Data,string Ending,Bitmap Look,bool Whole) : IDisposable
{
    public void Dispose()=>Look.Dispose();
}

public static partial class Desktop
{
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int DrawnBounds(IntPtr h,int attribute,out ShotBounds value,int length);
    [StructLayout(LayoutKind.Sequential)] struct ShotBounds{public int L,T,R,B;}
    // Without the invisible edges, where other windows show.
    static Rectangle DrawnArea(IntPtr h)=>DrawnBounds(h,9,out var b,16)==0 && b.R>b.L && b.B>b.T?Rectangle.Intersect(Bounds(h),Rectangle.FromLTRB(b.L,b.T,b.R,b.B)):Bounds(h);

    /// <summary>The window below this spot, never one of GODVIEW's own.</summary>
    internal static IntPtr WindowUnder(Point p)=>TopAt(p) is var h && h!=0 && Candidate(h)?h:0;

    /// <summary>Where in the window the named thing is, on the screen. Null means the whole window.</summary>
    internal static Rectangle? PartOf(IntPtr h,string part,Point? mouse,CancellationToken token)
    {
        if(part=="")return null;
        // A browser names the parts of its page only after somebody asked for them, so the first look can come too early.
        for(int look=0;;look++){
            if(PartNow(h,part,mouse,token) is {} there)return there;
            if(look==3 || token.WaitHandle.WaitOne(400))return null;
        }
    }
    static Rectangle? PartNow(IntPtr h,string part,Point? mouse,CancellationToken token)
    {
        try{
            var root=AutomationElement.FromHandle(h);
            var seen=new List<ShotPart.Seen>();
            var cache=new CacheRequest();
            cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);cache.Add(AutomationElement.BoundingRectangleProperty);
            using(cache.Activate())
                foreach(AutomationElement e in root.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new OrCondition(
                    new[]{ControlType.Image,ControlType.Custom,ControlType.Group,ControlType.Pane,ControlType.DataGrid,ControlType.Table,ControlType.List,ControlType.Document}
                        .Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray())))){
                    token.ThrowIfCancellationRequested();
                    var box=e.Cached.BoundingRectangle;
                    if(box.IsEmpty || double.IsInfinity(box.Width) || seen.Count>=6000)continue;
                    seen.Add(new(e.Cached.ControlType.ProgrammaticName.Replace("ControlType.",""),e.Cached.Name??"",Rectangle.Round(new RectangleF((float)box.X,(float)box.Y,(float)box.Width,(float)box.Height))));
                }
            return ShotPart.Choose(part,seen,DrawnArea(h),mouse);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException && !token.IsCancellationRequested){return null;}
    }
    static Bitmap ShotOf(IntPtr h,Rectangle area)
    {
        var window=Bounds(h);
        using var stream=new MemoryStream(Convert.FromBase64String(Operator.Capture(h,true,ImageFormat.Png)));
        using var all=new Bitmap(stream);
        if(Bounds(h)!=window || all.Size!=window.Size)throw Error("That window moved. Try again.");
        area=Rectangle.Intersect(area,window);area.Offset(-window.X,-window.Y);
        if(area.Width<8 || area.Height<8)throw Error("That window moved. Try again.");
        return all.Clone(area,PixelFormat.Format24bppRgb);
    }
    internal static ShotMedia TakePicture(IntPtr h,string part,Point? mouse,CancellationToken token)
    {
        var area=PartOf(h,part,mouse,token);
        token.ThrowIfCancellationRequested();
        var picture=ShotOf(h,area??DrawnArea(h));
        try{
            using var stream=new MemoryStream();picture.Save(stream,ImageFormat.Png);
            return new(stream.ToArray(),".png",picture,area==null);
        }catch{picture.Dispose();throw;}
    }

    internal const int ClipRate=15;
    // H.264 wants even sides. Large ones are made smaller, so that the clip fits into a mail.
    internal static Size ClipSize(Size seen)
    {
        double by=Math.Min(1,Math.Min(1280d/seen.Width,1280d/seen.Height));
        int Even(int n)=>Math.Max(64,(int)Math.Round(n*by)/2*2);
        return new(Even(seen.Width),Even(seen.Height));
    }
    /// <summary>Films a part of one window. Nothing of another window can get into it: such a moment shows the frame before.</summary>
    /// <param name="changed">Asked all the time while it records. A reason ends the clip, and nothing of it is kept.</param>
    internal static async Task<ShotMedia> TakeClip(IntPtr h,string part,Point? mouse,int seconds,Func<CancellationToken,Task<string?>> changed,CancellationToken token)
    {
        var found=PartOf(h,part,mouse,token);
        var area=found??DrawnArea(h);var window=Bounds(h);var size=ClipSize(area.Size);
        Bitmap? first=null;byte[]? last=null;Exception? broken=null;
        int stills=Math.Clamp(seconds,3,6);var shown=new byte[stills][];
        using var over=CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task Watch(){
            try{while(broken==null){if(await changed(over.Token) is {} why){broken=Error(why);return;}await Task.Delay(100,over.Token);}}
            catch(OperationCanceledException){}
            catch(Exception e){broken=e is InvalidOperationException?e:Error("I couldn’t see that window any more, so I kept nothing.");}
        }
        try{
            first=ShotOf(h,area);last=Upright(first,size);
            var descriptor=new VideoStreamDescriptor(VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8,(uint)size.Width,(uint)size.Height));
            var source=new MediaStreamSource(descriptor){BufferTime=TimeSpan.Zero,Duration=TimeSpan.FromSeconds(seconds),CanSeek=false};
            var clock=new System.Diagnostics.Stopwatch();int frame=0,total=seconds*ClipRate;
            source.SampleRequested+=(from,asked)=>{
                var later=asked.Request.GetDeferral();
                _=Task.Run(async()=>{
                    try{
                        if(token.IsCancellationRequested || broken!=null || frame>=total)return; // No picture means the end.
                        clock.Start();
                        var at=TimeSpan.FromSeconds((double)frame/ClipRate);
                        if(at-clock.Elapsed is var wait && wait>TimeSpan.FromMilliseconds(1))await Task.Delay(wait,token);
                        // A PC that can't keep up repeats a frame, so that three seconds stay three seconds.
                        if(frame>0 && clock.Elapsed-at<TimeSpan.FromMilliseconds(150)){
                            if(!IsWindow(h) || IsIconic(h) || Bounds(h)!=window)throw Error("That window moved while I was recording, so I stopped. Try again.");
                            last=Frame(h,area,size)??last;
                        }
                        var sample=MediaStreamSample.CreateFromBuffer(last!.AsBuffer(),at);
                        sample.Duration=TimeSpan.FromSeconds(1d/ClipRate);sample.KeyFrame=true;
                        asked.Request.Sample=sample;
                        for(int i=0;i<stills;i++)if(frame==i*(total-1)/(stills-1))shown[i]=last!;
                        frame++;
                    }catch(OperationCanceledException){}
                    catch(Exception e){broken=e;}
                    finally{later.Complete();}
                });
            };
            var profile=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
            profile.Audio=null;
            profile.Video.Width=(uint)size.Width;profile.Video.Height=(uint)size.Height;
            profile.Video.FrameRate.Numerator=ClipRate;profile.Video.FrameRate.Denominator=1;
            profile.Video.PixelAspectRatio.Numerator=1;profile.Video.PixelAspectRatio.Denominator=1;
            profile.Video.Bitrate=(uint)Math.Clamp(size.Width*size.Height*4,400000,4000000);
            using var made=new InMemoryRandomAccessStream();
            var watch=Task.Run(Watch);
            var work=await new MediaTranscoder{AlwaysReencode=true}.PrepareMediaStreamSourceTranscodeAsync(source,made,profile);
            if(!work.CanTranscode)throw Error("This Windows can’t make a video. I can attach a picture instead.");
            await work.TranscodeAsync().AsTask(token);
            over.Cancel();await watch;
            token.ThrowIfCancellationRequested();
            if(broken!=null)throw broken is InvalidOperationException?broken:Error("I couldn’t record that. I can attach a picture instead.");
            var data=new byte[made.Size];
            if(data.Length<200)throw Error("I couldn’t record that. I can attach a picture instead.");
            await made.GetInputStreamAt(0).ReadAsync(data.AsBuffer(),(uint)data.Length,InputStreamOptions.None);
            return new(data,".mp4",Stills(shown,size),found==null);
        }catch(COMException) when(!token.IsCancellationRequested){throw Error("This Windows can’t make a video. I can attach a picture instead.");}
        finally{over.Cancel();first?.Dispose();}
    }
    /// <summary>Moments from the beginning to the end of a clip, so that the person sees what is in all of it.</summary>
    internal static Bitmap Stills(byte[]?[] frames,Size size)
    {
        int columns=frames.Length==4?2:3,rows=(frames.Length+columns-1)/columns,gap=8;
        double by=Math.Min(1,480d/size.Width);int w=Math.Max(1,(int)(size.Width*by)),h=Math.Max(1,(int)(size.Height*by));
        var sheet=new Bitmap(columns*w+(columns-1)*gap,rows*h+(rows-1)*gap,PixelFormat.Format24bppRgb);
        using var g=Graphics.FromImage(sheet);g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.Half;
        for(int i=0;i<frames.Length;i++){
            if(frames[i] is not {} data)continue;
            using var one=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb);
            var lines=one.LockBits(new(Point.Empty,size),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            try{for(int y=0;y<size.Height;y++)Marshal.Copy(data,(size.Height-1-y)*size.Width*4,lines.Scan0+y*lines.Stride,size.Width*4);}
            finally{one.UnlockBits(lines);}
            g.DrawImage(one,new Rectangle(i%columns*(w+gap),i/columns*(h+gap),w,h));
        }
        return sheet;
    }
    // The quick way while nothing covers it, and the window's own picture otherwise. Null keeps the last frame.
    static byte[]? Frame(IntPtr h,Rectangle area,Size size)
    {
        try{
            if(Operator.Uncovered(h,area) && System.Windows.Forms.SystemInformation.VirtualScreen.Contains(area)){
                using var part=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
                HiddenCover.Settle();
                using(var g=Graphics.FromImage(part))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
                // Something may have come in front during the copy.
                return Operator.Uncovered(h,area)?Upright(part,size):null;
            }
            using var own=ShotOf(h,area);
            return Upright(own,size);
        }catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception or ExternalException or ArgumentException){return null;}
    }
    // Blue, green, red and a full last byte. Windows wants the lowest line first here.
    internal static unsafe byte[] Upright(Bitmap picture,Size size)
    {
        using var fit=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(fit)){
            g.InterpolationMode=picture.Size==size?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(picture,new Rectangle(Point.Empty,size),new Rectangle(Point.Empty,picture.Size),GraphicsUnit.Pixel);
        }
        var rows=fit.LockBits(new(Point.Empty,size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            int wide=size.Width*4;var data=new byte[wide*size.Height];
            for(int y=0;y<size.Height;y++){
                var line=data.AsSpan((size.Height-1-y)*wide,wide);
                new ReadOnlySpan<byte>((byte*)rows.Scan0+(long)y*rows.Stride,wide).CopyTo(line);
                for(int x=3;x<wide;x+=4)line[x]=255;
            }
            return data;
        }finally{fit.UnlockBits(rows);}
    }
    /// <summary>Only what the person asked for. In Pictures, in GODVIEW's own folder, unless they said where. It never replaces a file.</summary>
    internal static string KeepShot(ShotMedia media,string folder="",string name="")
    {
        string usual=PictureFile(media.Ending==".png"?"Screenshot":"Clip");
        return MakeFree(folder==""?Path.GetDirectoryName(usual)!:folder,PictureWords.FileName(name) is {Length:>0} said?said:Path.GetFileNameWithoutExtension(usual),media.Ending,path=>{
            using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
            file.Write(media.Data);
        });
    }
}

/// <summary>Shows what was taken, beside the question. Clicks go through it, it never takes the keyboard, and it stays out of pictures of the screen.</summary>
internal sealed class ShotPreview:LabelSurface
{
    readonly Bitmap card;
    internal ShotPreview(Bitmap shot,string words,double scale,bool clip){card=Card(shot,words,scale,clip);}
    internal static Bitmap Card(Bitmap shot,string words,double scale,bool clip=false)
    {
        int S(double n)=>(int)Math.Round(n*scale);
        double by=Math.Min(1,Math.Min(S(clip?660:360)/(double)shot.Width,S(clip?420:230)/(double)shot.Height));
        int w=Math.Max(1,(int)(shot.Width*by)),h=Math.Max(1,(int)(shot.Height*by)),pad=S(12),wide=Math.Max(w,S(200))+2*pad,line=S(30);
        var image=new Bitmap(wide,h+2*pad+line,PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(image);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var edge=new GraphicsPath();int d=S(28);
        edge.AddArc(0,0,d,d,180,90);edge.AddArc(wide-1-d,0,d,d,270,90);edge.AddArc(wide-1-d,image.Height-1-d,d,d,0,90);edge.AddArc(0,image.Height-1-d,d,d,90,90);edge.CloseFigure();
        g.FillPath(Brushes.Black,edge);
        using(var hair=new Pen(Color.FromArgb(43,255,255,255)))g.DrawPath(hair,edge);
        g.DrawImage(shot,new Rectangle((wide-w)/2,pad,w,h));
        using var font=new Font("Segoe UI Semibold",S(13),FontStyle.Regular,GraphicsUnit.Pixel);
        using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};
        g.DrawString(words,font,Brushes.White,new RectangleF(pad,pad+h+S(4),wide-2*pad,line),fmt);
        return image;
    }
    internal void Present(Rectangle area,int lifetime,double scale)
    {
        int gap=(int)Math.Round(24*scale);
        ShowLayer(card,new Point(area.Right-card.Width-gap,area.Bottom-card.Height-gap),lifetime,true,area);
    }
    protected override void Dispose(bool disposing){if(disposing)card.Dispose();base.Dispose(disposing);}
}
