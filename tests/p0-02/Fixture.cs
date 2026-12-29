// check.py inserts the production methods. Only the platform and unrelated services are faked.
namespace NAudio { class MmException : Exception {} }
static class ListeningCue { public static bool Enabled; }
class Voice
{
    // METHODS
    static string[] ids = ["A", "B"];
    static int waveInGetNumDevs() => ids.Length;
    static int waveOutGetNumDevs() => 0;
    static string Identity(bool mic, int i) => ids[i];
    static List<Endpoint> ListEndpoints(bool mic) =>
        [new(-1,"","Windows default"), ..ids.Select((id,i)=>new Endpoint(i,id,"Same label"))];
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
    Task<string> Decode(float[] data,CancellationToken ct) => Task.FromResult("unexpected");
    List<int> opens=[];
    bool fail;
    Task<float[]> Capture(Action<float> meter,TaskCompletionSource done,CancellationToken ct,int index)
    {
        opens.Add(index);
        if(fail && index>=0) throw new NAudio.MmException();
        return Task.FromResult(Array.Empty<float>());
    }

    // Isolate the retry policy from native inference. english.py exercises real inference.
    const int Rate=16000;
    List<int> contexts=[];
    string firstPass="";
    Action? afterRead;
    string ChosenWhisper(string id,string lang) => id;
    Task<string> ReadWhisper(string model,float[] data,string lang,int context,CancellationToken ct)
    {
        contexts.Add(context);
        afterRead?.Invoke();
        return Task.FromResult(contexts.Count==1 ? firstPass : "second pass");
    }

    static async Task<int> Main()
    {
        var v=new Voice();
        int failures=0;
        void Check(bool ok,string name)
        {
            Console.WriteLine((ok?"PASS ":"FAIL ")+name);
            if(!ok) failures++;
        }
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
        const string loop="Go back. go BACK! Go back";
        async Task Probe(string phrase,bool retry,string model="tiny.en",int size=Rate)
        {
            v.firstPass=phrase;
            v.contexts.Clear();
            var result=await v.ProcessWhisper(new float[size],"en",model,default);
            int[] expected=retry ? [320,1500] : [320];
            Check(v.contexts.SequenceEqual(expected) && result==(retry ? "second pass" : phrase),
                $"decode contexts {string.Join(",",v.contexts)} for {model} {size} {phrase}");
        }
        await Probe(loop,true);
        await Probe("Open three tabs. Open three tabs. Open three tabs.",true,size:2*Rate);
        await Probe("Go back, go back.",false);
        await Probe("stop stop stop stop stop stop",false);
        await Probe("Do not open it. Open it.",false);
        await Probe("Go back. Go back. Go forward.",false);
        await Probe(loop,false,"small.en");
        await Probe(loop,false,size:2*Rate+1);
        using var cancel=new CancellationTokenSource();
        v.contexts.Clear();
        v.firstPass=loop;
        v.afterRead=cancel.Cancel;
        bool canceled=false;
        try { await v.ProcessWhisper(new float[Rate],"en","tiny.en",cancel.Token); }
        catch(OperationCanceledException) { canceled=true; }
        Check(canceled && v.contexts.Count==1,"cancellation prevents retry");
        return failures;
    }
}
