using System.Diagnostics;
using System.Drawing;
using System.IO;
using DrewOrbit;

// How much lighter an opening is than with every pixel of every display in every picture, and whether one can see it.
// The processor draws here, so only the comparison counts and not the time itself.
static class CostCheck{
    internal static void Run(string? save,string? only,Action<bool,string> check){
        OpeningPath.Display[] all=[new(-1920,200,1920,1080,1),new(0,0,2560,1440,1),new(2560,200,1920,1080,1)];const int main=1;
        var views=OpeningPath.Views(all,main);
        foreach(var o in Openings.All.Where(o=>!o.Glass && (only==null || o.Id==only))){
            using var painter=new OpeningPainter(o,software:true);var at=views[main].At(1280,90);var scene=new OpeningPainter.Scene(at.X,at.Y,49*2/1440f,4,true,OpeningPath.Side(views,all,main));
            double before=0,after=0,still=0;float[] moments=[o.Hit-.5f,o.Hit+.6f];
            var fine=all.Select((d,i)=>painter.Make(new(d.W,d.H),views[i],i==main?1:.75)).ToArray();
            var light=all.Select((d,i)=>painter.Make(new(d.W,d.H),views[i],OpeningPace.Sharp(d.W,d.H,i==main))).ToArray();
            double Time(OpeningPainter.Canvas c,float t,int lines,OpeningPainter.Frozen? f=null){
                painter.Still(c,t,lines,scene,false,f);var clock=Stopwatch.StartNew();painter.Still(c,t,lines,scene,false,f);return clock.Elapsed.TotalMilliseconds;
            }
            foreach(float t in moments)for(int i=0;i<all.Length;i++){
                bool m=i==main;int lines=OpeningPainter.MostLines,few=m?OpeningPace.Lines:(int)(OpeningPace.Lines*OpeningPace.SideLines);
                // The displays beside the main one had no limit of their own before.
                before+=Time(fine[i],t,lines)*60;after+=Time(light[i],t,few)*(m?60:30);
                using var a=painter.Still(fine[i],t,lines,scene,true)!;using var b=painter.Still(light[i],t,few,scene,true)!;
                // Compared as they are seen: small noise and single threads differ, the picture must not.
                using var sa=new Bitmap(a,a.Width/6,a.Height/6);using var sb=new Bitmap(b,b.Width/6,b.Height/6);double off=0,la=0,lb=0;int n=0;
                for(int y=0;y<sa.Height;y++)for(int x=0;x<sa.Width;x++,n++){var p=sa.GetPixel(x,y);var q=sb.GetPixel(x,y);off+=(Math.Abs(p.R-q.R)+Math.Abs(p.G-q.G)+Math.Abs(p.B-q.B))/3d;la+=(p.R+p.G+p.B)/3d;lb+=(q.R+q.G+q.B)/3d;}
                Console.WriteLine($"  {o.Id} {t:0.0} s, display {i}: light {la/n:0.0} and {lb/n:0.0}, a pixel differs by {off/n:0.0} of 255");
                check(off/n<(o.Threads?12:3) && Math.Abs(la-lb)/n<Math.Max(1.5,la/n*.1),$"{o.Id} {t:0.0} s, display {i}: it looks the same");
                if(save!=null){
                    using var both=new Bitmap(a.Width/2*2,a.Height/2);using var g=Graphics.FromImage(both);
                    var part=new Rectangle(a.Width/4,a.Height/4,a.Width/2,a.Height/2);g.Clear(Color.Black);g.DrawImage(a,0,0,part,GraphicsUnit.Pixel);g.DrawImage(b,a.Width/2,0,part,GraphicsUnit.Pixel);both.Save(Path.Combine(save,$"light-{o.Id}-{t:0.0}-{i}.png"));
                }
            }
            // The short version: one scene, then only its last step, on the main display and half as often.
            float from=o.ShortFrom;painter.Still(light[main],from,OpeningPainter.MostLines,scene,false,new(o.Stands,true,1));
            still=Time(light[main],from+.3f,OpeningPainter.MostLines,new(o.Stands,false,1))*30*moments.Length;
            Console.WriteLine($"{o.Id}: the light one takes {100*after/before:0}% of the work, the short one {100*still/before:0}%");
            check(after<before*.8,$"{o.Id}: clearly less of the work: {after/before:0.00}");
            if(save!=null){
                float[] times=[from+.1f,o.Land-.1f,o.Land+.15f,(o.Land+o.End)/2,o.End-.03f,o.Over];using var sheet=new Bitmap(640*3,360*2);using var g=Graphics.FromImage(sheet);
                for(int n=0;n<times.Length;n++){using var p=painter.Still(light[main],times[n],OpeningPainter.MostLines,scene,true,new(o.Stands,false,Math.Clamp((times[n]-from)/.25f,0,1)))!;using var back=new SolidBrush(Color.FromArgb(70,95,120));g.FillRectangle(back,n%3*640,n/3*360,638,358);g.DrawImage(p,n%3*640,n/3*360,638,358);}
                sheet.Save(Path.Combine(save,$"short-{o.Id}.png"));
            }
            foreach(var c in fine.Concat(light))c.Dispose();
        }
    }
}
