using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DrewOrbit;
using F=System.Windows.Forms;

// Real pictures of the floating reply and the caption, measured pixel by pixel, and
// the time between the frames of a real reply on the screen.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
string? save=args.SkipWhile(a=>a!="--save").Skip(1).FirstOrDefault();
if(save!=null)Directory.CreateDirectory(save);
const string Many="The van holds seven people and all the bags. Leave on Friday at nine, stop for lunch near the lake, and you arrive before it gets dark.";
double[] scales=[1,1.25,1.5,1.75,2,3];

int[] Raw(Bitmap b){
    var data=b.LockBits(new(Point.Empty,b.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);var all=new int[b.Width*b.Height];
    for(int y=0;y<b.Height;y++)Marshal.Copy(data.Scan0+y*data.Stride,all,y*b.Width,b.Width);
    b.UnlockBits(data);return all;
}
// Where something is, judged by a pixel rule.
Rectangle Find(int[] p,int width,Func<int,bool> seen,int from=0,int to=int.MaxValue){
    int l=int.MaxValue,t=int.MaxValue,r=-1,b=-1;
    for(int y=from;y<Math.Min(to,p.Length/width);y++)for(int x=0;x<width;x++)if(seen(p[y*width+x])){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
    return r<0?Rectangle.Empty:Rectangle.FromLTRB(l,t,r+1,b+1);
}
bool Dark(int p)=>(uint)p>>24>127;bool Light(int p)=>(uint)p>>24>200 && (p&255)>127;
(ReplyText.Row[][] Pages,double S) Made(string text,ReplyLook look,double scale){
    double s=ReplyStyle.Crisp(scale),em=ReplyStyle.Font*s;
    return(ReplyPaint.Measured(s,m=>ReplyText.Pages(text,ReplyStyle.Widest*em-2*look.Side*em,m)),s);
}
if(!args.Contains("--frames")){
Console.WriteLine("Ink: free pixels around the letters (above a capital, below the line, left, right)");
foreach(double scale in scales)foreach(double size in ReplyStyle.Sizes)foreach(var (name,text) in new[]{("one line","HxH"),("two lines","HoH\nHxH"),("five lines","HxH\nHoH\nHnH\nHzH\nHxH"),("second page",string.Join("\n",Enumerable.Repeat("HnH",9)))}){
    var look=ReplyStyle.Ink;var (pages,s)=Made(text,look,scale*size);var rows=pages[^1];
    var motion=new ReplyMotion(rows,s,look,look.Letters);using var paint=new ReplyPaint(rows,s,look);
    using var still=paint.Frame(motion,motion.Quiet+1);var p=Raw(still);
    var box=Find(p,still.Width,Dark);var ink=Find(p,still.Width,Light);
    int top=ink.Top-box.Top,bottom=box.Bottom-ink.Bottom,left=ink.Left-box.Left,right=box.Right-ink.Right;
    string at=$"{name}, {scale*100}%, size {size}: {top} {bottom} {left} {right}";
    if(size==1)Console.WriteLine("  "+at);
    Check(Math.Abs(top-bottom)<=Math.Max(1,Math.Round(.02*motion.Em)),"as much space above as below. "+at);
    Check(Math.Abs(left-right)<=Math.Max(2,Math.Ceiling(.12*motion.Em)),"as much space left as right. "+at);
    // While it opens the first letters are already in the middle, and while it closes they stay.
    using var opens=paint.Frame(motion,look.Appear+look.Fade+120);var o=Raw(opens);var early=Find(o,opens.Width,Dark);var first=Find(o,opens.Width,Light,0,box.Top+(int)motion.Text(1).Y-(int)(motion.Em*.2));
    if(rows.Length==1 && !first.IsEmpty)Check(Math.Abs(first.Top-early.Top-(early.Bottom-first.Bottom))<=Math.Max(1,Math.Round(.02*motion.Em)),$"in the middle while it opens: {first} in {early}. "+at);
    // Sharp: the letters stand on the edge of a pixel, and so do the tops of the small ones.
    int w=still.Width;int under=Enumerable.Range(0,w).Max(x=>p[ink.Bottom*w+x]&255),foot=Enumerable.Range(0,w).Max(x=>p[(ink.Bottom-1)*w+x]&255);
    Check(foot>250 && under<8,$"a sharp lower edge: {foot} above {under}. "+at);
}
foreach(double scale in scales)foreach(var look in ReplyStyle.Looks){
    var (pages,s)=Made("nxz",look,scale);var motion=new ReplyMotion(pages[0],s,look,look.Letters);using var paint=new ReplyPaint(pages[0],s,look);
    using var still=paint.Frame(motion,motion.Quiet+1);var p=Raw(still);int w=still.Width;
    bool ink=look.Plate.A>0;Func<int,bool> full=ink?Light:q=>(uint)q>>24>250 && (q>>16&255)<60;
    var box=Find(p,w,full);int height=(int)Math.Round(motion.Em/2);
    // Flat tops of a z: full strength in the first row and nothing of it in the row above.
    int Level(int y)=>Enumerable.Range(box.Left,box.Width).Max(x=>ink?p[y*w+x]&255:(int)((uint)p[y*w+x]>>24)-(p[y*w+x]>>16&255));
    Check(Math.Abs(box.Height-height)<=Math.Max(1,Math.Round(.04*motion.Em)) && Level(box.Bottom)<30 && Level(box.Bottom-1)>200,$"{look.Name} at {scale*100}%: small letters are {height} pixels high and sharp: {box.Height}, {Level(box.Top-1)} {Level(box.Top)} {Level(box.Bottom-1)} {Level(box.Bottom)}");
    if(save!=null){using var sheet=new Bitmap(still.Width,still.Height);using(var g=Graphics.FromImage(sheet)){g.Clear(Color.FromArgb(214,226,236));g.DrawImageUnscaled(still,0,0);}sheet.Save(Path.Combine(save,$"letters-{look.Name}-{scale*100}.png"));}
}
Console.WriteLine("Caption: free pixels above and below");
foreach(double scale in scales)foreach(string text in new[]{"HxH","HxH HnH HoH HxH HnH HoH"}){
    int size=(int)Math.Round(18*scale);using var b=LabelSurface.Render(text,size,Color.White,false,(int)((text.Length>5?150:500)*scale),0);var p=Raw(b);
    var ink=Find(p,b.Width,q=>Light(q) && (q>>16&255)>127);int half=b.Width/2;
    int top=Enumerable.Range(0,b.Height).First(y=>(uint)p[y*b.Width+half]>>24>200),bottom=Enumerable.Range(0,b.Height).Last(y=>(uint)p[y*b.Width+half]>>24>200)+1;
    string at=$"{scale*100}%{(text.Length>5?", more lines":"")}: {ink.Top-top} {bottom-ink.Bottom}";Console.WriteLine("  "+at);
    Check(Math.Abs(ink.Top-top-(bottom-ink.Bottom))<=2,"the caption's words are in the middle. "+at);
    if(save!=null)b.Save(Path.Combine(save,$"caption-{scale*100}-{text.Length}.png"));
}
// Painting only the changed part must give the same picture as painting all of it.
foreach(var look in ReplyStyle.Looks)foreach(double scale in new[]{1,2.0}){
    var (pages,s)=Made(Many,look,scale);var motion=new ReplyMotion(pages[0],s,look,look.Letters);using var part=new ReplyPaint(pages[0],s,look);using var whole=new ReplyPaint(pages[0],s,look);
    int worst=0,round=0;double where=0;long area=0,all=0;
    for(double t=0;t<motion.Ends;t+=t>motion.Quiet && t<motion.Leaves-40?300:6.94){
        var dirty=part.Paint(motion,t);area+=dirty.Height;all+=part.Canvas.Size.Height;if(round++%8!=0 && t<motion.Leaves)continue;
        using var a=new Bitmap(part.Canvas.Image);
        using var fresh=new ReplyPaint(pages[0],s,look);using var b=fresh.Frame(motion,t);
        var x=Raw(a);var y=Raw(b);
        for(int i=0;i<x.Length;i++)if(x[i]!=y[i]){int d=0;for(int c=0;c<32;c+=8)d=Math.Max(d,Math.Abs((x[i]>>c&255)-(y[i]>>c&255)));if(d>worst){worst=d;where=t;}}
    }
    Check(worst<=2,$"{look.Name} at {scale*100}%: only the changed part is painted, and nothing is missed: {worst} at {where:0} of {motion.Written:0}");
    using var again=new ReplyPaint(pages[0],s,look);int n=0;var watch=Stopwatch.StartNew();
    for(double t=0;t<motion.Written;t+=6.94,n++)again.Paint(motion,t);
    Console.WriteLine($"{look.Name} at {scale*100}%: {100*area/all}% of the picture painted for each frame, {watch.Elapsed.TotalMilliseconds/n:0.00} ms");
}

}
if(args.Contains("--still"))return failed==0?0:1;
Console.WriteLine("Frames on the screen: each a second, middle, slowest of twenty and longest time between two, and the time to draw one, in ms");
var display=F.Screen.PrimaryScreen!.WorkingArea;
using(var reply=new FloatingReply(()=>true)){
    var frames=new List<(double At,double Work)>();reply.Measure((at,work)=>{lock(frames)frames.Add((at,work));});
    // However it goes, the rest of the app knows soon that it has gone.
    foreach(bool still in new[]{false,true})foreach(int after in new[]{0,1200})foreach(var (how,end) in new(string,Action)[]{("removed",reply.Drop),("stopped",reply.Stop),("cleared",reply.Clear)}){
        LabelSurface.Reduced=still;
        bool up=reply.Show("It opens the menu.",new(display,1,null,[],[],new Point(display.Left+50,display.Top+20)),true) && reply.Visible;
        Thread.Sleep(after);end();var left=Stopwatch.StartNew();while(reply.Visible && left.ElapsedMilliseconds<1500)Thread.Sleep(10);
        Check(up && !reply.Visible && reply.Where==null,$"{how} after {after} ms{(still?", without movement":"")}: known after {left.ElapsedMilliseconds} ms");
    }
    LabelSurface.Reduced=false;
    foreach(string load in new[]{"calm","window busy","all processors busy"})foreach(var look in ReplyStyle.Looks)foreach(double scale in new[]{1,1.25,1.5,2}){
        lock(frames)frames.Clear();
        using var stop=new CancellationTokenSource();
        var busy=load=="all processors busy"?Enumerable.Range(0,Environment.ProcessorCount).Select(_=>{var t=new Thread(()=>{double x=1;while(!stop.IsCancellationRequested)for(int i=0;i<1000;i++)x=Math.Sqrt(x+i);}){IsBackground=true};t.Start();return t;}).ToArray():[];
        reply.Style=look;reply.Speed=1;
        if(!reply.Show(Many,new(display,scale,null,[],[],new Point(display.Left+display.Width/2,display.Top+20)),true)){Console.WriteLine("  no room at "+scale);stop.Cancel();continue;}
        var watch=Stopwatch.StartNew();
        // The window does nothing else than wait, or it is stuck in long pieces of work.
        while(watch.ElapsedMilliseconds<3500)if(load=="window busy")Thread.SpinWait(3000000);else{if(args.Contains("--pump"))F.Application.DoEvents();Thread.Sleep(10);}
        (double At,double Work)[] seen;lock(frames)seen=frames.ToArray();
        reply.Drop();stop.Cancel();foreach(var t in busy)t.Join();Thread.Sleep(80);
        var gaps=seen.Skip(6).Zip(seen.Skip(7),(a,b)=>b.At-a.At).Order().ToArray();if(gaps.Length<10){Check(false,"no frames");continue;}
        if(args.Contains("--gaps"))foreach(var (a,b) in seen.Zip(seen.Skip(1)))if(b.At-a.At>30)Console.WriteLine($"debuggap {a.At-seen[0].At:0} +{b.At-a.At:0} work {a.Work:0.0}");
        var works=seen.Skip(6).Select(f=>f.Work).Order().ToArray();
        Console.WriteLine($"  {load}, {look.Name}, {scale*100}%: {1000/gaps.Average():0} a second, {gaps[gaps.Length/2]:0.0} {gaps[gaps.Length*95/100]:0.0} {gaps[^1]:0.0}, drawing {works[works.Length/2]:0.00} {works[works.Length*95/100]:0.00}");
    }
    var idle=0;lock(frames)frames.Clear();Thread.Sleep(500);lock(frames)idle=frames.Count;Check(idle==0,"nothing runs when no reply is shown: "+idle);
}
Console.WriteLine($"{(failed==0?"PASS":"FAILED")} {passed} picture checks, {failed} failed");
return failed==0?0:1;
