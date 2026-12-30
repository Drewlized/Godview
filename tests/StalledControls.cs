using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;
// Read numbered controls and selected text from a window that stops answering.
// Only fixture windows on a private desktop. No input is sent.
internal static class StalledControls {
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static void Check(bool ok,string what){if(!ok)throw new Exception(what);Log("PASS "+what);}
    static void Wait(string path){if(!SpinWait.SpinUntil(()=>File.Exists(path),8000))throw new Exception("Missing "+path);}
    [STAThread]
    static void Main(string[] args){
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--fixture")){Target();return;}
            using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--fixture"){UseShellExecute=false})!;
            try{Wait("ready");Task.Run(()=>Run(nint.Parse(File.ReadAllText("ready")))).GetAwaiter().GetResult();}
            finally{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}
            Log("PASS stalled controls");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    static async Task Run(nint h){
        var board=await Desktop.ReadNumbers(h,default);
        Check(board?.Items.Any(c=>c.Label=="Forecast")==true,"answering window is numbered");
        File.WriteAllText("stall","");
        Wait("stalled");
        var time=Stopwatch.StartNew();
        using var stop=new CancellationTokenSource();
        var reading=Desktop.ReadNumbers(h,stop.Token);
        await Task.Delay(300);
        stop.Cancel();
        try{await reading;throw new Exception("Stop was lost");}
        catch(OperationCanceledException){Check(time.ElapsedMilliseconds<1500,"Stop releases the wait");}
        time.Restart();
        Check(await Desktop.ReadNumbers(h,default)==null && time.ElapsedMilliseconds<500,"no second worker beside the stalled one");
        File.WriteAllText("resume","");
        Wait("resumed");
        Check(await Fresh(h),"numbers return once the window answers");
        File.Delete("stall");File.Delete("stalled");File.Delete("resume");File.Delete("resumed");
        File.WriteAllText("stall","");
        Wait("stalled");
        time.Restart();
        Check(await Desktop.ReadNumbers(h,default)==null && time.ElapsedMilliseconds is >=4500 and <7000,"a stalled window ends at the five second deadline");
        time.Restart();
        Check(await Desktop.ReadNumbers(h,default)==null && time.ElapsedMilliseconds<500,"the abandoned worker still holds the only slot");
        // The same pattern guards copying a selection.
        time.Restart();
        var selected=await ScreenText.Selections.TryRead(ct=>ScreenText.Selection(h,ct),TimeSpan.FromMilliseconds(700),default);
        Log($"INFO selection read returned {(selected==null?"nothing in time":$"{selected.Length} characters")} after {time.ElapsedMilliseconds} ms, viewable {Desktop.Viewable(h)}");
        Check(string.IsNullOrEmpty(selected) && time.ElapsedMilliseconds<2500,"selected text read is bounded too");
        File.WriteAllText("resume","");
        Wait("resumed");
        Check(await Fresh(h),"numbers return after a missed deadline");
    }
    static async Task<bool> Fresh(nint h){
        var time=Stopwatch.StartNew();
        Desktop.Board? fresh=null;
        while(fresh==null && time.ElapsedMilliseconds<20000){fresh=await Desktop.ReadNumbers(h,default);if(fresh==null)await Task.Delay(50);}
        Log("INFO recovered after "+time.ElapsedMilliseconds+" ms");
        return fresh?.Items.Any(c=>c.Label=="Forecast")==true && Desktop.BoardValid(fresh);
    }
    static void Target(){
        using var form=new Forms.Form{Text="Stalled fixture",Location=new(100,100),ClientSize=new(600,340),StartPosition=Forms.FormStartPosition.Manual};
        form.Controls.Add(new Forms.Button{Text="Forecast",Bounds=new(40,40,160,50)});
        form.Shown+=(_,_)=>{File.WriteAllText("ready.tmp",form.Handle.ToString());File.Move("ready.tmp","ready");};
        using var events=new Forms.Timer{Interval=25};
        events.Tick+=(_,_)=>{
            if(!File.Exists("stall") || File.Exists("stalled"))return;
            File.WriteAllText("stalled","");
            for(var limit=Stopwatch.StartNew();!File.Exists("resume") && limit.ElapsedMilliseconds<30000;)Thread.Sleep(20);
            File.WriteAllText("resumed","");
        };
        events.Start();
        Forms.Application.Run(form);
    }
}
