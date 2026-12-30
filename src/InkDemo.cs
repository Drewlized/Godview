using System;using System.Drawing;using System.Drawing.Imaging;using System.IO;using System.Linq;
namespace DrewOrbit;
static class InkDemo{internal static void Run(string dir){try{
 foreach(var look in ReplyStyle.Looks){double s=ReplyStyle.Crisp(2);var rows=ReplyPaint.Measured(s,m=>ReplyText.Pages("Your visit is on Tuesday morning.",900,m))[0];
 var mo=new ReplyMotion(rows,s,look,look.Letters);using var p=new ReplyPaint(rows,s,look);
 double b=mo.Begins,w=mo.Written;double[] at=look.Slides?[look.Appear+1,look.Appear+80,look.Appear+199,look.Appear+235,b+60,b+250,(b+w)/2,w,w+60,w+120,w+180,w+260,w+350,w+500,w+650]:[look.Appear,b+100,(b+w)/2,w,w+300];
 int i=0;foreach(double t in at){using var f=p.Frame(mo,t);using var o=new Bitmap(f.Width,f.Height);using(var g=Graphics.FromImage(o)){g.Clear(Color.FromArgb(195,226,236));g.DrawImage(f,0,0);}o.Save(Path.Combine(dir,$"{look.Name}{i++:00}.png"));}}
 File.WriteAllText(Path.Combine(dir,"done.txt"),"ok");}catch(Exception e){File.WriteAllText(Path.Combine(dir,"done.txt"),e.ToString());}
 System.Diagnostics.Process.GetCurrentProcess().Kill();}}
