using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace DrewOrbit;
// Windows in front of a control: Godview's own bar, an invisible overlay, and another program.
internal static partial class Obstruction {
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int mode);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int WindowStyle(nint h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetWindowStyle(nint h,int index,int value);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint h,uint key,byte alpha,uint flags);
    static void CheckInFront(nint h){
        var button=AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Forecast"));
        var p=Desktop.ActionPoint(button);
        System.Windows.Window? bar=null;nint own=0;
        using var shown=new ManualResetEventSlim();
        var ui=new Thread(()=>{
            // Same kind of window as Godview's bar: always on top, transparent, and never active.
            bar=new System.Windows.Window{WindowStyle=System.Windows.WindowStyle.None,AllowsTransparency=true,Topmost=true,ShowActivated=false,
                ShowInTaskbar=false,Width=424,Height=300,Left=0,Top=0,Background=System.Windows.Media.Brushes.Black};
            bar.Show();
            own=new WindowInteropHelper(bar).Handle;
            ShowWindow(own,4); // The first window of a hidden fixture starts hidden.
            shown.Set();
            Dispatcher.Run();
        });
        ui.SetApartmentState(ApartmentState.STA);ui.IsBackground=true;ui.Start();
        Check(shown.Wait(8000),"own bar shown");
        try{
            Thread.Sleep(200);
            var board=Desktop.NumberControls(h);
            var choice=Array.Find(board.Items,c=>c.Label=="Forecast")!;
            // Before the bar is known, this is the reported fault.
            Check(Desktop.DirectClick(h,"click Forecast",out var why)=="" && !Desktop.GuideStillValid(board,choice) &&
                why.Contains("covered by one of my own windows"),"own bar over the control reproduces the refusal: "+why);
            bar!.Dispatcher.Invoke(()=>OwnBar.Set(bar));
            Check(Desktop.GuideStillValid(board,choice),"marking a control works under the bar");
            Check(!IsWindowVisible(own),"bar stepped aside");
            Check(SpinWait.SpinUntil(()=>IsWindowVisible(own),4000),"bar came back by itself");
            Desktop.Inspect(h);
            string id=Desktop.DirectClick(h,"click Radar",out why);
            Check(id!="","control beside the bar: "+why);
            id=Desktop.DirectClick(h,"click Forecast",out why);
            Check(id!="","control under the bar: "+why);
            SpinWait.SpinUntil(()=>IsWindowVisible(own),4000);
            Desktop.Execute(h,"click",id,0,0,default,true);
            Check(SpinWait.SpinUntil(()=>File.Exists("wrong"),3000),"one click reaches the app under the bar");
            File.Delete("wrong");
            // The clear edge of the bar: a click there reaches the app, but UI Automation answers with the bar.
            bar.Dispatcher.Invoke(()=>bar.Background=System.Windows.Media.Brushes.Transparent);
            Check(SpinWait.SpinUntil(()=>IsWindowVisible(own),4000),"bar is back with a clear edge");
            Thread.Sleep(300);
            File.AppendAllText("verification.txt","INFO under the clear edge UI Automation answers "+(AutomationElement.FromPoint(new(p.X,p.Y)) is {} edge && edge.Current.ProcessId==Environment.ProcessId?"with the bar":"with the app")+Environment.NewLine);
            Check(Desktop.TopAt(p)==h && IsWindowVisible(own),"only looking at a point under the clear edge leaves the bar alone");
            Desktop.Inspect(h);
            id=Desktop.DirectClick(h,"click Forecast",out why);
            Check(id!="","control under the bar's clear edge: "+why);
            SpinWait.SpinUntil(()=>IsWindowVisible(own),4000);
            Desktop.Execute(h,"click",id,0,0,default,true);
            Check(SpinWait.SpinUntil(()=>File.Exists("wrong"),3000),"one click reaches the app under the clear edge");
            File.Delete("wrong");
            // Hidden to the tray while aside: it must stay hidden.
            SpinWait.SpinUntil(()=>IsWindowVisible(own),4000);
            Desktop.TopAt(p);
            bar.Dispatcher.Invoke(()=>bar.Hide());
            Thread.Sleep(2200);
            Check(!IsWindowVisible(own),"bar hidden by the person stays hidden");
        }finally{bar!.Dispatcher.Invoke(()=>bar.Close());bar.Dispatcher.InvokeShutdown();}
        File.WriteAllText("partial",h.ToString());
        WithTarget("--ghost","ghost",_=>{
            Desktop.Inspect(h);
            Check(Desktop.DirectClick(h,"click Forecast",out var why)!="","an invisible click-through overlay is not a cover: "+why);
            Check(Operator.Uncovered(h,new(120,120,300,200)),"an invisible overlay does not stop a picture");
        });
        WithTarget("--notice","notice",_=>{
            Command("notice-grow");
            Desktop.Inspect(h);
            Check(Desktop.DirectClick(h,"click Forecast",out var why)=="" && why.Contains("covered by") && !why.Contains("page") && !why.Contains("Notice"),
                "a real cover is named by program, not by title: "+why);
        });
        foreach(var name in new[]{"partial","notice","do-notice-grow","did-notice-grow"})File.Delete(name);
    }
    // Like a game or recording overlay: covers everything, shows nothing and lets clicks through.
    static void Ghost(){
        using var form=new Forms.Form{Text="Overlay",FormBorderStyle=Forms.FormBorderStyle.None,ShowInTaskbar=false,TopMost=true,
            StartPosition=Forms.FormStartPosition.Manual,Bounds=new(0,0,900,700)};
        form.Shown+=(_,_)=>{
            SetWindowStyle(form.Handle,-20,WindowStyle(form.Handle,-20)|0x80000|0x20|0x08000000);
            SetLayeredWindowAttributes(form.Handle,0,0,2);
            Ready("ghost",form.Handle);
        };
        Forms.Application.Run(form);
    }
}
