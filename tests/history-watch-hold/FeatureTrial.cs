using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NAudio.Wave;
namespace DrewOrbit;

// Compiled only into the temporary copy made by FeatureTrial.ps1.
internal static class Feature{
    internal const bool Always=true;
    internal static volatile bool On=true;
    internal static string Title="Zorblat letter to Sam - Google Chrome",Route="{\"kind\":\"control\",\"value\":\"\"}";
    internal static string? Link;
    internal static uint Input=1000;
    internal static readonly List<string> Effects=new();
    internal static void Act(string name){lock(Effects)Effects.Add(name);}
    internal static T NoDevice<T>()=>throw new InvalidOperationException("The trial opens no audio device.");
    internal static Process NoStart(object info)=>throw new InvalidOperationException("The trial starts no program: "+info);

    // Planning.
    internal static readonly Queue<Func<CancellationToken,Task<Proposal>>> Plan=new();
    internal static async Task<Proposal> Next(CancellationToken token)=>
        Plan.TryDequeue(out var next)?await next(token):new("done","Finished.",0,0);
    internal static string Describe(string action,string value)=>action switch{
        "click"=>$"Click {value.Split(':')[0]} “{value.Split(':')[1]}” in {Title}","type"=>$"Type “{value}” in {Title}",
        "key"=>$"Press {value} in {Title}","scroll"=>$"Scroll {value} in {Title}","switch"=>$"Switch to {value}",_=>action};

    // Shortcuts.
    internal static readonly Dictionary<int,(uint mods,uint code)> Hotkeys=new();
    internal static readonly HashSet<uint> Taken=new();
    internal static bool Register(int id,uint mods,uint code){
        if(Taken.Contains(code) || Hotkeys.Values.Contains((mods,code)))return false;
        Hotkeys[id]=(mods,code);return true;
    }
    internal static bool Unregister(int id)=>Hotkeys.Remove(id);
    internal static volatile bool Held;
    internal static short Key(int key)=>Held && key is 0x11 or 0x12 or 0x48 or 0x59 && Held?short.MinValue:(short)0;

    // Watches.
    internal static readonly List<string> Balloons=new();
    internal static void Balloon(string text)=>Balloons.Add(text);
    internal static TimeSpan Ahead;
    internal static DateTimeOffset Clock=>DateTimeOffset.UtcNow+Ahead;
    internal static readonly List<double> Waits=new();
    internal static Task Wait(TimeSpan wait,CancellationToken token){
        lock(Waits)Waits.Add(wait.TotalSeconds);
        return Task.Delay(Math.Max(10,(int)(wait.TotalMilliseconds/100)),token);
    }
    internal static Func<string,CancellationToken,Task<bool?>> Reader=(_,_)=>Task.FromResult<bool?>(false);
    internal static int Reads,Reading,MostReading;
    internal static readonly List<string> Exposed=new();
    internal static async Task<bool?> Read(string label,CancellationToken token){
        Interlocked.Increment(ref Reads);
        int now=Interlocked.Increment(ref Reading);MostReading=Math.Max(MostReading,now);
        try{
            // Windows adds this empty input indicator to some processes. It shows no words.
            foreach(var (h,name,mode) in Windows())if(mode!=0x11 && !name.Contains("UAC_InputIndicatorOverlayWnd") && !name.Contains("UAC Input Indicator"))lock(Exposed)Exposed.Add(name+" affinity="+mode);
            return await Reader(label,token);
        }finally{Interlocked.Decrement(ref Reading);}
    }
    delegate bool Each(nint h,nint extra);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each,nint extra);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] internal static extern bool GetWindowDisplayAffinity(nint h,out uint mode);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder text,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder text,int size);
    internal static List<(nint h,string name,uint mode)> Windows(){
        var found=new List<(nint,string,uint)>();
        EnumWindows((h,_)=>{
            GetWindowThreadProcessId(h,out uint pid);
            if(pid==Environment.ProcessId && IsWindowVisible(h)){
                var title=new StringBuilder(80);GetWindowText(h,title,80);
                var type=new StringBuilder(80);GetClassName(h,type,80);
                bool ok=GetWindowDisplayAffinity(h,out uint mode);
                found.Add((h,$"{title} [{type.ToString().Split('.')[0]}]",ok?mode:99));
            }
            return true;
        },0);
        return found;
    }

    // Audio.
    internal static Func<int,bool> Speaking=_=>false;
    internal static int LastSamples;
    internal static TaskCompletionSource? DecodeGate;
    internal static string Words="";
    internal static async Task<string> Decode(float[] data,CancellationToken token){
        LastSamples=data.Length;
        // Native recognition does not stop when it is cancelled.
        if(DecodeGate is {} gate)await gate.Task;
        token.ThrowIfCancellationRequested();
        return Words;
    }
    internal readonly record struct Segment(TimeSpan Start,TimeSpan End);
    internal static IEnumerable<Segment> Speech(ReadOnlySpan<float> data){
        var result=new List<Segment>();int from=-1,last=0;
        for(int i=0;i<data.Length;i++){
            if(Math.Abs(data[i])>.05f){if(from<0)from=i;last=i;}
            else if(from>=0 && i-last>1600){result.Add(new(TimeSpan.FromSeconds(from/16000d),TimeSpan.FromSeconds(last/16000d)));from=-1;}
        }
        if(from>=0)result.Add(new(TimeSpan.FromSeconds(from/16000d),TimeSpan.FromSeconds(last/16000d)));
        return result;
    }

    // Runs every phase as its own process, so a restart and an abrupt end are real.
    internal static void Control(){
        var total=Stopwatch.StartNew(); // Always ends before the private desktop does.
        string only=File.ReadAllText("../only.txt");
        void Log(string text){
            for(int tries=0;;tries++)try{File.AppendAllText("verification.txt",text+Environment.NewLine);return;}catch(IOException) when(tries<50){Thread.Sleep(40);}
        }
        foreach(var (phase,folder,abrupt) in new[]{
            ("history-first","history",true),("history-second","history",true),("history-third","history",true),("history-fourth","history",false),("history-outcomes","outcomes",false),("history-parts","parts",false),
            ("watch","watch",false),("watch-close","watch",false),
            ("hold","hold",false),("hold-fallback","hold",false),("hold-close","hold",false),("early","early",false),("bar","bar",false)}){
            if(!phase.StartsWith(only))continue;
            bool kill=abrupt;
            Directory.CreateDirectory(folder);
            string ready=Path.GetFullPath(folder+"/kill-now");
            using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--phase "+phase){UseShellExecute=false,WorkingDirectory=Path.GetFullPath(folder)})!;
            var limit=Stopwatch.StartNew();
            while(!child.HasExited && limit.Elapsed<TimeSpan.FromSeconds(75) && total.Elapsed<TimeSpan.FromSeconds(135)){
                if(kill && File.Exists(ready)){
                    // The same as End task in Task Manager: no handler in the app runs.
                    child.Kill();child.WaitForExit();File.Delete(ready);Log("PASS "+phase+": ended abruptly during a task");kill=false;break;
                }
                Thread.Sleep(20);
            }
            if(!child.HasExited){child.Kill(true);child.WaitForExit();Log("FAIL "+phase+": timed out");}
            else if(kill)Log("FAIL "+phase+": finished before it could be ended");
        }
        Log("END OF FEATURE TRIAL");
    }
}

// Same surface as WaveInEvent. Counts open microphones; there is no device behind it.
internal sealed class FakeMic:IDisposable{
    internal static int Open,Starts;
    public int DeviceNumber{get;set;}
    public WaveFormat WaveFormat{get;set;}=new(16000,16,1);
    public int BufferMilliseconds{get;set;}
    public int NumberOfBuffers{get;set;}
    public event EventHandler<WaveInEventArgs>? DataAvailable;
    public event EventHandler<StoppedEventArgs>? RecordingStopped;
    volatile bool running;
    public void StartRecording(){
        running=true;Interlocked.Increment(ref Open);Interlocked.Increment(ref Starts);
        new Thread(()=>{
            for(int n=0;running;n++){
                var data=new byte[1024];
                if(Feature.Speaking(n))for(int i=0;i<512;i++)BitConverter.TryWriteBytes(data.AsSpan(i*2),(short)(i%2==0?6000:-6000));
                DataAvailable?.Invoke(this,new(data,data.Length));
                // Many times faster than speech, but slow enough that a real press stays under the length limit.
                if(n%4==3)Thread.Sleep(2);
            }
            RecordingStopped?.Invoke(this,new());
        }){IsBackground=true}.Start();
    }
    public void StopRecording(){if(!running)return;running=false;Interlocked.Decrement(ref Open);}
    public void Dispose()=>StopRecording();
}

public partial class Popup{
    static string phaseName="";
    static StreamWriter? phaseLog;
    static void StartPhase(){
        phaseName=Environment.GetCommandLineArgs().Last();
        phaseLog=new StreamWriter(new FileStream("../verification.txt",FileMode.Append,FileAccess.Write,FileShare.ReadWrite)){AutoFlush=true};
        if(phaseName=="hold-fallback")Feature.Taken.Add(0x48);
        Directory.CreateDirectory(Folder);
        new Application{ShutdownMode=ShutdownMode.OnMainWindowClose}.Run(new Popup());
        System.Threading.Thread.Sleep(700);
        if(phaseName.StartsWith("hold"))Expect(FakeMic.Open==0,"no microphone is open after the window closed",FakeMic.Open);
        if(phaseName=="hold-close")Expect(!Feature.Hotkeys.ContainsKey(3),"the talk key is released with the window");
        if(phaseName=="watch-close"){int reads=Feature.Reads;System.Threading.Thread.Sleep(500);Expect(Feature.Reads==reads && Feature.Reading==0,"no reading continues after the window closed",reads);}
    }
    static void Expect(bool ok,string name,object? detail=null)=>phaseLog!.WriteLine((ok?"PASS ":"FAIL ")+phaseName+": "+name+(ok && detail==null?"":" · "+detail));
    static void Note(string text)=>File.AppendAllText("../trace.txt",phaseName+": "+text+Environment.NewLine);
    async Task<bool> Until(Func<bool> done,int limit=5000){
        for(long end=Now+limit;Now<end;await Task.Delay(8))if(done())return true;
        return done();
    }
    async Task<string> Ask(string text,bool wait=true){
        lock(Feature.Effects)Feature.Effects.Clear();
        Run(text);
        if(wait && !await Until(()=>session==null,9000))Note("unfinished: "+text);
        Note($"«{text}» → «{Answer.Text}» effects [{Acts()}]");
        return Answer.Text;
    }
    static string Acts(){lock(Feature.Effects)return string.Join(" + ",Feature.Effects);}
    static void Script(params string[] steps){
        Feature.Plan.Clear();
        foreach(string step in steps){
            var p=step.Split('|');
            Feature.Plan.Enqueue(async token=>{
                await Task.CompletedTask;
                switch(p[0]){
                    case "wait":await Task.Delay(-1,token);break;
                    case "die":await File.WriteAllTextAsync("kill-now","");await Task.Delay(-1);break;
                    case "input":Feature.Input++;break;
                    case "error":throw new InvalidOperationException("The control went away.");
                }
                return new(p[0],p.Length>1?p[1]:"",0,0);
            });
        }
    }
    static string HistoryFile=>Path.Combine(Folder,"task-history.bin");
    static string[] HistoryFiles()=>Directory.GetFiles(Folder,"task-history*").Select(x=>Path.GetFileName(x)).ToArray();
    static string Opened(){
        try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(HistoryFile),null,DataProtectionScope.CurrentUser));}
        catch(Exception e){return e.GetType().Name;}
    }
    static bool Readable(params string[] words){
        var data=File.ReadAllBytes(HistoryFile);
        return words.Any(w=>data.AsSpan().IndexOf(Encoding.UTF8.GetBytes(w))>=0 || data.AsSpan().IndexOf(Encoding.Unicode.GetBytes(w))>=0);
    }
    async Task RunPhase(){
        try{
            Speak.IsChecked=false;Follow.IsChecked=false;Navigate.IsChecked=true;ListenEdges.IsChecked=false;
            voice.ResolveDevice=null;
            await Task.Delay(50);
            switch(phaseName){
                case "history-first":await HistoryFirst();break;
                case "history-second":await HistorySecond();break;
                case "history-third":await HistoryThird();break;
                case "history-fourth":await HistoryFourth();break;
                case "history-parts":await HistoryParts();break;
                case "history-outcomes":await HistoryOutcomes();break;
                case "watch":await WatchPhase();break;
                case "watch-close":await WatchClose();break;
                case "hold":await HoldPhase();break;
                case "hold-fallback":await HoldFallback();break;
                case "hold-close":await HoldClose();break;
                case "early":await EarlyPhase();break;
                case "bar":await BarPhase();break;
            }
        }catch(Exception e){Expect(false,"harness",e);}
        lock(turnLog)foreach(var line in turnLog.TakeLast(60))Note("    "+line);
        Close();
    }

    // Opening an app before the sentence ends. Speech arrives through the real live handler.
    async Task EarlyPhase(){
        await Until(()=>Apps.CatalogReady,20000);
        Expect(Apps.EarlyName("notepad")=="Notepad","Notepad is installed on this PC",Apps.EarlyName("notepad"));
        voice.Language="en";
        using var source=new CancellationTokenSource();live=source;mode=1;
        async Task<string> Say(string[] partial,string? final,int gap=60,int settle=900){
            await Until(()=>session==null);early=null;Apps.TakeEarly("");heard="";priorSpeech="";mode=1;
            lock(Feature.Effects)Feature.Effects.Clear();
            foreach(string words in partial){OnWords(words,false,[],source.Token);await Task.Delay(gap);}
            string before=Acts();
            if(final!=null)OnWords(final,true,[],source.Token);
            await Task.Delay(settle);await Until(()=>session==null);
            Note("said "+string.Join(" / ",partial)+" // "+final+" => ["+before+"] ["+Acts()+"] "+Answer.Text);
            return before+" > "+Acts();
        }
        string r=await Say(["OPEN","OPEN NOTE PAD","OPEN NOTE PAD AND"],"Open Notepad.");
        Expect(r=="open:Notepad > open:Notepad","opens at “and”, once",r);
        r=await Say(["open notepad"],"open notepad",850);
        Expect(r=="open:Notepad > open:Notepad","a steady name opens before the sentence ends, once",r);
        r=await Say(["open notepad"],"open notepad",60);
        Expect(r==" > open:Notepad","a name still being spoken waits",r);
        r=await Say(["open notepad and","open notepad and actually"],"open notepad, actually open calculator");
        Expect(r=="open:Notepad > open:Notepad + return + open:Calculator","a changed mind opens the right app and gives the window back",r);
        r=await Say(["open notepad and"],"open notepad, never mind");
        Expect(r.StartsWith("open:Notepad > open:Notepad + return") && !r.Contains("Calculator"),"a withdrawn request does nothing more",r);
        foreach(string words in new[]{"don't open notepad and","how do i open notepad and","if i say open notepad and","open the notepad file and","close notepad and","open notepad or","open notepad at five and"}){
            r=await Say([words],null,850,100);
            Expect(r==" > ","not early: "+words,r);
        }
        Navigate.IsChecked=false;r=await Say(["open notepad and"],null,850,100);Navigate.IsChecked=true;
        Expect(r==" > ","not early without control",r);
        standby=true;r=await Say(["open notepad and"],null,850,100);standby=false;
        Expect(r==" > ","not early while asleep",r);
        live=null;
    }

    // Task history.
    const string SafeTask="open Zorblat and then scroll down twice",TypedTask="open Zorblat and then type marmalade sandwich in it";
    async Task HistoryFirst(){
        Expect(!pastTasks.Enabled,"off by default");
        Script("open|Zorblat","scroll|down");await Ask(SafeTask);
        Expect(Acts()=="open:Zorblat + scroll:down","a task runs with history off",Acts());
        Expect(HistoryFiles().Length==0,"nothing is written while off",string.Join(", ",HistoryFiles()));
        Script("type|marmalade sandwich");string reply=await Ask("resume my last task");
        Expect(reply.StartsWith("Task history is off") && HistoryFiles().Length==0,"resume while off writes nothing",reply);
        await Ask("turn off task history");
        Expect(HistoryFiles().Length==0,"turning off while off leaves nothing",string.Join(", ",HistoryFiles()));
        reply=await Ask("turn on task history");
        Expect(pastTasks.Enabled,"turned on",reply);
        Script("open|Zorblat","die");await Ask(SafeTask,false);await Task.Delay(-1);
    }
    async Task HistorySecond(){
        Expect(Opened().Contains("Zorblat"),"the request is saved with Windows encryption",Opened());
        Expect(!Readable("Zorblat","zorblat","scroll","Opened","Request"),"the file holds no readable text");
        Script("scroll|down");string reply=await Ask("Resume my last task");
        Expect(Acts()=="scroll:down","a safe task starts again after the restart",Acts()+" / "+reply);
        reply=await Ask("show task history");
        Expect(reply.StartsWith("Reported complete"),"the resumed task is complete",reply);
        reply=await Ask("resume my last task");
        Expect(reply=="There is no unfinished task to resume." && Acts()=="","nothing is left to resume",reply);
        Script("open|Zorblat","type|marmalade sandwich","die");await Ask(TypedTask,false);await Task.Delay(-1);
    }
    async Task HistoryThird(){
        Script("type|marmalade sandwich");string reply=await Ask("resume my last task");
        Expect(Acts()=="","a task that typed is not repeated",Acts());
        Expect(reply.Contains("Typed text"),"the steps are explained",reply);
        Expect(!Opened().Contains("marmalade"),"the words to type are not saved",Opened());
        Expect(!Readable("Zorblat","marmalade","Typed"),"the file holds no readable text");
        // Ended before anything was typed: the saved request must still not type the wrong words.
        Script("open|Zorblat","die");await Ask(TypedTask,false);await Task.Delay(-1);
    }
    async Task HistoryFourth(){
        Script("type|marmalade sandwich");string reply=await Ask("resume my last task");
        Expect(!Acts().Contains("type") && !reply.Contains("marmalade"),"a request to type is never replayed from history",Acts()+" / "+reply);
        foreach(string key in new[]{"key|enter","key|down","key|tab","click|Button:Next","click|Hyperlink:Add to basket","click|CheckBox:Dark mode"}){
            await Ask("clear task history");
            Script("open|Zorblat",key,"error");await Ask(SafeTask);
            string before=Acts();
            Script("scroll|down");reply=await Ask("resume my last task");
            Expect(before!="" && Acts()=="","not repeated after "+key,before+" / "+Acts()+" / "+reply);
        }
    }
    // A task in several parts: what the first part did must never be done twice.
    async Task HistoryParts(){
        await Ask("turn on task history");
        foreach(var (first,step,shown) in new[]{("click Add to basket","click|Hyperlink:Add to basket","click:Hyperlink:Add to basket"),("click Next","click|Button:Next","click:Button:Next"),("press enter","key|enter","key:enter"),("press tab","key|tab","key:tab")}){
            await Ask("clear task history");
            Script(step,"error");await Ask(first+" and then scroll down");
            string before=Acts(),saved=Opened(),told=Answer.Text;
            Script("scroll|down","scroll|down");string reply=await Ask("resume my last task");
            Expect(!Acts().Contains(shown),"not repeated: "+first,"["+before+"] "+told+" / ["+Acts()+"] "+reply);
            Expect(before!="","the first part ran: "+first,before);
        }
    }
    async Task HistoryOutcomes(){
        await Ask("turn on task history");
        async Task<string> Shown(){string s=await Ask("show task history");return s.Split('\n')[0];}
        async Task Fresh()=>await Ask("clear task history");
        await Fresh();
        await Ask("open Zorblat and send my password hunter2 to Sam");
        Expect(!Opened().Contains("hunter2") && !Opened().Contains("Zorblat"),"a request with private details is skipped",Opened());

        await Fresh();Script("open|Zorblat","wait");await Ask(SafeTask,false);
        await Until(()=>Acts()!="");await Task.Delay(400);
        TaskAction("--stop");await Until(()=>session==null);await Task.Delay(100);
        string line=await Shown();Expect(line.StartsWith("Stopped by you"),"Stop",line);

        await Fresh();Script("open|Zorblat","input","scroll|down");await Ask(SafeTask);
        string said=Answer.Text;line=await Shown();Expect(line.StartsWith("Stopped by you") && Acts()=="","takeover",line+" / "+said);

        await Fresh();Script("open|Zorblat","error");await Ask(SafeTask);
        said=Answer.Text;line=await Shown();Expect(line.StartsWith("Stopped by a problem"),"error",line+" / "+said);

        await Fresh();Script(Enumerable.Range(0,10).Select(i=>i%2==0?"scroll|down":"scroll|up").ToArray());await Ask(SafeTask);
        said=Answer.Text;line=await Shown();Expect(line.StartsWith("Ended") && said.StartsWith("Stopped at eight"),"step limit",line+" / "+said);

        await Fresh();Script("scroll|down");await Ask(SafeTask);
        line=await Shown();Expect(line.StartsWith("Reported complete"),"done",line);

        await Fresh();Script("click|TabItem:Inbox");await Ask("click Inbox");
        said=Answer.Text;line=await Shown();Expect(line.StartsWith("Reported complete"),"one click that finished",line+" / "+said);
        Script("scroll|down");said=await Ask("resume my last task");Expect(Acts()=="","a finished click is not repeated",Acts()+" / "+said);

        // The same request finished later: nothing is left over from the first try.
        await Fresh();Script("open|Zorblat","error");await Ask(SafeTask);Script("scroll|down");await Ask(SafeTask);
        Script("scroll|down");said=await Ask("resume my last task");Expect(Acts()=="" && said.StartsWith("There is no unfinished"),"a later success settles the request",Acts()+" / "+said);

        await Fresh();File.WriteAllText(HistoryFile+".0123.tmp","left by an abrupt end");
        Script("open|Zorblat","wait");await Ask(SafeTask,false);await Until(()=>Acts()!="");await Task.Delay(300);
        said=await Ask("turn off task history");await Task.Delay(300);
        Expect(HistoryFiles().Length==0,"turning off during a task deletes everything",string.Join(", ",HistoryFiles())+" / "+said);
        Script("scroll|down");await Ask(SafeTask);
        Expect(HistoryFiles().Length==0,"and stays off",string.Join(", ",HistoryFiles()));

        await Ask("turn on task history");File.WriteAllText(HistoryFile,"damaged");
        Script("scroll|down");await Ask(SafeTask);
        Expect(Acts()=="scroll:down" && File.ReadAllText(HistoryFile)=="damaged","a damaged file never stops a task",Acts());
        said=await Ask("show task history");Expect(said.Contains("clear task history"),"damage is explained",said);
        await Ask("clear task history");said=await Ask("show task history");Expect(said.EndsWith("Nothing is saved yet."),"clearing recovers",said);
        await Ask("turn off task history");
    }

    // Screen watches.
    uint OwnAffinity(){Feature.GetWindowDisplayAffinity(handle,out uint mode);return mode;}
    void ClearWatch(){lock(Feature.Exposed)Feature.Exposed.Clear();Feature.Balloons.Clear();Feature.Reads=Feature.MostReading=0;lock(Feature.Waits)Feature.Waits.Clear();}
    async Task WatchPhase(){
        bool worked=SetWindowDisplayAffinity(handle,0x11);uint set=OwnAffinity();bool undone=SetWindowDisplayAffinity(handle,0);
        Expect(worked && set==0x11 && undone && OwnAffinity()==0,"this window can be hidden from capture and shown again",$"{worked} {set} {undone} {OwnAffinity()} transparent={AllowsTransparency} visible={IsVisible}");
        Feature.Reader=(_,_)=>Task.FromResult<bool?>(true);
        string reply=await Ask("Tell me when “Done” appears");
        Expect(reply.StartsWith("I’ll check every 30 seconds"),"reply",reply);
        await Until(()=>Feature.Balloons.Count>0);
        Expect(Feature.Balloons.SequenceEqual(["“Done” is already on your screen."]),"already there",string.Join(" / ",Feature.Balloons));
        Expect(Feature.Exposed.Count==0,"GODVIEW is hidden while reading",string.Join(", ",Feature.Exposed));
        Expect(OwnAffinity()==0 && watches.Count==0,"visible to capture again, watch ended",OwnAffinity());

        // Windows of its own that can hold the watched words.
        ClearWatch();Feature.Ahead+=TimeSpan.FromMinutes(1);await Task.Delay(150);
        using(var guide=GuideOverlay.Create(new System.Drawing.Rectangle(200,200,40,20),"Done")){
            guide?.Show();
            var tip=new ToolTip{Content="Done",PlacementTarget=this,IsOpen=true};
            Note("own windows: "+string.Join(", ",Feature.Windows().Select(w=>w.name+"="+w.mode)));
            await Ask("Tell me when Done appears");await Until(()=>Feature.Reads>0);await Until(()=>watches.Count==0);
            Expect(guide!=null && Feature.Reads>0 && Feature.Exposed.Count==0,"every GODVIEW window is hidden while reading",string.Join(", ",Feature.Exposed));
            var after=Feature.Windows();
            Expect(after.All(w=>w.mode==0 || w.name.Contains("Godview glow") || w.name.Contains("Godview words")),"and all are restored",string.Join(", ",after.Select(w=>w.name+"="+w.mode)));
            tip.IsOpen=false;
        }

        // Its own notification shows the words, so another watch must not read at once.
        ClearWatch();
        Feature.Reader=(label,_)=>Task.FromResult<bool?>(label=="Done");
        await Ask("Tell me when Done appears");await Until(()=>Feature.Balloons.Count>0);
        int shownAtRead=Feature.Reads;await Ask("Tell me when Render finished appears");await Task.Delay(60);
        Expect(Feature.Reads==shownAtRead,"no reading while its own notification may be showing",Feature.Reads-shownAtRead);
        Feature.Ahead+=TimeSpan.FromSeconds(30);await Until(()=>Feature.Reads>shownAtRead);
        Expect(Feature.Reads>shownAtRead,"reading continues afterwards");
        await Ask("stop watching");

        // Hidden when the reading starts, shown while it runs.
        ClearWatch();Feature.Ahead+=TimeSpan.FromMinutes(1);
        Hide();
        Feature.Reader=async (_,ct)=>{Dispatcher.Invoke(Show);await Task.Delay(50,ct);foreach(var w in Feature.Windows())if(w.mode!=0x11)Feature.Exposed.Add(w.name);return false;};
        await Ask("Tell me when Done appears");await Until(()=>Feature.Reads>0);await Task.Delay(120);
        Expect(IsVisible && Feature.Exposed.Count==0,"hidden from capture even when shown during a reading",string.Join(", ",Feature.Exposed));
        await Ask("stop watching");Show();

        // Several, the limit and one at a time.
        ClearWatch();
        Feature.Reader=async (_,ct)=>{await Task.Delay(60,ct);return false;};
        foreach(string word in new[]{"Alpha","Bravo","Charlie"})await Ask($"tell me when {word} appears, check every 15 seconds");
        reply=await Ask("tell me when Delta appears");
        Expect(reply.StartsWith("I’m already watching for three things") && watches.Count==3,"limit of three",reply);
        reply=await Ask("what are you watching for");Expect(reply.Contains("“Alpha”, “Bravo”, “Charlie”"),"list",reply);
        Expect(tray!.Text=="Godview · watching the screen" && watchMenu is {Available:true},"tray shows the watch",tray.Text);
        await Until(()=>Feature.Reads>8);
        Expect(Feature.MostReading==1,"readings never overlap",Feature.MostReading);
        lock(Feature.Waits)Expect(Feature.Waits.Contains(15),"asked interval is used",string.Join(",",Feature.Waits.Distinct()));
        reply=await Ask("stop watching");int stoppedAt=Feature.Reads;await Task.Delay(400);
        Expect(reply=="I stopped watching the screen." && watches.Count==0 && Feature.Reads==stoppedAt,"stop watching",reply);
        Expect(tray.Text=="Godview" && watchMenu is {Available:false} && OwnAffinity()==0,"tray is back",tray.Text);
        Expect(Feature.Balloons.Count==0,"nothing was reported",string.Join(" / ",Feature.Balloons));

        // A running task and standby.
        ClearWatch();Feature.Reader=(_,_)=>Task.FromResult<bool?>(false);
        await Ask("tell me when Alpha appears, check every 15 seconds");await Until(()=>Feature.Reads>0);
        Script("scroll|down","wait");await Ask(SafeTask,false);await Until(()=>Acts()!="");await Task.Delay(120);
        int during=Feature.Reads;await Task.Delay(500);
        Expect(session!=null && Feature.Reads==during,"waits while a task runs",Feature.Reads-during);
        EndTurn();await Until(()=>Feature.Reads>during);Expect(Feature.Reads>during,"continues after the task");
        standby=true;await Task.Delay(100);during=Feature.Reads;await Task.Delay(400);
        Expect(Feature.Reads==during,"waits in standby",Feature.Reads-during);standby=false;
        // A task that starts during a reading: that reading is not used.
        var gate=new TaskCompletionSource<bool?>();Feature.Reader=(_,_)=>gate.Task;during=Feature.Reads;
        await Until(()=>Feature.Reads>during);Script("wait");await Ask(SafeTask,false);await Task.Delay(100);
        gate.SetResult(true);await Task.Delay(150);
        Expect(session!=null && Feature.Balloons.Count==0,"does not interrupt a task that started meanwhile",string.Join(" / ",Feature.Balloons));
        Feature.Reader=(_,_)=>Task.FromResult<bool?>(false);EndTurn();
        // Stop in the tray.
        TaskAction("--stop");Expect(watches.Count==0,"Stop in the tray also ends watches",watches.Count);StopWatches();

        // Failures and expiry.
        ClearWatch();Feature.Reader=(_,_)=>throw new System.ComponentModel.Win32Exception(5);
        await Ask("tell me when Alpha appears, check every 15 seconds");
        await Until(()=>Feature.Balloons.Count>0);
        Expect(Feature.Balloons.SequenceEqual(["I can’t read the screen right now. I’ll keep trying."]) && watches.Count==1 && OwnAffinity()==0,"failure is told once and retried",string.Join(" / ",Feature.Balloons));
        Feature.Ahead+=TimeSpan.FromMinutes(1);
        Feature.Reader=(_,_)=>Task.FromResult<bool?>(true);// The message comes a moment after the watch ends, because Godview first looks whether a call is on.
        await Until(()=>watches.Count==0 && Feature.Balloons.Count>1);
        Expect(watches.Count==0 && Feature.Balloons.Last()=="“Alpha” is already on your screen.","found after failures",string.Join(" / ",Feature.Balloons));
        ClearWatch();Feature.Ahead+=TimeSpan.FromMinutes(1);
        // A reader that never answers is given up and cannot leave the window hidden.
        Feature.Reader=(_,_)=>new TaskCompletionSource<bool?>().Task;
        await Ask("tell me when Alpha appears");await Until(()=>Feature.Reads>0);
        await Until(()=>OwnAffinity()==0,9500);Expect(OwnAffinity()==0 && watches.Count==1,"a stuck reader does not leave the window hidden",OwnAffinity());
        Feature.Reader=(_,_)=>Task.FromResult<bool?>(false);await Task.Delay(100);
        Feature.Ahead+=TimeSpan.FromHours(4);await Until(()=>watches.Count==0 && Feature.Balloons.Count>0);
        Expect(Feature.Balloons.LastOrDefault()=="I stopped watching for “Alpha” after 4 hours.","expiry",string.Join(" / ",Feature.Balloons));
        reply=await Ask("tell me when Alpha appears and then click it");
        Expect(watches.Count==0 && !reply.StartsWith("I’ll check"),"a watch that would act is not started",reply);
        Expect(Acts()=="","watches never acted",Acts());
        // Existing requests keep their meaning.
        Feature.Route="{\"kind\":\"chat\",\"value\":\"\"}";
        foreach(string text in new[]{"stop watching","check my screen for errors"}){
            reply=await Ask(text);Expect(watches.Count==0 && reply=="Answer.","unchanged: "+text,reply);StopWatches();
        }
    }
    async Task WatchClose(){
        Feature.Reader=async (_,ct)=>{await Task.Delay(300,ct);return true;};
        await Ask("Tell me when Done appears");await Until(()=>Feature.Reading>0);
        Expect(Feature.Reading==1 && OwnAffinity()==0x11,"closing during a reading",OwnAffinity());
    }

    // Hold to talk.
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
    void PressKey(){Feature.Held=true;PostMessage(handle,0x312,3,0);}
    async Task HoldPhase(){
        Expect(Feature.Hotkeys.TryGetValue(3,out var key) && key==(0x4003u,0x48u) && Feature.Hotkeys[1]==(0x4003u,0x4Fu),"Ctrl+Alt+H beside Ctrl+Alt+O",string.Join(", ",Feature.Hotkeys));
        Expect(tray!.ContextMenuStrip!.Items.Cast<System.Windows.Forms.ToolStripItem>().Any(i=>i.Text=="Hold Ctrl + Alt + H to talk"),"tray names the key");
        Feature.Route="{\"kind\":\"chat\",\"value\":\"\"}";
        // Speech, two seconds of silence, speech again.
        int PerSecond=1000/32,sent=0;
        Feature.Speaking=n=>{sent=n;return n<PerSecond || n>PerSecond*3 && n<PerSecond*4;};
        Feature.Words="what is a heron";
        Hide();
        long pressedAt=Now;PressKey();
        Expect(await Until(()=>FakeMic.Open==1),"pressing opens the microphone",FakeMic.Open);
        Expect(IsVisible && hold.Active && !Live,"the window shows without live voice",$"{IsVisible} {hold.Active} {Live}");
        await Until(()=>sent>PerSecond*5);
        await Until(()=>Now-pressedAt>300); // The fake microphone is fast. A press under 250 ms counts as a slip.
        Expect(FakeMic.Open==1 && sent>PerSecond*5,"a two second pause does not end it",sent);
        // The same press repeated.
        PostMessage(handle,0x312,3,0);await Task.Delay(60);Expect(FakeMic.Starts==1 && FakeMic.Open==1,"a repeated message changes nothing",FakeMic.Starts);
        Feature.Held=false;
        Expect(await Until(()=>FakeMic.Open==0,600),"release closes the microphone",FakeMic.Open);
        await Until(()=>session==null);
        Expect(Question.Text=="what is a heron" && Feature.LastSamples>16000*3.8,"the whole sentence arrives",Question.Text+" "+Feature.LastSamples);
        Expect(!voice.Held && !hold.Active && !holdTimer.IsEnabled,"nothing is left held");
        // Without holding, the pause ends capture as before.
        FakeMic.Starts=0;sent=0;Run(null);await Until(()=>FakeMic.Starts==1);await Until(()=>FakeMic.Open==0);
        Expect(sent<PerSecond*3,"ordinary talk still ends at a pause",sent);await Until(()=>session==null);

        async Task Quiet(string name,int starts=-1){
            Expect(await Until(()=>FakeMic.Open==0 && session==null,900),name,$"open={FakeMic.Open} session={session!=null}");
            await Task.Delay(500);
            Expect(FakeMic.Open==0 && (starts<0 || FakeMic.Starts==starts) && !voice.Held && !hold.Active,name+" and it stays closed",$"open={FakeMic.Open} starts={FakeMic.Starts}");
        }
        // Silence from here on, so nothing but the release can close it soon.
        Feature.Speaking=_=>false;Question.Text="before";
        PressKey();await Task.Delay(90);Feature.Held=false;await Quiet("a slip closes the microphone");
        Expect(Question.Text=="before","a slip sends nothing",Question.Text);
        // Already released when the message arrives.
        Feature.Held=false;PostMessage(handle,0x312,3,0);await Task.Delay(60);await Quiet("a press released before it is handled");

        // The device is slow to resolve: released before recording starts.
        FakeMic.Starts=0;voice.ResolveDevice=(input,index)=>{System.Threading.Thread.Sleep(600);return index;};
        PressKey();await Task.Delay(350);Feature.Held=false;await Task.Delay(100);await Quiet("release before capture starts",0);
        voice.ResolveDevice=null;

        // An earlier recording is still being recognised and holds the audio gate.
        FakeMic.Starts=0;Feature.Speaking=n=>n<40;Feature.DecodeGate=new(TaskCreationOptions.RunContinuationsAsynchronously);Feature.LastSamples=0;
        PressKey();await Until(()=>FakeMic.Open==1);await Task.Delay(350);Feature.Held=false;
        await Until(()=>Feature.LastSamples>0);
        Expect(FakeMic.Open==0,"the first recording is closed while it is recognised");
        Cancel(this,new());await Until(()=>session==null);
        Feature.Speaking=_=>false;
        PressKey();await Until(()=>hold.Active);await Task.Delay(400);Feature.Held=false;await Task.Delay(80);
        Feature.DecodeGate.SetResult();Feature.DecodeGate=null;
        await Quiet("release while an earlier recording is recognised",1);

        // The same, but the state on screen changed first, so the key no longer owns the turn.
        FakeMic.Starts=0;Feature.Speaking=n=>n<40;Feature.DecodeGate=new(TaskCreationOptions.RunContinuationsAsynchronously);Feature.LastSamples=0;
        PressKey();await Until(()=>FakeMic.Open==1);await Task.Delay(350);Feature.Held=false;await Until(()=>Feature.LastSamples>0);
        Cancel(this,new());await Until(()=>session==null);Feature.Speaking=_=>false;
        PressKey();await Until(()=>hold.Active);State(2,"Working");await Task.Delay(300);Feature.Held=false;await Task.Delay(60);
        Feature.DecodeGate.SetResult();Feature.DecodeGate=null;
        await Quiet("release while waiting after the state changed",1);

        // The thirty second limit.
        FakeMic.Starts=0;Feature.LastSamples=0;Feature.Speaking=_=>true;
        PressKey();await Until(()=>Feature.LastSamples>0,20000);
        Expect(Feature.LastSamples>=16000*29 && FakeMic.Open==0,"thirty seconds ends it",Feature.LastSamples);
        await Until(()=>session==null);await Task.Delay(100);
        Expect(!hold.Active && FakeMic.Starts==1 && FakeMic.Open==0,"holding on does not start again",FakeMic.Starts);
        Feature.Held=false;await Task.Delay(80);await Quiet("release after the limit",1);

        // Not allowed.
        Feature.Speaking=_=>false;
        async Task Refused(string name,string caption){
            FakeMic.Starts=0;PressKey();await Task.Delay(150);
            Expect(FakeMic.Starts==0 && !hold.Active && !voice.Held && (caption=="" || PillText.Text==caption),name,PillText.Text);
            Feature.Held=false;await Task.Delay(40);
        }
        using(var mic=new CancellationTokenSource()){live=mic;await Refused("live voice on","Live voice is already listening.");Expect(live==mic && !mic.IsCancellationRequested,"live voice is untouched");live=null;}
        Feature.Route="{\"kind\":\"control\",\"value\":\"\"}";
        Script("wait");Run(SafeTask);await Until(()=>Feature.Plan.Count==0);var running=session;
        await Refused("a task is running","Finish or stop the current task first.");
        Expect(session==running && running!=null,"the task keeps running");EndTurn();await Task.Delay(50);
        Options.Visibility=Visibility.Visible;FakeMic.Starts=0;PressKey();await Until(()=>FakeMic.Open==1);
        Expect(FakeMic.Starts==1 && hold.Active,"open settings do not block the key",PillText.Text);
        Feature.Held=false;await Quiet("release with settings open");Options.Visibility=Visibility.Collapsed;
        modal=true;await Refused("a dialog is open","Close the open GODVIEW window first.");modal=false;

        // Live voice is the usual choice: holding must not turn it on.
        Follow.IsChecked=true;FakeMic.Starts=0;PressKey();await Until(()=>FakeMic.Open==1);
        Expect(!Live && FakeMic.Open==1,"holding never starts live voice",Live);await Task.Delay(300);Feature.Held=false;await Quiet("release with live voice preferred",1);Follow.IsChecked=false;
        // Another request replaces the recording while the key is down.
        PressKey();await Until(()=>FakeMic.Open==1);Feature.Route="{\"kind\":\"chat\",\"value\":\"\"}";Run("what is a stork");
        Expect(await Until(()=>FakeMic.Open==0,900),"typing a request closes the microphone",FakeMic.Open);Feature.Held=false;await Quiet("release after another request");
        // Something else changes the state on screen while the key is down.
        FakeMic.Starts=0;PressKey();await Until(()=>FakeMic.Open==1);State(2,"Working");await Task.Delay(300);Feature.Held=false;await Quiet("release after the state changed");
        // The main shortcut also ends it.
        PressKey();await Until(()=>FakeMic.Open==1);PostMessage(handle,0x312,1,0);
        Expect(await Until(()=>FakeMic.Open==0,900),"the main shortcut finishes it",FakeMic.Open);Feature.Held=false;await Quiet("release after the main shortcut");
    }
    async Task HoldFallback(){
        Expect(Feature.Hotkeys.TryGetValue(3,out var key) && key==(0x4003u,0x59u),"Ctrl+Alt+Y when H is taken",string.Join(", ",Feature.Hotkeys));
        Feature.Speaking=_=>false;
        PressKey();Expect(await Until(()=>FakeMic.Open==1),"the fallback opens it");await Task.Delay(300);Feature.Held=false;
        Expect(await Until(()=>FakeMic.Open==0,600),"and closes it");await Until(()=>session==null);
    }
    async Task HoldClose(){
        Feature.Speaking=_=>true;PressKey();
        Expect(await Until(()=>FakeMic.Open==1),"closing while held");
    }
}
