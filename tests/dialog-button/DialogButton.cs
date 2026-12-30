using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;
// Buttons that open a dialog. Only fixture windows on a private desktop. No input is sent.
internal static class DialogButton {
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    delegate bool Each(IntPtr h,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,Each callback,IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint message,nint w,nint l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int MessageBox(IntPtr owner,string text,string title,uint kind);
    static readonly bool Judge=!File.Exists("../report-only");
    static int wrong;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static void Expect(bool ok,string what){Log((ok?"PASS ":"FAIL ")+what);if(!ok)wrong++;}
    static bool Until(Func<bool> done,int ms)=>SpinWait.SpinUntil(done,ms);
    static int Presses(string label){try{return File.ReadAllText("pressed-"+label).Length;}catch(FileNotFoundException){return 0;}catch(IOException){return -1;}}
    static List<IntPtr> Others(nint h){
        var found=new List<IntPtr>();
        EnumThreadWindows(GetWindowThreadProcessId(h,out _),(w,_)=>{if(w!=h && IsWindowVisible(w))found.Add(w);return true;},0);
        return found;
    }
    static string Said(nint h){
        try{typeof(Desktop).GetMethod("Check",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,[(IntPtr)h,false]);return "";}
        catch(TargetInvocationException e)when(e.InnerException is InvalidOperationException reason){return reason.Message;}
    }
    static (string Said,long Took,bool Ended) Press(nint h,string label){
        Desktop.Inspect(h);
        string id=Desktop.DirectClick(h,"click "+label,out var why);
        if(id=="")throw new Exception(label+" was not found: "+why);
        var time=Stopwatch.StartNew();
        var press=Task.Run(()=>{
            try{Desktop.Execute(h,"click",id,0,0,default,true);return "";}
            catch(InvalidOperationException e){return e.Message;}
        });
        bool ended=press.Wait(6000);
        return (ended?press.Result:"",time.ElapsedMilliseconds,ended);
    }
    static void Clear(nint h){
        if(!Until(()=>{foreach(var w in Others(h))PostMessage(w,0x0010,0,0);Thread.Sleep(50);return IsWindowEnabled(h) && Others(h).Count==0;},8000))
            throw new Exception("A dialog stayed open");
    }
    static void Opens(nint h,string label,string? title){
        var (said,took,ended)=Press(h,label);
        Log($"INFO {label}: {(ended?said==""?"accepted":said:"still waiting")} after {took} ms");
        Expect(ended && said=="",label+" counts as pressed");
        Expect(took<1000,label+" returns while its dialog is open");
        Expect(Until(()=>Presses(label)==1,2000),label+" was pressed once");
        if(title!=null){string waiting=Said(h);Log("INFO window behind it: "+waiting);Expect(waiting.Contains(title),label+" dialog is named");}
        Clear(h);
        Expect(Presses(label)==1,label+" was not pressed again");
    }
    [STAThread]
    static void Main(string[] args){
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--fixture")){Target();return;}
            using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--fixture"){UseShellExecute=false})!;
            try{
                if(!Until(()=>File.Exists("ready"),8000))throw new Exception("No fixture");
                nint h=nint.Parse(File.ReadAllText("ready"));
                var (plain,_,_)=Press(h,"Forecast");
                Expect(plain=="" && Until(()=>Presses("Forecast")==1,2000),"ordinary button");
                Opens(h,"Options","Fixture options");
                Opens(h,"Details","Fixture details");
                Opens(h,"Loose",null); // No owner, so the window behind it stays enabled.
                // Nothing opens and nothing answers. That must stay unknown.
                var (busy,took,_)=Press(h,"Busy");
                Log($"INFO Busy: {(busy==""?"accepted":busy)} after {took} ms");
                Expect(busy.Contains("did not acknowledge") && Until(()=>Presses("Busy")==1,2000),"a silent button is still reported as unknown");
                if(!Until(()=>File.Exists("rested"),8000))throw new Exception("Busy did not end");
                var (after,_,_)=Press(h,"Forecast");
                Expect(after=="" && Until(()=>Presses("Forecast")==2,2000),"ordinary button afterwards");
            }finally{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}
            if(wrong>0 && Judge)throw new Exception(wrong+" checks failed");
            Log("PASS dialog button");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    static void Target(){
        using var form=new Forms.Form{Text="Dialog button fixture",Location=new(100,100),ClientSize=new(620,300),StartPosition=Forms.FormStartPosition.Manual};
        int at=0;
        void Add(string label,Action act){
            var button=new Forms.Button{Text=label,Bounds=new(20+at%3*190,30+at/3*90,170,60)};at++;
            button.Click+=(_,_)=>{File.AppendAllText("pressed-"+label,"x");act();};
            form.Controls.Add(button);
        }
        Add("Forecast",()=>{});
        Add("Options",()=>{using var dialog=new Forms.Form{Text="Fixture options",ClientSize=new(240,120)};dialog.ShowDialog(form);});
        Add("Details",()=>MessageBox(form.Handle,"Fixture text","Fixture details",0));
        Add("Loose",()=>MessageBox(0,"Fixture text","Fixture loose",0));
        Add("Busy",()=>{Thread.Sleep(2500);File.WriteAllText("rested","");});
        form.Shown+=(_,_)=>{File.WriteAllText("ready.tmp",form.Handle.ToString());File.Move("ready.tmp","ready");};
        Forms.Application.Run(form);
    }
}
