// The short wait when a voice starts during a task: when it begins, when it must not, and that a stop wins.
using DrewOrbit;

int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"ok   ":"FAIL ")+name);if(!ok)failed++;}

// Plays blocks of 32 ms through the same two counters that Streaming keeps.
var clock=0L;
int voiced=0,quiet=0;
VoiceOnset v=new();
void Play(int ms,bool loud,bool acting=true,bool own=false){
    for(int t=0;t<ms;t+=32){
        clock+=32;
        if(loud){voiced+=512;quiet=0;}else quiet+=512;
        v.Hear(voiced,quiet,clock,acting,own);
    }
}
void Fresh(){v=new();voiced=quiet=0;clock+=100000;Play(480,false);}

Fresh();Play(64,true);Check(v.Wait(clock)==0,"64 ms of sound, such as a key, starts no wait");
Play(32,true);Check(v.Wait(clock)>0,"96 ms of voice starts the wait");
long began=clock;Play(320,true);Check(v.Wait(clock)>0,"Still waiting while the first word is said");
Check(v.Wait(began+VoiceOnset.HoldMs)==0,"Never longer than the limit");
v.Known();Check(v.Wait(clock)==0,"Words end the wait at once");
Play(5000,true);Check(v.Wait(clock)==0,"Steady sound, such as music, never waits again");
Play(200,false);Play(300,true);Check(v.Wait(clock)==0,"A pause between words does not start a new wait");
Play(480,false);Play(128,true);Check(v.Wait(clock)>0,"A new sentence after quiet does");

Fresh();for(int i=0;i<12;i++){Play(32,true);Play(64,false);}Check(v.Wait(clock)==0,"Typing on a keyboard does not add up to a voice");

Fresh();int waits=0;
for(int i=0;i<12;i++){Play(600,true);if(v.Wait(clock)>0)waits++;v.Known();Play(480,false);}
Check(waits==VoiceOnset.NoisyStarts,$"A television gets {VoiceOnset.NoisyStarts} waits, then none ({waits})");
Play(VoiceOnset.NoisyMs,false);Play(128,true);Check(v.Wait(clock)>0,"After the room is quiet it works again");

Fresh();Play(300,true,own:true);Check(v.Wait(clock)==0,"Godview's own voice starts no wait");
Fresh();Play(600,true,acting:false);Play(64,true);Check(v.Wait(clock)==0,"The request that began the task does not delay its first step");
Fresh();Play(64,true);voiced=0;Play(64,true);Check(v.Wait(clock)==0,"A new phrase counts its sound from zero");
Play(32,true);Check(v.Wait(clock)>0,"And then starts the wait as usual");

// The real checkpoint.
void Voice(Host h){long now=Environment.TickCount64;h.onset.Hear(0,8000,now,true,false);h.onset.Hear(1536,0,now,true,false);}
var quietHost=new Host();
Check(quietHost.TaskCheckpoint(default).IsCompletedSuccessfully,"With no voice the step goes on without any delay");

var said=new Host();Voice(said);var step=said.TaskCheckpoint(default);
await Task.Delay(120);Check(!step.IsCompleted,"The next step waits while the first word is said");
said.onset.Known();await Task.WhenAny(step,Task.Delay(500));Check(step.IsCompletedSuccessfully,"Other words let the step go on");

var stop=new Host();Voice(stop);using var cancel=new CancellationTokenSource();step=stop.TaskCheckpoint(cancel.Token);
await Task.Delay(100);
// The order in OnWords: words are known, then the possible stop is held on the same thread.
stop.possibleStop=new(TaskCreationOptions.RunContinuationsAsynchronously);stop.holdOwner=stop.session;stop.onset.Known();
await Task.Delay(200);Check(!step.IsCompleted,"A possible stop takes over the wait");
cancel.Cancel();try{await step;Check(false,"A stop ends the step before it acts");}catch(OperationCanceledException){Check(true,"A stop ends the step before it acts");}

var nothing=new Host();Voice(nothing);var watch=System.Diagnostics.Stopwatch.StartNew();await nothing.TaskCheckpoint(default);
Check(watch.ElapsedMilliseconds is >700 and <1500,$"Sound without words costs about a second at most ({watch.ElapsedMilliseconds} ms)");
var muted=new Host{micMuted=true};Voice(muted);Check(muted.TaskCheckpoint(default).IsCompletedSuccessfully,"A muted microphone never delays a step");

Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed;

namespace DrewOrbit{
    static class Desktop{internal static class Typing{internal static bool Holding=>false;internal static Task Wait(CancellationToken t)=>Task.CompletedTask;}}
    partial class Host{
        internal readonly VoiceOnset onset=new();
        internal TaskCompletionSource? pausedTask,possibleStop;
        internal readonly RequestMoment moment=new(()=>0);
        internal Task? checkingEndpoint=null;
        internal CancellationTokenSource? session=new(),holdOwner,live=new();
        internal bool micMuted;
        static long Now=>Environment.TickCount64;
        void OpenTyping(){}
        void ReleaseStopHold(){possibleStop=null;}
    }
}
