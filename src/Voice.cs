using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using SherpaOnnx;
using Whisper.net;

namespace DrewOrbit;

/// <summary>Single-owner microphone and speaker. No audio files, network calls or idle recording.</summary>
public sealed class Voice : IDisposable
{
    const int Rate = 16000;
    internal readonly PlaybackReference OutputReference = new();
    internal bool RecentOutput => OutputReference.Recent;
    static string AssetPath(string relative)=>ModelStore.VoiceAsset(relative);
    readonly CancellationTokenSource shutdown = new();
    readonly SemaphoreSlim audio = new(1, 1);
    // One native processor at a time per Voice. Never wait on the UI thread at shutdown.
    readonly SemaphoreSlim whisperGate=new(1,1);
    int closing;
    internal Task WhisperClosed {get; private set;}=Task.CompletedTask;
    internal string Language="en";
    internal string WhisperModel="default";
    internal static bool SupportsWhisperModel(string id) => id is "tiny.en" or "tiny" or "base.en" or "base" or "small.en" or "small" or "medium.en" or "medium" or "large-v1" or "large-v2" or "large-v3" or "large-v3-turbo";
    readonly Dictionary<string,WhisperFactory> chosenModels=new();
    WhisperFactory ChosenWhisper(string id,string lang)
    {
        if(!SupportsWhisperModel(id)) throw new ArgumentException("Unsupported Whisper model",nameof(id));
        if(id.EndsWith(".en",StringComparison.Ordinal) && lang!="en") throw new InvalidOperationException("English-only model requires English.");
        string path=ModelInstaller.WhisperPath(id);
        if(!ModelInstaller.WhisperPresent(id))
            throw new FileNotFoundException("This Whisper model is missing or incomplete. Open Audio settings and install the selected model.",path);
        if(!chosenModels.TryGetValue(id,out var chosen))
        {
            if(!ModelInstaller.VerifyWhisper(id))throw new InvalidDataException("This Whisper model failed SHA-256 verification. Reinstall it from Audio settings.");
            // Whisper calls are serialized by whisperGate. Retain only the active model
            // rather than accumulating native model weights across settings changes.
            foreach(var previous in chosenModels.Values) previous.Dispose();
            chosenModels.Clear();
            chosenModels[id]=chosen=WhisperFactory.FromPath(path,new WhisperFactoryOptions{UseGpu=false}); // The card has room for one model.
        }
        return chosen;
    }
    internal static readonly string[] Languages="en auto zh de es ru ko fr ja pt tr pl ca nl ar sv it id hi fi vi he uk el ms cs ro da hu ta no th ur hr bg lt la mi ml cy sk te fa lv bn sr az sl kn et mk br eu is hy ne mn bs kk sq sw gl mr pa si km sn yo so af oc ka be tg sd gu am yi lo uz fo ht ps tk nn mt sa lb my bo tl mg as tt haw ln ha ba jw su yue".Split(' ');
    volatile TaskCompletionSource? manual;
    // Lazy<T> caches an initial missing-file exception for the whole session.
    // Serialize native construction and publish only a successful instance.
    sealed class RetryableModel<T>(Func<T> create) where T:class
    {
        readonly object gate=new();
        T? instance;
        internal bool IsValueCreated { get { lock(gate)return instance!=null; } }
        internal T Value { get { lock(gate)return instance??=create(); } }
        /// <summary>The next use loads it again.</summary>
        internal T? Drop(){lock(gate){var old=instance;instance=null;return old;}}
    }
    readonly RetryableModel<OfflineTts> kokoro = new(LoadKokoro);
    static readonly string[] SpeakerNames = [
        "Alloy", "Aoede", "Bella", "Heart", "Jessica", "Kore", "Nicole", "Nova", "River", "Sarah", "Sky",
        "Adam", "Echo", "Eric", "Fenrir", "Liam", "Michael", "Onyx", "Puck", "Santa",
        "Alice", "Emma", "Isabella", "Lily", "Daniel", "Fable", "George", "Lewis"
    ];
    static readonly int[] SpeakerIds = [26,24,25,27,20,21,22,23,11,12,13,14,15,16,17,18,19,0,1,2,3,4,5,6,7,8,9,10];
    internal sealed record PiperVoice(string Name, string File, int Speaker = -1);
    static readonly PiperVoice Classic = new("Piper · UK · Male", "en_GB-northern_english_male-medium.onnx");
    static readonly PiperVoice[] Studio = ReadStudio();
    static readonly Dictionary<string,PiperVoice> PiperChoices = Studio.Append(Classic).ToDictionary(x=>x.Name);
    static PiperVoice[] ReadStudio()
    {
        var voices=new List<PiperVoice>();
        bool Available(string name)=>File.Exists(AssetPath(Path.Combine("studio",name+".onnx"))) &&
            File.Exists(AssetPath(Path.Combine("studio",name+".onnx.json")));
        if(Available("en_GB-cori-high"))
            voices.Add(new("Cori · Studio UK · Female", "studio/en_GB-cori-high.onnx"));
        if(Available("en_US-ljspeech-high"))
            voices.Add(new("LJSpeech · Studio US · Female", "studio/en_US-ljspeech-high.onnx"));
        if(Available("en_US-libritts-high"))
        {
            // Profile numbers are Piper speaker IDs. Keep labels stable across upgrades.
            string[] metadata=[];
            try { metadata=File.ReadAllLines(AssetPath(Path.Combine("studio","profiles.txt"))); }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
            int[] featured=[2,0,6,9];
            foreach(int sid in featured.Concat(Enumerable.Range(0,904).Except(featured)))
            {
                string gender=sid<metadata.Length ? metadata[sid] switch {
                    var f when f==$"{sid} F"=>" · Female",
                    var m when m==$"{sid} M"=>" · Male", _=>""
                } : "";
                string label=featured.Contains(sid)?"Studio English":"English";
                voices.Add(new($"Libri {sid:000} · {label}{gender}","studio/en_US-libritts-high.onnx",sid));
            }
        }
        return voices.ToArray();
    }
    public static string[] Voices { get; } = SpeakerIds.Select(id =>
        $"{SpeakerNames[id]} · {(id >= 20 ? "UK" : "US")} · {(id is >= 11 and <= 19 or >= 24 ? "Male" : "Female")}")
        .Concat(Studio.Select(v=>v.Name)).Append(Classic.Name).Append("Windows · System").ToArray();
    internal static string DefaultVoice=>ModelInstaller.KokoroPresent()?Voices[0]:Voices[^1];
    internal static bool IsVoiceAvailable(string name)
    {
        if(name==Voices[^1])return true;
        if(Voices.Take(SpeakerNames.Length).Contains(name))return ModelInstaller.KokoroPresent();
        return PiperChoices.TryGetValue(name,out var piper)&&File.Exists(AssetPath(piper.File));
    }
    readonly object selectionLock = new();
    string selectedVoice = DefaultVoice;
    // Object identity fences A -> B -> A. CancelAsync never invokes native stop
    // on the settings thread. No token wait handles are allocated here.
    CancellationTokenSource selection = new(), route = new();
    int inputDevice=-1, outputDevice=-1;
    Func<bool,int,int>? resolver;
    void Change<T>(ref T field,T value,bool routing)
    {
        CancellationTokenSource old;
        lock(selectionLock)
        {
            if(EqualityComparer<T>.Default.Equals(field,value))return;
            field=value;
            if(routing){old=route; route=new();}
            else {old=selection; selection=new();}
        }
        _=old.CancelAsync();
    }
    public string Selected
    {
        get { lock(selectionLock) return selectedVoice; }
        set => Change(ref selectedVoice,value,false);
    }
    public int InputDevice
    {
        get { lock(selectionLock) return inputDevice; }
        set => Change(ref inputDevice,value,true);
    }
    public int OutputDevice
    {
        get { lock(selectionLock) return outputDevice; }
        set => Change(ref outputDevice,value,true);
    }
    public Func<bool,int,int>? ResolveDevice
    {
        get { lock(selectionLock) return resolver; }
        set => Change(ref resolver,value,true);
    }
    internal void BindDevices(int input,int output,Func<bool,int,int> lookup)
    {
        CancellationTokenSource old;
        lock(selectionLock)
        {
            inputDevice=input;
            outputDevice=output;
            resolver=lookup;
            old=route;
            route=new();
        }
        _=old.CancelAsync();
    }
    // Bind streaming capture to the same immutable route generation as short capture.
    internal (CancellationToken Token, Func<bool> Current, Func<int> Resolve) CaptureRoute()
    {
        CancellationTokenSource binding;
        Func<bool,int,int>? lookup;
        int input;
        lock(selectionLock) { binding=route; lookup=resolver; input=inputDevice; }
        bool Current() { lock(selectionLock) return binding==route && !shutdown.IsCancellationRequested; }
        int Resolve()
        {
            if(!Current())throw new IOException("Microphone selection changed.");
            int index=lookup?.Invoke(true,input)??input;
            if(!Current())throw new IOException("Microphone selection changed.");
            return index;
        }
        return (binding.Token,Current,Resolve);
    }
    public float Gain { get; set; } = 1f;
    /// <summary>Take what this PC plays out of the microphone. Off: only GODVIEW's own voice, as before.
    /// Off until it has been tried on a real PC with a real voice.</summary>
    internal bool RemovePcSound { get; set; }
    public double Speed { get; set; } = 1.0;
    int loudness=100;
    /// <summary>In percent, for its own voice only. It also changes a sentence that is being spoken.</summary>
    internal int Loudness{get=>Volatile.Read(ref loudness);set=>Volatile.Write(ref loudness,Math.Clamp(value,10,100));}
    public bool SystemVoice { get => Selected == Voices[^1]; set => Selected = value ? Voices[^1] : DefaultVoice; }
    public event Action? Transcribing;
    public void Finish() => manual?.TrySetResult();
    // While a talk key is held, pauses do not end the recording. The length limit still does.
    internal volatile bool Held;
    // Ends only the recording started with this token. An earlier recording that is still
    // being recognized must never be mistaken for it, or the new one would stay open.
    internal bool FinishFor(CancellationToken owner)
    {
        if(manual is not {} take || take.Task.AsyncState is not CancellationToken mine || mine!=owner)return false;
        take.TrySetResult();
        return true;
    }

    internal Func<float[],bool>? AcceptSpeaker;
    public async Task<string> ListenAsync(Action<float> level, CancellationToken token)
    {
        CancellationTokenSource binding;
        Func<bool,int,int>? lookup;
        int input;
        lock(selectionLock) { binding=route;lookup=resolver;input=inputDevice; }
        bool Current() { lock(selectionLock)return binding==route; }
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, shutdown.Token, binding.Token);
        var ct = linked.Token;
        bool held = Held;
        await audio.WaitAsync(ct).ConfigureAwait(false);
        var finish = new TaskCompletionSource(token,TaskCreationOptions.RunContinuationsAsynchronously);
        manual = finish;
        try
        {
            // The talk key was released while this waited its turn. Never open the microphone.
            if(held && !Held)return "";
            return await Task.Run(async () =>
            {
                // A device error must never redirect recording to the default microphone.
                int device;
                for(int attempt=0;;attempt++)
                {
                    ct.ThrowIfCancellationRequested();
                    if(!Current())throw new OperationCanceledException("Capture superseded.");
                    if(finish.Task.IsCompleted)return "";
                    try { device=lookup?.Invoke(true,input)??input; break; }
                    catch(IOException) when(attempt<2) { await Task.Delay(200*(attempt+1),ct); }
                }
                if(!Current())throw new OperationCanceledException("Capture superseded.");
                float[] data = await Capture(level, finish, ct, device, Current);
                if(!Current())throw new OperationCanceledException("Capture superseded.");
                ct.ThrowIfCancellationRequested();
                level(0);
                if (data.Length == 0) return "";
                if(AcceptSpeaker!=null && !AcceptSpeaker(data))throw new InvalidOperationException("That voice didn’t match your profile.");
                Transcribing?.Invoke();
                var result=await Decode(data, ct);
                ct.ThrowIfCancellationRequested();
                if((lookup?.Invoke(true,input)??input)!=device)
                    throw new IOException("Microphone changed during recognition.");
                lock(selectionLock)
                {
                    if(binding!=route)throw new OperationCanceledException("Audio device changed.");
                    return result;
                }
            }, ct).ConfigureAwait(false);
        }
        finally { manual = null; audio.Release(); }
    }

    // Compute a speech boundary over short overlapping windows. This rejects keyboard taps,
    // allows brief natural pauses, and retains the start of speech before detection.
    internal sealed class Endpoint : IDisposable
    {
        readonly WhisperVadFactory vad;
        readonly WhisperVadProcessor detector;
        readonly float[] samples = new float[Rate * 30];
        int count, next = Rate / 5, first = -1, last;
        internal bool Full => count == samples.Length;
        public Endpoint()
        {
            string model=AssetPath("ggml-silero-v6.2.0.bin");
            if(!ModelInstaller.VerifyVad())throw new FileNotFoundException("The verified Silero speech gate is missing or damaged. Open Audio settings and install speech models.",model);
            try{vad=WhisperVadFactory.FromPath(model);}
            catch(Exception error) when(error is IOException or InvalidDataException or ArgumentException)
            {throw new InvalidDataException("The local speech gate could not load its verified VAD model. Reinstall speech models in Audio settings.",error);}
            detector = vad.CreateBuilder().WithThreads(1).WithUseGpu(false)
                .WithMinSpeechDuration(TimeSpan.FromMilliseconds(110))
                .WithThreshold(.41f).WithSpeechPadding(TimeSpan.FromMilliseconds(40)).Build();
        }

        internal bool ContainsSpeech(ReadOnlySpan<float> data){
            foreach(var segment in detector.DetectSpeech(data.Length>32000?data[^32000..]:data))return true;
            return false;
        }
        public bool Add(ReadOnlySpan<short> pcm)
        {
            int n = Math.Min(pcm.Length, samples.Length - count);
            for (int i=0; i<n; ++i) samples[count++] = pcm[i] / 32768f;
            if (count >= next || count == samples.Length)
            {
                Detect();
                next = count + 2560;
            }
            return count == samples.Length || (first < 0 ? count > 8 * Rate : count - last >= Rate * .83);
        }

        void Detect()
        {
            int start = Math.Max(0, count - Rate * 2);
            foreach (var segment in detector.DetectSpeech(samples.AsSpan(start, count - start)))
            {
                if (first < 0) first = Math.Max(0, start + (int)(segment.Start.TotalSeconds * Rate) - Rate / 3);
                last = Math.Max(last, start + (int)(segment.End.TotalSeconds * Rate));
            }
        }

        public float[] Finish()
        {
            if (count >= 2048) Detect();
            if (first < 0 || last <= first) return [];
            int len = Math.Min(count, last + Rate / 3) - first;
            var result = new float[Math.Max(Rate + Rate/4, len)];
            samples.AsSpan(first, len).CopyTo(result);
            return result;
        }
        public void Dispose() { detector.Dispose(); vad.Dispose(); }
    }

    async Task<float[]> Capture(Action<float> level, TaskCompletionSource done, CancellationToken ct, int device,Func<bool> current)
    {
        try { return await CaptureFormat(level,done,ct,device,false,current); }
        catch(FormatRejected)
        {
            // Retry only a failed open, never a discontinuity in accepted audio.
            ct.ThrowIfCancellationRequested();
            return await CaptureFormat(level,done,ct,device,true,current);
        }
    }
    const int TailMs=400;
    sealed class FormatRejected : Exception {}
    async Task<float[]> CaptureFormat(Action<float> level,TaskCompletionSource done,CancellationToken ct,int device,bool stereo,Func<bool> current)
    {
        using var detector = new Endpoint();
        var converter=stereo?new DrewOrbit.Input48():null;
        using var mic = new WaveInEvent {
            DeviceNumber = device, WaveFormat = stereo?new WaveFormat(48000,16,2):new WaveFormat(Rate,16,1),
            BufferMilliseconds = 32,
            // Windows keeps recording into these when a busy PC delays the callback. Five held only 160 ms.
            NumberOfBuffers = 32
        };
        var order=new DrewOrbit.PacketOrder(mic.NumberOfBuffers);
        var stopped = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        // One lease per open. Drain an in-flight callback before disposing VAD,
        // including when StartRecording or StopRecording throws.
        object callbacks=new();
        bool retired=false,enough=false;
        long lastPacket=0;
        void Hear(byte[] bytes,int count)
        {
            var pcm = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(0, count));
            float gain = Math.Clamp(Gain, .25f, 4f);
            MicLevel.Mine.Offer(bytes,count,gain);
            if(converter!=null)
            {
                if(count%4!=0)throw new IOException("Incomplete stereo frame.");
                var samples=converter.Convert(bytes.AsSpan(0,count),gain);
                if(samples.Length==0)return;
                pcm=pcm[..samples.Length];
                for(int i=0;i<samples.Length;i++)
                    pcm[i]=(short)Math.Clamp(samples[i]*32768f,short.MinValue,short.MaxValue);
            }
            else if (gain != 1f)
                for (int i = 0; i < pcm.Length; ++i)
                    pcm[i] = (short)Math.Clamp(pcm[i] * gain, short.MinValue, short.MaxValue);
            level(Meter(pcm));
            if (detector.Add(pcm) && (!Held || detector.Full)) { enough=true; done.TrySetResult(); }
        }
        mic.DataAvailable += (_, e) =>
        {
            lock(callbacks)
            {
                if (retired || enough || ct.IsCancellationRequested || !current()) return;
                try
                {
                    if(e.BytesRecorded<0 || e.BytesRecorded>e.Buffer.Length || (e.BytesRecorded & 1)!=0)
                        throw new IOException("Invalid microphone packet. Try again.");
                    if(e.BytesRecorded==0)return;
                    long now=Environment.TickCount64;
                    Interlocked.Exchange(ref lastPacket,now);
                    foreach(var (bytes,count) in order.Take(e.Buffer,e.BytesRecorded,now))
                    {
                        Hear(bytes,count);
                        if(enough)break;
                    }
                }
                catch (Exception error) { done.TrySetException(error); }
            }
        };
        mic.RecordingStopped += (_, e) =>
        {
            lock(callbacks)
            {
                var error=e.Exception;
                if(!retired && error==null && !done.Task.IsCompleted && !ct.IsCancellationRequested)
                    error=new IOException("Microphone disconnected. Check Audio devices.");
                stopped.TrySetResult(error);
                if(!retired)done.TrySetResult();
            }
        };
        ct.ThrowIfCancellationRequested();
        if (done.Task.IsCompleted) return [];
        // Initializing speech detection can take long enough for WinMM indexes to change.
        void CheckDevice()
        {
            if((ResolveDevice?.Invoke(true,InputDevice) ?? InputDevice)!=device)
                throw new IOException("Microphone changed. Try again.");
        }
        bool started=false;
        try
        {
            CheckDevice();
            ct.ThrowIfCancellationRequested();
            if(!current())throw new OperationCanceledException("Capture superseded.");
            try { mic.StartRecording(); }
            catch(NAudio.MmException ex) when(!stereo && (int)ex.Result==32 && !done.Task.IsCompleted && Interlocked.Read(ref lastPacket)==0)
            { throw new FormatRejected(); }
            started=true;
            CheckDevice();
            long start=Environment.TickCount64;
            while(!done.Task.IsCompleted)
            {
                await Task.WhenAny(done.Task,Task.Delay(250,ct));
                ct.ThrowIfCancellationRequested();
                if(done.Task.IsCompleted)break;
                long now=Environment.TickCount64, last=Interlocked.Read(ref lastPacket);
                if(now-(last==0?start:last)>=3000)
                    throw new IOException(last==0?"No microphone packets received.":"Microphone delivery stalled.");
                if(now-start>=33000)throw new TimeoutException("Microphone capture timed out.");
                CheckDevice();
            }
            await done.Task;
            // The person let go of the key. What was said right before that can still be waiting in Windows.
            long released=Environment.TickCount64;
            while(!Volatile.Read(ref enough) && !stopped.Task.IsCompleted && Interlocked.Read(ref lastPacket)<released && Environment.TickCount64-released<TailMs)
                await Task.Delay(8,ct);
            // On a busy PC several packets come at once. Let the rest of them in.
            if(!Volatile.Read(ref enough) && !stopped.Task.IsCompleted)await Task.Delay(16,ct);
        }
        finally
        {
            lock(callbacks) retired=true;
            if(started)
            {
                mic.StopRecording();
                var error = await stopped.Task.WaitAsync(TimeSpan.FromSeconds(3));
                ct.ThrowIfCancellationRequested();
                if (error != null) throw error;
            }
        }
        // Do not release a transcript if the selected endpoint disappeared or moved during capture.
        CheckDevice();
        return detector.Finish();
    }

    // Leave capacity for capture and the UI on small machines. See tests/interrupt-replay.
    internal static int FinalDecoderThreads(int logical)=>logical<=4?Math.Clamp(logical,1,2):5;

    static readonly RetryableModel<OfflineRecognizer> accurate=new(()=>{
        var cfg=new OfflineRecognizerConfig();
        string F(string file)=>AssetPath(Path.Combine("parakeet",file));
        foreach(string file in new[]{"encoder.int8.onnx","encoder.int8.weights","decoder.int8.onnx","joiner.int8.onnx","tokens.txt"})
            if(!File.Exists(F(file)))throw new FileNotFoundException("The Parakeet speech model pack is incomplete. Open Audio settings and install speech models.",F(file));
        cfg.ModelConfig.Transducer.Encoder=F("encoder.int8.onnx");
        cfg.ModelConfig.Transducer.Decoder=F("decoder.int8.onnx");
        cfg.ModelConfig.Transducer.Joiner=F("joiner.int8.onnx");
        cfg.ModelConfig.ModelType="nemo_transducer";
        cfg.ModelConfig.Tokens=F("tokens.txt");
        cfg.ModelConfig.NumThreads=FinalDecoderThreads(Environment.ProcessorCount);
        cfg.ModelConfig.Provider="cpu";
        return new OfflineRecognizer(cfg);
    });
    static OfflineRecognizer Recognizer()=>accurate.Value;
    // One that never came back from its last words can't be closed. It is left behind.
    internal static void RestartReader()
    {
        if(accurate.Drop() is {} old && Monitor.TryEnter(old))
            try{old.Dispose();}finally{Monitor.Exit(old);}
    }
    internal async Task RestartVoice()
    {
        if(!await audio.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false))return;
        try{DropQuick();
            // A quick answer may be in the making. The voice isn't closed under it.
            await Task.Run(()=>{lock(making)kokoro.Drop()?.Dispose();}).ConfigureAwait(false);}
        catch(Exception e)when(e is not OutOfMemoryException){Debug.WriteLine(e);}
        finally{audio.Release();}
    }
    /// <summary>Loads the careful reader, if it isn't loaded yet. A broken one is reported when it is first used.</summary>
    internal static void LoadReader(){try{_=Recognizer();}catch{}}
    internal static string FinalSpeech(float[] data,CancellationToken token)
    {
        var decoder=Recognizer();
        lock(decoder){
            token.ThrowIfCancellationRequested();
            using var stream=decoder.CreateStream();
            stream.AcceptWaveform(16000,data);
            decoder.Decode(stream);
            token.ThrowIfCancellationRequested();
            return stream.Result.Text.Trim();
        }
    }
    // The most accurate reader writes the final words once it is installed. Parakeet reads until then.
    static readonly FinalWords finalWords=new(()=>ModelInstaller.ComponentPresent(ModelInstaller.Cohere),()=>{
        if(!ModelInstaller.VerifyCohere())throw new System.IO.InvalidDataException("The Cohere speech model failed SHA-256 verification. Verify it in Audio settings.");
        return new CohereReader(AssetPath("cohere-nano"),FinalDecoderThreads(Environment.ProcessorCount));
    },FinalSpeech,text=>RepeatedPhrase(text) || DenseLoop(text),StopRequest.Is);
    internal static bool OtherReaderCanWitness(string text)=>finalWords.Wrote(text);
    /// <summary>Loads the most accurate reader in the background, if it is installed. Safe to call at any time.</summary>
    internal static Task PrepareFinalWords()=>finalWords.Prepare();
    /// <summary>A stop over a TV or another voice: the most accurate reader first, then the usual one. Null until Hush is installed.</summary>
    internal static MainVoice? MakeMainVoice()=>ModelInstaller.ComponentPresent(ModelInstaller.Hush)?new MainVoice(AssetPath(HushModel.File)):null;
    internal static RoomStop? MakeRoomStop()=>!ModelInstaller.ComponentPresent(ModelInstaller.Hush)?null:new(()=>new MainVoice(AssetPath(HushModel.File)),finalWords.Read,FinalSpeech);
    /// <summary>The careful reader's words and their times for a sentence that isn't finished. Empty while a finished one is being read.</summary>
    internal static (string Text,string[] Tokens,float[] Times) ReadSoFar(float[] data)
    {
        var decoder=Recognizer();
        if(!Monitor.TryEnter(decoder))return ("",[],[]);
        try{
            using var stream=decoder.CreateStream();
            stream.AcceptWaveform(16000,data);
            decoder.Decode(stream);
            var r=stream.Result;
            return (r.Text,r.Tokens,r.Timestamps);
        }finally{Monitor.Exit(decoder);}
    }
    internal async Task<string> Decode(float[] data, CancellationToken ct)
    {
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(ct,shutdown.Token);
        ct=lifetime.Token;
        ct.ThrowIfCancellationRequested();
        if(data.All(sample=>sample==0f))return "";
        if(Language!="en" || WhisperModel!="default")return await Whisper(data,ct);
        try{
            var full=await Task.Run(()=>finalWords.Read(data,ct),ct);
            ct.ThrowIfCancellationRequested();
            if(string.IsNullOrWhiteSpace(full))return "";
            // A verifier can veto a primary hypothesis but cannot supply a new
            // command. Include the observed clothes -> Close this substitution.
            // "Mute, mute." needs the same second look as "Mute.".
            string once=Regex.Replace(full,@"(?i)^\W*(\w+)(?:\W+\1\b)+\W*$","$1.");
            if(once!=full && (AudioControlAgreement.IsCandidate(once) || BareClose(once)))full=once;
            bool volume=AudioControlAgreement.IsCandidate(full);
            if(volume || BareClose(full) || Regex.IsMatch(full,@"(?i)^close (?:this|it)[.,!]*$"))
            {
                string second;
                if(volume && full.Contains('?'))return "";
                try { second=await VerifyWhisper(data,ct,volume); }
                catch(FileNotFoundException) when(!ct.IsCancellationRequested){return "";}
                ct.ThrowIfCancellationRequested();
                if(volume)return AudioControlAgreement.Resolve(full,second);
                return !full.Contains('?') && !second.Contains('?') && SameAudioControl(full,second)?full:"";
            }
            return full;
        }
        catch(Exception error) when(!ct.IsCancellationRequested && error is not OperationCanceledException)
        {
            throw new IOException("Speech recognition failed. Check the selected model.",error);
        }
    }
    /// <summary>The best reading of dictated speech, with the time of each piece. A better reader goes in here.</summary>
    internal Reading Dictated(float[] data)
    {
        if(Language!="en" || WhisperModel!="default")return new(Whisper(data,shutdown.Token).GetAwaiter().GetResult(),[],[]);
        var decoder=Recognizer();
        lock(decoder){
            using var stream=decoder.CreateStream();
            stream.AcceptWaveform(16000,data);
            decoder.Decode(stream);
            var r=stream.Result;
            return new(r.Text,r.Tokens,r.Timestamps);
        }
    }
    /// <summary>What the main reader alone makes of a sound. The caller must have a second reading that agrees.</summary>
    internal Task<string> FirstReading(float[] data,CancellationToken ct)=>Task.Run(()=>FinalSpeech(data,ct),ct);
    internal Task<string> Whisper(float[] data, CancellationToken ct)=>VerifyWhisper(data,ct,false);
    // Memory only. Do not retain audio, hypothesis, device names or speaker data.
    string? lastWhisper;
    internal string? LastWhisper=>Volatile.Read(ref lastWhisper);
    async Task<string> VerifyWhisper(float[] data,CancellationToken ct,bool volume)
    {
        string lang=Language;
        string modelId=WhisperModel;
        if(modelId=="default")modelId=lang=="en"?"tiny.en":"large-v3-turbo";
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(ct,shutdown.Token);
        ct=lifetime.Token;
        await whisperGate.WaitAsync(ct).ConfigureAwait(false);
        try{
            ct.ThrowIfCancellationRequested();
            var timer=Stopwatch.StartNew();
            bool resident=chosenModels.ContainsKey(modelId);
            var result=await Task.Run(()=>ProcessWhisper(data,lang,modelId,ct,volume),ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if(data.Length>0 && chosenModels.ContainsKey(modelId)){
                string runtime=global::Whisper.net.LibraryLoader.RuntimeOptions.LoadedLibrary?.ToString()??"local";
                Volatile.Write(ref lastWhisper,$"Last Whisper · {modelId} · {runtime} runtime · {timer.ElapsedMilliseconds} ms"+(resident?"":" including load"));
            }
            return result;
        }finally{whisperGate.Release();}
    }
    async Task<string> ProcessWhisper(float[] data,string lang,string modelId,CancellationToken ct,bool volume)
    {
        ct.ThrowIfCancellationRequested();
        // Digital silence cannot contain a command. Do not invoke native inference.
        if(data.All(sample=>sample==0f))return "";
        var selected=ChosenWhisper(modelId,lang);
        // Whisper consumes 50 encoder frames per second. Keep padding for short commands.
        // Turbo can loop a whole sentence on a truncated encoder window.
        int context = modelId=="large-v3-turbo" ? 1500 : Math.Clamp(data.Length / 320 + 120, 320, 1500);
        // Pick one verifier before decoding. Never retry a disagreement or
        // pass the primary hypothesis as a prompt. Both polarities share
        // the same fixed vocabulary and still require exact agreement.
        // Endpoint silence can carry a short command past two seconds (33,280
        // samples in replay). Keep all of it, including any trailing words.
        bool controls=volume && modelId=="tiny.en" && lang=="en" && data.Length<=Rate*5/2;
        string text=await ReadWhisper(selected,data,lang,controls?1500:context,ct,controls).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if(controls)
        {
            if(AudioControlAgreement.Resolve(text,text).Length==0)return "";
            // Require a second exact read with competing noncommands.
            // Neither pass sees the primary text or the other result.
            var contrast=await AudioControlAgreement.Read(selected,data,true,ct).ConfigureAwait(false);
            if(AudioControlAgreement.Resolve(text,contrast).Length==0)return "";
            var free=await AudioControlAgreement.Read(selected,data,false,ct).ConfigureAwait(false);
            if(AudioControlAgreement.Veto(text,free))return "";
            // Unmute enables audio. Reject unstable readings of "and mute".
            if(text.StartsWith("unmute",StringComparison.OrdinalIgnoreCase))
            {
                foreach(double speed in new[]{0.9,1.1})
                {
                    ct.ThrowIfCancellationRequested();
                    var alternate=AudioControlAgreement.Resample(data,speed);
                    try{
                        var check=await ReadWhisper(selected,alternate,lang,1500,ct,true).ConfigureAwait(false);
                        if(AudioControlAgreement.Resolve(text,check).Length==0)return "";
                        // A vocabulary prompt can hide a conjunction. Apply
                        // the same unprompted veto at each rate as well.
                        var neutral=await AudioControlAgreement.Read(selected,alternate,false,ct).ConfigureAwait(false);
                        if(AudioControlAgreement.Veto(text,neutral))return "";
                    }finally{Array.Clear(alternate);}
                }
            }
        }
        // Never infer a command by collapsing a loop or replacing the entire
        // hypothesis on a retry. Keep conversational-length audio unaffected.
        if(modelId=="large-v3-turbo" && data.Length<=5*Rate && RepeatedPhrase(text))return "";
        if(modelId=="tiny.en" && data.Length<=2*Rate &&
            (RepeatedPhrase(text) || DenseLoop(text)))return "";
        if(!volume && modelId=="tiny.en" && data.Length<=2*Rate && NeedsControlCheck(text))
        {
            ct.ThrowIfCancellationRequested();
            // Give the control check 200 ms of leading silence. It must never
            // introduce a close or replace a qualified/negated instruction.
            var audio=new float[data.Length+Rate/5];
            data.CopyTo(audio,Rate/5);
            try{
                string check=await ReadWhisper(selected,audio,lang,1500,ct,true).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                return ResolveControl(text,check);
            }finally{Array.Clear(audio);}
        }
        return text;
    }

    static bool SameAudioControl(string first,string second)=>
        string.Equals(first.Trim().TrimEnd('.',',','!','?'),second.Trim().TrimEnd('.',',','!','?'),StringComparison.OrdinalIgnoreCase);

    static bool BareClose(string text)=>Regex.IsMatch(text,@"^(?:close[.,!?]*\s*)+$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    // ResolveControl can only veto a bare close. A padded prompted pass
    // on other hypotheses cannot change the decision and delays interruption.
    static bool NeedsControlCheck(string text)=>BareClose(text);

    static string ResolveControl(string first,string check)
    {
        const RegexOptions flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        // A verifier must not turn a negated or qualified instruction into a bare control.
        if(Regex.IsMatch(first,@"\b(?:no|not|never|don[’\x27]t|cannot|can[’\x27]t)\b",flags))return first;
        if(BareClose(first))return !first.Contains('?') && Regex.IsMatch(check,@"^close[.!]*$",flags) ? check : "";

        return first;
    }

    internal static bool DenseLoop(string text)
    {
        // Bounded by the short decoder's 24-token limit. Comparison only,
        // punctuation and numbers in the returned transcript remain intact.
        var words=Regex.Matches(text,@"[\p{L}\p{M}\p{N}]+");
        if(words.Count<8)return false;
        for(int width=1;width<=4;width++)
        {
            int run=0;
            for(int i=width;i<words.Count;i++)
            {
                run=words[i].ValueSpan.Equals(words[i-width].ValueSpan,StringComparison.OrdinalIgnoreCase)?run+1:0;
                if(run+width>=Math.Max(8,3*width))return true;
            }
        }
        return false;
    }

    internal static bool RepeatedPhrase(string text)
    {
        var words=text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(words.Length<6) return false;
        for(int i=0;i<words.Length;i++) words[i]=words[i].TrimEnd('.',',','!','?');
        if(words.All(w=>string.Equals(w,words[0],StringComparison.OrdinalIgnoreCase))) return false;
        // Require at least three complete copies of a multiword unit.
        for(int size=2;size<=words.Length/3;size++)
        {
            if(words.Length%size!=0) continue;
            int i=size;
            while(i<words.Length && string.Equals(words[i],words[i%size],StringComparison.OrdinalIgnoreCase)) i++;
            if(i==words.Length) return true;
        }
        return false;
    }

    static async Task<string> ReadWhisper(WhisperFactory selected,float[] data,string lang,int context,CancellationToken ct,bool controls=false)
    {
        var builder = selected.CreateBuilder().WithLanguage(lang).WithThreads(8)
            .WithNoContext().WithAudioContextSize(context).WithTemperature(0).WithTemperatureInc(0)
            .WithProbabilities();
        if(controls)
            builder.WithPrompt("Voice commands include pause, stop, cancel, mute, unmute, close, play, open, wait and resume.");
        else if (data.Length <= 2 * Rate)
            builder.WithSingleSegment().WithMaxTokensPerSegment(24)
                .WithBeamSearchSamplingStrategy(x => x.WithBeamSize(4));
        await using var processor = builder.Build();
        var words = new StringBuilder();
        await foreach (var s in processor.ProcessAsync(data, ct))
        {
            if (s.NoSpeechProbability > .75 && s.Probability < .5) continue;
            string part = s.Text.Trim();
            if (part.Length == 0 || Regex.IsMatch(part, @"^(\[.+\]|\(.+\)|[♪♫\s.]+)$")) continue;
            if (words.Length > 0) words.Append(' ');
            words.Append(part);
        }
        ct.ThrowIfCancellationRequested();
        return words.ToString();
    }

    static float Meter(ReadOnlySpan<short> pcm)
    {
        double sum = 0;
        foreach (int sample in pcm) sum += sample * sample;
        float rms = (float)(Math.Sqrt(sum / Math.Max(1, pcm.Length)) / 32768);
        return Math.Clamp(MathF.Sqrt(Math.Max(0, rms - .001f) * 4.5f), 0, 1);
    }

    sealed class Metered(BufferedWaveProvider buffer, Action<float> level, PlaybackReference reference, Func<bool> current,Action? consumed=null,SpokenReply? progress=null,Func<int>? loudness=null) : IWaveProvider
    {
        public WaveFormat WaveFormat => buffer.WaveFormat;
        // Keep a fractional source index across WaveOut callbacks. Align all
        // voices, including Piper's 22.05 kHz output, to the 16 kHz mic.
        readonly PlaybackReference.Writer output = new(reference,buffer.WaveFormat.SampleRate);
        public int Read(byte[] bytes, int offset, int count)
        {
            if(!current())return 0;
            var n = buffer.Read(bytes, offset, count);
            consumed?.Invoke();
            if(!current())return 0;
            if(progress!=null){long total=progress.Total();progress.Played(total-buffer.BufferedBytes);}
            var pcm=MemoryMarshal.Cast<byte, short>(bytes.AsSpan(offset,n));
            // Before the reference, so that echo removal compares with what the speakers play.
            if(loudness?.Invoke() is int percent and <100)for(int i=0;i<pcm.Length;i++)pcm[i]=(short)(pcm[i]*percent/100);
            output.Add(pcm);
            level(Meter(pcm));
            return n;
        }
    }

    static OfflineTts LoadKokoro()
    {
        string Asset(string file) => AssetPath(Path.Combine("kokoro-multi-lang-v1_0",file));
        foreach (string file in new[] {"model.onnx", "voices.bin", "tokens.txt", "espeak-ng-data/en_dict"})
            if (!File.Exists(Asset(file))) throw new FileNotFoundException("Missing Kokoro component.", file);
        var config = new OfflineTtsConfig();
        config.Model.Kokoro.Model = Asset("model.onnx");
        config.Model.Kokoro.Voices = Asset("voices.bin");
        config.Model.Kokoro.Tokens = Asset("tokens.txt");
        config.Model.Kokoro.DataDir = Asset("espeak-ng-data");
        config.Model.Kokoro.Lang = "en";
        config.Model.NumThreads = 4;
        config.Model.Provider = "cpu";
        config.MaxNumSentences = 1;
        return new OfflineTts(config);
    }

    // The English command model loads when the first command ends, unless it is ready before.
    internal void LoadCommandModel(){
        if(Language!="en" || WhisperModel!="default" || !ModelInstaller.ComponentPresent("parakeet"))return;
        try{_=Recognizer();}catch(Exception){} // The first command reports a real problem.
    }
    public Task WarmupAsync() => Task.Run(() =>
    {
        try{_=Recognizer();}catch{}
        _=PrepareFinalWords();
        if (shutdown.IsCancellationRequested || SystemVoice || PiperChoices.ContainsKey(Selected)) return;
        try { _ = kokoro.Value; }
        catch (Exception) { /* SpeakAsync reports selected model initialization failure. */ }
    });

    internal void GenerateKokoro(string text, int index, double speed, Action<byte[],int> append, CancellationToken ct)
    {
        var synth = kokoro.Value;
        ct.ThrowIfCancellationRequested();
        int id = SpeakerIds[index];
        var config = new OfflineTtsGenerationConfig {
            Sid = id, Speed = (float)speed, SilenceScale = .8f,
            Extra = new System.Collections.Hashtable { ["lang"] = id >= 20 ? "en" : "en-us" }
        };
        bool quick = text == QuickReply;
        Exception? failure = null;
        int total = 0;
        // Managed exceptions must never cross the native synthesis callback boundary.
        int OnSamples(IntPtr address, int n, float progress, IntPtr userData)
        {
            if (ct.IsCancellationRequested || failure != null) return 0;
            try
            {
                if (n <= 0 || address == IntPtr.Zero) return 1;
                float[] samples = new float[n];
                Marshal.Copy(address, samples, 0, n);
                byte[] bytes = new byte[2*n];
                var output = MemoryMarshal.Cast<byte, short>(bytes.AsSpan());
                for (int i = 0; i < n; ++i)
                    output[i] = (short)Math.Clamp(samples[i] * 32767f, short.MinValue, short.MaxValue);
                append(bytes, bytes.Length);
                if (total == 0 && quick) QuickSound?.Invoke();
                total += n;
                return 1;
            }
            catch (Exception ex) { failure = ex; return 0; }
        }
        var ready = Interlocked.Exchange(ref readyAnswer, null);
        if (ready != null && !(quick && ready.Text == text && ready.Index == index && ready.Speed == speed)) { ready.Dropped = true; ready = null; }
        if (ready != null)
        {
            using var stopped = ct.Register(() => ready.Dropped = true);
            // Made during the pause after the question. What isn't finished yet is waited for part by part.
            bool sounded = false;
            string[] words = QuickParts(text).ToArray();
            foreach (var (part, said) in ready.Parts.Zip(words))
            {
                byte[]? bytes;
                try { bytes = part.Task.WaitAsync(ct).GetAwaiter().GetResult(); }
                catch (Exception) when (!ct.IsCancellationRequested) { bytes = null; }
                ct.ThrowIfCancellationRequested();
                if (bytes == null && !sounded) break;
                if (bytes == null) throw new IOException("Kokoro could not synthesize this reply.");
                reading?.Part(said);
                append(bytes, bytes.Length);
                reading?.PartDone();
                if (!sounded) QuickSound?.Invoke();
                sounded = true;
            }
            if (sounded) return;
            ready.Dropped = true;
        }
        // Bound sentence size so even long responses can start and cancel promptly.
        foreach (string part in quick ? QuickParts(text) : SpeechParts(text))
        {
            ct.ThrowIfCancellationRequested();
            reading?.Part(part);
            lock (making) { synth.GenerateWithConfig(part, config, OnSamples)?.Dispose(); }
            reading?.PartDone();
            ct.ThrowIfCancellationRequested();
            if (failure != null) throw failure;
        }
        if (total == 0) throw new IOException("Kokoro could not synthesize this reply.");
    }

    // One quick answer that is made before the turn is over. Nothing is heard until the answer is really given.
    sealed record ReadyAnswer(string Text, int Index, double Speed, TaskCompletionSource<byte[]?>[] Parts) { internal volatile bool Dropped; }
    volatile ReadyAnswer? readyAnswer;
    readonly object making = new();
    // Nobody waits for it any more, so its other parts aren't made and don't hold up the next reply.
    internal void DropQuick()
    {
        if (Interlocked.Exchange(ref readyAnswer, null) is {} old) old.Dropped = true;
    }
    internal void PrepareQuick(string answer)
    {
        string selected; lock (selectionLock) selected = selectedVoice;
        int index = Array.IndexOf(Voices, selected);
        if (index < 0 || index >= SpeakerIds.Length || PiperChoices.ContainsKey(selected) || !kokoro.IsValueCreated || shutdown.IsCancellationRequested) return;
        string text = PrepareSpeech(answer); double speed = Math.Clamp(Speed, .85, 1.25);
        if (text.Length is 0 or > 160 || readyAnswer is {} now && now.Text == text && now.Index == index && now.Speed == speed) return;
        string[] parts = QuickParts(text).ToArray();
        var ready = new ReadyAnswer(text, index, speed, parts.Select(_ => new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray());
        if (Interlocked.Exchange(ref readyAnswer, ready) is {} old) old.Dropped = true;
        _ = Task.Run(() =>
        {
            var config = new OfflineTtsGenerationConfig { Sid = SpeakerIds[index], Speed = (float)speed, SilenceScale = .8f, Extra = new System.Collections.Hashtable { ["lang"] = SpeakerIds[index] >= 20 ? "en" : "en-us" } };
            for (int i = 0; i < parts.Length; i++)
            {
                byte[]? made = null;
                try
                {
                    // Looked at before each part, inside the lock, because it may have changed while this waited.
                    lock (making)
                        if (!shutdown.IsCancellationRequested && !ready.Dropped && kokoro.IsValueCreated)
                        {
                            var clip = kokoro.Value.GenerateWithConfig(parts[i], config, null);
                            float[]? samples = clip?.Samples;
                            clip?.Dispose();
                            if (samples is { Length: > 0 })
                            {
                                made = new byte[2 * samples.Length];
                                var output = MemoryMarshal.Cast<byte, short>(made.AsSpan());
                                for (int k = 0; k < samples.Length; k++) output[k] = (short)Math.Clamp(samples[k] * 32767f, short.MinValue, short.MaxValue);
                            }
                        }
                }
                catch (Exception) { made = null; }
                ready.Parts[i].TrySetResult(made);
            }
        });
    }
    // Start synthesis at the first short sentence or natural clause. Keep following
    // phrases together for prosody. Avoid separating common titles from names.
    // Streaming and synthesis share these breaks. Closing quotes stay with their sentence.
    internal static readonly Regex SentenceBreaks=new(
        @"(?<!\b(?:Dr|Mr|Ms|Mrs|Prof|vs|e\.g|i\.e)\.)(?<=[.?!])\s+|(?<=[。！？।؟][」』”’）]*)(?![。！？।؟」』”’）])\s*",
        RegexOptions.CultureInvariant);
    // A short answer, as it is spoken, whose first words may sound before the rest is ready. Only a quick answer sets it.
    internal volatile string? QuickReply;
    internal Action? QuickSound;
    // "15 percent of 80" sounds while "is 12." is still being made. The pause falls where a person pauses too.
    internal static IEnumerable<string> QuickParts(string text)
    {
        var cut=Regex.Match(text,@"^.{8,60}?(?= (?:is|are|was|means|can mean|has|until|since|in|with)\b.{3})",RegexOptions.CultureInvariant);
        // The rest is made while the first part sounds, so it can't be much longer.
        if(!cut.Success || (SentenceBreaks.Split(text)[0].Length-cut.Length)>2*cut.Length)return SpeechParts(text);
        return new[]{cut.Value}.Concat(SpeechParts(text[cut.Length..].TrimStart()));
    }
    internal static IEnumerable<string> SpeechParts(string text)
    {
        bool first=true;
        foreach(string sentence in SentenceBreaks.Split(text))
        {
            string rest=sentence.Trim();
            while(rest.Length>0)
            {
                int max=first?88:150;
                int n=Math.Min(max,rest.Length);
                if(rest.Length>max || first && rest.Length>55)
                {
                    int clause=rest.LastIndexOfAny([',',';',':','—'],n-1,n);
                    if(clause>=27 && clause<rest.Length-18 && char.IsWhiteSpace(rest[clause+1]))n=clause+1;
                    else if(n<rest.Length && !char.IsWhiteSpace(rest[n]))
                    {
                        int end=rest.LastIndexOf(' ',n);
                        if(end>=35)n=end;
                        if(char.IsHighSurrogate(rest[n-1]))n--;
                    }
                }
                yield return rest[..n];
                first=false;
                rest=rest[n..].TrimStart();
            }
        }
    }

    internal static string PrepareSpeech(string text)
    {
        string spoken = Regex.Replace(text, @"(?s)```.*?```", " See the code on screen. ");
        spoken = Regex.Replace(spoken, @"\[([^\]]+)\]\(https?://[^\s)]+\)", "$1");
        spoken = Regex.Replace(spoken, @"https?://[^\s]+(?<![.,?!])", "link");
        spoken = Regex.Replace(spoken, @"\bChatGPT\b","Chat G P T",RegexOptions.IgnoreCase);
        spoken = Regex.Replace(spoken, @"\bCtrl\b","Control",RegexOptions.IgnoreCase);
        spoken = Regex.Replace(spoken, @"\bEsc\b","Escape",RegexOptions.IgnoreCase);
        spoken = Regex.Replace(spoken, @"\b(?:GPU|CPU|USB|AI|PC|API|URL|HDMI|SSD|PDF|GPT|FPS|UI|TTS|ASR)\b",m=>string.Join(" ",m.Value.ToCharArray()));
        spoken = Regex.Replace(spoken, @"\b([0-9]+(?:\.[0-9]+)?)\s*%", "$1 percent");
        // The voices read "$9.36" as "dollar nine point three six".
        spoken = Regex.Replace(spoken, @"(?<s>[−-]?)(?<c>[$€£])(?<n>\d[\d,]*)(?:\.(?<d>\d\d))?(?!\.?\d)(?<big> (?:thousand|million|billion|trillion)\b)?",m=>{
            bool one=m.Groups["n"].Value=="1" && !m.Groups["big"].Success;
            string coin=m.Groups["c"].Value switch{"$"=>one?"dollar":"dollars","€"=>one?"euro":"euros",_=>one?"pound":"pounds"};
            string cents=m.Groups["d"].Success && m.Groups["d"].Value!="00"?" and "+m.Groups["d"].Value.TrimStart('0')+(m.Groups["c"].Value=="£"?" pence":" cents"):"";
            return (m.Groups["s"].Value!=""?"minus ":"")+m.Groups["n"].Value+m.Groups["big"].Value+" "+coin+cents;});
        // Letters that are spelled out come one at a time.
        spoken = Regex.Replace(spoken, @"\b[A-Z](?:-[A-Z]){2,}\b",m=>m.Value.Replace("-",", "));
        spoken = Regex.Replace(spoken, @"\s+\+\s+", " plus ");
        spoken = Regex.Replace(Regex.Replace(spoken.Replace('`',' '),@"(?m)^\s*#{1,6}\s+|(?<!\w)\*+|\*+(?!\w)",""), @"\s+", " ").Trim();
        if (spoken.Length > 3500) spoken = spoken[..(char.IsHighSurrogate(spoken[3499])?3499:3500)] + " … See the rest on screen.";
        return spoken;
    }
    // Bound queued PCM independently of answer length. Synthesis waits for
    // actual consumption only when the queue is full; cancellation wakes it.
    internal Func<IWaveProvider,IWavePlayer>? TestPlayer;
    // The reply that is being read. Guarded by the audio lock.
    SpokenReply? reading;
    internal static BufferedWaveProvider CreatePlaybackBuffer(int rate)=>
        new(new WaveFormat(rate,16,1)){BufferDuration=TimeSpan.FromSeconds(12),ReadFully=true};
    // "Shhh": whatever is being said or waits to be said ends. The work behind it doesn't.
    internal sealed class Hushed():OperationCanceledException("The person asked for quiet.");
    CancellationTokenSource quiet=new();
    internal void Hush()=>Interlocked.Exchange(ref quiet,new()).Cancel();
    public async Task SpeakAsync(string text, Action<float> level, CancellationToken token, System.Threading.Channels.ChannelReader<string>? continuation=null,SpokenReply? told=null)
    {
        double speed = Math.Clamp(Speed, .85, 1.25);
        string selected;
        CancellationTokenSource generation,binding;
        lock(selectionLock) { selected=selectedVoice; generation=selection; binding=route; }
        string spoken=PrepareSpeech(text);
        if (spoken.Length == 0) return;
        var hush=Volatile.Read(ref quiet).Token;
        void CheckSelection()
        {
            lock(selectionLock)
                if(generation!=selection || binding!=route)
                    throw new OperationCanceledException("Voice selection changed.");
        }
        bool system = selected==Voices[^1];
        int index = Array.IndexOf(Voices, selected);
        if (index < 0) throw new InvalidOperationException("Selected voice is unavailable. Choose an installed voice.");
        bool piper = PiperChoices.ContainsKey(selected);
        int rate = piper || system ? 22050 : 24000;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, shutdown.Token, generation.Token, binding.Token, hush);
        var ct = linked.Token;
        try { await audio.WaitAsync(ct).ConfigureAwait(false); }
        catch (OperationCanceledException) when (hush.IsCancellationRequested && !token.IsCancellationRequested) { throw new Hushed(); }
        try
        {
            reading=told;told?.Format(rate*2);
            await Task.Run(async () =>
            {
                CheckSelection();
                var buffer = CreatePlaybackBuffer(rate);
                int device = ResolveDevice?.Invoke(false, OutputDevice) ?? OutputDevice;
                CheckSelection();
                // Commit PCM and retire the provider under the same short lock
                // as selection changes. Never call a driver while holding it.
                bool retired=false;
                bool Current()
                {
                    lock(selectionLock)
                        return !retired && !ct.IsCancellationRequested && generation==selection && binding==route;
                }
                var space=new object();
                int waiting=0;
                void SignalSpace()
                {
                    if(Volatile.Read(ref waiting)!=0)
                        lock(space)Monitor.PulseAll(space);
                }
                var provider=new Metered(buffer,level,OutputReference,Current,SignalSpace,told,()=>Loudness);
                WaveOutEvent OpenPlayer(int number)
                {
                    var output = new WaveOutEvent { DeviceNumber = number, DesiredLatency = 90, NumberOfBuffers = 3 };
                    try { output.Init(provider); return output; }
                    catch { output.Dispose(); throw; }
                }
                using IWavePlayer player = TestPlayer?.Invoke(provider) ?? OpenPlayer(device);
                CheckSelection();
                if((ResolveDevice?.Invoke(false,OutputDevice)??OutputDevice)!=device)
                    throw new IOException("Selected output changed during initialization.");
                var stopped = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
                player.PlaybackStopped += (_, e) => {stopped.TrySetResult(e.Exception);SignalSpace();};
                object transport=new();
                bool started=false,stopIssued=false;
                void Stop()
                {
                    lock(transport)
                    {
                        if(!started || stopIssued || stopped.Task.IsCompleted)return;
                        stopIssued=true;
                        try { player.Stop(); }
                        catch(Exception error) { stopped.TrySetResult(error); }
                    }
                }
                using var cancel=ct.Register(()=>{SignalSpace();Stop();});
                void Append(byte[] bytes, int n)
                {
                    if(n==0)return;
                    if(n<0 || n>bytes.Length || (n&1)!=0)throw new IOException("Invalid PCM16 voice packet.");
                    int offset=0;
                    long progress=Environment.TickCount64;
                    while(offset<n)
                    {
                        int amount;
                        lock(selectionLock)
                        {
                            if(!Current() || stopped.Task.IsCompleted)throw new OperationCanceledException(ct);
                            int room=(buffer.BufferLength-buffer.BufferedBytes)&~1;
                            amount=Math.Min(n-offset,room);
                            if(amount>0){buffer.AddSamples(bytes,offset,amount);told?.Added(amount);}
                        }
                        if(amount>0)
                        {
                            offset+=amount;progress=Environment.TickCount64;
                            lock(transport)
                            {
                                if(!Current())throw new OperationCanceledException(ct);
                                if(!started){player.Play();started=true;}
                            }
                        }
                        else
                        {
                            if(Environment.TickCount64-progress>=3000)
                                throw new IOException("Selected audio output stopped consuming speech.");
                            lock(space)
                            {
                                Volatile.Write(ref waiting,1);
                                try
                                {
                                    // Recheck after registering interest so a read cannot lose its wake-up.
                                    if(!ct.IsCancellationRequested && !stopped.Task.IsCompleted &&
                                        buffer.BufferLength-buffer.BufferedBytes<2)
                                        Monitor.Wait(space,250);
                                }
                                finally{Volatile.Write(ref waiting,0);}
                            }
                        }
                    }
                }
                try
                {
                    do
                    {
                    // Kokoro reports its own, smaller parts.
                    if(system || piper)told?.Part(spoken);
                    if (!system)
                    {
                        try
                        {
                            if (piper) await Piper(spoken, Append, ct, speed, selected);
                            else GenerateKokoro(spoken, index, speed, Append, ct);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException && !started && !ct.IsCancellationRequested) { throw new IOException("Selected voice could not start. Check its installed model or explicitly select another voice.", ex); }
                    }
                    if (system)
                    {
                        byte[] pcm = WindowsVoice(spoken, speed, rate);
                        Append(pcm, pcm.Length);
                    }
                    if(system || piper)told?.PartDone();
                    if(continuation==null || !await continuation.WaitToReadAsync(ct))break;
                    var rest=new StringBuilder();
                    while(continuation.TryRead(out var piece))rest.Append(piece).Append(' ');
                    spoken=PrepareSpeech(rest.ToString());
                    }while(spoken.Length!=0);
                    buffer.ReadFully = false;
                    if (!started) throw new IOException("The local voice produced no sound.");
                    var error = await stopped.Task.WaitAsync(TimeSpan.FromMinutes(7), ct);
                    ct.ThrowIfCancellationRequested();
                    CheckSelection();
                    if (error != null) throw error;
                }
                finally
                {
                    lock(selectionLock) retired=true;
                    buffer.ClearBuffer();
                    Stop();
                    try
                    {
                        if(started && await stopped.Task.WaitAsync(TimeSpan.FromSeconds(3)) is Exception failure)
                            throw failure;
                    }
                    finally { level(0); }
                }
            }, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (hush.IsCancellationRequested && !token.IsCancellationRequested) { throw new Hushed(); }
        finally { reading=null;audio.Release(); }
    }

    internal static ProcessStartInfo PiperSettings(string selected,double speed)
    {
        var profile=PiperChoices[selected];
        string folder = AssetPath("piper");
        var settings = new ProcessStartInfo(Path.Combine(folder, "piper.exe"))
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, StandardInputEncoding = new UTF8Encoding(false),
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        settings.ArgumentList.Add("-m");
        settings.ArgumentList.Add(AssetPath(profile.File));
        if(profile.Speaker>=0)
        {
            settings.ArgumentList.Add("--speaker");
            settings.ArgumentList.Add(profile.Speaker.ToString(CultureInfo.InvariantCulture));
        }
        string duration = (0.98 / speed).ToString("F3", CultureInfo.InvariantCulture);
        foreach (var arg in new[] {"--output_raw", "--sentence_silence", "0.14", "--length_scale", duration, "-q"})
            settings.ArgumentList.Add(arg);
        return settings;
    }

    // A pipe read can split a PCM16 sample. Retain the trailing byte rather
    // than publishing a half-frame to the concurrently draining audio device.
    internal static async Task<int> StreamPcm16(Stream input,Action<byte[],int> append,CancellationToken ct,Action progress)
    {
        var data=new byte[4096];
        int carry=0,total=0;
        while(true)
        {
            int n=await input.ReadAsync(data.AsMemory(carry),ct).ConfigureAwait(false);
            if(n==0)break;
            total=checked(total+n);
            int count=carry+n,aligned=count&~1;
            if(aligned>0)append(data,aligned);
            carry=count-aligned;
            if(carry!=0)data[0]=data[aligned];
            progress();
        }
        if(carry!=0)throw new IOException("Neural voice returned an incomplete PCM16 sample.");
        return total;
    }

    // Send only plain text through standard input, and stream PCM directly into playback.
    internal static async Task Piper(string text, Action<byte[],int> append, CancellationToken ct, double speed = 1, string? selected=null)
    {
        ct.ThrowIfCancellationRequested();
        var settings=PiperSettings(selected??Classic.Name,speed);
        using var process = Process.Start(settings) ?? throw new IOException("Could not start neural voice.");
        void Stop()
        {
            try { if(!process.HasExited)process.Kill(); }
            catch(InvalidOperationException) { } // exit raced Kill
            catch(System.ComponentModel.Win32Exception) { } // finally verifies exit
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        using var abort = timeout.Token.Register(Stop);
        try
        {
            var errors = process.StandardError.ReadToEndAsync();
            var lines = string.Join('\n',SpeechParts(text));
            await process.StandardInput.WriteLineAsync(lines.AsMemory(), timeout.Token);
            process.StandardInput.Close();
            int bytes=await StreamPcm16(process.StandardOutput.BaseStream,append,timeout.Token,
                ()=>timeout.CancelAfter(TimeSpan.FromSeconds(20)));
            await process.WaitForExitAsync(timeout.Token);
            await errors;
            ct.ThrowIfCancellationRequested();
            if (bytes == 0 || process.ExitCode != 0) throw new IOException("Neural voice unavailable.");
        }
        catch (Exception) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); }
        finally
        {
            Stop();
            // Kill requests termination. Observe process exit independently.
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
        }
    }

    internal static byte[] WindowsVoice(string text, double speed = 1, int sampleRate = 22050)
    {
        using var synth = new SpeechSynthesizer();
        synth.Rate = (int)Math.Round(Math.Log(speed) / Math.Log(1.1));
        using var stream = new MemoryStream();
        synth.SetOutputToAudioStream(stream, new SpeechAudioFormatInfo(sampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
        synth.Speak(text);
        return stream.ToArray();
    }

    public void Dispose()
    {
        if(Interlocked.Exchange(ref closing,1)!=0)return;
        shutdown.Cancel();
        WhisperClosed=Task.Run(async ()=>{
            await whisperGate.WaitAsync().ConfigureAwait(false);
            try{
                foreach(var chosen in chosenModels.Values)chosen.Dispose();
                chosenModels.Clear();
            }finally{whisperGate.Release();}
        });
        OutputReference.Clear();
        void Close()
        {
            lock (making) if (kokoro.IsValueCreated) kokoro.Value.Dispose();
        }
        if (audio.Wait(0)) { Close(); audio.Release(); }
        else _ = Task.Run(async () => {
            await audio.WaitAsync();
            try { Close(); }
            finally { audio.Release(); }
        });
    }
}

// A short rolling record of the actual outgoing audio, including underruns.
// Generated text and not-yet-played samples are intentionally excluded.
internal sealed class PlaybackReference
{
    // Longer than SpeechBacklog, so sound that waits can still be compared with what was played.
    readonly float[] ring=new float[1<<20];
    readonly object gate=new();
    long written, lastSound=long.MinValue/2;
    internal bool Recent=>Environment.TickCount64-Interlocked.Read(ref lastSound)<550;
    internal long LastSound=>Interlocked.Read(ref lastSound);
    internal long Position=>Recent?Interlocked.Read(ref written):0;
    internal void Clear(){
        lock(gate){Array.Clear(ring);Interlocked.Exchange(ref lastSound,long.MinValue/2);}
    }
    internal bool Copy(long end,float[] buffer){
        if(end<=0)return false;
        lock(gate){
            if(end>written || written-end+buffer.Length>ring.Length)return false;
            int index=(int)(end-buffer.Length)&(ring.Length-1);
            int n=Math.Min(buffer.Length,ring.Length-index);
            ring.AsSpan(index,n).CopyTo(buffer);
            ring.AsSpan(0,buffer.Length-n).CopyTo(buffer.AsSpan(n));
            return true;
        }
    }
    internal sealed class Writer(PlaybackReference sink,int inputRate)
    {
        long phase;
        float prior,filtered;
        // Input rates are all 16 kHz or higher. Use integer time units for
        // drift-free linear interpolation across callback boundaries.
        internal void Add(ReadOnlySpan<short> pcm)
        {
            if(pcm.Length==0)return;
            lock(sink.gate){
                long at=sink.written;
                bool audible=false;
                foreach(short s in pcm){
                    float current=s/32768f;
                    if(phase<16000){
                        float a=prior+(current-prior)*(phase/16000f);
                        float hp=a-filtered;
                        filtered+=.032f*hp;
                        sink.ring[(int)at++&(sink.ring.Length-1)]=hp;
                        audible|=Math.Abs((int)s)>30;
                        phase+=inputRate;
                    }
                    phase-=16000;
                    prior=current;
                }
                Interlocked.Exchange(ref sink.written,at);
                if(audible)Interlocked.Exchange(ref sink.lastSound,Environment.TickCount64);
            }
        }
    }
}
