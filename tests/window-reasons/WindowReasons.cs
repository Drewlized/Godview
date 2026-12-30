using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Forms=System.Windows.Forms;

namespace DrewOrbit;
// Only fixture windows on a private desktop. No input is sent.
internal static class WindowReasons {
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    [DllImport("user32.dll")] static extern bool EnableWindow(IntPtr h,bool on);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);
    static readonly bool Judge=!File.Exists("../report-only");
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static bool Until(Func<bool> done,int ms)=>SpinWait.SpinUntil(done,ms);
    static string Said(nint h){
        try{typeof(Desktop).GetMethod("Check",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,[(IntPtr)h,false]);return "";}
        catch(TargetInvocationException e)when(e.InnerException is InvalidOperationException reason){return reason.Message;}
    }
    static void Expect(string state,nint h,string words){
        string said=Said(h);
        Log("INFO "+state+": "+(said==""?"allowed":said));
        // A refusal must stay a refusal whatever it says.
        if((said=="")!=(words==""))throw new Exception(state+" changed between allowed and refused");
        if(Judge && !said.Contains(words))throw new Exception(state+" gave the wrong reason");
        Log("PASS "+state);
    }
    static void Set(string state){
        File.Delete("done");File.WriteAllText("state.tmp",state);File.Move("state.tmp","state",true);
        if(!Until(()=>File.Exists("done"),8000))throw new Exception("Fixture did not become "+state);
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
                Expect("open window",h,"");
                Expect("no window",0,"No app window is selected");
                Set("hidden");Expect("hidden window",h,"is hidden");
                Set("shown");Expect("shown again",h,"");
                Set("minimized");Expect("minimized window stays usable for restore",h,"");
                Set("shown");
                Set("disabled");Expect("disabled window",h,"dialog may be waiting");
                Set("enabled");
                Set("cloaked");
                if(DwmGetWindowAttribute(h,14,out int cloaked,4)!=0 || cloaked==0)throw new Exception("Cloaking had no effect");
                Expect("cloaked window",h,"another desktop");
                Set("uncloaked");Expect("uncloaked again",h,"");
                using(var form=new Forms.Form{Text="Own",ShowInTaskbar=false}){form.Show();Expect("own window",form.Handle,"my own window");}
                Set("frozen");
                if(!Until(()=>IsHungAppWindow(h),12000))throw new Exception("Windows did not report the fixture as frozen");
                Expect("frozen window",h,"isn’t responding");
                File.WriteAllText("thaw","");
                if(!Until(()=>!IsHungAppWindow(h),8000))throw new Exception("Fixture did not recover");
                Set("closed");
                if(!Until(()=>child.HasExited,8000))throw new Exception("Fixture did not close");
                Expect("closed window",h,"has closed");
            }finally{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}
            if(Judge)Services();
            Log("PASS window reasons");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    // Real processes above this one, read only. Opening an administrator window would need a Windows prompt.
    static void Services(){
        var why=typeof(Desktop).GetMethod("Protection",BindingFlags.NonPublic|BindingFlags.Static)!;
        var standard=typeof(Desktop).GetMethod("StandardUser",BindingFlags.NonPublic|BindingFlags.Static)!;
        int agreed=0,elevated=0,closed=0;
        foreach(var p in Process.GetProcesses())using(p){
            object? reason=why.Invoke(null,[(uint)p.Id]);
            if(((bool)standard.Invoke(null,[(uint)p.Id])!)!=(reason==null)){
                try{if(p.HasExited)continue;}catch(System.ComponentModel.Win32Exception){}
                throw new Exception("Reason and check disagree for a process");
            }
            agreed++;if(reason?.ToString()=="Administrator")elevated++;if(reason?.ToString()=="Uninspected")closed++;
        }
        Log($"INFO {agreed} processes: {elevated} elevated, {closed} not inspectable");
        if(closed==0)throw new Exception("No protected process was seen");
        Log("PASS reason agrees with the elevation check for every process");
    }
    static void Target(){
        using var form=new Forms.Form{Text="Reason fixture",Location=new(100,100),ClientSize=new(400,200),StartPosition=Forms.FormStartPosition.Manual};
        form.Shown+=(_,_)=>{File.WriteAllText("ready.tmp",form.Handle.ToString());File.Move("ready.tmp","ready");};
        void Cloak(int on)=>DwmSetWindowAttribute(form.Handle,13,ref on,4);
        using var events=new Forms.Timer{Interval=25};
        events.Tick+=(_,_)=>{
            if(!File.Exists("state"))return;
            string state=File.ReadAllText("state");File.Delete("state");
            switch(state){
                case "hidden":form.Hide();break;
                case "shown":form.Show();form.WindowState=Forms.FormWindowState.Normal;break;
                case "minimized":form.WindowState=Forms.FormWindowState.Minimized;break;
                case "disabled":EnableWindow(form.Handle,false);break;
                case "enabled":EnableWindow(form.Handle,true);break;
                case "cloaked":Cloak(1);break;
                case "uncloaked":Cloak(0);break;
            }
            File.WriteAllText("done","");
            if(state=="frozen")for(var limit=Stopwatch.StartNew();!File.Exists("thaw") && limit.ElapsedMilliseconds<30000;)Thread.Sleep(20);
            if(state=="closed")form.Close();
        };
        events.Start();
        Forms.Application.Run(form);
    }
}
