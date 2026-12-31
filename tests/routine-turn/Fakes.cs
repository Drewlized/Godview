// Stand-ins for the parts of the app around RoutineTurn.cs, JobTurn.cs and SpeechCompletion.cs, which are the real files.
// Run, the open question and the end of a turn follow the order of the real Popup.Run.
#pragma warning disable CS0649,CS0169,CS0414,CS8321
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
    sealed class WindowsControl{internal static bool OnlyAsks(string c)=>false;internal static bool Unclear(string c)=>WindowsSettings.Words(c) is "okay" or "ok" or "alright";
        internal static bool? YesNo(string c)=>WindowsSettings.Words(c) switch{"yes" or "yeah" or "yep" or "sure" or "yes please" or "yes do it" or "do it" or "go ahead" or "confirm"=>true,"no" or "nope" or "nah" or "no thanks" or "not now" or "leave it" or "skip" or "skip it" or "skip that"=>false,_=>null};}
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
    sealed class Speaker{public string Language="en";public List<string> Said=new();public Task SpeakAsync(string t,Action<double> v,CancellationToken c){Said.Add(t);return Task.CompletedTask;}}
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
        internal static Task<bool> Clear(ShownStep s)=>Task.FromResult(false);
        internal static readonly List<string> Did=new();
        internal static Func<ShownStep,bool> Risky=_=>false;internal static Func<ShownStep,JobFound> See=s=>new(JobSight.One,s.Name,s.On,Fields!.GetValueOrDefault(s.Name,""));
        internal static readonly Dictionary<string,string> Fields=new();
        internal static bool Taken;
        internal static Task<JobHands> Start(Popup p,IntPtr last,Func<CancellationToken,Task> a,Action b,CancellationToken t)=>Task.FromResult(new JobHands());
        public bool Sent{get;private set;}public uint Clip=>1;
        public Task Hold(CancellationToken t){t.ThrowIfCancellationRequested();if(Taken){Taken=false;throw new InputTakeoverException("You took over.");}return Task.CompletedTask;}
        public Task<JobWindow> Bring(ShownStep s,CancellationToken t)=>Task.FromResult(JobWindow.Ready);
        public Task<JobFound> Find(ShownStep s,CancellationToken t)=>Task.FromResult(See(s));
        public bool Asks(ShownStep s,string l)=>Risky(s);
        public Task Act(ShownStep s,JobFound f,string? w,CancellationToken t){Did.Add(s.Do+" "+s.Name+(w==null?"":"="+w));if(w!=null)Fields[s.Name]=w;Sent=true;return Task.CompletedTask;}
        public Task Wait(int ms,CancellationToken t)=>Task.CompletedTask;
        internal static IExplorer? Files;
        public Task<(string? Why,string Path)> File(FileStep f,string path,string? name,CancellationToken t)=>JobFileWork.Do(Files!,f,path,name,()=>t.ThrowIfCancellationRequested());
        public string? FileId(string path)=>null;public string? FileNow(string id)=>null;
    }
    static class AppWindows{internal static readonly Dictionary<string,string[]> Programs=new(){["chrome"]=["chrome"]};}
    static class Apps{internal static HashSet<string> All=new(["obs","discord","spotify"]);internal static bool Has(string n)=>All.Contains(n.ToLowerInvariant());}
    public static partial class Desktop{
        internal static bool NeedsControlIdentity(string w)=>false;static ControlIdentity? ReadControl(Pointing p)=>null;internal static Pointing? PointNow()=>null;internal static bool RequiresQueuePoint(string w)=>false;
        // The person's own mouse and keyboard. Moves changes with every movement.
        internal static int Moves;internal static bool Held;internal sealed record Activity(int Moved){internal uint At=>unchecked((uint)Environment.TickCount-60000);internal bool SameInput(Activity a)=>Moved==a.Moved;}internal static Activity Measure()=>new(Moves);internal static bool InputHeld()=>Held;
        internal sealed record NamedWindow(string Kind,string App,string? Display=null);
        internal sealed record FoundWindow(nint Handle);
        internal static readonly HashSet<string> Open=new();
        internal static NamedWindow? NamedWindowGoal(string q)=>System.Text.RegularExpressions.Regex.Match(q,@"(?i)^(put|close|maximize) (.+?)(?: on the (left|right) screen)?$") is {Success:true} m && (m.Groups[1].Value.ToLowerInvariant()!="put" || m.Groups[3].Success)?new(m.Groups[1].Value.ToLowerInvariant() is "close"?"close":"move",m.Groups[2].Value.ToLowerInvariant()):null;
        internal static (FoundWindow? Window,string? Missing)? FindNamed(NamedWindow w)=>Apps.Has(w.App)?Open.Contains(w.App)?(new(1),null):(null,"not open"):null;
    }
    public partial class Popup{
        static bool EndsLiveMode(string words)=>false; // Live mode has its own test.
        object? interruptedTask; // A task of the AI model that was interrupted. These tests have none.
        // --- What the rest of the app does with a request. "?" asks, "#" shows a card with a button.
        internal readonly List<string> Did=new();internal Func<string,string> World=Usual;internal Action<string>? During;internal int StepMs=5;string asking="";
        internal static string Usual(string s)=>s.StartsWith("close ")?"?Close "+s[6..]+"?":s.StartsWith("open ")?"Opening "+s[5..]+".":s.StartsWith("set the volume to ")?"System volume is "+s[18..]+"%.":s.StartsWith("put ")?"Moved to display 1.":s.StartsWith("start the ") || s.StartsWith("resume the ")?"Playing in Spotify.":"Here is the answer to “"+s+"”.";
        sealed record DelayedAct(string? Question,Func<string,IntPtr,CancellationToken,Task<string>>? Do);
        Task<DelayedAct?> ReadDelayed(string s,CancellationToken t){
            var m=System.Text.RegularExpressions.Regex.Match(s,@"(?i)^(?:open (?<app>\w+)|set the volume to (?<n>\d+)|(?:resume|start) the (?:video|playlist|music)|pause)$");
            return Task.FromResult(!m.Success || m.Groups["app"].Success && !Apps.Has(m.Groups["app"].Value)?null:new DelayedAct(null,null));
        }
        // The way for a window by name. Used says for which words.
        internal readonly List<string> Named=new();Task<string?> NamedWindowTurn(string s,IntPtr t,CancellationToken c){Named.Add(s);return Task.FromResult<string?>("Maximized it.");}
        void RunWaiting(string s,DelayedAct a){if(a.Do!=null)_=a.Do(s,0,default);Run(s);}
        async void Run(string text,bool fromMic=false,Desktop.Pointing? point=null,int turn=0){
            var asked=TakeWindowsTurn() with{Click=fromMic && clickTurns.Remove(turn)};
            if(!fromMic && turn==0)ResetTurns();
            EndTurn();
            using var current=new CancellationTokenSource();
            session=current;mode=2;var token=current.Token;
            try{
                if(await JobTurn(text,0,asked,token) is string reply){await SayJob(text,reply,token);return;}
                if(StopWords(text)){Cancel(this,this);return;}
                await Task.Delay(StepMs,token);
                string a;
                if(asked.Fix && WindowsControl.Unclear(text)){Ask(asked with{Click=false},45);a="Close it?";}
                else if(asked.Fix && WindowsControl.YesNo(text) is bool yes){Did.Add((yes?"yes: ":"no: ")+asking);a=yes?"Closed "+asking[6..]+".":"Okay. I left it open.";}
                else{
                    Did.Add(text);During?.Invoke(text);token.ThrowIfCancellationRequested();
                    a=World(text);
                    if(a[0]=='#'){Answer.Text=a;await Card(token);a="Opening "+a[1..]+".";}
                    if(a.StartsWith("Opening "))Desktop.Open.Add(a[8..^1].ToLowerInvariant());
                    if(a[0]=='?'){a=a[1..];asking=text;Ask(new(null,0,null,true),45);}
                    if(a[0]=='!')throw new InputTakeoverException(a[1..]);
                }
                Thread(text,a);
            }catch(Exception) when(token.IsCancellationRequested){routineCut=true;}
            catch(InputTakeoverException ex){if(!EndForTakeover(current))return;routineTakeover=true;Thread(text,ex.Message);}
            finally{if(session==current)await FinishWithSpeech(current);}
        }
        TaskCompletionSource? consent;
        async Task Card(CancellationToken token){mode=4;expires=Now+45000;consent=new(TaskCreationOptions.RunContinuationsAsynchronously);await consent.Task.WaitAsync(token);token.ThrowIfCancellationRequested();mode=2;}
        internal void Accept()=>consent?.TrySetResult();internal void Refuse()=>EndTurn();internal bool CardOpen=>mode==4;
        internal void Expire(){Clock+=46000;EndTurn();Caption("Review expired. Ask again.");}
        async Task Review(string q,string text,string button,CancellationToken t,bool click=false){Reviews.Add(button+": "+text);Answer.Text=text;await Card(t);}

        // --- The person
        int said;
        internal void Say(string words,bool overSound=false){said++;if(overSound)clickTurns.Add(said);SubmitSpeech(words,null,said);}
        internal void Type(string words){if(session!=null)SubmitSpeech(words,null,-(++said));else Run(words);}
        internal async Task<string> Ask(string words,bool spoken=true){int n=Threads.Count;if(spoken)Say(words);else Type(words);await Until(()=>Threads.Count>n && session==null);return Threads.Count>n?Threads[^1]:"";}
        internal static async Task<bool> Until(Func<bool> f,int ms=4000){for(int i=0;i<ms/10 && !f();i++)await Task.Delay(10);return f();}
        internal async Task End(){int quiet=0;await Until(()=>(quiet=routine!=null || session!=null?0:quiet+1)>8,12000);}
        internal string Open=>WindowsQuestionOpen?windowsOpen.Job is {} j?j.Kind+(j.Kind==JobQuestion.Run?" "+j.Why:""):asking:"";
        internal bool Going=>routine!=null;internal JobStore Store=>jobs;

        // --- The parts of Popup that these files use
        internal Label Answer=new(),Question=new();internal int mode;CancellationTokenSource? session;
        internal static int Speed=1;readonly System.Diagnostics.Stopwatch run=System.Diagnostics.Stopwatch.StartNew();internal long Clock;long Now=>Clock+run.ElapsedMilliseconds*Speed;
        long expires,issuedAt;string lastLive="";readonly HashSet<int> clickTurns=new();int phrase=1;Task speakerTail=Task.CompletedTask;TaskCompletionSource? pausedTask,possibleStop;CancellationTokenSource? holdOwner;bool StrongHold=>false;bool standby=>false;
        void AbortUnresolved(TaskCompletionSource h,string r){}
        internal static string Folder="";
        internal Box Navigate=new(),Speak=new();internal Shelf explorer=new();internal Ball Orb=new(),SmallOrb=new();internal Speaker voice=new();internal Queue Dispatcher=new();
        internal bool modal;internal Shelf0 Options=new();internal sealed class Shelf0{internal bool IsVisible;}
        internal bool Live=true,cancelKey;internal IntPtr handle,previous;internal int speakerPending;internal string heard="",echo="";internal long echoEnd;
        internal bool IsVisible=true;DateTime hidden;void Hide()=>IsVisible=false;void ShowBar()=>IsVisible=true;
        internal List<string> Captions=new(),Threads=new(),Flows=new(),Reviews=new();
        sealed record WindowsOpen(WindowsControl? Ask,IntPtr Window,WindowsSettings.Page[]? Pages,bool Fix,JobOpen? Job=null,bool Click=false);
        static readonly WindowsOpen nothingOpen=new(null,0,null,false);
        WindowsOpen windowsOpen=nothingOpen;long windowsOpenUntil;bool WindowsQuestionOpen=>windowsOpen!=nothingOpen && Now<windowsOpenUntil;
        partial void DropWindowsQuestion()=>windowsOpen=nothingOpen;string ReplyTo(WindowsOpen open,string cmd)=>cmd;
        partial void AnswerWindowsTurn(string words,ref string prior){if(WindowsQuestionOpen && WindowsControl.YesNo(words)==false)prior="";}
        void Ask(WindowsOpen open,int seconds){windowsOpen=open;windowsOpenUntil=Now+seconds*1000;}
        WindowsOpen TakeWindowsTurn(){var open=WindowsQuestionOpen?windowsOpen:nothingOpen;windowsOpen=nothingOpen;return open;}
        async Task<string?> WindowsTurn(string q,IntPtr target,WindowsOpen open,CancellationToken token)=>jobTurn?await JobAnswer(q,open.Job,token):null;
        void ResetTurns(){ClearQueuedSpeech();DropWindowsQuestion();priorSpeech="";replacementExpected=false;}
        void EndTurn(){var ending=session;session=null;ending?.Cancel();pausedTask=null;consent=null;mode=Live?1:0;}
        void CutReply(){}internal void Cancel(object s,object e){DropWindowsQuestion();ForgetJobs();EndTurn();}
        static bool StorageProblem(Exception ex)=>ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException;
        static bool StopWords(string t)=>StopRequest.Is(t) || t.ToLowerInvariant() is "never mind" or "nevermind" or "quiet";
        static bool KnownAction(string t)=>t.ToLowerInvariant() is "open chrome" or "open it";
        void Thread(string q,string a){Answer.Text=a;Threads.Add(a);}void Attach(int k){}void Caption(string t)=>Captions.Add(t);void NotHeard(HearReason why,string? words=null)=>Caption(BarStory.Text(why));partial void Answering(ref bool answering)=>answering=WindowsQuestionOpen;void State(int n,string? l=null)=>mode=n;void FollowWords(string t){}void Flow(int i,string t)=>Flows.Add(t);
        static bool RegisterHotKey(IntPtr h,int i,uint m,uint k)=>true;
        Task TaskCheckpoint(CancellationToken t)=>Task.CompletedTask;void RequireReadyToDispatch(){}
    }
}
