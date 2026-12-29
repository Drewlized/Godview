// Reproducible callback cadence comparison, not a Windows driver or ASR measurement.
// bash run.sh [speed=1] [repeats=1] [capacity=8]. JSONL, milliseconds, nearest rank.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

var pcm=File.ReadAllBytes(args[0]);
double speed=args.Length>1?double.Parse(args[1],CultureInfo.InvariantCulture):1;
int repeats=args.Length>2?int.Parse(args[2]):1, capacity=args.Length>3?int.Parse(args[3]):8;
if(!double.IsFinite(speed)||speed<1||speed>100||repeats is <1 or >100||capacity<2)throw new ArgumentException();
foreach(int rate in new[]{16000,48000})
{
    int align=rate==16000?2:8;
    byte[] source=new byte[rate*align*8/5]; // pad the same 1480 ms to 1600 ms
    var samples=MemoryMarshal.Cast<byte,float>(pcm);
    for(int i=0;i<samples.Length;i++)
    {
        if(rate==16000)MemoryMarshal.Cast<byte,short>(source.AsSpan())[i]=(short)Math.Clamp(samples[i]*32768,-32768,32767);
        else MemoryMarshal.Cast<byte,float>(source.AsSpan()).Slice(i*6,6).Fill(samples[i]); // fixture expansion only
    }
    foreach(string schedule in new[]{"steady","faults","cancel"})
    foreach(double period in new[]{32,1,2.5,5,10,20}) Run(source,rate,align,period,schedule);
}

static object Summary(IEnumerable<double> values)
{
    var a=values.Order().ToArray();
    double? P(double p)=>a.Length==0?null:Math.Round(a[(int)Math.Ceiling(a.Length*p)-1],5);
    return new {n=a.Length,p50=P(.5),p95=P(.95),p99=P(.99),max=P(1)};
}
void Run(byte[] source,int rate,int align,double period,string schedule)
{
    bool faults=schedule=="faults", cancel=schedule=="cancel";
    int frames=(int)(rate*period/1000), size=frames*align;
    int cycle=source.Length/size, count=cycle*repeats;
    var rings=new[]{new OwnedPacketRing(capacity,frames,align,0),new OwnedPacketRing(capacity,frames,align,1)};
    var arrival=new double[count];var admitted=new double[count];var read=new double[count];
    var depth=new int[count];var due=new double[count];var data=new byte[size];
    using var signal=new AutoResetEvent(false);
    using var ready=new ManualResetEventSlim();
    using var process=Process.GetCurrentProcess();
    long cpu=process.TotalProcessorTime.Ticks;
    int generation=0,finished=0,published=0,consumed=0,dropped=0,attempted=0,stale=0;
    double cancelAt=0,stall=0;
    Exception? failure=null;
    var clock=new Stopwatch();
    double Now()=>clock.Elapsed.TotalMilliseconds;
    var consumer=new Thread(()=>{
        try
        {
            int previous=-1;
            ready.Set();
            while(true)
            {
                bool done=Volatile.Read(ref finished)!=0;
                int g=Volatile.Read(ref generation);
                if(!rings[g].TryRead(data,out var stamp))
                {
                    if(done)break;
                    signal.WaitOne(100);
                    continue;
                }
                int i=(int)stamp.Sequence;
                if(i<=previous || stamp.Generation!=g || !data.AsSpan().SequenceEqual(source.AsSpan(i%cycle*size,size)))
                    throw new InvalidDataException("Duplicate, reordered or corrupted PCM");
                previous=i;
                read[i]=Now();
                Interlocked.Increment(ref consumed);
                if(stamp.LossEpoch!=rings[g].LossEpoch || g!=Volatile.Read(ref generation))stale++;
                if(faults && stall==0 && i>=cycle/4)
                {
                    var start=Now();
                    Thread.Sleep(TimeSpan.FromMilliseconds(220/speed));
                    stall=Now()-start;
                }
            }
        }
        catch(Exception ex){failure=ex;}
    }){IsBackground=true};
    consumer.Start();
    if(!ready.Wait(3000))throw new TimeoutException();
    long alloc=GC.GetAllocatedBytesForCurrentThread();
    clock.Start();
    for(int i=0;i<count;i++)
    {
        double nominal=(i+1)*period;
        // +100 ppm, seeded periodic jitter and batches of four callbacks.
        double delay=faults?((i%16<4?(3-i%16)*period:0)+(i%7)*.19):0;
        due[i]=nominal*(faults?1.0001:1)/speed;
        double target=due[i]+delay/speed;
        while(target-Now()>1.5)Thread.Sleep(1);
        while(Now()<target)Thread.SpinWait(32);
        arrival[i]=Now();
        if(faults && i==count*3/4)Volatile.Write(ref generation,1);
        var ring=rings[generation];
        attempted++;
        bool ok=ring.Stage(source.AsSpan(i%cycle*size,size),new(generation,i,(long)i*frames,
            (long)(due[i]*10000),frames,faults && i==cycle/2?1u:0u,0));
        if(cancel && i==count/2)
        {
            cancelAt=Now();
            if(ok && ring.Commit(new CancellationToken(true)))throw new Exception("published cancelled packet");
            dropped++;
            break;
        }
        // Timestamp just before release publication. Read is measured after payload validation.
        admitted[i]=Now();
        if(ok && ring.Commit(default))
        {
            published++;
            depth[i]=published-Volatile.Read(ref consumed);
            signal.Set();
        }
        else dropped++;
    }
    long producerBytes=GC.GetAllocatedBytesForCurrentThread()-alloc;
    Volatile.Write(ref finished,1);
    signal.Set();
    if(!consumer.Join(5000))throw new TimeoutException();
    if(failure!=null)throw failure;
    double elapsed=Now(),cpuMs=(process.TotalProcessorTime.Ticks-cpu)/10000d;
    int retired=published-consumed;
    if(attempted!=published+dropped || retired<0 || (!faults && retired!=0))throw new Exception("accounting");
    var all=Enumerable.Range(0,attempted);
    var reads=all.Where(i=>read[i]>0).ToArray();
    if(reads.Length!=consumed)throw new Exception("sample count");
    Console.WriteLine(JsonSerializer.Serialize(new {
        rate,align,period,schedule,speed,repeats,capacity,attempted,published,consumed,dropped,retired,stale,
        lostMs=(dropped+retired)*period,epochs=rings.Sum(r=>r.LossEpoch),stall,elapsed,cpuMs,producerBytes,
        workingSet=process.WorkingSet64,slotBytes=2*size*capacity,
        cancellationToDrainMs=cancel?elapsed-cancelAt:(double?)null,
        deadlineMisses=all.Count(i=>arrival[i]-due[i]>period/speed),
        arrivalError=Summary(all.Select(i=>arrival[i]-due[i])),
        admission=Summary(all.Where(i=>admitted[i]>0).Select(i=>admitted[i]-arrival[i])),
        inFlight=Summary(depth.Take(attempted).Select(x=>(double)x)),
        residence=Summary(reads.Select(i=>read[i]-admitted[i])),
        firstFrameAge=Summary(reads.Select(i=>read[i]-due[i]+period/speed))
    }));
}
