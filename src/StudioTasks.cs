using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
namespace DrewOrbit;
public static partial class Desktop{
    static string PictureFile(string prefix){
        var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),Edition.Pictures);
        Directory.CreateDirectory(dir);
        return Path.Combine(dir,prefix+" "+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png");
    }
    internal static bool WantsShot(string q)=>Regex.IsMatch(q,@"(?i)^(?:please )?(?:capture|grab|save|take|make|get)(?: me)? (?:a |the )?(?:screen ?shot|screen capture)(?: (?:of|on|from) (?:the |my )?(?:(?:main|vertical|portrait|left|right|middle|laptop|active|current|primary) )?(?:screen|display|window|monitor)(?: (?:one|two|three|\d+))?)?$");
    internal static string Shot(string q,IntPtr h,CancellationToken ct,string? testPath=null){
        var layout=Monitors();var monitor=SelectMonitor(q,layout,null)??(Viewable(h)?Dominant(layout,Bounds(h)):layout.First(x=>x.Primary));
        var a=q.Contains("window")?Bounds(h):monitor!.Bounds;
        if(q.Contains("window") && GetForegroundWindow()!=h)throw Error("The window is not in front.");
        ct.ThrowIfCancellationRequested();using var b=new Bitmap(a.Width,a.Height);
        // The file can be opened, synced or shared later, so it follows the same rule as
        // a picture that Godview reads.
        var before=SettledAreas();Rectangle[] parts;
        HiddenCover.Settle();
        ct.ThrowIfCancellationRequested();
        using(var g=Graphics.FromImage(b)){
            g.CopyFromScreen(a.Location,Point.Empty,a.Size);
            parts=ScreenMask.On(a,before.Concat(ProtectedAreas()));
            Blacken(g,parts);
        }
        ct.ThrowIfCancellationRequested();if(!layout.SequenceEqual(Monitors()))throw Error("Displays changed.");
        var path=testPath??PictureFile("Screenshot");b.Save(path,ImageFormat.Png);
        using var check=Image.FromFile(path);
        if(check.Size!=b.Size)throw Error("Screenshot verification failed.");
        return $"Saved {b.Width} × {b.Height} to "+path+(parts.Length>0?". Protected windows are blacked out.":"");
    }
    internal static string? PaintGoal(string q){
        var cleaned=Words(Actions.CommandText(q));
        cleaned=Regex.Replace(cleaned,@"^(?:(?:please|just|could you|would you|can you|i need you to|go ahead and) )+","");
        cleaned=Regex.Replace(cleaned,@" (?:for me|please)$","");
        var m=Regex.Match(cleaned,@"^(?:(?:open|start|launch|bring up|use|go to) (?:microsoft |ms )?paint(?: and then| and| then| to)? ?)?(?:(?:draw|make|create|sketch) (?:me )?(?:a |an |some )?(?:(?:simple|straight|blue) )*(line|lines|circle|square|rectangle|triangle|shapes)(?: in (?:microsoft |ms )?paint)?)?$");
        if(!m.Success||!Words(q).Contains("paint"))return null;return m.Groups[1].Value;
    }
    internal static bool BlueDrawing(Bitmap image,bool circle,int top=0){
        int left=image.Width,right=-1,minY=image.Height,maxY=-1,blue=0;
        bool Ink(Color c)=>c.R<58 && Math.Abs(c.G-89)<42 && Math.Abs(c.B-176)<42;
        for(int y=top;y<image.Height-16;y+=3)for(int x=16;x<image.Width-16;x+=3){
            if(!Ink(image.GetPixel(x,y)))continue;
            left=Math.Min(left,x);right=Math.Max(right,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);blue++;
        }
        if(!circle)return blue>110;
        int width=right-left,height=maxY-minY;
        if(width<55 || height<55 || Math.Abs(width-height)>.13*width)return false;
        int count=0;
        for(int n=0;n<32;n++){
            double angle=Math.PI*n/16;
            for(double radius=.94;radius<=1.025;radius+=.01){
                int x=(int)Math.Round((left+right+width*radius*Math.Cos(angle))/2);
                int y=(int)Math.Round((minY+maxY+height*radius*Math.Sin(angle))/2);
                if(x>=0&&x<image.Width&&y>=0&&y<image.Height&&Ink(image.GetPixel(x,y))){count++;break;}
            }
        }
        return count>=26 && !Ink(image.GetPixel((left+right)/2,(minY+maxY)/2));
    }
    internal static string PaintWork(string shape,CancellationToken ct,Action<string>? trace=null,string request=""){
        if(shape is not ("" or "line" or "lines" or "circle" or "triangle" or "square" or "rectangle" or "shapes"))throw Error("Unknown shape.");
        ct.ThrowIfCancellationRequested();
        string? file=null;
        if(shape!=""){
            file=PictureFile("Orbit "+shape);
            using var b=new Bitmap(900,560);using var g=Graphics.FromImage(b);
            g.Clear(Color.White);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen=new Pen(Color.FromArgb(0,89,176),9);
            switch(shape){
                case "square":g.DrawRectangle(pen,290,120,320,320);break;
                case "rectangle":g.DrawRectangle(pen,150,115,600,330);break;
                case "triangle":g.DrawPolygon(pen,new Point[]{new(450,75),new(205,470),new(695,470)});break;
                case "circle":g.DrawEllipse(pen,260,90,380,380);break;
                case "shapes":g.DrawEllipse(pen,70,160,240,240);g.DrawRectangle(pen,370,175,190,210);g.DrawPolygon(pen,new Point[]{new(730,160),new(620,395),new(840,395)});break;
                default:for(int i=0;i<(shape=="lines"?3:1);i++)g.DrawLine(pen,140,225+i*70,760,225+i*70);break;
            }
            ct.ThrowIfCancellationRequested();b.Save(file,ImageFormat.Png);
        }
        ct.ThrowIfCancellationRequested();
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\mspaint.exe");
        if(!File.Exists(exe))exe=Path.Combine(Environment.SystemDirectory,"mspaint.exe");
        var info=new ProcessStartInfo(exe){UseShellExecute=true};if(file!=null)info.ArgumentList.Add(file);
        trace?.Invoke("paint dispatch");using var p=Process.Start(info);
        bool matched=false;
        for(int i=0;i<55;i++){
            ct.WaitHandle.WaitOne(175);ct.ThrowIfCancellationRequested();
            var h=GetForegroundWindow();GetWindowThreadProcessId(h,out uint pid);
            if(file!=null){
                var key=Path.GetFileNameWithoutExtension(file);
                var candidate=Windows().FirstOrDefault(w=>Name(w).StartsWith(key,StringComparison.OrdinalIgnoreCase));
                if(candidate==0)continue;
                h=candidate;GetWindowThreadProcessId(h,out pid);
            }
            if(h==0 || pid==0)continue;
            try{if(ProcessName(pid)!="mspaint")continue;}catch(ArgumentException){continue;}
            if(!matched){matched=true;trace?.Invoke("paint window matched");if(GetForegroundWindow()==h){var placed=Place(h,LaunchDisplay(request),ct);trace?.Invoke(placed);}}
            if(file!=null && i>=2 && i%3==2){
                try{
                    using var mem=new MemoryStream(Convert.FromBase64String(Operator.Capture(h,true)));
                    using var frame=new Bitmap(mem);
                    if(BlueDrawing(frame,shape=="circle",Math.Max(128,frame.Height/6)) && Name(h).StartsWith(Path.GetFileNameWithoutExtension(file))){
                        trace?.Invoke("paint window pixels verified");return $"Opened {shape} in Paint on {DisplayLabel(h)}. Saved to "+file;
                    }
                }catch(InvalidOperationException){trace?.Invoke("paint frame unavailable");}
            }
            if(GetForegroundWindow()!=h){
                if(i>=12 && file!=null){
                    using var png=new Bitmap(file);
                    if(!BlueDrawing(png,shape=="circle"))throw Error("The saved drawing didn't match.");
                    trace?.Invoke("verified saved pixels and Paint title only");
                    return $"Opened {shape} in Paint on {DisplayLabel(h)} in the background. Verified the file and title only. Saved to "+file;
                }
                continue;
            }
            if(file==null)return "Paint is open on "+DisplayLabel(h)+".";
            if(i<1)continue;
            var area=Bounds(h);area.Inflate(-14,-14);
            if(area.Width<100||area.Height<100)continue;
            using var image=new Bitmap(area.Width,area.Height);
            HiddenCover.Settle();
            using(var screen=Graphics.FromImage(image))screen.CopyFromScreen(area.Location,Point.Empty,area.Size);
            ct.ThrowIfCancellationRequested();if(GetForegroundWindow()!=h||Bounds(h).Width!=area.Width+28)continue;
            if(BlueDrawing(image,shape=="circle",Math.Max(128,image.Height/6))){trace?.Invoke("paint title and blue pixels verified");return $"Opened {shape} in Paint on {DisplayLabel(h)}. Saved to "+file;}
        }
        throw Error(file==null?"Couldn’t verify Paint in front.":"The drawing is saved, but I couldn’t verify it in Paint. "+file);
    }
}


