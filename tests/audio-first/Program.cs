using System.Diagnostics;
using DrewOrbit;

// Windows only. How late does microphone sound reach Godview when other programs fill the processor?
// A clock thread stands in for the sound driver and signals a packet every 32 ms. The waiting thread works
// 6 ms on each packet, about what the live reader needs. The busy program counts what it gets done.
const int PacketMs=32,WorkMs=6,Seconds=6;
if(args is ["load",var count,var level]){
    using var self=Process.GetCurrentProcess();self.PriorityClass=Enum.Parse<ProcessPriorityClass>(level);
    long done=0;var watch=Stopwatch.StartNew();
    for(int i=0;i<int.Parse(count);i++)new Thread(()=>{double x=1;while(true){for(int k=0;k<20000;k++)x=Math.Sqrt(x+k);Interlocked.Increment(ref done);}}){IsBackground=true}.Start();
    // It never outlives the measurement, whatever happens to the other side.
    new Thread(()=>{Thread.Sleep(70_000);Environment.Exit(0);}){IsBackground=true,Priority=ThreadPriority.Highest}.Start();
    while(Console.ReadLine() is {})Console.WriteLine(Interlocked.Read(ref done)+" "+watch.ElapsedTicks);
    return 0;
}
// GitHub starts its steps below normal priority. Godview runs at normal.
using(var me=Process.GetCurrentProcess()){Console.WriteLine("started at "+me.PriorityClass);me.PriorityClass=ProcessPriorityClass.Normal;}
// Sound that waits longer than the 32 buffers of 32 ms hold is lost.
static double Ms(long ticks)=>ticks*1000d/Stopwatch.Frequency;
static void Work(double ms){long end=Stopwatch.GetTimestamp()+(long)(ms*Stopwatch.Frequency/1000);double x=1;while(Stopwatch.GetTimestamp()<end)x=Math.Sqrt(x+1);}
(double[] Late,double Rate,bool Granted) Run(string mode,Process? load){
    using var ready=new AutoResetEvent(false);var given=new System.Collections.Concurrent.ConcurrentQueue<long>();var late=new List<double>();bool end=false,granted=false;
    void Hear(){
        using var first=mode=="sound scheduler"?AudioFirst.Here():null;granted=first?.Granted==true;
        while(!Volatile.Read(ref end)){
            if(!ready.WaitOne(200))continue;
            // At the end it stops at once: a thread that never gets its turn would need minutes for the rest.
            while(!Volatile.Read(ref end) && given.TryDequeue(out long at)){late.Add(Ms(Stopwatch.GetTimestamp()-at));Work(WorkMs);}
        }
    }
    var hear=new Thread(Hear){IsBackground=true,Priority=mode=="above normal"?ThreadPriority.AboveNormal:ThreadPriority.Normal};
    (long Done,long At) Ask(){if(load==null)return(0,1);load.StandardInput.WriteLine();var p=load.StandardOutput.ReadLine()!.Split(' ');return(long.Parse(p[0]),long.Parse(p[1]));}
    hear.Start();var a=Ask();
    var clock=new Thread(()=>{
        using var _=AudioFirst.Here("Pro Audio");var w=Stopwatch.StartNew();
        for(int i=1;i<=Seconds*1000/PacketMs;i++){while(w.Elapsed.TotalMilliseconds<i*PacketMs)Thread.Sleep(1);given.Enqueue(Stopwatch.GetTimestamp());ready.Set();}
    }){IsBackground=true,Priority=ThreadPriority.Highest};
    clock.Start();clock.Join();var b=Ask();Thread.Sleep(300);Volatile.Write(ref end,true);hear.Join(5000);
    lock(late)while(given.TryDequeue(out long at))late.Add(Ms(Stopwatch.GetTimestamp()-at));
    late.Sort();return([..late],(b.Done-a.Done)*(double)Stopwatch.Frequency/Math.Max(1,b.At-a.At),granted);
}
bool ok=true;
new Thread(()=>{using var _=AudioFirst.Here("Pro Audio");Thread.Sleep(210_000);Console.WriteLine("Stopped: the measurement took too long.");Environment.Exit(2);}){IsBackground=true}.Start();
using var referee=AudioFirst.Here("Pro Audio"); // This thread only starts and counts. It must not wait behind the busy program.
Console.WriteLine($"{Environment.ProcessorCount} processors, {Seconds} s each, packets every {PacketMs} ms");
Run("normal",null);
foreach(var (name,priority,threads) in new[]{("quiet PC","",0),("busy, normal priority","Normal",3),("busy, above normal priority","AboveNormal",1)}){
    using var load=threads==0?null:Process.Start(new ProcessStartInfo(Environment.ProcessPath!,["load",(threads*Environment.ProcessorCount).ToString(),priority]){RedirectStandardInput=true,RedirectStandardOutput=true});
    if(load!=null)Thread.Sleep(1500);
    try{
        double normal=0;
        // Twice, in the opposite order, so a computer that changes speed is noticed.
        foreach(string mode in new[]{"normal","above normal","sound scheduler","sound scheduler","above normal","normal"}){
            var (l,rate,granted)=Run(mode,load);if(normal==0)normal=rate;
            if(mode=="sound scheduler" && !granted){ok=false;Console.WriteLine("The sound scheduler was refused.");}
            Console.WriteLine($"{name,-28} {mode,-16} packets {l.Length}, late: middle {l[l.Length/2]:0.0} ms, 99% {l[l.Length*99/100]:0.0} ms, worst {l[^1]:0.0} ms, over 160 ms {l.Count(x=>x>160)}, lost {l.Count(x=>x>1024)}"+(load==null?"":$", busy program {rate/normal:P1}"));
        }
    }finally{if(load is {HasExited:false})load.Kill();}
}
return ok?0:1;
