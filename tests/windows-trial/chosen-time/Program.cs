// How long does it take to read which rows are selected and which boxes are ticked, on a large page in Edge? Made-up pages only.
// Usage: chosen-time <program folder>
using System.Diagnostics;using System.IO;using System.Reflection;using System.Runtime.InteropServices;using System.Runtime.Loader;using System.Text;
string app=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(app,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var read=Assembly.LoadFrom(Path.Combine(app,File.Exists(Path.Combine(app,"Godview.dll"))?"Godview.dll":"DrewOrbit.dll")).GetType("DrewOrbit.Desktop")!.GetMethod("ChosenIn",BindingFlags.Static|BindingFlags.NonPublic)!;
string edge=new[]{@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",@"C:\Program Files\Microsoft\Edge\Application\msedge.exe"}.First(File.Exists);
int bad=0;
foreach(int rows in new[]{100,1000,5000}){
    string dir=Path.Combine(Path.GetTempPath(),"chosen"+rows);Directory.CreateDirectory(dir);
    var page=new StringBuilder("<title>Lake list "+rows+"</title><h1>Lake list</h1><div role=listbox aria-multiselectable=true>");
    for(int i=0;i<rows;i++)page.Append($"<div role=option aria-selected={(i%50==0?"true":"false")}>Boat {i} <input type=checkbox aria-label='Tick {i}' {(i%40==0?"checked":"")}> <button>Open {i}</button></div>");
    File.WriteAllText(Path.Combine(dir,"page.html"),page+"</div>");
    var p=Process.Start(new ProcessStartInfo(edge,$"--no-first-run --user-data-dir=\"{dir}\\profile\" --force-renderer-accessibility --new-window \"file:///{dir.Replace('\\','/')}/page.html\""){UseShellExecute=false})!;
    nint h=0;for(int i=0;i<150 && h==0;i++){Thread.Sleep(200);h=Find("Lake list "+rows);}
    if(h==0){Console.WriteLine("FAIL no window for "+rows);bad++;continue;}
    Thread.Sleep(6000);
    var times=new List<long>();int found=0;
    for(int i=0;i<8;i++){var w=Stopwatch.StartNew();string got=(string)read.Invoke(null,[h])!;times.Add(w.ElapsedMilliseconds);found=got.Split('\n',StringSplitOptions.RemoveEmptyEntries).Length;}
    Console.WriteLine($"{rows} rows, {rows*3} controls: first {times[0]} ms, then {string.Join(", ",times.Skip(1))} ms, {found} chosen");
    if(found<rows/50){Console.WriteLine("FAIL the chosen rows were not found");bad++;}
    try{p.Kill(true);}catch(InvalidOperationException){}
    Thread.Sleep(1500);
}
return bad;
static nint Find(string title){nint hit=0;EnumWindows((w,_)=>{var s=new StringBuilder(300);GetWindowText(w,s,300);if(IsWindowVisible(w) && s.ToString().StartsWith(title))hit=w;return true;},0);return hit;}
[DllImport("user32.dll")]static extern bool EnumWindows(Each e,nint l);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(nint h,StringBuilder s,int n);
[DllImport("user32.dll")]static extern bool IsWindowVisible(nint h);
delegate bool Each(nint h,nint l);
