using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Windows.Forms;

// Usage: QuickWindows <built app folder>
// On a real Windows: the facts about this PC, the lists in a file of their own, and the two halves of the screen with a
// window of this test. Your lists and settings aren't touched, and nothing on the internet is opened.
if(args is ["--window"]){Application.Run(new Form{Text="Halves",Size=new Size(700,500),StartPosition=FormStartPosition.CenterScreen});return;}
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists));
const BindingFlags Any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
Type T(string name)=>app.GetType("DrewOrbit."+name,true)!;
object? Call(string type,string name,object? on,params object?[] a)
{
    try{return T(type).GetMethods(Any).Single(m=>m.Name==name && m.GetParameters().Length==a.Length && m.GetParameters().Zip(a).All(x=>x.Second==null || x.First.ParameterType.IsInstanceOfType(x.Second))).Invoke(on,a);}
    catch(TargetInvocationException e){throw e.InnerException!;}
}

foreach(string fact in new[]{"name","windows","ip","ram","ram used","cpu","cpu used","gpu","uptime","resolution","network","online"}){
    var clock=Stopwatch.StartNew();
    try{
        string said=(string)Call("PcFacts","Read",null,fact,(nint)0,CancellationToken.None)!;
        Console.WriteLine($"  {fact}: {said} ({clock.ElapsedMilliseconds} ms)");
        Check(said!="Windows didn’t tell me that." && clock.ElapsedMilliseconds<4000,"The fact "+fact);
    }catch(Exception e){Check(false,$"The fact {fact}: {e.GetType().Name} {e.Message}");}
}
Console.WriteLine("  dark mode: "+(Call("PcFacts","Dark",null)??"unknown"));

string place=Path.Combine(Path.GetTempPath(),"godview-lists-"+Guid.NewGuid().ToString("N")),file=Path.Combine(place,"lists.bin");
try{
    object Store()=>Activator.CreateInstance(T("ListStore"),Any,null,[file],null)!;
    string Say(string q)=>(string)Call("ListStore","Do",Store(),Call("ListAsk","Read",null,q))!;
    Check(Say("add milk and eggs to my shopping list")=="I added milk and eggs to your shopping list.","Adding");
    Check(Say("what's on my shopping list")=="Your shopping list: milk and eggs.","Reading after a restart");
    Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("milk") && !System.Text.Encoding.Unicode.GetString(File.ReadAllBytes(file)).Contains("milk"),"The file doesn't show the words");
    Check(Directory.GetFiles(place).Length==1,"No other file is left");
    File.WriteAllText(file,"broken");
    bool refused=false;try{Say("add bread to my shopping list");}catch(Exception e) when(e is System.Security.Cryptography.CryptographicException or IOException or System.Text.Json.JsonException){refused=true;}
    Check(refused && File.ReadAllText(file)=="broken","A file that can't be read is not written over");
}finally{if(Directory.Exists(place))Directory.Delete(place,true);}

// GODVIEW never moves a window of its own process, so this one belongs to another.
using var other=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--window"){UseShellExecute=false})!;
try{
    for(int i=0;i<60 && other.MainWindowHandle==0;i++){Thread.Sleep(150);other.Refresh();}
    nint handle=other.MainWindowHandle;Thread.Sleep(500);
    try{Call("Desktop","Check",null,handle,false);}catch(InvalidOperationException e){throw new Exception("Run this test as a normal user. "+e.Message);}
    var work=Screen.FromHandle(handle).WorkingArea;
    foreach(bool big in new[]{false,true})foreach(bool left in new[]{true,false}){
        if(big)ShowWindow(handle,3);
        Thread.Sleep(400);
        string said=(string)Call("Desktop","HalfWindow",null,handle,left,CancellationToken.None)!;
        var seen=DwmGetWindowAttribute(handle,9,out var r,16)==0 || GetWindowRect(handle,out r)?Rectangle.FromLTRB(r.L,r.T,r.R,r.B):default;
        var want=(Rectangle)Call("Desktop","Half",null,work,left)!;
        Check(said.StartsWith("It’s on the "+(left?"left":"right")) && Math.Abs(seen.Left-want.Left)<=2 && Math.Abs(seen.Right-want.Right)<=2 && Math.Abs(seen.Height-want.Height)<=2,$"The {(left?"left":"right")} half{(big?" from full size":"")}: {said} {seen} instead of {want}");
    }
}catch(Exception e){Check(false,"The halves: "+e.Message);}
finally{if(!other.HasExited)other.Kill();}
Console.WriteLine(failed==0?$"ALL {passed} PASSED":$"{failed} FAILED, {passed} passed");
Environment.Exit(failed==0?0:1);

[DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int what,out Edge value,int size);
[DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Edge value);
[DllImport("user32.dll")] static extern bool ShowWindow(nint h,int how);
struct Edge{public int L,T,R,B;}
