using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.Loader;
using System.Windows.Forms;

// Usage on Windows 11: ProtectedDesktop <path to DrewOrbit.dll>
// Shows a magenta window with a protected title from a second process for a few
// seconds. No real window is read, and no picture is saved or sent.
if(args[0]=="window"){
    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
    using var form=new Form{Text=args[1],BackColor=Color.Magenta,StartPosition=FormStartPosition.Manual,Location=new(int.Parse(args[2]),120),Size=new(520,360),TopMost=true};
    form.Controls.Add(new Label{Text="MARMALADE",Font=new Font("Arial",40),AutoSize=true,Location=new(40,120)});
    Application.Run(form);
    return;
}
Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
var path=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(context,name)=>{
    var file=Path.Combine(Path.GetDirectoryName(path)!,name.Name+".dll");
    return File.Exists(file)?context.LoadFromAssemblyPath(file):null;
};
var desktop=AssemblyLoadContext.Default.LoadFromAssemblyPath(path).GetType("DrewOrbit.Desktop",true)!;
object? Call(string name,params object?[] a)=>desktop.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!.Invoke(null,a);
var area=Screen.PrimaryScreen!.Bounds;

(int Magenta,bool Hidden) Picture(){
    using var b=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
    bool hidden;
    using(var g=Graphics.FromImage(b))hidden=(bool)Call("Latest",g,area,Call("Monitors"))!;
    int found=0;
    for(int x=0;x<b.Width;x+=2)for(int y=0;y<b.Height;y+=2)if(b.GetPixel(x,y) is {R:>240,G:<15,B:>240})found++;
    return (found,hidden);
}
async Task<Process> Open(string title,int left){
    var p=Process.Start(new ProcessStartInfo(Environment.ProcessPath!){ArgumentList={"window",title,left.ToString()}})!;
    for(int i=0;i<50 && p.MainWindowHandle==0;i++){await Task.Delay(100);p.Refresh();}
    await Task.Delay(700);
    return p;
}
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
var opened=new List<Process>();
try{
    // The same window with an ordinary title proves that the test can see it.
    opened.Add(await Open("Godview color sample",60));
    Check(Picture().Magenta>5000,"an ordinary window stays in the picture");
    opened[0].Kill();opened[0].WaitForExit();await Task.Delay(500);

    opened.Add(await Open("Godview terminal sample",60));
    var direct=Picture();
    Check(direct is {Magenta:0,Hidden:true},"a protected window is blacked out in a new picture: "+direct);
    using var stop=new CancellationTokenSource();
    Call("SamplePanels",stop.Token);await Task.Delay(200);
    var live=Picture();
    Check(live is {Magenta:0,Hidden:true},"and in the pictures kept while live: "+live);
    var (image,info)=await (Task<(string,string)>)Call("FullView","Describe my whole screen on display 1",IntPtr.Zero,stop.Token)!;
    Check(!info.Contains("MARMALADE",StringComparison.OrdinalIgnoreCase),"its text is not read");
    stop.Cancel();

    // It closes right after the live picture was taken, so only that picture can still hold it.
    Call("SamplePanels",CancellationToken.None);await Task.Delay(150);
    opened[1].Kill();
    Check(Picture().Magenta==0,"a window that just closed is not in the kept picture");
    var time=Stopwatch.StartNew();
    for(int i=0;i<20;i++)Call("ProtectedAreas");
    Console.WriteLine($"Checking every open window takes {time.ElapsedMilliseconds/20.0:F1} ms.");
}finally{
    Call("DropPanels");
    foreach(var p in opened){try{if(!p.HasExited)p.Kill();}catch(InvalidOperationException){}p.Dispose();}
}
Console.WriteLine($"PASS {passed} protected window desktop checks");
