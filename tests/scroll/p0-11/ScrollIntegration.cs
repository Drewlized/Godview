using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Automation;

namespace DrewOrbit;

// Calls the actual production scroll path; the browser publishes synthetic
// pixel offsets independently of UIA. No real profiles, external sites or input hooks.
internal static class ScrollIntegration
{
    sealed record Sample(string Page, string Layout, int Y, int A, int B, int C, int Ends, int CMax,int X,int AX,int ItemVisible,int ItemActivations,int CX,int AXMax,int LateFired=0,long ReceivedAt=0);
    sealed record StopOnMove(int StartingY,CancellationTokenSource Source,bool Horizontal=false,bool SearchPane=false);
    static StopOnMove? stopOnMove;
    static long cancellationAt;
    static volatile bool requestChildEdge,requestRightEdge;
    static long scrollEndReceivedAt;
    static volatile Sample? latest;
    static volatile bool navigate;
    static volatile string desiredLayout="page";
    static int received;
    static int pauseTelemetryRequested;
    static volatile bool profileTelemetry;
    static long telemetryParseBytes,telemetryParseCount;
    // Instrumentation is injected into BOTH throwaway source copies by the
    // PowerShell harness. No telemetry or timing code is compiled into Release.
    static long stageAt;
    static bool timing;
    // Separate diagnostic window, with preallocated storage and no logging
    // on the measured path. Existing timing block does not collect these.
    static bool allocationStagesActive;
    static long allocationStageAt;
    static int allocationStageCount;
    static readonly string[] allocationStageNames={"focus","target","pre_dispatch","dispatch","settle","final","epilogue"};
    static readonly long[] allocationStageBytes=new long[allocationStageNames.Length];
    static void AllocationMark(string name){
        if(!allocationStagesActive)return;
        int i=allocationStageCount;
        if(i>=allocationStageNames.Length || name!=allocationStageNames[i])
            throw new InvalidOperationException("Allocation stage order changed: "+name);
        long now=GC.GetAllocatedBytesForCurrentThread();
        allocationStageBytes[i]=now-allocationStageAt;
        allocationStageAt=now;
        allocationStageCount=i+1;
    }
    static double waitMs;
    static int waitCount;
    static readonly System.Collections.Generic.List<double> waitSamples=new();
    static readonly System.Collections.Generic.List<int> waitCounts=new();
    internal static void WaitSample(CancellationToken token){
        if(!timing){token.WaitHandle.WaitOne(30);return;}
        long start=Stopwatch.GetTimestamp();
        token.WaitHandle.WaitOne(30);
        waitMs+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        waitCount++;
    }
    static readonly System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<double>> stageSamples=new();
    internal static void Mark(string name){
        if(allocationStagesActive)AllocationMark(name);
        if(Volatile.Read(ref activeTrace) is {} trace){
            if(name=="pre_dispatch")Interlocked.Exchange(ref trace.PreDispatchStage,Stopwatch.GetTimestamp());
            if(name=="dispatch")Interlocked.Exchange(ref trace.PostDispatchStage,Stopwatch.GetTimestamp());
        }
        if(!timing)return;
        if(name=="dispatch"){waitMs=0;waitCount=0;}
        if(name=="settle"){waitSamples.Add(waitMs);waitCounts.Add(waitCount);}
        long now=Stopwatch.GetTimestamp();
        if(!stageSamples.TryGetValue(name,out var samples))stageSamples[name]=samples=new();
        samples.Add(Stopwatch.GetElapsedTime(stageAt,now).TotalMilliseconds);
        stageAt=now;
    }
    static Action<bool>? fenceBarrier;
    static Action? returnBarrier;
    static int fenceNativeEntries;
    internal static void FenceBarrier(bool recorded)=>Volatile.Read(ref fenceBarrier)?.Invoke(recorded);
    internal static void NativeEntered(){
        if(Volatile.Read(ref fenceBarrier)!=null||Volatile.Read(ref returnBarrier)!=null)Interlocked.Increment(ref fenceNativeEntries);
        if(Volatile.Read(ref activeTrace) is {} trace)
            Interlocked.Exchange(ref trace.DispatchBegin,Stopwatch.GetTimestamp());
    }
    internal static void NativeReturned(){
        if(Volatile.Read(ref activeTrace) is {} trace)
            Interlocked.Exchange(ref trace.Dispatch,Stopwatch.GetTimestamp());
        Volatile.Read(ref returnBarrier)?.Invoke();
    }
    static EventObservation? activeTrace;
    static int requestedTraceId; // accessed only through Volatile.Read/Write
    static int traceSequence;
    sealed record DomObservation(int Id,double Origin,double Armed,double Sent,double FirstMove,double LastMove,double End,int EndCount,int Y,long Receipt);
    static volatile DomObservation? latestTrace;
    static long armSentAt;
    static void PrintStages(string variant){
        Require(waitSamples.Count==21&&waitCounts.Count==21,"Missing wait measurements");
        var waits=waitSamples.Skip(1).OrderBy(x=>x).ToArray();
        var counts=waitCounts.Skip(1).OrderBy(x=>x).ToArray();
        Console.WriteLine($"WAIT_BREAKDOWN variant={variant} cold_ms={waitSamples[0]:F1} warm_median_ms={(waits[9]+waits[10])/2:F1} warm_p95_ms={waits[18]:F1} median_count={(counts[9]+counts[10])/2.0:F1}");
        foreach(var pair in stageSamples){
            var a=pair.Value.OrderBy(x=>x).ToArray();
            Require(a.Length==21,"Missing stage samples: "+pair.Key);
            var warm=pair.Value.Skip(1).OrderBy(x=>x).ToArray();
            Console.WriteLine($"STAGE variant={variant} name={pair.Key} cold_ms={pair.Value[0]:F3} warm_median_ms={(warm[9]+warm[10])/2:F3} warm_p95_ms={warm[18]:F3} n={warm.Length}");
        }
    }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);

    static void Require(bool ok,string reason){if(!ok)throw new Exception(reason);}
    // Reflection keeps the original comparison baseline independently compilable.
    static Func<int,TReceipt?,TGrant?> AdaptGrant<TReceipt,TGrant>(Func<int,object?,object?> source)
        where TReceipt:class where TGrant:class => (i,r)=>(TGrant?)source(i,r);
    static Sample Await(Func<Sample,bool> predicate,string reason,int ms=6000){
        Sample? matched=null;
        Require(SpinWait.SpinUntil(()=>{
            var sample=latest;
            if(sample==null||!predicate(sample))return false;
            matched=sample;return true;
        },ms),reason);
        // Return the actual sample that satisfied the predicate. Reading
        // latest a second time could silently substitute a different sample.
        return matched!;
    }

    // Test-only calibration: compare notification delivery and read-only
    // polling on the same known pane while the production path still uses
    // its full ordinary guard/settlement logic. No event is a proof of success.
    sealed record TracePoll(long Tick,double Position,double Size,bool Valid);
    sealed record TraceEvent(long Tick,double Value);
    sealed record LiveScrollPair(double Position,double Size);
    sealed class EventObservation(double initial,double initialSize,string mode){
        internal readonly double Initial=initial,InitialSize=initialSize;
        internal readonly string Mode=mode;
        internal int EventWakeups;
        internal long ShadowProposal;
        internal readonly long Started=Stopwatch.GetTimestamp();
        internal long FirstEvent,FirstPoll,Dispatch,DispatchBegin,PreDispatchStage,PostDispatchStage,RequestEntry,MethodEntry,MethodReturn;
        internal int Events,PollCount,DomCount,Id,Direction;
        internal readonly System.Collections.Concurrent.ConcurrentQueue<DomObservation> Dom=new();
        internal readonly System.Collections.Concurrent.ConcurrentQueue<TracePoll> Polls=new();
        internal readonly System.Collections.Concurrent.ConcurrentQueue<TraceEvent> Notifications=new();
    }
    static void ProbeScrollEvents(nint window,string variant,Func<string,string> execute){
        desiredLayout="single";
        Await(t=>t.Layout=="single"&&t.A==0&&t.Y==0,"Event probe pane unavailable");
        Thread.Sleep(450);
        using var ready=new ManualResetEvent(false);
        using var stop=new ManualResetEvent(false);
        EventObservation? active=null;
        LiveScrollPair? livePair=null;
        // No wait handle accessed from provider callbacks; notifications are
        // hints only. One bounded monitor pulse, never a UIA call on callback.
        object wakeGate=new();
        int wakeSequence=0;
        Exception? observerFailure=null;
        string? registrationFailure=null;
        var observerThread=new Thread(()=>{
            System.Windows.Automation.AutomationElement? target=null;
            bool registered=false;
            System.Windows.Automation.AutomationPropertyChangedEventHandler observer=(sender,e)=>{
                // Do not query UIA, invoke application code, or signal a
                // disposable wait handle in an asynchronous provider callback.
                var observation=Volatile.Read(ref active);
                if(observation==null||e.Property!=System.Windows.Automation.ScrollPattern.VerticalScrollPercentProperty||
                    e.NewValue is not double value||!double.IsFinite(value))return;
                long tick=Stopwatch.GetTimestamp();
                int count=Interlocked.Increment(ref observation.Events);
                if(count<=256)observation.Notifications.Enqueue(new TraceEvent(tick,value));
                if(value!=observation.Initial)Interlocked.CompareExchange(ref observation.FirstEvent,tick,0);
                if(observation.Mode=="event"){
                    lock(wakeGate){wakeSequence++;Monitor.Pulse(wakeGate);}
                }
            };
            try{
                var windowRoot=System.Windows.Automation.AutomationElement.FromHandle(window);
                var filter=new System.Windows.Automation.AndCondition(
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.NameProperty,"Primary pane"),
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.IsScrollPatternAvailableProperty,true));
                var found=windowRoot.FindAll(System.Windows.Automation.TreeScope.Descendants,filter);
                Require(found.Count==1,"Event calibration pane was not uniquely grounded");
                target=found[0];
                var pattern=(System.Windows.Automation.ScrollPattern)target.GetCurrentPattern(System.Windows.Automation.ScrollPattern.Pattern);
                Volatile.Write(ref livePair,new LiveScrollPair(pattern.Current.VerticalScrollPercent,pattern.Current.VerticalViewSize));
                try{
                    System.Windows.Automation.Automation.AddAutomationPropertyChangedEventHandler(target,
                        System.Windows.Automation.TreeScope.Element,observer,System.Windows.Automation.ScrollPattern.VerticalScrollPercentProperty);
                    registered=true;
                }catch(InvalidOperationException e){registrationFailure=e.Message;}
                catch(COMException e){registrationFailure=e.Message;}
                ready.Set();
                var paired=new System.Windows.Automation.CacheRequest{
                    TreeScope=System.Windows.Automation.TreeScope.Element,
                    AutomationElementMode=System.Windows.Automation.AutomationElementMode.None};
                paired.Add(System.Windows.Automation.ScrollPattern.VerticalScrollPercentProperty);
                paired.Add(System.Windows.Automation.ScrollPattern.VerticalViewSizeProperty);
                EventObservation? previousObservation=null;
                double lastPosition=double.NaN;
                long changedAt=0,lastPoll=0;
                int stable=0,postDispatchPolls=0,seenWake=0;
                bool invalid=false;
                while(!stop.WaitOne(0)){
                    var current=Volatile.Read(ref active);
                    if(!ReferenceEquals(current,previousObservation)){
                        previousObservation=current;lastPosition=current?.Initial??double.NaN;
                        changedAt=0;stable=0;postDispatchPolls=0;invalid=false;
                        lock(wakeGate)seenWake=wakeSequence;
                    }
                    int interval=current!=null&&current.Mode!="fixed"&&changedAt!=0&&
                        Stopwatch.GetElapsedTime(changedAt).TotalMilliseconds>=90?60:30;
                    bool woke=false;
                    lock(wakeGate){
                        if(!stop.WaitOne(0)&&!(current?.Mode=="event"&&seenWake!=wakeSequence))
                            Monitor.Wait(wakeGate,interval);
                        woke=current?.Mode=="event"&&seenWake!=wakeSequence;
                        seenWake=wakeSequence;
                    }
                    if(stop.WaitOne(0))break;
                    // Coalesce event bursts and impose a 10ms minimum cadence.
                    if(woke&&lastPoll!=0){
                        int rest=(int)Math.Ceiling(10-Stopwatch.GetElapsedTime(lastPoll).TotalMilliseconds);
                        if(rest>0&&stop.WaitOne(rest))break;
                    }
                    var snapshot=target.GetUpdatedCache(paired);
                    var cachedPosition=snapshot.GetCachedPropertyValue(System.Windows.Automation.ScrollPattern.VerticalScrollPercentProperty,true);
                    var cachedRange=snapshot.GetCachedPropertyValue(System.Windows.Automation.ScrollPattern.VerticalViewSizeProperty,true);
                    double value=cachedPosition is double p?p:double.NaN;
                    double range=cachedRange is double r?r:double.NaN;
                    Volatile.Write(ref livePair,new LiveScrollPair(value,range));
                    var observation=Volatile.Read(ref active);
                    lastPoll=Stopwatch.GetTimestamp();
                    // Never assign a read begun under a prior observation to
                        // a newer command. Notifications remain wake hints only.
                    if(observation!=null&&ReferenceEquals(current,observation)){
                        long tick=lastPoll;
                        if(woke&&ReferenceEquals(current,observation))Interlocked.Increment(ref observation.EventWakeups);
                        if(double.IsFinite(value)&&value!=observation.Initial)Interlocked.CompareExchange(ref observation.FirstPoll,tick,0);
                        var dom=latest;
                        bool valid=dom is {Layout:"single",X:0,Y:0,AX:0,B:0,C:0,CX:0};
                        if(Interlocked.Increment(ref observation.PollCount)<=256)
                            observation.Polls.Enqueue(new TracePoll(tick,double.IsFinite(value)?value:-1,double.IsFinite(range)?range:-1,valid&&double.IsFinite(value)&&double.IsFinite(range)));
                        // Actual online shadow decision (not replay and NOT a
                        // production success). Each mode sees only its own samples.
                        long dispatch=Interlocked.Read(ref observation.Dispatch);
                        if(ReferenceEquals(current,observation)&&dispatch>0&&tick>=dispatch){
                            postDispatchPolls++;
                            if(!valid||!double.IsFinite(value)||value<0||value>100||range!=observation.InitialSize||
                                (observation.Direction>0?value<lastPosition:value>lastPosition))invalid=true;
                            if(value!=lastPosition){changedAt=tick;stable=0;lastPosition=value;}else stable++;
                            bool moved=observation.Direction>0?value>observation.Initial:value<observation.Initial;
                            double elapsed=Stopwatch.GetElapsedTime(dispatch,tick).TotalMilliseconds;
                            double quiet=changedAt==0?0:Stopwatch.GetElapsedTime(changedAt,tick).TotalMilliseconds;
                            if(!invalid&&moved&&elapsed>=660&&elapsed<=1200&&stable>=4&&
                                (observation.Mode=="fixed"?postDispatchPolls>=23:quiet>=120))
                                Interlocked.CompareExchange(ref observation.ShadowProposal,tick,0);
                        }
                    }
                }
            }catch(Exception e){observerFailure=e;}
            finally{
                if(registered&&target!=null){
                    try{System.Windows.Automation.Automation.RemoveAutomationPropertyChangedEventHandler(target,observer);}
                    catch(Exception e){observerFailure??=e;}
                }
                ready.Set();
            }
        }){IsBackground=true,Name="P0-11 UIA event calibration"};
        observerThread.SetApartmentState(ApartmentState.MTA);
        observerThread.Start();
        int eventCoverage=0,pollCoverage=0;
        const int samples=12;
        string[] modes={"fixed","adaptive","event"};
        try{
            Require(ready.WaitOne(8000),"UIA event calibration registration timed out");
            Require(observerFailure==null,"UIA observer setup failed: "+observerFailure);
            Console.WriteLine($"EVENT_PROBE variant={variant} registration={(registrationFailure==null?"registered":registrationFailure)} poll_interval_ms=30");
            for(int i=0;i<samples;i++){
                int traceId=Interlocked.Increment(ref traceSequence);
                Interlocked.Exchange(ref armSentAt,0);
                Volatile.Write(ref requestedTraceId,traceId);
                Require(SpinWait.SpinUntil(()=>latestTrace?.Id==traceId,6000),"Browser trace arm acknowledgement missing");
                var ack=latestTrace!;
                long armSent=Interlocked.Read(ref armSentAt);
                Require(armSent>0&&ack.Receipt>=armSent,"Invalid trace clock bracket");
                var old=latest!;
                var initial=Volatile.Read(ref livePair);
                Require(initial!=null&&double.IsFinite(initial.Position)&&double.IsFinite(initial.Size),"UIA initial position/range unavailable");
                bool down=i%2==0;
                var observation=new EventObservation(initial!.Position,initial.Size,modes[i%3]){Id=traceId,Direction=down?1:-1};
                Volatile.Write(ref active,observation);
                Volatile.Write(ref activeTrace,observation);
                Require(execute(down?"scroll down a little":"scroll up a little")==(down?"Scrolled down.":"Scrolled up."),"Event calibration production reply");
                var seen=Await(t=>t.Layout=="single"&&(down?t.A>old.A:t.A<old.A)&&t.Ends>old.Ends,"Event calibration DOM movement absent");
                Require(seen.Y==0&&seen.X==0&&seen.AX==0&&seen.B==0&&seen.C==0&&seen.CX==0,"Event calibration wrong target/axis");
                long verified=Stopwatch.GetTimestamp();
                long returned=Interlocked.Read(ref observation.MethodReturn);
                Require(returned>0&&returned<=verified,"Invalid production method return");
                // No new input: retain all observations for a bounded window
                // so resumed motion and late/duplicate events remain visible.
                Thread.Sleep(900);
                long observationEnd=Stopwatch.GetTimestamp();
                Volatile.Write(ref active,null);
                Volatile.Write(ref activeTrace,null);
                Volatile.Write(ref requestedTraceId,0);
                long firstEvent=Interlocked.Read(ref observation.FirstEvent),firstPoll=Interlocked.Read(ref observation.FirstPoll);
                bool eventSeen=firstEvent>0&&firstEvent<=returned,pollSeen=firstPoll>0&&firstPoll<=returned;
                if(eventSeen)eventCoverage++;if(pollSeen)pollCoverage++;
                string Delay(long tick)=>tick>0&&tick<=returned?Stopwatch.GetElapsedTime(observation.Started,tick).TotalMilliseconds.ToString("F1"):"missing";
                Console.WriteLine($"EVENT_SAMPLE variant={variant} i={i+1} dom_delta={seen.A-old.A} first_event_ms={Delay(firstEvent)} first_poll_ms={Delay(firstPoll)} events={Volatile.Read(ref observation.Events)} return_ms={Stopwatch.GetElapsedTime(observation.Started,returned).TotalMilliseconds:F1}");
                long dispatch=Interlocked.Read(ref observation.Dispatch);
                Require(dispatch>0&&observation.DispatchBegin>0&&observation.MethodEntry>0&&observation.RequestEntry>0&&
                    observation.PreDispatchStage<=observation.DispatchBegin&&observation.DispatchBegin<=dispatch&&
                    dispatch<=observation.PostDispatchStage&&observation.PostDispatchStage<=returned,"Missing or misordered calibration timing mark");
                double Relative(long tick)=>(tick-dispatch)*1000.0/Stopwatch.Frequency;
                double? Optional(long tick)=>tick>0?Relative(tick):null;
                var dom=observation.Dom.ToArray().Where(d=>d.Receipt<=observationEnd&&d.Id==traceId&&d.Origin==ack.Origin).OrderBy(d=>d.Receipt).ToArray();
                var movement=dom.FirstOrDefault(d=>d.Y!=old.A);
                var complete=dom.LastOrDefault(d=>d.EndCount>0&&d.End>=d.LastMove&&d.Y!=old.A);
                var completionReceipt=complete==null?null:dom.FirstOrDefault(d=>d.EndCount==complete.EndCount&&d.End==complete.End);
                // Browser monotonic time is bracketed, not subtracted directly
                // from Stopwatch. Arm response sent <= browser arm <= ack receipt.
                double? browserEndLower=complete==null?null:Relative(armSent)+complete.End-ack.Armed;
                double? browserEndUpper=complete==null?null:Relative(ack.Receipt)+complete.End-ack.Armed;
                var traceData=new {
                    schema=2,variant,index=i+1,traceId,initial=observation.Initial,initialSize=observation.InitialSize,direction=down?1:-1,
                    observerMode=observation.Mode,eventWakeups=observation.EventWakeups,
                    shadowProposal=Optional(Interlocked.Read(ref observation.ShadowProposal)),
                    requestEntry=Relative(observation.RequestEntry),methodEntry=Relative(observation.MethodEntry),
                    dispatchBegin=Relative(observation.DispatchBegin),dispatchEnd=0,
                    dispatchTiming="external-call",preDispatchStage=Relative(observation.PreDispatchStage),
                    postDispatchStage=Relative(observation.PostDispatchStage),
                    firstIndependentMovement=movement==null?null:(double?)Relative(movement.Receipt),
                    firstUiaNotification=Optional(firstEvent),firstUiaPoll=Optional(firstPoll),
                    returned=Relative(returned),verificationComplete=Relative(verified),observationEnd=Relative(observationEnd),
                    browserCompletion=complete?.End,browserEndLower,browserEndUpper,
                    oracle=completionReceipt==null?null:(double?)Relative(completionReceipt.Receipt),
                    armSent=Relative(armSent),armAck=Relative(ack.Receipt),browserOrigin=ack.Origin,browserArmed=ack.Armed,
                    stopwatchFrequency=Stopwatch.Frequency,dispatchTick=dispatch,
                    postReturnPixelChange=dom.Where(d=>d.Receipt>=returned).Select(d=>d.Y).Distinct().Count()>1,
                    postVerificationPixelChange=dom.Any(d=>d.Receipt>=verified&&d.Y!=seen.A),
                    dom=dom.Select(d=>new {t=Relative(d.Receipt),d.Id,d.Origin,d.Armed,d.Sent,d.FirstMove,d.LastMove,d.End,d.EndCount,d.Y}).ToArray(),
                    polls=observation.Polls.ToArray().Where(p=>p.Tick<=observationEnd).Select(p=>new {t=Relative(p.Tick),pos=p.Position,size=p.Size,valid=p.Valid}).ToArray(),
                    events=observation.Notifications.ToArray().Where(e=>e.Tick<=observationEnd).Select(e=>new {t=Relative(e.Tick),value=e.Value}).ToArray()
                };
                Console.WriteLine("SETTLE_TRACE "+System.Text.Json.JsonSerializer.Serialize(traceData));
                Console.WriteLine("ONLINE_SHADOW "+System.Text.Json.JsonSerializer.Serialize(new{
                    variant,index=i+1,mode=observation.Mode,observations=observation.PollCount,eventWakeups=observation.EventWakeups,
                    requestToFirstMovement=traceData.firstIndependentMovement-traceData.requestEntry,
                    requestToVerified=traceData.verificationComplete-traceData.requestEntry,
                    proposedAfterDispatch=traceData.shadowProposal,
                    proposalBeforeBrowserCompletion=traceData.shadowProposal.HasValue&&browserEndLower.HasValue?traceData.shadowProposal.Value<browserEndLower.Value:(bool?)null
                }));
                Require(dom.Length>0&&movement!=null&&complete!=null&&completionReceipt!=null,"Command-specific DOM trace incomplete");
                Require(!traceData.postVerificationPixelChange,"Movement resumed after independent verification");
                // Drain notifications between samples. A provider callback
                // can still be delayed; do not treat this as causal proof.
                Thread.Sleep(200);
            }
        }finally{
            Volatile.Write(ref active,null);
            Volatile.Write(ref activeTrace,null);
            Volatile.Write(ref requestedTraceId,0);
            stop.Set();
            lock(wakeGate)Monitor.Pulse(wakeGate);
            Require(observerThread.Join(10000),"UIA event calibration cleanup timed out");
        }
        Require(observerFailure==null,"UIA observer/cleanup failed: "+observerFailure);
        Console.WriteLine($"EVENT_COVERAGE variant={variant} event={eventCoverage}/{samples} poll={pollCoverage}/{samples}; observation only; production settlement unchanged");
    }

    // Real production dispatch followed by a deliberately delayed page-side
    // second movement. A finite success window cannot prove indefinite quiet.
    // This diagnostic does not change production success or settlement policy.
    static void ProbeLateMovement(string variant,Func<string,string> execute,Point pointer,string layout="late-resume"){
        bool horizontal=layout=="late-horizontal";
        int resumes=layout=="late-repeat"?2:1;
        int Offset(Sample t)=>horizontal?t.AX:t.A;
        desiredLayout=layout;
        Await(t=>t.Layout==layout&&t.A==0&&t.AX==0&&t.Y==0&&t.LateFired==0,"Late movement fixture unavailable");
        Thread.Sleep(450);
        long started=Stopwatch.GetTimestamp();
        string outcome;
        try{outcome=execute(horizontal?"scroll right a little":"scroll down a little");}
        catch(InvalidOperationException e){outcome="Refused:"+e.GetType().Name;}
        long returned=Stopwatch.GetTimestamp();
        double returnedMs=Stopwatch.GetElapsedTime(started,returned).TotalMilliseconds;
        var atReturn=latest!;
        var firstLate=Await(t=>t.Layout==layout&&t.LateFired>=1&&Offset(t)>=180,"Late scripted movement not observed",7000);
        var late=resumes==1?firstLate:Await(t=>t.Layout==layout&&t.LateFired==resumes&&Offset(t)>=340,
            "Second delayed movement not observed",7000);
        if(resumes>1)Require(late.ReceivedAt>firstLate.ReceivedAt&&Offset(late)>Offset(firstLate)+100,
            "Repeated delayed movement not independently separated");
        // Browser telemetry can arrive before or after the native return;
        // report the independently observed bracket, not a causal guarantee.
        double lateReceiptMs=Stopwatch.GetElapsedTime(started,late.ReceivedAt).TotalMilliseconds;
        Require(late.Y==0&&late.X==0&&(horizontal?late.A==0:late.AX==0)&&late.B==0&&late.C==0&&late.CX==0&&late.ItemActivations==0,
            "Late movement fixture wrong target or axis");
        Thread.Sleep(450);
        var beforeRepeat=latest!;
        bool observedAfterReturn=atReturn.LateFired==0&&late.ReceivedAt>returned&&Offset(late)>Offset(atReturn)+100;
        string staleResult="inconclusive-not-dispatched";
        // Do not send a second action when the provider may already have
        // verified the late offset before returning. Test stale continuation
        // only for a distinct, independently observed post-return change.
        if(observedAfterReturn){
            bool stale=false;
            try{execute("keep scrolling");}catch(InvalidOperationException){stale=true;}
            Thread.Sleep(450);
            var afterRepeat=latest!;
            Require(stale&&Offset(afterRepeat)==Offset(beforeRepeat)&&afterRepeat.Y==0&&afterRepeat.X==0&&
                (horizontal?afterRepeat.A==0:afterRepeat.AX==0),"Late movement left usable stale continuation");
            staleResult="refused";
        }
        Require(GetCursorPos(out var cursor)&&cursor==pointer,"Late movement fixture moved physical cursor");
        Console.WriteLine($"LATE_MOVEMENT variant={variant} layout={layout} axis={(horizontal?"horizontal":"vertical")} outcome={outcome} wrapper_returned_ms={returnedMs:F3} at_return_offset={Offset(atReturn)} late_flag_at_return={atReturn.LateFired} first_late_offset={Offset(firstLate)} first_late_receipt_ms={Stopwatch.GetElapsedTime(started,firstLate.ReceivedAt).TotalMilliseconds:F3} late_offset={Offset(late)} late_receipt_ms={lateReceiptMs:F3} observed_after_return={observedAfterReturn} stale_repeat={staleResult}");
        Console.WriteLine("PASS independent late-movement observation; stale continuation tested only after distinct post-return offset change");
    }

    // Read-only paired benchmark: same point, exact live reference and fresh
    // cached candidate. Compare returned identity after each pair, outside timing.

    // Read-only MTA experiment: compare the shared immutable CacheRequest,
    // per-thread clones, a worker-lifetime activation, and fresh definitions.
    // Every sample performs a fresh FromPoint; no target observation is reused.
    static void ProbeCacheActivationConcurrency(Point point,nint window,bool horizontal,
        int workers,int trial,int[] expectedRuntimeId,Func<Point,nint,CancellationToken,bool,AutomationElement?> liveReader)
    {
        const int perWorker=24;
        var axisProperty=horizontal?ScrollPattern.HorizontallyScrollableProperty:ScrollPattern.VerticallyScrollableProperty;
        CacheRequest CreateCache()
        {
            var cache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.Full};
            cache.Add(AutomationElement.IsOffscreenProperty);
            cache.Add(AutomationElement.IsEnabledProperty);
            cache.Add(AutomationElement.BoundingRectangleProperty);
            cache.Add(AutomationElement.NativeWindowHandleProperty);
            cache.Add(AutomationElement.IsScrollPatternAvailableProperty);
            cache.Add(axisProperty);
            return cache;
        }
        AutomationElement? ReadOwner(CacheRequest cache,bool activate,out int depth,out int clientCalls)
        {
            AutomationElement? node;
            if(activate)
            {
                using(cache.Activate())
                    node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
            }
            else node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
            clientCalls=1;
            for(depth=0;node!=null&&depth<32;depth++)
            {
                var off=node.GetCachedPropertyValue(AutomationElement.IsOffscreenProperty);
                var enabled=node.GetCachedPropertyValue(AutomationElement.IsEnabledProperty);
                var box=node.GetCachedPropertyValue(AutomationElement.BoundingRectangleProperty);
                var hwnd=node.GetCachedPropertyValue(AutomationElement.NativeWindowHandleProperty);
                var pattern=node.GetCachedPropertyValue(AutomationElement.IsScrollPatternAvailableProperty,true);
                var axis=node.GetCachedPropertyValue(axisProperty,true);
                if(off is bool isOffscreen&&enabled is bool isEnabled&&box is System.Windows.Rect bounds&&
                    hwnd is int nativeHwnd&&!isOffscreen&&isEnabled&&bounds.Contains(point.X,point.Y))
                {
                    // Match production ScrollOwnerBatchedCore semantics: a provider
                    // may return NotSupported for cached pattern/axis properties.
                    // Only then fall back to a fresh live pattern query; never treat
                    // a missing cached value as a positive capability.
                    if(pattern is true&&axis is true)return node;
                    if((pattern is not bool||pattern is true&&axis is not bool)&&
                        node.TryGetCurrentPattern(ScrollPattern.Pattern,out var raw)&&
                        (horizontal?((ScrollPattern)raw).Current.HorizontallyScrollable:((ScrollPattern)raw).Current.VerticallyScrollable))
                        return node;
                }
                // The native HWND is a root boundary, not an equality predicate:
                // Chromium descendants can legitimately expose child HWNDs.
                if(hwnd is int rootHwnd&&rootHwnd==window.ToInt64())break;
                node=TreeWalker.ControlViewWalker.GetParent(node,cache);
                clientCalls++;
            }
            depth=-1;
            return null;
        }

        var sharedSetupBefore=GC.GetAllocatedBytesForCurrentThread();
        var shared=CreateCache();
        using(shared.Activate())_ = AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
        long sharedSetupBytes=GC.GetAllocatedBytesForCurrentThread()-sharedSetupBefore;
        long cloneSetupBefore=GC.GetAllocatedBytesForCurrentThread();
        var clones=Enumerable.Range(0,workers).Select(_=>shared.Clone()).ToArray();
        long cloneSetupBytes=GC.GetAllocatedBytesForCurrentThread()-cloneSetupBefore;

        void Run(string mode)
        {
            var latency=Enumerable.Range(0,workers).Select(_=>new double[perWorker]).ToArray();
            var allocated=Enumerable.Range(0,workers).Select(_=>new long[perWorker]).ToArray();
            var depths=Enumerable.Range(0,workers).Select(_=>new int[perWorker]).ToArray();
            var calls=Enumerable.Range(0,workers).Select(_=>new int[perWorker]).ToArray();
            var activationSetupBytes=new long[workers];
            var activationSetupMs=new double[workers];
            var errors=new Exception?[workers];
            using var process=System.Diagnostics.Process.GetCurrentProcess();
            process.Refresh();
            var cpuBefore=process.TotalProcessorTime;
            long memoryBefore=process.PrivateMemorySize64,workingBefore=process.WorkingSet64;
            int handlesBefore=process.HandleCount,threadsBefore=process.Threads.Count;
            var threads=new Thread[workers];
            using var startTogether=new Barrier(workers);
            using var budget=new CancellationTokenSource(TimeSpan.FromSeconds(45));

            for(int worker=0;worker<workers;worker++)
            {
                int index=worker;
                threads[worker]=new Thread(()=>
                {
                    try
                    {
                        void Sample(int sample,CacheRequest? definition,bool fresh,bool activate)
                        {
                            long bytesBefore=GC.GetAllocatedBytesForCurrentThread();
                            long tick=Stopwatch.GetTimestamp();
                            int depth=-1,clientCalls=-1;
                            AutomationElement? found;
                            if(mode=="live")
                                found=liveReader(point,window,budget.Token,horizontal);
                            else{
                                var cache=fresh?CreateCache():definition!;
                                found=ReadOwner(cache,activate,out depth,out clientCalls);
                            }
                            latency[index][sample]=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
                            allocated[index][sample]=GC.GetAllocatedBytesForCurrentThread()-bytesBefore;
                            depths[index][sample]=depth;
                            calls[index][sample]=clientCalls;
                            // Independently compare exact owner identity outside timed discovery.
                            if(found==null||!expectedRuntimeId.SequenceEqual(found.GetRuntimeId()))
                                throw new InvalidOperationException($"Cache activation benchmark owner mismatch (mode={mode}, worker={index}, sample={sample}, depth={depth}).");
                        }

                        if(mode=="thread-persistent")
                        {
                            var definition=clones[index];
                            long bytesBefore=GC.GetAllocatedBytesForCurrentThread();
                            long tick=Stopwatch.GetTimestamp();
                            using(definition.Activate())
                            {
                                activationSetupBytes[index]=GC.GetAllocatedBytesForCurrentThread()-bytesBefore;
                                activationSetupMs[index]=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
                                if(!startTogether.SignalAndWait(TimeSpan.FromSeconds(10)))throw new TimeoutException("Cache benchmark start barrier");
                                for(int n=0;n<perWorker;n++)Sample(n,definition,false,false);
                            }
                        }
                        else
                        {
                            CacheRequest? definition=mode switch
                            {
                                "shared-per-call"=>shared,
                                "thread-clone-per-call"=>clones[index],
                                _=>null
                            };
                            if(!startTogether.SignalAndWait(TimeSpan.FromSeconds(10)))throw new TimeoutException("Cache benchmark start barrier");
                            for(int n=0;n<perWorker;n++)
                                Sample(n,definition,mode=="fresh-per-call",true);
                        }
                    }
                    catch(Exception ex){errors[index]=new InvalidOperationException($"Cache activation benchmark worker failed (mode={mode}, worker={index}).",ex);}
                });
                threads[worker].IsBackground=true;
                threads[worker].SetApartmentState(ApartmentState.MTA);
                threads[worker].Start();
            }

            long joinStart=Stopwatch.GetTimestamp();
            foreach(var thread in threads){
                int remaining=Math.Max(0,45000-(int)Stopwatch.GetElapsedTime(joinStart).TotalMilliseconds);
                if(!thread.Join(remaining))throw new TimeoutException("Dedicated MTA cache worker did not retire within shared budget.");
            }
            var failure=errors.FirstOrDefault(x=>x!=null);
            if(failure!=null)throw new InvalidOperationException("Cache activation benchmark worker failed.",failure);
            process.Refresh();
            double cpuMs=(process.TotalProcessorTime-cpuBefore).TotalMilliseconds;
            var allLatency=latency.SelectMany(x=>x).OrderBy(x=>x).ToArray();
            var allAllocated=allocated.SelectMany(x=>x).OrderBy(x=>x).ToArray();
            var allDepths=depths.SelectMany(x=>x).OrderBy(x=>x).ToArray();
            int totalClientCalls=mode=="live"?-1:calls.SelectMany(x=>x).Sum();
            long perCallTotal=allocated.SelectMany(x=>x).Sum();
            long modeSetup=mode switch
            {
                "shared-per-call"=>sharedSetupBytes,
                "thread-clone-per-call"=>cloneSetupBytes,
                "thread-persistent"=>cloneSetupBytes+activationSetupBytes.Sum(),
                _=>0
            };
            double P(double p)=>allLatency[Math.Clamp((int)Math.Ceiling(p*allLatency.Length)-1,0,allLatency.Length-1)];
            long MedianBytes=allAllocated[allAllocated.Length/2];
            int MedianDepth=allDepths[allDepths.Length/2];
            double[] first=latency.Select(x=>x[0]).OrderBy(x=>x).ToArray();
            double[] warm=latency.SelectMany(x=>x.Skip(1)).OrderBy(x=>x).ToArray();
            Console.WriteLine($"CACHE_ACTIVATION_BENCH mode={mode} trial={trial} workers={workers} n={allLatency.Length} first_worker_sample_p50_ms={first[(first.Length-1)/2]:F3} later_sample_p50_ms={warm[(warm.Length-1)/2]:F3} activation_setup_ms={activationSetupMs.Sum():F3} private_delta={process.PrivateMemorySize64-memoryBefore} working_delta={process.WorkingSet64-workingBefore} handle_delta={process.HandleCount-handlesBefore} thread_delta={process.Threads.Count-threadsBefore} p50_ms={P(.50):F3} p95_ms={P(.95):F3} p99_ms={P(.99):F3} max_ms={allLatency[^1]:F3} median_per_call_bytes={MedianBytes} per_call_total_bytes={perCallTotal} setup_bytes={modeSetup} cpu_ms={cpuMs:F3} uia_client_api_calls={totalClientCalls} median_depth={MedianDepth} failures=0");
        }

        string[] modes={"shared-per-call","thread-clone-per-call","thread-persistent","fresh-per-call","live"};
        // Rotate starting mode by worker count, reverse the second block.
        // Fresh worker groups in each mode, not a machine-cold COM process.
        int offset=Array.IndexOf(new[]{1,2,4,8},workers);
        for(int i=0;i<modes.Length;i++)
            Run(modes[(offset+(trial==0?i:modes.Length-1-i))%modes.Length]);
    }

    static void ProbeOwnerReads(nint window,string variant,Point pointer){
        var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
        var batched=typeof(Desktop).GetMethod("ScrollOwnerBatched",flags);
        if(batched==null)return;
        var direct=typeof(Desktop).GetMethod("ScrollOwner",flags)!;
        var live=direct.CreateDelegate<Func<Point,nint,CancellationToken,bool,System.Windows.Automation.AutomationElement?>>();
        var batch=batched.CreateDelegate<Func<Point,nint,CancellationToken,bool,System.Windows.Automation.AutomationElement?>>();
        var reuseMethod=typeof(Desktop).GetMethod("ScrollOwnerBatchedReusable",flags)!;
        var reuse=reuseMethod.CreateDelegate<Func<Point,nint,CancellationToken,bool,System.Windows.Automation.AutomationElement?>>();
        var readers=new[]{live,batch,reuse};
        foreach(string layout in new[]{"single","nested","mixed"}){
            desiredLayout=layout;
            Await(t=>t.Layout==layout&&t.A==0&&t.Y==0&&t.AX==0&&t.C==0,"Read-only owner fixture unavailable");
            Thread.Sleep(450);
            var root=System.Windows.Automation.AutomationElement.FromHandle(window);
            string name=layout=="nested"?"Nested child":"Primary pane";
            var target=root.FindFirst(System.Windows.Automation.TreeScope.Descendants,
                new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.NameProperty,name));
            Require(target!=null,"Read-only benchmark pane unavailable");
            var box=target!.Current.BoundingRectangle;
            var point=new Point((int)(box.X+box.Width*.5),(int)(box.Y+box.Height*.5));
            foreach(bool horizontal in layout=="mixed"?new[]{false,true}:new[]{false}){
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
                var l=live(point,window,timeout.Token,horizontal);
                var b=batch(point,window,timeout.Token,horizontal);
                var r=reuse(point,window,timeout.Token,horizontal);
                Require(l!=null&&b!=null&&r!=null&&System.Windows.Automation.Automation.Compare(l,b)&&
                    System.Windows.Automation.Automation.Compare(l,r),"Batched warmup differs from live owner");
                const int samples=24;
                var elapsed=new double[3,samples];var allocated=new long[3,samples];
                int[][] orders={new[]{0,1,2},new[]{2,1,0},new[]{1,2,0},new[]{0,2,1},new[]{2,0,1},new[]{1,0,2}};
                for(int i=0;i<samples;i++){
                    System.Windows.Automation.AutomationElement?[] results=new System.Windows.Automation.AutomationElement?[3];
                    for(int j=0;j<3;j++){
                        int mode=orders[i%6][j];
                        var read=readers[mode];
                        long before=GC.GetAllocatedBytesForCurrentThread(),tick=Stopwatch.GetTimestamp();
                        results[mode]=read(point,window,timeout.Token,horizontal);
                        elapsed[mode,i]=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
                        allocated[mode,i]=GC.GetAllocatedBytesForCurrentThread()-before;
                    }
                    Require(results.All(e=>e!=null)&&System.Windows.Automation.Automation.Compare(results[0],results[1])&&
                        System.Windows.Automation.Automation.Compare(results[0],results[2]),"Batched owner identity differs");
                }
                for(int mode=0;mode<3;mode++){
                    var times=Enumerable.Range(0,samples).Select(i=>elapsed[mode,i]).OrderBy(x=>x).ToArray();
                    var bytes=Enumerable.Range(0,samples).Select(i=>allocated[mode,i]).OrderBy(x=>x).ToArray();
                    Console.WriteLine($"OWNER_READ_BENCH variant={variant} layout={layout} horizontal={horizontal} mode={(mode==0?"live":mode==1?"batched":"reusable")} n={samples} median_ms={(times[11]+times[12])/2:F3} p95_ms={times[22]:F3} median_managed_bytes={(bytes[11]+bytes[12])/2.0:F1}");
                }
                // Separately compare fresh cached property snapshots on this
                // known pane; None cannot be used as a live traversal handle.
                var prop=horizontal?System.Windows.Automation.ScrollPattern.HorizontalScrollPercentProperty:System.Windows.Automation.ScrollPattern.VerticalScrollPercentProperty;
                var size=horizontal?System.Windows.Automation.ScrollPattern.HorizontalViewSizeProperty:System.Windows.Automation.ScrollPattern.VerticalViewSizeProperty;
                var full=new System.Windows.Automation.CacheRequest{TreeScope=System.Windows.Automation.TreeScope.Element,
                    AutomationElementMode=System.Windows.Automation.AutomationElementMode.Full};
                full.Add(prop);full.Add(size);
                var none=full.Clone();none.AutomationElementMode=System.Windows.Automation.AutomationElementMode.None;
                var snapshots=new[]{full,none};
                var snapMs=new double[2,samples];var snapBytes=new long[2,samples];
                for(int i=0;i<samples;i++){
                    (double Pos,double Size)[] result=new (double,double)[2];
                    for(int j=0;j<2;j++){
                        int mode=(i+j)%2;
                        long before=GC.GetAllocatedBytesForCurrentThread(),tick=Stopwatch.GetTimestamp();
                        var fresh=l!.GetUpdatedCache(snapshots[mode]);
                        var p=fresh.GetCachedPropertyValue(prop,true);var v=fresh.GetCachedPropertyValue(size,true);
                        snapMs[mode,i]=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
                        snapBytes[mode,i]=GC.GetAllocatedBytesForCurrentThread()-before;
                        Require(p is double&&v is double,"Cached pane values unsupported");
                        result[mode]=((double)p,(double)v);
                    }
                    Require(result[0]==result[1],"Full and None snapshot differ");
                }
                for(int mode=0;mode<2;mode++){
                    var times=Enumerable.Range(0,samples).Select(i=>snapMs[mode,i]).OrderBy(x=>x).ToArray();
                    var bytes=Enumerable.Range(0,samples).Select(i=>snapBytes[mode,i]).OrderBy(x=>x).ToArray();
                    Console.WriteLine($"SNAPSHOT_READ_BENCH variant={variant} layout={layout} horizontal={horizontal} mode={(mode==0?"full":"none")} n={samples} median_ms={(times[11]+times[12])/2:F3} median_managed_bytes={(bytes[11]+bytes[12])/2.0:F1}");
                }
                // A dedicated MTA owns its own objects and cache definitions.
                // Measure separate startup and read roundtrip; don't marshal UIA
                // elements between apartments or terminate a blocked thread.
                if(layout=="single"&&!horizontal){
                    Exception? mtaError=null;
                    double[] mtaMs=new double[samples];long[] mtaBytes=new long[samples];
                    var threadStart=Stopwatch.GetTimestamp();double mtaStartup=0;
                    var worker=new Thread(()=>{
                        try{
                            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));
                            var own=reuse(point,window,stop.Token,horizontal);
                            if(own==null)throw new InvalidOperationException("MTA owner unavailable");
                            var identity=own.GetRuntimeId();
                            mtaStartup=Stopwatch.GetElapsedTime(threadStart).TotalMilliseconds;
                            for(int i=0;i<samples;i++){
                                long before=GC.GetAllocatedBytesForCurrentThread(),tick=Stopwatch.GetTimestamp();
                                var fresh=reuse(point,window,stop.Token,horizontal);
                                mtaMs[i]=Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
                                mtaBytes[i]=GC.GetAllocatedBytesForCurrentThread()-before;
                                if(fresh==null||!identity.SequenceEqual(fresh.GetRuntimeId()))throw new InvalidOperationException("MTA owner changed");
                            }
                        }catch(Exception e){mtaError=e;}
                    }){IsBackground=true,Name="P011 read-only owner MTA"};
                    worker.SetApartmentState(ApartmentState.MTA);worker.Start();
                    Require(worker.Join(30000),"Dedicated read-only MTA timed out; no thread termination");
                    Require(mtaError==null,"Dedicated read-only MTA failed: "+mtaError?.GetType().Name);
                    Array.Sort(mtaMs);Array.Sort(mtaBytes);
                    Console.WriteLine($"MTA_OWNER_BENCH startup_ms={mtaStartup:F3} n={samples} median_ms={(mtaMs[11]+mtaMs[12])/2:F3} median_managed_bytes={(mtaBytes[11]+mtaBytes[12])/2.0:F1}; separately scheduled, not matched IPC");
                    if(variant=="candidate"){
                        var runtimeId=l!.GetRuntimeId();
                        foreach(int workerCount in new[]{1,2,4,8})
                            for(int trial=0;trial<2;trial++)
                                ProbeCacheActivationConcurrency(point,window,horizontal,workerCount,trial,runtimeId,live);
                    }
                }
            }
            Require(latest is {A:0,Y:0,X:0,AX:0,C:0,CX:0,ItemActivations:0}&&GetCursorPos(out var cursor)&&cursor==pointer,"Read-only probe changed fixture or cursor");
        }
        Console.WriteLine("PASS live vs batched owner identity; read-only fixture, no dispatch");
    }

    // Separate, ordinary standard-user WPF process. Independent offsets are
    // read directly from the control, not from the UIA provider under test.
    sealed record NativeSample(double X,double Y,double MaxX,double MaxY,int Sequence);
    static volatile NativeSample? nativeLatest;
    static int RunNativeWpf(string root){
        var app=new System.Windows.Application();
        var window=new System.Windows.Window{
            Title="Godview P0-11 native WPF fixture",Width=740,Height=530,
            WindowStartupLocation=System.Windows.WindowStartupLocation.CenterScreen};
        var content=new System.Windows.Controls.StackPanel{Width=1800};
        for(int i=0;i<120;i++)
            content.Children.Add(new System.Windows.Controls.TextBlock{Text="Synthetic native row "+i,Height=36,Margin=new System.Windows.Thickness(8)});
        var scroll=new System.Windows.Controls.ScrollViewer{
            Content=content,
            HorizontalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Visible,
            VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Visible,
            CanContentScroll=false};
        System.Windows.Automation.AutomationProperties.SetName(scroll,"P0-11 native viewport");
        window.Content=scroll;
        using var client=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromSeconds(3)};
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        bool sending=false;int sequence=0;
        timer.Tick+=async(_,_)=>{
            if(sending)return;
            sending=true;
            try{
                string F(double x)=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
                string url=root+"native?x="+F(scroll.HorizontalOffset)+"&y="+F(scroll.VerticalOffset)+
                    "&mx="+F(scroll.ScrollableWidth)+"&my="+F(scroll.ScrollableHeight)+"&seq="+(++sequence);
                using var response=await client.GetAsync(url);
                response.EnsureSuccessStatusCode();
            }catch(System.Net.Http.HttpRequestException){}
            catch(OperationCanceledException){}
            catch(ObjectDisposedException){}
            finally{sending=false;}
        };
        window.Loaded+=(_,_)=>{window.Activate();scroll.Focus();timer.Start();};
        window.Closed+=(_,_)=>timer.Stop();
        return app.Run(window);
    }
    static void ProbeNativeWpf(string root,string user,string password,string variant,Point pointer){
        nativeLatest=null;
        string exe=Environment.ProcessPath??throw new Exception("Harness executable path unavailable");
        var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,UserName=user,
            Domain=Environment.MachineName,PasswordInClearText=password,LoadUserProfile=true,
            WorkingDirectory=Path.GetDirectoryName(exe)!};
        // The optional EventPipe capture is scoped to the controller; the
        // synthetic provider has its own process and is not part of this trace.
        foreach(string key in new[]{"DOTNET_EnableEventPipe","DOTNET_EventPipeOutputPath","DOTNET_EventPipeConfig","DOTNET_EventPipeCircularMB","DOTNET_EventPipeOutputStreaming"})
            info.Environment.Remove(key);
        info.ArgumentList.Add("--native-wpf-fixture");info.ArgumentList.Add(root);
        using var child=Process.Start(info)??throw new Exception("Native fixture startup failed");
        NativeSample AwaitNative(Func<NativeSample,bool> predicate,string error){
            Require(SpinWait.SpinUntil(()=>nativeLatest is {} sample&&predicate(sample),6000),error);
            return nativeLatest!;
        }
        try{
            Require(SpinWait.SpinUntil(()=>{
                child.Refresh();
                return child.HasExited||child.MainWindowTitle=="Godview P0-11 native WPF fixture";
            },30000)&&!child.HasExited,"Native WPF fixture unavailable");
            nint hwnd=child.MainWindowHandle;
            Require(hwnd!=0,"Native fixture window unavailable");
            var initial=AwaitNative(t=>t.MaxX>0&&t.MaxY>0&&t.X==0&&t.Y==0,"Native initial offsets unavailable");
            var nativeRoot=System.Windows.Automation.AutomationElement.FromHandle(hwnd);
            var pane=nativeRoot.FindFirst(System.Windows.Automation.TreeScope.Descendants,
                new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.NameProperty,"P0-11 native viewport"));
            Require(pane!=null,"Native viewport not grounded");
            bool supports=pane!.TryGetCurrentPattern(System.Windows.Automation.ScrollPattern.Pattern,out var patternRaw);
            bool v=supports&&((System.Windows.Automation.ScrollPattern)patternRaw).Current.VerticallyScrollable;
            bool x=supports&&((System.Windows.Automation.ScrollPattern)patternRaw).Current.HorizontallyScrollable;
            Console.WriteLine($"NATIVE_PROVIDER variant={variant} type=WPF.ScrollViewer vertical={v} horizontal={x} max_x={initial.MaxX:F1} max_y={initial.MaxY:F1}");
            string Execute(string phrase,CancellationToken token=default){
                string parsed=Desktop.ScrollRequest(phrase)??throw new Exception("Native parser rejected "+phrase);
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(15000);
                string reply=Desktop.NavigateScroll(hwnd,parsed,deadline.Token);
                Console.WriteLine($"NATIVE_SCROLL variant={variant} phrase={phrase} reply={reply}");
                return reply;
            }
            if(!v){
                bool refused=false;
                try{Execute("scroll down a little");}catch(InvalidOperationException e){Console.WriteLine("NATIVE_UNSUPPORTED "+e.Message);refused=true;}
                Thread.Sleep(500);
                Require(refused&&nativeLatest is {X:0,Y:0},"Unsupported native axis moved");
                Console.WriteLine("NATIVE_CAPABILITY not verified: unsupported vertical provider, safe refusal");
                return;
            }
            Require(Execute("scroll down a little")=="Scrolled down.","WPF vertical reply");
            var down=AwaitNative(t=>t.Y>0,"Native down movement unavailable");
            Require(down.X==0,"Native vertical moved horizontal axis");
            Require(Execute("scroll up a little")=="Scrolled up.","WPF reversal reply");
            var up=AwaitNative(t=>t.Y<down.Y,"Native reversal unavailable");
            Require(up.X==0,"Native reversal moved horizontal axis");
            Console.WriteLine($"PASS WPF vertical down={down.Y:F1} up={up.Y:F1} horizontal=0");
            if(variant=="candidate"){
                if(x){
                    Require(Execute("scroll right a little")=="Scrolled right.","WPF horizontal reply");
                    var right=AwaitNative(t=>t.X>up.X,"Native horizontal movement unavailable");
                    Require(right.Y==up.Y,"Native horizontal moved vertical axis");
                    Require(Execute("scroll left a little")=="Scrolled left.","WPF horizontal reversal reply");
                    var left=AwaitNative(t=>t.X<right.X,"Native horizontal reversal unavailable");
                    Require(left.Y==up.Y,"Native horizontal reversal moved vertical axis");
                    Console.WriteLine($"PASS WPF horizontal right={right.X:F1} left={left.X:F1} vertical={left.Y:F1}");
                }else{
                    bool refused=false;
                    try{Execute("scroll right");}catch(InvalidOperationException e){Console.WriteLine("NATIVE_UNSUPPORTED "+e.Message);refused=true;}
                    Thread.Sleep(500);
                    Require(refused&&nativeLatest?.X==up.X&&nativeLatest.Y==up.Y,"Native unsupported axis moved");
                    Console.WriteLine("NATIVE_CAPABILITY horizontal unsupported, safe refusal");
                }
            }
            using var cancelled=new CancellationTokenSource();cancelled.Cancel();
            bool stopped=false;
            var before=nativeLatest!;
            try{Execute("scroll down",cancelled.Token);}catch(OperationCanceledException){stopped=true;}
            Thread.Sleep(500);
            Require(stopped&&nativeLatest?.X==before.X&&nativeLatest.Y==before.Y,"Native pre-cancelled request moved");
            bool stale=false;
            try{Execute("keep scrolling");}catch(InvalidOperationException e){stale=e.Message.Contains("context changed");}
            Thread.Sleep(500);
            Require(stale&&nativeLatest?.X==before.X&&nativeLatest.Y==before.Y,"Native stale repeat moved");
            Require(GetCursorPos(out var after)&&after==pointer,"Native fixture moved physical cursor");
            Console.WriteLine("PASS WPF pre-cancel, stale continuation and physical cursor");
        }finally{
            // Only the child created above; never close any unrelated app.
            if(!child.HasExited)child.CloseMainWindow();
            if(!child.WaitForExit(5000)){child.Kill(true);child.WaitForExit(5000);}
        }
    }

    static async Task Serve(HttpListener server,string fixture){
        const string telemetry = """
<script>
let sending=false,ends=0,traceId=0,armedAt=0,firstMove=-1,lastMove=-1,endAt=-1,endCount=0,pauseUntil=0;
document.addEventListener('scroll',e=>{
 if(traceId&&e.target===document.getElementById('a')){
  const t=performance.now();if(firstMove<0)firstMove=t;lastMove=t;
 }
},true);
document.addEventListener('scrollend',e=>{
 if(traceId&&firstMove>=0&&e.target===document.getElementById('a')){
  endAt=performance.now();endCount++;
 }
},true);
// scrollend is a test-only independent completion signal, not a production
// shortcut or an instruction to trust an arbitrary website.
document.addEventListener('scrollend',()=>ends++,true);
async function report(){
 if(sending||performance.now()<pauseUntil)return;sending=true;
 try{
  let q=new URLSearchParams({page:new URLSearchParams(location.search).get('page')||'A',
   y:Math.round(scrollY),a:Math.round(document.getElementById('a')?.scrollTop??0),
   b:Math.round(document.getElementById('b')?.scrollTop??0),
   c:Math.round(document.getElementById('c')?.scrollTop??0),layout:document.getElementById('layout').value,ends,
   cmax:document.getElementById('c')?document.getElementById('c').scrollHeight-document.getElementById('c').clientHeight:0,
   x:Math.round(scrollX),ax:Math.round(document.getElementById('a')?.scrollLeft??0),
   itemvisible:(()=>{const el=document.getElementById('reveal-target');if(!el)return 0;const r=el.getBoundingClientRect(),x=r.x+r.width/2,y=r.y+r.height/2;
   return x>=0&&y>=0&&x<innerWidth&&y<innerHeight&&el.contains(document.elementFromPoint(x,y))?1:0})(),
   itemactivations:document.getElementById('reveal-target')?.dataset.activations??0,
   cx:Math.round(document.getElementById('c')?.scrollLeft??0),
   axmax:document.getElementById('a')?document.getElementById('a').scrollWidth-document.getElementById('a').clientWidth:0,
   late:lateFired});
  if(traceId){for(const [k,v] of Object.entries({tid:traceId,origin:performance.timeOrigin,armed:armedAt,sent:performance.now(),first:firstMove,last:lastMove,end:endAt,endcount:endCount}))q.set(k,v);}
  let command=await (await fetch('/state?'+q,{cache:'no-store'})).text();
  if(command==='pause-telemetry'){
   pauseUntil=performance.now()+6500;
  }else if(command.startsWith('trace:')){
   const id=Number(command.slice(6));if(id!==traceId){traceId=id;armedAt=performance.now();firstMove=lastMove=endAt=-1;endCount=0;}
  }else if(command==='navigate'){
   let next=new URL(location.href);next.searchParams.set('page','B');location.assign(next.href);
  }else if(command.startsWith('layout:')){
   let next=new URL(location.href);next.searchParams.set('layout',command.slice(7));
   next.searchParams.set('page','C');location.assign(next.href);
  }else if(command==='child-edge'){
   const child=document.getElementById('c');
   if(child)child.scrollTo({top:child.scrollHeight,behavior:'instant'});
  }else if(command==='right-edge'){
   const pane=document.getElementById('a');
   if(pane)pane.scrollTo({left:pane.scrollWidth,behavior:'instant'});
  }
 }finally{sending=false;}
}
setInterval(report,40);report();
</script>
""";
        while(server.IsListening){
            HttpListenerContext c;
            try{c=await server.GetContextAsync();}catch(HttpListenerException) when(!server.IsListening){return;}
            string path=c.Request.Url!.AbsolutePath;
            bool measure=profileTelemetry&&path=="/state";
            long parseAllocated=measure?GC.GetAllocatedBytesForCurrentThread():0;
            string reply;
            if(path=="/native"){
                var q=c.Request.QueryString;
                double N(string key)=>double.Parse(q[key]!,System.Globalization.CultureInfo.InvariantCulture);
                nativeLatest=new NativeSample(N("x"),N("y"),N("mx"),N("my"),int.Parse(q["seq"]!));
                reply="ok";c.Response.ContentType="text/plain";
            }else if(path=="/state"){
                var q=c.Request.QueryString;
                var next=new Sample(q["page"]??"",q["layout"]??"",int.Parse(q["y"]!),int.Parse(q["a"]!),int.Parse(q["b"]!),int.Parse(q["c"]!),int.Parse(q["ends"]!),int.Parse(q["cmax"]!),int.Parse(q["x"]!),int.Parse(q["ax"]!),int.Parse(q["itemvisible"]!),int.Parse(q["itemactivations"]!),int.Parse(q["cx"]!),int.Parse(q["axmax"]!),int.Parse(q["late"]??"0"),Stopwatch.GetTimestamp());
                if(latest is {} previous && previous.Page==next.Page && previous.Layout==next.Layout && next.Ends>previous.Ends)
                    Interlocked.Exchange(ref scrollEndReceivedAt,Stopwatch.GetTimestamp());
                latest=next;
                int browserId=0;
                if(int.TryParse(q["tid"],out browserId)&&browserId>0){
                    double Number(string key)=>double.Parse(q[key]!,System.Globalization.CultureInfo.InvariantCulture);
                    var d=new DomObservation(browserId,Number("origin"),Number("armed"),Number("sent"),Number("first"),Number("last"),Number("end"),int.Parse(q["endcount"]!),next.A,Stopwatch.GetTimestamp());
                    latestTrace=d;
                    if(Volatile.Read(ref activeTrace) is {} trace&&trace.Id==browserId&&Interlocked.Increment(ref trace.DomCount)<=256)
                        trace.Dom.Enqueue(d);
                }
                Interlocked.Increment(ref received);
                var stop=Volatile.Read(ref stopOnMove);
                if(stop!=null && (stop.SearchPane?next.Layout=="search"&&next.A!=stop.StartingY:
                    stop.Horizontal?next.Layout=="mixed"&&next.AX!=stop.StartingY:next.Layout=="page"&&next.Y!=stop.StartingY) &&
                   ReferenceEquals(Interlocked.CompareExchange(ref stopOnMove,null,stop),stop)){
                    Interlocked.Exchange(ref cancellationAt,Stopwatch.GetTimestamp());
                    stop.Source.Cancel();
                }
                reply=navigate && next.Page=="A"?"navigate":next.Layout!=desiredLayout?"layout:"+desiredLayout:
                    requestChildEdge && next.Layout=="nested" && next.C<next.CMax?"child-edge":
                    requestRightEdge && next.Layout=="mixed" && next.AX<next.AXMax?"right-edge":"ok";
                if(next.Layout=="page"&&reply=="ok"&&Interlocked.Exchange(ref pauseTelemetryRequested,0)==1)
                    reply="pause-telemetry";
                int wanted=Volatile.Read(ref requestedTraceId);
                if(next.Layout=="single"&&wanted!=browserId&&reply=="ok"){
                    if(wanted>0)Interlocked.CompareExchange(ref armSentAt,Stopwatch.GetTimestamp(),0);
                    reply="trace:"+wanted;
                }
                c.Response.ContentType="text/plain";
            }else{
                reply=fixture+telemetry;
                c.Response.ContentType="text/html; charset=utf-8";
            }
            var bytes=Encoding.UTF8.GetBytes(reply);
            c.Response.Headers["Cache-Control"]="no-store";
            c.Response.ContentLength64=bytes.Length;
            if(measure){
                Interlocked.Add(ref telemetryParseBytes,GC.GetAllocatedBytesForCurrentThread()-parseAllocated);
                Interlocked.Increment(ref telemetryParseCount);
            }
            try{await c.Response.OutputStream.WriteAsync(bytes);}catch(HttpListenerException){}
            finally{c.Response.Close();}
        }
    }

    [STAThread]
    public static int Main(string[] args){
        if(args.Length==2&&args[0]=="--native-wpf-fixture"){
            if(!Uri.TryCreate(args[1],UriKind.Absolute,out var loopback)||loopback.Scheme!="http"||!loopback.IsLoopback)
                throw new ArgumentException("Synthetic fixture requires loopback HTTP");
            return RunNativeWpf(args[1]);
        }
        if(args.Length!=5 || args[3] is not ("baseline" or "candidate") ||
            !int.TryParse(args[4],out int sustained) || sustained is not (0 or 100 or 500 or 1000))
            throw new ArgumentException("Chrome, temporary user, fixture file, variant, sustained sample count required");
        bool baseline=args[3]=="baseline";
        if(!baseline) AuthorityStampPrototype.Run();
        string password=Console.ReadLine()??throw new Exception("Missing temporary account input");
        using var port=new TcpListener(IPAddress.Loopback,0);port.Start();
        string root="http://127.0.0.1:"+((IPEndPoint)port.LocalEndpoint).Port+"/";port.Stop();
        using var server=new HttpListener();server.Prefixes.Add(root);server.Start();
        var serving=Serve(server,File.ReadAllText(args[2]));
        var area=Screen.PrimaryScreen!.WorkingArea;
        Require(area.Width>=700 && area.Height>=500,"Display too small for scroll fixture");
        string profile=Path.Combine(@"C:\Users",args[1],"AppData","Local",Guid.NewGuid().ToString("N"));
        var start=new ProcessStartInfo(args[0]){UseShellExecute=false,UserName=args[1],
            Domain=Environment.MachineName,PasswordInClearText=password,LoadUserProfile=true,
            WorkingDirectory=Path.GetDirectoryName(args[0])!};
        foreach(var a in new[]{"--user-data-dir="+profile,"--no-first-run","--no-default-browser-check",
            "--disable-background-networking","--force-renderer-accessibility","--disable-features=Translate",
            "--window-position="+(area.X+10)+","+(area.Y+10),"--window-size=740,530",root+"?layout=page"})
            start.ArgumentList.Add(a);
        using var chrome=Process.Start(start)??throw new Exception("Chrome startup failed");
        try{
            Require(SpinWait.SpinUntil(()=>{
                chrome.Refresh();return chrome.HasExited || chrome.MainWindowTitle.Contains("Godview P0-11");
            },30000)&&!chrome.HasExited,"Fixture Chrome unavailable");
            nint h=chrome.MainWindowHandle;
            Require(h!=0&&SetWindowPos(h,0,area.X+10,area.Y+10,area.Width-20,area.Height-20,0x0014),"Cannot place fixture");
            Await(s=>s.Page=="A"&&s.Y==0,"Initial page telemetry unavailable");
            Thread.Sleep(800);
            Console.WriteLine($"Chrome={chrome.MainModule?.FileVersionInfo.FileVersion} display={area}");
            bool profileCore=false;
            string Run(string phrase,Action? before=null,CancellationToken token=default){
                stageAt=Stopwatch.GetTimestamp();
                if(Volatile.Read(ref activeTrace) is {} entryTrace)Interlocked.Exchange(ref entryTrace.RequestEntry,stageAt);
                string parsed=Desktop.ScrollRequest(phrase)??throw new Exception("Parser rejected: "+phrase);
                Mark("parse");
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(15000);
                Mark("setup");
                var clock=Stopwatch.StartNew();
                var currentTrace=Volatile.Read(ref activeTrace);
                if(currentTrace!=null)Interlocked.Exchange(ref currentTrace.MethodEntry,Stopwatch.GetTimestamp());
                if(profileCore){
                    allocationStageCount=0;
                    allocationStagesActive=true;
                }
                long coreBefore=profileCore?GC.GetAllocatedBytesForCurrentThread():0;
                allocationStageAt=coreBefore;
                string result;
                long methodReturned,coreAllocated=0;
                try{
                    result=Desktop.NavigateScroll(h,parsed,timeout.Token,before);
                    methodReturned=Stopwatch.GetTimestamp();
                    if(profileCore){
                        AllocationMark("epilogue");
                        coreAllocated=allocationStageAt-coreBefore;
                    }
                }finally{allocationStagesActive=false;}
                if(profileCore){
                    Require(allocationStageCount==allocationStageNames.Length,"Missing allocation stage marks");
                    Require(allocationStageBytes.Sum()==coreAllocated,"Allocation stage total mismatch");
                    Console.WriteLine($"PROFILE_CORE variant={args[3]} phrase={phrase} calling_thread_managed_bytes={coreAllocated}");
                    for(int stage=0;stage<allocationStageNames.Length;stage++)
                        Console.WriteLine($"PROFILE_STAGE variant={args[3]} name={allocationStageNames[stage]} bytes={allocationStageBytes[stage]}");
                }
                if(currentTrace!=null)Interlocked.Exchange(ref currentTrace.MethodReturn,methodReturned);
                Console.WriteLine($"SCROLL phrase={phrase} parsed={parsed} reply={result} ms={clock.ElapsedMilliseconds}");
                return result;
            }
            Require(GetCursorPos(out var pointer),"Cannot sample physical pointer");
            // Warm the same production path before the timed block. Twenty alternating
            // moves keep the page away from its boundaries and exercise immediate turns.
            timing=true;
            Require(Run("scroll down")=="Scrolled down.","Benchmark warmup failed");
            Await(s=>s.Y>0,"Benchmark warmup offset unavailable");
            var times=new double[20];
            var completionLag=new System.Collections.Generic.List<double>();
            using var self=Process.GetCurrentProcess();
            self.Refresh();long cpuStart=self.TotalProcessorTime.Ticks, memoryStart=self.PrivateMemorySize64;
            long peakWorking=self.WorkingSet64;
            long allocationStart=GC.GetTotalAllocatedBytes(true);
            int handlesStart=self.HandleCount,threadsStart=self.Threads.Count;
            int peakHandles=handlesStart,peakThreads=threadsStart;
            for(int i=0;i<times.Length;i++){
                var old=latest!;
                bool upDirection=i%2==0;
                var clock=Stopwatch.StartNew();
                Require(Run(upDirection?"scroll up":"scroll down")==(upDirection?"Scrolled up.":"Scrolled down."),"Benchmark reply");
                var observed=Await(t=>t.Page=="A" && (upDirection?t.Y<old.Y:t.Y>old.Y),"Benchmark pixel movement");
                Require(observed.A==0&&observed.B==0,"Unexpected pane movement during benchmark");
                times[i]=clock.Elapsed.TotalMilliseconds;
                long done=Interlocked.Read(ref scrollEndReceivedAt);
                if(observed.Ends>old.Ends && done>0)
                    completionLag.Add(Stopwatch.GetElapsedTime(done).TotalMilliseconds);
                self.Refresh();peakWorking=Math.Max(peakWorking,self.WorkingSet64);
                peakHandles=Math.Max(peakHandles,self.HandleCount);
                peakThreads=Math.Max(peakThreads,self.Threads.Count);
            }
            timing=false;
            self.Refresh();
            long allocationDelta=GC.GetTotalAllocatedBytes(true)-allocationStart;
            int handleDelta=self.HandleCount-handlesStart,threadDelta=self.Threads.Count-threadsStart;
            PrintStages(args[3]);
            var lags=completionLag.OrderBy(x=>x).ToArray();
            if(lags.Length>0)Console.WriteLine($"DOM_END variant={args[3]} observed={lags.Length}/{times.Length} lag_median_ms={lags[lags.Length/2]:F1} lag_min_ms={lags[0]:F1} lag_max_ms={lags[^1]:F1} telemetry_interval_ms=40");
            else Console.WriteLine($"DOM_END variant={args[3]} observed=0/{times.Length}; no event evidence");
            self.Refresh();Array.Sort(times);
            Console.WriteLine($"BENCH variant={args[3]} n={times.Length} median_ms={(times[9]+times[10])/2:F1} p95_ms={times[18]:F1} min_ms={times[0]:F1} max_ms={times[19]:F1} cpu_ms={TimeSpan.FromTicks(self.TotalProcessorTime.Ticks-cpuStart).TotalMilliseconds:F1} private_delta_bytes={self.PrivateMemorySize64-memoryStart} sampled_peak_working_bytes={peakWorking}");
            Console.WriteLine($"RESOURCES variant={args[3]} n={times.Length} p99_nearest_rank_ms={times[(int)Math.Ceiling(times.Length*.99)-1]:F1} allocated_process_bytes={allocationDelta} handle_delta={handleDelta} sampled_peak_handles={peakHandles} thread_delta={threadDelta} sampled_peak_threads={peakThreads}");
            Require(GetCursorPos(out var benchEnd)&&benchEnd==pointer,"Benchmark physical cursor moved");
            Require(Run("scroll up")=="Scrolled up.","Reset to top failed");
            Await(t=>t.Y==0,"Benchmark reset did not reach top");
            Require(Run("scroll down")=="Scrolled down.","Down not verified");
            var down=Await(s=>s.Y>0,"No real downward movement");
            Require(Run("keep scrolling")=="Scrolled down.","Continuation not verified");
            var repeat=Await(s=>s.Y>down.Y,"No real continuation movement");
            Require(Run("scroll up")=="Scrolled up.","Up not verified");
            var up=Await(s=>s.Y<repeat.Y,"No real upward movement");
            Require(GetCursorPos(out var end)&&pointer==end,"Physical cursor moved");
            Console.WriteLine($"PASS production page down={down.Y} repeat={repeat.Y} up={up.Y} cursor_unchanged=True");

            // This defect is deterministic: a cancelled-at-entry call used to return
            // before consuming the previous continuation. Run both versions on the
            // exact same disposable fixture, preserving original assertions below.
            using(var alreadyStopped=new CancellationTokenSource()){
                alreadyStopped.Cancel();
                bool cancelled=false;
                try{Run("scroll down",token:alreadyStopped.Token);}
                catch(OperationCanceledException){cancelled=true;}
                Require(cancelled,"Pre-cancelled call was not cancelled");
                bool staleAccepted=false;
                try{staleAccepted=Run("keep scrolling")=="Scrolled up.";}
                catch(InvalidOperationException e){Require(e.Message.Contains("context changed"),"Unexpected repeat refusal: "+e.Message);}
                 Require(!staleAccepted,"Pre-cancelled request retained stale continuation");
                Thread.Sleep(350);
                Require(latest?.Y==up.Y,"Pre-cancelled request moved document");
                Console.WriteLine("PASS pre-cancelled request invalidates continuation and leaves pixels unchanged");
            }

            using(var stop=new CancellationTokenSource()){
                int calls=0;bool cancelled=false;
                try{Run("scroll down",()=>{if(++calls==3)stop.Cancel();},stop.Token);}
                catch(OperationCanceledException) when(stop.IsCancellationRequested){cancelled=true;}
                Require(cancelled&&calls>=3,"Cancellation did not reach final dispatch guard");
                Thread.Sleep(700);
                Require(latest?.Y==up.Y,"Cancelled scroll moved the document");
                Console.WriteLine("PASS cancellation at final dispatch guard; offset unchanged");
            }
            bool rejected=false;
            try{Run("keep scrolling");}catch(InvalidOperationException e){rejected=e.Message.Contains("context changed");}
            Require(rejected,"Cancelled request left stale continuation");
            Console.WriteLine("PASS cancelled request invalidates continuation");

            int guards=0;bool changed=false;rejected=false;
            try{Run("scroll down",()=>{
                if(++guards!=3)return;
                navigate=true;
                Await(s=>s.Page=="B"&&s.Y==0,"Mutation did not reach new page");
                Thread.Sleep(450);
                changed=true;
            });}catch(InvalidOperationException e){
                Console.WriteLine("Mutation refusal: "+e.Message);
                rejected=e.Message.Contains("changed")||e.Message.Contains("verify")||e.Message.Contains("no longer visible");
            }
            Thread.Sleep(700);
            Require(changed&&rejected&&latest is {Page:"B",Y:0},"Changed page was not safely refused");
            Console.WriteLine("PASS page navigation at final dispatch guard; new document unchanged");
            navigate=false;
            desiredLayout="split";
            Await(t=>t.Layout=="split"&&t.Y==0&&t.A==0&&t.B==0,"Split fixture unavailable");
            Thread.Sleep(450);
            rejected=false;
            try{Run("scroll down");}catch(InvalidOperationException e){
                Console.WriteLine("Split refusal: "+e.Message);
                rejected=e.Message.Contains("scrollable areas")||e.Message.Contains("scrollable area")||e.Message.Contains("panel");
            }
            Thread.Sleep(450);
            Console.WriteLine($"SPLIT variant={args[3]} rejected={rejected} offsets={latest}");
             Require(rejected&&latest is {Y:0,A:0,B:0},"Ambiguous split moved or reported success");
            Console.WriteLine("PASS ambiguous split leaves both panes unchanged");
            desiredLayout="nested";
            Await(t=>t.Layout=="nested"&&t.Y==0&&t.A==0&&t.C==0,"Nested fixture unavailable");
            Thread.Sleep(450);
            Require(Run("scroll down a little")=="Scrolled down.","Nested child scroll failed");
            var nested=Await(t=>t.C>0,"Nested child did not move");
            Require(nested.Y==0&&nested.A==0&&nested.B==0,"Wrong ancestor/sibling moved");
            Console.WriteLine($"PASS nested child moved={nested.C} ancestor={nested.A} page={nested.Y}");

            // Position only the synthetic child at its exact lower boundary.
            requestChildEdge=true;
            var edge=Await(t=>t.Layout=="nested"&&t.CMax>0&&t.C==t.CMax,"Child edge telemetry unavailable");
            requestChildEdge=false;
            Thread.Sleep(450);
            Require(edge.Y==0&&edge.A==0,"Fixture edge setup scrolled ancestor");
            rejected=false;
            try{Run("scroll down");}catch(InvalidOperationException e){
                Console.WriteLine("Child boundary refusal: "+e.Message);
                rejected=e.Message.Contains("Already at the bottom");
            }
            Thread.Sleep(450);
            Require(rejected&&latest is {Y:0,A:0} && latest.C==edge.C,"Child bottom request leaked to ancestor");
            Require(Run("scroll up a little")=="Scrolled up.","Nested boundary reversal failed");
            var reversed=Await(t=>t.C<edge.C,"Child did not reverse at boundary");
            Require(reversed.Y==0&&reversed.A==0,"Boundary reversal scrolled ancestor");
            Console.WriteLine($"PASS nested boundary refusal and reversal child={edge.C}->{reversed.C} ancestor=0");

            desiredLayout="page";
            Await(t=>t.Layout=="page"&&t.Y==0&&t.A==0&&t.B==0&&t.C==0,"Overlap fixture unavailable");
            Thread.Sleep(450);
            // Re-enter through the actual final-guard callback. This deterministic
            // adversarial interleaving does not assume that upstream routing
            // permits simultaneous voice turns in the normal application.
            int overlapCalls=0;
            bool innerAccepted=false,innerRefused=false,outerRefused=false;
            try{
                Run("scroll down",()=>{
                    if(++overlapCalls!=3)return;
                    try{innerAccepted=Run("scroll down")=="Scrolled down.";}
                    catch(InvalidOperationException e){
                        Console.WriteLine("Overlap inner refusal: "+e.Message);
                        innerRefused=e.Message.Contains("overlapping request");
                    }
                });
            }catch(InvalidOperationException e){
                Console.WriteLine("Overlap outer refusal: "+e.Message);
                outerRefused=e.Message.Contains("interrupted")||e.Message.Contains("changed");
            }
            Thread.Sleep(900);
            Console.WriteLine($"OVERLAP variant={args[3]} innerAccepted={innerAccepted} innerRefused={innerRefused} outerRefused={outerRefused} offsets={latest}");
            Require(overlapCalls>=3,"Did not reach overlap dispatch boundary");
            {
                Require(innerRefused&&!innerAccepted&&outerRefused&&latest is {Y:0,A:0,B:0,C:0},"Overlap caused unexpected dispatch or movement");
                rejected=false;
                try{Run("keep scrolling");}catch(InvalidOperationException e){rejected=e.Message.Contains("context changed");}
                Require(rejected,"Overlapping request left stale continuation");
                Require(Run("scroll down")=="Scrolled down.","Scroll lease did not recover");
                Await(t=>t.Y>0,"Recovered scroll did not move");
                Require(GetCursorPos(out var afterOverlap)&&afterOverlap==pointer,"Overlap changed physical cursor");
                Console.WriteLine("PASS overlapping dispatch refused; stale context cleared; next command recovered");
            }
            // Cancel using an independent DOM movement observation, after the
            // dispatch actually changed the page. No claim to undo native input.
            var prior=latest!;
            var afterDispatchStop=new CancellationTokenSource();
            Interlocked.Exchange(ref cancellationAt,0);
            Volatile.Write(ref stopOnMove,new StopOnMove(prior.Y,afterDispatchStop));
            bool interrupted=false;double cancelLatency=-1;
            try{
                Run("scroll down",token:afterDispatchStop.Token);
            }catch(OperationCanceledException) when(afterDispatchStop.IsCancellationRequested){
                interrupted=true;
                cancelLatency=Stopwatch.GetElapsedTime(Interlocked.Read(ref cancellationAt)).TotalMilliseconds;
            }finally{
                Interlocked.Exchange(ref stopOnMove,null);
                // The one-shot harness owns this source until exit; do not
                // dispose while the telemetry callback might be using it.
            }
            Require(interrupted&&Interlocked.Read(ref cancellationAt)>0,"Post-dispatch cancellation was not observed");
            Thread.Sleep(1000);
            var stopped=latest!;
            Require(stopped.Y>prior.Y&&stopped.A==0&&stopped.B==0,"Unexpected movement during post-dispatch cancellation");
            rejected=false;
            try{Run("keep scrolling");}catch(InvalidOperationException e){rejected=e.Message.Contains("context changed");}
            Thread.Sleep(500);
            Require(rejected&&latest?.Y==stopped.Y,"Cancelled operation allowed a stale repeat");
            Require(GetCursorPos(out var stopPointer)&&stopPointer==pointer,"Post-dispatch cancel moved physical cursor");
            Console.WriteLine($"PASS post-dispatch cancellation offset={prior.Y}->{stopped.Y} no_stale_repeat=True cancel_observation_to_return_ms={cancelLatency:F1}");
            // Compare actual settled pixel distances for bare continuation and
            // explicit cadence overrides, away from boundaries.
            int previousY=stopped.Y;
            int Step(string phrase){
                var old=latest!;
                Require(old.Y==previousY,"Unexpected offset before cadence step");
                Require(Run(phrase)=="Scrolled down.","Cadence command failed: "+phrase);
                var next=Await(t=>t.Layout=="page"&&t.Y>old.Y&&t.Ends>old.Ends,"Cadence completion not observed");
                Require(next.A==0&&next.B==0&&next.C==0,"Cadence moved another pane");
                previousY=next.Y;
                return next.Y-old.Y;
            }
            int smallStep=Step("scroll down a little");
            int bareRepeat=Step("keep scrolling");
            int ordinary=Step("scroll down");
            int explicitSmall=Step("scroll a little more");
            int repeatAfterOverride=Step("keep scrolling");
            Console.WriteLine($"CADENCE variant={args[3]} small={smallStep} bare_repeat={bareRepeat} ordinary={ordinary} explicit_small={explicitSmall} repeat_after_override={repeatAfterOverride}");
            Require(smallStep>0&&ordinary>smallStep&&explicitSmall==smallStep,"Fixture did not distinguish short and ordinary steps");
            Require(bareRepeat==smallStep&&repeatAfterOverride==explicitSmall,"Repeat did not retain verified short cadence");
            Console.WriteLine("PASS bare repeat retains short cadence; explicit direction and modifier override");
            Require(GetCursorPos(out var cadencePointer)&&cadencePointer==pointer,"Cadence moved physical cursor");
            // Explicit horizontal requests must not capture generic pointing or
            // movement phrases. Test the parser and actual mixed-axis Chrome pane.
            Require(Desktop.ScrollRequest("move left")==null,"Generic move left captured");
            Require(Desktop.ScrollRequest("scroll inside the left panel")==null,"Ungrounded panel request captured");
            desiredLayout="mixed";
            Await(t=>t.Layout=="mixed"&&t.X==0&&t.AX==0&&t.A==0,"Mixed-axis fixture unavailable");
            Thread.Sleep(450);
            if(baseline){
                Require(Desktop.ScrollRequest("scroll right")==null,"Expected baseline missing horizontal parser");
                Console.WriteLine("BASELINE horizontal scrolling not supported");
            }else{
                Require(Desktop.ScrollRequest("scroll right a little")=="scroll right small","Horizontal parser");
                // Codex comment 8184352362: explicit scroll verb retained.
                foreach(var (phrase,expected) in new (string,string?)[]{
                    ("scroll to the left","scroll left"),("scroll left um left","scroll left"),
                    ("scroll right right","scroll right"),("scroll a bit to the right","scroll right small"),
                    ("scroll the spreadsheet slightly right","scroll right small"),
                    ("gently scroll the panel to the left","scroll left small smooth"),
                    ("move right",null),("switch to the left tab",null),("scroll to the right tab",null),
                    ("don't scroll right",null),("scroll left and right",null),("scroll right then click",null)})
                    Require(Desktop.ScrollRequest(phrase)==expected,"Horizontal phrase mismatch: "+phrase);
                Console.WriteLine("PASS Codex horizontal phrase expansion and negative routing");
                int lastX=0;
                int HorizontalStep(string phrase,bool left){
                    var old=latest!;
                    Require(old.AX==lastX,"Unexpected horizontal start");
                    Require(Run(phrase)==(left?"Scrolled left.":"Scrolled right."),"Horizontal reply");
                    var next=Await(t=>t.Layout=="mixed"&&(left?t.AX<old.AX:t.AX>old.AX),"Horizontal pixel movement unavailable");
                    Require(next.X==0&&next.Y==0&&next.A==0&&next.B==0&&next.C==0,"Horizontal request moved wrong axis/pane");
                    lastX=next.AX;
                    return Math.Abs(next.AX-old.AX);
                }
                int right=HorizontalStep("scroll a bit to the right",false);
                int same=HorizontalStep("keep scrolling",false);
                int left=HorizontalStep("scroll a bit to the left",true);
                Require(right==same&&left==right,"Horizontal repeat/reversal distance mismatch");
                Console.WriteLine($"PASS horizontal axis right={right} repeat={same} left={left}; vertical unchanged");

                // Use ordinary and short steps on the same mixed-axis surface.
                int ordinaryRight=HorizontalStep("scroll right",false);
                Require(ordinaryRight>right,"Standard horizontal step did not exceed short step");
                int xBeforeVertical=latest!.AX;
                Require(Run("scroll down a little")=="Scrolled down.","Switch to vertical failed");
                var v1=Await(t=>t.Layout=="mixed"&&t.A>0,"No vertical displacement");
                Require(v1.AX==xBeforeVertical&&v1.X==0&&v1.Y==0,"Vertical command moved horizontal or page axis");
                Require(Run("keep scrolling")=="Scrolled down.","Vertical continuation retained wrong axis");
                var v2=Await(t=>t.A>v1.A,"No vertical continuation movement");
                Require(v2.AX==xBeforeVertical&&v2.X==0&&v2.Y==0,"Vertical continuation moved wrong axis");
                Require(Run("scroll left a little")=="Scrolled left.","Switch back to horizontal failed");
                var h1=Await(t=>t.AX<xBeforeVertical,"No horizontal reversal after vertical");
                Require(h1.A==v2.A&&h1.X==0&&h1.Y==0,"Horizontal reversal moved vertical axis");
                Console.WriteLine($"PASS axis transitions standard={ordinaryRight} short={right} vertical={v1.A},{v2.A} horizontal={h1.AX}");

                // Trigger cancellation only when independent horizontal pixels
                // change. The delivered input is not undone; stale repeat must fail.
                var horizontalStop=new CancellationTokenSource();
                Interlocked.Exchange(ref cancellationAt,0);
                Volatile.Write(ref stopOnMove,new StopOnMove(h1.AX,horizontalStop,true));
                bool horizontalCancelled=false;double horizontalCancelMs=-1;
                try{Run("scroll right",token:horizontalStop.Token);}
                catch(OperationCanceledException) when(horizontalStop.IsCancellationRequested){
                    horizontalCancelled=true;
                    horizontalCancelMs=Stopwatch.GetElapsedTime(Interlocked.Read(ref cancellationAt)).TotalMilliseconds;
                }finally{Interlocked.Exchange(ref stopOnMove,null);}
                Require(horizontalCancelled&&Interlocked.Read(ref cancellationAt)>0,"Horizontal cancellation not observed");
                Thread.Sleep(1000);
                var hStopped=latest!;
                Require(hStopped.AX>h1.AX&&hStopped.A==h1.A&&hStopped.X==0&&hStopped.Y==0,"Horizontal cancellation moved wrong axis");
                rejected=false;
                try{Run("keep scrolling");}catch(InvalidOperationException e){rejected=e.Message.Contains("context changed");}
                Thread.Sleep(450);
                Require(rejected&&latest?.AX==hStopped.AX&&latest.A==hStopped.A,"Cancelled horizontal request retained repeat");
                Console.WriteLine($"PASS horizontal post-dispatch cancellation x={h1.AX}->{hStopped.AX} y={hStopped.A} observation_to_return_ms={horizontalCancelMs:F1}");
                requestRightEdge=true;
                var xEdge=Await(t=>t.Layout=="mixed"&&t.AXMax>0&&t.AX==t.AXMax,"Horizontal edge setup unavailable");
                requestRightEdge=false;
                Thread.Sleep(450);
                rejected=false;
                try{Run("scroll right");}catch(InvalidOperationException e){rejected=e.Message.Contains("right edge");}
                Thread.Sleep(450);
                Require(rejected&&latest?.AX==xEdge.AX&&latest.A==hStopped.A&&latest.X==0&&latest.Y==0,"Right boundary caused movement");
                Require(Run("scroll left a little")=="Scrolled left.","Right boundary reversal");
                var xReversed=Await(t=>t.AX<xEdge.AX,"Right edge reversal unavailable");
                Require(xReversed.A==xEdge.A&&xReversed.X==0&&xReversed.Y==0,"Boundary reversal moved wrong axis");
                Console.WriteLine($"PASS horizontal right boundary and reversal x={xEdge.AX}->{xReversed.AX}");

                desiredLayout="nested-x";
                Await(t=>t.Layout=="nested-x"&&t.CX==0&&t.AX==0&&t.A==0&&t.C==0,"Nested horizontal fixture unavailable");
                Thread.Sleep(450);
                Require(Run("scroll right a little")=="Scrolled right.","Nested horizontal command failed");
                var nestedX=Await(t=>t.CX>0,"Nested horizontal child did not move");
                Require(nestedX.AX==0&&nestedX.A==0&&nestedX.C==0&&nestedX.X==0&&nestedX.Y==0,"Nested horizontal moved ancestor/other axis");
                Require(Run("scroll left a little")=="Scrolled left.","Nested horizontal reversal failed");
                var nestedBack=Await(t=>t.CX==0,"Nested horizontal reversal did not reach left edge");
                Require(nestedBack.AX==0&&nestedBack.A==0&&nestedBack.C==0,"Nested reversal moved ancestor");
                rejected=false;
                try{Run("scroll left");}catch(InvalidOperationException e){rejected=e.Message.Contains("left edge");}
                Thread.Sleep(450);
                Require(rejected&&latest is {CX:0,AX:0,A:0,C:0,X:0,Y:0},"Nested horizontal left boundary leaked movement");
                Console.WriteLine($"PASS nested horizontal child={nestedX.CX}->0 ancestor=0; exact left boundary refused");

                // RTL provider orientation may be logical or physical. Do not
                // label a refusal a capability pass or accept wrong-axis movement.
                desiredLayout="rtl";
                Await(t=>t.Layout=="rtl"&&t.AX==0&&t.A==0,"RTL fixture unavailable");
                Thread.Sleep(450);
                var rtlRoot=System.Windows.Automation.AutomationElement.FromHandle(h);
                var rtlPane=rtlRoot.FindFirst(System.Windows.Automation.TreeScope.Descendants,
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.NameProperty,"Primary pane"));
                if(rtlPane!=null && rtlPane.TryGetCurrentPattern(System.Windows.Automation.ScrollPattern.Pattern,out var rtlRaw))
                    Console.WriteLine($"RTL_PROVIDER start_percent={((System.Windows.Automation.ScrollPattern)rtlRaw).Current.HorizontalScrollPercent}");
                bool rtlMoved=false;string? rtlRefusal=null;
                try{rtlMoved=Run("scroll left a little")=="Scrolled left.";}
                catch(InvalidOperationException e){rtlRefusal=e.Message;}
                Thread.Sleep(900);
                var rtlLeft=latest!;
                Require(rtlLeft.A==0&&rtlLeft.X==0&&rtlLeft.Y==0&&rtlLeft.AX<=0,"RTL wrong axis/direction");
                Console.WriteLine($"RTL actual_left={rtlLeft.AX} verified={rtlMoved} refusal={rtlRefusal}");
                if(rtlMoved){
                    Require(rtlLeft.AX<0,"RTL false success");
                    Require(Run("scroll right a little")=="Scrolled right.","RTL reversal failed");
                    var rtlRight=Await(t=>t.AX>rtlLeft.AX,"RTL reversal did not move");
                    Require(rtlRight.AX==0&&rtlRight.A==0&&rtlRight.X==0&&rtlRight.Y==0,"RTL reversal wrong direction/axis");
                    Console.WriteLine("PASS RTL physical direction and reversal");
                }else{
                    Require(rtlRefusal!=null&&rtlLeft.AX==0,"RTL unverified movement; investigate provider mapping");
                    Console.WriteLine("RTL capability not verified: safe refusal with zero movement");
                }

                desiredLayout="page";
                Await(t=>t.Layout=="page"&&t.X==0&&t.Y==0,"Vertical-only fixture unavailable");
                Thread.Sleep(450);
                rejected=false;
                try{Run("scroll right");}catch(InvalidOperationException e){
                    Console.WriteLine("Unsupported axis refusal: "+e.Message);
                    rejected=e.Message.Contains("scrollable area");
                }
                Thread.Sleep(450);
                Require(rejected&&latest is {X:0,Y:0},"Unsupported axis caused movement");
                Console.WriteLine("PASS unsupported horizontal axis refused without vertical fallback");
            }
            Require(GetCursorPos(out var finalPointer)&&finalPointer==pointer,"Horizontal route moved physical pointer");

            // Typed prototype is deliberately not exposed to spoken routing.
            // Ground one known, unique synthetic button by accessible name.
            // Reflection lets the prior source compile in the same harness.
            desiredLayout="item";
            Await(t=>t.Layout=="item"&&t.Y==0&&t.ItemVisible==0&&t.ItemActivations==0,"Item fixture unavailable");
            Thread.Sleep(450);
            var reveal=typeof(Desktop).GetMethod("RevealScrollItem",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            if(reveal!=null){
                var condition=new System.Windows.Automation.AndCondition(
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.NameProperty,"P0-11 reveal target"),
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,System.Windows.Automation.ControlType.Button));
                System.Windows.Automation.AutomationElement GroundItem(){
                    var itemRoot=System.Windows.Automation.AutomationElement.FromHandle(h);
                    var matches=itemRoot.FindAll(System.Windows.Automation.TreeScope.Descendants,condition);
                    Require(matches.Count==1,"Synthetic item was not uniquely grounded");
                    return matches[0];
                }
                var item=GroundItem();
                string Reveal(CancellationToken token,Action? beforeItem=null){
                    try{return (string)reveal.Invoke(null,new object?[]{h,item,token,beforeItem})!;}
                    catch(System.Reflection.TargetInvocationException e) when(e.InnerException!=null){
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;
                    }
                }
                using(var stoppedItem=new CancellationTokenSource()){
                    stoppedItem.Cancel();bool cancelled=false;
                    try{Reveal(stoppedItem.Token);}catch(OperationCanceledException){cancelled=true;}
                    Require(cancelled&&latest is {Y:0,ItemVisible:0,ItemActivations:0},"Pre-cancelled item reveal changed the fixture");
                }
                bool supported=item.TryGetCurrentPattern(System.Windows.Automation.ScrollItemPattern.Pattern,out _);
                Console.WriteLine($"ITEM_PROVIDER supports_scroll_item={supported}");
                if(supported){
                    Require(Reveal(CancellationToken.None)=="Item is visible.","Item reveal not verified");
                    var seen=Await(t=>t.ItemVisible==1&&t.Y>0,"Independent item visibility unavailable");
                    Require(seen.ItemActivations==0&&seen.X==0,"Reveal activated item or moved other axis");
                    Require(Reveal(CancellationToken.None)=="Item is already visible.","Visible item should not scroll again");
                    Thread.Sleep(450);
                    Require(latest?.Y==seen.Y&&latest.ItemActivations==0,"Already-visible reveal moved or activated item");
                    Console.WriteLine($"PASS grounded item reveal moved page={seen.Y}, no activation, repeat unchanged");

                    // Recreate an offscreen item and change document in its
                    // final callback, before ScrollIntoView can be dispatched.
                    desiredLayout="page";
                    Await(t=>t.Layout=="page"&&t.Y==0,"Item race reset failed");
                    desiredLayout="item";
                    Await(t=>t.Layout=="item"&&t.Y==0&&t.ItemVisible==0,"Fresh item unavailable");
                    Thread.Sleep(450);
                    item=GroundItem();
                    int itemGuards=0;bool itemRejected=false;
                    try{Reveal(CancellationToken.None,()=>{
                        if(++itemGuards!=2)return;
                        desiredLayout="page";
                        Await(t=>t.Layout=="page"&&t.Y==0,"Item race navigation failed");
                        Thread.Sleep(450);
                    });}catch(InvalidOperationException e){
                        Console.WriteLine("Item navigation refusal: "+e.Message);
                        itemRejected=e.Message.Contains("item or page changed")||e.Message.Contains("no longer available");
                    }catch(System.Windows.Automation.ElementNotAvailableException){itemRejected=true;}
                    Thread.Sleep(500);
                    Require(itemGuards==2&&itemRejected&&latest is {Layout:"page",Y:0,X:0,A:0,ItemActivations:0},"Changed item page was not safely refused");
                    itemRejected=false;
                    try{Reveal(CancellationToken.None);}catch(InvalidOperationException e){
                        Console.WriteLine("Stale item refusal: "+e.Message);
                        itemRejected=e.Message.Contains("item or page changed")||e.Message.Contains("no longer available");
                    }catch(System.Windows.Automation.ElementNotAvailableException){itemRejected=true;}
                    Thread.Sleep(500);
                    Require(itemRejected&&latest is {Layout:"page",Y:0,X:0,A:0,ItemActivations:0},"Stale item caused movement");
                    Console.WriteLine("PASS item navigation race and stale item reference refused; destination unchanged");
                }else{
                    bool unsupported=false;
                    try{Reveal(CancellationToken.None);}catch(InvalidOperationException e){unsupported=e.Message.Contains("doesn't expose scroll-into-view");}
                    Require(unsupported&&latest is {Y:0,ItemVisible:0,ItemActivations:0},"Unsupported item reveal dispatched");
                    Console.WriteLine("PASS unsupported ScrollItemPattern safely refused; actual reveal capability not verified on this provider");
                }
                Require(GetCursorPos(out var itemPointer)&&itemPointer==pointer,"Item reveal moved physical cursor");
            }else Console.WriteLine("BASELINE no typed item-reveal interface");

            var searchMethod=typeof(Desktop).GetMethod("FindGroundedScrollItem",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            if(searchMethod!=null){
                desiredLayout="search";
                Await(t=>t.Layout=="search"&&t.A==0&&t.ItemVisible==0&&t.ItemActivations==0,"Bounded search fixture unavailable");
                Thread.Sleep(450);
                var coverage=typeof(Desktop).GetMethod("ScrollDisplayCovered",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
                bool Covered(Rectangle window,Rectangle[] allowed,Rectangle[] denied)=>(bool)coverage.Invoke(null,new object[]{window,allowed,denied})!;
                Rectangle leftDisplay=new(-1600,0,1600,900),rightDisplay=new(0,0,1920,1080),portraitDisplay=new(1920,-400,900,1600);
                Require(Covered(new(-1300,10,500,400),new[]{leftDisplay},new[]{rightDisplay,portraitDisplay}),"Negative coordinates rejected");
                Require(!Covered(new(-100,10,200,400),new[]{leftDisplay},new[]{rightDisplay}),"Excluded spanning display accepted");
                Require(Covered(new(-100,10,200,400),new[]{leftDisplay,rightDisplay},new[]{portraitDisplay}),"Authorized spanning window rejected");
                Require(Covered(new(2000,-300,400,700),new[]{portraitDisplay},new[]{leftDisplay,rightDisplay}),"Rotated geometry rejected");
                Require(!Covered(new(-100,850,200,150),new[]{leftDisplay,rightDisplay},Array.Empty<Rectangle>()),"Uncovered desktop gap accepted");
                Require(!Covered(new(10,10,200,200),new[]{rightDisplay},new[]{rightDisplay}),"Cloned excluded overlap accepted");
                Console.WriteLine("PASS monitor authorization geometry (synthetic, not physical DPI)");
                var searchRoot=System.Windows.Automation.AutomationElement.FromHandle(h);
                System.Windows.Automation.AutomationElement UniqueSearch(string name){
                    var matches=searchRoot.FindAll(System.Windows.Automation.TreeScope.Descendants,
                        new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.NameProperty,name));
                    Require(matches.Count==1,"Bounded fixture not uniquely grounded: "+name);
                    return matches[0];
                }
                var searchPane=UniqueSearch("Primary pane");
                var searchItem=UniqueSearch("P0-11 bounded target");
                var searchBox=searchPane.Current.BoundingRectangle;
                var searchPoint=new Point((int)(searchBox.X+searchBox.Width*.5),(int)(searchBox.Y+searchBox.Height*.5));
                var permitType=typeof(Desktop).GetNestedType("ScrollMonitorPermit",System.Reflection.BindingFlags.NonPublic)!;
                long scopeGeneration=1;
                bool revokeAfterMovement=false;
                Action? onScopeRead=null;
                Func<long> currentGeneration=()=>{
                    onScopeRead?.Invoke();
                    return Interlocked.Read(ref scopeGeneration)+
                        (revokeAfterMovement&&latest is {Layout:"search",A:>0}?1:0);
                };
                object permit=Activator.CreateInstance(permitType,
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,
                    new object[]{scopeGeneration,currentGeneration,Screen.AllScreens.Select(x=>x.DeviceName).ToArray()},null)!;
                var grantType=typeof(Desktop).GetNestedType("ScrollDispatchGrant",System.Reflection.BindingFlags.NonPublic)!;
                var receiptType=typeof(Desktop).GetNestedType("ScrollDispatchReceipt",System.Reflection.BindingFlags.NonPublic)!;
                var adapt=typeof(ScrollIntegration).GetMethod("AdaptGrant",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!
                    .MakeGenericMethod(receiptType,grantType);
                object? forcedGrant=null;
                Func<int,object>? grantFactoryOverride=null;
                int grantSequence=0;
                object NewGrant(Func<bool> live,CancellationToken token,string? actionOverride=null,string? keyOverride=null){
                    int id=++grantSequence;
                    return Activator.CreateInstance(grantType,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,
                        new object[]{"fixture-task",actionOverride??"fixture-action-"+id,keyOverride??"fixture-key-"+id,1L,Guid.NewGuid().ToString("N"),new string('a',64),1L,live,token},null)!;
                }
                (string Outcome,int Actions,int Authorized,int Attempted,int Observed,bool PossibleEffect) Search(int budget,CancellationToken searchToken){
                    object result;
                    Func<int,object?,object?> source=(i,prior)=>{
                        if(prior!=null){
                            var local=(bool)prior.GetType().GetProperty("LocalVerificationCompleted")!.GetValue(prior)!;
                            Require(local&&latest is {Layout:"search",A:>0,ItemActivations:0},"Fixture grant issued without prior local/DOM progress");
                        }
                        return grantFactoryOverride?.Invoke(i)??forcedGrant??NewGrant(()=>!searchToken.IsCancellationRequested,searchToken);
                    };
                    object authority=adapt.Invoke(null,new object[]{source})!;
                    try{result=searchMethod.Invoke(null,new object[]{h,searchPane,searchItem,searchPoint,false,false,budget,TimeSpan.FromSeconds(12),searchToken,permit,authority})!;}
                    catch(System.Reflection.TargetInvocationException e) when(e.InnerException!=null){
                        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;
                    }
                    var resultType=result.GetType();
                    int Count(string name)=>(int)resultType.GetProperty(name)!.GetValue(result)!;
                    var receipts=(Array)resultType.GetProperty("Receipts")!.GetValue(result)!;
                    Require(receipts.Length==Count("AuthorizedActions"),"Missing durable attempt receipts");
                    int CountReceipt(string field)=>receipts.Cast<object>().Count(r=>(bool)r.GetType().GetProperty(field)!.GetValue(r)!);
                    Require(CountReceipt("Attempted")==Count("AttemptedActions")&&
                        CountReceipt("ProviderMovementObserved")==Count("ObservedMovementActions")&&
                        CountReceipt("LocalVerificationCompleted")==Count("CompletedActions"),"Durable receipt/ledger mismatch");
                    return(resultType.GetProperty("Outcome")!.GetValue(result)!.ToString()!,
                        Count("CompletedActions"),Count("AuthorizedActions"),Count("AttemptedActions"),Count("ObservedMovementActions"),
                        (bool)resultType.GetProperty("ExternalEffectPossible")!.GetValue(result)!);
                }
                using(var searchStop=new CancellationTokenSource()){
                    searchStop.Cancel();var preCancelled=Search(4,searchStop.Token);
                    Require(preCancelled==("Cancelled",0,0,0,0,false)&&latest is {A:0,Y:0,ItemActivations:0},"Pre-cancelled bounded search moved");
                }
                Interlocked.Increment(ref scopeGeneration);
                var scopeDenied=Search(1,CancellationToken.None);
                Require(scopeDenied==("Uncertain",0,0,0,0,false)&&latest is {A:0,Y:0,ItemActivations:0},"Revoked scope allowed movement");
                permit=Activator.CreateInstance(permitType,
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,
                    new object[]{scopeGeneration,currentGeneration,Screen.AllScreens.Select(x=>x.DeviceName).ToArray()},null)!;
                nint originalForeground=GetForegroundWindow();
                var originalItem=searchItem;
                searchItem=searchRoot; // wrong ancestry; no focus or input allowed
                var wrongGround=Search(1,CancellationToken.None);
                Require(wrongGround==("Uncertain",0,0,0,0,false)&&latest is {A:0,Y:0,ItemActivations:0}&&
                    GetForegroundWindow()==originalForeground,"Wrong ground allowed movement or focus change");
                searchItem=originalItem;
                // Deterministic barrier: current at reservation and immediately
                // before expensive final checks, revoked at the last authority check.
                int authorityChecks=0;
                bool revokeAuthority=true;
                forcedGrant=NewGrant(()=>!revokeAuthority||Interlocked.Increment(ref authorityChecks)<3,CancellationToken.None);
                var deniedAtFence=Search(1,CancellationToken.None);
                Thread.Sleep(450);
                Require(authorityChecks==3&&deniedAtFence==("Uncertain",0,1,0,0,false)&&latest is {A:0,Y:0,ItemActivations:0}&&
                    GetForegroundWindow()==originalForeground,"Revoked durable grant crossed dispatch");
                // Reopen currentness so this refusal actually tests the
                // one-shot claim, not the still-revoked callback.
                revokeAuthority=false;
                var duplicate=Search(1,CancellationToken.None);
                Require(duplicate==("Uncertain",0,0,0,0,false)&&latest is {A:0,Y:0,ItemActivations:0},"Consumed grant reused");
                forcedGrant=null;
                Console.WriteLine("PASS durable grant final-barrier revocation and duplicate refusal");
                // JUAMORROA P0 review: independently revoke only the grant
                // inside the last local monitor-generation guard, AFTER the
                // earlier third currentness check. Scope and scroll lease
                // remain valid. Old code could cross the native boundary.
                foreach(bool tokenOnly in new[]{false,true}){
                    using var grantStop=new CancellationTokenSource();
                    int checks=0;bool live=true,revoked=false;
                    forcedGrant=NewGrant(()=>{Interlocked.Increment(ref checks);return live;},grantStop.Token);
                    onScopeRead=()=>{
                        if(Volatile.Read(ref checks)==3&&!revoked){
                            revoked=true;
                            if(tokenOnly)grantStop.Cancel();else live=false;
                        }
                    };
                    try{
                        var blocked=Search(1,CancellationToken.None);
                        Thread.Sleep(450);
                        Require(revoked&&blocked==("Uncertain",0,1,0,0,false)&&
                            latest is {A:0,Y:0,AX:0,ItemActivations:0}&&GetForegroundWindow()==originalForeground,
                            "Independent grant revocation inside final local guard crossed native dispatch");
                        Require(GetCursorPos(out var grantCursor)&&grantCursor==pointer,"Grant revocation moved physical cursor");
                        Console.WriteLine($"PASS independent grant revocation during final local guard token_only={tokenOnly} authority_checks={checks} attempted={blocked.Attempted}");
                    }finally{onScopeRead=null;forcedGrant=null;}
                }
                // The test copy inserts barriers at the actual ledger seam,
                // before the final lease read and after attempt recording.
                // Grant cancellation is distinct from the scroll lease.
                foreach(bool afterRecord in new[]{false,true}){
                    using var boundaryStop=new CancellationTokenSource();
                    forcedGrant=NewGrant(()=>true,boundaryStop.Token);
                    int reached=0;
                    Interlocked.Exchange(ref fenceNativeEntries,0);
                    Volatile.Write(ref fenceBarrier,recorded=>{
                        if(recorded==afterRecord){Interlocked.Increment(ref reached);boundaryStop.Cancel();}
                    });
                    try{
                        var boundaryResult=Search(1,CancellationToken.None);
                        Thread.Sleep(450);
                        Require(reached==1&&fenceNativeEntries==0&&boundaryResult.Outcome=="Uncertain"&&
                            boundaryResult.Authorized==1&&boundaryResult.Attempted==(afterRecord?1:0)&&
                            boundaryResult.Actions==0&&boundaryResult.PossibleEffect==afterRecord&&
                            latest is {A:0,Y:0,AX:0,ItemActivations:0}&&GetForegroundWindow()==originalForeground,
                            "Grant cancellation at attempted-effect boundary crossed dispatch or lost ledger");
                        Console.WriteLine($"PASS grant cancellation boundary after_record={afterRecord} attempted={boundaryResult.Attempted} native_entries={fenceNativeEntries}");
                    }finally{Volatile.Write(ref fenceBarrier,null);forcedGrant=null;}
                }
                // Direct concurrency test: same grant object, two contenders,
                // no external action. Reflection keeps old baseline compilable.
                object sharedGrant=NewGrant(()=>true,CancellationToken.None);
                var claim=grantType.GetMethod("Claim",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
                int claims=0,refusals=0,unexpectedClaims=0;
                using(var readyClaims=new Barrier(2)){
                    void Contend(){
                        try{
                            if(!readyClaims.SignalAndWait(5000)){Interlocked.Increment(ref unexpectedClaims);return;}
                            claim.Invoke(sharedGrant,null);
                            Interlocked.Increment(ref claims);
                        }catch(System.Reflection.TargetInvocationException e) when(e.InnerException is InvalidOperationException){
                            Interlocked.Increment(ref refusals);
                        }catch{Interlocked.Increment(ref unexpectedClaims);}
                    }
                    var claimA=new Thread(Contend){IsBackground=true};
                    var claimB=new Thread(Contend){IsBackground=true};
                    claimA.Start();claimB.Start();
                    Require(claimA.Join(7000)&&claimB.Join(7000)&&claims==1&&refusals==1&&unexpectedClaims==0,
                        "Concurrent one-shot grant claim did not admit exactly one contender");
                }
                // The final lease read must not wait for the ownership lock.
                var leaseFlags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
                var leaseLock=typeof(Desktop).GetField("scrollLeaseLock",leaseFlags)!.GetValue(null)!;
                var leaseRead=typeof(Desktop).GetMethod("RequireScrollLease",leaseFlags)!;
                Exception? leaseError=null;
                using(var leaseDone=new ManualResetEventSlim()){
                    var leaseReader=new Thread(()=>{
                        try{leaseRead.Invoke(null,new object[]{CancellationToken.None});}
                        catch(Exception e){leaseError=e;}
                        finally{leaseDone.Set();}
                    }){IsBackground=true};
                    bool completedWhileHeld;
                    lock(leaseLock){leaseReader.Start();completedWhileHeld=leaseDone.Wait(2000);}
                    Require(leaseReader.Join(5000)&&completedWhileHeld&&leaseError==null,"Final lease read blocked on ownership lock");
                }
                Console.WriteLine("PASS concurrent grant claim and nonblocking lease read");
                // Exercise ledger state guards directly, without any UIA
                // query or dispatch. Refusals must not consume another grant.
                var ledgerType=typeof(Desktop).GetNestedType("ScrollSearchLedger",System.Reflection.BindingFlags.NonPublic)!;
                object localLedger=Activator.CreateInstance(ledgerType,true)!;
                var authorizeMethod=ledgerType.GetMethod("Authorize",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
                var completeMethod=ledgerType.GetMethod("Complete",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
                object firstLocalGrant=NewGrant(()=>true,CancellationToken.None);
                object secondLocalGrant=NewGrant(()=>true,CancellationToken.None);
                authorizeMethod.Invoke(localLedger,new[]{firstLocalGrant});
                bool prematureComplete=false,prematureNext=false;
                try{completeMethod.Invoke(localLedger,null);}
                catch(System.Reflection.TargetInvocationException e) when(e.InnerException is InvalidOperationException){prematureComplete=true;}
                try{authorizeMethod.Invoke(localLedger,new[]{secondLocalGrant});}
                catch(System.Reflection.TargetInvocationException e) when(e.InnerException is InvalidOperationException){prematureNext=true;}
                Require(prematureComplete&&prematureNext,"Unattempted ledger accepted completion or further authorization");
                claim.Invoke(secondLocalGrant,null); // refusal did not consume it
                Console.WriteLine("PASS unfinished ledger refuses completion and next grant");
                var exhausted=Search(1,CancellationToken.None);
                var firstSearch=Await(t=>t.A>0,"Bounded search first movement unavailable");
                Require(exhausted==("BudgetExhausted",1,1,1,1,true)&&firstSearch.ItemVisible==0&&firstSearch.Y==0&&firstSearch.AX==0&&firstSearch.ItemActivations==0,"Bounded search exceeded action budget or wrong target");
                var foundSearch=Search(6,CancellationToken.None);
                var searchVisible=Await(t=>t.ItemVisible==1,"Bounded target not independently visible");
                Require(foundSearch.Outcome=="Visible"&&foundSearch.Actions is >0 and <=6&&foundSearch.Authorized==foundSearch.Attempted&&foundSearch.Attempted==foundSearch.Observed&&foundSearch.Observed==foundSearch.Actions&&foundSearch.PossibleEffect&&searchVisible.A>firstSearch.A&&searchVisible.Y==0&&searchVisible.X==0&&searchVisible.AX==0&&searchVisible.B==0&&searchVisible.C==0&&searchVisible.ItemActivations==0,"Bounded search false success or wrong pane");
                var searchAgain=Search(1,CancellationToken.None);
                Thread.Sleep(450);
                Require(searchAgain==("Visible",0,0,0,0,false)&&latest?.A==searchVisible.A&&latest.ItemActivations==0,"Already visible bounded target moved");
                Require(GetCursorPos(out var searchCursor)&&searchCursor==pointer,"Bounded search moved physical cursor");
                Console.WriteLine($"PASS bounded grounded search exhausted=1 found_actions={foundSearch.Actions} offsets={firstSearch.A}->{searchVisible.A}; no click, no wrong axis");

                // Fresh document and a new exact ground. Cancel at the first
                // independently observed movement, not at dispatch return.
                desiredLayout="page";
                Await(t=>t.Layout=="page"&&t.Y==0,"Bounded cancellation reset unavailable");
                desiredLayout="search";
                Await(t=>t.Layout=="search"&&t.A==0&&t.ItemVisible==0,"Bounded cancellation pane unavailable");
                Thread.Sleep(450);
                searchRoot=System.Windows.Automation.AutomationElement.FromHandle(h);
                searchPane=UniqueSearch("Primary pane");
                searchItem=UniqueSearch("P0-11 bounded target");
                searchBox=searchPane.Current.BoundingRectangle;
                searchPoint=new Point((int)(searchBox.X+searchBox.Width*.5),(int)(searchBox.Y+searchBox.Height*.5));
                var searchMovementStop=new CancellationTokenSource();
                Interlocked.Exchange(ref cancellationAt,0);
                Volatile.Write(ref stopOnMove,new StopOnMove(0,searchMovementStop,SearchPane:true));
                bool searchMovementCancelled=false;
                double searchCancelMs=-1;
                try{
                    var interruptedSearchReceipt=Search(6,searchMovementStop.Token);
                    searchMovementCancelled=interruptedSearchReceipt.Outcome=="Cancelled"&&interruptedSearchReceipt.Authorized==1&&interruptedSearchReceipt.Attempted==1&&interruptedSearchReceipt.Actions==0&&interruptedSearchReceipt.PossibleEffect;
                    searchCancelMs=Stopwatch.GetElapsedTime(Interlocked.Read(ref cancellationAt)).TotalMilliseconds;
                    Console.WriteLine($"SEARCH_LEDGER cancelled authorized={interruptedSearchReceipt.Authorized} attempted={interruptedSearchReceipt.Attempted} observed={interruptedSearchReceipt.Observed} completed={interruptedSearchReceipt.Actions} possible_effect={interruptedSearchReceipt.PossibleEffect}");
                }finally{Interlocked.Exchange(ref stopOnMove,null);}
                Thread.Sleep(1000);
                var searchStopped=latest!;
                Require(searchMovementCancelled&&searchStopped.A>0&&searchStopped.A<=firstSearch.A&&searchStopped.ItemVisible==0&&
                    searchStopped.Y==0&&searchStopped.AX==0&&searchStopped.ItemActivations==0,"Bounded cancellation dispatched additional movement or wrong target");
                bool searchStale=false;
                try{Run("keep scrolling");}catch(InvalidOperationException e){searchStale=e.Message.Contains("context changed");}
                Thread.Sleep(450);
                Require(searchStale&&latest?.A==searchStopped.A&&latest.ItemActivations==0,"Cancelled search retained stale continuation");
                Require(GetCursorPos(out var searchStopPointer)&&searchStopPointer==pointer,"Cancelled search moved physical cursor");
                Console.WriteLine($"PASS bounded search post-dispatch cancel offset={searchStopped.A} observation_to_return_ms={searchCancelMs:F1}; no next action or repeat");

                // Simulate an authoritative monitor-policy generation changing
                // on the independent first movement observation. No display
                // configuration is modified. The in-flight effect is retained.
                desiredLayout="page";
                Await(t=>t.Layout=="page"&&t.Y==0,"Scope revocation reset unavailable");
                desiredLayout="search";
                Await(t=>t.Layout=="search"&&t.A==0&&t.ItemVisible==0,"Scope revocation pane unavailable");
                Thread.Sleep(450);
                searchRoot=System.Windows.Automation.AutomationElement.FromHandle(h);
                searchPane=UniqueSearch("Primary pane");
                searchItem=UniqueSearch("P0-11 bounded target");
                searchBox=searchPane.Current.BoundingRectangle;
                searchPoint=new Point((int)(searchBox.X+searchBox.Width*.5),(int)(searchBox.Y+searchBox.Height*.5));
                revokeAfterMovement=true;
                var revokedInFlight=Search(6,CancellationToken.None);
                // Keep the synthetic policy generation monotonic even after
                // the trigger stops observing the fixture.
                Interlocked.Increment(ref scopeGeneration);
                revokeAfterMovement=false;
                Thread.Sleep(1000);
                var scopeStopped=latest!;
                Require(revokedInFlight.Outcome=="Uncertain"&&revokedInFlight.Authorized==1&&revokedInFlight.Attempted==1&&
                    revokedInFlight.Actions==0&&revokedInFlight.PossibleEffect&&scopeStopped.A>0&&scopeStopped.A<=firstSearch.A&&
                    scopeStopped.Y==0&&scopeStopped.AX==0&&scopeStopped.ItemActivations==0&&GetForegroundWindow()==originalForeground,
                    "In-flight scope revocation allowed another dispatch, wrong axis or focus change");
                Require(GetCursorPos(out var scopeCursor)&&scopeCursor==pointer,"Scope revocation moved cursor");
                Console.WriteLine($"PASS simulated scope generation revoked after movement offset={scopeStopped.A} attempted={revokedInFlight.Attempted} completed={revokedInFlight.Actions} possible_effect={revokedInFlight.PossibleEffect}");
                // Re-ground the exact owned pane for each independent case.
                void ResetDurablePane(){
                    desiredLayout="page";
                    Await(t=>t.Layout=="page"&&t.Y==0,"Durable fixture reset unavailable");
                    desiredLayout="search";
                    Await(t=>t.Layout=="search"&&t.A==0&&t.ItemVisible==0,"Durable fixture pane unavailable");
                    Thread.Sleep(450);
                    searchRoot=System.Windows.Automation.AutomationElement.FromHandle(h);
                    searchPane=UniqueSearch("Primary pane");
                    searchItem=UniqueSearch("P0-11 bounded target");
                    searchBox=searchPane.Current.BoundingRectangle;
                    searchPoint=new Point((int)(searchBox.X+searchBox.Width*.5),(int)(searchBox.Y+searchBox.Height*.5));
                    permit=Activator.CreateInstance(permitType,
                        System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,
                        new object[]{scopeGeneration,currentGeneration,Screen.AllScreens.Select(x=>x.DeviceName).ToArray()},null)!;
                }
                foreach(bool sameAction in new[]{true,false}){
                    ResetDurablePane();
                    int requestedGrants=0;
                    grantFactoryOverride=i=>{
                        Interlocked.Increment(ref requestedGrants);
                        return NewGrant(()=>true,CancellationToken.None,sameAction?"duplicate-action":null,sameAction?null:"duplicate-key");
                    };
                    try{
                        var conflict=Search(6,CancellationToken.None);
                        Thread.Sleep(450);
                        Require(requestedGrants==2&&conflict==("Uncertain",1,1,1,1,true)&&
                            latest is {A:>0,Y:0,AX:0,ItemVisible:0,ItemActivations:0}&&latest.A==firstSearch.A,
                            "Distinct grant with conflicting durable identity allowed a second dispatch");
                        Console.WriteLine($"PASS conflicting durable identity same_action={sameAction} attempted={conflict.Attempted} offset={latest!.A}");
                    }finally{grantFactoryOverride=null;}
                }
                ResetDurablePane();
                using(var returnedStop=new CancellationTokenSource()){
                    forcedGrant=NewGrant(()=>true,returnedStop.Token);
                    int returnedCalls=0;
                    Interlocked.Exchange(ref fenceNativeEntries,0);
                    Volatile.Write(ref returnBarrier,()=>{Interlocked.Increment(ref returnedCalls);returnedStop.Cancel();});
                    try{
                        var expiredAfterNative=Search(6,CancellationToken.None);
                        var expiredPixels=Await(t=>t.Layout=="search"&&t.A>0,"Native return expiry independent movement missing");
                        Thread.Sleep(1000);
                        Require(returnedCalls==1&&fenceNativeEntries==1&&expiredAfterNative==("Uncertain",0,1,1,0,true)&&
                            expiredPixels.A<=firstSearch.A&&latest is {A:>0,Y:0,AX:0,ItemVisible:0,ItemActivations:0}&&latest.A==firstSearch.A&&
                            GetForegroundWindow()==originalForeground,"Native return expiry lost attempted effect or dispatched again");
                        Require(GetCursorPos(out var returnExpiryCursor)&&returnExpiryCursor==pointer,"Native return expiry moved physical cursor");
                        Console.WriteLine($"PASS grant expired at native return attempted={expiredAfterNative.Attempted} completed={expiredAfterNative.Actions} possible_effect={expiredAfterNative.PossibleEffect} offset={latest!.A}");
                    }finally{Volatile.Write(ref returnBarrier,null);forcedGrant=null;}
                }
            }else Console.WriteLine("BASELINE no bounded grounded search interface");
            if(sustained>0){
                desiredLayout="page";
                Await(t=>t.Layout=="page"&&t.Y==0&&t.X==0,"Sustained fixture unavailable");
                Thread.Sleep(450);
                // Separate idle telemetry/control and sustained production block.
                // No forced GC or browser/system-memory inference in measured block.
                self.Refresh();
                long idleAlloc=GC.GetTotalAllocatedBytes(true),idlePrivate=self.PrivateMemorySize64;
                int idleReceived=Volatile.Read(ref received);
                Thread.Sleep(5000);
                self.Refresh();
                Console.WriteLine($"STRESS_IDLE variant={args[3]} ms=5000 allocated_bytes={GC.GetTotalAllocatedBytes(true)-idleAlloc} private_delta={self.PrivateMemorySize64-idlePrivate} telemetry_reports={Volatile.Read(ref received)-idleReceived}");
                Require(Run("scroll down")=="Scrolled down.","Sustained warmup failed");
                Await(t=>t.Y>0,"Sustained warmup movement");
                self.Refresh();
                chrome.Refresh();
                long stressAlloc=GC.GetTotalAllocatedBytes(true),stressPrivate=self.PrivateMemorySize64,stressCpu=self.TotalProcessorTime.Ticks;
                long browserPrivate=chrome.PrivateMemorySize64,browserCpu=chrome.TotalProcessorTime.Ticks;
                int reportsStart=Volatile.Read(ref received),stressHandles=self.HandleCount,stressThreads=self.Threads.Count;
                int gen0=GC.CollectionCount(0),gen1=GC.CollectionCount(1),gen2=GC.CollectionCount(2);
                var sustainedTimes=new double[sustained];
                for(int i=0;i<sustained;i++){
                    var old=latest!;
                    bool upDirection=i%2==0;
                    long startTick=Stopwatch.GetTimestamp();
                    Require(Run(upDirection?"scroll up":"scroll down")==(upDirection?"Scrolled up.":"Scrolled down."),"Sustained production reply");
                    var observed=Await(t=>t.Layout=="page"&&(upDirection?t.Y<old.Y:t.Y>old.Y)&&t.Ends>old.Ends,"Sustained independent movement absent");
                    Require(observed.A==0&&observed.B==0&&observed.C==0&&observed.X==0&&observed.AX==0&&observed.CX==0,"Sustained wrong axis or pane");
                    sustainedTimes[i]=Stopwatch.GetElapsedTime(startTick).TotalMilliseconds;
                    if((i+1)%25==0 || i+1==sustained){
                        self.Refresh();chrome.Refresh();
                        var gc=GC.GetGCMemoryInfo();
                        long liveEstimate=GC.GetTotalMemory(false);
                        if(liveEstimate<0)Console.WriteLine($"GC_ESTIMATE_ANOMALY variant={args[3]} commands={i+1} raw={liveEstimate} gc_index={gc.Index} heap={gc.HeapSizeBytes} fragmentation={gc.FragmentedBytes}; exclude raw estimate from conclusions");
                        Console.WriteLine($"STRESS_CHECKPOINT variant={args[3]} commands={i+1} private_bytes={self.PrivateMemorySize64} private_delta={self.PrivateMemorySize64-stressPrivate} working_bytes={self.WorkingSet64} managed_live_estimate={liveEstimate} last_gc_heap={gc.HeapSizeBytes} last_gc_committed={gc.TotalCommittedBytes} last_gc_fragmented={gc.FragmentedBytes} allocated_bytes={GC.GetTotalAllocatedBytes(true)-stressAlloc} handles={self.HandleCount} handle_delta={self.HandleCount-stressHandles} threads={self.Threads.Count} thread_delta={self.Threads.Count-stressThreads} gen0={GC.CollectionCount(0)-gen0} gen1={GC.CollectionCount(1)-gen1} gen2={GC.CollectionCount(2)-gen2} telemetry_reports={Volatile.Read(ref received)-reportsStart} cpu_ms={TimeSpan.FromTicks(self.TotalProcessorTime.Ticks-stressCpu).TotalMilliseconds:F1} browser_main_private_delta={chrome.PrivateMemorySize64-browserPrivate} browser_main_working_bytes={chrome.WorkingSet64} browser_main_cpu_ms={TimeSpan.FromTicks(chrome.TotalProcessorTime.Ticks-browserCpu).TotalMilliseconds:F1}");
                        Require(GetCursorPos(out var stressCursor)&&stressCursor==pointer,"Sustained cursor moved");
                    }
                }
                Array.Sort(sustainedTimes);
                double Rank(double q)=>sustainedTimes[(int)Math.Ceiling(sustained*q)-1];
                Console.WriteLine($"STRESS_SUMMARY variant={args[3]} n={sustained} median_ms={(sustainedTimes[sustained/2-1]+sustainedTimes[sustained/2])/2:F1} p95_ms={Rank(.95):F1} p99_ms={Rank(.99):F1} max_ms={sustainedTimes[^1]:F1}");
                // Observe quiescence without forcing a collection. Browser main
                // excludes renderer processes; do not call this total browser RAM.
                Thread.Sleep(5000);self.Refresh();
                Console.WriteLine($"STRESS_QUIESCENT variant={args[3]} private_bytes={self.PrivateMemorySize64} managed_live_estimate={GC.GetTotalMemory(false)} handles={self.HandleCount} threads={self.Threads.Count}");
            }
            // Separate attribution experiment, outside clean benchmark windows.
            desiredLayout="page";
            Await(t=>t.Layout=="page"&&t.X==0,"Allocation profile page unavailable");
            Thread.Sleep(450);
            var idlePosition=latest!;
            Interlocked.Exchange(ref telemetryParseBytes,0);
            Interlocked.Exchange(ref telemetryParseCount,0);
            profileTelemetry=true;
            long activeBefore=GC.GetTotalAllocatedBytes(true);
            int activeReports=Volatile.Read(ref received);
            long activeStart=Stopwatch.GetTimestamp();
            Thread.Sleep(5000);
            long activeBytes=GC.GetTotalAllocatedBytes(true)-activeBefore;
            double activeMs=Stopwatch.GetElapsedTime(activeStart).TotalMilliseconds;
            profileTelemetry=false;
            int activeCount=Volatile.Read(ref received)-activeReports;
            long parseBytes=Interlocked.Read(ref telemetryParseBytes),parseCount=Interlocked.Read(ref telemetryParseCount);
            Console.WriteLine($"PROFILE_IDLE variant={args[3]} telemetry=on elapsed_ms={activeMs:F1} process_managed_bytes={activeBytes} reports={activeCount} synchronous_parse_bytes={parseBytes} measured_parse_reports={parseCount}");
            Interlocked.Exchange(ref pauseTelemetryRequested,1);
            Require(SpinWait.SpinUntil(()=>Volatile.Read(ref pauseTelemetryRequested)==0,3000),"Telemetry pause request not delivered");
            Thread.Sleep(300);
            int pausedReports=Volatile.Read(ref received);
            long pausedBefore=GC.GetTotalAllocatedBytes(true),pausedStart=Stopwatch.GetTimestamp();
            Thread.Sleep(5000);
            long pausedBytes=GC.GetTotalAllocatedBytes(true)-pausedBefore;
            double pausedMs=Stopwatch.GetElapsedTime(pausedStart).TotalMilliseconds;
            Require(Volatile.Read(ref received)==pausedReports,"Telemetry pause control still received requests");
            Console.WriteLine($"PROFILE_IDLE variant={args[3]} telemetry=paused elapsed_ms={pausedMs:F1} process_managed_bytes={pausedBytes} reports=0");
            Require(SpinWait.SpinUntil(()=>Volatile.Read(ref received)>pausedReports,5000),"Telemetry did not resume");
            Require(latest is {} afterIdle&&afterIdle.Y==idlePosition.Y&&afterIdle.X==idlePosition.X,"Idle control moved page");
            if(latest!.Y==0){
                Require(Run("scroll down")=="Scrolled down.","Profile warmup failed");
                Await(t=>t.Y>0,"Profile warmup no movement");
            }
            profileCore=true;
            try{
                for(int i=0;i<10;i++){
                    var old=latest!;
                    bool profileUp=i%2==0;
                    Require(Run(profileUp?"scroll up a little":"scroll down a little")==(profileUp?"Scrolled up.":"Scrolled down."),"Profile core reply");
                    var measured=Await(t=>t.Layout=="page"&&(profileUp?t.Y<old.Y:t.Y>old.Y)&&t.Ends>old.Ends,"Profile independent movement unavailable");
                    Require(measured.X==0&&measured.A==0&&measured.B==0&&measured.C==0,"Profile wrong axis");
                }
            }finally{profileCore=false;}
            ProbeOwnerReads(h,args[3],pointer);
            ProbeScrollEvents(h,args[3],phrase=>Run(phrase));
            ProbeLateMovement(args[3],phrase=>Run(phrase),pointer);
            ProbeLateMovement(args[3],phrase=>Run(phrase),pointer,"late-repeat");
            // Preserved baseline lacks horizontal routing; do not treat an
            // unsupported reference command as a comparative runtime failure.
            if(!baseline)ProbeLateMovement(args[3],phrase=>Run(phrase),pointer,"late-horizontal");
            Require(GetCursorPos(out var eventPointer)&&eventPointer==pointer,"Event calibration moved physical cursor");
            ProbeNativeWpf(root,args[1],password,args[3],pointer);
            Require(Volatile.Read(ref received)>10 && !serving.IsFaulted,"Telemetry server failed");
            return 0;
        }finally{
            if(!chrome.HasExited)chrome.Kill(true);
            if(!chrome.WaitForExit(10000))throw new Exception("Fixture Chrome did not exit");
            try{if(Directory.Exists(profile))Directory.Delete(profile,true);}
            catch(IOException){Console.WriteLine("Temporary profile cleanup deferred to disposable session");}
            catch(UnauthorizedAccessException){Console.WriteLine("Temporary profile cleanup deferred to disposable session");}
            server.Stop();
        }
    }
}



// Executable, test-only model of immutable authority publication and the
// pre-native commitment fence. It is compiled only into the disposable
// ScrollIntegration harness; it is not production dispatch code.
internal static class AuthorityStampPrototype
{
    // Test-only immutable identity envelope. The first six fields preserve
    // W03's durable tuple exactly; the remaining fields bind live context.
    sealed record Identity(
        string RunId,string TaskId,string ActionId,string IdempotencyKey,Guid AttemptId,
        long PlanVersion,string SpecSha256,long TaskGeneration,long ContextRevision,long SpeechRevision,
        long MonitorRevision,int ProcessId,long ProcessCreationQpc,string ProcessImagePath,string ProcessImageSha256,
        nint WindowHandle,long WindowGeneration,long WindowCreatedQpc,string WindowRootRuntimeId,
        long DocumentRevision,long TargetLifetimeRevision,string TargetRuntimeId,string TargetEvidenceId);

    sealed class AuthorityStamp
    {
        internal readonly Guid OwnerId;
        internal readonly long Issuance;
        internal readonly Guid IssuanceNonce;
        internal readonly string RunId,TaskId,ActionId,IdempotencyKey,SpecSha256;
        internal readonly string ProcessImagePath,ProcessImageSha256,WindowRootRuntimeId,TargetRuntimeId,TargetEvidenceId;
        internal readonly Guid AttemptId;
        internal readonly long PlanVersion,TaskGeneration,ContextRevision,SpeechRevision,MonitorRevision;
        internal readonly int ProcessId;
        internal readonly long ProcessCreationQpc,WindowGeneration,WindowCreatedQpc,DocumentRevision,TargetLifetimeRevision;
        internal readonly nint WindowHandle;
        internal readonly long CancellationEpoch;

        internal AuthorityStamp(Guid ownerId,long issuance,Identity identity,long cancellationEpoch)
        {
            OwnerId=ownerId;Issuance=issuance;IssuanceNonce=Guid.NewGuid();
            RunId=identity.RunId;TaskId=identity.TaskId;ActionId=identity.ActionId;
            IdempotencyKey=identity.IdempotencyKey;AttemptId=identity.AttemptId;
            PlanVersion=identity.PlanVersion;SpecSha256=identity.SpecSha256;TaskGeneration=identity.TaskGeneration;
            ContextRevision=identity.ContextRevision;SpeechRevision=identity.SpeechRevision;MonitorRevision=identity.MonitorRevision;
            ProcessId=identity.ProcessId;ProcessCreationQpc=identity.ProcessCreationQpc;
            ProcessImagePath=identity.ProcessImagePath;ProcessImageSha256=identity.ProcessImageSha256;
            WindowHandle=identity.WindowHandle;WindowGeneration=identity.WindowGeneration;WindowCreatedQpc=identity.WindowCreatedQpc;
            WindowRootRuntimeId=identity.WindowRootRuntimeId;DocumentRevision=identity.DocumentRevision;
            TargetLifetimeRevision=identity.TargetLifetimeRevision;TargetRuntimeId=identity.TargetRuntimeId;
            TargetEvidenceId=identity.TargetEvidenceId;CancellationEpoch=cancellationEpoch;
        }
    }

    // One atomic publication pointer contains the current immutable stamp,
    // cancellation epoch, monotonic issuance high-water and consumption state.
    sealed class PublishedState
    {
        internal readonly long HighWater,CancellationEpoch;
        internal readonly AuthorityStamp? Current;
        internal readonly bool Consumed;
        internal PublishedState(long highWater,AuthorityStamp? current,long cancellationEpoch,bool consumed)
        {HighWater=highWater;Current=current;CancellationEpoch=cancellationEpoch;Consumed=consumed;}
    }

    // In-memory synthetic recovery snapshot only. The real durable journal and
    // restart persistence remain W03-owned; this fixture verifies the required
    // restore semantics without claiming disk durability.
    sealed class RecoverySnapshot
    {
        internal readonly Guid OwnerId;
        internal readonly long HighWater,CancellationEpoch;
        internal readonly string[] ActionIds,IdempotencyKeys;
        internal readonly Guid[] Attempts;
        internal RecoverySnapshot(Guid ownerId,long highWater,long cancellationEpoch,
            string[] actionIds,string[] idempotencyKeys,Guid[] attempts)
        {
            OwnerId=ownerId;HighWater=highWater;CancellationEpoch=cancellationEpoch;
            ActionIds=(string[])actionIds.Clone();IdempotencyKeys=(string[])idempotencyKeys.Clone();
            Attempts=(Guid[])attempts.Clone();
        }
    }

    sealed class AttemptReceipt
    {
        int phase; // 0 authorized, 1 possible effect committed, 2 native entered, 3 native returned
        int movementObserved,localVerified,reconciled;
        internal bool Attempted=>Volatile.Read(ref phase)>=1;
        internal bool NativeEntered=>Volatile.Read(ref phase)>=2;
        internal bool NativeReturned=>Volatile.Read(ref phase)>=3;
        internal bool PossibleEffect=>Attempted;
        internal bool MovementObserved=>Volatile.Read(ref movementObserved)!=0;
        internal bool LocalVerified=>Volatile.Read(ref localVerified)!=0;
        internal bool Reconciled=>Volatile.Read(ref reconciled)!=0;
        internal bool TryMarkAttempted()=>Interlocked.CompareExchange(ref phase,1,0)==0;
        internal bool TryMarkNativeEntered()=>Interlocked.CompareExchange(ref phase,2,1)==1;
        internal bool TryMarkNativeReturned()=>Interlocked.CompareExchange(ref phase,3,2)==2;
        internal void MarkMovementObserved()=>Interlocked.Exchange(ref movementObserved,1);
        internal void MarkLocalVerified()=>Interlocked.Exchange(ref localVerified,1);
        internal bool TryMarkReconciled(bool exactIdentity,bool independentCausalEvidence)
        {
            if(!NativeReturned||!MovementObserved||!LocalVerified||!exactIdentity||!independentCausalEvidence)return false;
            return Interlocked.CompareExchange(ref reconciled,1,0)==0;
        }
    }

    sealed class DispatchUse
    {
        internal readonly AuthorityStamp Stamp;
        internal readonly PublishedState UnconsumedState,ConsumedState;
        internal readonly AttemptReceipt Receipt=new();
        internal DispatchUse(AuthorityStamp stamp)
        {
            Stamp=stamp;
            // Both states are allocated before target validation/dispatch.
            // The post-validation compare-and-consume path allocates nothing.
            UnconsumedState=new PublishedState(stamp.Issuance,stamp,stamp.CancellationEpoch,false);
            ConsumedState=new PublishedState(stamp.Issuance,stamp,stamp.CancellationEpoch,true);
        }
    }

    sealed class AuthorityOwner
    {
        readonly Guid ownerId;
        readonly object issuanceGate=new();
        readonly System.Collections.Generic.HashSet<string> actionIds=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.HashSet<string> idempotencyKeys=new(StringComparer.Ordinal);
        readonly System.Collections.Generic.HashSet<Guid> attempts=new();
        long nextIssuance;
        PublishedState state;
        internal AuthorityStamp? CurrentForTest=>Volatile.Read(ref state).Current;

        internal AuthorityOwner()
        {
            ownerId=Guid.NewGuid();state=new PublishedState(0,null,0,false);
        }

        internal AuthorityOwner(RecoverySnapshot snapshot)
        {
            ownerId=snapshot.OwnerId;nextIssuance=snapshot.HighWater;
            state=new PublishedState(snapshot.HighWater,null,snapshot.CancellationEpoch,false);
            actionIds.UnionWith(snapshot.ActionIds);idempotencyKeys.UnionWith(snapshot.IdempotencyKeys);
            attempts.UnionWith(snapshot.Attempts);
        }

        static bool Valid(Identity x)
        {
            static bool Text(string s,int max)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=max;
            static bool Sha(string s)=>s.Length==64&&s.All(c=>(c>='0'&&c<='9')||(c>='a'&&c<='f'));
            return Text(x.RunId,128)&&Text(x.TaskId,128)&&Text(x.ActionId,128)&&Text(x.IdempotencyKey,256)&&
                Text(x.ProcessImagePath,1024)&&Sha(x.ProcessImageSha256)&&Text(x.WindowRootRuntimeId,256)&&
                Text(x.TargetRuntimeId,256)&&Text(x.TargetEvidenceId,256)&&x.AttemptId!=Guid.Empty&&
                x.PlanVersion>0&&x.TaskGeneration>0&&x.ContextRevision>0&&x.SpeechRevision>0&&x.MonitorRevision>0&&
                x.ProcessId>0&&x.ProcessCreationQpc>0&&x.WindowHandle!=(nint)0&&x.WindowGeneration>0&&
                x.WindowCreatedQpc>0&&x.DocumentRevision>0&&x.TargetLifetimeRevision>0&&Sha(x.SpecSha256);
        }

        // Issuance and uniqueness bookkeeping are owner-side operations.
        // No lock or arbitrary callback is reachable from FinalFence/TryConsume.
        internal DispatchUse Prepare(Identity identity)
        {
            if(!Valid(identity))throw new ArgumentException("Invalid immutable authority identity.");
            lock(issuanceGate)
            {
                if(actionIds.Contains(identity.ActionId)||idempotencyKeys.Contains(identity.IdempotencyKey)||
                    attempts.Contains(identity.AttemptId))
                    throw new InvalidOperationException("Conflicting action, idempotency or attempt identity.");
                actionIds.Add(identity.ActionId);idempotencyKeys.Add(identity.IdempotencyKey);attempts.Add(identity.AttemptId);
                long issuance=Interlocked.Increment(ref nextIssuance);
                if(issuance<=0)throw new InvalidOperationException("Authority issuance exhausted.");
                long epoch=Volatile.Read(ref state).CancellationEpoch;
                return new DispatchUse(new AuthorityStamp(ownerId,issuance,identity,epoch));
            }
        }

        internal bool Publish(DispatchUse use)
        {
            if(use.Stamp.OwnerId!=ownerId)return false;
            while(true)
            {
                var before=Volatile.Read(ref state);
                if(use.Stamp.Issuance<=before.HighWater||use.Stamp.CancellationEpoch!=before.CancellationEpoch)return false;
                if(ReferenceEquals(Interlocked.CompareExchange(ref state,use.UnconsumedState,before),before))return true;
            }
        }

        // Revocation invalidates both the published stamp and every prepared
        // but unpublished stamp by advancing the shared epoch/high-water state.
        internal bool RevokeCurrent()
        {
            while(true)
            {
                var before=Volatile.Read(ref state);
                var after=new PublishedState(before.HighWater,null,before.CancellationEpoch+1,false);
                if(ReferenceEquals(Interlocked.CompareExchange(ref state,after,before),before))return before.Current!=null;
            }
        }

        internal long AdvanceCancellationEpoch()
        {
            lock(issuanceGate)
            {
                while(true)
                {
                    var before=Volatile.Read(ref state);
                    var after=new PublishedState(before.HighWater,null,before.CancellationEpoch+1,false);
                    if(ReferenceEquals(Interlocked.CompareExchange(ref state,after,before),before))return after.CancellationEpoch;
                }
            }
        }

        // Bounded, side-effect-free final authority read. One immutable state
        // reference and token state; no provider, callback, lock, logging,
        // allocation or UI query. The subsequent CAS is a separate managed
        // one-use commitment, not an atomic operating-system dispatch.
        internal bool FinalFence(DispatchUse use,CancellationToken token)
        {
            if(token.IsCancellationRequested)return false;
            var observed=Volatile.Read(ref state);
            return ReferenceEquals(observed,use.UnconsumedState)&&!observed.Consumed&&!token.IsCancellationRequested;
        }

        // Preallocated compare-and-consume closes the managed read→claim gap:
        // if revocation/replacement wins after FinalFence, this CAS fails.
        // If consumption wins first, later revocation cannot uncommit the
        // action; the possible-effect receipt remains conservative.
        internal bool TryConsume(DispatchUse use,CancellationToken token)
        {
            if(token.IsCancellationRequested)return false;
            return ReferenceEquals(
                Interlocked.CompareExchange(ref state,use.ConsumedState,use.UnconsumedState),
                use.UnconsumedState);
        }

        internal RecoverySnapshot CaptureRecoverySnapshot()
        {
            lock(issuanceGate)
            {
                var current=Volatile.Read(ref state);
                long highWater=Math.Max(current.HighWater,Volatile.Read(ref nextIssuance));
                return new RecoverySnapshot(ownerId,highWater,current.CancellationEpoch,
                    actionIds.ToArray(),idempotencyKeys.ToArray(),attempts.ToArray());
            }
        }
    }

    sealed class Ledger
    {
        readonly AuthorityOwner owner;
        internal Ledger(AuthorityOwner owner){this.owner=owner;}
        // Durable intent is assumed to have been flushed by the real owner.
        // This model records the conservative possible-effect commitment only.
        internal bool CommitAttempt(DispatchUse use,CancellationToken token)
        {
            if(!owner.FinalFence(use,token))return false;
            return use.Receipt.TryMarkAttempted();
        }
        // The receipt is already committed. Re-read current authority, then
        // atomically consume the exact preallocated publication state.
        internal bool EnterNative(DispatchUse use,CancellationToken token)
        {
            if(!use.Receipt.Attempted||!owner.FinalFence(use,token))return false;
            if(!owner.TryConsume(use,token))return false;
            return use.Receipt.TryMarkNativeEntered();
        }
    }

    static Identity NewIdentity(string suffix)=>new(
        "run-"+suffix,"task-"+suffix,"action-"+suffix,"idem-"+suffix,Guid.NewGuid(),
        1,new string('a',64),1,1,1,1,4242,1000,"C:\\fixture\\chrome.exe",new string('c',64),
        (nint)0x1234,1,2000,"window-root-"+suffix,1,1,"target-runtime-"+suffix,"target-"+suffix);

    static void Check(bool ok,string message)
    {
        if(!ok)throw new InvalidOperationException("AUTHORITY_STAMP_TEST_FAILED: "+message);
    }

    static DispatchUse PrepareAndPublish(AuthorityOwner owner,Identity identity)
    {
        var use=owner.Prepare(identity);
        Check(owner.Publish(use),"fresh authority publication rejected");
        return use;
    }

    static void CheckRevisionReplacement(string label,Func<Identity,Identity> change)
    {
        var owner=new AuthorityOwner();
        var first=PrepareAndPublish(owner,NewIdentity(label+"-old"));
        var replacement=owner.Prepare(change(NewIdentity(label+"-new")));
        Check(owner.Publish(replacement),"replacement publication failed: "+label);
        Check(!owner.FinalFence(first,CancellationToken.None)&&owner.FinalFence(replacement,CancellationToken.None),
            "old authority survived revision replacement: "+label);
    }

    internal static void Run()
    {
        var owner=new AuthorityOwner();
        var initial=PrepareAndPublish(owner,NewIdentity("initial"));
        Check(owner.FinalFence(initial,CancellationToken.None),"fresh stamp not current");
        Console.WriteLine("PASS immutable per-issuance stamp publication and exact reference fence");

        CheckRevisionReplacement("run",x=>x with {RunId="run-replaced"});
        CheckRevisionReplacement("task",x=>x with {TaskId="task-replaced",TaskGeneration=2});
        CheckRevisionReplacement("plan-version",x=>x with {PlanVersion=2});
        CheckRevisionReplacement("speech",x=>x with {SpeechRevision=2});
        CheckRevisionReplacement("context",x=>x with {ContextRevision=2});
        CheckRevisionReplacement("monitor",x=>x with {MonitorRevision=2});
        CheckRevisionReplacement("process-id",x=>x with {ProcessId=4243});
        CheckRevisionReplacement("process-creation",x=>x with {ProcessCreationQpc=1001});
        CheckRevisionReplacement("process-image",x=>x with {ProcessImageSha256=new string('d',64)});
        CheckRevisionReplacement("window-handle",x=>x with {WindowHandle=(nint)0x1235});
        CheckRevisionReplacement("window-generation",x=>x with {WindowGeneration=2});
        CheckRevisionReplacement("window-created",x=>x with {WindowCreatedQpc=2001});
        CheckRevisionReplacement("window-root-runtime",x=>x with {WindowRootRuntimeId="window-root-replaced"});
        CheckRevisionReplacement("document",x=>x with {DocumentRevision=2});
        CheckRevisionReplacement("target-runtime",x=>x with {TargetRuntimeId="target-runtime-replaced"});
        CheckRevisionReplacement("target-lifetime",x=>x with {TargetLifetimeRevision=2});
        CheckRevisionReplacement("target-evidence",x=>x with {TargetEvidenceId="target-replaced"});
        CheckRevisionReplacement("specification",x=>x with {SpecSha256=new string('b',64)});
        Console.WriteLine("PASS six-field durable tuple plus task/speech/context/monitor/process/window/document/target/spec replacement fences");

        var cancellationOwner=new AuthorityOwner();
        var cancellationUse=PrepareAndPublish(cancellationOwner,NewIdentity("cancel-epoch"));
        cancellationOwner.AdvanceCancellationEpoch();
        Check(!cancellationOwner.FinalFence(cancellationUse,CancellationToken.None),
            "independent cancellation epoch did not revoke stamp");
        Console.WriteLine("PASS independent cancellation epoch revocation");

        var abaOwner=new AuthorityOwner();
        var old=PrepareAndPublish(abaOwner,NewIdentity("aba-old"));
        var newer=PrepareAndPublish(abaOwner,NewIdentity("aba-new"));
        Check(!abaOwner.Publish(old)&&!abaOwner.FinalFence(old,CancellationToken.None)&&
            abaOwner.FinalFence(newer,CancellationToken.None),"old issuance was republished (ABA)");
        Check(!abaOwner.Publish(newer)&&!abaOwner.Publish(old),
            "revoked/consumed issuance was republished");
        Console.WriteLine("PASS non-reusable issuance high-water prevents ABA and stale republish");

        var restartOwner=new AuthorityOwner();
        var preRestart=PrepareAndPublish(restartOwner,NewIdentity("restart-prior"));
        var recoveredOwner=new AuthorityOwner(restartOwner.CaptureRecoverySnapshot());
        Check(!recoveredOwner.Publish(preRestart)&&!recoveredOwner.FinalFence(preRestart,CancellationToken.None),
            "pre-restart stamp was restored as current");
        bool replayRejected=false;
        try
        {
            recoveredOwner.Prepare(NewIdentity("restart-replay") with
            {ActionId=preRestart.Stamp.ActionId,IdempotencyKey=preRestart.Stamp.IdempotencyKey,AttemptId=preRestart.Stamp.AttemptId});
        }
        catch(InvalidOperationException){replayRejected=true;}
        var afterRestart=PrepareAndPublish(recoveredOwner,NewIdentity("restart-new"));
        Check(replayRejected&&afterRestart.Stamp.Issuance>preRestart.Stamp.Issuance&&
            recoveredOwner.FinalFence(afterRestart,CancellationToken.None),
            "synthetic restart recovery lost replay protection or fresh issuance");
        Console.WriteLine("PASS synthetic restart snapshot retires old stamps and preserves replay protection");

        var raceOwner=new AuthorityOwner();
        var raceA=raceOwner.Prepare(NewIdentity("race-a"));
        var raceB=raceOwner.Prepare(NewIdentity("race-b"));
        using(var gate=new Barrier(3))
        {
            var a=Task.Run(()=>{gate.SignalAndWait();raceOwner.Publish(raceA);});
            var b=Task.Run(()=>{gate.SignalAndWait();raceOwner.Publish(raceB);});
            gate.SignalAndWait();
            Task.WaitAll(a,b);
        }
        var highest=raceA.Stamp.Issuance>raceB.Stamp.Issuance?raceA:raceB;
        Check(ReferenceEquals(raceOwner.CurrentForTest,highest.Stamp),
            "concurrent publication allowed older issuance to replace newer");
        Console.WriteLine("PASS concurrent authority replacement preserves monotonic high-water");

        var conflictOwner=new AuthorityOwner();
        var conflict=PrepareAndPublish(conflictOwner,NewIdentity("conflict"));
        bool actionConflict=false,keyConflict=false,attemptConflict=false;
        try{conflictOwner.Prepare(NewIdentity("other") with {ActionId=conflict.Stamp.ActionId,SpecSha256=new string('b',64)});}
        catch(InvalidOperationException){actionConflict=true;}
        try{conflictOwner.Prepare(NewIdentity("other-key") with {IdempotencyKey=conflict.Stamp.IdempotencyKey});}
        catch(InvalidOperationException){keyConflict=true;}
        try{conflictOwner.Prepare(NewIdentity("other-attempt") with {AttemptId=conflict.Stamp.AttemptId});}
        catch(InvalidOperationException){attemptConflict=true;}
        Check(actionConflict&&keyConflict&&attemptConflict,"conflicting durable identities were accepted");
        Console.WriteLine("PASS conflicting action/specification, idempotency and attempt identities refused");

        var claimOwner=new AuthorityOwner();
        var sharedUse=PrepareAndPublish(claimOwner,NewIdentity("shared-ledgers"));
        int accepted=0;
        Parallel.For(0,64,i=>{
            var ledger=new Ledger(claimOwner);
            if(ledger.CommitAttempt(sharedUse,CancellationToken.None))Interlocked.Increment(ref accepted);
        });
        Check(accepted==1&&sharedUse.Receipt.Attempted,
            "separate ledger instances committed one possible-effect receipt more than once");
        int entered=0;
        Parallel.For(0,64,i=>{
            var ledger=new Ledger(claimOwner);
            if(ledger.EnterNative(sharedUse,CancellationToken.None))Interlocked.Increment(ref entered);
        });
        Check(entered==1&&sharedUse.Receipt.NativeEntered&&!claimOwner.FinalFence(sharedUse,CancellationToken.None),
            "separate ledgers consumed the same authority state more than once");
        Console.WriteLine("PASS 64 independent ledgers: one attempted receipt and one atomic native-entry commitment");

        var boundaryOwner=new AuthorityOwner();
        var boundaryUse=PrepareAndPublish(boundaryOwner,NewIdentity("predicate-after-record"));
        var boundaryLedger=new Ledger(boundaryOwner);
        Check(boundaryLedger.CommitAttempt(boundaryUse,CancellationToken.None),"attempt receipt did not commit");
        Check(boundaryUse.Receipt.PossibleEffect,"attempt commitment lost possible-effect state");
        boundaryOwner.RevokeCurrent();
        bool enteredAfterPredicateRevocation=boundaryLedger.EnterNative(boundaryUse,CancellationToken.None);
        Check(!enteredAfterPredicateRevocation&&boundaryUse.Receipt.Attempted&&
            !boundaryUse.Receipt.NativeEntered&&!boundaryUse.Receipt.NativeReturned&&!boundaryUse.Receipt.Reconciled,
            "predicate-only revocation after attempt record crossed native entry or erased uncertainty");
        Console.WriteLine("PASS predicate-only revocation after attempted record: attempted=1 possible_effect=1 native_entries=0");

        var gapOwner=new AuthorityOwner();
        var gapUse=PrepareAndPublish(gapOwner,NewIdentity("revocation-between-read-and-cas"));
        var gapLedger=new Ledger(gapOwner);
        Check(gapLedger.CommitAttempt(gapUse,CancellationToken.None)&&gapOwner.FinalFence(gapUse,CancellationToken.None),
            "pre-consume read fence did not establish current stamp");
        gapOwner.RevokeCurrent();
        bool staleConsume=gapOwner.TryConsume(gapUse,CancellationToken.None);
        Check(!staleConsume&&!gapLedger.EnterNative(gapUse,CancellationToken.None)&&
            gapUse.Receipt.PossibleEffect&&!gapUse.Receipt.NativeEntered,
            "revocation between final read and compare-and-consume crossed native entry");
        Console.WriteLine("PASS revocation between final read and preallocated CAS: consume=0 native_entries=0 possible_effect=1");

        var postCommitOwner=new AuthorityOwner();
        var postCommitUse=PrepareAndPublish(postCommitOwner,NewIdentity("revocation-after-commit"));
        var postCommitLedger=new Ledger(postCommitOwner);
        Check(postCommitLedger.CommitAttempt(postCommitUse,CancellationToken.None)&&
            postCommitOwner.FinalFence(postCommitUse,CancellationToken.None)&&
            postCommitOwner.TryConsume(postCommitUse,CancellationToken.None),
            "managed one-use commitment failed");
        postCommitOwner.RevokeCurrent();
        Check(postCommitUse.Receipt.TryMarkNativeEntered()&&postCommitUse.Receipt.PossibleEffect,
            "revocation after managed commitment incorrectly erased the possible effect");
        Console.WriteLine("PASS revocation after managed commitment preserves possible effect; OS boundary remains non-atomic");

        var tokenOwner=new AuthorityOwner();
        var tokenUse=PrepareAndPublish(tokenOwner,NewIdentity("token-after-record"));
        var tokenLedger=new Ledger(tokenOwner);
        using(var stop=new CancellationTokenSource())
        {
            Check(tokenLedger.CommitAttempt(tokenUse,stop.Token),"token-boundary attempt receipt did not commit");
            stop.Cancel();
            Check(!tokenLedger.EnterNative(tokenUse,stop.Token)&&tokenUse.Receipt.PossibleEffect&&
                !tokenUse.Receipt.NativeEntered,"post-record cancellation lost possible effect or entered native call");
        }
        Console.WriteLine("PASS cancellation after attempted record preserves conservative possible effect");

        var returnOwner=new AuthorityOwner();
        var returnUse=PrepareAndPublish(returnOwner,NewIdentity("native-return-expiry"));
        var returnLedger=new Ledger(returnOwner);
        Check(returnLedger.CommitAttempt(returnUse,CancellationToken.None)&&
            returnLedger.EnterNative(returnUse,CancellationToken.None)&&returnUse.Receipt.TryMarkNativeReturned(),
            "native entry/return model failed");
        returnUse.Receipt.MarkMovementObserved();returnUse.Receipt.MarkLocalVerified();
        Check(returnOwner.RevokeCurrent()&&!returnOwner.FinalFence(returnUse,CancellationToken.None)&&
            returnUse.Receipt.NativeEntered&&returnUse.Receipt.NativeReturned&&!returnUse.Receipt.Reconciled,
            "native-return expiry was incorrectly promoted to completion");
        Check(!returnUse.Receipt.TryMarkReconciled(true,false)&&!returnUse.Receipt.TryMarkReconciled(false,true),
            "local state without both exact identity and independent causal evidence completed");
        Console.WriteLine("PASS native-return expiry remains unreconciled without independent causal evidence");

        var visualOnly=new AttemptReceipt();
        visualOnly.MarkMovementObserved();visualOnly.MarkLocalVerified();
        Check(!visualOnly.TryMarkReconciled(true,true)&&!visualOnly.PossibleEffect&&!visualOnly.NativeEntered,
            "visible movement without authorized native entry completed");
        var noMovement=new AttemptReceipt();
        Check(noMovement.TryMarkAttempted()&&noMovement.TryMarkNativeEntered()&&noMovement.TryMarkNativeReturned(),
            "no-movement native evidence setup failed");
        noMovement.MarkLocalVerified();
        Check(!noMovement.TryMarkReconciled(true,true),
            "provider/native success without observed movement completed");
        Console.WriteLine("PASS movement without native entry and native return without movement both remain incomplete");

        var measuredOwner=new AuthorityOwner();
        var measuredUse=PrepareAndPublish(measuredOwner,NewIdentity("fence-benchmark"));
        for(int i=0;i<1000;i++)Check(measuredOwner.FinalFence(measuredUse,CancellationToken.None),"warmup fence failed");
        // Timer-pair calibration plus batched trials: individual operations
        // can be shorter than one timestamp tick. This is a synthetic local
        // predicate, not the W03 journal/receipt/one-use admission path.
        const int trials=64,batch=512;
        var timerPairs=new long[trials];
        var samples=new long[trials];
        for(int i=0;i<trials;i++){
            long tick=Stopwatch.GetTimestamp();
            timerPairs[i]=Stopwatch.GetTimestamp()-tick;
        }
        long allocatedBefore=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<trials;i++){
            long start=Stopwatch.GetTimestamp();
            for(int j=0;j<batch;j++)
                if(!measuredOwner.FinalFence(measuredUse,CancellationToken.None))
                    throw new InvalidOperationException("benchmark fence refused");
            samples[i]=Stopwatch.GetTimestamp()-start;
        }
        long allocated=GC.GetAllocatedBytesForCurrentThread()-allocatedBefore;
        Array.Sort(timerPairs);Array.Sort(samples);
        double Ns(long ticks)=>ticks*1_000_000_000.0/Stopwatch.Frequency;
        double PerOp(double p)=>Ns(samples[(int)Math.Ceiling(p*trials)-1])/batch;
        Check(allocated==0,"final fence allocated managed memory: "+allocated);
        Console.WriteLine($"AUTHORITY_FENCE_BATCH trials={trials} batch={batch} n={trials*batch} frequency_hz={Stopwatch.Frequency} tick_ns={Ns(1):F2} timer_pair_p50_ns={Ns(timerPairs[trials/2]):F2} timer_pair_p95_ns={Ns(timerPairs[(int)Math.Ceiling(.95*trials)-1]):F2} raw_batch_mean_p50_ns={PerOp(.5):F2} raw_batch_mean_p95_ns={PerOp(.95):F2} raw_batch_mean_p99_ns={PerOp(.99):F2} raw_batch_mean_max_ns={PerOp(1):F2} managed_allocated_bytes={allocated}");
        Console.WriteLine("PASS bounded side-effect-free authority fence allocation check");
    }
}
