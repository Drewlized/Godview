using System;
using System.IO;
using System.Numerics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using SherpaOnnx;
using NAudio.Wave;
namespace DrewOrbit;

internal sealed class SpeechModelException(Exception cause)
    : Exception("The live speech model could not decode audio.",cause);

internal sealed class Streaming : IDisposable
{
    internal Action<float[]>? Observe;
    internal int Dropped;
    internal volatile MicHealth? Health;
    /// <summary>The microphone is set so high that the tops of the sound are cut off. At most once in ten minutes.</summary>
    internal readonly ExactWords Exact=new(Voice.ReadSoFar);
    internal Action? TooLoud;
    /// <summary>Reading is more than three seconds behind, had to leave sound out, or has caught up again. Milliseconds waiting and left out. Runs on the reading thread.</summary>
    internal Action<int,int>? Lag;
    internal AutoLevel? Level;
    /// <summary>Says why a sound was dropped before it became a request, with any words read from it. Runs on the reading thread.</summary>
    internal Action<HearReason,string>? Lost;
    internal int CaptureRate {get;private set;}
    internal static Func<bool>? PartialVoice;
    // Another app plays sound right now.
    internal static Func<bool>? Playing;
    readonly OnlineRecognizer decoder;
    internal Func<float[],Task<float>>? Completion;
    static string Folder(){
        try{return ModelStore.StreamFolder();}
        catch(FileNotFoundException ex){throw new SpeechModelException(ex);}
    }
    public Streaming():this(Folder()){}
    // A transducer is a single model. Looking up each file separately can
    // pair a 512-wide decoder with the other installation's 640-wide joiner.
    internal Streaming(string directory)
    {
        var cfg=new OnlineRecognizerConfig();
        string FileAt(string n)=>Path.Combine(directory,n);
        cfg.ModelConfig.Transducer.Encoder=FileAt("encoder.int8.onnx");
        cfg.ModelConfig.Transducer.Decoder=FileAt("decoder.int8.onnx");
        cfg.ModelConfig.Transducer.Joiner=FileAt(ModelStore.StreamJoiner(directory));
        cfg.ModelConfig.Tokens=FileAt("tokens.txt");
        foreach(string path in new[]{cfg.ModelConfig.Transducer.Encoder,cfg.ModelConfig.Transducer.Decoder,
            cfg.ModelConfig.Transducer.Joiner,cfg.ModelConfig.Tokens})
            if(!File.Exists(path) || new FileInfo(path).Length==0)
                throw new SpeechModelException(new InvalidDataException("Incomplete speech model."));
        cfg.ModelConfig.NumThreads=3;
        cfg.EnableEndpoint=1;
        cfg.Rule1MinTrailingSilence=2.2f;
        cfg.Rule2MinTrailingSilence=.43f;
        cfg.Rule3MinUtteranceLength=24;
        try{
            decoder=new OnlineRecognizer(cfg);
            try{CheckDecode();}
            catch{decoder.Dispose();throw;}
        }catch(Exception ex)when(ex is System.Runtime.InteropServices.SEHException or InvalidDataException or ApplicationException){
            throw new SpeechModelException(ex);
        }
    }

    // Construction alone succeeds even when the files have incompatible shapes.
    void CheckDecode(){
        using var test=decoder.CreateStream();
        test.AcceptWaveform(16000,new float[32000]);
        if(!decoder.IsReady(test))throw new InvalidDataException("Speech model did not accept audio.");
        decoder.Decode(test);
    }

    public sealed class Feed : IDisposable
    {
        readonly OnlineRecognizer decoder;
        OnlineStream stream;
        readonly Action<string,bool,float[]> update;
        readonly System.Collections.Generic.List<float> recorded=new();
        string last="";
        readonly Action<float[]?>? pause;
        /// <summary>Reading is catching up. The early second reading waits, because it needs the same processor.</summary>
        internal bool Behind;
        int quiet, endpoint=-1, voiced;bool pending;
        readonly Func<float[],Task<float>>? completion;
        Task<float>? probability;
        double floor=.00055;
        const int Missed=6400;
        // The decoder can signal an endpoint during a long syllable or the pause
        // before a qualification. Require a matching acoustic gap as well.
        static int Gap(string words)
        {
            if(words=="")return Missed; // The second chance below needs this much quiet. Closing sooner lost a short "stop".
            if(Regex.IsMatch(words,@"(?i)\b(and|then|also|but|next|except|please|after|before|or|to|the|with|for|on|instead|actually|uh|um)$"))return 14400;
            if(Regex.IsMatch(words,@"(?i)\b(then|click|type|check|enable|disable|change|select|choose|leave|apply|turn on|turn off)\b") && words.Split(' ').Length>=6)return 12800;
            return words.Split(' ').Length>=9?9600:5120;
        }
        // Start the second pass only during a real pause. Any renewed audio
        // invalidates the partial transcription, including a soft final word.
        internal static Action<int,int>? Watched;
        readonly NearVoice near=new();
        // Says whether this block can belong to the person, and not to a softer voice behind them.
        bool WatchPause(float[] block)
        {
            double square=0;
            foreach(var v in block)square+=v*v;
            double rms=Math.Sqrt(square/Math.Max(1,block.Length));
            floor=Math.Clamp(floor+(rms-floor)*(rms<floor?.12:.0018),.0001,.008);
            bool mine=near.Hear(block,rms);
            if(mine && rms>Math.Max(.0015,floor*2.25)){
                voiced+=block.Length;
                quiet=0;
                if(pending){pending=false;probability=null;pause?.Invoke(null);}
            }else{
                quiet+=block.Length;
                if(!half && (pause!=null || completion!=null) && !pending && !Behind && quiet>=2240 && last!="" && recorded.Count>=6400){
                    pending=true;
                    var buffer=near.Mine(recorded.ToArray());
                    if(buffer.Length>=6400){probability=completion?.Invoke(buffer);pause?.Invoke(buffer);}
                }
            }
            Watched?.Invoke(voiced,quiet);
            return mine;
        }
        public Feed(Streaming engine,Action<string,bool,float[]> callback, Action<float[]?>? pause=null)
        {
            near.Playing=Playing;near.Usual=()=>engine.Level is {Sure:true} level?level.Usual:0;
            completion=engine.Completion;owner=engine;this.pause=pause;
            decoder=engine.decoder;stream=decoder.CreateStream();update=callback;
        }
                readonly Voice.Endpoint gate=new();
        int checkedAt; string pendingText="";
        bool speech;
        internal int Suppressed;
        // Tells the step log about sound that never became a sentence.
        internal static Action<string>? Ignored;
        readonly Streaming owner; // Who listens for the reasons can change while it runs.
        bool Speech(bool final){
            if(speech)return true;
            if(recorded.Count<2048 || (!final && recorded.Count-checkedAt<2560))return false;
            checkedAt=recorded.Count;
            return speech=gate.ContainsSpeech(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(recorded));
        }
        // What the live reader had by when, in samples of this sentence.
        readonly System.Collections.Generic.List<(int At,string Words)> heard=new();
        // A short loud stop may be surrounded by a quieter voice. The decoder
        // can report a correction up to 500 ms after the acoustic cut. Apply
        // the same time window to the candidate and its revisions.
        internal static string ForegroundWords(System.Collections.Generic.List<(int At,string Words)> history,
            int start,int end,int loud,string words){
            if(start<8000 && (loud is 0 or >16))return words;
            string before=start>=8000?(history.LastOrDefault(h=>h.At<=start+3200).Words??""):"";
            string After(string text){
                int same=0;
                while(same<before.Length && same<text.Length && before[same]==text[same])same++;
                if(same<text.Length && text[same]!=' ' && same>0)same=text.LastIndexOf(' ',same-1)+1;
                return text[same..].Trim();
            }
            // Never manufacture a stop by cutting off a negation or dictation
            // verb. If the boundary is ambiguous let the full reader decide.
            static bool Scoped(string text)=>Regex.IsMatch(text,
                @"(?i)\b(?:don['’]?t|do not|not|never|non|won['’]?t|can['’]?t|didn['’]?t|type|dictate|insert|say|search for|how (?:do|can) i)\s+(?:stop|cancel)\b");
            string current=After(words);
            if(Scoped(words))return current!=words && StopRequest.Is(current)?"":current;
            if(loud is 0 or >16)return current;
            var lastInRange=history.LastOrDefault(h=>h.At>=start+3200 && h.At<=end+8000);
            if(lastInRange.Words==null || Scoped(lastInRange.Words))return current;
            string candidate=After(lastInRange.Words);
            if(!candidate.EndsWith("stop",StringComparison.OrdinalIgnoreCase) ||
               !StopRequest.Is(candidate))return current;
            return "STOP";
        }
        public void Push(float[] buffer)
        {
            recorded.AddRange(buffer);
            bool mine=WatchPause(buffer);
            if(half)calm=quiet==0?0:calm+buffer.Length;
            // The person goes on, so an end that was seen in the softer voice before them doesn't count.
            if(mine && near.Behind && quiet==0)endpoint=-1;
            if(recorded.Count>16000*28){recorded.RemoveRange(0,16000);for(int i=0;i<heard.Count;i++)heard[i]=(heard[i].At-16000,heard[i].Words);}
            stream.AcceptWaveform(16000,near.Quieted(buffer,mine));
            while(decoder.IsReady(stream))
            {
                try{decoder.Decode(stream);}
                catch(System.Runtime.InteropServices.SEHException ex){throw new SpeechModelException(ex);}
                string words=decoder.GetResult(stream).Text.Trim();
                if(words!="")pendingText=words;
                if(words!="" && last!=words && Speech(false)){
                    last=words;endpoint=-1;heard.Add((recorded.Count,words));Tell(words,false,recorded.Count>=14400 && PartialVoice?.Invoke()==true?recorded.TakeLast(32000).ToArray():Array.Empty<float>());
                }
                if(decoder.IsEndpoint(stream) && endpoint<0)endpoint=recorded.Count;
            }
            if(!half && owner.Exact.Shown!=null && voiced>=2400 && Speech(false))owner.Exact.Hear(recorded,quiet==0,near.Mine);
            // Nothing was read live, but somebody spoke. Let the careful reader have it after a normal pause.
            if(endpoint<0 && pendingText=="" && voiced>=3072 && quiet>=12800 && recorded.Count>=8000)endpoint=recorded.Count;
            // Behind the person somebody talks on, so the live reader never hears the end.
            if(endpoint<0 && near.Behind && last!="" && quiet>=8000)endpoint=recorded.Count;
            // The half sentence is over, and what comes next is whole again.
            bool rested=half && calm>=Rest;
            if(rested && endpoint<0)endpoint=recorded.Count;
            if(endpoint<0)return;
            // The live reader also calls an end after a stretch without words. One that comes just before or inside
            // a short word must not close it early: without live words, wait as long as the careful reader needs.
            bool unread=pendingText=="" && voiced>=1536;
            int gap=unread?8000:Gap(last);
            if(probability is {IsCompletedSuccessfully:true} && probability.Result<.5f &&
               last.Split(' ').Length>1 && !Regex.IsMatch(last,@"(?i)^(stop|cancel|quiet|wait|hold on)\b"))
                gap=Math.Max(gap,probability.Result<.25f ? 19200 : 14560);
            // Soft ends of words drown in the other voice, so a pause seems to begin sooner than it does.
            if(near.Behind)gap+=2400;
            bool silent=quiet>=gap;
            bool noiseTimeout=recorded.Count-endpoint>=(unread?32000:16000);
            if(!silent && !noiseTimeout && !rested && recorded.Count<24*16000)return;
            var said=near.Mine(recorded.ToArray());
            // The end may be cut off, because it was another voice.
            if(near.CutAfter>0)Interlocked.Add(ref soundEnd,-(recorded.Count-near.CutAfter)/16);
            pendingText=ForegroundWords(heard,near.CutBefore,near.CutAfter,near.Loud,pendingText);
            if(said.Length==0){Suppressed++;pause?.Invoke(null);Ignored?.Invoke("feed softer voice only");}
            else if(!Speech(true)){
                Suppressed++;pause?.Invoke(null);
                if(voiced>=3072)Ignored?.Invoke($"feed not speech voiced={voiced/16}ms "+StepLog.Level(recorded.ToArray()));
                // Words that only one reader found in a sound that isn't speech. Single ones are common in noise.
                if(!half && pendingText.Contains(' '))owner.Lost?.Invoke(HearReason.NotSpeech,pendingText);
            }
            else if(pendingText!="")Tell(pendingText,true,said);
            else if(voiced>=3072 && recorded.Count>=8000 && quiet>=Missed){
                // A missed short utterance gets a second chance via offline ASR.
                Tell("",true,said);
            }
            else{
                if(!half && voiced>=1536)owner.Lost?.Invoke(HearReason.TooShort,"");
                Ignored?.Invoke($"feed too short voiced={voiced/16}ms quiet={quiet/16}ms length={recorded.Count/16}ms "+StepLog.Level(recorded.ToArray()));
            }
            owner.Exact.End();
            // In a noisy room it never gets quiet, but a second or more without a new word is a pause as well.
            if(rested || noiseTimeout)half=false;
            // Nobody spoke yet, but a soft first sound may already be in here. Keep the last 0.3 s for the next sentence.
            // Without live words the wait can also run out in the middle of a word. That word starts the next sentence.
            int keep=quiet<3200 && pendingText=="" && voiced>0?Math.Min(16000,recorded.Count):voiced==0 || !speech && pendingText=="" && quiet==0?Math.Min(4800,recorded.Count):0;
            recorded.RemoveRange(0,recorded.Count-keep);
            if(keep<=4800)near.End(speech && said.Length>0);
            speech=false;checkedAt=0;heard.Clear();pendingText="";probability=null;decoder.Reset(stream);last="";pending=false;quiet=0;endpoint=-1;voiced=keep>4800?Math.Min(voiced,keep):0;

        }
        // Sound was left out, so what comes now may be the end of a sentence whose "don't" is gone. Until somebody
        // pauses, it is only good for a stop. A pause inside a sentence is shorter than this.
        const int Rest=12800;
        bool half;int calm;
        void Tell(string words,bool final,float[] samples){
            Half=half;
            try{update(words,final,samples);}finally{Half=false;}
        }
        /// <summary>Sound is missing from here. The unfinished sentence goes, so two halves never become one.</summary>
        internal void Restart()
        {
            pause?.Invoke(null);owner.Exact.End();recorded.Clear();
            // A new stream, because the old one still holds sound from before the gap.
            stream.Dispose();stream=decoder.CreateStream();half=true;calm=0;
            speech=false;checkedAt=0;heard.Clear();pendingText="";probability=null;last="";pending=false;quiet=0;endpoint=-1;voiced=0;near.End(false);
        }
        public void Dispose(){stream.Dispose();gate.Dispose();}
    }
    public Task Listen(Voice voice,Action<string,bool,float[]> callback,Action<float> meter,CancellationToken token,Action<float[]?>? pause=null)=>
        Listen(Task.FromResult(this),voice,callback,meter,token,pause);
    // The microphone opens while the speech model is still loading. What is said meanwhile waits
    // in the queue and is read as soon as the model is ready.
    // How long the sound now being read has waited, in milliseconds.
    internal static volatile int Late;
    /// <summary>When the last sound of the sentence came from the microphone. For use inside the callbacks of Listen.</summary>
    internal static long SoundEnd=>Interlocked.Read(ref soundEnd);
    static long soundEnd;
    // The words now given out follow a gap in the sound and may be half a sentence. They may only stop something.
    internal static volatile bool Half;
    internal static async Task Listen(Task<Streaming> load,Voice voice,Action<string,bool,float[]> callback,Action<float> meter,CancellationToken token,Action<float[]?>? pause=null,Action? ready=null)
    {
        var route=voice.CaptureRoute();
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(token,route.Token);
        var ct=lifetime.Token;
        int index=route.Resolve();
        bool opened=false;
        try
        {
            try { await CaptureStream(true).ConfigureAwait(false); }
            catch(NAudio.MmException ex) when(!opened && (int)ex.Result==32 && !ct.IsCancellationRequested)
            {
                // Only an unsupported format may select the alternative format.
                await CaptureStream(false).ConfigureAwait(false);
            }
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested && !route.Current())
        {
            throw new IOException("Microphone selection changed.");
        }

        async Task CaptureStream(bool stereo)
        {
            var converter=stereo?new Input48():null;
            string deviceName="Windows default";
            if(index>=0){try{deviceName=WaveInEvent.GetCapabilities(index).ProductName;}catch(NAudio.MmException){deviceName="Selected microphone";}}
            var engine=load.IsCompletedSuccessfully?load.Result:null;
            var health=new MicHealth(deviceName,stereo?48000:16000,engine?.Dropped??0);
            using var mic=new WaveInEvent{DeviceNumber=index,WaveFormat=stereo?new WaveFormat(48000,16,2):new WaveFormat(16000,16,1),BufferMilliseconds=SpeechBacklog.PacketMs,
                // Windows keeps recording into these when a busy PC delays the callback. Five held only 160 ms.
                NumberOfBuffers=32};
            // A missing packet invalidates this utterance; never concatenate audio across a gap. After dropped
            // sound the feed begins a new sentence.
            var queue=new SpeechBacklog();
            var order=new PacketOrder(mic.NumberOfBuffers);
            var clean=new MicrophoneFilter(voice.OutputReference);
            var loudness=engine?.Level is {} known && known.Device==deviceName?known:AutoLevel.For(deviceName);
            var stopped=new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var callbacks=new object();
            bool retired=false,started=false;
            Exception? failure=null;
            var captureFailed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            long lastPacket=0;
            void Fail(Exception error)
            {
                if(Interlocked.CompareExchange(ref failure,error,null)==null){
                    captureFailed.TrySetResult();
                    queue.End(error);
                }
            }
            void RequireCurrent()
            {
                ct.ThrowIfCancellationRequested();
                if(!route.Current())throw new IOException("Microphone selection changed.");
                if(Volatile.Read(ref failure) is Exception error)throw new IOException("Continuous microphone capture failed: "+error.Message,error);
            }
            void CheckDevice()
            {
                RequireCurrent();
                if(route.Resolve()!=index)throw new IOException("Selected microphone moved or disconnected.");
                RequireCurrent();
            }
            mic.DataAvailable+=(_,e)=>{
                lock(callbacks)
                {
                    if(retired || ct.IsCancellationRequested || !route.Current() || Volatile.Read(ref failure)!=null)return;
                    try
                    {
                        if(e.BytesRecorded<0 || e.BytesRecorded>e.Buffer.Length || e.BytesRecorded%(stereo?4:2)!=0)
                            throw new IOException("Invalid microphone packet.");
                        if(e.BytesRecorded==0)return;
                        Interlocked.Exchange(ref lastPacket,Environment.TickCount64);
                        foreach(var (bytes,count) in order.Take(e.Buffer,e.BytesRecorded,Environment.TickCount64))Packet(bytes,count);
                    }
                    catch(Exception error){Fail(error);}
                }
            };
            void Packet(byte[] bytes,int count)
            {
                if(health.TooLoud(bytes.AsSpan(0,count),Environment.TickCount64))Volatile.Read(ref engine)?.TooLoud?.Invoke();
                float gain=Math.Clamp(voice.Gain,.25f,4f);
                float[] block=converter?.Convert(bytes.AsSpan(0,count),gain)??new float[count/2];
                if(converter==null)
                {
                    float scale=gain/32768f;
                    for(int i=0;i<block.Length;i++)block[i]=Math.Clamp(BitConverter.ToInt16(bytes,i*2)*scale,-1,1);
                }
                if(block.Length==0)return;
                if(!health.Observe(block,Environment.TickCount64))
                    throw new IOException("Microphone audio was interrupted.");
                var current=Volatile.Read(ref engine);
                current?.Observe?.Invoke(block);
                queue.Add(block,voice.OutputReference.Position);
            }
            mic.RecordingStopped+=(_,e)=>{
                lock(callbacks)
                {
                    if(!retired && !ct.IsCancellationRequested)
                        Fail(e.Exception??new IOException("Microphone disconnected. Check Audio devices."));
                    stopped.TrySetResult(e.Exception);
                }
            };
            long startTime=Environment.TickCount64, nextCheck=startTime;
            using var watchdog=new Timer(_=>{
                if(ct.IsCancellationRequested)return;
                long last=Interlocked.Read(ref lastPacket);
                if(Environment.TickCount64-(last==0?startTime:last)>=3000)
                    Fail(new IOException(last==0?"No microphone packets received.":"Microphone stopped sending audio."));
            },null,3000,250);
            try
            {
                CheckDevice();
                health.Start(Environment.TickCount64);
                mic.StartRecording();started=opened=true;
                CheckDevice();
                // A failed microphone must retire even when the shared model never finishes loading.
                // Cancel only this wait, leaving the model available to other listeners.
                if(!load.IsCompleted){
                    try{await Task.WhenAny(load,captureFailed.Task).WaitAsync(ct).ConfigureAwait(false);}
                    finally{captureFailed.TrySetResult();} // Release the losing registration on cancellation.
                    CheckDevice();
                }
                var reader=await load.WaitAsync(ct).ConfigureAwait(false);
                RequireCurrent();
                Volatile.Write(ref engine,reader);
                using var feed=new Feed(reader,(words,final,samples)=>{
                    RequireCurrent();
                    if(final)CheckDevice();
                    callback(words,final,samples);
                },pause==null?null:samples=>{
                    RequireCurrent();
                    pause(samples);
                });
                reader.Level=loudness;reader.Health=health;reader.CaptureRate=mic.WaveFormat.SampleRate;
                ready?.Invoke();
                bool behind=false;
                await queue.Read((pcm,at)=>
                {
                    RequireCurrent();
                    long now=Environment.TickCount64;
                    queue.Pace(now);
                    int waiting=queue.Waiting*SpeechBacklog.PacketMs,gone=queue.TakeDropped()*SpeechBacklog.PacketMs;
                    if(gone>0){
                        // The packet in hand is from before the gap too.
                        Interlocked.Increment(ref reader.Dropped);feed.Restart();
                        behind=true;reader.Lag?.Invoke(waiting,gone);return;
                    }
                    if(!behind && waiting>3000){behind=true;reader.Lag?.Invoke(waiting,0);}
                    else if(behind && waiting<1000){behind=false;reader.Lag?.Invoke(waiting,0);}
                    if(now>=nextCheck){CheckDevice();nextCheck=now+250;}
                    loudness.Apply(pcm,at!=0);
                    var rms=clean.Process(pcm,at);
                    meter(Math.Clamp(MathF.Sqrt(MathF.Max(0,rms-.001f)*4.5f),0,1));
                    RequireCurrent();
                    Late=queue.Waiting*SpeechBacklog.PacketMs;
                    Interlocked.Exchange(ref soundEnd,queue.Came);
                    feed.Behind=queue.Behind;
                    feed.Push(pcm);
                },ct).ConfigureAwait(false);
                RequireCurrent();
                throw new IOException("Microphone disconnected. Check Audio devices.");
            }
            finally
            {
                lock(callbacks)retired=true;
                if(Volatile.Read(ref engine) is {} used)used.Health=null;
                try
                {
                    if(started)
                    {
                        mic.StopRecording();
                        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
                    }
                }
                finally{voice.OutputReference.Clear();}
            }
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
        int low=Math.Max(0,begin),high=Math.Min(reference.Length-mic.Length,end);
        int? fast=WideCorrelation.Find(mic,reference,energy,power,low,high,threshold);
        int selected=fast??-1;
        if(fast is int candidate && candidate>=0){
            float corr=Dot(mic,reference,candidate);
            if(corr*corr<=(energy[candidate+mic.Length]-energy[candidate])*best)fast=null;
        }
        if(fast==null){
            selected=-1;
            for(int j=low;j<=high;j++){
                float norm=energy[j+mic.Length]-energy[j];
                if(norm<.000005f*mic.Length)continue;
                float corr=Dot(mic,reference,j);
                if(corr*corr<=norm*best)continue;
                best=corr*corr/norm;selected=j;
            }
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
