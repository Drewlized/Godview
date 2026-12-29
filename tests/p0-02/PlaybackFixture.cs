// Real Voice selection, SpeakAsync, Metered and NAudio buffer. No native player or model.
using System.Runtime.InteropServices;
using System.Text;
using NAudio.Wave;

class PlaybackFixture
{
    static readonly string Dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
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
    void GenerateKokoro(string text,int index,double speed,Action<byte[],int> append,CancellationToken ct)
    {
        backend="K"+SpeakerIds[index];
        late=append;
        beforeAppend?.Invoke();
        append([1,2],2);
    }
    Task Piper(string text,Action<byte[],int> append,CancellationToken ct,double speed,string selected)
    {
        backend=PiperChoices[selected].File;
        beforeAppend?.Invoke();
        append([3,4],2);
        return Task.CompletedTask;
    }
    byte[] WindowsVoice(string text,double speed,int rate)
    {
        backend="Windows";
        beforeAppend?.Invoke();
        return [5,6];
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
    public static async Task Run(Action<bool,string> check)
    {
        var v=new PlaybackFixture();
        Sink? sink=null;
        v.TestPlayer=p=>sink=new Sink(p);
        Task Speak()=>v.SpeakAsync("preview",_=>{},default);
        async Task<bool> Cancelled(Task t)
        {
            try {await t.WaitAsync(TimeSpan.FromSeconds(4));return false;}
            catch(OperationCanceledException){return true;}
        }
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
