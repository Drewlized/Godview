using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Windows.Forms;

// Usage on Windows 11: ProtectedDesktop <path to DrewOrbit.dll>
// Shows a magenta window with a protected title from a second process for a few
// seconds. No real window is read, and no picture is saved or sent.
if(args[0]=="window"){
    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
    using var form=new Form{Text=args[1],BackColor=Color.Magenta,StartPosition=FormStartPosition.Manual,Location=new(int.Parse(args[2]),120),Size=new(520,360),TopMost=true};
    form.Controls.Add(new Label{Text="MARMALADE",Font=new Font("Arial",40),AutoSize=true,Location=new(40,120)});
    if(args.Length>3){form.BackColor=Color.Navy;form.Controls.Clear();form.Shown+=(_,_)=>Native.SetWindowDisplayAffinity(form.Handle,0x11);}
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
// Live pictures start only after the windows have been watched for a moment.
async Task Live(){for(int i=0;i<4;i++){Call("SamplePanels",CancellationToken.None);await Task.Delay(150);}}
async Task<Process> Open(string title,int left,bool leftOut=false){
    var start=new ProcessStartInfo(Environment.ProcessPath!){ArgumentList={"window",title,left.ToString()}};
    if(leftOut)start.ArgumentList.Add("leftout");
    var p=Process.Start(start)!;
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
    await Live();
    var live=Picture();
    Check(live is {Magenta:0,Hidden:true},"and in the pictures kept while live: "+live);
    var (image,info)=await (Task<(string,string)>)Call("FullView","Describe my whole screen on display 1",IntPtr.Zero,stop.Token)!;
    Check(!info.Contains("MARMALADE",StringComparison.OrdinalIgnoreCase),"its text is not read");
    stop.Cancel();

    // A window that hides from screen copies shows in them as whatever is behind it.
    opened.Add(await Open("Godview cover sample",60,true));
    Check(Picture().Magenta==0,"a window left out of copies does not uncover it");
    opened[2].Kill();opened[2].WaitForExit();await Task.Delay(700);

    Picture();Native.ShowWindowAsync(opened[1].MainWindowHandle,6);
    bool faded=true;for(int i=0;i<4;i++){faded&=Picture().Magenta==0;await Task.Delay(40);}
    Check(faded,"it stays hidden while it is minimized");
    Native.ShowWindowAsync(opened[1].MainWindowHandle,9);await Task.Delay(700);

    // It closes right after the live picture was taken, so only that picture can still hold it.
    await Live();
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

static class Native{
    [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr h,uint affinity);
    [DllImport("user32.dll")] internal static extern bool ShowWindowAsync(IntPtr h,int command);
}
