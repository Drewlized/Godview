using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Copied into a test build by ArenaTrial.ps1. Live mode's real eyes, ears, mouse and keys play published Skydive-Arena tasks in a real
// browser window. Its plans were made earlier by the app's 8B model, because no model runs here. The app's window, its request box and
// its question before the start aren't part of this.
static class ArenaTrial
{
    static readonly Dictionary<string,string> Plans=new(){
        ["cups"]="""{"do":"follow","start":"Start","thing":"pearl","among":"cups","cue":"pick"}""",
        ["that"]="""{"do":"recall","start":"Start"}""",
        ["stop"]="""{"do":"repeat","start":"Start","press":"Print next","me":"Nova","order":"stop","then":"Stop"}""",
        ["duet"]="""{"do":"beat","start":"Start"}""",
        ["courier"]="""{"do":"match","start":"Start"}""",
    };
    static readonly object gate=new();
    static void Log(string text){lock(gate)File.AppendAllText("verification.txt",text.ReplaceLineEndings(" ")+Environment.NewLine);}

    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint value,nint data,uint how);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string? device,int number,ref Mode mode);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref Mode mode,uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutGetNumDevs();
    delegate bool Each(nint h,nint extra);
    [StructLayout(LayoutKind.Sequential)] struct Box{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Mode{
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
        public short Spec,Driver,Size,Extra;public int Fields,X,Y,Turn,Fixed;public short Color,Duplex,Resolution,Type,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Form;
        public short Pixels;public int Bits,Width,Height,Flags,Frequency,A,B,C,D,E,F,G,H;}

    /// <summary>The app's own eyes with a stopwatch.</summary>
    sealed class Timed(Desktop.LiveWindowEyes real):ILiveEyes{
        internal readonly ConcurrentQueue<double> Looks=new(),Lists=new(),Spots=new();internal int NoLook,NoList,NoSpot,Longest;
        static T Clock<T>(ConcurrentQueue<double> into,Func<T> work){long t=Stopwatch.GetTimestamp();try{return work();}finally{into.Enqueue(Stopwatch.GetElapsedTime(t).TotalMilliseconds);}}
        public bool Look(LiveFrame f){bool ok=Clock(Looks,()=>real.Look(f));if(!ok)NoLook++;return ok;}
        public IReadOnlyList<LiveControl>? Controls(){var l=Clock(Lists,real.Controls);if(l==null)NoList++;else Longest=Math.Max(Longest,l.Count);return l;}
        public bool Reaches(Point at)=>real.Reaches(at);
        public bool Outside(Point at)=>real.Outside(at);
        public bool? Writing()=>real.Writing();
        public IReadOnlyList<LiveControl>? Under(Point at){
            var l=Clock(Spots,()=>real.Under(at));if(l==null)NoSpot++;
            if(Spots.Count<=3)Log($"NOTE under the mouse: {(l==null?"no answer":string.Join(" in ",l.Select(c=>$"{c.Kind} “{c.Name}”")))}");
            return l;
        }
    }
    static string Times(IEnumerable<double> all){var s=all.Order().ToArray();return s.Length==0?"none":$"{s.Length}, middle {s[s.Length/2]:0.0} ms, 95% within {s[s.Length*95/100]:0.0} ms, longest {s[^1]:0.0} ms";}

    [STAThread] static int Main(string[] args){
        // NODE PLAY ARENA SPEECH TASKS SETS
        AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
        int scored=0,wanted=0;
        try{
            SystemParametersInfo(0x2001,0,0,0); // Lets this test bring windows forward.
            var screen=Bigger();
            Log($"SETUP {Environment.OSVersion.VersionString} · display {screen.Width} x {screen.Height} · processors {Environment.ProcessorCount} · sound outputs {waveOutGetNumDevs()}");
            foreach(string set in args[5].Split(','))foreach(string task in args[4].Split(',')){
                wanted++;
                try{if(Task.Run(()=>Play(args[0],args[1],args[2],args[3],task,set,screen)).GetAwaiter().GetResult())scored++;}
                catch(Exception e){Log($"FAIL {task} · {e}");}
                if(GetAsyncKeyState(1)<0){Log($"FAIL {task} left the mouse button down");scored=-99;}
            }
        }catch(Exception e){Log("FAIL "+e);}
        // This says that the runs happened and count, not that the scores are good.
        Log($"{(scored==wanted && wanted>0?"DONE":"INCOMPLETE")} arena trial · {scored} of {wanted} runs have a valid score");
        return 0;
    }
    static Size Bigger(){
        var now=Forms.Screen.PrimaryScreen!.Bounds.Size;if(now.Width>=1400 && now.Height>=900)return now;
        var modes=new List<Mode>();
        for(int i=0;;i++){var m=new Mode{Size=(short)Marshal.SizeOf<Mode>()};if(!EnumDisplaySettingsW(null,i,ref m))break;modes.Add(m);}
        foreach(var each in modes.Where(m=>m.Width>=1400 && m.Height>=900 && m.Bits==32).OrderBy(m=>(long)m.Width*m.Height)){
            var m=each;if(ChangeDisplaySettingsW(ref m,0)==0){Thread.Sleep(1500);return new(m.Width,m.Height);}
        }
        Log($"NOTE no larger display mode worked ({modes.Count} modes, largest {modes.Select(m=>m.Width+" x "+m.Height).LastOrDefault()})");
        return now;
    }
    static nint WindowOf(uint pid){
        nint found=0;
        EnumWindows((h,_)=>{GetWindowThreadProcessId(h,out uint p);if(p==pid && IsWindowVisible(h) && GetWindowRect(h,out var r) && r.Right-r.Left>300 && r.Bottom-r.Top>300){found=h;return false;}return true;},0);
        return found;
    }
    static async Task<bool> Play(string node,string play,string arena,string speech,string task,string set,Size screen){
        // The page is made for 1280 x 800. On a small display it gets what fits, so that everything can be seen and clicked.
        bool fits=screen.Width>=1330 && screen.Height>=890;
        var size=fits?new Size(1280,800):new Size(screen.Width-60,screen.Height-130);
        for(int attempt=0;attempt<2;attempt++){
            var start=new ProcessStartInfo(node){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
            foreach(string a in new[]{play,task,arena,Path.GetFullPath("scores"),set,size.Width.ToString(),size.Height.ToString()})start.ArgumentList.Add(a);
            // Only if the browser doesn't start for this temporary user.
            if(attempt==1)start.Environment["ARENA_NO_SANDBOX"]="1";
            using var p=Process.Start(start)!;
            var ready=new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);JsonElement? result=null;
            using var over=new CancellationTokenSource(TimeSpan.FromMinutes(9));
            var reading=Task.Run(()=>{
                while(p.StandardOutput.ReadLine() is {} line){
                    if(line.StartsWith("READY "))ready.TrySetResult(JsonDocument.Parse(line[6..]).RootElement);
                    if(line.StartsWith("RESULT "))result=JsonDocument.Parse(line[7..]).RootElement;
                }
                ready.TrySetResult(null);
            });
            var errors=p.StandardError.ReadToEndAsync();
            try{
                if(await ready.Task.WaitAsync(TimeSpan.FromSeconds(90)) is not {} open){
                    await reading;Log($"NOTE {task}: the page didn't open · {result?.ToString()??(await errors)}");
                    if(attempt==0){Log("NOTE trying again without the browser's own sandbox");continue;}
                    return false;
                }
                Log($"TASK {task} · {set} set · {open.GetProperty("browser").GetString()} · page {open.GetProperty("view")}{(fits?"":" · SMALLER THAN MEANT")}{(attempt==1?" · browser sandbox off":"")}");
                await Watch(task,open,speech,screen,over.Token);
                await reading.WaitAsync(TimeSpan.FromMinutes(6));
            }finally{over.Cancel();if(!p.HasExited)p.Kill(true);}
            Log($"SCORE {task} {result?.ToString()??"none"}");
            return result is {} r && r.GetProperty("outcome").GetString()=="finished";
        }
        return false;
    }
    static async Task Watch(string task,JsonElement open,string speech,Size screen,CancellationToken token){
        var plan=LivePlan.Read(Plans[task],open.GetProperty("request").GetString()!)??throw new Exception("The plan doesn't fit the request.");
        nint window=0;for(int i=0;i<50 && window==0;i++,Thread.Sleep(100))window=WindowOf((uint)open.GetProperty("pid").GetInt32());
        if(window==0)throw new Exception("The browser's window wasn't found.");
        GetWindowRect(window,out var at);SetCursorPos(Math.Min(at.Right+30,screen.Width-5),Math.Min(at.Bottom-60,screen.Height-60));
        for(int i=0;i<20 && GetForegroundWindow()!=window;i++){SetForegroundWindow(window);Thread.Sleep(100);}
        Desktop.Focus(window);Thread.Sleep(300);
        var clock=Stopwatch.StartNew();
        using var real=new Desktop.LiveWindowEyes(window);var eyes=new Timed(real);
        Log($"NOTE eyes ready in {clock.ElapsedMilliseconds} ms, page known {Desktop.LivePage(window)!=null}, window {at.Left},{at.Top} to {at.Right},{at.Bottom}");
        using var sound=plan.Listens?new ProgramSound(Desktop.ProcessNumber(window)):null;
        using var hearing=plan.Listens?new LiveHearing(speech):null;
        // The words are the test's own published lines. Nobody speaks here.
        var why=new ConcurrentDictionary<string,int>();int lines=0;long presses=0;
        clock.Restart();
        void Note(string s){
            if(s.StartsWith("not clicked"))why.AddOrUpdate(s,1,(_,n)=>n+1);
            if(s.StartsWith("clicked") || s.StartsWith("key ")){if(Interlocked.Increment(ref presses)>12)return;}
            if(!s.StartsWith("heard so far") && Interlocked.Increment(ref lines)<=130)Log($"  {clock.ElapsedMilliseconds,7} {s}");
        }
        var loop=new LiveLoop(plan,eyes,(ILiveEars?)sound??new Quiet(),hearing,Desktop.LiveMouse(),Desktop.LiveRisk,Note,keys:Desktop.LiveKeys(),lastInput:Desktop.LastInputAt);
        var end=await loop.Run(token);
        long ran=Math.Max(1,clock.ElapsedMilliseconds);
        Log($"ENDED {task} after {ran/1000} s: {end.Text} · {loop.Presses} presses · {loop.Looks*1000/ran} looks a second");
        Log($"TIMES {task} · looks: {Times(eyes.Looks)}, failed {eyes.NoLook} · lists: {Times(eyes.Lists)}, failed {eyes.NoList}, up to {eyes.Longest} entries · under the mouse: {Times(eyes.Spots)}, no answer {eyes.NoSpot}");
        foreach(var (reason,n) in why)Log($"WHY {task} · {reason}: {n}");
    }
    sealed class Quiet:ILiveEars{public int Hear(float[] into,out long at){at=0;return 0;}}
}
