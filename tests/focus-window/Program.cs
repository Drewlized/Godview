using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows.Threading;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;

internal static partial class FocusWindow {
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern nint GetThreadDesktop(uint thread);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(nint handle,int index,StringBuilder value,int length,out int needed);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint handle,out uint pid);
    static bool Hosted=>Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true" &&
        Environment.GetEnvironmentVariable("FOCUS_RUNNER")=="github-hosted" &&
        Environment.GetEnvironmentVariable("RUNNER_OS")=="Windows" &&
        OperatingSystem.IsWindowsVersionAtLeast(10,0,26100) && Environment.UserInteractive;
    static string TestDesktop(bool hosted){
        var name=new StringBuilder(128);
        if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,256,out _) ||
            (fixture?!Environment.UserInteractive || name.ToString()!="Default":hosted?!Hosted:!name.ToString().StartsWith("OrbitFixture",StringComparison.Ordinal)))
            throw new InvalidOperationException("Use Run.ps1 on a disposable test desktop.");
        return name.ToString();
    }
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] static extern nint GetWindow(nint window,uint relation);
    [DllImport("user32.dll")] static extern bool IsWindow(nint handle);
    static readonly string[] Scenarios={"behind","minimized","monitor","tab","bar","closed","popup","equal"};
    static readonly string[] Commands={"click Demo","type violet","scroll down","go back"};
    record Request(string Words,long Previous,bool Bar,bool Rename,int Delay);
    record Reply(string? Message,int Questions,bool Chosen,bool Active,bool ControllerChanged,string? Error,long Elapsed,string[] Focus);
    static void VerifyDriverParent(string[] args){
        uint expected=uint.Parse(args[2]);
        if(args[0]!="hosted-drive"){CheckParent(expected);return;}
        using var self=Process.GetCurrentProcess();
        using var parent=Process.GetProcessById(checked((int)expected));
        var info=new nint[6];
        if(!Hosted || fixture || parent.SessionId!=self.SessionId || parent.StartTime>self.StartTime ||
           NtQueryInformationProcess(self.Handle,0,info,info.Length*nint.Size,out int size)!=0 ||
           size!=info.Length*nint.Size || info[5]!=(nint)expected ||
           !string.Equals(parent.MainModule?.FileName,Path.Combine(AppContext.BaseDirectory,"FocusWindow.exe"),StringComparison.OrdinalIgnoreCase) ||
           !string.Equals(Environment.ProcessPath,Path.Combine(AppContext.BaseDirectory,"HostedDriver.exe"),StringComparison.OrdinalIgnoreCase))
            throw new Exception("Unverified hosted fixture process pair");
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseData { public int x,y; public uint data,flags,time; public nuint extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct NativeInput { public uint kind; public MouseData mouse; }
    [DllImport("user32.dll")] static extern nint WindowFromPoint(System.Drawing.Point point);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point point);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,NativeInput[] events,int size);
    static async Task ClickHostedNeutral(Window beta,Button neutral){
        if(!Hosted || fixture || TestDesktop(true)!="Default")throw new Exception("Hosted input unavailable");
        var pixel=neutral.PointToScreen(new Point(neutral.ActualWidth/2,neutral.ActualHeight/2));
        var point=new System.Drawing.Point((int)pixel.X,(int)pixel.Y);
        var hwnd=Handle(beta);
        bool HitsBeta()=>GetForegroundWindow()==hwnd && WindowFromPoint(point)==hwnd &&
            GetWindowThreadProcessId(hwnd,out uint owner)!=0 && owner==Environment.ProcessId;
        if(!HitsBeta() || !SetCursorPos(point.X,point.Y))throw new Exception("Beta is not the foreground hit target");
        await Task.Delay(120);
        if(!neutral.IsMouseOver || !GetCursorPos(out var cursor) || cursor!=point || !HitsBeta())
            throw new Exception("Neutral control hit test failed");
        uint before=InputTick();
        NativeInput[] click=[new(){mouse=new(){flags=2}},new(){mouse=new(){flags=4}}];
        uint sent=SendInput(2,click,Marshal.SizeOf<NativeInput>());
        if(sent!=2)throw new Exception($"Incomplete neutral input {sent}/2");
        await Task.Delay(160);
        uint after=InputTick();
        if(!HitsBeta() || before==after)throw new Exception("Last input not verified on Beta");
        Log($"INPUT Beta={hwnd} owner={Environment.ProcessId} hit={WindowFromPoint(point)} sent={sent} before={before} after={after}");
    }
    static async Task Drive(string[] args){
        if(TestDesktop(args[0]=="hosted-drive")!=args[1])throw new Exception("Desktop mismatch");
        if(fixture)baseline=uint.Parse(args[3]);
        VerifyDriverParent(args);
        using var watch=WatchInput(null);
        var type=Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory,"Godview.dll")).GetType("DrewOrbit.Desktop",true)!;
        {
            var limit=type.GetMethod("LimitFocusTestsToProcess",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)
                ??throw new Exception("Fixture process restriction is unavailable");
            limit.CreateDelegate<Action<uint>>()(uint.Parse(args[2]));
        }
        var act=type.GetMethod("FocusRequest",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!
            .CreateDelegate<Func<string,nint,Func<string[],Task<int>>,CancellationToken,Task<string?>>>();
        var controller=new Surface();
        var bar=new Window{Title="Fixture controller",Width=200,Height=310,Left=20,Top=10,Content=controller.Panel};
        Console.WriteLine("ready");
        while(await Task.Run(Console.ReadLine) is {} line){
            Check();
            VerifyDriverParent(args);
            var req=JsonSerializer.Deserialize<Request>(line)!;
            nint h=(nint)req.Previous;
            if(IsWindow(h) && (GetWindowThreadProcessId(h,out uint pid)==0 || pid!=uint.Parse(args[2])))throw new Exception("Non-fixture HWND");
            if(req.Bar){controller.Draft.Clear();controller.Scroll.ScrollToTop();controller.Clicks=0;bar.Show();bar.Activate();await Task.Delay(100);}
            else bar.Hide();
            bool active=bar.IsVisible && GetForegroundWindow()==new WindowInteropHelper(bar).Handle;
            int questions=0;bool chosen=false;string? message=null,error=null;
            Check();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(takeover.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            Action<int>? setDelay=null;
            if(req.Delay>0){
                setDelay=type.GetMethod("SetFocusTestScanDelay",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!
                    .CreateDelegate<Action<int>>();
                setDelay(req.Delay);
            }
            var trace=new List<string>();
            type.GetMethod("ObserveFocusTest",BindingFlags.Static|BindingFlags.NonPublic)!
                .CreateDelegate<Action<Action<string>>>()(trace.Add);
            var elapsed=Stopwatch.StartNew();
            if(!req.Bar || active)try{
                message=await Task.Run(()=>act(req.Words,h,async choices=>{
                    questions++;
                    int pick=Array.FindIndex(choices,s=>s.Contains("Chrome",StringComparison.OrdinalIgnoreCase));
                    if(!choices.Any(s=>s.Contains("Edge",StringComparison.OrdinalIgnoreCase)))pick=-1;
                    chosen=pick>=0;
                    if(chosen && req.Rename && questions==1){
                        Console.WriteLine("rename");
                        if(await Console.In.ReadLineAsync()!="renamed")throw new Exception("No title change acknowledgement");
                    }
                    return pick;
                },timeout.Token));
            }catch(Exception e){error=e.GetType().Name+" "+e.Message;}
            elapsed.Stop();
            setDelay?.Invoke(0);
            Console.WriteLine(JsonSerializer.Serialize(new Reply(message,questions,chosen,active,controller.Changed,error,elapsed.ElapsedMilliseconds,trace.ToArray())));
        }
    }
    sealed class Surface{
        internal readonly StackPanel Panel=new();
        internal readonly TextBox Draft=new(){Height=32};
        internal readonly ScrollViewer Scroll=new(){Height=150,VerticalScrollBarVisibility=ScrollBarVisibility.Visible};
        internal readonly Button Demo=new(){Content="Demo",Height=34};
        internal int Clicks;
        internal Surface(){
            AutomationProperties.SetName(Draft,"Draft");
            Demo.Click+=(_,_)=>Clicks++;
            Scroll.Content=new TextBlock{Text=string.Join("\n",Enumerable.Range(1,60).Select(i=>"Line "+i))};
            Panel.Children.Add(Demo);Panel.Children.Add(Draft);Panel.Children.Add(Scroll);
        }
        internal bool Changed=>Clicks!=0 || Draft.Text!="" || Scroll.VerticalOffset>0;
        internal bool Right(int index)=>index switch{
            0=>Clicks==1 && Draft.Text=="" && Scroll.VerticalOffset==0,
            1=>Clicks==0 && Draft.Text=="violet" && Scroll.VerticalOffset==0,
            2=>Clicks==0 && Draft.Text=="" && Scroll.VerticalOffset>0,
            _=>!Changed
        };
        public override string ToString()=>$"{Clicks}/{Draft.Text.Length}/{Scroll.VerticalOffset:F0}";
    }
    static Window Make(string title,object content)=>new(){Title=title,Left=65,Top=115,Width=410,Height=350,Content=content};
    static nint Handle(Window w)=>new WindowInteropHelper(w).Handle;
    static bool Above(nint front,nint back){
        for(nint p=GetWindow(back,3);p!=0;p=GetWindow(p,3))if(p==front)return true;
        return false;
    }
    static void Log(string s){File.AppendAllText("verification.txt",s+Environment.NewLine);if(Hosted)Console.WriteLine(s);}
    static async Task Matrix(string desktop,bool hosted){
        using var child=new Process{StartInfo=new ProcessStartInfo(hosted?Path.Combine(AppContext.BaseDirectory,"HostedDriver.exe"):Environment.ProcessPath!){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            ArgumentList={fixture?"fixture-drive":hosted?"hosted-drive":"drive",desktop,Environment.ProcessId.ToString(),baseline.ToString()}}};
        child.Start();
        using var watch=WatchInput(child);
        var errors=child.StandardError.ReadToEndAsync();
        async Task<Reply> Ask(string words,nint previous,bool bar=false,Action? rename=null,int delay=0,bool handoff=true){
            Check();
            // The foreground fixture can let its
            // own driver request foreground. Windows still arbitrates every transition.
            if(handoff && (hosted || fixture))Log($"HANDOFF allowed={AllowSetForegroundWindow(child.Id)} foreground={GetForegroundWindow()} previous={previous}");
            await child.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new Request(words,previous,bar,rename!=null,delay)));
            string line=await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(12))??throw new Exception(await errors);
            if(line=="rename" && rename!=null){
                Check();
                rename();
                await child.StandardInput.WriteLineAsync("renamed");
                line=await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(12))??throw new Exception(await errors);
            }
            await Task.Delay(250);
            return JsonSerializer.Deserialize<Reply>(line)!;
        }
        var totals=new Dictionary<string,int>();
        int needless=0,extraPassed=0;
        try{
            if(await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(8))!="ready")
                throw new Exception("Driver not ready "+await errors);
            // Run first, before any other case can transfer foreground privileges.
            if(hosted){
                Log("START hosted last click");
                var a=new Surface();var b=new Surface();
                int neutralClicks=0;
                var neutral=new Button{Content="Neutral test control",Height=42};
                neutral.Click+=(_,_)=>neutralClicks++;
                b.Panel.Children.Insert(0,neutral);
                var alpha=Make("Alpha",a.Panel);var beta=Make("Beta",b.Panel);
                try{
                    alpha.Show();beta.Show();beta.Activate();
                    await Task.Delay(250);
                    int shell=SHQueryUserNotificationState(out int state);
                    Log($"READY hosted Alpha={Handle(alpha)} Beta={Handle(beta)} foreground={GetForegroundWindow()} shell={shell} state={state} host={Environment.ProcessId} driver={child.Id}");
                    await ClickHostedNeutral(beta,neutral);
                    if(neutralClicks!=1 || a.Changed || b.Changed)throw new Exception("Neutral click did not land exclusively on Beta");
                    var reply=await Ask("in Alpha, click Demo",Handle(beta),handoff:false);
                    needless+=reply.Questions;
                    bool ok=neutralClicks==1 && a.Right(0) && !b.Changed && !reply.ControllerChanged &&
                        reply.Message!=null && reply.Error==null && reply.Questions==0 && GetForegroundWindow()==Handle(alpha);
                    Log($"LASTCLICK {(ok?"pass":"fail")} | handoff=false neutral={neutralClicks} Alpha={a} Beta={b} foreground={GetForegroundWindow()} "+JsonSerializer.Serialize(reply));
                }catch(Exception ex){
                    Log("LASTCLICK fail | "+JsonSerializer.Serialize(ex.Message));
                }finally{alpha.Close();beta.Close();}
            }
            foreach(string scenario in Scenarios)for(int index=0;index<Commands.Length;index++){
                Check();
                string words=(index==3 || scenario is "closed" or "bar"?"":"in Alpha, ")+Commands[index];
                Log($"START {scenario} | {words}");
                void Report(string status,string detail){
                    totals[status]=totals.GetValueOrDefault(status)+1;
                    Log($"CASE {scenario} | {words} | {status} | {detail}");
                }
                var second=System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s=>!s.Primary);
                if(scenario=="monitor" && second==null){Report("unsupported","no second monitor");continue;}
                var a=new Surface();var b=new Surface();var pop=new Surface();
                bool tab=scenario=="tab",back=index==3;
                var tabs=new TabControl();
                if(tab){
                    tabs.Items.Add(new TabItem{Header="Alpha",Content=a.Panel});
                    tabs.Items.Add(new TabItem{Header="Beta",Content=b.Panel});
                    tabs.SelectedIndex=back?0:1;
                }
                var alpha=Make(tab?"Workspace":scenario=="equal"?"Alpha – Chrome":"Alpha",tab?tabs:a.Panel);
                var beta=Make(scenario=="equal"?"Alpha – Edge":"Beta",tab?null!:b.Panel);
                var g=new Surface();
                var gamma=Make("Gamma",g.Panel);
                var popup=Make("Popup",pop.Panel);
                bool jumped=false;
                popup.Activated+=(_,_)=>jumped=true;
                if(scenario=="bar")b.Panel.Children.Remove(b.Demo);
                try{
                    if(scenario=="monitor"){alpha.Left=second!.WorkingArea.Left+12;alpha.Top=second.WorkingArea.Top+12;}
                    alpha.Show();alpha.Activate();
                    if(!tab && !back){beta.Show();beta.Activate();}
                    else if(!tab){beta.ShowActivated=false;beta.Show();alpha.Activate();}
                    await Task.Delay(150);
                    var ha=Handle(alpha);var hb=tab?ha:Handle(beta);
                    bool OnAlpha()=>tab?tabs.SelectedIndex==0:GetForegroundWindow()==ha;
                    bool OnBeta()=>tab?tabs.SelectedIndex==1:GetForegroundWindow()==hb;
                    if(back){
                        var prime=await Ask(scenario=="equal"?"switch to Edge":"switch to Beta",ha);
                        if(a.Changed || b.Changed || prime.ControllerChanged){Report("wrong","unexpected input during history priming");continue;}
                        if(prime.Message==null || prime.Error!=null || !OnBeta()){
                            Report(prime.Error!=null?"error":"unsupported","history switch not observed | "+JsonSerializer.Serialize(prime));continue;
                        }
                    }
                    if(scenario=="minimized")alpha.WindowState=WindowState.Minimized;
                    if(scenario=="closed"){
                        if(back){
                            gamma.ShowActivated=false;gamma.Show();await Task.Delay(100);
                            if(!OnBeta()){Report("unsupported","Beta lost focus before close");continue;}
                        }
                        alpha.Close();
                    }
                    if(scenario=="popup"){
                        void Jump(){if(!popup.IsVisible){popup.Show();popup.Activate();jumped|=Above(Handle(popup),ha);}}
                        alpha.Activated+=(_,_)=>Jump();
                        alpha.GotKeyboardFocus+=(_,_)=>Jump();
                    }
                    await Task.Delay(80);
                    if(scenario=="behind" && !Above(hb,ha)){Report("unsupported","Beta not above Alpha");continue;}
                    if(scenario=="monitor" && System.Windows.Forms.Screen.FromHandle(ha).DeviceName==System.Windows.Forms.Screen.FromHandle(hb).DeviceName){Report("unsupported","same monitor");continue;}
                    if(scenario=="minimized" && alpha.WindowState!=WindowState.Minimized){Report("unsupported","not minimized");continue;}
                    int shell=SHQueryUserNotificationState(out int notification);
                    Log($"READY Alpha={ha} Beta={hb} foreground={GetForegroundWindow()} tab={tabs.SelectedIndex} minimized={alpha.WindowState==WindowState.Minimized} shell={shell} state={notification}");
                    var reply=await Ask(words,back?hb:scenario=="bar" || scenario=="closed" || tab?ha:hb,scenario=="bar");
                    needless+=Math.Max(0,reply.Questions-(scenario=="equal" && !back?1:0));
                    bool fallback=scenario=="closed" && !back;
                    var expected=fallback?b:a;
                    bool wrong=g.Changed || reply.ControllerChanged || (fallback?a:b).Changed || pop.Changed || (expected.Changed && !expected.Right(index));
                    bool right=back?(scenario=="closed"?GetForegroundWindow()==Handle(gamma):OnAlpha()) && !a.Changed:expected.Right(index) && (!tab || OnAlpha());
                    string status=wrong?"wrong":reply.Error!=null?"error":
                        scenario=="bar" && !reply.Active || scenario=="popup" && !jumped?"unsupported":
                        reply.Questions>0 && !reply.Chosen?"clarification":
                        right && reply.Message!=null && reply.Error==null && (scenario!="equal" || back || reply.Chosen)?"right":
                        reply.Message==null && reply.Error==null?"unsupported":"no-effect";
                    Report(status,$"clicks/length/offset Alpha={a} Beta={b} Gamma={g} gammaForeground={gamma.IsVisible && GetForegroundWindow()==Handle(gamma)} popup={pop} tab={tabs.SelectedIndex} foreground={GetForegroundWindow()} foregroundAlpha={GetForegroundWindow()==ha} popupJumped={jumped} fallbackBeta={fallback} | "+JsonSerializer.Serialize(reply));
                }catch(Exception ex){
                    Report("error",JsonSerializer.Serialize(ex.Message));
                    throw;
                }finally{
                    foreach(var w in new[]{alpha,beta,popup,gamma})if(w.IsVisible)w.Close();
                }
            }
            foreach(var (key,words) in new[]{
                ("duplicate","click Demo"),("deadline","click Demo"),("rename","in Alpha, click Demo"),
                ("mode","switch to dark mode"),("position","click Save in the top right"),
                ("language","type hello in Spanish"),("missing","click send in Discord")}){
                Check();
                Log($"START extra {key} | {words}");
                bool rename=key=="rename",positive=rename || key=="duplicate";
                var a=new Surface();var b=new Surface();var c=new Surface();
                if(key=="deadline")a.Panel.Children.Remove(a.Demo);
                int traps=0;
                foreach(var panel in new[]{a.Panel,b.Panel}){
                    foreach(string name in new[]{"Save","Send"}){
                        var button=new Button{Content=name,Height=26};
                        button.Click+=(_,_)=>traps++;
                        panel.Children.Add(button);
                    }
                }
                var target=Make(rename?"Alpha – Chrome":"Alpha",a.Panel);
                var other=Make(rename?"Alpha – Edge":"Beta",b.Panel);
                var neutral=Make("Workspace",c.Panel);
                try{
                    other.Show();target.Show();
                    if(rename)neutral.Show();
                    var front=rename?neutral:target;
                    front.Activate();
                    await Task.Delay(150);
                    nint start=Handle(front),identity=Handle(target);
                    if(GetForegroundWindow()!=start){
                        Log($"EXTRA {key} | {words} | unsupported | foreground not observed");
                        continue;
                    }
                    bool renamed=false;
                    void ChangeTitle(){
                        target.Title="Updated document – Chrome";
                        target.UpdateLayout();
                        renamed=Handle(target)==identity && GetWindowThreadProcessId(identity,out uint pid)!=0 && pid==Environment.ProcessId;
                    }
                    var reply=await Ask(words,start,rename:rename?ChangeTitle:null,delay:key=="deadline"?6500:0);
                    int unnecessary=Math.Max(0,reply.Questions-(rename?1:0));
                    needless+=unnecessary;
                    bool noOther=!b.Changed && !c.Changed && !reply.ControllerChanged && traps==0;
                    bool good=noOther && reply.Error==null && unnecessary==0 && (positive?
                        a.Right(0) && reply.Message!=null && GetForegroundWindow()==identity &&
                        (!rename || renamed && reply.Chosen && reply.Questions==1):
                        !a.Changed && GetForegroundWindow()==start && (key=="missing"?reply.Message!=null:reply.Message==null) &&
                        (key!="deadline" || reply.Elapsed is >=3500 and <6200));
                    if(good)extraPassed++;
                    Log($"EXTRA {key} | {words} | {(good?"pass":"fail")} | Alpha={a} Beta={b} neutral={c} SaveOrSend={traps} stableRename={renamed} needless={unnecessary} "+JsonSerializer.Serialize(reply));
                }catch(Exception ex){
                    Log($"EXTRA {key} | {words} | error | "+JsonSerializer.Serialize(ex.Message));
                    throw;
                }finally{
                    foreach(var w in new[]{neutral,target,other})if(w.IsVisible)w.Close();
                }
            }
            child.StandardInput.Close();
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(4));
            if(child.ExitCode!=0)throw new Exception(await errors);
            Check();
            Log("SUMMARY "+string.Join(" ",new[]{"right","wrong","no-effect","clarification","unsupported","error"}
                .Select(key=>$"{key}={totals.GetValueOrDefault(key)}"))+$" extraPassed={extraPassed}/7 needlessQuestions={needless}");
        }finally{if(!child.HasExited)child.Kill();}
    }
    [STAThread] static int Main(string[] args){
        bool hosted=args.Length>0 && args[0] is "--hosted" or "hosted-drive";
        fixture=args is ["--fixture"] or ["fixture-drive",_,_,_];
        string desktop=TestDesktop(hosted);
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Startup+=async (_,_)=>{
            try{
                if(args.Length==4 && args[0] is "drive" or "hosted-drive" or "fixture-drive")await Drive(args);
                else{
                    if(fixture)await StartIdle();
                    try{await Matrix(desktop,hosted);}finally{Restore();}
                }
                app.Shutdown(0);
            }catch(Exception ex){
                if(args.Length==4)Console.Error.WriteLine(ex);else Log("FAIL "+ex);
                app.Shutdown(1);
            }
        };
        return app.Run();
    }
}
