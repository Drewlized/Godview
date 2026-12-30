using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Wpf=System.Windows.Controls;

namespace DrewOrbit;

// A disposable native tab window, inspected and planned by the production path.
// There is no planner: anything the local tab step does not decide is reported as "model".
internal static class TabStepFixture {
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder name,int size,out int needed);
    const string Goal="Switch to the Journal tab and then click Archive";
    static readonly List<string> failures=new();
    static nint window;
    static Process fixture=null!;
    static void Log(string text)=>File.AppendAllText("verification.txt",text+"\n");
    static void Check(bool ok,string what){
        Log((ok?"PASS ":"FAIL ")+what);
        if(!ok)failures.Add(what);
    }
    [STAThread]
    static void Main(string[] args){
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Contains("--fixture")){Target();return;}
            using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--fixture"){
                UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true})!;
            try{
                window=nint.Parse(child.StandardOutput.ReadLine()!);
                fixture=child;
                Run();
            }finally{
                child.StandardInput.Close();
                if(!child.WaitForExit(3000))child.Kill();
            }
            if(failures.Count>0)throw new Exception(failures.Count+" failed");
            Log("PASS tab step");
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }
    // Rebuild the strip in this order with one selected index.
    static void Tabs(int selected,params string[] titles){
        fixture.StandardInput.WriteLine(selected+"|"+string.Join("|",titles));
        if(fixture.StandardOutput.ReadLine()!="ok")throw new Exception("Fixture did not update");
    }
    static Proposal Next(int step){
        var steps=new List<string>();
        if(step==1)steps.Add("Click TabItem “Journal” in fixture");
        try{return Operator.Next(null!,Goal,window,steps,default).GetAwaiter().GetResult();}
        catch(NullReferenceException){return new("model","",0,0);}
    }
    static void Expect(string what,int step,string action,string contains){
        var p=Next(step);
        string got=p.Action=="click"?Desktop.Describe(window,"click",p.Value,0,0):p.Action+": "+p.Value;
        Log("     "+got);
        Check(p.Action==action && got.Contains(contains,StringComparison.Ordinal),what);
    }
    static void Rows(){
        foreach(var row in Desktop.Inspect(window).Split('\n').Where(r=>r.Contains(" TabItem ") || r.Contains(" Button Archive")))
            Log("     | "+row.TrimEnd());
    }
    static void Run(){
        Tabs(0,"Notes","Journal","Ledger");
        Rows();
        Expect("unselected tab is chosen before the same-label control",0,"click","Click TabItem “Journal”");
        Expect("control is withheld while the tab is not active",1,"stop","hasn't become active");
        var stale=Next(0);

        Tabs(1,"Notes","Journal","Ledger");
        Rows();
        Expect("selected tab leads to its control",1,"click","Click Button “Archive”");
        Expect("an already selected tab is not clicked again",0,"click","Click Button “Archive”");

        // Same window, title and bounds: only the inspected view distinguishes these IDs.
        Tabs(1,"Ledger","Notes","Journal");
        Expect("a reordered tab is found by name",0,"click","Click TabItem “Journal”");
        CheckStale(stale);

        Tabs(2,"Ledger","Notes","Journal");
        Expect("a reordered selected tab leads to its control",1,"click","Click Button “Archive”");

        Tabs(0,"Notes","Journal","Journal");
        Expect("duplicate titles ask before switching",0,"stop","Which matching tab");
        Tabs(1,"Notes","Journal","Journal");
        Expect("duplicate titles ask even when one is selected",1,"stop","Which matching tab");

        Tabs(1,"Notes","Journal (renamed)","Ledger");
        Expect("a renamed tab is not accepted",1,"stop","lost sight");

        // Title text is data. It must not be read as state or removed as a suffix.
        Tabs(0,"Notes","Journal [selected]","Ledger");
        Rows();
        Expect("a literal state marker is part of the title",1,"stop","lost sight");
        Tabs(0,"Notes","Journal [row 1/5]","Ledger");
        Expect("a literal row suffix is part of the title",1,"stop","lost sight");
        Tabs(0,"Notes","Journal","Journal [selected]");
        Expect("a lookalike is neither the tab nor its state",1,"stop","hasn't become active");
        Tabs(1,"Notes","Journal [selected]","Journal");
        Expect("a selected lookalike does not verify the tab",1,"stop","hasn't become active");
        Tabs(2,"Notes","Journal [selected]","Journal");
        Expect("the exact title wins over a lookalike",1,"click","Click Button “Archive”");

        Tabs(1,"Notes","Journal - Memory usage - 45 MB","Ledger");
        Expect("browser status after the title is ignored",1,"click","Click Button “Archive”");
        Slow();
    }
    // The strip answers at once and changes later, as an app does while a page loads.
    static void Slow(){
        Tabs(0,"Notes","Journal","Ledger");
        Later("select:1",700);
        Expect("a slowly activated tab leads to its control",1,"click","Click Button “Archive”");

        Tabs(0,"Notes","Journal","Ledger");
        Later("rename:1:Other",300);
        Expect("a tab replaced while waiting is not accepted",1,"stop","lost sight");

        Tabs(0,"Notes","Journal","Ledger");
        var clock=Stopwatch.StartNew();
        Expect("a tab that never activates still stops",1,"stop","hasn't become active");
        Check(clock.ElapsedMilliseconds<4000,"the wait is bounded, ms="+clock.ElapsedMilliseconds);

        using var stop=new System.Threading.CancellationTokenSource(250);
        clock.Restart();
        bool cancelled=false;
        try{Operator.Next(null!,Goal,window,["Click TabItem “Journal” in fixture"],stop.Token).GetAwaiter().GetResult();}
        catch(OperationCanceledException){cancelled=true;}
        Check(cancelled && clock.ElapsedMilliseconds<1000,"stop ends the wait, ms="+clock.ElapsedMilliseconds);
    }
    static void Later(string change,int ms){
        fixture.StandardInput.WriteLine("later|"+ms+"|"+change);
        if(fixture.StandardOutput.ReadLine()!="ok")throw new Exception("Fixture did not schedule");
    }
    static void CheckStale(Proposal stale){
        Log("     ID "+stale.Value+" now names "+Desktop.Describe(window,"click",stale.Value,0,0));
        bool refused=false;
        try{Desktop.Execute(window,"click",stale.Value,0,0,expectedView:stale.View);}
        catch(InvalidOperationException ex)when(ex.Message.Contains("controls changed")){refused=true;}
        Check(stale.View!=null && refused,"an ID from the earlier view is refused");
    }
    static void Target(){
        var strip=new Wpf.TabControl();
        var form=new System.Windows.Window{Title="Godview tab fixture",Width=700,Height=500,Content=strip,
            WindowStartupLocation=System.Windows.WindowStartupLocation.CenterScreen};
        void Build(string line){
            var parts=line.Split('|');
            strip.Items.Clear();
            foreach(var title in parts.Skip(1)){
                var page=new Wpf.StackPanel();
                page.Children.Add(new Wpf.Button{Content="Archive",Width=140,Height=40});
                page.Children.Add(new Wpf.Button{Content="Export",Width=140,Height=40});
                strip.Items.Add(new Wpf.TabItem{Header=title,Content=page});
            }
            strip.SelectedIndex=int.Parse(parts[0]);
            form.UpdateLayout();
        }
        form.ContentRendered+=(_,_)=>{
            Console.WriteLine(new System.Windows.Interop.WindowInteropHelper(form).Handle);
            new System.Threading.Thread(()=>{
                while(Console.ReadLine() is {} line){
                    if(line.StartsWith("later|",StringComparison.Ordinal)){
                        var later=line.Split('|');
                        var change=later[2].Split(':');
                        _=System.Threading.Tasks.Task.Delay(int.Parse(later[1])).ContinueWith(_=>form.Dispatcher.Invoke(()=>{
                            int index=int.Parse(change[1]);
                            if(change[0]=="select")strip.SelectedIndex=index;
                            else ((Wpf.TabItem)strip.Items[index]).Header=change[2];
                        }));
                        Console.WriteLine("ok");
                        continue;
                    }
                    form.Dispatcher.Invoke(()=>Build(line));
                    // Let layout and automation peers settle before the parent reads them.
                    form.Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                    Console.WriteLine("ok");
                }
                form.Dispatcher.Invoke(form.Close);
            }){IsBackground=true}.Start();
        };
        new System.Windows.Application().Run(form);
    }
}
