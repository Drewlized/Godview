namespace DrewOrbit;

// Compile the actual completion loop with a simulated dispatcher state.
// No Windows UI, microphone, model, or desktop input.
public partial class Popup{
    readonly Voice voice=new();
    sealed class Voice{internal string Language=>"en";}
    long Now,issuedAt;
    string lastLive="";
    int mode=2,phrase=1,ends,dispatches;
    CancellationTokenSource? session=new();
    Task speakerTail=Task.CompletedTask;
    TaskCompletionSource? pausedTask;
    bool StrongHold,standby;
    bool Live=true;
    TaskCompletionSource? possibleStop;
    CancellationTokenSource? holdOwner;
    void AbortUnresolved(TaskCompletionSource hold,string reason){pendingTurns.Clear();caption=reason;}
    void Run(string words,bool fromMic,Desktop.Pointing? point,int turn){
        if(words!=expected || !fromMic || turn!=5)throw new Exception("lost queued request");
        dispatches++;
    }
    string caption="",said="",expected="next";
    void Caption(string text)=>caption=text;
    void NotHeard(HearReason why,string? words=null){caption=BarStory.Text(why);said=words??"";}
    void Flow(int id,string stage){}
    void ResetTurns()=>ClearQueuedSpeech();
    void Cancel(object? sender,object e){ResetTurns();EndTurn();}
    void CutReply(){}
    void State(int value,string label)=>mode=value;
    void EndTurn(){
        ends++;
        var ending=session;
        session=null;
        ending?.Cancel();
        pausedTask?.TrySetCanceled();
        pausedTask=null;
    }
    static void Check(bool ok,string name){
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static async Task Main(){
        Check(ThumbnailTiming.PreviewSize(1920,1080)==(1280,720),"thumbnail model receives a smaller whole frame");
        Check(ThumbnailTiming.PreviewSize(1080,1920)==(720,1280),"portrait preview preserves aspect");
        Check(ThumbnailTiming.PreviewSize(960,600)==(960,600),"small preview unchanged");
        foreach(bool slow in new[]{false,true}){
            int cap=slow?37000:15000;
            Check(ThumbnailTiming.ReadBudget(0,slow)==cap && ThumbnailTiming.ReadBudget(cap-1,slow)==1 &&
                  ThumbnailTiming.ReadBudget(cap,slow)==0 && ThumbnailTiming.ReadBudget(-1,slow)==0,
                  "reserve time to recheck the tab and video before clicking, slow="+slow);
            var p=new Popup();
            using var owner=p.session!;
            p.QueueSpeech("queued after thumbnail",null,5);
            var late=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int inputs=0;
            CancellationToken read=default;
            try{
                inputs+=await ReadThumbnail(ct=>{read=ct;return late.Task;},Environment.TickCount64-cap+90,slow,owner.Token)
                    .WaitAsync(TimeSpan.FromSeconds(2));
            }catch(PlanningTimeout){p.EndForTakeover(owner);}
            late.SetResult(1);
            Check(read.IsCancellationRequested && inputs==0 && p.dispatches==0 && p.pendingTurns.Count==0 &&
                p.ends==1,"late thumbnail cannot act or replay a queued request, slow="+slow);
            try{
                await ReadThumbnail<int>(_=>throw new Exception("stale frame reached inference"),Environment.TickCount64-cap,slow,default);
                throw new Exception("stale frame accepted");
            }catch(PlanningTimeout){Check(true,"expired thumbnail rejected before inference, slow="+slow);}
            Check(await ReadThumbnail(_=>Task.FromResult(1),Environment.TickCount64,slow,default)==1,"timely thumbnail, slow="+slow);
        }
        foreach(string outcome in new[]{"late","takeover","replace","inner timeout","ready"}){
            var p=new Popup();
            using var owner=p.session!;
            using var replacement=new CancellationTokenSource();
            for(int i=0;i<3;i++)p.QueueSpeech("queued "+i,null,i);
            Check(p.pendingTurns.Count==3,"three dependent requests "+outcome);
            var delayed=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken read=default;
            int actions=0;
            async Task Attempt(){
                try{
                    actions+=await ControlPlan(ct=>{
                        read=ct;
                        if(outcome=="inner timeout")throw new TimeoutException();
                        return outcome=="ready"?Task.FromResult(1):delayed.Task;
                    },owner.Token,outcome=="late"?40:2000);
                }catch(PlanningTimeout){
                    p.EndForTakeover(owner);
                }catch(OperationCanceledException)when(owner.IsCancellationRequested){}
            }
            var attempt=Attempt();
            if(outcome=="takeover")p.EndForTakeover(owner);
            if(outcome=="replace"){p.session=replacement;owner.Cancel();}
            await attempt.WaitAsync(TimeSpan.FromSeconds(1));
            delayed.TrySetResult(1);
            bool interrupted=outcome!="ready",replaced=outcome=="replace";
            Check(actions==(interrupted?0:1) && read.IsCancellationRequested==interrupted &&
                p.pendingTurns.Count==(interrupted && !replaced?0:3) && p.dispatches==0 &&
                (!replaced || p.session==replacement && !replacement.IsCancellationRequested),
                "control proposal cannot act late or clear a new session "+outcome);
        }
        foreach(var correction in new[]{"scratch that","Scratch that.","actually…","No, I meant:","instead!","correction —","scratch that!\t"}){
            var p=new Popup();
            using var owner=p.session!;
            for(int i=0;i<3;i++)p.SubmitSpeech("queued "+i,null,i);
            p.SubmitSpeech(correction,null,5);
            Check(owner.IsCancellationRequested && p.pendingTurns.Count==0 && p.dispatches==0 &&
                p.mode==1 && p.lastLive=="","standalone correction "+correction);
        }
        foreach(var (words,replacement) in new[]{
            ("actually, open Mail","open Mail"),("Scratch that. Select 12","Select 12"),
            ("no, I meant: do not click","do not click"),("instead .NET",".NET"),
            ("correction -2","-2"),("actually open A, B","open A, B")}){
            var p=new Popup{expected=replacement};
            using var owner=p.session!;
            for(int i=0;i<3;i++)p.SubmitSpeech("queued "+i,null,i);
            p.SubmitSpeech(words,null,5);
            Check(p.dispatches==1 && p.pendingTurns.Count==0 && owner.IsCancellationRequested &&
                p.lastLive==words,"replacement "+words);
        }
        var literal=new Popup();
        literal.SubmitSpeech("type scratch that",null,5);
        Check(literal.pendingTurns.Peek().words=="type scratch that" && literal.ends==0,"literal dictation");
        // A queued request is a correction target only while the request survives.
        foreach(string outcome in new[]{"accepted","capacity","expiry","discarded","withdrawn","unclear","fresh after expiry"}){
            var p=new Popup{Now=100};
            using var owner=p.session!;
            if(outcome=="capacity")for(int i=0;i<MostQueued;i++)p.SubmitSpeech("queued "+i,null,i);
            if(outcome=="fresh after expiry"){p.SubmitSpeech("click save",null,1);p.Now+=15001;}
            p.SubmitSpeech("set the volume to 20",null,10);
            if(outcome=="expiry")p.ExpireQueuedSpeech(p.Now+QueueLife+1);
            if(outcome=="discarded")p.ClearQueuedSpeech();
            if(outcome=="withdrawn")p.SubmitSpeech("scratch that",null,11);
            if(outcome=="unclear")p.SubmitSpeech("open the first tab, not the first one",null,11);
            bool accepted=outcome is "accepted" or "fresh after expiry";
            var fix=SpokenRepair.Resolve("wait, 30",p.priorSpeech,true,p.replacementExpected);
            Check((fix.Text=="set the volume to 30")==accepted && p.dispatches==0 &&
                (accepted || p.priorSpeech=="" && !p.replacementExpected) &&
                p.pendingTurns.Count==(accepted?1:outcome=="capacity"?MostQueued:0),
                "correction context after "+outcome);
        }
        {
            var p=new Popup{Now=100};
            using var owner=p.session!;
            for(int i=0;i<MostQueued-1;i++)p.SubmitSpeech("queued "+i,null,i);
            p.SubmitSpeech("set the volume to 20",null,10);
            var accepted=p.pendingTurns.ToArray();
            p.SubmitSpeech("open Notepad",null,11);
            Check(p.caption==BarStory.Text(HearReason.QueueFull) && p.said=="open Notepad" &&
                accepted.Length==MostQueued && accepted[^1]==("set the volume to 20",null,100L,10),
                "unrelated request rejected after volume request fills queue");
            p.SubmitSpeech("wait, 30",null,12);
            Check(p.pendingTurns.SequenceEqual(accepted) && p.dispatches==0 && !owner.IsCancellationRequested,
                "fragment after rejection cannot retarget the last accepted volume request");
        }
        foreach(int id in new[]{5,-5}){
            var p=new Popup{Now=100};
            using var owner=p.session!;
            p.SubmitSpeech("set the volume to 20",null,id);
            p.Now+=id<0?TypedLifetimeMs:QueueLife;
            Check(!p.ExpireQueuedSpeech(p.Now) && p.priorSpeech=="set the volume to 20","kept through lifetime "+id);
            p.Now++;
            p.SubmitSpeech("then 30",null,6);
            Check(p.pendingTurns.All(q=>q.words!="set the volume to 30") && p.priorSpeech!="set the volume to 30" && p.dispatches==0,
                "expired request cannot rewrite a fresh fragment "+id);
        }
        {
            var p=new Popup{Now=100};
            using var owner=p.session!;
            p.SubmitSpeech("set the volume to 20",null,10);
            p.Now+=QueueLife+1;
            p.SubmitSpeech("wait, 30",null,11);
            Check(p.caption==BarStory.Text(HearReason.QueueExpired) && p.pendingTurns.Count==0 && p.dispatches==0,
                "numeric correction after expiry reports the expired queue without dispatch");
        }
        {
            var p=new Popup{Now=100,priorSpeech="set the volume to 20",priorAt=100};
            using var owner=p.session!;
            p.TakeBackSpeech();
            Check(SpokenRepair.Resolve("30",p.priorSpeech,false,p.replacementExpected).Text=="set the volume to 30",
                "an explicit correction of the current task still accepts a replacement value");
        }
        {
            var p=new Popup{Now=100};
            using var owner=p.session!;
            p.SubmitSpeech("click save",null,4);p.Now+=15001;
            p.SubmitSpeech("type this",null,5);
            Check(p.priorSpeech=="" && p.pendingTurns.Count==0 && p.dispatches==0,"dependent request declined after expiry");
        }
        var full=new Popup{Now=100};
        var pointer=new Desktop.Pointing(1,new(-10,20),new(-1200,0,1200,800),100,5,"Document");
        Check(pointer.Matches(pointer with{At=8099,Cursor=new(-4,26)}),"negative display and tolerated drift");
        Check(!pointer.Matches(null) && !pointer.Matches(pointer with{At=99}) && !pointer.Matches(pointer with{At=8100}),"missing, future and expired pointer");
        Check(!pointer.Matches(pointer with{Process=6}) && !pointer.Matches(pointer with{Title="Other"}),"same handle changed process or title");
        Check(!pointer.Matches(pointer with{Window=2}) && !pointer.Matches(pointer with{Area=new(-1200,1,1200,800)}),"replaced or moved window");
        Check(!pointer.Matches(pointer with{Cursor=new(-3,20)}),"seven pixel drift");
        var edge=pointer with{Cursor=new(-1,20)};
        Check(!edge.Matches(edge with{Cursor=new(0,20)}),"one pixel outside window");
        var original=new Desktop.ControlIdentity("42.13",5,50005,"Details","link",-20,10,50,30,"/one");
        Desktop.Reader=()=>original;
        var guarded=new Popup();
        using(var guardOwner=guarded.session!){
            guarded.QueueSpeech("click that",pointer,5);
            var bound=guarded.pendingTurns.Peek().point!;
            Check(bound.QueuedControl!=null && await bound.QueuedControl==original,"identity bound at admission");
            Check(await bound.VerifyQueuedControl(default),"same control at release");
            foreach(var changed in new Desktop.ControlIdentity?[]{
                original with{RuntimeId="42.14"},original with{Process=10},original with{Role=50000},
                original with{Name="Delete"},original with{AutomationId="different"},
                original with{Left=-19},original with{Width=49},original with{Destination="/two"},null}){
                Desktop.Reader=()=>changed;
                Check(!await bound.VerifyQueuedControl(default) && !bound.AcceptsControl(changed),
                    "reject changed or missing control "+(changed?.Name??"missing"));
            }
            Desktop.Reader=()=>throw new InvalidOperationException();
            Check(!await bound.VerifyQueuedControl(default),"provider fault blocks queued click");
            using var stop=new CancellationTokenSource();
            stop.Cancel();
            try{await bound.VerifyQueuedControl(stop.Token);throw new Exception("accepted cancellation");}
            catch(OperationCanceledException){Check(true,"cancelled verification");}
            using var release=new ManualResetEventSlim();
            var retired=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Desktop.Reader=()=>{release.Wait(TimeSpan.FromSeconds(3));retired.TrySetResult();return original;};
            try{Check(!await bound.VerifyQueuedControl(default),"slow provider cannot authorize");}
            finally{release.Set();}
            await retired.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Desktop.Reader=()=>original;
            Check(await bound.VerifyQueuedControl(default),"fresh read after slow provider");
        }
        foreach(var state in new[]{"present","missing","stop","pause"}){
            var p=new Popup{expected="click that",Now=100};
            using var owner=p.session!;
            var initial=new TaskCompletionSource<Desktop.ControlIdentity?>();
            Desktop.Observation=pointer;
            p.pendingTurns.Enqueue(("click that",pointer with{QueuedControl=initial.Task},100,5));
            var completing=p.FinishWithSpeech(owner);
            Check(!completing.IsCompleted && !owner.IsCancellationRequested,"retain pending read "+state);
            if(state=="stop")owner.Cancel();
            if(state=="pause")p.pausedTask=new();
            initial.SetResult(state=="missing"?null:original);
            if(state=="pause"){
                Check(!completing.IsCompleted && p.dispatches==0,"pause during initial read");
                p.pausedTask!.SetResult();
            }
            await completing.WaitAsync(TimeSpan.FromSeconds(2));
            Check(p.dispatches==(state is "present" or "pause"?1:0),"initial read outcome "+state);
        }
        foreach(string scenario in new[]{"stable","missing","lost","changed title","expired","drift","different process","neighbor"}){
            var p=new Popup{expected="click that",Now=100};
            using var owner=p.session!;
            Desktop.Reader=()=>scenario=="neighbor"?original with{Width=11}:original;
            p.SubmitSpeech("click that",scenario=="missing"?null:pointer,5);
            p.QueueSpeech("dependent",null,6);
            Desktop.Observation=scenario switch{
                "lost"=>null,
                "changed title"=>pointer with{Title="New tab"},
                "expired"=>pointer with{At=8100},
                "drift"=>pointer with{Cursor=new(-20,20)},
                "neighbor"=>pointer with{Cursor=new(-9,20)},
                "different process"=>pointer with{Process=10},
                _=>pointer
            };
            await p.FinishWithSpeech(owner);
            Check(scenario=="stable"?p.dispatches==1 && p.pendingTurns.Count==1:
                p.dispatches==0 && p.pendingTurns.Count==0 && p.caption==BarStory.Text(HearReason.PointerMoved) && p.lastLive=="" && p.priorSpeech=="",
                "queued pointer "+scenario);
        }
        Desktop.Observation=null;
        full.QueueSpeech("next",pointer,5);
        full.QueueSpeech("second",null,6);
        for(int i=0;i<MostQueued-3;i++)full.QueueSpeech("more "+i,null,20+i);
        full.QueueSpeech("third",null,7);
        full.Now=200;
        full.QueueSpeech("fourth",null,8);
        Check(full.pendingTurns.Count==MostQueued && full.caption==BarStory.Text(HearReason.QueueFull) && full.said=="fourth","full queue names the request it can't add");
        Check(full.lastLive=="third" && full.issuedAt==100,"rejection preserves repeat filter");
        Check(full.pendingTurns.Peek()==("next",pointer,100L,5),"head retains pointing context and timestamp");
        await full.FinishWithSpeech(full.session!);
        Check(full.dispatches==1 && full.pendingTurns.Peek().id==6,"capacity release preserves FIFO");
        full.session=new();
        full.QueueSpeech("fourth",null,9);
        Check(full.lastLive=="fourth" && full.issuedAt==200 && full.pendingTurns.Last().id==9,"retry after capacity release");
        full.Now=100+QueueLife;
        Check(!full.ExpireQueuedSpeech(full.Now) && full.pendingTurns.Count==MostQueued,"a long task doesn't drop what waits behind it");
        full.Now++;
        full.QueueSpeech("press it",null,10);
        Check(full.pendingTurns.Count==0 && full.caption==BarStory.Text(HearReason.QueueExpired) && full.said=="second","expired full queue rejects dependent continuation");
        Check(full.lastLive=="" && full.issuedAt==0,"expired sequence can be repeated");
        full.QueueSpeech("fourth",null,11);
        Check(full.pendingTurns.Count==1 && full.pendingTurns.Peek().id==11,"fresh repeat after expiry");
        full.Now+=QueueLife+1;
        full.QueueSpeech("open notepad",null,12);
        Check(full.pendingTurns.Count==1 && full.pendingTurns.Peek().id==12,"a new request stays when older ones are too old");
        foreach(string words in new[]{"close it","delete the file","send the message","click save","type hello"}){
            var old=new Popup();
            old.pendingTurns.Enqueue((words,null,0,5));
            Check(!old.ExpireQueuedSpeech(15000) && old.ExpireQueuedSpeech(15001) && old.said==words,"too old after 15 seconds: "+words);
            old.session!.Dispose();
        }
        full.ClearQueuedSpeech();
        Check(full.lastLive=="" && full.pendingTurns.Count==0,"reset revokes queued repeat suppression");
        full.lastLive="already dispatched";
        full.ClearQueuedSpeech();
        Check(full.lastLive=="already dispatched","empty reset preserves dispatched repeat protection");
        foreach(var action in new[]{"resume","stop","replace","pause again","fault","cancel tail","timeout"}){
            var p=new Popup();
            p.pendingTurns.Enqueue(("next",null,0,5));
            using var owner=p.session!;
            var first=new TaskCompletionSource();
            p.speakerTail=first.Task;
            var done=p.FinishWithSpeech(owner);
            Check(!done.IsCompleted && p.dispatches==0,"await initial final "+action);
            var pause=p.pausedTask=new();
            first.SetResult();
            Check(!done.IsCompleted && p.ends==0 && p.dispatches==0,"pause arrived during final "+action);
            p.Now=5000;
            if(action=="stop")owner.Cancel();
            else if(action=="replace"){
                p.session=new();
                owner.Cancel();
            }else{
                var later=new TaskCompletionSource();
                p.speakerTail=later.Task;
                pause.SetResult();
                Check(!done.IsCompleted && p.dispatches==0,"wait for newer final "+action);
                if(action=="pause again")p.pausedTask=new();
                if(action=="fault")later.SetException(new IOException());
                else if(action=="cancel tail")later.SetCanceled();
                else{
                    if(action=="timeout"){p.Now+=12001;p.speakerTail=new TaskCompletionSource().Task;}
                    later.SetResult();
                }
                if(action=="pause again"){
                    Check(!done.IsCompleted && p.ends==0,"second pause retained");
                    p.pausedTask!.SetResult();
                }
            }
            await done.WaitAsync(TimeSpan.FromSeconds(2));
            bool success=action is "resume" or "pause again";
            Check(p.dispatches==(success?1:0) && p.ends==(action=="replace"?0:1) &&
                p.pendingTurns.Count==(action=="replace"?1:0),"completion "+action);
            if(action=="timeout")Check(p.caption==BarStory.Text(HearReason.ComputerBusy),"timeout feedback");
            if(action=="replace")p.session!.Dispose();
        }

        foreach(bool replace in new[]{false,true}){
            var p=new Popup();
            using var owner=p.session!;
            using var replacement=new CancellationTokenSource();
            var delayed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            p.speakerTail=delayed.Task;
            p.QueueSpeech("next",null,5);
            var done=p.FinishWithSpeech(owner);
            if(replace)p.session=replacement;
            Check(p.EndForTakeover(owner)==!replace && p.Live && p.pendingTurns.Count==(replace?1:0),
                "input takeover applies only to its own task, replace="+replace);
            delayed.SetResult();
            await done.WaitAsync(TimeSpan.FromSeconds(2));
            Check(p.dispatches==0 && owner.IsCancellationRequested!=replace && p.ends==(replace?0:1) &&
                (!replace || p.session==replacement && !replacement.IsCancellationRequested),
                $"delayed takeover replace={replace} ended={p.ends} dispatched={p.dispatches} cancelled={owner.IsCancellationRequested}");
        }
        foreach(string outcome in new[]{"stop","release","another hold","new final","replace","expire"}){
            var p=new Popup();
            using var owner=p.session!;
            p.pendingTurns.Enqueue(("next",null,0,5));
            var hold=p.possibleStop=new();
            p.holdOwner=owner;
            var done=p.FinishWithSpeech(owner);
            Check(!done.IsCompleted && p.dispatches==0 && p.session==owner && p.ends==0,
                "retain owner for a partial interruption "+outcome);
            if(outcome=="stop")owner.Cancel();
            else if(outcome=="replace"){
                p.session=new();
                owner.Cancel();
            }else{
                if(outcome=="expire")p.Now=QueueLife+1;
                var later=new TaskCompletionSource();
                p.possibleStop=outcome=="another hold"?later:null;
                if(outcome=="new final")p.speakerTail=later.Task;
                hold.SetResult();
                if(outcome is "another hold" or "new final"){
                    Check(!done.IsCompleted && p.dispatches==0,"recheck "+outcome);
                    p.possibleStop=null;
                    later.SetResult();
                }
            }
            await done.WaitAsync(TimeSpan.FromSeconds(2));
            bool resumed=outcome is "release" or "another hold" or "new final";
            Check(p.dispatches==(resumed?1:0) && p.ends==(outcome=="replace"?0:1) &&
                p.pendingTurns.Count==(outcome=="replace"?1:0),"partial interruption outcome "+outcome);
            if(outcome=="replace")p.session!.Dispose();
        }
        foreach(string state in new[]{"fresh","expired","standby","disabled","held stop","empty"}){
            var p=new Popup{Now=state=="expired"?QueueLife+1:QueueLife,standby=state=="standby",
                Live=state!="disabled",StrongHold=state=="held stop",possibleStop=state=="held stop"?new():null};
            using var owner=p.session!;
            if(state!="empty")p.pendingTurns.Enqueue(("next",null,0,5));
            p.pausedTask=new();
            var done=p.FinishWithSpeech(owner);
            Check(!done.IsCompleted && p.dispatches==0,"initial pause "+state);
            p.pausedTask.SetResult();
            await done.WaitAsync(TimeSpan.FromSeconds(2));
            Check(p.ends==1 && p.dispatches==(state=="fresh"?1:0),"queue admission "+state);
            if(state=="expired")Check(p.caption==BarStory.Text(HearReason.QueueExpired) && p.pendingTurns.Count==0,"expired request cleared");
            if(state=="held stop")Check(p.caption=="task ended","unresolved stop owns completion");
        }
    }
}

public static partial class Desktop{
    internal static bool NeedsControlIdentity(string words)=>words=="click that";
    internal static Func<ControlIdentity?> Reader=()=>null;
    static ControlIdentity? ReadControl(Pointing point)=>Reader();
    internal static Pointing? Observation;
    internal static Pointing? PointNow()=>Observation;
    internal static bool RequiresQueuePoint(string words)=>words=="click that";
}
