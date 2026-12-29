namespace DrewOrbit;

internal enum WorkPriority { Background=0, Interactive=1 }
internal sealed record ScheduledWork(string Id,string Model,WorkPriority Priority,long Generation,DateTimeOffset EnqueuedUtc,CancellationToken Cancellation,string? LatestKey=null);
internal sealed record DeviceOffer(string Device,bool Available,bool ModelValidated,int QueueDepth,int QueueCapacity,long FreeMemoryBytes,double? UtilizationPercent,bool ForegroundContended=false,bool ThermallyLimited=false);
internal sealed record DeviceChoice(string? Device,bool ExplicitFallback,string Reason);

// Deterministic policy prototype. It owns only queued work metadata; it never
// starts or cancels backend work and therefore cannot claim actual device use.
internal sealed class ResourceBudgetScheduler(int capacity,TimeSpan maxQueueAge,TimeSpan agingStep)
{
    readonly List<ScheduledWork> pending=new();
    readonly object gate=new();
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
        pending.RemoveAll(x=>x.Cancellation.IsCancellationRequested||x.Generation!=currentGeneration||now-x.EnqueuedUtc>maxQueueAge);
        if(pending.Count==0)return null;
        int best=0;long bestScore=Score(pending[0],now);
        for(int i=1;i<pending.Count;i++){long score=Score(pending[i],now);if(score>bestScore||(score==bestScore&&pending[i].EnqueuedUtc<pending[best].EnqueuedUtc)){best=i;bestScore=score;}}
        ScheduledWork chosen=pending[best];pending.RemoveAt(best);return chosen;
    }}

    long Score(ScheduledWork work,DateTimeOffset now){long ageSteps=(long)Math.Max(0,(now-work.EnqueuedUtc).TotalSeconds/agingStep.TotalSeconds);return (long)work.Priority*100+Math.Min(1000,ageSteps);}

    internal static DeviceChoice ChooseDevice(ScheduledWork work,long modelMemoryBytes,IReadOnlyList<DeviceOffer> offers,IReadOnlyList<string> preference){
        if(modelMemoryBytes<0)return new(null,false,"invalid memory estimate");
        var eligible=offers.Where(x=>x.Available&&x.ModelValidated&&x.QueueCapacity>0&&x.QueueDepth>=0&&x.QueueDepth<x.QueueCapacity&&x.FreeMemoryBytes>=modelMemoryBytes&&(x.UtilizationPercent is null||(double.IsFinite(x.UtilizationPercent.Value)&&x.UtilizationPercent.Value>=0&&x.UtilizationPercent.Value<=100))&&!x.ThermallyLimited).ToArray();
        if(eligible.Length==0)return new(null,false,"no available backend has validated model support, queue capacity and memory headroom");
        double Cost(DeviceOffer x){double queued=(double)x.QueueDepth/x.QueueCapacity;double utilization=(x.UtilizationPercent??50)/100d;double memoryPressure=modelMemoryBytes/(double)Math.Max(1,x.FreeMemoryBytes);double contention=x.ForegroundContended?(work.Priority==WorkPriority.Interactive?.10:.30):0;int rank=-1;for(int i=0;i<preference.Count;i++)if(preference[i]==x.Device){rank=i;break;}double preferencePenalty=rank<0?1.0:rank*.001;return queued*.45+utilization*.35+memoryPressure*.10+contention+preferencePenalty;}
        DeviceOffer selected=eligible.OrderBy(Cost).First();bool fallback=preference.Count>0&&selected.Device!=preference[0];
        return new(selected.Device,fallback,preference.Count==0?$"selected validated {selected.Device}; no device preference was supplied":fallback?$"explicit fallback to validated {selected.Device}; preferred device was not selected":"selected validated preferred device");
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
        var work=new ScheduledWork("ocr","ocr-int8",WorkPriority.Interactive,1,now,default);
        var npu=new DeviceOffer("NPU",true,true,0,1,8_000_000_000,5);var cpu=new DeviceOffer("CPU",true,true,0,4,16_000_000_000,10);
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[npu,cpu],["NPU","CPU"]).Device=="NPU","choose validated NPU when it has capacity and headroom");
        var unvalidatedNpu=npu with{ModelValidated=false};var fallback=ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[unvalidatedNpu,cpu],["NPU","CPU"]);
        Check(fallback.Device=="CPU"&&fallback.ExplicitFallback&&fallback.Reason.Contains("fallback"),"unvalidated NPU cannot be reported as acceleration and CPU fallback is explicit");
        Check(ResourceBudgetScheduler.ChooseDevice(work,3_000_000_000,[npu with{FreeMemoryBytes=2_000_000_000},cpu],["NPU","CPU"]).Device=="CPU","memory pressure excludes NPU");
        Check(ResourceBudgetScheduler.ChooseDevice(work,20_000_000_000,[npu with{ModelValidated=false},cpu with{ModelValidated=false}],["NPU","CPU"]).Device is null,"no validated backend fails closed");
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[npu with{UtilizationPercent=double.NaN},cpu with{UtilizationPercent=double.NaN}],["NPU","CPU"]).Device is null,"nonfinite utilization telemetry fails closed");
        Check(ResourceBudgetScheduler.ChooseDevice(work,1_000_000_000,[npu with{ThermallyLimited=true},cpu],["NPU","CPU"]).Device=="CPU","thermal-limited device is not selected");
        return passed;
    }
}
