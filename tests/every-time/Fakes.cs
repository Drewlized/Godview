// Stand-ins for the parts of the app around WheneverTurn.cs. WheneverTurn.cs, Whenever.cs and the watching of downloads are the real files.
#pragma warning disable CS0649,CS0169,CS0414,CS1998
using DrewOrbit;
namespace System.Security.Cryptography{enum DataProtectionScope{CurrentUser}static class ProtectedData{internal static byte[] Protect(byte[] d,byte[]? e,DataProtectionScope s)=>d.Select(b=>(byte)(b^0x5A)).ToArray();internal static byte[] Unprotect(byte[] d,byte[]? e,DataProtectionScope s)=>Protect(d,e,s);}}
namespace System.Media{class SystemSound{internal static int Played;internal void Play()=>Played++;}static class SystemSounds{internal static readonly SystemSound Asterisk=new();}}
namespace DrewOrbit{
    sealed class InputTakeoverException:Exception;
    sealed class SteadyClock(Action tick){internal readonly Action Tick=tick;internal bool On;internal void Start()=>On=true;internal void Stop()=>On=false;}
    static class Actions{internal static string CommandText(string t)=>System.Text.RegularExpressions.Regex.Replace(t.Trim(),@"(?i)^(?:please|okay,?) (?=.)","");}
    static class Intent{internal static bool IsDiscussion(string q)=>System.Text.RegularExpressions.Regex.IsMatch(q,@"(?i)\b(?:don't|do not|how to)\b");}
    static partial class Desktop{
        static List<IntPtr> Windows()=>[];static bool BelongsTo(IntPtr h,string app)=>false;
        internal static int Still=60000;internal static IntPtr Target(IntPtr p)=>p;
        internal static (uint At,int Cursor,IntPtr Window) Measure()=>(unchecked((uint)Environment.TickCount-(uint)Still),0,0);
    }
    sealed class Board{internal bool IsVisible,Broken;internal IReadOnlyList<WaitingItem> Rows=[];internal void Hide()=>IsVisible=false;}
    sealed class Box{internal bool? IsChecked=true;}
    // One made-up computer.
    sealed class WatchEyes:IWatchEyes{
        internal static WatchEyes Last=null!;
        internal List<SeenFile>? Files=[];internal WindowSight Sight=new(true,true,"Practice chat",[new(1),new(2)]);internal string Problem="";internal int Looks;internal string? New;internal bool Gone;internal ManualResetEventSlim? Stuck;
        internal readonly List<string> Did=[];
        public WatchEyes()=>Last=this;
        public IReadOnlyList<SeenFile>? Downloads(ISet<string>? known){Looks++;return Files?.ToArray();}
        public string? Where(string id)=>null;
        public (WatchPlace?,WindowSight?,string) Find(WatchAsk ask,IntPtr front,CancellationToken t)=>Problem!=""?(null,null,Problem):(new(front,1,"practice"),Sight,"");
        public WindowSight Look(WatchPlace p,WatchAsk a,CancellationToken t){Looks++;Stuck?.Wait(20000);return Sight;}
        public bool Show(WatchPlace p){Did.Add("show");return !Gone;}
        public string DownloadsFolder=>"/made-up/Downloads";
        public string? Newest(DateTime since,CancellationToken t)=>New;
        public string? OpenFolder(string f){Did.Add("folder "+f.Replace('\\','/'));return null;}
        public string? OpenFile(string f){Did.Add("file "+f);return f.EndsWith(".exe")?"I only open documents, pictures, sound and video that are on this PC.":null;}
    }
    static class Apps{
        internal static readonly string[] All=["Spotify","Discord","Paint","Visual Studio Code","OBS Studio 30.2.3"];
        internal static string? CanonicalName(string n)=>All.FirstOrDefault(a=>AppNames.SameProgram(n,a) || n.Equals("obs",StringComparison.OrdinalIgnoreCase) && a.StartsWith("OBS"));
        internal static string? AppRequest(string t)=>t.StartsWith("open ",StringComparison.OrdinalIgnoreCase)?CanonicalName(t[5..]):null;
    }
    static class NewParts{internal static bool Watch=true;}
    public partial class Popup{
        void Chime(System.Media.SystemSound sound)=>sound.Play();
        internal sealed record DelayedAct(string? Question,Func<string,IntPtr,CancellationToken,Task<string>>? Do,bool Front=false);QuietTime.State Occasion=>new();
        internal sealed record EverydayAsk(string Question,Func<CancellationToken,Task<string>> Run);
        internal sealed record WindowsOpen(object? Ask,IntPtr Window,object? Pages,bool Fix,EverydayAsk? Each=null,bool Click=false);internal static readonly WindowsOpen nothingOpen=new(null,0,null,false);internal readonly List<string> Reviews=[];internal bool Allow=true;
        Task Review(string q,string text,string b,CancellationToken t,bool click){Reviews.Add(text);return Allow?Task.CompletedTask:throw new OperationCanceledException();}
        internal string? StopWord(string s)=>StopWatchForWords(s);
        internal readonly WaitingList waiting=new();internal Board? waitBoard=new();internal (string,DelayedAct)? dueAct;internal Dictionary<ScreenWatch,int> watches=new();
        internal CancellationTokenSource? session;internal bool Free=true,IsVisible=true,SignBroken,ScreenStopped;internal Box Navigate=new();internal IntPtr previous=5;
        internal static long Clock;static long Now=>Clock;
        internal event EventHandler? Closed;internal void Shut()=>Closed?.Invoke(this,EventArgs.Empty);
        internal readonly List<string> Told=[],Ran=[],Captions=[];internal WindowsOpen? Open;internal string? Reply;
        bool FreeForWaiting=>Free;
        // The same steps as in DelayTurn.cs.
        void ShowWaiting(){if(WaitingRows.Count==0 || SignBroken || mode==2){waitBoard!.Hide();waitBoard.Rows=[];return;}waitBoard!.Rows=WaitingRows;waitBoard.IsVisible=true;}
        internal void Press(int row)=>Check(DropWatchFor(waitBoard!.Rows[row]));static void Check(bool ok){if(!ok)throw new Exception("not a watch");}
        void TellWaiting(string s)=>Told.Add(s);void Caption(string s)=>Captions.Add(s);bool StopWatches(){ScreenStopped=true;return false;}
        internal int mode;void State(int n,string? s=null)=>mode=n;void RequireReadyToDispatch(){}Task AllowWindowsStep(string q,string question,string b,CancellationToken t){Ran.Add("review");return Task.CompletedTask;}
        void Ask(WindowsOpen o,int seconds)=>Open=o;
        string AfterThisTurn(string s,CancellationToken token){Ran.Add(s);return "Okay.";}
        void RunWaiting(string s,DelayedAct a){Ran.Add(s);if(a.Do!=null)Reply=a.Do(s,5,CancellationToken.None).GetAwaiter().GetResult();}
        async Task<DelayedAct?> ReadDelayed(string s,CancellationToken t){
            Read.Add(s);string q=s.ToLowerInvariant();
            if(q=="set the volume to 100")return new("That is loud. Should I?",(_,_,_)=>Task.FromResult("100%"));
            return q.StartsWith("set the volume to ") || q is "mute" or "pause the music" or "show the desktop"?new(null,(_,_,_)=>Task.FromResult("Did "+s)):Apps.AppRequest(s)!=null || q is "open downloads" or "open youtube"?new(null,null):null;
        }
        internal readonly List<string> Read=[];
        const string GuardedAction=@"(?:open|click|press|send|remove|delete|type|buy|close|turn|write|reply)";
        internal static HashSet<string> There=new(StringComparer.OrdinalIgnoreCase);
        internal sealed class Kept{internal bool Enabled;}internal readonly Kept waitingFile=new();
        static string Folder=>Home;internal static string Home="";static bool StorageProblem(Exception e)=>e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException;
        internal async Task<string?> Every(string q,bool sound=false,WindowsOpen? asked=null){try{return await WheneverTurn(q,(asked??nothingOpen) with{Click=sound},CancellationToken.None);}catch(OperationCanceledException){return null;}}
        internal async Task Go(int seconds){for(int i=0;i<seconds;i++){Clock+=1000;At+=TimeSpan.FromSeconds(1);await WheneverTick();}}
        internal WheneverRule[] Rules=>whenever.ToArray();internal int Due=>wheneverDue.Count;internal bool Runs=>wheneverClock?.On==true;internal void Load()=>LoadWhenever();internal bool Save()=>SaveWhenever();
        internal static Popup Fresh(params string[] open){var p=Make();There=new(open,StringComparer.OrdinalIgnoreCase);WheneverSight=apps=>apps.Where(There.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase);return p;}
        internal async Task<string?> Say(string q,bool sound=false,WindowsOpen? asked=null){try{return await WatchForTurn(q,5,(asked??nothingOpen) with{Click=sound},CancellationToken.None);}catch(OperationCanceledException){return null;}}
        internal async Task Pass(int seconds){for(int i=0;i<seconds;i++){Clock+=1000;At+=TimeSpan.FromSeconds(1);await WatchForTick();}}
        internal void Tick(int ms){Clock+=ms;At+=TimeSpan.FromMilliseconds(ms);_=WatchForTick();}
        internal static DateTimeOffset At=new(2030,1,1,9,0,0,TimeSpan.Zero);
        internal int Watching=>watchFor.Count;internal bool ClockRuns=>watchForClock?.On==true;
        internal static Popup Make(){WatchClock=()=>At;Desktop.Still=60000;return new();}
    }
}
