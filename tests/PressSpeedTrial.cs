using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// How long a list of presses takes, from the finished words to each press and to the end. ONLY for a disposable GitHub
// computer. It follows the same way through the program as Popup: is this a list of presses, then the plan, then the loop.
// Speech, the model and GODVIEW's own window are not in it.
static class PressSpeedTrial{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(nint h,uint message,nint w,nint l);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,nuint extra);
    static void Log(string text){Console.WriteLine(text);File.AppendAllText("verification.txt",text+"\n");}
    static readonly bool shared=Environment.GetEnvironmentVariable("ORBIT_SPEED_BEFORE")!="1";

    [STAThread]
    static int Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        if(args.Contains("--fixture")){Fixture();return 0;}
        if(!args.Contains("--disposable") || Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"){Console.WriteLine("Only for a disposable GitHub computer.");return 2;}
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        bool ok=Task.Run(Trials).GetAwaiter().GetResult();
        Log(ok?"PASS press speed":"FAIL press speed");
        return ok?0:1;
    }
    static void Fixture(){
        var form=new Forms.Form{Text="Practice songs",Size=new(700,420),StartPosition=Forms.FormStartPosition.CenterScreen};
        string[] names=["Library","Photos","Recent"];
        Forms.Button Make(int i){
            var b=new Forms.Button{Text=names[i],Bounds=new(40+i*180,60,150,50)};
            b.Click+=(_,_)=>{
                if(i<2 && !form.Controls.OfType<Forms.Button>().Any(x=>x.Text==names[i+1]))form.Controls.Add(Make(i+1));
                else if(i==2){foreach(var x in form.Controls.OfType<Forms.Button>().Where(x=>x.Text!="Library").ToArray())form.Controls.Remove(x);}
            };
            return b;
        }
        form.Controls.Add(Make(0));Forms.Application.Run(form);
    }
    sealed class Free:IDisposable{public void Dispose(){}}
    static nint[] Windows(string title)=>AutomationElement.RootElement.FindAll(TreeScope.Children,Condition.TrueCondition).Cast<AutomationElement>()
        .Where(w=>{try{return w.Current.Name.Contains(title,StringComparison.OrdinalIgnoreCase);}catch(ElementNotAvailableException){return false;}}).Select(w=>(nint)w.Current.NativeWindowHandle).Where(h=>h!=0).ToArray();
    static nint Open(string file,string arguments,string title,out Process? started){
        var old=Windows(title);started=Process.Start(new ProcessStartInfo(file,arguments){UseShellExecute=true});
        for(int i=0;i<200;i++){Thread.Sleep(100);if(Windows(title).Except(old).FirstOrDefault() is var h && h!=0){Thread.Sleep(1500);return h;}}
        throw new Exception("no window called "+title);
    }
    static async Task<bool> Trials(){
        string page=Path.GetFullPath("page.html"),text=Path.GetFullPath("made-up.txt");File.WriteAllText(text,"");
        // Every button brings the next one, and the last takes them away again.
        File.WriteAllText(page,"<title>Practice page</title><body style='font:20px sans-serif'><button onclick=\"b.hidden=false\">Library</button> <button id=b hidden onclick=\"c.hidden=false\">Photos</button> <button id=c hidden onclick=\"b.hidden=c.hidden=true\">Recent</button>");
        string busy=Path.GetFullPath("busy.html");File.WriteAllText(busy,File.ReadAllText(page).Replace("Practice page","Restless page")+"<p id=t>0</p><script>let n=0;setInterval(()=>t.textContent='Second '+(++n),100)</script>");
        string Edge(string file)=>"--no-first-run --no-default-browser-check --force-renderer-accessibility --user-data-dir=\""+Path.GetFullPath("profile")+"\" --app=\"file:///"+file.Replace('\\','/')+"\"";
        bool good=true;
        foreach(var (what,file,arguments,title,request,wanted) in new[]{
            ("small window",Environment.ProcessPath!,"--fixture","Practice songs","click Library, then click Photos, then click Recent",3),
            ("web page","msedge.exe",Edge(page),"Practice page","click Library, then click Photos, then click Recent",3),
            ("web page that keeps changing","msedge.exe",Edge(busy),"Restless page","click Library, then click Photos, then click Recent",3),
            ("Notepad","notepad.exe","\""+text+"\"","made-up","click View, then click Zoom, then click Zoom In",3)}){
            var first=new List<long>();var all=new List<long>();var ends=new List<long>();int right=0;string trouble="";
            Process? started=null;nint h=0;
            try{
                h=Open(file,arguments,title,out started);
                const int runs=8;
                for(int run=0;run<=runs;run++){
                    for(int i=0;i<10 && GetForegroundWindow()!=h;i++){keybd_event(0x87,0,0,0);keybd_event(0x87,0,2,0);SetForegroundWindow(h);Thread.Sleep(150);}
                    SetCursorPos(1000,20);Thread.Sleep(700);
                    var (r,did,end,said)=await Once(request,h);
                    bool ok=r is {Finished:true} && did.Count==wanted;
                    if(!ok)trouble+=$" run {run}: {r?.Why} {did.Count} presses {said}.";
                    // The first run warms up and isn't counted.
                    if(run>0 && ok){right++;first.Add(did[0]);all.Add(did[^1]);ends.Add(end);}
                }
                Log($"{what}: {right} of {runs} right. First press after {Middle(first)} ms (slowest {first.Max()}), last press {Middle(all)} ms, finished {Middle(ends)} ms.{trouble}");
                good&=right==runs;
            }catch(Exception e){Log($"FAIL {what}: {e.GetType().Name} {e.Message}{trouble}");good=false;}
            finally{
                if(h!=0)PostMessage(h,0x10,0,0);Thread.Sleep(600);
                try{if(started is {HasExited:false})started.Kill(true);}catch(Exception e) when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
            }
        }
        return good;
    }
    static long Middle(List<long> all){var s=all.Order().ToArray();return s[s.Length/2];}
    static async Task<(FastResult?,List<long>,long,string)> Once(string request,nint h){
        var did=new List<long>();FastScreen? seen=null;
        using var limit=new CancellationTokenSource(30_000);
        var time=Stopwatch.StartNew();
        FastPlanner Planner(Desktop.FastDesk desk){
            bool first=true;
            return new(async t=>{if(shared && first && seen!=null){first=false;return seen;}first=false;return seen=await desk.Screen(t);},null,Desktop.LastingEffect,TimeProvider.System);
        }
        try{
            Desktop.FastDesk Desk()=>Desktop.FastDesk.For(h,Desktop.Measure(),new(t=>{t.ThrowIfCancellationRequested();return Task.CompletedTask;},()=>{},_=>Task.FromResult<IDisposable>(new Free()),null,Did:(_,_,_)=>did.Add(time.ElapsedMilliseconds)))!;
            // Popup.KnownPresses, then Popup.KnownPart.
            if(await Planner(Desk()).Next(request,[],limit.Token)==null)return (null,did,0,"no list of presses");
            var desk=Desk();
            if(await Planner(desk).Next(request,[],limit.Token)==null)return (null,did,0,"no list of presses");
            var r=await FastTask.Run(request,Planner(desk),new FastLoop(desk,null,Desktop.LastingEffect,TimeProvider.System),new(),limit.Token);
            return (r,did,time.ElapsedMilliseconds,desk.Trouble);
        }catch(Exception e){return (null,did,0,e.GetType().Name+" "+e.Message);}
    }
}
