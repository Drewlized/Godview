using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// The fast loop with real Windows signals, controls and presses, on disposable
// windows. The planner and the small model are stand-ins, so no AI model runs.
internal static class FastHelperTrial{
    [DllImport("user32.dll")] static extern nint GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(nint handle,int index,StringBuilder name,int size,out int needed);
    const string Ask="click Library then Photos then Recent";
    static readonly object gate=new();
    static uint input=1;
    static int passed,failed;
    static void Log(string text){lock(gate)File.AppendAllText("verification.txt",text+"\n");}
    static void Check(bool ok,string what){if(ok)passed++;else failed++;Log((ok?"PASS ":"FAIL ")+what);}

    [STAThread]
    static void Main(string[] args){
        try{
            var name=new StringBuilder(256);
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,512,out _) ||
                !name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal))throw new Exception("Private desktop required");
            AppPaths.UseIsolatedLocalDataRoot(Path.GetFullPath("ONLY-FIXTURE"));
            if(args.Length==2 && args[0]=="--fixture"){Fixture(args[1]);return;}
            Check(Desktop.FastWatch.On,"the switch is on for this test only");
            Task.Run(Trials).GetAwaiter().GetResult();
            Log($"{passed} passed, {failed} failed");
            Log(failed==0?"PASS fast helper":"FAIL fast helper");if(failed>0)Environment.ExitCode=1;
        }catch(Exception e){Log("FAIL "+e);Environment.ExitCode=1;}
    }

    // A window of its own process for each trial.
    sealed class Target:IDisposable{
        readonly Process child;readonly string folder;
        internal readonly nint Window;
        internal Target(string kind){
            folder=Directory.CreateDirectory("window-"+Guid.NewGuid().ToString("N")[..8]).FullName;
            child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--fixture "+kind){UseShellExecute=false,WorkingDirectory=folder})!;
            if(!SpinWait.SpinUntil(()=>File.Exists(Path.Combine(folder,"ready")),10_000))throw new Exception("The test window did not open.");
            Window=nint.Parse(File.ReadAllText(Path.Combine(folder,"ready")));
        }
        internal string[] Pressed{get{string log=Path.Combine(folder,"pressed");
            for(int i=0;;i++)try{return File.Exists(log)?File.ReadAllLines(log):[];}catch(IOException) when(i<20){Thread.Sleep(5);}}}
        internal void Tell(string what)=>File.WriteAllText(Path.Combine(folder,what),"");
        public void Dispose(){
            if(!child.HasExited){child.CloseMainWindow();if(!child.WaitForExit(2000))child.Kill();}
            child.Dispose();
        }
    }
    sealed class Free:IDisposable{public void Dispose(){}}
    sealed class Model(FastAnswer answer):IFastModel{
        internal int Asked;
        public Task<FastAnswer> Look(FastQuestion question,CancellationToken token){Interlocked.Increment(ref Asked);return Task.FromResult(answer);}
    }
    // Counts what the loop does. Everything else goes to the real one.
    sealed class Counted(IFastWorld real):IFastWorld{
        internal int Signals,Looks;internal long ReadMs,Longest;
        internal Action<string>? At;
        public Rectangle Area=>real.Area;
        public IDisposable Listen(Action<FastChange> changed)=>real.Listen(c=>{Interlocked.Increment(ref Signals);changed(c);});
        public bool SameWindow()=>real.SameWindow();
        public Task Hold(CancellationToken token)=>real.Hold(token);
        public string Title=>real.Title;
        public async Task<FastSeen> Find(FastTarget target,CancellationToken token){
            var t=Stopwatch.StartNew();
            try{return await real.Find(target,token);}
            finally{Looks++;ReadMs+=t.ElapsedMilliseconds;Longest=Math.Max(Longest,t.ElapsedMilliseconds);}
        }
        public FastMay Expected(KnownStep step)=>real.Expected(step);
        public Task<FastMay> May(KnownStep step,FastSeen at,CancellationToken token)=>real.May(step,at,token);
        public Task<bool> Act(KnownStep step,FastSeen at,CancellationToken token){At?.Invoke("press");return real.Act(step,at,token);}
        public Task<(bool? On,string? Text)> State(KnownStep step,FastSeen at,CancellationToken token)=>real.State(step,at,token);
        public Task Consent(string question,string button,CancellationToken token)=>real.Consent(question,button,token);
        public IDisposable Person(string what)=>real.Person(what);
    }
    // A private desktop has no person, no pointer and no window in front.
    static Counted World(nint h)=>new(Desktop.FastDesk.For(h,Now(h),new(token=>{token.ThrowIfCancellationRequested();return Task.CompletedTask;},()=>{},
        _=>Task.FromResult<IDisposable>(new Free()),()=>Now(h),(question,_,_)=>{lock(asked)asked.Add(question);return Task.CompletedTask;}))!);
    static readonly List<string> asked=[];
    static Task<FastResult> Skill(nint h,FastNotes notes,string steps)=>
        new FastLoop(World(h),null,Desktop.LastingEffect,TimeProvider.System).Carry(KnownSteps.Read(steps),true,notes,default);
    static Desktop.Activity Now(nint h)=>new(Volatile.Read(ref input),new Point(5,5),h);
    static Task<FastResult> Go(IFastWorld world,FastPlan plan,CancellationToken token=default,IFastModel? model=null)=>
        new FastLoop(world,model,Desktop.LastingEffect,TimeProvider.System).Run(Ask,plan,new(),token);
    static FastPlan Plan(params FastStep[] steps)=>new(steps);
    static FastPlan Three=>Plan(new("Library","Photos"),new("Photos","Recent"),new("Recent","Everything is ready"));

    static async Task Trials(){
        using(var app=new Target("chain")){
            var world=World(app.Window);var time=Stopwatch.StartNew();
            var r=await Go(world,Three);
            Log($"TIME three steps {time.ElapsedMilliseconds} ms, of which the test window waits 900. {world.Looks} looks, reading {world.ReadMs} ms in all, longest {world.Longest}. {world.Signals} signals.");
            Check(r is {Finished:true,Confirmed:true} && app.Pressed.SequenceEqual(["Library","Photos","Recent"]),$"three steps, each pressed once and confirmed. {r.Why}, {r.Done} done, pressed {string.Join(",",app.Pressed)}");
            Check(world.Signals>0,"Windows sent change signals");
            Check(await Ended(),"no listening thread is left");
            int before=world.Signals,looks=world.Looks;app.Tell("blink");await Task.Delay(1500);
            Check(world.Signals==before && world.Looks==looks,"a window that changes later is not listened to or looked at");
        }
        using(var app=new Target("twins")){
            var r=await Go(World(app.Window),Plan(new FastStep("Library")));
            Check(r.Why==FastWhy.Ambiguous && app.Pressed.Length==0,"two controls with one name: nothing pressed");
        }
        using(var app=new Target("chain")){
            var r=await new FastLoop(World(app.Window),null,Desktop.LastingEffect,TimeProvider.System).Run("click Status",Plan(new FastStep("Status")),new(),default);
            Check(r is {Why:FastWhy.Approval,Sent:false} && app.Pressed.Length==0,"a button that GODVIEW asks about today: nothing pressed, handed back");
        }
        using(var app=new Target("covered")){
            var r=await Go(World(app.Window),Plan(new FastStep("Library",WaitMs:1500)));
            Check(!r.Finished && !r.Sent && app.Pressed.Length==0,"a covered control: nothing pressed, "+r.Why);
        }
        using(var app=new Target("disabled")){
            var r=await Go(World(app.Window),Plan(new FastStep("Library",WaitMs:1500)));
            Check(r.Why==FastWhy.NotFound && app.Pressed.Length==0,"a control that is switched off: nothing pressed");
        }
        for(int again=0;again<5;again++)using(var app=new Target("sliding")){
            app.Tell("slide");
            var r=await Go(World(app.Window),Plan(new FastStep("Library","Everything is ready")));
            Check(r.Confirmed && app.Pressed.SequenceEqual(["Library"]),$"a sliding control is pressed once, where it stops. {r.Why}, {app.Pressed.Length} pressed");
        }
        using(var app=new Target("dead")){
            var r=await Go(World(app.Window),Plan(new FastStep("Library","Everything is ready",WaitMs:1500)));
            Check(r is {Why:FastWhy.NotConfirmed,Sent:true} && app.Pressed.SequenceEqual(["Library"]),"a press without the expected result is reported, not repeated");
        }
        using(var app=new Target("already")){
            var r=await Go(World(app.Window),Plan(new FastStep("Library","Everything is ready",WaitMs:1500)));
            Check(!r.Confirmed && app.Pressed.SequenceEqual(["Library"]),"a dead button is not a success because the expected words were there before");
        }
        using(var app=new Target("chain")){
            var r=await new FastLoop(World(app.Window),null,Desktop.LastingEffect,TimeProvider.System).Run("why did you click Library",Plan(new FastStep("Library")),new(),default);
            Check(r is {Why:FastWhy.NotAsked,Sent:false} && app.Pressed.Length==0,"a question about a button does not press it");
        }
        using(var app=new Target("frozen")){
            var time=Stopwatch.StartNew();app.Tell("freeze");await Task.Delay(100);
            var r=await Go(World(app.Window),Plan(new FastStep("Library","Everything is ready",WaitMs:10_000)));
            Log($"TIME window frozen for 2000 ms: finished after {time.ElapsedMilliseconds} ms, {r.Why}");
            Check(app.Pressed.Length==(r.Finished || r.Sent?1:0),"an app that hangs for two seconds is pressed once at most");
        }
        foreach(var answer in new FastAnswer?[]{null,FastAnswer.Strange}){
            using var app=new Target("surprise");
            var model=answer is {} a?new Model(a):null;
            var r=await Go(World(app.Window),Plan(new FastStep("Library",WaitMs:4000)),model:model);
            Check(!r.Finished && !r.Sent && app.Pressed.Length==0,$"a window that opens by itself, small model {answer?.ToString()??"missing"}: nothing pressed, {r.Why}");
        }
        for(int i=0;i<6;i++){
            using var app=new Target("chain");using var stop=new CancellationTokenSource();
            int at=60+i*230;var run=Go(World(app.Window),Three,stop.Token);
            await Task.Delay(at);stop.Cancel();
            try{await run;}catch(OperationCanceledException){}
            int then=app.Pressed.Length;await Task.Delay(500);
            if(app.Pressed.Length!=then || app.Pressed.Distinct().Count()!=then)throw new Exception("Pressed after a stop at "+at);
        }
        Check(await Ended(),"“stop” at six moments: nothing pressed afterwards, nothing left listening");
        for(int i=0;i<6;i++){
            using var app=new Target("chain");
            int at=60+i*230;bool took=false;var run=Go(World(app.Window),Three);
            await Task.Delay(at);bool over=run.IsCompleted;Interlocked.Increment(ref input);
            try{await run;}catch(InputTakeoverException){took=true;}
            int then=app.Pressed.Length;await Task.Delay(500);
            if(!over && !took && !run.IsCompletedSuccessfully || app.Pressed.Length!=then || app.Pressed.Distinct().Count()!=then)throw new Exception("Pressed after a takeover at "+at);
        }
        Check(await Ended(),"input by the person at six moments: nothing pressed afterwards");
        {
            // Exactly between the last look and the press.
            using var app=new Target("chain");var world=World(app.Window);bool took=false;
            world.At=_=>Interlocked.Increment(ref input);
            try{await Go(world,Three);}catch(InputTakeoverException){took=true;}
            await Task.Delay(300);
            Check(took && app.Pressed.Length==0,"input at the last moment before a press: nothing pressed");
        }
        using(var app=new Target("skill")){
            var notes=new FastNotes();
            var r=await Skill(app.Window,notes,"""
                [{"do":"press","name":["Library"],"role":"Button","then":{"see":["Shuffle songs"]}},
                 {"do":"set","name":["Shuffle songs"],"role":"CheckBox","on":true},
                 {"do":"set","name":["Shuffle songs"],"role":"CheckBox","on":true},
                 {"do":"press","name":["Albums"],"role":"TabItem","then":{"see":["Everything is ready"]}}]
                """);
            Check(r is {Finished:true,Confirmed:true,Done:4} && app.Pressed.SequenceEqual(["Library","Shuffle True","Albums"]),"a skill: a button, a check box that is set once, and a tab, each checked. "+r.Why+" "+string.Join(",",app.Pressed));
            if(!r.Finished)Log("  seen: "+string.Join(", ",(await Desktop.FastDesk.For(app.Window,Now(app.Window),new(_=>Task.CompletedTask,()=>{},_=>Task.FromResult<IDisposable>(new Free()),()=>Now(app.Window)))!.Screen(default))?.Controls.Select(c=>c.Kind+" "+c.Name)??[]));
        }
        using(var app=new Target("skill")){
            var r=await Skill(app.Window,new(),"""[{"do":"press","name":["Library"],"role":"TabItem","then":{"see":["Shuffle songs"]},"wait":1500}]""");
            Check(r.Why==FastWhy.NotFound && app.Pressed.Length==0,"the right name on another kind of control is not pressed");
        }
        using(var app=new Target("twins")){
            var r=await Skill(app.Window,new(),"""[{"do":"press","name":["Library"],"role":"Button","in":"Sidebar","then":{"see":["Everything is ready"]},"wait":1500}]""");
            Check(app.Pressed.Length<=1 && !r.Confirmed,"two with one name: the group decides, or nothing is pressed. "+r.Why);
        }
        using(var app=new Target("skill")){
            lock(asked)asked.Clear();
            var r=await Skill(app.Window,new(),"""[{"do":"press","name":["Delete songs"],"role":"Button","then":{"gone":["Library"]},"wait":800}]""");
            Check(!r.Finished && app.Pressed.Length==0,"a button that deletes is left to the person, also in a skill. "+r.Why);
        }
        using(var app=new Target("chain")){
            async Task<long> Pause(bool change){
                using var watch=Desktop.FastWatch.Start(app.Window);
                await Task.Delay(200);
                if(change)app.Tell("blink");
                var time=Stopwatch.StartNew();await Desktop.FastWatch.Settle(watch,240,default);return time.ElapsedMilliseconds;
            }
            long still=await Pause(false),busy=await Pause(true);
            Log($"TIME pause after a step: {still} ms in a still window, {busy} ms in a changing one");
            Check(still is >=230 and <500,"the pause in a still window stays as today");
            Check(busy>still+100 && busy<1500,"the pause lasts longer while the window changes");
        }
        Check(await Ended(),"no listening thread is left at the end");
    }
    static async Task<bool> Ended(){
        for(int i=0;i<100;i++){if(Volatile.Read(ref Desktop.FastWatch.Listening)==0)return true;await Task.Delay(10);}
        return false;
    }

    static void Fixture(string kind){
        using var form=new Forms.Form{Text="Music fixture",Location=new(100,100),ClientSize=new(700,400),StartPosition=Forms.FormStartPosition.Manual};
        Forms.Button Make(string text,int x,int y){
            var b=new Forms.Button{Text=text,Bounds=new(x,y,160,50)};
            b.Click+=(_,_)=>File.AppendAllText("pressed",text+"\n");
            form.Controls.Add(b);return b;
        }
        void After(int ms,Action act){
            var timer=new Forms.Timer{Interval=ms};
            timer.Tick+=(_,_)=>{timer.Dispose();act();};timer.Start();
        }
        var done=new Forms.Label{Text="Everything is ready",Bounds=new(40,320,300,30),Visible=kind=="already"};
        form.Controls.Add(done);
        var library=Make("Library",40,40);
        int blinks=0;
        Action? tick=null;
        bool Asked(string what){if(!File.Exists(what))return false;try{File.Delete(what);}catch(IOException){return false;}return true;}
        if(kind=="chain"){
            var photos=Make("Photos",40,120);var recent=Make("Recent",40,200);photos.Visible=recent.Visible=false;
            library.Click+=(_,_)=>After(300,()=>photos.Visible=true);
            photos.Click+=(_,_)=>After(500,()=>recent.Visible=true);
            recent.Click+=(_,_)=>After(100,()=>done.Visible=true);
            var light=Make("Status",400,40);
            tick=()=>{if(Asked("blink"))blinks=16;if(blinks>0)light.Visible=blinks--%2==0;};
        }
        if(kind=="skill"){
            Make("Delete songs",400,120);
            var shuffle=new Forms.CheckBox{Text="Shuffle songs",Bounds=new(40,120,200,40),Visible=false};
            shuffle.CheckedChanged+=(_,_)=>File.AppendAllText("pressed","Shuffle "+shuffle.Checked+"\n");
            var tabs=new Forms.TabControl{Bounds=new(400,200,250,80)};tabs.TabPages.Add("Songs");tabs.TabPages.Add("Albums");
            tabs.SelectedIndexChanged+=(_,_)=>{File.AppendAllText("pressed",tabs.SelectedTab!.Text+"\n");done.Visible=true;};
            form.Controls.Add(shuffle);form.Controls.Add(tabs);
            library.Click+=(_,_)=>After(300,()=>shuffle.Visible=true);
        }
        if(kind=="twins")Make("Library",400,40);
        if(kind=="covered"){var cover=Make("Radio",20,20);cover.Size=new(250,120);cover.BringToFront();}
        if(kind=="disabled")library.Enabled=false;
        if(kind is "sliding" or "frozen")library.Click+=(_,_)=>done.Visible=true;
        if(kind=="sliding"){int steps=0;bool go=false;tick=()=>{go|=Asked("slide");if(go && steps++<40)library.Left+=8;};}
        if(kind=="frozen")tick=()=>{if(Asked("freeze"))Thread.Sleep(2000);};
        if(kind=="surprise"){
            library.Visible=false;
            var notice=new Forms.Form{Text="Permission",ClientSize=new(260,120),StartPosition=Forms.FormStartPosition.Manual,Location=new(500,350)};
            var allow=new Forms.Button{Text="Allow",Bounds=new(40,40,120,40)};
            allow.Click+=(_,_)=>File.AppendAllText("pressed","Allow\n");
            notice.Controls.Add(allow);
            // After the test began to look, and before the control it wants.
            form.Shown+=(_,_)=>After(1500,()=>{notice.Show(form);library.Visible=true;});
        }
        form.Shown+=(_,_)=>{File.WriteAllText("ready.tmp",form.Handle.ToString());File.Move("ready.tmp","ready");};
        using var beat=new Forms.Timer{Interval=30};
        beat.Tick+=(_,_)=>tick?.Invoke();beat.Start();
        Forms.Application.Run(form);
    }
}
