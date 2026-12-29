using System.Diagnostics;

namespace DrewOrbit;

internal enum WorkPriority { Background=0, Interactive=1 }
internal sealed record ScheduledWork(string Id,string Model,WorkPriority Priority,long Generation,DateTimeOffset EnqueuedUtc,CancellationToken Cancellation,string? LatestKey=null);
internal sealed record DeviceOffer(string Device,bool Available,bool ModelValidated,int QueueDepth,int QueueCapacity,long FreeMemoryBytes,double? UtilizationPercent,bool ForegroundContended=false,bool ThermallyLimited=false,DateTimeOffset? ObservedUtc=null,long? TotalMemoryBytes=null,long? BackendGeneration=null);
internal sealed record ResourceReservation(Guid Id,string Device,long MemoryBytes,long Generation,long BackendGeneration,long Sequence);
internal sealed class ActiveResourceReservation(ResourceReservation handle,CancellationToken cancellation){internal ResourceReservation Handle{get;}=handle;internal CancellationToken Cancellation{get;}=cancellation;internal bool DispatchStarted{get;set;}internal bool BackendAccepted{get;set;}internal bool CancellationRequested{get;set;}}
internal sealed record DeviceChoice(string? Device,bool ExplicitFallback,string Reason);
internal sealed record ResourceAccountingSnapshot(ResourceReservation[] Active,Dictionary<string,long> ReservedBytes,Dictionary<string,int> ReservedSlots);

// Deterministic policy prototype. It owns only queued work metadata; it never
// starts or cancels backend work and therefore cannot claim actual device use.
internal sealed class ResourceBudgetScheduler(int capacity,TimeSpan maxQueueAge,TimeSpan agingStep)
{
    readonly List<ScheduledWork> pending=new();
    readonly object gate=new();
    readonly Dictionary<Guid,ActiveResourceReservation> reservations=new();
    readonly Dictionary<string,long> reservedBytes=new(StringComparer.Ordinal);
    readonly Dictionary<string,int> reservedSlots=new(StringComparer.Ordinal);
    long nextReservationSequence;
    internal int ReservationCount{get{lock(gate)return reservations.Count;}}
    internal long ReservedBytes(string device){lock(gate)return reservedBytes.GetValueOrDefault(device);}
    internal int Count{get{lock(gate)return pending.Count;}}
    internal ResourceAccountingSnapshot AccountingSnapshot(){lock(gate)return new(reservations.Values.Select(x=>x.Handle).ToArray(),new(reservedBytes,StringComparer.Ordinal),new(reservedSlots,StringComparer.Ordinal));}

    internal bool TryEnqueue(ScheduledWork work,out string? replacedOrEvicted){lock(gate){
        replacedOrEvicted=null;
        if(capacity<1||maxQueueAge<=TimeSpan.Zero||agingStep<=TimeSpan.Zero)throw new InvalidOperationException("Scheduler limits must be positive.");
        if(work.Cancellation.IsCancellationRequested)return false;
        if(work.LatestKey is not null){
            int old=pending.FindIndex(x=>x.LatestKey==work.LatestKey);
            if(old>=0){replacedOrEvicted=pending[old].Id;pending.RemoveAt(old);}
        }
        if(pending.Count>=capacity){
            if(work.Priority!=WorkPriority.Interactive)return false;
            int background=pending.FindIndex(x=>x.Priority==WorkPriority.Background);
            if(background<0)return false;
            replacedOrEvicted=pending[background].Id;pending.RemoveAt(background);
        }
        pending.Add(work);return true;
    }}

    internal ScheduledWork? TakeNext(DateTimeOffset now,long currentGeneration){lock(gate){
        pending.RemoveAll(x=>x.Cancellation.IsCancellationRequested||x.Generation!=currentGeneration||now<x.EnqueuedUtc||now-x.EnqueuedUtc>maxQueueAge);
        if(pending.Count==0)return null;
        int best=0;long bestScore=Score(pending[0],now);
        for(int i=1;i<pending.Count;i++){long score=Score(pending[i],now);if(score>bestScore||(score==bestScore&&pending[i].EnqueuedUtc<pending[best].EnqueuedUtc)){best=i;bestScore=score;}}
        ScheduledWork chosen=pending[best];pending.RemoveAt(best);return chosen;
    }}

internal bool TryReserve(ScheduledWork work,long currentGeneration,long modelMemoryBytes,IReadOnlyList<DeviceOffer> offers,IReadOnlyList<string> preference,DateTimeOffset now,TimeSpan maxTelemetryAge,out ResourceReservation? reservation,string? previousDevice=null,double switchMargin=0.05){lock(gate){
        reservation=null;if(maxTelemetryAge<=TimeSpan.Zero||!double.IsFinite(switchMargin)||switchMargin<0||switchMargin>1||work.Generation!=currentGeneration||work.Cancellation.IsCancellationRequested||now<work.EnqueuedUtc||now-work.EnqueuedUtc>maxQueueAge)return false;
        var adjusted=new List<DeviceOffer>();
        foreach(var offer in offers){
            if(offer.ObservedUtc is not DateTimeOffset observed||observed>now||now-observed>maxTelemetryAge)continue;
            if(offer.TotalMemoryBytes is long total&&(total<=0||offer.FreeMemoryBytes<0||offer.FreeMemoryBytes>total))continue;
            if(offer.BackendGeneration is not long offerGeneration||offerGeneration<=0)continue;
            long held=reservedBytes.GetValueOrDefault(offer.Device);int slots=reservedSlots.GetValueOrDefault(offer.Device);
            long queue=(long)offer.QueueDepth+slots;long free=held>offer.FreeMemoryBytes?-1:offer.FreeMemoryBytes-held;
            adjusted.Add(offer with{QueueDepth=queue>int.MaxValue?int.MaxValue:(int)queue,FreeMemoryBytes=free});
        }
        var choice=ChooseDevice(work,modelMemoryBytes,adjusted,preference,previousDevice,switchMargin);if(choice.Device is null||work.Cancellation.IsCancellationRequested)return false;var selected=adjusted.Where(x=>x.Device==choice.Device).ToArray();if(selected.Length!=1||selected[0].BackendGeneration is not long backendGeneration)return false;
        var handle=new ResourceReservation(Guid.NewGuid(),choice.Device,modelMemoryBytes,work.Generation,backendGeneration,checked(++nextReservationSequence));
        reservations.Add(handle.Id,new ActiveResourceReservation(handle,work.Cancellation));reservedBytes[handle.Device]=reservedBytes.GetValueOrDefault(handle.Device)+modelMemoryBytes;reservedSlots[handle.Device]=reservedSlots.GetValueOrDefault(handle.Device)+1;reservation=handle;return true;
    }}

    bool TryGetLocked(ResourceReservation handle,out ActiveResourceReservation entry){if(reservations.TryGetValue(handle.Id,out entry!)&&entry.Handle==handle)return true;entry=null!;return false;}
    internal bool TryBeginDispatch(ResourceReservation handle,long currentGeneration,DeviceOffer currentOffer,DateTimeOffset now,TimeSpan maxTelemetryAge){lock(gate){if(!TryGetLocked(handle,out var entry)||entry.DispatchStarted)return false;if(entry.CancellationRequested||entry.Cancellation.IsCancellationRequested||handle.Generation!=currentGeneration){ReleaseLocked(handle.Id,entry);return false;}if(maxTelemetryAge<=TimeSpan.Zero||currentOffer.Device!=handle.Device||currentOffer.BackendGeneration!=handle.BackendGeneration||currentOffer.ObservedUtc is not DateTimeOffset observed||observed>now||now-observed>maxTelemetryAge||!currentOffer.Available||!currentOffer.ModelValidated||currentOffer.ThermallyLimited||currentOffer.QueueCapacity<1||currentOffer.QueueDepth<0||currentOffer.UtilizationPercent is double utilization&&(!double.IsFinite(utilization)||utilization<0||utilization>100)||currentOffer.TotalMemoryBytes is long total&&(total<=0||currentOffer.FreeMemoryBytes<0||currentOffer.FreeMemoryBytes>total)||currentOffer.FreeMemoryBytes<reservedBytes.GetValueOrDefault(handle.Device)||(long)currentOffer.QueueDepth+reservedSlots.GetValueOrDefault(handle.Device)>currentOffer.QueueCapacity){ReleaseLocked(handle.Id,entry);return false;}entry.DispatchStarted=true;return true;}}
    internal bool MarkBackendAccepted(ResourceReservation handle,long backendGeneration){lock(gate){if(!TryGetLocked(handle,out var entry)||!entry.DispatchStarted||entry.BackendAccepted||backendGeneration!=handle.BackendGeneration)return false;entry.BackendAccepted=true;return true;}}
    internal bool RequestCancellation(ResourceReservation handle){lock(gate){if(!TryGetLocked(handle,out var entry))return false;entry.CancellationRequested=true;if(!entry.DispatchStarted){ReleaseLocked(handle.Id,entry);}return true;}}
    internal bool ConfirmBackendResourcesReleased(ResourceReservation handle,long backendGeneration){lock(gate){if(!TryGetLocked(handle,out var entry)||backendGeneration!=handle.BackendGeneration)return false;ReleaseLocked(handle.Id,entry);return true;}}
    internal int InvalidateGeneration(long currentGeneration){lock(gate){int affected=0;foreach(var pair in reservations.ToArray()){if(pair.Value.Handle.Generation==currentGeneration)continue;affected++;pair.Value.CancellationRequested=true;if(!pair.Value.DispatchStarted)ReleaseLocked(pair.Key,pair.Value);}return affected;}}
    void ReleaseLocked(Guid id,ActiveResourceReservation entry){reservations.Remove(id);long bytes=reservedBytes.GetValueOrDefault(entry.Handle.Device)-entry.Handle.MemoryBytes;if(bytes<=0)reservedBytes.Remove(entry.Handle.Device);else reservedBytes[entry.Handle.Device]=bytes;int slots=reservedSlots.GetValueOrDefault(entry.Handle.Device)-1;if(slots<=0)reservedSlots.Remove(entry.Handle.Device);else reservedSlots[entry.Handle.Device]=slots;}

    long Score(ScheduledWork work,DateTimeOffset now){long ageSteps=(long)Math.Max(0,(now-work.EnqueuedUtc).TotalSeconds/agingStep.TotalSeconds);return (long)work.Priority*100+Math.Min(1000,ageSteps);}

    internal static DeviceChoice ChooseDevice(ScheduledWork work,long modelMemoryBytes,IReadOnlyList<DeviceOffer> offers,IReadOnlyList<string> preference,string? currentDevice=null,double switchMargin=0){
        if(modelMemoryBytes<0)return new(null,false,"invalid memory estimate");if(!double.IsFinite(switchMargin)||switchMargin<0||switchMargin>1)return new(null,false,"invalid hysteresis margin");
        var eligible=offers.Where(x=>x.Available&&x.ModelValidated&&x.QueueCapacity>0&&x.QueueDepth>=0&&x.QueueDepth<x.QueueCapacity&&x.FreeMemoryBytes>=modelMemoryBytes&&(x.TotalMemoryBytes is null||(x.TotalMemoryBytes.Value>0&&x.FreeMemoryBytes<=x.TotalMemoryBytes.Value))&&(x.UtilizationPercent is null||(double.IsFinite(x.UtilizationPercent.Value)&&x.UtilizationPercent.Value>=0&&x.UtilizationPercent.Value<=100))&&!x.ThermallyLimited).ToArray();
        if(eligible.Length==0)return new(null,false,"no available backend has validated model support, queue capacity and memory headroom");
        double Cost(DeviceOffer x){double queued=(double)x.QueueDepth/x.QueueCapacity;double utilization=(x.UtilizationPercent??50)/100d;double memoryPressure=modelMemoryBytes/(double)Math.Max(1,x.FreeMemoryBytes);double contention=x.ForegroundContended?(work.Priority==WorkPriority.Interactive?.10:.30):0;int rank=-1;for(int i=0;i<preference.Count;i++)if(preference[i]==x.Device){rank=i;break;}double preferencePenalty=rank<0?1.0:rank*.001;return queued*.45+utilization*.35+memoryPressure*.10+contention+preferencePenalty;}
        DeviceOffer selected=eligible.OrderBy(Cost).First();bool retained=false;if(currentDevice is not null&&selected.Device!=currentDevice){var current=eligible.FirstOrDefault(x=>x.Device==currentDevice);if(current is not null&&Cost(current)<=Cost(selected)+switchMargin){selected=current;retained=true;}}bool fallback=preference.Count>0&&selected.Device!=preference[0];
        return new(selected.Device,fallback,retained?$"retained eligible {selected.Device} within hysteresis margin":preference.Count==0?$"selected validated {selected.Device}; no device preference was supplied":fallback?$"explicit fallback to validated {selected.Device}; preferred device was not selected":"selected validated preferred device");
    }

    internal static int SelfTest(){int passed=0;void Check(bool ok,string name){if(!ok)throw new Exception("FAIL scheduler: "+name);Console.WriteLine("PASS scheduler "+name);passed++;}
        var now=DateTimeOffset.UnixEpoch;var q=new ResourceBudgetScheduler(2,TimeSpan.FromHours(2),TimeSpan.FromSeconds(30));
        Check(q.TryEnqueue(new("old","tiny",WorkPriority.Background,1,now,default,"screen"),out _),"enqueue accepted");
        Check(q.TryEnqueue(new("new","tiny",WorkPriority.Background,1,now.AddSeconds(1),default,"screen"),out var replaced)&&replaced=="old"&&q.Count==1,"latest-only background replaces stale queued work");
        q=new ResourceBudgetScheduler(1,TimeSpan.FromHours(2),TimeSpan.FromSeconds(30));q.TryEnqueue(new("batch","tiny",WorkPriority.Background,1,now,default),out _);
        Check(q.TryEnqueue(new("click","tiny",WorkPriority.Interactive,1,now,default),out replaced)&&replaced=="batch","interactive work evicts background work at capacity");
        q=new ResourceBudgetScheduler(1,TimeSpan.FromHours(2),TimeSpan.FromSeconds(30));q.TryEnqueue(new("click-1","tiny",WorkPriority.Interactive,1,now,default),out _);
        Check(!q.TryEnqueue(new("click-2","tiny",WorkPriority.Interactive,1,now,default),out _)&&q.Count==1,"overload rejects excess interactive work without exceeding the bound");
        q=new ResourceBudgetScheduler(2,TimeSpan.FromHours(2),TimeSpan.FromSeconds(30));q.TryEnqueue(new("aged","tiny",WorkPriority.Background,1,now,default),out _);q.TryEnqueue(new("fresh","tiny",WorkPriority.Interactive,1,now.AddMinutes(51),default),out _);
        Check(q.TakeNext(now.AddMinutes(51),1)?.Id=="aged","aging prevents indefinite background starvation");
        q=new ResourceBudgetScheduler(32,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));Parallel.For(0,32,i=>q.TryEnqueue(new($"parallel-{i}","tiny",WorkPriority.Background,1,now,default),out _));
        Check(q.Count==32,"concurrent enqueue remains bounded and race-free");
        using(var canceled=new CancellationTokenSource()){q=new ResourceBudgetScheduler(2,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));q.TryEnqueue(new("cancel","tiny",WorkPriority.Interactive,1,now,canceled.Token),out _);canceled.Cancel();Check(q.TakeNext(now,1)==null,"canceled queued work is retired");}
        q=new ResourceBudgetScheduler(2,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));q.TryEnqueue(new("obsolete","tiny",WorkPriority.Interactive,1,now,default),out _);
        Check(q.TakeNext(now,2)==null,"generation mismatch retires obsolete work");
        q=new ResourceBudgetScheduler(2,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));q.TryEnqueue(new("stale","tiny",WorkPriority.Interactive,1,now,default),out _);
        Check(q.TakeNext(now.AddMinutes(3),1)==null,"queue-age bound retires stale work");
        q=new ResourceBudgetScheduler(2,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));q.TryEnqueue(new("future","tiny",WorkPriority.Interactive,1,now.AddMinutes(1),default),out _);Check(q.TakeNext(now,1)==null,"future-dated work is retired");
        var work=new ScheduledWork("ocr","ocr-int8",WorkPriority.Interactive,1,now,default);
        var npu=new DeviceOffer("NPU",true,true,0,1,8_000_000_000,5);var cpu=new DeviceOffer("CPU",true,true,0,4,16_000_000_000,10);
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[npu,cpu],["NPU","CPU"]).Device=="NPU","choose validated NPU when it has capacity and headroom");
        var unvalidatedNpu=npu with{ModelValidated=false};var fallback=ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[unvalidatedNpu,cpu],["NPU","CPU"]);
        Check(fallback.Device=="CPU"&&fallback.ExplicitFallback&&fallback.Reason.Contains("fallback"),"unvalidated NPU cannot be reported as acceleration and CPU fallback is explicit");
        Check(ResourceBudgetScheduler.ChooseDevice(work,3_000_000_000,[npu with{FreeMemoryBytes=2_000_000_000},cpu],["NPU","CPU"]).Device=="CPU","memory pressure excludes NPU");
        Check(ResourceBudgetScheduler.ChooseDevice(work,20_000_000_000,[npu with{ModelValidated=false},cpu with{ModelValidated=false}],["NPU","CPU"]).Device is null,"no validated backend fails closed");
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[npu with{UtilizationPercent=double.NaN},cpu with{UtilizationPercent=double.NaN}],["NPU","CPU"]).Device is null,"nonfinite utilization telemetry fails closed");
Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[npu with{ThermallyLimited=true},cpu],["NPU","CPU"]).Device=="CPU","thermal-limited device is not selected");
        q=new ResourceBudgetScheduler(4,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));var gpuSlightlyBetter=cpu with{Device="GPU",UtilizationPercent=28};var npuSlightlyWorse=npu with{UtilizationPercent=30};
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[gpuSlightlyBetter,npuSlightlyWorse],["GPU","NPU"]).Device=="GPU"&&ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[gpuSlightlyBetter,npuSlightlyWorse],["GPU","NPU"],"NPU",0.05).Device=="NPU","hysteresis avoids switching for a small telemetry change");
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[gpuSlightlyBetter,npuSlightlyWorse with{UtilizationPercent=90}],["GPU","NPU"],"NPU",0.05).Device=="GPU","hysteresis yields when the current device is materially worse");
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[gpuSlightlyBetter,npuSlightlyWorse],["GPU","NPU"],"NPU",1.01).Device is null,"out-of-range hysteresis margin fails closed");
var freshGpu=new DeviceOffer("GPU",true,true,0,4,1_000_000_000,5,false,false,now,2_000_000_000,1);
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{ObservedUtc=null}], ["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"reservation requires timestamped telemetry");
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{BackendGeneration=null}], ["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"reservation requires backend generation identity");
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{ObservedUtc=now.AddMinutes(-2)}], ["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"stale telemetry cannot reserve a device");
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{ObservedUtc=now.AddSeconds(1)}], ["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"future-dated telemetry cannot reserve a device");
        Check(!q.TryReserve(work with{EnqueuedUtc=now.AddMinutes(-3)},1,100_000_000,[freshGpu], ["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"expired queued work cannot reserve a device");
        Check(!q.TryReserve(work with{Generation=2},1,100_000_000,[freshGpu], ["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"stale generation cannot reserve a device");
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{FreeMemoryBytes=2_000_000_001}], ["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"contradictory free versus total memory is rejected");
        int memoryWins=0;ResourceReservation? memoryReservation=null;Parallel.For(0,16,i=>{if(q.TryReserve(work with{Id=$"mem-{i}"},1,700_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var r)){Interlocked.Increment(ref memoryWins);Interlocked.CompareExchange(ref memoryReservation,r,null);}});
        Check(memoryWins==1&&q.ReservedBytes("GPU")==700_000_000,"atomic concurrent reservations prevent memory oversubscription");
        Check(q.ConfirmBackendResourcesReleased(memoryReservation!,1)&&q.ReservedBytes("GPU")==0,"confirmed retirement releases reserved memory exactly once");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var reusedIdentity);var forgedAck=reusedIdentity! with{Sequence=memoryReservation!.Sequence};
        Check(!q.ConfirmBackendResourcesReleased(forgedAck,1)&&q.ReservedBytes("GPU")==100_000_000,"stale conflicting acknowledgment cannot release a newer reservation");
        Check(!q.ConfirmBackendResourcesReleased(reusedIdentity!,2)&&q.ConfirmBackendResourcesReleased(reusedIdentity!,1)&&!q.ConfirmBackendResourcesReleased(reusedIdentity!,1),"backend-generation check and double release are safe");
        int queueWins=0;q=new ResourceBudgetScheduler(4,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));var oneSlot=freshGpu with{QueueCapacity=1};Parallel.For(0,16,i=>{if(q.TryReserve(work with{Id=$"slot-{i}"},1,100_000_000,[oneSlot],["GPU"],now,TimeSpan.FromMinutes(1),out _))Interlocked.Increment(ref queueWins);});
        Check(queueWins==1&&q.ReservationCount==1,"atomic reservations respect saturated backend slots");
        q=new ResourceBudgetScheduler(2,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var beforeDispatch);
        Check(q.RequestCancellation(beforeDispatch!)&&q.ReservationCount==0&&!q.TryBeginDispatch(beforeDispatch!,1,freshGpu,now,TimeSpan.FromMinutes(1)),"cancellation before dispatch releases the reservation");
        using(var canceledDispatch=new CancellationTokenSource()){q.TryReserve(work with{Cancellation=canceledDispatch.Token},1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var tokenCanceled);canceledDispatch.Cancel();Check(!q.TryBeginDispatch(tokenCanceled!,1,freshGpu,now,TimeSpan.FromMinutes(1))&&q.ReservationCount==0,"canceled token prevents dispatch and retires its reservation");}
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var duringDispatch);Check(q.TryBeginDispatch(duringDispatch!,1,freshGpu,now,TimeSpan.FromMinutes(1)),"fresh matching telemetry permits dispatch");q.RequestCancellation(duringDispatch!);
        Check(q.ReservationCount==1&&q.ReservedBytes("GPU")==100_000_000,"cancellation during dispatch does not claim backend termination");
        Check(q.ConfirmBackendResourcesReleased(duringDispatch!,1)&&q.ReservationCount==0,"dispatch cancellation retires only after backend release confirmation");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var accepted);q.TryBeginDispatch(accepted!,1,freshGpu,now,TimeSpan.FromMinutes(1));
        Check(!q.MarkBackendAccepted(accepted!,2)&&q.MarkBackendAccepted(accepted!,1),"backend acceptance must match the reserved backend generation");q.RequestCancellation(accepted!);
        Check(q.ReservationCount==1&&q.ReservedBytes("GPU")==100_000_000,"cancellation after backend acceptance keeps the resource reserved");
        Check(q.ConfirmBackendResourcesReleased(accepted!,1)&&q.ReservedBytes("GPU")==0,"backend retirement is confirmed for its exact identity");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var staleOffer);var disappeared=freshGpu with{Available=false};
        Check(!q.TryBeginDispatch(staleOffer!,1,disappeared,now,TimeSpan.FromMinutes(1))&&q.ReservationCount==0,"device disappearance before dispatch retires the unaccepted reservation");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var changedMemory);
        Check(!q.TryBeginDispatch(changedMemory!,1,freshGpu with{FreeMemoryBytes=50_000_000},now,TimeSpan.FromMinutes(1))&&q.ReservationCount==0,"external memory pressure after admission blocks dispatch");
        q.TryReserve(work,1,long.MaxValue,[freshGpu with{FreeMemoryBytes=long.MaxValue,TotalMemoryBytes=null}],["GPU"],now,TimeSpan.FromMinutes(1),out var maxMemory);
        Check(maxMemory is not null&&q.ReservedBytes("GPU")==long.MaxValue&&!q.TryReserve(work,1,1,[freshGpu with{FreeMemoryBytes=long.MaxValue,TotalMemoryBytes=null}],["GPU"],now,TimeSpan.FromMinutes(1),out _),"memory accounting reaches its limit without integer overflow");
        Check(q.ConfirmBackendResourcesReleased(maxMemory!,1)&&q.ReservedBytes("GPU")==0,"maximum reservation releases without accounting overflow");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var oldBackend);q.TryBeginDispatch(oldBackend!,1,freshGpu,now,TimeSpan.FromMinutes(1));q.MarkBackendAccepted(oldBackend!,1);
        var restarted=freshGpu with{BackendGeneration=2};q.TryReserve(work with{Id="after-restart",Generation=2},2,100_000_000,[restarted],["GPU"],now,TimeSpan.FromMinutes(1),out var newBackend);
        Check(newBackend is not null&&q.ReservedBytes("GPU")==200_000_000&&q.ConfirmBackendResourcesReleased(oldBackend!,1)&&q.ReservedBytes("GPU")==100_000_000,"old backend acknowledgment cannot release restarted backend reservation");
        Check(q.ConfirmBackendResourcesReleased(newBackend!,2)&&q.ReservedBytes("GPU")==0,"restarted backend reservation retires independently");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var oldGeneration);q.TryBeginDispatch(oldGeneration!,1,freshGpu,now,TimeSpan.FromMinutes(1));
        Check(q.InvalidateGeneration(2)==1&&q.ReservationCount==1,"generation invalidation requests cancellation without releasing active backend resources");
        Check(q.ConfirmBackendResourcesReleased(oldGeneration!,1)&&q.ReservationCount==0,"invalidated generation retires after confirmed release");
        var stress=new ResourceBudgetScheduler(8,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));var stressOffer=freshGpu with{FreeMemoryBytes=2_048,TotalMemoryBytes=2_048,QueueCapacity=8,BackendGeneration=7};var stressAccepted=new System.Collections.Concurrent.ConcurrentBag<ResourceReservation>();var stressActions=new System.Collections.Concurrent.ConcurrentDictionary<Guid,int>();var admissionMicros=new System.Collections.Concurrent.ConcurrentBag<double>();var admissionClock=Stopwatch.StartNew();
        Parallel.For(0,96,i=>{var clock=Stopwatch.StartNew();var random=new Random(1729+i);long memory=random.Next(128,257);if(stress.TryReserve(work with{Id=$"stress-{i}"},1,memory,[stressOffer],["GPU"],now,TimeSpan.FromMinutes(1),out var handle)){stressAccepted.Add(handle!);stressActions[handle!.Id]=random.Next(4);}admissionMicros.Add(clock.Elapsed.TotalMilliseconds*1000d);});
        admissionClock.Stop();var accounted=stress.AccountingSnapshot();bool independentlyConsistent=AccountingMatches(accounted)&&accounted.Active.Length==8&&stressAccepted.Count==8&&stressAccepted.Select(x=>x.Id).Distinct().Count()==8&&accounted.Active.Select(x=>x.Sequence).Distinct().Count()==8;
        Check(independentlyConsistent,"randomized concurrent admissions respect independent byte and slot accounting invariants");
        using var sampling=new CancellationTokenSource();int snapshots=0;int inconsistentSnapshots=0;var observer=Task.Run(()=>{while(!sampling.IsCancellationRequested){if(!AccountingMatches(stress.AccountingSnapshot()))Interlocked.Increment(ref inconsistentSnapshots);Interlocked.Increment(ref snapshots);}});
        var retirementMicros=new System.Collections.Concurrent.ConcurrentBag<double>();int transitionFailures=0;Parallel.ForEach(stressAccepted.OrderBy(x=>new Random((int)x.Sequence+4109).Next()),handle=>{var clock=Stopwatch.StartNew();int action=stressActions[handle.Id];if(action==0){if(!stress.RequestCancellation(handle)||stress.TryBeginDispatch(handle,1,stressOffer,now,TimeSpan.FromMinutes(1)))Interlocked.Increment(ref transitionFailures);}else{if(!stress.TryBeginDispatch(handle,1,stressOffer,now,TimeSpan.FromMinutes(1))||!stress.MarkBackendAccepted(handle,7))Interlocked.Increment(ref transitionFailures);if(action==1)stress.RequestCancellation(handle);if(!stress.ConfirmBackendResourcesReleased(handle,7))Interlocked.Increment(ref transitionFailures);}retirementMicros.Add(clock.Elapsed.TotalMilliseconds*1000d);});sampling.Cancel();observer.Wait();
        var finalSnapshot=stress.AccountingSnapshot();Check(transitionFailures==0&&inconsistentSnapshots==0&&snapshots>0&&AccountingMatches(finalSnapshot)&&finalSnapshot.Active.Length==0&&finalSnapshot.ReservedBytes.Count==0&&finalSnapshot.ReservedSlots.Count==0,"randomized concurrent dispatch, cancellation and retirement preserve coherent accounting snapshots");
        static bool AccountingMatches(ResourceAccountingSnapshot snapshot){var bytes=new Dictionary<string,long>(StringComparer.Ordinal);var slots=new Dictionary<string,int>(StringComparer.Ordinal);try{foreach(var handle in snapshot.Active){bytes[handle.Device]=checked(bytes.GetValueOrDefault(handle.Device)+handle.MemoryBytes);slots[handle.Device]=checked(slots.GetValueOrDefault(handle.Device)+1);}}catch(OverflowException){return false;}return bytes.Count==snapshot.ReservedBytes.Count&&slots.Count==snapshot.ReservedSlots.Count&&bytes.All(x=>snapshot.ReservedBytes.TryGetValue(x.Key,out var value)&&value==x.Value)&&slots.All(x=>snapshot.ReservedSlots.TryGetValue(x.Key,out var value)&&value==x.Value);}
        static (double P50,double P95,double Max) Latency(System.Collections.Concurrent.ConcurrentBag<double> values){var sorted=values.Order().ToArray();double Q(double q)=>sorted[(int)Math.Ceiling(q*sorted.Length)-1];return(Q(.5),Q(.95),sorted[^1]);}
        var admission=Latency(admissionMicros);var retirement=Latency(retirementMicros);Console.WriteLine($"INFO synthetic scheduler stress: 96 concurrent admission attempts; admission {admissionClock.Elapsed.TotalMilliseconds:F2} ms; admission latency us p50/p95/max {admission.P50:F1}/{admission.P95:F1}/{admission.Max:F1}; cancellation+retirement us p50/p95/max {retirement.P50:F1}/{retirement.P95:F1}/{retirement.Max:F1}; independent snapshots {snapshots}; no hardware workload.");
        return passed;
    }
}
