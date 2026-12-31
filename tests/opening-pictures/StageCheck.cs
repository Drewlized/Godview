using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using DrewOrbit;

// Plays an opening on the real screen, without a graphics card, and looks whether everything is gone afterwards.
static class StageCheck{
    delegate bool Each(nint h,nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each call,nint data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(nint h,StringBuilder name,int size);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    static int Windows(){int n=0;EnumWindows((h,_)=>{var b=new StringBuilder(64);GetClassNameW(h,b,64);GetWindowThreadProcessId(h,out uint p);if(p==(uint)Environment.ProcessId && b.ToString()=="GodviewOpening")n++;return true;},0);return n;}
    internal static void Run(string? save,Action<bool,string> check){
        foreach(var (id,how) in new[]{("threads","to the end"),("glass","all of it"),("eye","all of it"),("threads","clicked"),("rings","ended"),("streams","short"),("glass","short")}){
            int arrived=0;nint front=GetForegroundWindow();var clock=Stopwatch.StartNew();
            var stage=OpeningStage.Begin(Openings.All.First(o=>o.Id==id),true,Path.Combine(Path.GetTempPath(),"opening-check"),()=>Interlocked.Increment(ref arrived),software:true,brief:how=="short");
            int most=0;bool pictured=false;
            while(!stage.Over.Wait(100) && clock.Elapsed.TotalSeconds<40){
                most=Math.Max(most,Windows());
                if(how=="clicked" && most>0)stage.Finish();
                if(how=="ended" && most>0)stage.End();
                if(save!=null && how=="to the end" && most>0 && !pictured && clock.Elapsed.TotalSeconds>5){
                    pictured=true;var b=System.Windows.Forms.Screen.PrimaryScreen!.Bounds;using var shot=new Bitmap(b.Width,b.Height);
                    using(var g=Graphics.FromImage(shot))g.CopyFromScreen(b.Location,Point.Empty,b.Size);shot.Save(Path.Combine(save,"on-the-screen.png"));
                }
            }
            Console.WriteLine($"{id}, {how}: {stage.Note}, {most} windows, {clock.Elapsed.TotalSeconds:0.0} s");
            check(stage.Over.IsCompleted,$"{id}: it comes to an end");
            check(arrived==1,$"{id}: the small bar is told once: {arrived}");
            check(Windows()==0,$"{id}: no window stays");
            check(GetForegroundWindow()==front,$"{id}: the app in front keeps the keyboard");
            if(how=="short")check(stage.Note.Contains("short") && clock.Elapsed.TotalSeconds<30,$"{id}: the short version plays: {stage.Note}");
            else if(id=="glass")check(stage.Note.Contains("screen seen"),$"glass: it breaks a picture of the real screen: {stage.Note}");
            check(!stage.Note.StartsWith("failed"),$"{id}: it plays: {stage.Note}");
        }
    }
}
