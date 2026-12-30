using System.Drawing;
using DrewOrbit;

// A window with named controls, on the real screen index.
sealed class Desk:IFastWorld{
    internal readonly Clock Clock=new();
    readonly SceneIndex index=new(s=>[FastScope.Words(s)]);
    readonly List<(string Name,string Kind,Rectangle Box)> controls=[];
    readonly List<Action<FastChange>> ears=[];
    internal readonly Dictionary<string,Action> On=new(StringComparer.OrdinalIgnoreCase);
    internal readonly List<string> Pressed=[];
    internal readonly List<long> PressedAt=[];
    internal readonly List<Rectangle> Boxes=[];
    internal bool Person,Front=true,AutoRead=true;
    internal bool? Allowed=true;
    internal int Looks,Listens,Refuse,Attempts;
    internal int Listening=>ears.Count;
    internal Func<Task> OnHold=()=>Task.CompletedTask;
    public Rectangle Area=>new(0,0,1000,800);
    internal Desk(){index.Changed([Area],0);Read();}
    internal FastScreen Screen=>new("","",controls.Select(c=>new FastControl(c.Name,c.Kind)).ToArray());
    internal void Read(){long v=index.Version;index.PublishControls(Area,v,controls);index.PublishText(Area,v,[]);}
    void Tell(Rectangle box,FastSignal kind=FastSignal.Screen){
        index.Changed([box],Clock.Now);if(AutoRead)Read();
        foreach(var ear in ears.ToArray())ear(new(kind,box));
    }
    internal void Show(string name,Rectangle box){controls.Add((name,"Button",box));Tell(box);}
    internal void Hide(string name){var c=controls.First(c=>c.Name==name);controls.Remove(c);Tell(c.Box);}
    internal void Move(string name,Rectangle box){Hide(name);Show(name,box);}
    internal void Change()=>Tell(new(600,600,10,10));
    internal void Open()=>Tell(new(600,600,10,10),FastSignal.Opened);
    public IDisposable Listen(Action<FastChange> changed){Listens++;ears.Add(changed);return new End(()=>ears.Remove(changed));}
    public bool SameWindow(){if(Person)throw new InputTakeoverException("The person is using the computer.");return Front;}
    public Task Hold(CancellationToken token)=>OnHold().WaitAsync(token);
    public Task<SceneFind> Find(string label,CancellationToken token){Looks++;return Task.FromResult(index.Find(FastScope.Words(label),Area,_=>true));}
    public Task<bool?> Automatic(string label,Rectangle box,CancellationToken token)=>Task.FromResult(Allowed);
    public Task<bool> Press(string label,Rectangle box,CancellationToken token){
        token.ThrowIfCancellationRequested();Attempts++;
        if(Refuse-->0)return Task.FromResult(false);
        // What is really there, whatever the loop believes.
        Pressed.Add(controls.First(c=>c.Box.Contains(SceneIndex.Middle(box))).Name);PressedAt.Add(Clock.Now);Boxes.Add(box);
        if(On.TryGetValue(label,out var then))then();
        return Task.FromResult(true);
    }
    sealed class End(Action end):IDisposable{public void Dispose()=>end();}
}
sealed class Model(Func<FastQuestion,FastAnswer> answer,Clock? clock=null,int ms=0):IFastModel{
    internal int Asked;
    public async Task<FastAnswer> Look(FastQuestion question,CancellationToken token){
        Asked++;var said=answer(question);
        if(clock!=null)await Task.Delay(TimeSpan.FromMilliseconds(ms),clock,token);
        return said;
    }
}
sealed class Planner(Clock clock,int ms,params FastPlan[] plans):IFastPlanner{
    internal readonly List<FastNote[]> Seen=[];
    internal bool Deaf;
    public async Task<FastPlan?> Next(string request,FastNote[] notes,CancellationToken token){
        Seen.Add(notes);
        await Task.Delay(TimeSpan.FromMilliseconds(ms),clock,Deaf?default:token);
        return Seen.Count<=plans.Length?plans[Seen.Count-1]:null;
    }
}
// One thread, and time that passes only when nothing else is left to do.
sealed class Clock:TimeProvider{
    sealed class Pump:SynchronizationContext{
        internal readonly System.Collections.Concurrent.ConcurrentQueue<Action> Work=new();
        public override void Post(SendOrPostCallback d,object? state)=>Work.Enqueue(()=>d(state));
    }
    sealed class Alarm(Clock clock,TimerCallback call,object? state):ITimer{
        internal long Due,Order;
        internal void Ring()=>call(state);
        public bool Change(TimeSpan due,TimeSpan period){
            clock.alarms.Remove(this);
            if(due!=Timeout.InfiniteTimeSpan){Due=clock.Now+(long)Math.Ceiling(due.TotalMilliseconds);Order=clock.order++;clock.alarms.Add(this);}
            return true;
        }
        public void Dispose()=>clock.alarms.Remove(this);
        public ValueTask DisposeAsync(){Dispose();return default;}
    }
    readonly List<Alarm> alarms=[];
    readonly List<(long At,long Order,Action Do)> planned=[];
    long order;
    internal long Now;
    internal int Made;
    internal int Timers=>alarms.Count;
    public override long TimestampFrequency=>1000;
    public override long GetTimestamp()=>Now;
    public override ITimer CreateTimer(TimerCallback call,object? state,TimeSpan due,TimeSpan period){Made++;var a=new Alarm(this,call,state);a.Change(due,period);return a;}
    internal void At(long at,Action act)=>planned.Add((at,order++,act));
    bool Step(long limit){
        var alarm=alarms.OrderBy(a=>a.Due).ThenBy(a=>a.Order).FirstOrDefault();
        var plan=planned.OrderBy(p=>p.At).ThenBy(p=>p.Order).FirstOrDefault();
        bool first=plan.Do!=null && (alarm==null || plan.At<=alarm.Due);
        if(plan.Do==null && alarm==null)return false;
        long next=first?plan.At:alarm!.Due;
        if(next>limit)return false;
        Now=Math.Max(Now,next);
        if(first){planned.Remove(plan);plan.Do!();}else{alarms.Remove(alarm!);alarm!.Ring();}
        return true;
    }
    internal T Run<T>(Func<Task<T>> work){
        var old=SynchronizationContext.Current;var pump=new Pump();SynchronizationContext.SetSynchronizationContext(pump);
        try{
            var task=work();
            while(!task.IsCompleted){
                if(pump.Work.TryDequeue(out var next)){next();continue;}
                // Some continuations pass through the thread pool before they come back here.
                if(Busy()){Thread.Yield();continue;}
                if(pump.Work.IsEmpty && !task.IsCompleted && !Step(long.MaxValue))throw new Exception("The loop waits for something that never comes.");
            }
            return task.GetAwaiter().GetResult();
        }finally{SynchronizationContext.SetSynchronizationContext(old);}
    }
    static bool Busy(){
        ThreadPool.GetMaxThreads(out int most,out _);ThreadPool.GetAvailableThreads(out int free,out _);
        return ThreadPool.PendingWorkItemCount>0 || free<most;
    }
    internal void Pass(long ms){long end=Now+ms;while(Step(end)){}Now=end;}
}
