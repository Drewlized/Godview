using DrewOrbit;

// "Mute in ten minutes": the time really comes here. The list, the tick, the start of a turn and the action are the
// app's own code. A turn waits once before it reaches the action, as every real one does.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}

var p=new Popup();
await p.Later("mute",1);
Check(p.Did==0 && p.Waiting==1,"nothing happens before its time");
await p.Until(()=>p.Did>0 || p.Told.Count>0);await p.Quiet();
Check(p.Did==1,"the sound goes off when the time comes: "+string.Join(" / ",p.Told));
Check(p.Said is ["Muted."] && p.Routes.Count==0,"the answer comes once, and nothing reads the words again");
Check(p.Told.Count==0 && p.Waiting==0,"nobody is told that it failed");

await p.Later("open Spotify",0);await p.Until(()=>p.Routes.Count>0 || p.Told.Count>0);await p.Quiet();
Check(p.Routes is ["open Spotify"] && p.Said.Count==1 && p.Told.Count==0,"an app opens the normal way");

// The next request is not taken for the one that was due.
p.Ask("mute");await p.Quiet();
Check(p.Did==1 && p.Said[^1]=="read again","a later request with the same words is read as itself");

// A turn that never begins, such as while a settings window is open.
p.Blocked=true;await p.Later("mute",0);await p.Until(()=>p.Told.Count>0);p.Blocked=false;
Check(p.Did==1 && p.Told is ["I couldn’t start “mute”. Nothing was changed."],"a turn that never began is told: "+string.Join(" / ",p.Told));
p.Ask("mute");await p.Quiet();Check(p.Did==1,"and it doesn't come back later");

// Two at the same moment, one after the other.
p.Told.Clear();await p.Later("mute",0);await p.Later("open Spotify",0);await p.Until(()=>p.Did==2 && p.Routes.Count==2 || p.Told.Count>0);await p.Quiet();
Check(p.Did==2 && p.Routes.Count==2 && p.Told.Count==0,"two at once both run");

// "Darker for an hour", but another level was chosen since then. Nothing goes back, and nobody is bothered.
p.ChangedSince=true;await p.Later("mute",0);await p.Until(()=>p.Waiting==0);await p.Quiet();p.ChangedSince=false;
Check(p.Did==2 && p.Waiting==0 && p.Told.Count==0 && p.Routes.Count==2,"what was changed since then stays");

Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;

namespace System.Media{sealed class SystemSound;static class SystemSounds{internal static readonly SystemSound Asterisk=new(),Exclamation=new();}}
namespace DrewOrbit{
    static class Actions{internal static class Volume{internal static int Switches=>0;}}
    sealed class Board{internal void Hide(){}}
    sealed class Box{internal bool? IsChecked=true;}
    public partial class Popup{
        static readonly DelayedAct LeftAlone=new(null,null);readonly System.Collections.Generic.List<(WaitingItem Item,int Unused)> held=new();
        internal bool ChangedSince;Func<Task<DelayedAct?>>? GoingBack(WaitingItem item)=>ChangedSince?()=>Task.FromResult<DelayedAct?>(LeftAlone):null;
        static void Chime(System.Media.SystemSound sound){} // The app asks first whether a call is on.
        sealed record EverydayAsk(string Question,Func<CancellationToken,Task<string>> Run);
        sealed record WindowsOpen(object? Ask,nint Window,object? Pages,bool Fix,EverydayAsk? Each=null,bool Click=false);
        static readonly WindowsOpen nothingOpen=new(null,0,null,false);
        sealed class Plans{internal void Reset(){}}
        readonly Plans predictions=new();readonly WaitingList waiting=new();readonly Board? waitBoard=new();readonly Box Navigate=new();
        CancellationTokenSource? session;bool startingWait;int soundSwitches,mode;
        internal bool Blocked;internal int Did;internal readonly List<string> Told=[],Said=[],Routes=[];
        internal int Waiting=>waiting.Items.Count();
        bool FreeForWaiting=>session==null && !startingWait;
        const bool IsVisible=true,Live=false;readonly System.Collections.Generic.HashSet<Guid> heldBack=[];QuietTime.State Occasion=>new(); // No game fills the screen.
        void WaitingChanged(){} void ShowWaiting(){} void TellWaiting(string s)=>Told.Add(s);
        bool Asks(WaitingItem item)=>false;void DropWindowsQuestion(){} void Ask(WindowsOpen open,int seconds){}
        Task<string> RunAsked(WaitingItem item,string q,CancellationToken token)=>Task.FromResult("");
        async Task<DelayedAct?> ReadDelayed(string text,CancellationToken token){
            await Task.Yield();
            return text=="mute"?new(null,(_,_,_)=>{Did++;return Task.FromResult("Muted.");}):new(null,null);
        }
        Task TaskCheckpoint(CancellationToken t)=>Task.CompletedTask;void RequireReadyToDispatch(){} void State(int n,string s)=>mode=n;
        void EndTurn(){} void Attach(int n){} void ClearCard(){} void SteerableTask(string? s){} void TraceStep(string s){} void Caption(string s){}
        string PartAnswered(string s,bool q,ref bool said)=>s;void Thread(string q,string s)=>Said.Add(s);
        void Run(string text){if(!Blocked)_=Turn(text);}

        internal async Task Later(string text,int seconds){var now=DateTimeOffset.UtcNow;waiting.Add(new(DelayKind.Action,text,now.AddSeconds(seconds)),now);if(seconds>0)WaitTick();await Task.Delay(30);}
        internal void Ask(string text)=>Run(text);
        internal async Task Until(Func<bool> done){for(int i=0;i<150 && !done();i++){WaitTick();await Task.Delay(20);}}
        internal async Task Quiet(){await Task.Delay(80);for(int i=0;i<50 && session!=null;i++)await Task.Delay(20);}
    }
}
