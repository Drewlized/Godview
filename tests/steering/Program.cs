namespace DrewOrbit;

// Compiles the real steering, queue and correction code against a stand-in for
// the window. No Windows input, microphone or model.
public partial class Popup{
    internal sealed class Voice{internal string Language=>"en";internal int Finished;internal void Finish()=>Finished++;}
    internal sealed class Label{internal string Text="";internal object Content="Allow step";internal bool? IsChecked=true;internal void Clear()=>Text="";}
    internal sealed class Resettable{internal int Count;internal void Reset()=>Count++;internal void Invalidate()=>Count++;internal void Clear()=>Count++;}
    internal sealed class HoldState{internal bool Active;}
    readonly Voice voice=new();
    readonly Label Approve=new(),CodeHint=new(){Text="Say approve"},CaptureLabel=new(),Follow=new(),Input=new();
    readonly Resettable predictions=new(),liveCapture=new(),moments=new();
    readonly HoldState hold=new();
    CancellationTokenSource? live=new(),session=new(),typingFor,holdOwner;
    CancellationTokenSource? firstTask;
    bool Live=>live!=null;
    const string ClickHint="Another app is playing sound. Click to approve.";
    bool clickOnly;
    TaskCompletionSource? pausedTask,possibleStop,consent;
    readonly RequestMoment moment=new(()=>0);
    Task? checkingEndpoint;
    bool TakenBack(string words,string streaming,string decoded,int id)=>false; // tests/heard-replies reads the real rule.
    Task speakerTail=Task.CompletedTask;
    object? liveControls,spokenPoint;
    object? interruptedTask; // Used once "continue" after a takeover is merged.
    nint frameTarget,handle;
    long Now,issuedAt,expires;
    int mode=2,phrase=1,typedId,speechEpoch,speakerPending,reviewCode=7,nextReview=7,finished,cancels,escKeys;
    bool boxOpen;readonly object PillMic=new();void ShowBox(bool on)=>boxOpen=on;
    bool mini,standby,cancelKey,missing,StrongHold;
    string lastLive="",heard="",earlyDone="",workingText="",caption="";
    readonly List<(string Words,bool Mic,int Turn)> runs=[];
    static bool StopWords(string words)=>words.Trim().TrimEnd('.','!').ToLowerInvariant() is "stop" or "cancel" or "never mind" or "stop listening";
    void AbortUnresolved(TaskCompletionSource waiting,string reason)=>pendingTurns.Clear();
    void CutReply(){}
    void Caption(string text)=>caption=text;
    void NotHeard(HearReason why,string? words=null)=>caption=BarStory.Text(why);
    void Flow(int id,string stage){}static bool EndsLiveMode(string words)=>false;
    void State(int value,string label)=>mode=value;
    void DropDraft(){} void RefreshPill(){} void SyncEdges(){} void Typing(object? a,object? b){}
    bool MissingSpeech()=>missing;
    bool RegisterHotKey(nint h,int id,uint mods,uint code){escKeys++;return true;}
    Task FinishTyping(){finished++;return Task.CompletedTask;}
    void BeginLive(bool keep){if(!keep)throw new Exception("the task was not kept");live=new();KeepTaskWithMic();}
    void ResetTurns(){speechEpoch++;ClearQueuedSpeech();priorSpeech="";replacementExpected=false;}
    void EndTurn(){
        var ending=session;session=null;ending?.Cancel();
        pausedTask?.TrySetCanceled();pausedTask=null;consent=null;reviewCode=0;mode=0;
    }
    void Cancel(object? sender,object args){cancels++;var mic=live;live=null;micMuted=false;ResetTurns();mic?.Cancel();EndTurn();}
    // The same first lines as the real Run. A typed follow-up keeps the rest of the queue.
    void Run(string? words,bool fromMic=false,Desktop.Pointing? point=null,int turn=0){
        if(!fromMic && turn==0)ResetTurns();
        EndTurn();
        runs.Add((words??"",fromMic,turn));session=new();mode=2;workingText=words??"";
    }
    void Send(string text){if(!SteerTyped(text))Run(text);}
    static Popup Working(string text="open the second tab"){
        Desktop.Typing.Clear();
        var p=new Popup{workingText=text};p.firstTask=p.session;return p;
    }
    bool Kept=>session==firstTask && !firstTask!.IsCancellationRequested;

    static int passed;
    static void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}

    static async Task Main(){
        await Follow_ups();Stop_phrases();Microphone();await Last_words();Shortcut_keys();Button();Typed_words();await Holding();
        Console.WriteLine($"PASS {passed} steering checks");
    }
    static async Task Follow_ups(){
        foreach(bool mic in new[]{true,false}){
            var p=Working();if(!mic)p.live=null;
            p.Send("open Paint");p.Send("then open Notepad");
            Check(p.Kept && p.runs.Count==0 && p.pendingTurns.Count==2,"typing adds to the running task, microphone "+mic);
            p.Now=120000;
            await p.FinishWithSpeech(p.session!);
            Check(p.runs.Count==1 && p.runs[0].Words=="open Paint" && !p.runs[0].Mic && p.runs[0].Turn<0,"first addition runs after a long task");
            Check(p.pendingTurns.Count==1,"the rest stays queued");
            await p.FinishWithSpeech(p.session!);
            Check(p.runs.Count==2 && p.runs[1].Words.Contains("open Notepad"),"additions run in order");
        }
        {
            var p=Working();p.Send("no, the third");
            Check(p.firstTask!.IsCancellationRequested && p.runs.Count==1 && p.runs[0].Words=="open the third tab","a correction changes the task: "+(p.runs.Count>0?p.runs[0].Words:""));
        }
        {
            var p=Working("open Paint");p.Send("open Calculator");p.Send("actually, open Notepad");
            Check(p.firstTask!.IsCancellationRequested && p.runs.Count==1 && p.runs[0].Words=="open Notepad" && p.pendingTurns.Count==0,"a replacement drops what it replaces");
        }
        {
            var p=Working();p.Send("open Paint");p.Send("scratch that");
            Check(p.session==null && p.runs.Count==0 && p.pendingTurns.Count==0,"a retraction leaves nothing to run");
        }
        foreach(string word in new[]{"stop","Stop.","cancel","never mind","stop listening"}){
            var p=Working();p.Send("open Paint");p.Send(word);
            Check(p.cancels==1 && p.session==null && !p.Live && p.pendingTurns.Count==0 && p.runs.Count==0,"stop ends everything: "+word);
        }
        {
            var p=Working();for(int i=0;i<9;i++)p.Send("open item "+i);
            Check(p.Kept && p.pendingTurns.Count==8 && p.caption==BarStory.Text(HearReason.QueueFull),"a full queue says so");
            p.Now=11*60*1000;await p.FinishWithSpeech(p.session!);
            Check(p.runs.Count==0 && p.caption==BarStory.Text(HearReason.QueueExpired),"typed requests also expire");
        }
        {
            var p=Working();p.QueueSpeech("close this tab",null,5);p.Now=10000;p.Send("open Notepad");p.Now=16000;
            await p.FinishWithSpeech(p.session!);
            Check(p.runs.Count==0,"stale speech still expires, together with what followed it");
        }
        {
            var p=Working();p.session=null;p.Send("open Paint");
            Check(p.runs.Count==1 && p.runs[0].Turn==0,"with nothing running, text starts a request");
            var speaking=Working();speaking.mode=3;speaking.Send("open Paint");
            Check(speaking.runs.Count==1,"text during a spoken answer replaces it as before");
        }
        // A waiting step. Only the button or the spoken phrase may approve it.
        foreach(string yes in new[]{"yes","ok","Approve","approve this step","approve this step.","allow step","go ahead","do it","confirm","continue","yes please","open Paint"}){
            var p=Working("send the mail");p.mode=4;var asked=p.consent=new();
            p.Send(yes);
            Check(!asked.Task.IsCompleted && p.Kept && p.mode==4 && p.consent==asked,"typing never approves: "+yes);
            Check(p.pendingTurns.Count==(yes=="open Paint"?1:0),"and is only queued when it is a request: "+yes);
        }
        {
            var p=Working("send the mail");p.mode=4;var asked=p.consent=new();
            p.Send("open Paint");p.Send("no");
            Check(p.session==null && !asked.Task.IsCompletedSuccessfully && p.pendingTurns.Count==0,"no skips the step and what depended on it");
            p=Working("send the mail");p.mode=4;asked=p.consent=new();p.Send("don't send it");
            Check(p.firstTask!.IsCancellationRequested && !asked.Task.IsCompletedSuccessfully,"a limit ends the waiting step");
        }
        {
            var p=Working();p.Send("pause the task");
            Check(p.Kept && p.pausedTask!=null,"typed pause holds the task");
            var gate=p.pausedTask!.Task;p.Send("resume");
            Check(p.Kept && p.pausedTask==null && gate.IsCompletedSuccessfully,"typed resume releases it");
            p.Send("ok thanks");p.Send("thanks");Check(p.Kept,"thanks leaves it running");
            p.Send("wait");Check(p.session==null,"wait stops it as speech does");
        }
    }
    static void Microphone(){
        foreach(int state in new[]{2,3,4}){
            var p=Working();var mic=p.live!;p.mode=state;p.QueueSpeech("open Paint",null,5);
            if(state==4)p.consent=new();
            var asked=p.consent;int epoch=p.speechEpoch;
            Check(p.MuteMic() && !p.Live && mic.IsCancellationRequested && p.Kept && p.mode==state,"mute keeps the task in state "+state);
            Check(p.pendingTurns.Count==1 && p.speechEpoch>epoch && p.heard=="" && p.cancelKey,"accepted requests and Esc stay, half-heard words do not "+state);
            Check(p.reviewCode==0 && asked?.Task.IsCompleted!=true,"mute approves nothing "+state);
            p.FinishWithSpeech(p.session!).GetAwaiter().GetResult();
            Check(p.runs.Count==1 && p.runs[0].Mic,"an accepted spoken follow-up still runs "+state);
        }
        {
            var p=Working();p.MuteMic();p.Send("open Paint");p.Send("stop");
            Check(p.cancels==1 && p.session==null && p.pendingTurns.Count==0,"typed stop works after muting");
        }
        {
            var p=Working();p.session=null;Check(!p.MuteMic() && p.Live,"no task: the button ends live voice as before");
            p=Working();p.possibleStop=new();Check(!p.MuteMic(),"a possible stop is never muted away");
            p=Working();
            p=Working();p.mode=1;Check(!p.MuteMic(),"listening for a request ends as before");
            p=Working();p.standby=true;Check(!p.MuteMic(),"standby ends as before");
        }
        {
            var p=Working();p.MuteMic();
            Check(p.UnmuteMic() && p.Live && p.Kept,"the microphone comes back without ending the task");
            Check(!p.UnmuteMic(),"already on");
            p.MuteMic();p.mode=4;p.consent=new();p.UnmuteMic();
            Check(p.reviewCode!=0 && !p.consent!.Task.IsCompleted,"a waiting step asks for the spoken phrase again");
            p.MuteMic();p.missing=true;Check(!p.UnmuteMic(),"missing speech files use the normal path");
            p.missing=false;p.session=null;Check(!p.UnmuteMic(),"no task: talking starts as before");
        }
        foreach(string off in new[]{"turn off the mic","turn the microphone off","Mic off.","switch off your microphone please","turn off my mic"})
            Check(Steering.MicrophoneOff(off),"microphone off: "+off);
        foreach(string other in new[]{"mute","stop listening","turn on the mic","turn the mic","turn off the microphone in Zoom","turn off the light","don't turn off the mic","turn off microphone access"})
            Check(!Steering.MicrophoneOff(other),"not microphone off: "+other);
    }
    static void Stop_phrases(){
        string[] ends=["stop the task","Stop the task.","abort","Abort!","cancel everything","cancel the task","cancel all tasks","stop everything","stop everything now","please stop","can you stop","just stop it",
            "stop, stop, stop","stop right there","stop what you're doing","stop what you’re doing right now","that's enough","that’s enough","enough","quit","halt","end the task","end this task now","abort the current task",
            "no, stop that","ok stop","stop clicking","stop typing","stop moving my mouse","stop using my computer","quit it","Godview, stop the task","cancel my request","stop working on that","stop opening Chrome","don't do anything else","stop now please"];
        foreach(string word in ends)foreach(int state in new[]{2,4})foreach(bool mic in new[]{true,false}){
            
            var p=Working();if(!mic)p.live=null;p.Send("open Paint");p.mode=state;var asked=state==4?p.consent=new():null;p.Send(word);
            Check(p.cancels==1 && p.session==null && p.pendingTurns.Count==0 && p.runs.Count==0 && asked?.Task.IsCompletedSuccessfully!=true,$"typed stop: {word}, state {state}, microphone {mic}");
        }
        foreach(string word in ends){
            if(word=="Godview, stop the task")continue;
            var p=Working();p.QueueSpeech("open Paint",null,5);p.SubmitSpeech(word,null,6);
            Check(p.cancels==1 && p.session==null && p.runs.Count==0,"spoken stop: "+word);
        }
        foreach(string other in new[]{"stop the music","stop moving the mouse so fast","pause the music","end the call","quit Chrome","cancel my order","cancel my subscription","stop the video","stop the timer","cancel the meeting","end the recording","stop sharing my screen","don't stop the task",
            "don't stop","open the stop page","how do I stop the task in Task Manager","what does abort mean","stop at the second tab","end of the page","quit Photoshop","halt the download","cancel the print job for the report","enough about that, open Paint","stop playing"})
            Check(!Steering.EndsTask(other),"not a stop for the task: "+other);
        foreach(string both in new[]{"stop that and open Notepad","stop, open Notepad","cancel that. Open Notepad","stop the task and then open Notepad","abort, then open Notepad"}){
            Check(!Steering.EndsTask(both),"the rest is a request: "+both);
            var p=Working();p.Send("open Paint");p.Send(both);
            Check(p.firstTask!.IsCancellationRequested && p.pendingTurns.Count==0 && p.runs.Count==1 && p.runs[0].Words==both,"ends the task, then the rest runs: "+both);
        }
        foreach(string one in new[]{"stop the music and open Paint","open Paint and stop","that's enough, open Paint"})
            Check(!Steering.EndsTaskFirst(one),"does not start with a stop for the task: "+one);
    }
    static async Task Last_words(){
        async Task<Popup> Press(Action<Popup> before,Action<Popup> during,int state=2){
            var p=Working();p.mode=state;if(state==4)p.consent=new();
            before(p);Check(p.MuteMic(),"the press is taken");
            Check(p.Live && p.checkingEndpoint is {IsCompleted:false} && p.caption.Contains("last words"),"the microphone stays on while the last words are checked, and nothing is sent");
            during(p);
            for(int i=0;i<60 && p.checkingEndpoint!=null;i++){await Task.Delay(20);p.Now+=100;}
            return p;
        }
        foreach(int state in new[]{2,3,4}){
            var p=await Press(x=>x.speakerPending=1,x=>{x.Cancel(null,new());x.speakerPending=0;},state);
            Check(p.cancels==1 && p.session==null && !p.micMuted,"a stop decoded after the press ends everything "+state);
            p=await Press(x=>x.speakerPending=1,x=>{x.QueueSpeech("open Paint",null,5);x.speakerPending=0;},state);
            Check(p.Kept && !p.Live && p.pausedTask==null && p.pendingTurns.Count==1 && p.mode==state,"a request decoded after the press is kept, then the microphone goes off "+state);
            p=await Press(x=>x.speakerPending=1,_=>{},state);
            Check(!p.Live && p.Kept && (state==4?p.pausedTask==null && !p.consent!.Task.IsCompleted:p.pausedTask!=null) && p.caption.Contains("couldn’t check"),"unchecked words pause the task "+state);
        }
        {
            var p=await Press(x=>x.heard="open the",x=>x.heard="");Check(p.Kept && !p.Live && p.pausedTask==null,"words waiting for their end count too");
            p=await Press(x=>x.Hearing("sto",false),x=>x.Hearing("",true));Check(p.Kept && !p.Live && p.pausedTask==null,"so does a phrase still being spoken");
            p=await Press(x=>x.speakerPending=1,x=>{x.possibleStop=new();x.speakerPending=0;});Check(p.cancels==1 && p.session==null,"an unsettled stop counts as a stop");
            p=Working();p.speakerPending=1;p.MuteMic();p.TalkClick(p,new());Check(p.cancels==1 && p.session==null,"a second press stops everything at once");
            foreach(string change in new[]{"a new endpoint","none"}){
                var correction=new TaskCompletionSource();
                p=Working();p.checkingEndpoint=correction.Task;p.speakerPending=1;
                Check(p.MuteMic() && p.Live && p.session!=null,"a correction still being checked is waited for, not cut off");
                // The next endpoint takes over the barrier while the press waits.
                if(change!="none")p.checkingEndpoint=correction.Task;
                Check(!p.MuteMic(),"a second press still stops: "+change);
                p.speakerPending=0;correction.SetResult();
                for(int i=0;i<60 && p.muteCheck;i++){await Task.Delay(20);p.Now+=100;}
                Check(p.Kept && !p.Live && p.pausedTask==null && p.checkingEndpoint is null or {IsCompleted:true},"then the microphone goes off: "+change);
            }
            p=Working();p.Hearing("open the",false);p.Now=5000;Check(p.MuteMic() && !p.Live,"an old half phrase does not delay it");
            p=Working();p.speakerPending=1;Check(p.MuteMic(true) && !p.Live,"asked for by voice, or after a fault, it is immediate");
        }
    }
    static void Shortcut_keys(){
        // Polish has a letter on AltGr + N, U and more, Czech and Hungarian on I and B.
        string Free(string keys,string taken)=>string.Concat(Steering.FreeKeys(keys.ToCharArray(),k=>taken.Contains(k)));
        Check(Free("INKB","")=="INKB" && Free("INKB","I")=="NKB" && Free("INKB","INKB")=="","a key that writes a letter with AltGr is never taken");
    }
    static void Button(){
        foreach(bool mic in new[]{true,false})foreach(int state in new[]{2,3}){
            var p=Working();p.mini=true;p.mode=state;p.QueueSpeech("open Paint",null,5);
            if(!mic){p.live=null;p.micMuted=true;}
            p.TalkClick(p,new());
            Check(p.cancels==1 && p.firstTask!.IsCancellationRequested && p.session==null && !p.Live && p.pendingTurns.Count==0 && p.runs.Count==0,
                $"one press in the mini bar stops everything, state {state}, microphone {mic}");
        }
        {
            var p=Working("send the mail");p.mini=true;p.mode=4;p.consent=new();var asked=p.consent;
            p.TalkClick(p,new());
            Check(p.cancels==1 && p.session==null && !asked.Task.IsCompletedSuccessfully,"one press in the mini bar stops a waiting step");
            p=Working();p.mini=true;p.Input.Text="left over";p.TalkClick(p,new());
            Check(p.cancels==1 && p.runs.Count==0,"text left in the hidden box does not change that");
            p=Working();p.mini=p.boxOpen=true;p.Input.Text="open Paint";p.TalkClick(p.PillMic,new());
            Check(p.cancels==1 && p.runs.Count==0,"nor does an open text box");
            p=Working();p.mini=p.boxOpen=true;p.Input.Text="open Paint";p.TalkClick(p,new());
            Check(p.cancels==0 && p.Kept && p.pendingTurns.Count==1 && p.Input.Text=="","the box's own button sends");
            p=Working();p.mini=p.boxOpen=true;p.session=null;p.live=null;p.Input.Text="open Paint";p.TalkClick(p,new());
            Check(p.runs.Count==1 && !p.boxOpen,"and closes the box when it starts a new request");
            p=Working();p.TalkClick(p,new());
            Check(p.cancels==0 && p.Kept && !p.Live,"the full window's button only mutes");
            p.TalkClick(p,new());Check(p.Kept && p.Live,"and unmutes");
            p=Working();p.session=null;p.mode=1;p.TalkClick(p,new());
            Check(p.cancels==1,"with no task it ends live voice");
            p=Working();p.live=null;p.mode=1;p.TalkClick(p,new());
            Check(p.voice.Finished==1 && p.Kept,"and finishes a single recording");
        }
    }
    static void Typed_words(){
        foreach(string request in new[]{"continue to the next page","pause the video","no wait times","yes and open Paint","approve the invoice in Mail","skip to chapter two","open it","resume playback","ok open Paint"})
            foreach(bool review in new[]{false,true})
                Check(Steering.Read(request,review,false)==Steering.Say.Request,"a request, not a control word: "+request);
        Check(Steering.Read("continue",false,false)==Steering.Say.Ignore && Steering.Read("continue",false,true)==Steering.Say.Resume &&
            Steering.Read("continue",true,false)==Steering.Say.UseButton,"continue depends on what is waiting");
    }
    static async Task Holding(){
        // at 1000 the person last touched the PC. The task's checks compare with that.
        TypingHold Asked(bool acting=false){var h=new TypingHold();h.Quiet(1000,false);if(!h.Request(5,2000))throw new Exception("not held");return h;}
        string? Look(TypingHold h,uint at,long now,int x=100,int y=100,bool mouse=false,bool over=false,bool keys=false,bool ours=true,bool acting=false)=>h.Watch(at,x,y,mouse,over,keys,ours,acting,now);
        bool Ready(TypingHold h){try{h.RequireReady();return true;}catch(Exception){return false;}}
        {
            var h=Asked();
            Check(h.Holding && h.Requested && !h.Open && Ready(h),"asking holds the next checkpoint, not a step already being sent");
            var waiting=h.Wait(default);
            Look(h,2090,2100,keys:true);Look(h,2200,2210);
            Check(h.Begin(100,100,2200) && !Ready(h) && !waiting.IsCompleted,"nothing is sent while the box is open");
            h.Key(3000);h.Key(3100);
            Check(Look(h,3100,3110)==null && Look(h,3110,3300)==null,"typing in the box is not a takeover");
            Check(h.Release(3105,100,100) && Ready(h) && !h.Holding,"released");
            await waiting.WaitAsync(TimeSpan.FromSeconds(2));
            Check(h.Cover(3105,100,100).At==1000 && h.Cover(1000,100,100).At==1000,"the task sees its own last input");
            Check(h.Cover(3106,100,100).At==3106 && h.Cover(900,100,100).At==900,"any other input is still seen");
        }
        {
            var h=Asked();h.Begin(100,100,2000);h.Key(2500);h.Release(2500,100,100);
            h.Quiet(2500,false);Check(h.Request(5,4000),"typing twice");h.Begin(100,100,4000);h.Key(4100);h.Release(4100,100,100);
            Check(h.Cover(4100,100,100).At==1000 && h.Cover(2500,100,100).At==1000,"a second note continues from the same input");
            h.Quiet(5000,false);h.Request(5,6000);h.Begin(100,100,6000);h.Key(6100);h.Release(6100,100,100);
            Check(h.Cover(6100,100,100).At==5000,"input between two notes is never hidden");
        }
        foreach(var (what,stopped) in new (string,Func<TypingHold,string?>)[]{
            ("a click elsewhere",h=>Look(h,2300,2300,mouse:true)),
            ("another window",h=>Look(h,2300,2300,ours:false)),
            ("input elsewhere",h=>{Look(h,9000,9000);return Look(h,9000,9130);})}){
            var h=Asked();var waiting=h.Wait(default);Look(h,2000,2050);h.Begin(100,100,2000);h.Key(2300);
            Check(stopped(h) is {Length:>0},"stops for "+what);
            bool takeover=false;try{await waiting;}catch(InputTakeoverException){takeover=true;}
            Check(takeover && !Ready(h),"the task stops as a takeover: "+what);
            Check(h.Cover(2300,100,100).At==2300 && h.Holding && !h.Release(2300,100,100),"and nothing is covered up: "+what);
            h.Clear();Check(!h.Holding && Ready(h),"the next task starts clean");
        }
        {
            var h=Asked();h.Begin(100,100,2000);
            Check(Look(h,2000,2000,x:103,y:97)==null,"desk vibration is tolerated as before");
            Look(h,9000,9000,x:103,y:97);h.Key(9000);
            Check(Look(h,9000,9200,x:103,y:97)==null,"a key that arrives late is matched");
            h=Asked();h.Begin(100,100,2000);h.Key(2500);
            Check(!h.Release(2700,100,100) && h.Holding,"input after the last key stops the release");
        }
        {
            // Only the shortcut's own keys are explained before the box opens.
            var h=Asked();Look(h,2050,2050,keys:true);Look(h,2100,2100);
            Check(h.Cover(2100,100,100).At==1000,"the shortcut itself is not a takeover");
            Check(h.Cover(2400,300,300)==(2400u,300,300),"a mouse move before the box opens is seen by the task");
            h.Begin(300,300,2400);h.Key(3000);h.Release(3000,300,300);
            Check(h.Cover(3000,300,300).At==2400,"and stays seen after typing");
            // The way to the send button, the click, and back out.
            h=Asked();h.Begin(100,100,2000);h.Key(2500);
            Check(Look(h,2600,2600,x:400,y:300)==null && Look(h,2700,2700,x:500,y:300,mouse:true,over:true)==null && h.Open,"the send button may be clicked");
            h.Key(2800);Check(h.Cover(2800,500,300)==(1000u,100,100),"the task sees the pointer where it was");
            Check(h.Release(2800,500,300) && h.Cover(2800,500,300)==(1000u,100,100) && h.Cover(2800,502,299).X==100,"also after it goes on");
            Check(h.Cover(2800,520,300)==(1000u,520,300) && h.Cover(2900,520,300)==(2900u,520,300),"a pointer that moves again is seen");
            h.Quiet(2800,false);h.Request(5,4000);h.Begin(500,300,4000);h.Key(4100);h.Release(4100,500,300);
            Check(h.Cover(4100,500,300)==(1000u,100,100),"a second note keeps the first place");
            h=Asked();h.Begin(100,100,2000);
            Check(Look(h,2300,2300,mouse:true,over:false)!=null,"a click elsewhere still stops the task");
            h=Asked();Look(h,2000,2000);Check(Look(h,2300,2300,mouse:true,over:true)!=null,"so does any click before the box is open");
        }
        {
            var h=Asked();
            Check(Look(h,2500,2500,mouse:true,acting:true)==null && h.Requested,"a step being sent keeps its own checks");
            using var stop=new CancellationTokenSource();var waiting=h.Wait(stop.Token);stop.Cancel();
            bool ended=false;try{await waiting;}catch(OperationCanceledException){ended=true;}
            Check(ended,"stop ends a held task");
            h=Asked();Look(h,2000,2050);h.Begin(100,100,2000);
            Check(h.Watch(9000,100,100,false,false,false,true,false,9000,true)==null && h.Watch(9000,100,100,false,false,false,true,false,9300,true)==null,"a key that still waits at the box is not input elsewhere");
            Look(h,9000,9310);Check(Look(h,9000,9440)!=null,"without one it is");
            h=Asked();Look(h,2090,2100,keys:true);
            Check(h.Watch(2300,140,100,false,false,false,true,true,2310)==null && h.Release(2300,140,100) && Ready(h),"a shortcut without the box lets the task go on when its keys are up");
            Check(h.Cover(2300,140,100)==(1000u,140,100) && h.Cover(2400,140,100).At==2400,"its keys are not a takeover, a moved pointer and later input are");
            h=Asked();Look(h,2090,2100);Check(!h.Release(2300,100,100) && h.Holding,"input after the shortcut stops it");
            Check(!new TypingHold().Request(5,10),"without a known last input, typing stays a takeover");
            var held=new TypingHold();held.Quiet(1000,false);held.Quiet(1900,true);held.Request(5,2000);
            Check(held.Cover(2000,100,100).At==1000,"the shortcut's own keys are not the last input");
            // The microphone's shortcut: M is 77. Ctrl is 17 and 162, Alt 18 and 164.
            string Release(params (int[] Keys,uint At,int X)[] looks){var r=new ShortcutRelease(77);for(int i=0;i<looks.Length;i++)if(r.Foreign(looks[i].Keys,looks[i].At,looks[i].X,0))return "stop "+i;return "goes on";}
            int[] all=[17,18,77,162,164],mods=[17,18,162,164],ctrl=[17,162];
            Check(Release((all,1,0),(all,1,0),(mods,2,0),(mods,2,0),(ctrl,3,0),(ctrl,3,0))=="goes on","the shortcut's own keys come up one after the other");
            Check(Release((all,1,0),(all,40,0),(all,80,0),(all,120,0),(mods,130,0),(ctrl,140,0))=="goes on","held down, its letter repeats");
            Check(Release((all,1,0),(mods,2,0),(ctrl,3,0),([17,83,162],50,0))=="stop 3","Ctrl stays down and S is pressed");
            Check(Release((all,1,0),(ctrl,3,0),(ctrl,3,0),(ctrl,50,0),(ctrl,50,0))=="stop 4","S was gone before anyone looked, or it was the wheel");
            Check(Release((all,1,0),(mods,2,0),(mods,30,0),(ctrl,30,0),(ctrl,30,0))=="goes on","a key that came up between two looks");
            Check(Release((all,1,0),(ctrl,3,0),(ctrl,50,9),(ctrl,50,9))=="goes on","a moved pointer has its own check");
            uint near=uint.MaxValue-100;var wrap=new TypingHold();wrap.Quiet(near,false);wrap.Request(5,near+50);wrap.Begin(1,1,near+50);wrap.Key(unchecked(near+300));
            Check(wrap.Release(unchecked(near+300),100,100) && wrap.Cover(unchecked(near+300),100,100).At==near,"the Windows clock may wrap");
        }
        {
            var p=Working();Desktop.Typing.Quiet(1,false);Desktop.Typing.Request(5,2);Desktop.Typing.Begin(1,1,2);
            p.Send("open Paint");Check(p.Kept && p.finished==1 && p.pendingTurns.Count==1,"Enter adds the text and closes the hold");
            p=Working();Desktop.Typing.Quiet(1,false);Desktop.Typing.Request(5,2);Desktop.Typing.Begin(1,1,2);Desktop.Typing.Stop("mouse");
            p.Send("open Paint");Check(p.runs.Count==1 && p.pendingTurns.Count==0,"after the mouse stopped it, the text is a new request");
            p=Working();Desktop.Typing.Quiet(1,false);Desktop.Typing.Request(5,2);Desktop.Typing.Begin(1,1,2);Desktop.Typing.Stop("mouse");
            p.Send("continue");Check(p.runs.Count==0 && p.caption.Contains("Still stopping"),"continue waits until the stop has finished");
            p.Send("stop");Check(p.cancels==1 && p.session==null,"stop needs no waiting");
        }
    }
}
internal sealed class RoutedEventArgs{}
internal static class AssistantAddress{internal static string Body(string raw)=>raw.StartsWith("Godview, ")?raw[9..]:raw;}
public static partial class Desktop{
    internal static readonly TypingHold Typing=new();
    internal static bool NeedsControlIdentity(string words)=>false;
    static ControlIdentity? ReadControl(Pointing point)=>null;
    internal static Pointing? PointNow()=>null;
    internal static bool RequiresQueuePoint(string words)=>false;
}
