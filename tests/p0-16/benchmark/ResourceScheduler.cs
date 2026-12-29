namespace DrewOrbit;

internal enum WorkPriority { Background=0, Interactive=1 }
internal sealed record ScheduledWork(string Id,string Model,WorkPriority Priority,long Generation,DateTimeOffset EnqueuedUtc,CancellationToken Cancellation,string? LatestKey=null);
internal sealed record DeviceOffer(string Device,bool Available,bool ModelValidated,int QueueDepth,int QueueCapacity,long FreeMemoryBytes,double? UtilizationPercent,bool ForegroundContended=false,bool ThermallyLimited=false,DateTimeOffset? ObservedUtc=null,long? TotalMemoryBytes=null);
internal sealed record ResourceReservation(Guid Id,string Device,long MemoryBytes,long Generation);
internal sealed class ActiveResourceReservation(ResourceReservation handle,CancellationToken cancellation){internal ResourceReservation Handle{get;}=handle;internal CancellationToken Cancellation{get;}=cancellation;internal bool DispatchStarted{get;set;}internal bool BackendAccepted{get;set;}internal bool CancellationRequested{get;set;}}
internal sealed record DeviceChoice(string? Device,bool ExplicitFallback,string Reason);

// Deterministic policy prototype. It owns only queued work metadata; it never
// starts or cancels backend work and therefore cannot claim actual device use.
internal sealed class ResourceBudgetScheduler(int capacity,TimeSpan maxQueueAge,TimeSpan agingStep)
{
    readonly List<ScheduledWork> pending=new();
    readonly object gate=new();
    readonly Dictionary<Guid,ActiveResourceReservation> reservations=new();
    readonly Dictionary<string,long> reservedBytes=new(StringComparer.Ordinal);
    readonly Dictionary<string,int> reservedSlots=new(StringComparer.Ordinal);
    internal int ReservationCount{get{lock(gate)return reservations.Count;}}
    internal long ReservedBytes(string device){lock(gate)return reservedBytes.GetValueOrDefault(device);}
    internal int Count{get{lock(gate)return pending.Count;}}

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
            long held=reservedBytes.GetValueOrDefault(offer.Device);int slots=reservedSlots.GetValueOrDefault(offer.Device);
            long queue=(long)offer.QueueDepth+slots;long free=held>offer.FreeMemoryBytes?-1:offer.FreeMemoryBytes-held;
            adjusted.Add(offer with{QueueDepth=queue>int.MaxValue?int.MaxValue:(int)queue,FreeMemoryBytes=free});
        }
        var choice=ChooseDevice(work,modelMemoryBytes,adjusted,preference,previousDevice,switchMargin);if(choice.Device is null||work.Cancellation.IsCancellationRequested)return false;
        var handle=new ResourceReservation(Guid.NewGuid(),choice.Device,modelMemoryBytes,work.Generation);
        reservations.Add(handle.Id,new ActiveResourceReservation(handle,work.Cancellation));reservedBytes[handle.Device]=reservedBytes.GetValueOrDefault(handle.Device)+modelMemoryBytes;reservedSlots[handle.Device]=reservedSlots.GetValueOrDefault(handle.Device)+1;reservation=handle;return true;
    }}

    internal bool TryBeginDispatch(Guid id){lock(gate){if(!reservations.TryGetValue(id,out var entry)||entry.DispatchStarted)return false;if(entry.CancellationRequested||entry.Cancellation.IsCancellationRequested){ReleaseLocked(id,entry);return false;}entry.DispatchStarted=true;return true;}}
    internal bool MarkBackendAccepted(Guid id){lock(gate){if(!reservations.TryGetValue(id,out var entry)||!entry.DispatchStarted||entry.BackendAccepted)return false;entry.BackendAccepted=true;return true;}}
    internal bool RequestCancellation(Guid id){lock(gate){if(!reservations.TryGetValue(id,out var entry))return false;entry.CancellationRequested=true;if(!entry.DispatchStarted){ReleaseLocked(id,entry);}return true;}}
    internal bool ConfirmBackendResourcesReleased(Guid id){lock(gate){if(!reservations.TryGetValue(id,out var entry))return false;ReleaseLocked(id,entry);return true;}}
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
var freshGpu=new DeviceOffer("GPU",true,true,0,4,1_000_000_000,5,false,false,now,2_000_000_000);
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{ObservedUtc=null}],["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"reservation requires timestamped telemetry");
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{ObservedUtc=now.AddMinutes(-2)}],["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"stale telemetry cannot reserve a device");
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{ObservedUtc=now.AddSeconds(1)}],["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"future-dated telemetry cannot reserve a device");
        Check(!q.TryReserve(work with{EnqueuedUtc=now.AddMinutes(-3)},1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"expired queued work cannot reserve a device");
        Check(!q.TryReserve(work with{Generation=2},1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"stale generation cannot reserve a device");
        Check(!q.TryReserve(work,1,100_000_000,[freshGpu with{FreeMemoryBytes=2_000_000_001}],["GPU"],now,TimeSpan.FromMinutes(1),out _)&&q.ReservationCount==0,"contradictory free versus total memory is rejected");
        int memoryWins=0;ResourceReservation? memoryReservation=null;Parallel.For(0,16,i=>{if(q.TryReserve(work with{Id=$"mem-{i}"},1,700_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var r)){Interlocked.Increment(ref memoryWins);Interlocked.CompareExchange(ref memoryReservation,r,null);}});
        Check(memoryWins==1&&q.ReservedBytes("GPU")==700_000_000,"atomic concurrent reservations prevent memory oversubscription");
        Check(q.ConfirmBackendResourcesReleased(memoryReservation!.Id)&&q.ReservedBytes("GPU")==0,"confirmed retirement releases reserved memory exactly once");
        int queueWins=0;q=new ResourceBudgetScheduler(4,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));var oneSlot=freshGpu with{QueueCapacity=1};Parallel.For(0,16,i=>{if(q.TryReserve(work with{Id=$"slot-{i}"},1,100_000_000,[oneSlot],["GPU"],now,TimeSpan.FromMinutes(1),out _))Interlocked.Increment(ref queueWins);});
        Check(queueWins==1&&q.ReservationCount==1,"atomic reservations respect saturated backend slots");
        q=new ResourceBudgetScheduler(2,TimeSpan.FromMinutes(2),TimeSpan.FromSeconds(30));q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var beforeDispatch);
        Check(q.RequestCancellation(beforeDispatch!.Id)&&q.ReservationCount==0&&!q.TryBeginDispatch(beforeDispatch.Id),"cancellation before dispatch releases the reservation");
        using(var canceledDispatch=new CancellationTokenSource()){q.TryReserve(work with{Cancellation=canceledDispatch.Token},1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var tokenCanceled);canceledDispatch.Cancel();Check(!q.TryBeginDispatch(tokenCanceled!.Id)&&q.ReservationCount==0,"canceled token prevents dispatch and retires its reservation");}
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var duringDispatch);q.TryBeginDispatch(duringDispatch!.Id);q.RequestCancellation(duringDispatch.Id);
        Check(q.ReservationCount==1&&q.ReservedBytes("GPU")==100_000_000,"cancellation during dispatch does not claim backend termination");
        Check(q.ConfirmBackendResourcesReleased(duringDispatch.Id)&&q.ReservationCount==0,"dispatch cancellation retires only after backend release confirmation");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var accepted);q.TryBeginDispatch(accepted!.Id);q.MarkBackendAccepted(accepted.Id);q.RequestCancellation(accepted.Id);
        Check(q.ReservationCount==1&&q.ReservedBytes("GPU")==100_000_000,"cancellation after backend acceptance keeps the resource reserved");
        Check(q.ConfirmBackendResourcesReleased(accepted.Id)&&q.ReservedBytes("GPU")==0&&!q.ConfirmBackendResourcesReleased(accepted.Id),"backend retirement is idempotent");
        q.TryReserve(work,1,100_000_000,[freshGpu],["GPU"],now,TimeSpan.FromMinutes(1),out var oldGeneration);q.TryBeginDispatch(oldGeneration!.Id);
        Check(q.InvalidateGeneration(2)==1&&q.ReservationCount==1,"generation invalidation requests cancellation without releasing active backend resources");
        Check(q.ConfirmBackendResourcesReleased(oldGeneration.Id)&&q.ReservationCount==0,"invalidated generation retires after confirmed release");
        return passed;
    }
}
