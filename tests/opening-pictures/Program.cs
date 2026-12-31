using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using DrewOrbit;

// Real pictures of every opening, drawn with the program's own shaders and measured.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
string? Option(string name)=>args.SkipWhile(a=>a!=name).Skip(1).FirstOrDefault();
string? save=Option("--save"),only=Option("--only");
string? tilesFile=Option("--tiles");using var tiles=tilesFile==null?null:new Bitmap(OpeningLooks.Wide,OpeningLooks.High*Openings.All.Length);
int height=int.TryParse(Option("--height"),out int asked)?asked:540;
if(save!=null)Directory.CreateDirectory(save);

int[] Raw(Bitmap b){
    var data=b.LockBits(new(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);var all=new int[b.Width*b.Height];
    for(int y=0;y<b.Height;y++)Marshal.Copy(data.Scan0+y*data.Stride,all,y*b.Width,b.Width);
    b.UnlockBits(data);return all;
}
static double Bright(int p)=>((p>>16&255)+(p>>8&255)+(p&255))/3d;
static int Alpha(int p)=>(int)((uint)p>>24);
// A desktop behind it, to see what shows through.
Bitmap Desktop(Size size){
    var b=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);using var g=Graphics.FromImage(b);
    using var fill=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(Point.Empty,b.Size),Color.FromArgb(58,84,110),Color.FromArgb(150,120,130),30f);g.FillRectangle(fill,0,0,b.Width,b.Height);
    using var paper=new SolidBrush(Color.FromArgb(235,238,242));g.FillRectangle(paper,b.Width*.55f,b.Height*.3f,b.Width*.35f,b.Height*.5f);
    using var word=new Font("Arial",b.Height*.03f);g.DrawString("A window on the desktop",word,Brushes.Black,b.Width*.57f,b.Height*.33f);
    return b;
}
Bitmap Over(Bitmap top){var b=Desktop(top.Size);using var g=Graphics.FromImage(b);g.DrawImageUnscaled(top,0,0);return b;}
OpeningPath.Display[] one=[new(0,0,height*16/9,height,1)];
OpeningPath.Display[] three=[new(-height*4/3,height/14,height*4/3,height*3/4,1),new(0,0,height*16/9,height,1.25),new(height*16/9,-height/24,height*4/3,height*5/6,1)];

foreach(var o in Openings.All.Where(o=>only==null || o.Id==only)){
    var clock=Stopwatch.StartNew();
        foreach(var (name,displays,main) in new[]{("one",one,0),("three",three,1)}){
        if(name=="three" && only==null && o.Mode is not (0 or 4 or 6 or 7 or -1))continue;
        clock.Restart();using var painter=new OpeningPainter(o,software:true);
        Console.WriteLine($"{o.Id}: ready in {clock.ElapsedMilliseconds} ms on {painter.Card}");
        var views=OpeningPath.Views(displays,main);
        if(o.Glass)for(int i=0;i<displays.Length;i++){
            using var desk=Desktop(new(displays[i].W,displays[i].H));var data=desk.LockBits(new(Point.Empty,desk.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            painter.Show(data.Scan0,desk.Size,views[i]);desk.UnlockBits(data);
        }
        var m=displays[main];double k=Math.Min(m.H,m.W*1.15);
        // The small bar's circle: at the top, in the middle of the main display.
        double cx=m.W/2d,cy=(14+76)*m.Scale*height/1080,radius=49*m.Scale*height/1080;
        var at=views[main].At(cx,cy);
        var scene=new OpeningPainter.Scene(at.X,at.Y,(float)(radius*2/k),4,displays.Length>1,OpeningPath.Side(views,displays,main));
        var canvases=displays.Select((d,i)=>painter.Make(new(d.W,d.H),views[i],1)).ToArray();
        float[] moments=o.Glass?[.02f,.6f,1.3f,o.Hit+.15f,o.Hit+.6f,3.2f,4.3f,4.7f,o.End-.03f,o.Over]:o.Jumps?[.02f,.9f,o.Hit-.6f,o.Hit+.12f,o.Hit+1,o.Land+.15f,o.Land+.35f,o.Land+.56f,o.Land+.72f,o.Over]:[.02f,.9f,o.Hit-.6f,o.Hit+.12f,o.Hit+1,o.Back+.75f,o.Back+1.4f,(o.Land+o.End)/2,o.End-.03f,o.Over];
        if(tiles!=null && name=="one"){
            // One small picture for the settings, at the moment that shows best which one it is.
            float best=o.Id switch{"glass"=>o.Hit+.30f,"deep"=>1.9f,"threads"=>1.25f,"eclipse"=>2.0f,"streams"=>1.9f,"voice"=>1.35f,"galaxies"=>1.0f,"rings"=>2.2f,_=>o.Hit-.35f};
            using var large=painter.Still(canvases[0],best,OpeningPainter.MostLines,scene,true)!;
            using var g=Graphics.FromImage(tiles);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(large,new Rectangle(0,Array.IndexOf(Openings.All,o)*OpeningLooks.High,OpeningLooks.Wide,OpeningLooks.High),new Rectangle(large.Width/14,large.Height/14,large.Width*6/7,large.Height*6/7),GraphicsUnit.Pixel);
        }
        var strip=new List<Bitmap>();clock.Restart();
        for(int n=0;n<moments.Length;n++){
            var parts=canvases.Select(c=>painter.Still(c,moments[n],OpeningPainter.MostLines,scene,true)!).ToArray();
            var p=Raw(parts[main]);int w=m.W,h=m.H;string where=$"{o.Id}, {name}, {moments[n]:0.00} s";
            double all=p.Average(Bright),solid=p.Average(v=>(double)Alpha(v));
            Check(p.All(v=>Alpha(v)>=0),where);
            Check(p.All(v=>(v>>16&255)<=Alpha(v)+3 && (v>>8&255)<=Alpha(v)+3 && (v&255)<=Alpha(v)+3) || moments[n]>o.Back,"light never exceeds its cover: "+where);
            if(o.Glass && n is 0 or 8 && o.Glass){
                // At both ends the glass is the screen itself, so nothing jumps.
                for(int i=0;i<parts.Length;i++){
                    using var desk=Desktop(parts[i].Size);var real=Raw(desk);var seen=Raw(parts[i]);long off=0,far=0;
                    for(int q=0;q<real.Length;q++){int d=Math.Max(Math.Abs((real[q]>>16&255)-(seen[q]>>16&255)),Math.Max(Math.Abs((real[q]>>8&255)-(seen[q]>>8&255)),Math.Abs((real[q]&255)-(seen[q]&255))));if(d>2)off++;if(d>60)far++;}
                    Console.WriteLine($"  display {i}: {100d*off/real.Length:0.000}% differs from the screen");
                    Check(n==0?off==0:far<real.Length*.03,$"the same as the screen: {where}, display {i}: {off} of {real.Length}, far {far}");
                }
            }
            if(n==0 && !o.Glass)Check(all<6,"starts dark: "+where+" "+all);
            if(n is >0 and <5)Check(all is >1.5 and <200,"something to see, and not all white: "+where+" "+all);
            if(n is >0 and <5)Check(solid>250,"covers the desktop: "+where+" "+solid);
            if(n==3)Check(p.Max(Bright)>(o.Glass?200:235),"the hit is bright: "+where);
            if(n==8 && !o.Glass){
                // Everything that is left is around the circle of the small bar.
                double inside=0,outside=0;
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){double d=Math.Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy));if(d<radius*(o.Jumps?8:1.9))inside+=Bright(p[y*w+x]);else outside+=Bright(p[y*w+x]);}
                Check(inside>outside && inside>0,"has landed on the small bar: "+where+$" {inside:0} inside, {outside:0} outside");
                Check(solid<60,"the desktop is free again: "+where+" "+solid);
            }
            if(n==9)Check(all<.6 && solid<1,"nothing stays: "+where+" "+all+" "+solid);
            Console.WriteLine($"  {name} {moments[n]:0.00} s: light {all:0.0}, cover {solid:0}");
            if(save!=null){
                int left=displays.Min(d=>d.X),top=displays.Min(d=>d.Y);var sheet=new Bitmap(displays.Max(d=>d.X+d.W)-left,displays.Max(d=>d.Y+d.H)-top);
                using(var g=Graphics.FromImage(sheet)){g.Clear(Color.FromArgb(24,24,28));for(int i=0;i<parts.Length;i++){using var seen=Over(parts[i]);g.DrawImageUnscaled(seen,displays[i].X-left,displays[i].Y-top);}}
                strip.Add(sheet);
            }
            foreach(var part in parts)part.Dispose();
        }
        Console.WriteLine($"  {moments.Length*displays.Length} pictures in {clock.ElapsedMilliseconds} ms");
        if(strip.Count>0){
            int w=strip[0].Width/2,h=strip[0].Height/2;using var sheet=new Bitmap(w*2,h*5);
            using(var g=Graphics.FromImage(sheet)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;for(int i=0;i<strip.Count;i++)g.DrawImage(strip[i],i%2*w,i/2*h,w,h);}
            sheet.Save(Path.Combine(save!,$"{o.Id}-{name}.png"));foreach(var b in strip)b.Dispose();
        }
        foreach(var c in canvases)c.Dispose();
    }
}
tiles?.Save(tilesFile!,ImageFormat.Png);
if(only is null or "menus"){var thread=new Thread(()=>MenuPictures.Run(save,Check));thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();}
if(args.Contains("--stage"))StageCheck.Run(save,Check);
if(args.Contains("--menus"))MenuSpeed.Run(Check);
if(args.Contains("--cost"))CostCheck.Run(save,Option("--opening"),Check);
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
