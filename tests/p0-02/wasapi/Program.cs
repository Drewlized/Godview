using NAudio.CoreAudioApi;
using NAudio.Wave;
using System.Diagnostics;

if(args.Length==1 && args[0]=="--self-test"){
    var ring=new FrameRing(3,2);
    void Check(bool ok){if(!ok)throw new InvalidOperationException("Frame ring regression");}
    Check(ring.Write(new byte[]{1,2,3,4})==2);
    var first=new byte[2];
    Check(ring.Read(first)==1 && first.SequenceEqual(new byte[]{1,2}));
    Check(ring.Write(new byte[]{5,6,7,8,9,10})==2 && ring.DroppedFrames==1);
    var rest=new byte[6];
    Check(ring.Read(rest)==3 && rest.SequenceEqual(new byte[]{3,4,5,6,7,8}));
    Check(ring.Read(rest)==0);
    try{ring.Write(new byte[1]);throw new InvalidOperationException("Partial frame accepted");}
    catch(ArgumentException){}
    // Exercise wraparound under concurrent producer/consumer scheduling.
    var concurrent=new FrameRing(127,4);
    const int total=100000;
    using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(15));
    var producer=Task.Run(()=>{
        var frame=new byte[4];
        for(int i=0;i<total;i++){
            BitConverter.TryWriteBytes(frame,i);
            while(concurrent.Write(frame)==0){
                deadline.Token.ThrowIfCancellationRequested();
                Thread.Yield();
            }
        }
    },deadline.Token);
    var consumer=Task.Run(()=>{
        var frame=new byte[4];
        for(int i=0;i<total;i++){
            while(concurrent.Read(frame)==0){
                deadline.Token.ThrowIfCancellationRequested();
                Thread.Yield();
            }
            Check(BitConverter.ToInt32(frame)==i);
        }
    },deadline.Token);
    await Task.WhenAll(producer,consumer).WaitAsync(deadline.Token);
    Check(concurrent.Read(new byte[4])==0);
    Console.WriteLine("Concurrent frame ordering passed; retry attempts counted as overflow="+concurrent.DroppedFrames);
    var continuity=new Continuity();
    continuity.Begin(1,0);
    Check(continuity.Accept(1,0,2));
    // Real-time producer cannot retry: third frame is genuinely lost.
    var live=new FrameRing(2,2);
    Check(live.Write(new byte[6])==2 && live.DroppedFrames==1);
    Check(!continuity.Accept(1,3,1) && !continuity.Valid);
    Check(!continuity.Accept(1,4,1));
    continuity.Begin(2,0);
    Check(!continuity.Accept(1,5,1) && continuity.Valid);
    Check(continuity.Accept(2,0,1));
    Check(!continuity.Accept(2,1,1,true));
    continuity.Begin(2,2);
    continuity.Invalidate();
    Check(!continuity.Accept(2,2,1));
    continuity.Begin(3,0);
    Check(continuity.Accept(3,0,2));
    Check(!continuity.Accept(3,0,2) && !continuity.Valid);
    continuity.Begin(4,0);
    Check(continuity.Accept(4,0,2));
    Check(!continuity.Accept(4,1,1) && !continuity.Valid);
    continuity.Begin(5,0);
    Check(!continuity.Accept(5,0,0) && !continuity.Valid);
    continuity.Begin(6,long.MaxValue);
    Check(!continuity.Accept(6,long.MaxValue,1) && !continuity.Valid);
    Console.WriteLine("Discontinuity and stale generation checks passed");
    var gate=new UtteranceGate();
    gate.Begin(1,0);
    var old=gate.Issue(10);
    var latest=gate.Issue(20);
    Check(!gate.AcceptFinal(old));
    Check(gate.AcceptFinal(latest));
    Check(!gate.AcceptFinal(latest));
    gate.Begin(1,20);
    var cancelledTicket=gate.Issue(30);
    gate.Invalidate();
    Check(!gate.AcceptFinal(cancelledTicket));
    gate.Begin(2,0);
    var restarted=gate.Issue(10);
    Check(!gate.AcceptFinal(cancelledTicket));
    gate.Begin(2,10);
    var current=gate.Issue(20);
    Check(!gate.AcceptFinal(restarted));
    Check(!gate.AcceptFinal(current with {Session=Guid.NewGuid()}));
    Check(gate.AcceptFinal(current));
    var mono=new float[2];
    Check(PcmConvert.Mono(new byte[]{0,128,0,64},mono,SampleKind.Pcm16,1)==2 && mono[0]==-1 && mono[1]==.5f);
    Check(PcmConvert.Mono(new byte[]{0,0,128,0,0,64},mono,SampleKind.Pcm24,1)==2 && mono[0]==-1 && mono[1]==.5f);
    Check(PcmConvert.Mono(new byte[]{0,0,0,128,0,0,0,64},mono,SampleKind.Pcm32,1)==2 && mono[0]==-1 && mono[1]==.5f);
    Check(PcmConvert.Mono(new byte[]{0,128,0,64},mono,SampleKind.Pcm16,2)==1 && mono[0]==-.25f);
    Check(PcmConvert.Mono(new byte[12],mono,SampleKind.Pcm24,4)==1 && mono[0]==0);
    var floats=new byte[8];
    System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(floats,2f);
    System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(floats.AsSpan(4),-2f);
    Check(PcmConvert.Mono(floats,mono,SampleKind.Float32,1)==2 && mono[0]==1 && mono[1]==-1);
    try{PcmConvert.Mono(new byte[3],mono,SampleKind.Pcm16,1);throw new InvalidOperationException("Partial frame accepted");}catch(ArgumentException){}
    System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(floats,float.NaN);
    try{PcmConvert.Mono(floats,mono,SampleKind.Float32,1);throw new InvalidOperationException("NaN accepted");}catch(ArgumentException){}
    Console.WriteLine("PCM conversion checks passed");
    foreach(int rate in new[]{44100,48000,88200,96000}){
        var input=new float[rate];
        for(int i=0;i<input.Length;i++)input[i]=(float)Math.Sin(i*.031);
        var whole=new float[16000];var chunked=new float[16000];
        var resampler=new StreamingResampler(rate);
        Check(resampler.Process(input,whole)==16000);
        resampler.Reset();
        int count=0;
        for(int i=0;i<input.Length;i+=137)
            count+=resampler.Process(input.AsSpan(i,Math.Min(137,input.Length-i)),chunked.AsSpan(count));
        Check(count==16000 && whole.AsSpan().SequenceEqual(chunked));
        resampler.Reset();
        Array.Fill(input,2f);
        Check(resampler.Process(input,whole)==16000 && whole.All(v=>v==1f));
        resampler.Reset();
        Array.Clear(input);
        Check(resampler.Process(input,whole)==16000 && whole.All(v=>v==0f));
        using var cancelledResample=new CancellationTokenSource();
        cancelledResample.Cancel();
        try{resampler.Process(input,whole,cancelledResample.Token);throw new InvalidOperationException("Cancellation ignored");}catch(OperationCanceledException){}
        input[0]=float.NaN;
        try{resampler.Process(input,whole);throw new InvalidOperationException("NaN accepted");}catch(ArgumentException){}
        Console.WriteLine($"Resampler {rate}Hz chunk equivalence passed");
    }
    foreach(int hz in new[]{44100,48000,88200,96000}){
        var fir=new BandlimitedResampler(hz);
        var signal=new float[hz];var scratch=new float[hz];var result=new float[hz];
        double Tone(int frequency){
            fir.Reset();
            for(int i=0;i<hz;i++)signal[i]=(float)Math.Sin(2*Math.PI*frequency*i/hz);
            int n=fir.Process(signal,scratch,result);
            Check(n==16000);
            return Math.Sqrt(result.Skip(1000).Take(n-1000).Average(v=>(double)v*v));
        }
        double pass=Tone(1000),stop=Tone(12000);
        Check(pass>.60 && stop<.08);
        Console.WriteLine($"FIR {hz}: 1kHz RMS={pass:F6}, 12kHz RMS={stop:F6}, delay frames={fir.DelayInputFrames}");
        fir.Reset();
        int firCount=fir.Process(signal,scratch,result);
        var expected=result.Take(firCount).ToArray();
        fir.Reset();int offset=0;
        for(int i=0;i<hz;i+=137){
            int n=Math.Min(137,hz-i);
            offset+=fir.Process(signal.AsSpan(i,n),scratch.AsSpan(0,n),result.AsSpan(offset));
        }
        Check(offset==firCount && expected.AsSpan().SequenceEqual(result.AsSpan(0,firCount)));
    }
    var packetClock=new PacketClock();
    packetClock.Begin(1);
    Check(packetClock.Accept(new(1,0,100,48000,PacketFlags.Silent),48000));
    Check(packetClock.Accept(new(1,48000,10000100,48000,PacketFlags.None),48000));
    Check(packetClock.DriftPpm is double ppm && Math.Abs(ppm)<.001);
    Check(!packetClock.Accept(new(1,96001,20000100,48000,PacketFlags.None),48000));
    Check(!packetClock.Valid);
    packetClock.Begin(2);
    Check(!packetClock.Accept(new(1,0,0,1,PacketFlags.None),48000) && packetClock.Valid);
    Check(packetClock.Accept(new(2,0,0,1,PacketFlags.TimestampError),48000) && packetClock.Valid && !packetClock.TimestampValid);
    packetClock.Begin(3);
    Check(!packetClock.Accept(new(3,0,0,1,PacketFlags.Discontinuity),48000));
    packetClock.Begin(4);
    Check(packetClock.Accept(new(4,0,100,48000,PacketFlags.None),48000));
    Check(packetClock.Accept(new(4,48000,10001100,48000,PacketFlags.None),48000));
    Check(packetClock.DriftPpm is double drift && drift < -99 && drift > -101);
    packetClock.Begin(5);
    Check(packetClock.Accept(new(5,0,100,480,PacketFlags.None),48000));
    Check(!packetClock.Accept(new(5,480,100100,441,PacketFlags.None),44100) && !packetClock.Valid);
    packetClock.Begin(6);
    Check(packetClock.Accept(new(6,0,100,441,PacketFlags.None),44100));
    Check(packetClock.Accept(new(6,441,100,441,PacketFlags.None),44100) && packetClock.Valid && !packetClock.TimestampValid);
    packetClock.Begin(7);
    Check(!packetClock.Accept(new(7,0,100,1,(PacketFlags)8),48000));
    packetClock.Begin(8);
    for(int i=0;i<30;i++)Check(packetClock.Accept(new(8,i*48000L,100+i*10001000L,48000,PacketFlags.None),48000));
    Check(packetClock.DriftPpm is double bounded && bounded < -99 && bounded > -101);
    Check(packetClock.Accept(new(8,30*48000L,900000000,48000,PacketFlags.None),48000));
    Check(packetClock.DriftPpm==null && packetClock.Valid);
    Check(packetClock.Accept(new(8,31*48000L,910000000,48000,PacketFlags.TimestampError),48000) && !packetClock.TimestampValid);
    Check(packetClock.Accept(new(8,32*48000L,920000000,48000,PacketFlags.None),48000));
    Check(packetClock.Accept(new(8,33*48000L,930000000,48000,PacketFlags.None),48000));
    Check(packetClock.DriftPpm is double recovered && Math.Abs(recovered)<.001);
    PacketClockRegression.Run();
    Console.WriteLine("Packet clock synthetic checks passed");
    Console.WriteLine("Frame ring self-test passed");
    return;
}
using var devices = new MMDeviceEnumerator();
if (args.Length == 0) {
    foreach (var flow in new[]{DataFlow.Capture,DataFlow.Render})
        foreach (var endpoint in devices.EnumerateAudioEndPoints(flow,DeviceState.Active)) {
            using (endpoint) Console.WriteLine($"{flow}\t{endpoint.ID}\t{endpoint.FriendlyName}");
        }
    return;
}
if (args.Length != 2 || !int.TryParse(args[1],out int seconds) || seconds<1 || seconds>28800)
    throw new ArgumentException("Specify an explicit capture endpoint ID and duration (1-28800 seconds).");
using var device=devices.GetDevice(args[0]);
if(device.DataFlow!=DataFlow.Capture || device.State!=DeviceState.Active)
    throw new InvalidOperationException("Selected recording endpoint unavailable.");
using var capture=new WasapiCapture(device,true,20);
var format=capture.WaveFormat;
Console.WriteLine($"Format: {format}; block alignment {format.BlockAlign}");
long bytes=0, packets=0, invalid=0, maxGap=0, last=0;
var clock=Stopwatch.StartNew();
using var cancel=new CancellationTokenSource();
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancel.Cancel();};
using var process=Process.GetCurrentProcess();
var cpuStart=process.TotalProcessorTime;
long allocationStart=GC.GetTotalAllocatedBytes(true);
var stopped=new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
capture.DataAvailable+=(_,e)=>{
    long now=clock.ElapsedTicks;
    long previous=Interlocked.Exchange(ref last,now);
    if(previous!=0) maxGap=Math.Max(maxGap,now-previous);
    if(e.BytesRecorded<0 || e.BytesRecorded>e.Buffer.Length || e.BytesRecorded%format.BlockAlign!=0)
        Interlocked.Increment(ref invalid);
    else {Interlocked.Add(ref bytes,e.BytesRecorded);Interlocked.Increment(ref packets);}
};
capture.RecordingStopped+=(_,e)=>stopped.TrySetResult(e.Exception);
capture.StartRecording();
var duration=Task.Delay(TimeSpan.FromSeconds(seconds),cancel.Token);
var completed=await Task.WhenAny(duration,stopped.Task);
bool premature=completed==stopped.Task && !duration.IsCompletedSuccessfully;
bool cancelled=cancel.IsCancellationRequested;
if(!stopped.Task.IsCompleted)capture.StopRecording();
var failure=await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
Console.WriteLine($"Packets={packets} bytes={bytes} invalid={invalid} max callback gap ms={maxGap*1000.0/Stopwatch.Frequency:F2}");
process.Refresh();
Console.WriteLine($"Received frames={bytes/format.BlockAlign}; nominal audio ms={bytes*1000.0/format.AverageBytesPerSecond:F2}; elapsed ms={clock.Elapsed.TotalMilliseconds:F2}; CPU ms={(process.TotalProcessorTime-cpuStart).TotalMilliseconds:F2}; peak working set={process.PeakWorkingSet64}; handles={process.HandleCount}; managed allocations={GC.GetTotalAllocatedBytes(true)-allocationStart}");
if(failure!=null)throw new IOException("Capture stopped; no fallback endpoint used.",failure);
if(cancelled || cancel.IsCancellationRequested || premature || !duration.IsCompletedSuccessfully || invalid!=0 || packets==0)Environment.ExitCode=1;


static class PacketClockRegression
{
    const int Rate = 48000;
    static void Require(bool ok, string test)
    {
        if (!ok) throw new InvalidOperationException("Packet clock: " + test);
    }

    internal static void Run()
    {
        double worst = 0;
        int cases = 0;
        foreach (int frames in new[] { 48, 120, 240, 480, 960, 1920 })
        foreach (int target in new[] { -250, 0, 250 })
        foreach (int noise in new[] { 0, 1, 2 })
        {
            var clock = new PacketClock();
            clock.Begin(1);
            long origin = long.MaxValue - 200_000_000;
            long q = origin;
            int ready = 0;
            for (int i = 0; i <= 15 * Rate / frames; i++)
            {
                long position = (long)i * frames;
                long ticks = (long)Math.Round(position * 10_000_000.0 / Rate / (1 + target / 1e6));
                if (noise == 1) ticks += (i * 7919 % 2001) - 1000;
                if (noise == 2) ticks = (ticks + 1000) / 2000 * 2000;
                q = origin + ticks;
                Require(clock.Accept(new(1, origin + position, q, frames, PacketFlags.None), Rate), "replay");
                Require(clock.Observations <= 121, "capacity");
                bool available = clock.TryGetDrift(1, q, out double estimate);
                if (position < Rate) Require(!available, "premature readiness");
                if (position >= 11 * Rate)
                {
                    Require(available, "lost readiness");
                    worst = Math.Max(worst, Math.Abs(estimate - target));
                    ready++;
                }
            }
            Require(clock.TryGetBoundedDrift(1, q, 1001, 35, out double measured, out double bound) &&
                    Math.Abs(measured - target) <= bound, "conditional error bound");
            Require(ready > 0 && worst < 35, "steady-state drift");
            Require(!clock.TryGetDrift(1, q + 2_500_001, out _) &&
                    !clock.TryGetDrift(1, q - 1, out _) && !clock.TryGetDrift(0, q, out _), "expiry");
            cases++;
        }
        Console.WriteLine($"Clock matrix cases={cases} worst steady error={worst:F4} ppm");

        foreach (long offset in new long[] { -1, 0, 10000, 107000, 100000, 200000000 })
        {
            var clock = new PacketClock();
            clock.Begin(2);
            for (int i = 0; i <= 300; i++)
                Require(clock.Accept(new(2, i * 480, i * 100000, 480, PacketFlags.None), Rate), "warmup");
            Require(!clock.Accept(new(1, 0, 0, 1, PacketFlags.None), Rate) &&
                    clock.TryGetDrift(2, 30000000, out _), "stale generation");
            long q = 30000000 + offset;
            var flags = offset == 100000 ? PacketFlags.TimestampError : PacketFlags.None;
            Require(clock.Accept(new(2, 301 * 480, q, 480, flags), Rate) && clock.Valid &&
                    !clock.TimestampValid && clock.DriftPpm == null && !clock.TryGetDrift(2, q, out _), "bad timestamp");
            for (int i = 302; i <= 602; i++)
                Require(clock.Accept(new(2, i * 480, i * 100000, 480, PacketFlags.None), Rate), "recovery");
            Require(clock.TryGetDrift(2, 60200000, out _), "recovered readiness");
            clock.Invalidate();
            Require(!clock.TryGetDrift(2, 60200000, out _) &&
                    !clock.Accept(new(2, 603 * 480, 60300000, 480, PacketFlags.None), Rate), "cancelled generation");
            clock.Begin(3);
            Require(clock.Accept(new(3, 0, -1, 1, PacketFlags.None), Rate) && !clock.TimestampValid, "missing QPC");
            clock.Begin(long.MaxValue);
            Require(!clock.Accept(new(long.MaxValue, long.MaxValue, 0, 1, PacketFlags.None), Rate), "position overflow");
            try { clock.Begin(long.MinValue); throw new InvalidOperationException("generation wrapped"); }
            catch (ArgumentException) { }
        }
        // A finite, contiguous 30-second trace with a rate change in the
        // device clock only. The first slope must age out of the fit.
        var sliding = new PacketClock();
        sliding.Begin(1);
        long tick = 0;
        for (int i = 0; i <= 3000; i++)
        {
            if (i > 0) tick += i <= 1500 ? 100010 : 99990;
            Require(sliding.Accept(new(1, i * 480, tick, 480, PacketFlags.None), Rate), "sliding");
            if (i == 1500) Require(sliding.TryGetDrift(1, tick, out double firstSlope) && firstSlope < -99, "first slope");
        }
        Require(sliding.TryGetDrift(1, tick, out double lastSlope) && Math.Abs(lastSlope - 100.01) < .01, "window eviction");
        // An adversary ramps the error from -500 to +500 us over ten
        // seconds. No slope estimator can separate this from steady drift
        // using the packet timestamps alone.
        var ramp = new PacketClock();
        ramp.Begin(1);
        for (int i = 0; i <= 1000; i++)
            Require(ramp.Accept(new(1, i * 480, 10000L + i * 100010L, 480, PacketFlags.None), Rate), "bias ramp");
        const long end = 100020000;
        Require(ramp.TryGetDrift(1, end, out double apparent) && apparent < -99, "apparent drift");
        Require(!ramp.TryGetBoundedDrift(1, end, 5000, 35, out _, out double uncertainty) &&
                uncertainty >= Math.Abs(apparent) && double.IsFinite(uncertainty), "false precision");
        Require(!ramp.TryGetBoundedDrift(1, end, long.MaxValue, 35, out _, out _) &&
                !ramp.TryGetBoundedDrift(1, end, -1, 35, out _, out _) &&
                !ramp.TryGetBoundedDrift(1, end, 5000, double.NaN, out _, out _) &&
                !ramp.TryGetBoundedDrift(1, end + 2500001, 5000, 200, out _, out _), "invalid uncertainty inputs");
        Console.WriteLine($"Clock bias ramp apparent={apparent:F4} ppm bound={uncertainty:F4} ppm, 35 ppm rejected");
        ReplayHour();
    }

    static void ReplayHour()
    {
        var clock = new PacketClock();
        clock.Begin(1);
        var times = new long[3600];
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int second = 0; second < times.Length; second++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int j = 0; j < 1000; j++)
            {
                long i = second * 1000L + j;
                long q = i * 10001;
                Require(clock.Accept(new(1, i * 48, q, 48, PacketFlags.None), Rate), "hour continuity");
                if (second >= 3)
                    Require(clock.TryGetDrift(1, q, out double ppm) && Math.Abs(ppm + 99.990001) < .001, "hour drift");
            }
            times[second] = Stopwatch.GetTimestamp() - start;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Array.Sort(times);
        double Us(int rank) => times[rank - 1] * 1e6 / Stopwatch.Frequency;
        Console.WriteLine($"Clock hour 3600000 packets, managed bytes={bytes}, us/1000 packets p50={Us(1800):F2} p95={Us(3420):F2} p99={Us(3564):F2}");
    }
}
