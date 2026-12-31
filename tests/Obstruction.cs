using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using Forms=System.Windows.Forms;
using Wpf=System.Windows.Controls;

namespace DrewOrbit;
internal static partial class Obstruction {
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static void Check(bool ok,string what){
        if(!ok)throw new Exception(what);
        Log("PASS "+what);
    }
    static void Wait(string path){
        if(!SpinWait.SpinUntil(()=>File.Exists(path),8000))throw new Exception("Missing "+path);
    }
    [STAThread]
    static void Main(string[] args){
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--fixture")){Target();return;}
            if(args.Contains("--dialog")){Dialog();return;}
            if(args.Contains("--ghost")){Ghost();return;}
            if(args.Contains("--partial")){Partial();return;}
            if(args.Contains("--notice")){Notice();return;}
            if(args.Contains("--wpf-partial")){WpfPartial();return;}
            WithTarget("--fixture","ready",CheckCover);
            File.Delete("ready");File.Delete("cover");File.Delete("covered");File.Delete("uncover");File.Delete("uncovered");
            WithTarget("--fixture","ready",CheckInFront);
            WithTarget("--dialog","dialog",CheckDialog);
            WithTarget("--partial","partial",CheckPartial);
            WithTarget("--wpf-partial","wpf-partial",CheckWpfPartial);
            File.Delete("partial");
            WithTarget("--partial","partial",CheckUnpictured);
            File.Delete("partial");
            WithTarget("--partial","partial",CheckModal);
            Log("PASS obstruction");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    static void WithTarget(string args,string marker,Action<nint> test){
        using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,args){UseShellExecute=false})!;
        try{
            Wait(marker);
            var h=nint.Parse(File.ReadAllText(marker));
            if(h==0 || GetWindowThreadProcessId(h,out var pid)==0 || pid!=child.Id || child.HasExited)
                throw new Exception("No fixture window");
            test(h);
        }finally{
            if(!child.HasExited){child.CloseMainWindow();if(!child.WaitForExit(3000))child.Kill();}
        }
    }
    static void CheckCover(nint h){
        var board=Desktop.NumberControls(h);
        var choice=board.Items.Single(c=>c.Label=="Forecast");
        var root=AutomationElement.FromHandle(h);
        var button=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Forecast"));
        var p=Desktop.ActionPoint(button);
        Check(Desktop.Receives(button,p) && Desktop.GuideStillValid(board,choice),"exposed guide");
        string id=Desktop.DirectClick(h,"click Forecast",out var why);
        Check(id==choice.Id.ToString() && why=="","exposed control");
        File.WriteAllText("cover","");
        Wait("covered");
        Check(!button.Current.IsOffscreen && !Desktop.Receives(button,p),"covered control still indexed by UIA");
        Check(!Desktop.GuideStillValid(board,choice),"covered guide withheld");
        foreach(bool pointer in new[]{true,false}){
            try{
                Desktop.Execute(h,"click",id,0,0,default,pointer);
                throw new Exception("Covered action dispatched");
            }catch(InvalidOperationException ex)when(ex.Message.Contains("covered")){Log("PASS late cover, pointer="+pointer);}
        }
        // No provider or OCR. A covered label must stop in the deterministic route.
        var plan=Operator.Next(null!,"click Forecast",h,[],default).GetAwaiter().GetResult();
        Check(plan.Action=="stop" && plan.Value.Contains("is covered by ") && plan.Value.Length<140,"specific stop that names what is on top: "+plan.Value);
        string other=Desktop.DirectClick(h,"click Radar",out _);
        Check(other!="","unrelated exposed control remains usable");
        Desktop.Execute(h,"click",other,0,0,default,true);
        Wait("radar");
        Check(File.ReadAllText("radar")=="1" && !File.Exists("wrong"),"one verified independent action");
        File.WriteAllText("uncover","");
        Wait("uncovered");
        Desktop.Inspect(h);
        Check(Desktop.DirectClick(h,"click Forecast",out _)!="" && !File.Exists("wrong"),"fresh request after removal, no replay");
    }
    static void CheckDialog(nint h){
        var summary=Desktop.Inspect(h);
        Check(summary.Contains("A dialog is visible"),"dialog evidence in planner summary");
        Check(Desktop.DirectClick(h,"click Forecast",out var why)=="" && why.Contains("dialog"),"missing label in a dialog");
        Check(Desktop.DirectClick(h,"click Details",out _)!="","visible dialog control");
    }
    static void Dialog(){
        var details=new Wpf.Button{Content="Details",Width=130,Height=45};
        var group=new Wpf.GroupBox{Header="Notice",Content=details,Margin=new System.Windows.Thickness(20)};
        AutomationProperties.SetIsDialog(group,true);
        var window=new System.Windows.Window{Title="Notice fixture",Width=500,Height=300,Left=80,Top=80,Content=group};
        window.ContentRendered+=(_,_)=>Ready("dialog",new System.Windows.Interop.WindowInteropHelper(window).Handle);
        new System.Windows.Application().Run(window);
    }
    static void Ready(string name,nint h){
        File.WriteAllText(name+".tmp",h.ToString());
        File.Move(name+".tmp",name);
    }

    static void Target(){
        using var form=new Forms.Form{Text="Weather fixture",Location=new(100,100),ClientSize=new(600,340),
            StartPosition=Forms.FormStartPosition.Manual};
        var button=new Forms.Button{Text="Forecast",Bounds=new(40,40,160,50)};
        var other=new Forms.Button{Text="Radar",Bounds=new(400,40,160,50)};
        var blocker=new Forms.Button{Text="Allow",Bounds=new(25,25,200,85),Visible=false};
        other.Click+=(_,_)=>File.AppendAllText("radar","1");
        button.Click+=(_,_)=>File.WriteAllText("wrong","1");
        blocker.Click+=(_,_)=>File.WriteAllText("wrong","1");
        form.Controls.AddRange([button,other,blocker]);
        blocker.BringToFront();
        form.Shown+=(_,_)=>Ready("ready",form.Handle);
        using var events=new Forms.Timer{Interval=25};
        events.Tick+=(_,_)=>{
            if(File.Exists("uncover")){
                if(blocker.Visible){blocker.Visible=false;button.Update();File.WriteAllText("uncovered","");}
            }else if(File.Exists("cover")&&!blocker.Visible){
                blocker.Visible=true;blocker.Update();File.WriteAllText("covered","");
            }
        };
        events.Start();
        Forms.Application.Run(form);
    }
}
