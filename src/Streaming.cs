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

internal sealed class Streaming : IDisposable
{
    internal Action<float[]>? Observe;
    internal Action? Hushed;    // "Shhh" was heard while GODVIEW talked.
    internal int Dropped;
    internal volatile MicHealth? Health;
    /// <summary>The microphone is set so high that the tops of the sound are cut off. At most once in ten minutes.</summary>
    internal readonly ExactWords Exact=new(Voice.ReadSoFar);
    internal Action? TooLoud;
    /// <summary>The microphone is set so low that no words are left in the sound. With its name.</summary>
    internal Action<string>? TooSoft;
    /// <summary>Reading is more than three seconds behind, had to leave sound out, or has caught up again. Milliseconds waiting and left out. Runs on the reading thread.</summary>
    internal Action<int,int>? Lag;
    internal AutoLevel? Level;
    /// <summary>Says why a sound was dropped before it became a request, with any words read from it. Runs on the reading thread.</summary>
    internal Action<HearReason,string>? Lost;
    internal int CaptureRate {get;private set;}
    /// <summary>The sound of a pause whose careful reading is a whole list of presses for the window in front. See KnownTurn.</summary>
    internal volatile float[]? WholeList;
    internal static Func<bool>? PartialVoice;
    // Another app plays sound right now.
    internal static Func<bool>? Playing;
    internal readonly OnlineRecognizer decoder;
    /// <summary>The better, slower reader, for a short sound that was no clear order.</summary>
    static Task<string> Reread(float[] sound)=>Task.Run(()=>Voice.FinalSpeech(sound,default));
    /// <summary>While this says yes, a short order is read the moment the voice falls quiet, and goes to QuickSaid.</summary>
    internal Func<bool>? QuickOn;internal Action<string>? QuickSaid;
    /// <summary>Hears a stop over a TV or another voice in the room.</summary>
    internal RoomStop? OverRoom;
    internal Func<float[],Task<float>>? Completion;
    public Streaming()
    {
        var cfg=new OnlineRecognizerConfig();
        string FileAt(string n)=>ModelStore.VoiceAsset(Path.Combine("stream",n));
        cfg.ModelConfig.Transducer.Encoder=FileAt("encoder.int8.onnx");
        cfg.ModelConfig.Transducer.Decoder=FileAt("decoder.int8.onnx");
        string joiner=FileAt("joiner.int8.onnx");
        if(!File.Exists(joiner))joiner=FileAt("joiner.onnx");
        cfg.ModelConfig.Transducer.Joiner=joiner;
        cfg.ModelConfig.Tokens=FileAt("tokens.txt");
        foreach(string path in new[]{cfg.ModelConfig.Transducer.Encoder,cfg.ModelConfig.Transducer.Decoder,
            cfg.ModelConfig.Transducer.Joiner,cfg.ModelConfig.Tokens})
            if(!File.Exists(path))throw new FileNotFoundException("Live speech models are not installed. Open Audio settings and install speech models.",path);
        cfg.ModelConfig.ModelType=ReaderKind.Of(cfg.ModelConfig.Transducer.Encoder);
        cfg.ModelConfig.NumThreads=1; // 19 ms for 0.32 s of sound. More threads are no faster, and they take the processor from the careful reader.
        cfg.EnableEndpoint=1;
        cfg.Rule1MinTrailingSilence=2.2f;
        cfg.Rule2MinTrailingSilence=.43f;
        cfg.Rule3MinUtteranceLength=24;
        decoder=new OnlineRecognizer(cfg);
    }

    public sealed class Feed : IDisposable
    {
        readonly OnlineRecognizer decoder;
        QuickWord? quick;NearestVoice? nearest;
        OnlineStream stream;
        readonly Action<string,bool,float[]> update;
        readonly System.Collections.Generic.List<float> recorded=new();
        string last="";
        readonly Action<float[]?>? pause;
        /// <summary>Reading is catching up. The early second reading waits, because it needs the same processor.</summary>
        internal bool Behind;
        // Stops that were heard beside the usual reading. The sentence they are in can stay open for long, over music.
        int beside;int Stops=>(owner.OverRoom?.Heard??0)+beside;
        internal void StoppedBeside()=>beside++;
        /// <summary>This PC's own sound was just taken out of the microphone.</summary>
        internal bool Removing{set=>near.Removing=value;}
        int quiet, endpoint=-1, voiced;bool pending;float[]? asked;
        readonly Func<float[],Task<float>>? completion;
        Task<float>? probability;
        // The list that the live reader heard go on.
        float[]? open;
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
        // While somebody dictates, the pieces are read together again later. So a piece may end in the middle of a sentence,
        // but never in the middle of a word: the longer it gets, the shorter a pause is enough.
        int Piece(string words)=>recorded.Count<14*16000?words.Split(' ').Length>=9?9600:5120:recorded.Count<20*16000?3200:1600;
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
                if(pending){pending=false;asked=null;probability=null;pause?.Invoke(null);}
            }else{
                quiet+=block.Length;
                if(!half && !Dictating && (pause!=null || completion!=null) && !pending && !Behind && quiet>=2240 && last!="" && recorded.Count>=6400){
                    pending=true;
                    var buffer=near.Mine(recorded.ToArray());
                    if(buffer.Length>=6400){asked=buffer;probability=completion?.Invoke(buffer);pause?.Invoke(buffer);}
                }
            }
            Watched?.Invoke(voiced,quiet);
            // Behind another voice a short stop has its own listener.
            if(owner.OverRoom is {} over){if(Behind)over.Forget();else over.Push(block,rms,near.Behind,owner.Level is {Sure:true} level?level.Usual:near.Voice);}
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
        int talkAt;bool talking;
        bool StillTalking(){
            if(recorded.Count-talkAt>=8000 || talkAt==0){
                talkAt=recorded.Count;
                talking=gate.ContainsSpeech(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(recorded)[^Math.Min(32000,recorded.Count)..]);
            }
            return talking;
        }
        bool Speech(bool final){
            if(speech)return true;
            if(recorded.Count<2048 || (!final && recorded.Count-checkedAt<2560))return false;
            checkedAt=recorded.Count;
            return speech=gate.ContainsSpeech(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(recorded));
        }
        // What the live reader had by when, in samples of this sentence.
        readonly System.Collections.Generic.List<(int At,string Words)> heard=new();
        // The live words without those from before the person began. They belong to the softer voice.
        string After(int start,string words){
            string before=heard.LastOrDefault(h=>h.At<=start+3200).Words??"";
            // The last word may have changed since. The reader writes a word only after hearing it.
            int same=0;while(same<before.Length && same<words.Length && before[same]==words[same])same++;
            if(same<words.Length && words[same]!=' ' && same>0)same=words.LastIndexOf(' ',Math.Max(0,same-1))+1;
            return words[same..].Trim();
        }
        // One short, loud "stop" over another voice. The careful reader often misses a single word there, and a
        // needless stop does less harm than a missed one. A "stop" that only the softer voice says is never this.
        bool LoudStop(){
            if(near.Loud is 0 or >16)return false; // Half a second. "Don't stop" and "stop the music" are read as usual.
            const string stop=@"(?i)(?<!\b(?:don'?t|do not|not|never|non|won'?t|can'?t|didn'?t) )\bstop";
            int at=heard.FindIndex(h=>h.At>=near.CutBefore+3200 && h.At<=near.CutAfter+8000 &&
                System.Text.RegularExpressions.Regex.IsMatch(h.Words,stop+"$"));
            // "Stop the music": the person's own next words came before their loud part was over.
            return at>=0 && !heard.Skip(at+1).Any(h=>h.At<=near.CutAfter &&
                System.Text.RegularExpressions.Regex.IsMatch(h.Words,stop+@" (?!(?:it|now|please|that|this)\b)"));
        }
        // Asked once for each pause, as soon as the careful reader has read it.
        float[]? weighed;float likely;
        bool WholeRequest(float[] sound,float sure){
            if(Careful is not {} read || !ReferenceEquals(read.Sound,sound))return false;
            if(!ReferenceEquals(weighed,sound)){weighed=sound;likely=SoonDone.After(read.Text,owner.OneApp);}
            return sure>=likely;
        }
        public void Push(float[] buffer)
        {
            pushed=Environment.TickCount64; // Reading takes time of its own.
            recorded.AddRange(buffer);
            if(owner.QuickOn?.Invoke()!=true){quick=null;nearest?.Dispose();nearest=null;}
            else foreach(string order in (quick??=new(owner.decoder,Reread,(nearest=new()).Clean)).Push(buffer))owner.QuickSaid?.Invoke(order);
            bool mine=WatchPause(buffer);
            if(half)calm=quiet==0?0:calm+buffer.Length;
            // The person goes on, so an end that was seen in the softer voice before them doesn't count.
            if(mine && near.Behind && quiet==0)endpoint=-1;
            if(recorded.Count>16000*28){recorded.RemoveRange(0,16000);for(int i=0;i<heard.Count;i++)heard[i]=(heard[i].At-16000,heard[i].Words);}
            stream.AcceptWaveform(16000,near.Quieted(buffer,mine));
            while(decoder.IsReady(stream))
            {
                decoder.Decode(stream);
                string words=decoder.GetResult(stream).Text.Trim();
                if(words!="")pendingText=words;
                if(words!="" && last!=words && Speech(false)){
                    last=words;endpoint=-1;heard.Add((recorded.Count,words));Tell(words,false,recorded.Count>=14400 && PartialVoice?.Invoke()==true?recorded.TakeLast(32000).ToArray():Array.Empty<float>());
                }
                if(decoder.IsEndpoint(stream) && endpoint<0)endpoint=recorded.Count;
            }
            owner.Exact.Live=half?"":last;
            if(!half && owner.Exact.Shown!=null && voiced>=2400 && Speech(false))owner.Exact.Hear(recorded,quiet==0,near.Mine);
            // Nothing was read live, but somebody spoke. Let the careful reader have it after a normal pause.
            if(endpoint<0 && pendingText=="" && voiced>=3072 && quiet>=12800 && recorded.Count>=8000)endpoint=recorded.Count;
            // Behind the person somebody talks on, so the live reader never hears the end.
            if(endpoint<0 && near.Behind && last!="" && quiet>=8000)endpoint=recorded.Count;
            // The half sentence is over, and what comes next is whole again.
            bool rested=half && calm>=Rest;
            if(rested && endpoint<0)endpoint=recorded.Count;
            // The careful reader and Smart Turn have a whole, harmless request, and it has been quiet since.
            bool soon=!Dictating && !half && !near.Behind && pending && asked!=null && quiet>=SoonDone.Rest && probability is {IsCompletedSuccessfully:true} sure && WholeRequest(asked,sure.Result);
            if(soon && endpoint<0)endpoint=recorded.Count;
            if(Dictating && endpoint<0 && last!="" && quiet>=Piece(last))endpoint=recorded.Count;
            // The person named every button, and the careful reader has all of it. The usual wait is for a sentence that
            // may go on. A list may go on too, and then what comes next is added to it.
            bool whole=!Dictating && !half && !near.Behind && quiet>=ListGap && asked!=null && !ReferenceEquals(open,asked) && ReferenceEquals(owner.WholeList,asked);
            // "Click File, then": the careful reader leaves out a last "then", and the live one hears it.
            if(whole && !Finish()){whole=false;open=asked;}
            if(whole && endpoint<0)endpoint=recorded.Count;
            if(endpoint<0)return;
            // The live reader also calls an end after a stretch without words. One that comes just before or inside
            // a short word must not close it early: without live words, wait as long as the careful reader needs.
            bool unread=pendingText=="" && voiced>=1536;
            int gap=unread?8000:Gap(last);
            // The careful reader has often read this pause by now. The live reader mishears short beginnings, above all over a video.
            string known=pending && asked!=null && Careful is {} read && ReferenceEquals(read.Sound,asked)?read.Text:last;
            gap=Math.Max(gap,StillOpen.Wait(known));
            // Over another voice the live words can be the better ones, when they got as far as the careful reader.
            if(near.Behind && HeardRequest.SameEnd(known,last))gap=Math.Max(gap,StillOpen.Wait(last));
            if(probability is {IsCompletedSuccessfully:true} && probability.Result<.5f &&
               last.Split(' ').Length>1 && !Regex.IsMatch(last,@"(?i)^(stop|cancel|quiet|wait|hold on)\b"))
                gap=Math.Max(gap,probability.Result<.25f ? 19200 : 14560);
            if(Dictating && !unread)gap=Piece(last);
            // Soft ends of words drown in the other voice, so a pause seems to begin sooner than it does.
            if(near.Behind)gap+=2400;
            bool silent=whole || quiet>=gap;
            bool noiseTimeout=recorded.Count-endpoint>=(unread?32000:Math.Max(16000,gap));
            if(!silent && !noiseTimeout && !rested && !soon && recorded.Count<24*16000)return;
            // Speech can be too soft for the live reader to catch a single word. Then it isn't cut while somebody still talks.
            if(unread && !silent && !rested && !soon && recorded.Count<15*16000 && StillTalking())return;
            var said=near.Mine(recorded.ToArray());near.Note(said);
            // The end may be cut off, because it was another voice.
            if(near.CutAfter>0)Interlocked.Add(ref soundEnd,-(recorded.Count-near.CutAfter)/16);
            if(LoudStop())pendingText="STOP";
            else if(near.CutBefore>=8000)pendingText=After(near.CutBefore,pendingText);
            if(said.Length==0){Suppressed++;pause?.Invoke(null);Ignored?.Invoke("feed softer voice only");}
            else if(!Speech(true)){
                Suppressed++;pause?.Invoke(null);
                if(voiced>=3072)Ignored?.Invoke($"feed not speech voiced={voiced/16}ms "+StepLog.Level(recorded.ToArray()));
                // Words that only one reader found in a sound that isn't speech. Single ones are common in noise.
                if(!half && pendingText.Contains(' '))owner.Lost?.Invoke(HearReason.NotSpeech,pendingText);
            }
            else if(pendingText!=""){quick?.Ended(pendingText);Tell(pendingText,true,said);}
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
            // It ended soon after the last word. A soft first sound of the next one, as in "stop", may be in the newest 0.2 s.
            if(soon || whole)keep=Math.Max(keep,Math.Min(3200,recorded.Count));
            recorded.RemoveRange(0,recorded.Count-keep);
            if(keep<=4800)near.End(speech && said.Length>0);
            // The live reader may still have the last word before it. It must not begin the next sentence.
            if(soon || whole){stream.Dispose();stream=decoder.CreateStream();stream.AcceptWaveform(16000,recorded.ToArray());}else decoder.Reset(stream);
            speech=false;checkedAt=talkAt=0;heard.Clear();stops=Stops;pendingText="";probability=null;last="";pending=false;asked=null;quiet=0;endpoint=-1;voiced=keep>4800?Math.Min(voiced,keep):0;

        }
        const int ListGap=8960;
        // The live reader is a few words behind. Silence brings out the last ones.
        bool Finish()
        {
            stream.AcceptWaveform(16000,new float[9600]);
            while(decoder.IsReady(stream))decoder.Decode(stream);
            if(decoder.GetResult(stream).Text.Trim() is {Length:>0} words)pendingText=words;
            return !Regex.IsMatch(pendingText,@"(?i)\b(?:and|then|than|after that|also|next|but|or|not|don'?t|no|the|my|click|press|open|tap|select|choose|pick|on|to|uh|um)$");
        }
        // Sound was left out, so what comes now may be the end of a sentence whose "don't" is gone. Until somebody
        // pauses, it is only good for a stop. A pause inside a sentence is shorter than this.
        const int Rest=12800;
        bool half;int calm;
        int stops; // Stops heard over the room before this sentence.
        long pushed;
        void Tell(string words,bool final,float[] samples){
            Half=half;Stopped=final && Stops!=stops;Began=pushed-Late-(recorded.Count-(samples.Length>0 && final?near.CutBefore:0))/16;
            try{update(words,final,samples);}finally{Half=Stopped=false;}
        }
        /// <summary>Sound is missing from here. The unfinished sentence goes, so two halves never become one.</summary>
        internal void Restart()
        {
            pause?.Invoke(null);owner.Exact.End();owner.OverRoom?.Forget();recorded.Clear();
            // A new stream, because the old one still holds sound from before the gap.
            stream.Dispose();stream=decoder.CreateStream();half=true;calm=0;
            speech=false;checkedAt=talkAt=0;heard.Clear();stops=Stops;pendingText="";probability=null;last="";pending=false;asked=null;quiet=0;endpoint=-1;voiced=0;near.End(false);
        }
        public void Dispose(){stream.Dispose();gate.Dispose();nearest?.Dispose();}
    }
    public Task Listen(Voice voice,Action<string,bool,float[]> callback,Action<float> meter,CancellationToken token,Action<float[]?>? pause=null)=>
        Listen(Task.FromResult(this),voice,callback,meter,token,pause);
    // The microphone opens while the speech model is still loading. What is said meanwhile waits
    // in the queue and is read as soon as the model is ready.
    // What the careful reader made of the sound before the current pause.
    internal static volatile Reading? Careful;internal sealed record Reading(float[] Sound,string Text);
    // Says whether exactly one app or website has this name.
    internal Func<string,bool> OneApp=_=>false;
    // How long the sound now being read has waited, in milliseconds.
    internal static volatile int Late;
    /// <summary>When the last sound of the sentence came from the microphone. For use inside the callbacks of Listen.</summary>
    internal static long SoundEnd=>Interlocked.Read(ref soundEnd);
    static long soundEnd;
    // When the first sample of the words now given out was heard, in TickCount64. Only for the one who takes them.
    internal static long Began;
    // What the careful reader made of the sound before the current pause.
    // The words now given out follow a gap in the sound and may be half a sentence. They may only stop something.
    internal static volatile bool Half;
    // The sentence now given out holds the stop that was already heard over the room.
    internal static volatile bool Stopped;
    // What is said goes into a text box.
    internal static volatile bool Dictating;
    // Whether Windows has the microphone turned down. It can change at any moment.
    internal static Func<bool> SetLow=()=>true;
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
            loudness.SetLow=SetLow();long nextLevel=Environment.TickCount64+5000;Task level=Task.CompletedTask;
            // Everything this PC plays is known here, so it can be taken out of the microphone.
            bool removes=voice.RemovePcSound;
            var room=removes?new RoomSound():null;using var speakers=room==null?null:new Loudspeakers(room);
            var echo=room==null?null:new EchoGuard(voice.OutputReference,room,()=>speakers!.Working,()=>speakers!.Turns);
            var hush=new HushEar();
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
                MicLevel.Mine.Offer(bytes,count,gain);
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
                if(current!=null && health.TooSoft(block,gain,Environment.TickCount64))current.TooSoft?.Invoke(index<0?"":deviceName);
                current?.Observe?.Invoke(block);
                queue.Add(block,voice.OutputReference.Position,removes?RoomSound.Moment:0);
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
                using var ear=echo==null?null:new StopEar(reader.decoder);var once=new StopEar.Once();
                using var feed=new Feed(reader,(words,final,samples)=>{
                    RequireCurrent();
                    if(ear!=null && !once.Main(words,final,Environment.TickCount64))return;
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
                    // One at a time: Windows' sound service can hang.
                    if(now>=nextLevel && level.IsCompleted){nextLevel=now+5000;level=Task.Run(()=>loudness.SetLow=SetLow());}
                    // Before anything looks at the loudness. Without it, the filter removes echo by itself.
                    bool removed=echo?.Process(pcm,new(at,queue.Time))==true;
                    loudness.Apply(pcm,at!=0 || echo?.Playing==true);
                    var rms=clean.Process(pcm,removed?0:at);
                    meter(Math.Clamp(MathF.Sqrt(MathF.Max(0,rms-.001f)*4.5f),0,1));
                    RequireCurrent();
                    Late=queue.Waiting*SpeechBacklog.PacketMs;
                    Interlocked.Exchange(ref soundEnd,queue.Came);
                    if(hush.Push(pcm,at!=0))reader.Hushed?.Invoke();
                    feed.Removing=removed && echo!.Playing;feed.Behind=queue.Behind;
                    feed.Push(pcm);
                    // A second listener knows only "stop", from sound in which nothing was turned down.
                    if(ear!=null && !queue.Behind && ear.Push(echo!.Open,echo.Played,echo.Playing) is {} && once.Ear(Environment.TickCount64)){
                        feed.StoppedBeside();StopEar.Said?.Invoke();
                    }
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
    public void Dispose(){OverRoom?.Dispose();decoder.Dispose();}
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


