using System;
using System.IO;
using System.Numerics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Channels;
using System.Text.RegularExpressions;
using SherpaOnnx;
using NAudio.Wave;
namespace DrewOrbit;

internal sealed class Streaming : IDisposable
{
    internal Action<float[]>? Observe;
    internal int Dropped;
    internal volatile MicHealth? Health;
    internal int CaptureRate {get;private set;}
    internal static Func<bool>? PartialVoice;
    readonly OnlineRecognizer decoder;
    internal Func<float[],Task<float>>? Completion;
    public Streaming()
    {
        var cfg=new OnlineRecognizerConfig();
        string FileAt(string n)=>Path.Combine(AppContext.BaseDirectory,"voice","stream",n);
        cfg.ModelConfig.Transducer.Encoder=FileAt("encoder.int8.onnx");
        cfg.ModelConfig.Transducer.Decoder=FileAt("decoder.int8.onnx");
        cfg.ModelConfig.Transducer.Joiner=FileAt("joiner.int8.onnx");
        cfg.ModelConfig.Tokens=FileAt("tokens.txt");
        cfg.ModelConfig.NumThreads=3;
        cfg.EnableEndpoint=1;
        cfg.Rule1MinTrailingSilence=2.2f;
        cfg.Rule2MinTrailingSilence=.43f;
        cfg.Rule3MinUtteranceLength=24;
        decoder=new OnlineRecognizer(cfg);
    }

    public sealed class Feed : IDisposable
    {
        readonly OnlineRecognizer decoder;
        readonly OnlineStream stream;
        readonly Action<string,bool,float[]> update;
        readonly System.Collections.Generic.List<float> recorded=new();
        string last="";
        readonly Action<float[]?>? pause;
        int quiet, endpoint=-1, voiced;bool pending;
        readonly Func<float[],Task<float>>? completion;
        Task<float>? probability;
        double floor=.00055;
        // The decoder can signal an endpoint during a long syllable or the pause
        // before a qualification. Require a matching acoustic gap as well.
        static int Gap(string words)
        {
            if(Regex.IsMatch(words,@"(?i)\b(and|then|also|but|next|except|please|after|before|or|to|the|with|for|on|instead|actually|uh|um)$"))return 14400;
            if(Regex.IsMatch(words,@"(?i)\b(then|click|type|check|enable|disable|change|select|choose|leave|apply|turn on|turn off)\b") && words.Split(' ').Length>=6)return 12800;
            return words.Split(' ').Length>=9?9600:5120;
        }
        // Start the second pass only during a real pause. Any renewed audio
        // invalidates the partial transcription, including a soft final word.
        void WatchPause(float[] block)
        {
            double square=0;
            foreach(var v in block)square+=v*v;
            double rms=Math.Sqrt(square/Math.Max(1,block.Length));
            floor=Math.Clamp(floor+(rms-floor)*(rms<floor?.12:.0018),.0001,.008);
            if(rms>Math.Max(.0015,floor*2.25)){
                voiced+=block.Length;
                quiet=0;
                if(pending){pending=false;probability=null;pause?.Invoke(null);}
            }else{
                quiet+=block.Length;
                if((pause!=null || completion!=null) && !pending && quiet>=2240 && last!="" && recorded.Count>=6400){
                    pending=true;
                    var buffer=recorded.ToArray();
                    probability=completion?.Invoke(buffer);
                    pause?.Invoke(buffer);
                }
            }
        }
        public Feed(Streaming engine,Action<string,bool,float[]> callback, Action<float[]?>? pause=null)
        {
            completion=engine.Completion;this.pause=pause;
            decoder=engine.decoder;stream=decoder.CreateStream();update=callback;
        }
                readonly Voice.Endpoint gate=new();
        int checkedAt; string pendingText="";
        bool speech;
        internal int Suppressed;
        bool Speech(bool final){
            if(speech)return true;
            if(recorded.Count<2048 || (!final && recorded.Count-checkedAt<2560))return false;
            checkedAt=recorded.Count;
            return speech=gate.ContainsSpeech(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(recorded));
        }
        public void Push(float[] buffer)
        {
            recorded.AddRange(buffer);
            WatchPause(buffer);
            if(recorded.Count>16000*28)recorded.RemoveRange(0,16000);
            stream.AcceptWaveform(16000,buffer);
            while(decoder.IsReady(stream))
            {
                decoder.Decode(stream);
                string words=decoder.GetResult(stream).Text.Trim();
                if(words!="")pendingText=words;
                if(words!="" && last!=words && Speech(false)){
                    last=words;endpoint=-1;update(words,false,recorded.Count>=14400 && PartialVoice?.Invoke()==true?recorded.TakeLast(32000).ToArray():Array.Empty<float>());
                }
                if(decoder.IsEndpoint(stream) && endpoint<0)endpoint=recorded.Count;
            }
            if(endpoint<0)return;
            int gap=Gap(last);
            if(probability is {IsCompletedSuccessfully:true} && probability.Result<.5f &&
               last.Split(' ').Length>1 && !Regex.IsMatch(last,@"(?i)^(stop|cancel|quiet|wait|hold on)\b"))
                gap=Math.Max(gap,probability.Result<.25f ? 19200 : 14560);
            bool silent=quiet>=gap;
            bool noiseTimeout=recorded.Count-endpoint>=16000;
            if(!silent && !noiseTimeout && recorded.Count<24*16000)return;
            if(!Speech(true)){Suppressed++;pause?.Invoke(null);}
            else if(pendingText!="")update(pendingText,true,recorded.ToArray());
            else if(voiced>=3072 && recorded.Count>=8000 && quiet>=6400){
                // A missed short utterance gets a second chance via offline ASR.
                update("",true,recorded.ToArray());
            }
            speech=false;checkedAt=0;pendingText="";probability=null;decoder.Reset(stream);last="";recorded.Clear();pending=false;quiet=0;endpoint=-1;voiced=0;

        }
        public void Dispose(){stream.Dispose();gate.Dispose();}
    }
    public async Task Listen(Voice voice,Action<string,bool,float[]> callback,Action<float> meter,CancellationToken token,Action<float[]?>? pause=null)
    {
        int index=voice.ResolveDevice?.Invoke(true,voice.InputDevice)??voice.InputDevice;
        bool opened=false;
        try{await CaptureStream(true).ConfigureAwait(false);}
        catch(NAudio.MmException) when(!opened && !token.IsCancellationRequested){
            await CaptureStream(false).ConfigureAwait(false);
        }
        async Task CaptureStream(bool stereo){
        var converter=stereo?new Input48():null;
        string deviceName="Windows default";
        if(index>=0){try{deviceName=WaveInEvent.GetCapabilities(index).ProductName;}catch(NAudio.MmException){deviceName="Selected microphone";}}
        var health=new MicHealth(deviceName,stereo?48000:16000,Dropped);
        using var mic=new WaveInEvent{DeviceNumber=index,WaveFormat=stereo?new WaveFormat(48000,16,2):new WaveFormat(16000,16,1),BufferMilliseconds=32,NumberOfBuffers=5};
        var queue=Channel.CreateBounded<(float[] pcm,long at)>(new BoundedChannelOptions(64){SingleReader=true,FullMode=BoundedChannelFullMode.DropOldest},_=>Interlocked.Increment(ref Dropped));
        var clean=new MicrophoneFilter(voice.OutputReference);
        long lastPacket=Environment.TickCount64;
        using var watchdog=new Timer(_=>{
            if(Environment.TickCount64-Interlocked.Read(ref lastPacket)>2600)
                queue.Writer.TryComplete(new IOException("Microphone stopped sending audio."));
        },null,3000,800);
        mic.DataAvailable+=(_,e)=>{
            Interlocked.Exchange(ref lastPacket,Environment.TickCount64);
            if(token.IsCancellationRequested)return;
            int count=e.BytesRecorded/2;
            float[] block=converter?.Convert(e.Buffer.AsSpan(0,e.BytesRecorded),voice.Gain)??new float[count];
            float gain=voice.Gain/32768f;
            if(converter==null)for(int i=0;i<count;i++)
            {
                block[i]=Math.Clamp(BitConverter.ToInt16(e.Buffer,i*2)*gain,-1,1);
            }
            health.Observe(block,Environment.TickCount64);
            Observe?.Invoke(block);
            queue.Writer.TryWrite((block,voice.OutputReference.Position));
        };
        mic.RecordingStopped+=(_,e)=>queue.Writer.TryComplete(e.Exception);
        token.ThrowIfCancellationRequested();
        using var feed=new Feed(this,callback,pause);
        mic.StartRecording();opened=true;Health=health;CaptureRate=mic.WaveFormat.SampleRate;
        try
        {
            await foreach(var chunk in queue.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                token.ThrowIfCancellationRequested();
                var rms=clean.Process(chunk.pcm,chunk.at);
                meter(Math.Clamp(MathF.Sqrt(MathF.Max(0,rms-.001f)*4.5f),0,1));
                feed.Push(chunk.pcm);
            }
            if(!token.IsCancellationRequested)throw new IOException("Microphone disconnected. Check Audio devices.");
        }
        finally {Health=null;mic.StopRecording();voice.OutputReference.Clear();}
        }
    }
    public void Dispose()=>decoder.Dispose();
}

// Processes one 32 ms packet before either speech recognizer sees it. There
// is no blanket microphone mute during playback. Match the speaker waveform
// at an unknown output-to-microphone delay and subtract just that component.
internal sealed class MicrophoneFilter(PlaybackReference source)
{
    readonly float[] reference=new float[10240];
    readonly float[] energy=new float[10241];
    float dc;
    float floor=.00065f, minimum=float.MaxValue;
    int age, hold;
    float envelope=1;
    static float Dot(float[] a,float[] b,int off)
    {
        var sum=Vector<float>.Zero;
        int i=0;
        for(;i<=a.Length-Vector<float>.Count;i+=Vector<float>.Count)
            sum+=new Vector<float>(a,i)*new Vector<float>(b,off+i);
        float z=Vector.Sum(sum);
        for(;i<a.Length;i++)z+=a[i]*b[i+off];
        return z;
    }
    // A fresh delay search per block handles Bluetooth latency, host buffer
    // jitter and clock drift. Energy normalization prevents adjacent loud
    // syllables from winning when the returned sound is quiet.
    int Match(float[] mic,float power,int begin,int end,float threshold)
    {
        float best=power*threshold*threshold;
        int selected=-1;
        for(int j=Math.Max(0,begin);j<=Math.Min(reference.Length-mic.Length,end);j++){
            float norm=energy[j+mic.Length]-energy[j];
            if(norm<.000005f*mic.Length)continue;
            float corr=Dot(mic,reference,j);
            if(corr*corr<=norm*best)continue;
            best=corr*corr/norm;selected=j;
        }
        if(selected<0)return -1;
        float gain=Math.Clamp(Dot(mic,reference,selected)/Math.Max(1e-9f,energy[selected+mic.Length]-energy[selected]),-4f,4f);
        for(int i=0;i<mic.Length;i++)mic[i]-=gain*reference[selected+i];
        return selected;
    }
    internal float Process(float[] mic,long at)
    {
        if(mic.Length==0)return 0;
        for(int i=0;i<mic.Length;i++){
            float hp=mic[i]-dc;dc+=.032f*hp;mic[i]=hp;
        }
        float power=Dot(mic,mic,0);
        float reduction=1;
        if(mic.Length>=160 && power>1e-7f*mic.Length && source.Copy(at,reference)){
            for(int j=0;j<reference.Length;j++)energy[j+1]=energy[j]+reference[j]*reference[j];
            int peak=Match(mic,power,0,reference.Length-mic.Length,.50f);
            if(peak>=0){
                float initial=power;
                power=Dot(mic,mic,0);
                // A few local projections cover fractional delays, coloration
                // and early reflections. Keep unrelated near speech audible.
                for(int tap=0;tap<5 && power>initial*.001f;tap++){
                    if(Match(mic,power,peak-1024,peak+1024,.39f)<0)break;
                    power=Dot(mic,mic,0);
                }
                float unexplained=power/initial;
                if(unexplained<.105f)reduction=.012f;
                else if(unexplained<.28f)reduction=.12f;
            }
        }
        float rms=MathF.Sqrt(power/mic.Length);
        // Estimate room noise from the quietest packet per ~0.4s. Avoid
        // chasing speech or learning the loudspeaker as the room baseline.
        if(at==0){
            minimum=Math.Min(minimum,rms);
            age+=mic.Length;
            if(age>=6144){
                float target=Math.Clamp(minimum,.00018f,.006f);
                floor+= (target-floor)*(target<floor?.75f:.50f);
                minimum=float.MaxValue;age=0;
            }
        }
        if(rms*reduction>Math.Max(.0011f,floor*1.9f))hold=2048;
        else hold=Math.Max(0,hold-mic.Length);
        float gate=hold==0 && rms<Math.Max(.00065f,floor*1.42f)?.035f:1;
        for(int i=0;i<mic.Length;i++){
            envelope+=(gate-envelope)*(gate>envelope?.11f:.022f);
            mic[i]=Math.Clamp(mic[i]*envelope*reduction,-1f,1f);
        }
        return rms*reduction*envelope;
    }
}


