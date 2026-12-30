using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
namespace DrewOrbit;

// Copied into a test build by Trial.ps1, behind what the person of tests/show-once-windows can do.
// It runs in the person's own process, so its window is another program's window to the real app.
static class TrialPractice{
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int how);
    static Form? window;static ProgressBar? bar;static Label? label;
    static string On(Action<Form> act){var w=window??throw new Exception("no practice window");w.Invoke(()=>act(w));return "";}
    internal static string Act(string[] a){
        switch(a[0]){
            // A small window with one progress bar and a few words under it.
            case "render":{
                using var up=new ManualResetEventSlim();
                var thread=new Thread(()=>{
                    bar=new(){Left=20,Top=30,Width=340,Height=28,Maximum=100,Style=ProgressBarStyle.Continuous,AccessibleName="Progress"};
                    label=new(){Left=20,Top=75,Width=340,Text="Working"};
                    window=new Form{Text="Practice render",StartPosition=FormStartPosition.Manual,Location=new Point(60,60),ClientSize=new Size(380,120)};
                    window.Controls.Add(bar);window.Controls.Add(label);window.Shown+=(_,_)=>up.Set();
                    Application.Run(window);window=null;
                }){IsBackground=true};
                thread.SetApartmentState(ApartmentState.STA);thread.Start();
                return up.Wait(10000)?"":throw new Exception("the practice window did not open");}
            case "bar":return On(_=>bar!.Value=int.Parse(a[1]));
            case "nobar":return On(w=>w.Controls.Remove(bar));
            case "words":return On(_=>label!.Text=a[1]);
            case "big":return On(w=>w.WindowState=FormWindowState.Maximized);
            case "shut":return window==null?"":On(w=>w.Close());
            case "minimize":return On(w=>ShowWindow(w.Handle,6));
            // Made-up files. Only names that begin with "practice" are ever written, renamed or deleted.
            case "file":Mine(a[1]);File.WriteAllBytes(a[1],new byte[int.Parse(a[2])]);return "";
            case "rename":Mine(a[1]);Mine(a[2]);File.Move(a[1],a[2]);return "";
            case "delete":Mine(a[1]);File.Delete(a[1]);return "";
        }
        throw new Exception("unknown "+a[0]);
    }
    static void Mine(string path){if(!Path.GetFileName(path).StartsWith("practice",StringComparison.Ordinal))throw new Exception("not a practice file");}
}
