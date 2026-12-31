// Stand-ins for the parts of the app around JobTurn.cs. JobTurn.cs itself is the real file.
#pragma warning disable CS0649,CS0169,CS0414
using DrewOrbit;

namespace System.Windows.Threading{
    public sealed class DispatcherTimer{public TimeSpan Interval;public event EventHandler? Tick;public bool On;public void Start()=>On=true;public void Stop()=>On=false;public void Fire(){if(On)Tick?.Invoke(this,EventArgs.Empty);}}
}
namespace DrewOrbit{
    enum DataProtectionScope{CurrentUser}
    static class ProtectedData{
        public static byte[] Protect(byte[] d,byte[]? e,DataProtectionScope s)=>d.Select(b=>(byte)(b^90)).ToArray();
        public static byte[] Unprotect(byte[] d,byte[]? e,DataProtectionScope s)=>Protect(d,e,s);
    }
    static class Actions{internal static string CommandText(string t)=>System.Text.RegularExpressions.Regex.Replace(t.Trim(),@"(?i)^(?:please|okay,?) (?=.)","");}
    static class SpokenRepair{internal static string Unquote(string t)=>t.Trim('“','”','"');}
    sealed class WindowsControl{internal static bool OnlyAsks(string c)=>false;internal static bool Unclear(string c)=>false;internal static bool? YesNo(string c)=>c.ToLowerInvariant().Trim('.','!') switch{"yes" or "yeah" or "do it" or "sure"=>true,"no" or "nope" or "no thanks"=>false,_=>null};}
    static class NewParts{internal static bool Jobs=true,Routines=true,Watch=true;}
    static class WindowsSettings{internal sealed class Page;internal static string RequestWords(string t)=>Words(t);internal static string Words(string t)=>System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();}
    static class DirectTurns{internal static Func<string,string?>? StampOf;internal static List<JobReport> Done=new();internal static void Finish(JobReport r)=>Done.Add(r);internal static Task<T> Sta<T>(Func<T> f)=>Task.Run(f);}
    // Real folders on this computer, with a selection that the test chooses.
    sealed class Shelf:IExplorer{
        internal List<ExplorerView> Open=new();
        public ExplorerView[] Views()=>Open.ToArray();public string[] Order(ExplorerView v)=>[];public string? Sort(ExplorerView v,string c,bool d)=>null;public string? Show(ExplorerView v,string h)=>null;
        public void Mark(ExplorerView v,string p,bool on,bool c){}public void Clear(ExplorerView v){}public string Recycle(string p){File.Delete(p);return "";}public string? Place(string n)=>null;
    }
    static class UndoLog{internal static void Begin(string t){}}
    sealed class Box{public bool? IsChecked=true;}
    sealed class Label{public string Text="";}
    sealed class Ball{public double Input;}
    sealed class Speaker{public List<string> Said=new();public Task SpeakAsync(string t,Action<double> v,CancellationToken c){Said.Add(t);return Task.CompletedTask;}}
    sealed class Queue{public void BeginInvoke(Action a)=>a();}
    sealed class JobWatch(Action changed){
        internal static Func<JobRecorder.Draft> Next=()=>throw new Exception("no draft");
        internal static JobWatch? Last;
        internal int Count=3;internal string State="Watching";internal bool Looking=true,Full,Ended;
        internal static bool Refuse;
        internal static JobWatch Make(Action a)=>Refuse?throw new InvalidOperationException("no mouse"):Last=new(a);
        internal void Away(bool on){State=on?"Not looking":"Watching";changed();}
        internal JobRecorder.Draft Finish(){Ended=true;return Next();}
    }
    sealed class JobSign{
        internal static JobSign? Last;internal readonly Action Done,Discard,Look;internal bool InSight,Closed;internal string Shown="";
        internal JobSign(Action done,Action discard,Action look){(Done,Discard,Look)=(done,discard,look);Last=this;}
        internal void Show()=>InSight=true;internal void Close(){InSight=false;Closed=true;}internal void Say(string s,int n,bool l)=>Shown=s+n;internal void Follow(){}
    }
    sealed class JobNameWindow(string q,Func<string,string?> save,Action closed){
        internal static JobNameWindow? Last;internal bool Open;internal string? Problem;internal string Question=q;
        internal void Show(){Open=true;Last=this;}
        internal void Save(string n){Problem=save(n);if(Problem==null)Close();}
        internal void Close(){if(!Open)return;Open=false;closed();}
    }
    sealed class JobsWindow(JobStore store){internal event EventHandler? Closed;internal static Guid Chosen;internal JobStore Store=store;internal void Show(){}internal void Select(Guid g)=>Chosen=g;internal void Activate(){}internal void Shut()=>Closed?.Invoke(this,EventArgs.Empty);}
    sealed class JobHands:IJobWorld{
        internal static readonly List<string> Did=new();
        internal static Func<ShownStep,bool> Risky=_=>false;internal static Func<ShownStep,JobFound> See=s=>new(JobSight.One,s.Name,s.On,Fields!.GetValueOrDefault(s.Name,""));
        internal static readonly Dictionary<string,string> Fields=new();
        internal static bool Taken;
        internal static Task<JobHands> Start(Popup p,IntPtr last,Func<CancellationToken,Task> a,Action b,CancellationToken t)=>Task.FromResult(new JobHands());
        public bool Sent{get;private set;}public uint Clip=>1;
        public Task Hold(CancellationToken t){t.ThrowIfCancellationRequested();if(Taken){Taken=false;throw new InputTakeoverException("You took over.");}return Task.CompletedTask;}
        internal static JobWindow Window;public Task<JobWindow> Bring(ShownStep s,CancellationToken t)=>Task.FromResult(Window);
        public Task<JobFound> Find(ShownStep s,CancellationToken t)=>Task.FromResult(See(s));
        public bool Asks(ShownStep s,string l)=>Risky(s);
        public Task Act(ShownStep s,JobFound f,string? w,CancellationToken t){Did.Add(s.Do+" "+s.Name+(w==null?"":"="+w));if(w!=null)Fields[s.Name]=w;Sent=true;return Task.CompletedTask;}
        public Task Wait(int ms,CancellationToken t)=>Task.CompletedTask;
        internal static bool Way;internal static int Peeks;internal static async Task<bool> Clear(ShownStep s){Peeks++;await Task.Yield();return Way;}
        internal static IExplorer? Files;
        public Task<(string? Why,string Path)> File(FileStep f,string path,string? name,CancellationToken t)=>JobFileWork.Do(Files!,f,path,name,()=>t.ThrowIfCancellationRequested());
        public string? FileId(string path)=>null;public string? FileNow(string id)=>null;
    }
    static class AppWindows{internal static readonly Dictionary<string,string[]> Programs=new(){["chrome"]=["chrome"]};}
    static class Apps{internal static HashSet<string> All=new(["obs","discord","spotify"]);internal static bool Has(string n)=>All.Contains(n.ToLowerInvariant());}
    static class Desktop{
        // The person's own mouse and keyboard. Moves changes with every movement.
        internal static int Moves;internal static uint Still=60000;internal sealed record Activity(int Moved){internal uint At=>unchecked((uint)Environment.TickCount-Still);internal bool SameInput(Activity a)=>Moved==a.Moved;}internal static Activity Measure()=>new(Moves);internal static bool InputHeld()=>false;
        internal sealed record NamedWindow(string Kind,string App,string? Display=null);
        internal sealed record FoundWindow(nint Handle);
        internal static readonly HashSet<string> Open=new();
        internal static NamedWindow? NamedWindowGoal(string q)=>System.Text.RegularExpressions.Regex.Match(q,@"(?i)^(put|close|maximize) (.+?)(?: on the (left|right) screen)?$") is {Success:true} m && (m.Groups[1].Value.ToLowerInvariant()!="put" || m.Groups[3].Success)?new(m.Groups[1].Value.ToLowerInvariant() is "close"?"close":"move",m.Groups[2].Value.ToLowerInvariant()):null;
        internal static (FoundWindow? Window,string? Missing)? FindNamed(NamedWindow w)=>Apps.Has(w.App)?Open.Contains(w.App)?(new(1),null):(null,"not open"):null;
    }
    public partial class Popup{
        static void DropThinking(){} // Nothing is asked ahead here.
        internal Label Answer=new();internal int mode;CancellationTokenSource? session;bool WindowsQuestionOpen=>windowsOpen!=nothingOpen && Now<windowsOpenUntil;
        internal static int Speed;readonly System.Diagnostics.Stopwatch run=System.Diagnostics.Stopwatch.StartNew();
        // What the rest of the app does with a step.
        internal readonly List<string> Did=new();internal Func<string,string> World=s=>s.StartsWith("close")?"?Close "+s[6..]+"?":"Done.";internal Action<string>? During;
        sealed record DelayedAct(string? Question,Func<string,IntPtr,CancellationToken,Task<string>>? Do);
        Task<DelayedAct?> ReadDelayed(string s,CancellationToken t){
            var m=System.Text.RegularExpressions.Regex.Match(s,@"(?i)^(?:open (?<app>\w+)|set the volume to (?<n>\d+)|play music)$");
            return Task.FromResult(!m.Success || m.Groups["app"].Success && !Apps.Has(m.Groups["app"].Value) && m.Groups["app"].Value!="YouTube"?null:
                new DelayedAct(m.Groups["n"].Success && int.Parse(m.Groups["n"].Value)>=80?"Loud?":null,m.Groups["n"].Success?(q,_,_)=>Task.FromResult("Volume "+m.Groups["n"].Value+"%."):null));
        }
        // The way for a window by name. Used says for which words.
        internal readonly List<string> Named=new();Task<string?> NamedWindowTurn(string s,IntPtr t,CancellationToken c){Named.Add(s);return Task.FromResult<string?>("Maximized it.");}
        void RunWaiting(string s,DelayedAct a){if(a.Do!=null)_=a.Do(s,0,default);Run(s);}
        async void Run(string s){
            var own=session=new();await Task.Delay(5);
            Did.Add(s);During?.Invoke(s);if(session!=own)return;
            if(s.StartsWith("open ") && World(s)=="Done.")Desktop.Open.Add(s[5..].ToLowerInvariant());
            string a=World(s);
            if(a[0]=='?'){a=a[1..];Ask(new(null,0,null,true),45);}
            Answer.Text=a;Threads.Add(a);session=null;
        }
        Task FinishWithSpeech(CancellationTokenSource s){if(session==s)session=null;return Task.CompletedTask;}
        internal void TakeOver(){routineTakeover=true;Answer.Text="You moved the mouse, so I stopped.";session=null;}
        // An answer to the open question.
        internal void Say(string answer){routineReply=!answer.StartsWith("Okay.");windowsOpen=nothingOpen;Answer.Text=answer;}
        internal bool Going=>routine!=null;internal bool Quiet=>RoutineQuiet;
        internal async Task<string> End(){for(int i=0,quiet=0;i<800 && quiet<5;i++){quiet=routine!=null || session!=null?0:quiet+1;await Task.Delay(10);}return Threads.Count>0?Threads[^1]:"";}
        internal static string Folder="";
        internal Box Navigate=new(),Speak=new();internal Shelf explorer=new();internal Label Question=new();internal Ball Orb=new(),SmallOrb=new();internal Speaker voice=new();internal Queue Dispatcher=new();
        internal bool modal;internal Shelf0 Options=new();internal sealed class Shelf0{internal bool IsVisible;}
        internal bool Awake=>jobWake?.On==true;internal async Task Wake(){for(int i=0;i<3;i++){jobWake?.Fire();await Task.Delay(5);}}
        internal bool Live,cancelKey;internal IntPtr handle,previous;internal List<int> pendingTurns=new();internal int speakerPending;internal string heard="",echo="";internal long echoEnd;
        internal bool IsVisible=true;DateTime hidden;void Hide()=>IsVisible=false;void ShowBar()=>IsVisible=true;
        internal long Clock;long Now=>Clock+run.ElapsedMilliseconds*Speed;
        internal List<string> Captions=new(),Threads=new(),Flows=new(),Reviews=new();
        internal bool Allow=true;
        sealed record WindowsOpen(WindowsControl? Ask,IntPtr Window,WindowsSettings.Page[]? Pages,bool Fix,JobOpen? Job=null,bool Click=false);
        static readonly WindowsOpen nothingOpen=new(null,0,null,false);
        WindowsOpen windowsOpen=nothingOpen;long windowsOpenUntil;
        void DropWindowsQuestion()=>windowsOpen=nothingOpen;string ReplyTo(WindowsOpen open,string cmd)=>cmd;long expires=0;void ResetTurns()=>DropWindowsQuestion();void EndTurn(){session?.Cancel();session=null;}
        partial void AsksAboutRoutine(ref bool asks);partial void StopsRoutine(string words,ref bool stopped);partial void RoutineTakenBack();
        void Ask(WindowsOpen open,int seconds){windowsOpen=open;windowsOpenUntil=Now+seconds*1000;}
        static bool StorageProblem(Exception ex)=>ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException;
        static bool StopWords(string t)=>t.ToLowerInvariant() is "stop" or "cancel" or "never mind";
        static bool KnownAction(string t)=>t.ToLowerInvariant() is "open chrome";
        void Thread(string q,string a)=>Threads.Add(a);void Attach(int k){}void Caption(string t)=>Captions.Add(t);void State(int n,string? l=null){}void FollowWords(string t){}void Flow(int i,string t)=>Flows.Add(t);
        static bool RegisterHotKey(IntPtr h,int i,uint m,uint k)=>true;
        Task TaskCheckpoint(CancellationToken t)=>Task.CompletedTask;void RequireReadyToDispatch(){}
        Task Review(string q,string text,string button,CancellationToken t,bool click=false){
            if(!click && Navigate.IsChecked==true)throw new Exception("Review with automatic actions on");
            Reviews.Add(button+": "+text);if(!Allow)throw new OperationCanceledException();return Task.CompletedTask;
        }
        async Task<string?> WindowsTurn(string q,IntPtr target,WindowsOpen open,CancellationToken token){
            if(jobTurn && await JobAnswer(q,open.Job,token) is string job)return job;
            return null;
        }
        internal const string OnlyPage="only the page asked";internal object? interruptedTask;
        // The same order as Run. The answer is what is shown, or null when the request goes on.
        internal async Task<string?> Turn(string q,bool click=false){
            var asked=(Now<windowsOpenUntil?windowsOpen:nothingOpen) with{Click=click};windowsOpen=nothingOpen;
            bool first=JobHearsFirst(asked,CancellationToken.None);
            if(!first && PageSays.Remark(q)!=null)return OnlyPage;
            if(await JobTurn(q,0,asked,CancellationToken.None) is string reply){await SayJob(q,reply,CancellationToken.None);return reply;}
            if(first && PageSays.Remark(q)!=null)return OnlyPage;
            if(StopWords(q))ForgetAll();
            if(await WindowsTurn(q,0,asked,CancellationToken.None)!=null)throw new Exception("a job was answered on the ordinary route");
            return null;
        }
        internal void ForgetAll(){windowsOpen=nothingOpen;ForgetJobs();}
        internal bool Listening=>JobListening;internal string Waiting=>windowsOpen.Job is {} j?j.Kind+(j.Kind==JobQuestion.Run?" "+j.Why:""):"";
        internal void Tick()=>jobClock?.Fire();internal JobStore Store=>jobs;internal bool Watching=>jobWatch!=null;
    }
}

// The number of each file, as Windows would keep it. The test moves the files itself.
sealed class Sight:DrewOrbit.IFileSight{
    readonly Dictionary<string,string> at=new();int next;
    internal void Add(params string[] paths){foreach(string p in paths)at[p]="id"+ ++next;}
    internal void Move(string from,string to){if(File.Exists(from))File.Move(from,to);string id=at[from];at.Remove(from);at[to]=id;}
    public string? Id(string p)=>at.GetValueOrDefault(p);
    public string? Where(string id)=>at.FirstOrDefault(x=>x.Value==id).Key;
}
