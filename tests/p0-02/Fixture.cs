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
        return failures;
    }
}
