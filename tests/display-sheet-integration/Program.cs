using System.Drawing;
using System.Reflection;
using System.Runtime.Loader;

var app=Path.GetFullPath(args.Single());
var directory=Path.GetDirectoryName(app)!;
AssemblyLoadContext.Default.Resolving+=(context,name)=>{
    var file=Path.Combine(directory,name.Name+".dll");
    return File.Exists(file)?context.LoadFromAssemblyPath(file):null;
};
var assembly=AssemblyLoadContext.Default.LoadFromAssemblyPath(app);
var desktop=assembly.GetType("DrewOrbit.Desktop",true)!;
var monitor=desktop.GetNestedType("Monitor",BindingFlags.Public|BindingFlags.NonPublic)!;
var ctor=monitor.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(c=>c.GetParameters().Length==4);
var monitors=Array.CreateInstance(monitor,2);
monitors.SetValue(ctor.Invoke([1,"LEFT",new Rectangle(-640,0,640,360),false]),0);
monitors.SetValue(ctor.Invoke([2,"PORTRAIT",new Rectangle(0,-640,360,640),true]),1);
var compose=desktop.GetMethod("Compose",BindingFlags.Static|BindingFlags.NonPublic)!;
Action<Graphics,Rectangle> draw=(graphics,area)=>graphics.Clear(area.Left<0?Color.Blue:Color.Red);
var task=(Task<(string,string)>)compose.Invoke(null,["Describe all screens",monitors,null,draw,CancellationToken.None,false])!;
var (encoded,info)=await task;
if(!info.Contains("x=0, y=450, width=960, height=540") || !info.Contains("x=1035, y=0, width=810, height=1440"))
    throw new Exception("Composite metadata does not match the rendered cells.");
using var stream=new MemoryStream(Convert.FromBase64String(encoded));
using var bitmap=new Bitmap(stream);
if(bitmap.Size!=new Size(1920,1440) || bitmap.GetPixel(480,720).B<180 || bitmap.GetPixel(1440,720).R<180 || bitmap.GetPixel(980,720).GetBrightness()>.1f)
    throw new Exception("Composite pixels do not match the reported cells and gutter.");
Console.WriteLine("PASS production composite pixels, gutters and coordinate metadata");
