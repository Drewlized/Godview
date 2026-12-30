// Real Voice selection, SpeakAsync, Metered and NAudio buffer. No native player or model.
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Diagnostics;
using NAudio.Wave;

class PlaybackFixture
{
    static readonly string Dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
    static string AssetPath(string relative)=>Path.Combine(Dir,relative);
    static class ModelInstaller { internal static bool KokoroPresent()=>true; }
    readonly SemaphoreSlim audio=new(1,1);
    readonly CancellationTokenSource shutdown=new();
    readonly PlaybackReference OutputReference=new();
    double Speed=1;
    static string PrepareSpeech(string s)=>s;
    static float Meter(ReadOnlySpan<short> pcm)=>0;
    class PlaybackReference
    {
        internal class Writer
        {
            internal Writer(PlaybackReference sink,int rate){}
            internal void Add(ReadOnlySpan<short> pcm){}
        }
    }
    Action? beforeAppend;
    Action<byte[],int>? late;
    string backend="";
    byte[]? longPcm;
    void GenerateKokoro(string text,int index,double speed,Action<byte[],int> append,CancellationToken ct)
    {
        backend="K"+SpeakerIds[index];
        late=append;
        beforeAppend?.Invoke();
        if(longPcm!=null)append(longPcm,longPcm.Length);
        else append([1,2],2);
    }
    Task Piper(string text,Action<byte[],int> append,CancellationToken ct,double speed,string selected)
    {
        backend=PiperChoices[selected].File;
        beforeAppend?.Invoke();
        append([3,4],2);
        return Task.CompletedTask;
    }
    readonly List<string> rendered=new();
    WindowsSpeaker OpenWindowsSpeaker(double speed,int rate)=>new(this);
    sealed class WindowsSpeaker(PlaybackFixture owner):IDisposable
    {
        internal void Render(string text,Action<byte[],int> append){
            owner.backend="Windows";
            owner.rendered.Add(text);
            owner.beforeAppend?.Invoke();
            append([5,6],2);
        }
        public void Dispose(){}
    }
    // PLAYBACK
    sealed class Sink(IWaveProvider provider):IWavePlayer
    {
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;
        public PlaybackState PlaybackState {get;private set;}
        public WaveFormat OutputWaveFormat=>provider.WaveFormat;
        public float Volume {get;set;}
        public int plays, stops, disposals;
        public bool hold;
        public TaskCompletionSource playing=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Read()=>provider.Read(new byte[2],0,2);
        public void Init(IWaveProvider source){}
        public void Pause()=>throw new NotSupportedException();
        public void Play()
        {
            plays++;
            PlaybackState=PlaybackState.Playing;
            playing.TrySetResult();
            if(!hold)Stop();
        }
        public void Stop()
        {
            stops++;
            PlaybackState=PlaybackState.Stopped;
            PlaybackStopped?.Invoke(this,new StoppedEventArgs());
        }
        public void Dispose()=>disposals++;
    }
    // Drain one simulated device period after cancellation. Confirmation comes
    // from the sink, never from token observation. No sound device is opened.
    sealed class Drain(IWaveProvider provider):IWavePlayer
    {
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;
        public PlaybackState PlaybackState {get;private set;}
        public WaveFormat OutputWaveFormat=>provider.WaveFormat;
        public float Volume {get;set;}
        public TaskCompletionSource first=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public long silent;
        int stop;
        public void Init(IWaveProvider source){}
        public void Pause()=>throw new NotSupportedException();
        public void Play()
        {
            PlaybackState=PlaybackState.Playing;
            _=Task.Run(async ()=>{
                var block=new byte[480];
                if(provider.Read(block,0,block.Length)<2 || block[0]!=1)
                    first.TrySetException(new Exception("Missing PCM"));
                else first.TrySetResult();
                do { await Task.Delay(10); } while(Volatile.Read(ref stop)==0);
                PlaybackState=PlaybackState.Stopped;
                silent=System.Diagnostics.Stopwatch.GetTimestamp();
                PlaybackStopped?.Invoke(this,new StoppedEventArgs());
            });
        }
        public void Stop()=>Volatile.Write(ref stop,1);
        public void Dispose()=>Stop();
    }
    // Independently drain real provider data while synthesis publishes more
    // than the entire capacity, including a single oversized callback.
    sealed class ContinuousDrain(IWaveProvider provider):IWavePlayer
    {
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;
        public PlaybackState PlaybackState {get;private set;}
        public WaveFormat OutputWaveFormat=>provider.WaveFormat;
        public float Volume {get;set;}
        public int Nonzero;
        int stop;
        public void Init(IWaveProvider source){}
        public void Pause()=>throw new NotSupportedException();
        public void Play()
        {
            PlaybackState=PlaybackState.Playing;
            _=Task.Run(async ()=>{
                var data=new byte[8192];
                try
                {
                    while(Volatile.Read(ref stop)==0)
                    {
                        int n=provider.Read(data,0,data.Length);
                        if(n==0)break;
                        for(int i=0;i<n;i++)if(data[i]!=0)Nonzero++;
                        await Task.Delay(1);
                    }
                    PlaybackState=PlaybackState.Stopped;
                    PlaybackStopped?.Invoke(this,new StoppedEventArgs());
                }
                catch(Exception ex){PlaybackStopped?.Invoke(this,new StoppedEventArgs(ex));}
            });
        }
        public void Stop()=>Volatile.Write(ref stop,1);
        public void Dispose()=>Stop();
    }
    sealed class SplitStream(byte[] data):MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)
            =>base.ReadAsync(buffer[..Math.Min(3,buffer.Length)],cancellationToken);
    }
    sealed class InterruptedPipe(CancellationTokenSource stop):MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default){
            stop.Cancel();
            return ValueTask.FromResult(2);
        }
    }
    static async Task Measure(Action<bool,string> check)
    {
        foreach(int rate in new[]{22050,24000})
        {
            var buffer=new BufferedWaveProvider(new WaveFormat(rate,16,1)){BufferDuration=TimeSpan.FromMinutes(6)};
            byte[] block=new byte[rate/50];
            long start=GC.GetAllocatedBytesForCurrentThread();
            buffer.AddSamples(block,0,block.Length);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
            Console.WriteLine($"buffer rate={rate} capacity={buffer.BufferLength} firstAppendAllocated={allocated} queued={buffer.BufferedDuration.TotalMilliseconds}ms");
            check(buffer.BufferLength==rate*720 && buffer.BufferedBytes==block.Length,"measured six-minute buffer "+rate);
            var bounded=CreatePlaybackBuffer(rate);
            long next=GC.GetAllocatedBytesForCurrentThread();
            bounded.AddSamples(block,0,block.Length);
            long candidate=GC.GetAllocatedBytesForCurrentThread()-next;
            Console.WriteLine($"production buffer rate={rate} baselineCapacity={buffer.BufferLength} candidateCapacity={bounded.BufferLength} baselineFirstAppend={allocated} candidateFirstAppend={candidate}");
            check(bounded.BufferLength==rate*24 && bounded.BufferedBytes==block.Length &&
                candidate<allocated/10,"production buffer reduces allocation "+rate);
        }
        using(var stop=new CancellationTokenSource())
        using(var interrupted=new InterruptedPipe(stop)){
            int bytes=0;
            try{
                await StreamPcm16(interrupted,(_,count)=>bytes+=count,stop.Token,()=>{});
                check(false,"interrupted pipe should cancel");
            }catch(OperationCanceledException){check(bytes==0,"late PCM after interruption discarded");}
        }
        var pcm=new byte[]{1,2,3,4,5,6,7,8};
        var observed=new List<byte>();
        using(var split=new SplitStream(pcm))
        {
            int read=await StreamPcm16(split,(data,n)=>{
                if((n&1)!=0)throw new Exception("half sample delivered");
                observed.AddRange(data.Take(n));
            },default,()=>{});
            check(read==pcm.Length && observed.SequenceEqual(pcm),"odd pipe reads preserve every complete PCM16 frame");
        }
        using(var split=new SplitStream([1,2,3]))
        {
            try{await StreamPcm16(split,(_,_)=>{},default,()=>{});check(false,"truncated PCM accepted");}
            catch(IOException){check(true,"truncated PCM rejected");}
        }
        var boundedVoice=new PlaybackFixture();
        int capacity=CreatePlaybackBuffer(24000).BufferLength;
        boundedVoice.longPcm=Enumerable.Repeat((byte)0x11,capacity*2+100).ToArray();
        ContinuousDrain? continuous=null;
        boundedVoice.TestPlayer=p=>continuous=new ContinuousDrain(p);
        await boundedVoice.SpeakAsync("long fixture",_=>{},default).WaitAsync(TimeSpan.FromSeconds(10));
        check(continuous!.Nonzero==boundedVoice.longPcm.Length,"bounded speech queue preserves oversized PCM callback");
        using(var stop=new CancellationTokenSource())
        {
            var started=new TaskCompletionSource<Sink>(TaskCreationOptions.RunContinuationsAsynchronously);
            boundedVoice.TestPlayer=p=>{var output=new Sink(p){hold=true};started.SetResult(output);return output;};
            var task=boundedVoice.SpeakAsync("blocked output",_=>{},stop.Token);
            var output=await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await output.playing.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await Task.Delay(40);
            stop.Cancel();
            try{await task.WaitAsync(TimeSpan.FromSeconds(4));check(false,"blocked producer returned success");}
            catch(OperationCanceledException){check(output.stops==1 && output.disposals==1,"cancellation releases full speech queue");}
        }
        var v=new PlaybackFixture();
        List<double> durations=[];
        for(int i=0;i<32;i++)
        {
            using var cancel=new CancellationTokenSource();
            var ready=new TaskCompletionSource<Drain>(TaskCreationOptions.RunContinuationsAsynchronously);
            v.TestPlayer=p=>{var sink=new Drain(p);ready.SetResult(sink);return sink;};
            var play=v.SpeakAsync("fixture",_=>{},cancel.Token);
            var drain=await ready.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await drain.first.Task.WaitAsync(TimeSpan.FromSeconds(3));
            await Task.Delay(i%9);
            var now=System.Diagnostics.Stopwatch.GetTimestamp();
            if(i%2==0)cancel.Cancel();
            else v.Selected=Voices[1-Array.IndexOf(Voices,v.Selected)];
            try { await play.WaitAsync(TimeSpan.FromSeconds(4));throw new Exception("stale success"); }
            catch(OperationCanceledException){}
            if(drain.silent<now)throw new Exception("reported completion before drain");
            durations.Add(System.Diagnostics.Stopwatch.GetElapsedTime(now,drain.silent).TotalMilliseconds);
        }
        Console.WriteLine("simulated drain ms (even cancellation, odd switch) "+System.Text.Json.JsonSerializer.Serialize(durations));
        check(durations.Count==32,"simulated playback cessation");
    }
    public static async Task Run(Action<bool,string> check)
    {
        var v=new PlaybackFixture();
        var classic=PiperSettings(Classic.Name,1).ArgumentList;
        check(classic.Contains(Path.Combine(Dir,Classic.File)) && !classic.Contains("--speaker"),"single speaker model path");
        foreach(int id in new[]{0,2,903})
        {
            var choice=new PiperVoice($"Fixture {id}","studio/en_US-libritts-high.onnx",id);
            PiperChoices.Add(choice.Name,choice);
            var args=PiperSettings(choice.Name,1).ArgumentList;
            check(args.Contains("--speaker") && args[args.IndexOf("--speaker")+1]==id.ToString(CultureInfo.InvariantCulture)
                && args.Contains(Path.Combine(Dir,choice.File)),"Piper explicit speaker "+id);
        }
        v.TestPlayer=p=>{v.Selected=Voices[2];return new Sink(p);};
        try {await v.SpeakAsync("sample",_=>{},default);check(false,"old model opened");}
        catch(OperationCanceledException){check(v.backend=="","selection changed during player initialization");}
        int lookup=0;
        v.ResolveDevice=(_,_)=>lookup++;
        try {await v.SpeakAsync("sample",_=>{},default);check(false,"reindexed player admitted");}
        catch(IOException){check(v.backend=="","output reindexed at open");}
        v.ResolveDevice=null;
        await Measure(check);
        Sink? sink=null;
        v.TestPlayer=p=>sink=new Sink(p);
        Task Speak()=>v.SpeakAsync("preview",_=>{},default);
        async Task<bool> Cancelled(Task t)
        {
            try {await t.WaitAsync(TimeSpan.FromSeconds(4));return false;}
            catch(OperationCanceledException){return true;}
        }
        foreach(var name in new[]{Voices[0],Classic.Name})
        {
            v.Selected=name;
            v.beforeAppend=()=>throw new FileNotFoundException("missing model");
            try {await Speak();check(false,"silent backend substitution");}
            catch(IOException error)
            {
                check(error.InnerException is FileNotFoundException && v.Selected==name &&
                    v.backend!="Windows" && sink!.plays==0 && sink.disposals==1,
                    "selected neural model failure surfaced without Windows substitution "+name);
            }
        }
        v.beforeAppend=null;
        sink=null;
        v.Selected="absent";
        try {await Speak();check(false,"invalid voice");}
        catch(InvalidOperationException){check(sink==null,"invalid voice rejected before open");}
        foreach(var (name,id) in new[]{(Voices[0],"K26"),(Voices[1],"K24"),(Classic.Name,Classic.File),(Voices[^1],"Windows")})
        {
            v.Selected=name;
            await Speak();
            check(v.backend==id && sink!.plays==1 && sink.disposals==1,"backend routing "+id);
            v.beforeAppend=()=>{v.Selected=Voices[2];v.Selected=name;};
            check(await Cancelled(Speak()) && sink!.plays==0 && sink.Read()==0,"ABA before append "+id);
            v.beforeAppend=null;
        }
        var system=new PlaybackFixture{Selected=Voices[^1]};
        ContinuousDrain? drain=null;
        system.TestPlayer=p=>drain=new ContinuousDrain(p);
        var reply=string.Join(" ",Enumerable.Repeat("Dr. Chen measured 2.5 seconds. The next reading was shorter.",15));
        await system.SpeakAsync(reply,_=>{},default).WaitAsync(TimeSpan.FromSeconds(4));
        check(system.rendered.Count>2 && system.rendered[0]=="Dr. Chen measured 2.5 seconds." &&
            system.rendered.All(x=>x.Length<=180) && string.Join(" ",system.rendered)==reply &&
            drain!.Nonzero==2*system.rendered.Count,"Windows phrases preserve all words and PCM on one player");
        using(var earlyStop=new CancellationTokenSource()){
            system.rendered.Clear();
            system.beforeAppend=earlyStop.Cancel;
            check(await Cancelled(system.SpeakAsync(reply,_=>{},earlyStop.Token)) &&
                system.rendered.Count==1,"cancel before first Windows append prevents synthesis of the remaining reply");
        }
        v.Selected=Voices[0];
        await v.audio.WaitAsync();
        var queued=Enumerable.Range(0,4).Select(_=>Speak()).ToArray();
        v.Selected=Voices[1];
        v.audio.Release();
        foreach(var task in queued)check(await Cancelled(task),"queued request invalidated");
        foreach(var stage in new[]{"selection","output","shutdown"})
        {
            var ready=new TaskCompletionSource<Sink>(TaskCreationOptions.RunContinuationsAsynchronously);
            v.TestPlayer=p=>{var player=new Sink(p){hold=true};ready.SetResult(player);return player;};
            var running=Speak();
            var player=await ready.Task.WaitAsync(TimeSpan.FromSeconds(4));
            await player.playing.Task.WaitAsync(TimeSpan.FromSeconds(4));
            if(stage=="selection")v.Selected=Voices[0];
            if(stage=="output")v.OutputDevice=3;
            if(stage=="shutdown")v.shutdown.Cancel();
            bool cancelled=await Cancelled(running);
            check(cancelled && player.stops==1 && player.disposals==1 && player.Read()==0,"buffered retirement "+stage);
            try {v.late!([1,2],2);check(false,"late callback admitted");}
            catch(OperationCanceledException){check(true,"late callback rejected "+stage);}
        }
    }
}
