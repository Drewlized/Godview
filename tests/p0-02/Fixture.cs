using System.Text.RegularExpressions;
using System.Text.Json;
// check.py inserts the production methods. Only the platform and unrelated services are faked.

static class ListeningCue { public static bool Enabled; }
class Voice
{
    static string[] Voices=["A","B"];
    static string DefaultVoice=>Voices[0];
    static class ModelInstaller
    {
        internal static string WhisperPath(string id)=>Path.Combine(Dir,"ggml-"+id+".bin");
        internal static bool WhisperKnown(string id)=>id is "tiny.en" or "small.en";
        internal static bool WhisperPresent(string id)=>WhisperKnown(id)&&File.Exists(WhisperPath(id));
        internal static bool VerifyWhisper(string id)=>WhisperPresent(id);
    }
    // METHODS
    static readonly string SettingsFile=Path.Combine(Directory.GetCurrentDirectory(),"audio.json");
    static string[] ids = ["A", "B"];
    static int waveInGetNumDevs() => ids.Length;
    static string[] outputs=["X","Y"];
    static int waveOutGetNumDevs() => outputs.Length;
    static string Identity(bool mic, int i) => (mic?ids:outputs)[i];
    static List<Endpoint> ListEndpoints(bool mic) =>
        [new(-1,"","Windows default"), ..(mic?ids:outputs).Select((id,i)=>new Endpoint(i,id,"Same label"))];
    static string ModelStatus(string id, string lang) => "";
    static string[] Languages = ["en"];
    string Language = "", WhisperModel = "";
    class Button { public object? Content, ToolTip; }
    class Label { public object? FontFamily; }
    record FontFamily(string Name);
    static class AutomationProperties { public static void SetName(Button b,string name) {} }
    Label Text(string s, int size=0, int color=0) => new();
    object Row(Label a, Label b) => a;
    const int dim=0;
    Button input=new(), output=new();
    Endpoint mic=null!, speakers=null!;
    void Notice(string s, bool warn=false) {}
    CancellationTokenSource shutdown=new();
    SemaphoreSlim audio=new(1);
    TaskCompletionSource? manual;
    Func<float[],bool>? AcceptSpeaker = null;
    Action? Transcribing = null;
    string primary="", verification="";
    int checks;
    string FinalSpeech(float[] data,CancellationToken ct)=>primary;
    Task<string> VerifyWhisper(float[] data,CancellationToken ct,bool volume){
        checks++;
        if(verification=="missing")throw new FileNotFoundException();
        return Task.FromResult(verification);
    }
    List<int> opens=[];
    bool fail;
    Task<float[]> Capture(Action<float> meter,TaskCompletionSource done,CancellationToken ct,int index,Func<bool> current)
    {
        opens.Add(index);
        if(fail && index>=0) throw new NAudio.MmException((NAudio.MmResult)4,"open");
        return Task.FromResult(Array.Empty<float>());
    }

    // Isolate the retry policy from native inference. english.py exercises real inference.
    const int Rate=16000;
    List<int> contexts=[];
    string firstPass="", secondPass="go forward", thirdPass="";
    int controlSamples;
    Action? afterRead;
    static readonly string Dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
    sealed class WhisperFactory : IDisposable {
        public bool Disposed;
        public static WhisperFactory FromPath(string path)=>new();
        public void Dispose()=>Disposed=true;
    }
    Task<string> ReadWhisper(WhisperFactory model,float[] data,string lang,int context,CancellationToken ct,bool controls=false)
    {
        contexts.Add(context);
        if(controls)controlSamples=data.Length;
        afterRead?.Invoke();
        return Task.FromResult(contexts.Count==1 ? firstPass : contexts.Count==2 ? secondPass : thirdPass);
    }

    static async Task<int> Main()
    {
        var v=new Voice();
        Directory.CreateDirectory(Dir);
        foreach(var id in new[]{"tiny.en","small.en"}) File.WriteAllText(Path.Combine(Dir,"ggml-"+id+".bin"),"fixture");
        int failures=0;
        void Check(bool ok,string name)
        {
            Console.WriteLine((ok?"PASS ":"FAIL ")+name);
            if(!ok) failures++;
        }
        Check(MicFailure(new UnauthorizedAccessException("private")).Contains("access denied"),"diagnostic access denied");
        Check(MicFailure(new NAudio.MmException((NAudio.MmResult)32,"open")).Contains("format unsupported"),"diagnostic native format");
        Check(MicFailure(new NAudio.MmException((NAudio.MmResult)4,"open")).Contains("WinMM 4"),"diagnostic native result");
        Check(MicFailure(new IOException("private")).Contains("unavailable"),"diagnostic device failure");
        Check(!MicFailure(new InvalidOperationException("private")).Contains("private"),"diagnostic redaction");
        Check(ReadConfig().Mic=="","fresh install may use Windows default");
        foreach(var broken in new[]{"{","null","{\"Mic\":null}"})
        {
            File.WriteAllText(SettingsFile,broken);
            Apply(v,ReadConfig());
            try{v.ResolveDevice!(true,0);Check(false,"damaged settings selected mapper");}
            catch(IOException){Check(true,"damaged settings block microphone fallback");}
        }
        await v.whisperGate.WaitAsync();
        try{
            Check(await v.CaptionOutput(new float[16000],default)==null && v.contexts.Count==0,
                "caption skips busy microphone without starting a decoder");
        }finally{v.whisperGate.Release();}
        var competing=new Voice{Language="en",WhisperModel="default"};
        Task? waitingMic=null;
        competing.afterRead=()=>waitingMic=competing.EnterMicrophone(default);
        Check(await competing.CaptionOutput(new float[16000],default)==null && waitingMic!=null,
            "microphone preempts a caption even if the native decoder returns text after cancellation");
        await waitingMic!.WaitAsync(TimeSpan.FromSeconds(2));
        try{
            Check(await competing.CaptionOutput(new float[16000],default)==null,
                "queued microphone owns the decoder before another caption");
        }finally{competing.whisperGate.Release();}
        competing.afterRead=null;
        Check(await competing.CaptionOutput(new float[16000],default)!=null,"captions resume after microphone releases decoder");
        var first=v.ChosenWhisper("tiny.en","en");
        Check(ReferenceEquals(first,v.ChosenWhisper("tiny.en","en")),"same model reused");
        var second=v.ChosenWhisper("small.en","en");
        Check(first.Disposed && !second.Disposed && v.chosenModels.Count==1,"switch releases previous native model");
        bool unavailable=false;
        try{v.ChosenWhisper("base.en","en");}catch(FileNotFoundException){unavailable=true;}
        Check(unavailable && !second.Disposed,"missing model retains active cache");
        async Task Listen(params int[] expected)
        {
            v.opens.Clear();
            bool rejected=false;
            try { await v.ListenAsync(_=>{},CancellationToken.None); }
            catch(IOException) { rejected=true; }
            catch(NAudio.MmException) { rejected=true; }
            Check(v.opens.SequenceEqual(expected) && rejected==(v.fail || expected.Length==0),
                $"opens [{string.Join(",",v.opens)}], expected [{string.Join(",",expected)}], rejected={rejected}");
        }
        Apply(v,new Config("B"));
        var streamRoute=v.CaptureRoute();
        Check(streamRoute.Current() && streamRoute.Resolve()==1,"continuous capture resolves selected endpoint");
        Apply(v,new Config("A"));
        Check(!streamRoute.Current(),"continuous capture generation invalidated on device change");
        try{streamRoute.Resolve();Check(false,"retired continuous capture resolved");}
        catch(IOException){Check(true,"retired continuous capture cannot resolve a new device");}
        Apply(v,new Config("B"));
        Check(!streamRoute.Current() && v.CaptureRoute().Resolve()==1,"A-B-A does not revive continuous capture generation");
        var unplug=v.CaptureRoute();
        ids=["A"];
        try{unplug.Resolve();Check(false,"continuous capture silently fell back");}
        catch(IOException){Check(true,"continuous capture refuses missing endpoint");}
        ids=["B","A"];
        Check(unplug.Resolve()==0,"continuous capture resolves endpoint after index reorder");
        ids=["A","B"];
        await Listen(1);
        v.fail=true;
        await Listen(1);
        v.fail=false;
        ids=["A"];
        await Listen();
        v.Refresh("B","");
        Check(v.mic.Id=="B","missing selection survives refresh");
        Apply(v,new Config("B"));
        await Listen();
        ids=["B","A"];
        v.Refresh(v.mic.Id,"");
        Check(v.mic.Index==0,"reconnected device moves to index zero");
        await Listen(0);
        Apply(v,new Config());
        await Listen(-1);
        int attempts=0;
        v.ResolveDevice=(_,_)=>++attempts<3?throw new IOException("disconnected"):1;
        await Listen(1);
        Check(attempts==3,"same endpoint recovered at bounded retry");
        v.opens.Clear();
        await v.audio.WaitAsync();
        var obsolete=v.ListenAsync(_=>{},default);
        Apply(v,new Config("A"));
        v.audio.Release();
        try {await obsolete;Check(false,"retired queued input opened");}
        catch(OperationCanceledException){Check(v.opens.Count==0,"queued input retired before open");}
        v.opens.Clear();
        try { await v.ListenAsync(_=>{},new CancellationToken(true)); }
        catch(OperationCanceledException) {}
        Check(v.opens.Count==0,"cancel before capture");
        // Exercise the actual stereo converter and telemetry with generated PCM.
        static byte[] Stereo(short left, short right)
        {
            byte[] pcm=new byte[48000*4];
            for(int i=0;i<pcm.Length;i+=4)
            {
                BitConverter.TryWriteBytes(pcm.AsSpan(i),left);
                BitConverter.TryWriteBytes(pcm.AsSpan(i+2),right);
            }
            return pcm;
        }
        var data=Stereo(12000,12000);
        var both=new DrewOrbit.Input48().Convert(data,1);
        var converter=new DrewOrbit.Input48();
        var split=converter.Convert(data.AsSpan(0,1000),1)
            .Concat(converter.Convert(data.AsSpan(1000),1));
        Check(both.Length==16000 && both.SequenceEqual(split),"48 to 16 kHz across uneven buffers");
        var left=new DrewOrbit.Input48().Convert(Stereo(12000,0),1);
        var right=new DrewOrbit.Input48().Convert(Stereo(0,12000),1);
        Check(left.SequenceEqual(right) && Math.Abs(left[^1]-6000f/32768)<0.00001f,
            "single channel contributes half amplitude");
        Check(new DrewOrbit.Input48().Convert(Stereo(12000,-12000),1).All(x=>x==0),
            "opposite channels cancel in current downmix");
        var loud=new DrewOrbit.Input48().Convert(data,4);
        Check(loud.All(x=>Math.Abs(x)<=1) && loud[^1]==1,"gain is bounded");
        var health=new DrewOrbit.MicHealth("fixture",48000,7);
        health.Observe([.998f,-.999f,1],0);
        Check(health.Details(9).Contains("2 dropped blocks · 2 clipped samples"),
            "session drop delta and clipping threshold");
        health.Observe([0],5000);
        Check(health.State(5000)=="Low input" && health.State(6301)=="Mic stalled",
            "quiet packets versus stalled input");
        var settings=new Config("B","Y",Gain:2.5f);
        var restored=JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(settings))!;
        Apply(v,restored);
        Check(v.Gain==2.5f && v.ResolveDevice!(true,-1)==0 && v.ResolveDevice(false,-1)==1,"independent preferences survive restart");
        Apply(v,restored with {Mic="A"});
        Check(v.ResolveDevice!(false,-1)==1,"changing input preserves output");
        outputs=["X"];
        v.Refresh("A","Y");
        Check(v.speakers.Id=="Y" && v.mic.Id=="A","missing output survives refresh");
        bool missing=false;
        try{v.ResolveDevice!(false,-1);}catch(IOException){missing=true;}
        Check(missing && v.ResolveDevice!(true,-1)==1,"no silent output fallback or input change");
        outputs=["Y","X"];
        Check(v.ResolveDevice!(false,-1)==0,"reconnected output moves to index zero");
        Apply(v,JsonSerializer.Deserialize<Config>("""{"Mic":"A","Gain":1.5}""")!);
        Check(v.Gain==1.5f && v.ResolveDevice!(false,0)==-1,"legacy default output");
        Apply(v,restored);
        ids=["A"];
        await Listen();
        Check(LevelCheckResult([], -1).Warning,"level check detects missing packets");
        Check(LevelCheckResult([0f,.001f], 10).Warning,"level check detects quiet input");
        Check(LevelCheckResult([.999f], 10).Warning,"level check detects clipping");
        Check(!LevelCheckResult([.1f,.3f], 10).Warning,"normal level check succeeds");
        Check(LevelCheckResult([.1f], 10).Message.Contains("Gain unchanged"),"level check promises unchanged gain");
        const string script="pause stop cancel mute";
        Check(WordEdits(script,"Pause. STOP, cancel! mute.")==0,"case and punctuation");
        Check(WordEdits(script,"close stop cancel mute")==1,"pause substitution counted");
        Check(WordEdits(script,"stop cancel cancel mute")==2,"omission and duplicate");
        Check(WordEdits(script,"")==4,"empty transcript");
        Check(ResolveControl("Close.","Pause.")=="","conflicting pause abstains");
        Check(ResolveControl("Close!","")=="" && ResolveControl("Close","do not close")=="","unverified close abstains");
        Check(ResolveControl("close","Close.")=="Close.","confirmed close preserved");
        foreach(var conflicting in new[]{"Stop.","Cancel.","Mute.","Wait.","Quiet."})
            Check(ResolveControl("Close.",conflicting)=="","conflicting close verification abstains: "+conflicting);
        Check(ResolveControl("plus","Close.")=="plus","second pass cannot introduce close");
        Check(ResolveControl("Pods.","Pause.")=="Pods.","unrelated word cannot introduce pause");
        foreach(string command in new[]{"stop","cancel","mute","wait","quiet"})
            Check(ResolveControl("uncertain",command)=="uncertain","verifier cannot invent "+command);
        foreach(string phrase in new[]{"do not close","never mute","unmute","pause","stop","close the tab","cancel","play","open settings"})
            Check(!NeedsControlCheck(phrase),"no reinterpretation of "+phrase);
        v.Language="en";
        v.WhisperModel="default";
        v.primary="Close.";
        v.verification="Pause.";
        Check(await v.Decode([1],default)=="","default route abstains on conflicting pause");
        v.verification="missing";
        v.checks=0;
        Check(await v.Decode([1],default)=="" && v.checks==1,"missing verifier cannot release close");
        v.primary="stopper";v.verification="stopper";
        Check(await v.Decode([1],default)=="stopper","ordinary stopper is not promoted to stop");
        v.primary="stob";v.verification="Stop.";
        Check(await v.Decode([1],default)=="stob","no promotion of near-match");
        v.primary="stopp";v.verification="do not stop";
        Check(await v.Decode([1],default)=="stopp","negated verification cannot promote stop");
        v.primary="Close this";v.verification="clothes";
        Check(await v.Decode([1],default)=="","awb09 conflicting close this blocked");
        v.primary="";v.verification="Stop.";
        Check(await v.Decode([1],default)=="","missing primary cannot authorize fallback");
        v.primary="Stop.";v.checks=0;
        Check(await v.Decode(new float[Rate],default)=="" && v.checks==0,"default decoder rejects digital silence");
        Check(ResolveControl("do not stop","Stop.")=="do not stop","control resolver preserves negation");
        Check(ResolveControl("don't mute","Mute.")=="don't mute","control resolver preserves contraction");
        v.primary="Mute,";v.verification="Unmute.";
        Check(await v.Decode([1],default)=="","opposite mute polarity abstains");
        int audioHints=0;
        Check(await v.Decode([1],default,()=>audioHints++)=="" && audioHints==1,"ambiguous control can prompt without returning a command");
        v.verification="Mute.";
        v.checks=0;
        Check(await v.Decode([1],default,()=>audioHints++,rejectBareAudio:true)=="" && v.checks==0 && audioHints==2,
            "streaming veto skips unnecessary verification and cannot release a control");
        Check(await v.Decode([1],default)=="Mute,","matching mute polarity preserved");
        v.primary="Unmute.";v.verification="missing";
        Check(await v.Decode([1],default)=="","missing mute verifier abstains");
        v.primary="do not close";
        v.checks=0;
        Check(await v.Decode([1],default)==v.primary && v.checks==0,"negation preserved in default route");
        v.primary="close the tab";
        Check(await v.Decode([1],default)==v.primary && v.checks==0,"qualified close unchanged");
        const string loop="Go back. go BACK! Go back";
        foreach(int length in new[]{32001,33280,40000}){
            var complete=new float[length];
            complete[0]=.1f;complete[^1]=.2f;
            v.contexts.Clear();v.firstPass="Do not mute.";
            Check(await v.ProcessWhisper(complete,"en","tiny.en",default,true)=="" &&
                v.controlSamples==length && v.contexts.SequenceEqual(new[]{1500}) && complete[^1]==.2f,
                $"full endpoint retains trailing veto and control context at {length}");
        }
        async Task Probe(string phrase,bool reject,string model="tiny.en",int size=Rate)
        {
            v.firstPass=phrase;
            v.contexts.Clear();
            var audio=new float[size];audio[0]=.1f;
            var result=await v.ProcessWhisper(audio,"en",model,default,false);
            int[] expected=[320];
            Check(v.contexts.SequenceEqual(expected) && result==(reject ? "" : phrase),
                $"decode contexts {string.Join(",",v.contexts)} for {model} {size} {phrase}");
        }
        foreach(var untouched in new[]{"Nute.","Stup","Console.","can solve","Nude.","cancelled... cancelled... cancelled..."})
            await Probe(untouched,false);
        await Probe(loop,true);
        await Probe("Step Step Step Step Step Step Step Step",true);
        await Probe("Plus... plus... plus... plus... plus... plus... plus... plus...",true);
        await Probe("Music? I I I I I I I I",true);
        await Probe("A nude, a nude, a nude, a nude, the nude",true);
        await Probe("sí sí sí, no no no, mejor mañana",false);
        await Probe("Stop Stop Stop Stop Stop Stop Stop Stop",false,size:2*Rate+1);
        await Probe("do not close. do not close. do not close.",true);
        await Probe("Open three tabs. Open three tabs. Open three tabs.",true,size:2*Rate);
        await Probe("Go back, go back.",false);
        await Probe("do not mute",false);
        await Probe("unmute",false);
        await Probe("stop stop stop stop stop stop",false);
        await Probe("Do not open it. Open it.",false);
        await Probe("Go back. Go back. Go forward.",false);
        await Probe(loop,false,"small.en");
        await Probe(loop,false,size:2*Rate+1);
        v.contexts.Clear();
        v.firstPass="Close.";v.secondPass="Pause.";
        var original=new float[Rate];
        original[1]=.5f;
        var resolved=await v.ProcessWhisper(original,"en","tiny.en",default,false);
        Check(resolved=="" && v.controlSamples==Rate+Rate/5 && original[1]==.5f &&
            v.contexts.SequenceEqual([320,1500]),"pause verification shifts only the temporary audio");
        v.contexts.Clear();
        v.firstPass=loop;v.secondPass="Close.";v.thirdPass="Pause.";
        Check(await v.ProcessWhisper(original,"en","tiny.en",default,false)=="" &&
            v.contexts.SequenceEqual([320]),"loop cannot introduce a second-pass close");
        v.contexts.Clear();
        v.thirdPass="do not close";
        Check(await v.ProcessWhisper(original,"en","tiny.en",default,false)=="" &&
            v.contexts.Count==1,"unverified recovered close abstains");
        v.contexts.Clear();
        Check(await v.ProcessWhisper(new float[Rate],"en","tiny.en",default,false)=="" && v.contexts.Count==0,"digital silence bypasses native decode");
        using var cancel=new CancellationTokenSource();
        v.contexts.Clear();
        v.firstPass=loop;
        v.afterRead=cancel.Cancel;
        bool canceled=false;
        try { await v.ProcessWhisper(original,"en","tiny.en",cancel.Token,false); }
        catch(OperationCanceledException) { canceled=true; }
        Check(canceled && v.contexts.Count==1,"cancellation prevents retry");
        await CaptureFixture.Run(Check);
        await PlaybackFixture.Run(Check);
        await StreamingFixture.Run(Check);
        await PreviewFixture.Run(Check);
        foreach(var model in v.chosenModels.Values)model.Dispose();
        Directory.Delete(Dir,true);
        return failures;
    }
}
