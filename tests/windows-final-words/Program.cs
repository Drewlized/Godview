// The final words in the real app on Windows, with the real models: the app's own installer, Voice.Decode,
// damaged and missing files, memory and time. No window, microphone or sound. The clips are made-up voices.
// Each step runs in a new process, as after a restart: fresh, damaged, missing, repaired.
using System.Diagnostics;
using System.IO;
using System.Reflection;

const BindingFlags All=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
string step=args[0],root=args[1],clips=args[2];
var app=typeof(DrewOrbit.Voice).Assembly;
int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+step+": "+name);if(!ok)failed++;}
void Say(string text)=>Console.WriteLine("     "+text);
Type Of(string name)=>app.GetType("DrewOrbit."+name,true)!;
object? Call(string type,string method,params object?[] with)=>Of(type).GetMethod(method,All)!.Invoke(null,with);
T Get<T>(object on,string property)=>(T)on.GetType().GetProperty(property,All)!.GetValue(on)!;
long Memory(){using var me=Process.GetCurrentProcess();return me.PrivateMemorySize64>>20;}

Call("AppPaths","UseIsolatedLocalDataRoot",root);
const string id="cohere-nano";
string folder=Path.Combine((string)Of("ModelStore").GetProperty("ManagedVoiceRoot",All)!.GetValue(null)!,id);
bool Present()=>(bool)Call("ModelInstaller","ComponentPresent",id)!;
bool Verified()=>(bool)Call("ModelInstaller","VerifyCohere")!;
object State()=>Call("ModelDownloads","Read",id)!;
void Install(double cancelAt=2){
    Call("ModelDownloads","Refresh");Call("ModelDownloads","Queue",id);
    for(bool asked=false;Get<bool>(State(),"Active");Thread.Sleep(20))
        if(!asked && Get<string>(State(),"Stage")=="Downloading" && Get<double>(State(),"Fraction")>cancelAt){asked=true;Call("ModelDownloads","Cancel",id);}
}
using var voice=new DrewOrbit.Voice();
var decode=typeof(DrewOrbit.Voice).GetMethod("Decode",All)!;
string Decode(float[] pcm,CancellationToken ct=default)=>((Task<string>)decode.Invoke(voice,[pcm,ct])!).GetAwaiter().GetResult();
var reader=typeof(DrewOrbit.Voice).GetField("finalWords",All)!.GetValue(null)!;
bool Ready()=>Get<bool>(reader,"Ready");
string? Problem()=>(string?)reader.GetType().GetProperty("Problem",All)!.GetValue(reader);
Task Prepare()=>(Task)Call("Voice","PrepareFinalWords")!;
var sounds=Directory.GetFiles(clips,"*.wav").Order(StringComparer.Ordinal).ToDictionary(f=>Path.GetFileNameWithoutExtension(f)!,Wav);
string Plain(string s)=>new string(s.ToLowerInvariant().Where(c=>char.IsLetterOrDigit(c)||c==' ').ToArray()).Trim();
void ReadAll(string who){
    Decode(sounds["library"]);
    foreach(var (name,pcm) in sounds){
        var times=new List<double>();string words="";
        for(int i=0;i<5;i++){var w=Stopwatch.StartNew();words=Decode(pcm);times.Add(w.Elapsed.TotalMilliseconds);}
        times.Sort();Say($"TIME {who} | {name} | {pcm.Length/16000.0:0.0} s of speech | median {times[2]:0} ms, slowest {times[^1]:0} ms | {words}");
    }
}
bool HearsStop()=>Plain(Decode(sounds["stop"]))=="stop" && Plain(Decode(sounds["stop-2"]))=="stop";

switch(step){
    case "fresh":
        foreach(string part in new[]{"vad","tiny.en","parakeet"})((Task)Call("ModelInstaller","InstallComponentAsync",part,null,CancellationToken.None)!).GetAwaiter().GetResult();
        Check(!Present() && HearsStop() && !Ready(),"without the new model, today's reads \"stop\"");
        Say($"MEMORY with today's model: {Memory()} MB");
        ReadAll("today");
        Install(.3);
        Check(Get<string>(State(),"Stage")=="Cancelled" && !Present(),"a download can be cancelled");
        Install();
        Check(Get<string>(State(),"Stage")=="Installed" && Present() && Verified(),"it goes on where it stopped, and passes its check");
        var first=Stopwatch.StartNew();string during=Decode(sounds["stop"]);
        Check(Plain(during)=="stop",$"a request right after the download is answered at once, in {first.ElapsedMilliseconds} ms");
        var load=Stopwatch.StartNew();Prepare().Wait();
        Check(Ready() && Problem()==null,$"it is used without a restart, after {load.ElapsedMilliseconds} ms more");
        Check(HearsStop(),"the new model reads \"stop\"");
        ReadAll("new");
        Say($"MEMORY with both: {Memory()} MB");
        using(var stop=new CancellationTokenSource(40)){
            var w=Stopwatch.StartNew();bool ended=false;
            try{Decode(sounds["library"],stop.Token);}catch(OperationCanceledException){ended=true;}
            w.Stop();
            Check(ended && w.ElapsedMilliseconds<200,$"a reading that isn't needed ends in {w.ElapsedMilliseconds-40} ms");
            Check(HearsStop() && Ready(),"the next one works");
        }
        break;
    case "damaged":
        string file=Path.Combine(folder,"cohere-decoder.int8.onnx");
        using(var f=new FileStream(file,FileMode.Open,FileAccess.ReadWrite)){f.Position=f.Length/2;int b=f.ReadByte();f.Position--;f.WriteByte((byte)(b^255));}
        Check(HearsStop(),"one wrong byte: \"stop\" is still read");
        for(int i=0;i<4;i++)Prepare().Wait();
        Check(!Ready() && Problem()=="InvalidDataException","the damaged model is never used");
        Check(HearsStop() && Plain(Decode(sounds["new-tab"]))=="new tab","today's model goes on");
        break;
    case "missing":
        File.Delete(Path.Combine(folder,"cohere-encoder.int8.onnx"));
        Prepare().Wait();
        Check(!Present() && !Ready() && HearsStop(),"a missing file: today's model reads");
        break;
    case "repaired":
        Install();Prepare().Wait();
        Check(Present() && Verified(),"installing again repairs both files");
        Check(Ready() && Problem()==null && HearsStop(),"and the new model reads again");
        break;
}
Console.WriteLine($"{(failed==0?"PASS":"FAIL")} step {step}");
Environment.Exit(failed);

static float[] Wav(string file){
    var b=File.ReadAllBytes(file);int at=12;
    while(System.Text.Encoding.ASCII.GetString(b,at,4)!="data")at+=8+BitConverter.ToInt32(b,at+4);
    var pcm=new float[(b.Length-at-8)/2+16000*2/5]; // The listener keeps the quiet after the last word too.
    for(int i=0;i<(b.Length-at-8)/2;i++)pcm[i]=BitConverter.ToInt16(b,at+8+i*2)/32768f;
    return pcm;
}
