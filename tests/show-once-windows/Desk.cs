using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
namespace DrewOrbit;

// Copied into a test build by Trial.ps1, behind what Person.cs can do. A small made-up program that can put a box
// in front of its own window. It runs in the person's process, so to the real app it is another program.
static class TrialDesk{
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what,int value,IntPtr more,uint how);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,uint how);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
    static Form? window,box;static volatile int listed,agreed;
    static string On(Action<Form> act){var w=window??throw new Exception("no practice window");w.Invoke(()=>act(w));return "";}
    static Button Make(string name,int left,Action press){var b=new Button{Text=name,Left=left,Top=40,Width=150,Height=44};b.Click+=(_,_)=>press();return b;}
    internal static string Act(string[] a){
        switch(a[0]){
            case "desk":{
                listed=agreed=0;
                using var up=new ManualResetEventSlim();
                var thread=new Thread(()=>{
                    window=new Form{Text="Practice desk",StartPosition=FormStartPosition.Manual,Location=new Point(80,80),ClientSize=new Size(420,140),TopMost=false};
                    window.Controls.Add(Make("Make list",20,()=>listed++));window.Controls.Add(Make("Sort list",200,()=>agreed++));window.Shown+=(_,_)=>up.Set();
                    Application.Run(window);window=box=null;
                }){IsBackground=true};
                thread.SetApartmentState(ApartmentState.STA);thread.Start();
                return up.Wait(10000)?"":throw new Exception("the practice window did not open");}
            // A box with a button of the same name as one behind it.
            case "ask":On(w=>w.BeginInvoke(()=>{
                using var b=new Form{Text=a[1],StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(320,130),FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false};
                b.Controls.Add(Make("Sort list",80,()=>b.Close()));box=b;b.ShowDialog(w);box=null;}));
                for(int i=0;i<40 && box?.Visible!=true;i++)Thread.Sleep(50);return "";
            case "asked":return box?.Visible==true?"open":"closed";
            case "answer":{var b=box;if(b!=null)On(_=>b.Close());return "";}
            case "counts":return listed+" "+agreed;
            case "shut":return window==null?"":On(w=>w.Close());
            // Bigger or smaller letters, as in Settings. The number is how many steps from what Windows advises.
            case "scale":{SystemParametersInfo(0x9F,int.Parse(a[1]),0,1);Thread.Sleep(2500);return Scale();}
            case "scaled":return Scale();
        }
        throw new Exception("unknown "+a[0]);
    }
    static string Scale()=>GetDpiForMonitor(MonitorFromWindow(0,1),0,out uint x,out _)==0?(x*100/96)+"%":"?";
}
