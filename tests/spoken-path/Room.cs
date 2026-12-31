using SherpaOnnx;
using System.Runtime.InteropServices;
namespace DrewOrbit;
// Made-up voices and the made-up microphone.
static class Speaker{
    internal static string Models="";
    static OfflineTts? tts;
    internal static float[] Say(string text,int who,float speed=1){
        string cache=Path.Combine(Models,"cache");Directory.CreateDirectory(cache);
        string id=text+(speed==1?"":"@"+speed);
        string file=Path.Combine(cache,who+"-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(id)))[..12]+".f32");
        if(!File.Exists(file)){
            if(tts==null){
                string k=Path.Combine(Models,"kokoro-int8-multi-lang-v1_0");var c=new OfflineTtsConfig();
                c.Model.Kokoro.Model=Path.Combine(k,"model.int8.onnx");c.Model.Kokoro.Voices=Path.Combine(k,"voices.bin");c.Model.Kokoro.Tokens=Path.Combine(k,"tokens.txt");
                c.Model.Kokoro.DataDir=Path.Combine(k,"espeak-ng-data");c.Model.Kokoro.Lang="en-us";c.Model.NumThreads=4;tts=new(c);
            }
            var g=tts.Generate(text,speed,who);var s=g.Samples;var o=new float[(int)((long)s.Length*16000/g.SampleRate)];
            for(int i=0;i<o.Length;i++){int q=(int)(i*1.5);float At(int z)=>z>0 && z+1<s.Length?.25f*s[z-1]+.5f*s[z]+.25f*s[z+1]:0;o[i]=i%2==0?At(q):(At(q)+At(q+1))/2;}
            float peak=o.Max(MathF.Abs);for(int i=0;i<o.Length;i++)o[i]*=.5f/peak;
            File.WriteAllBytes(file,MemoryMarshal.AsBytes(o.AsSpan()).ToArray());
        }
        return MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(file)).ToArray();
    }
    // "…" is a pause of about 0.6 s, "… …" about 1.2 s.
    internal static float[] Line(string text,int who,float speed=1){
        var all=new List<float>();
        foreach(var part in text.Split('…')){
            if(part.Trim()!="")all.AddRange(Trim(Say(part.Trim(),who,speed)));
            all.AddRange(new float[9600]);
        }
        return all.Take(all.Count-9600).ToArray();
    }
    static float[] Trim(float[] x){int a=0,b=x.Length;while(a<b && Math.Abs(x[a])<.01)a++;while(b>a && Math.Abs(x[b-1])<.01)b--;return x[Math.Max(0,a-800)..Math.Min(x.Length,b+800)];}
}
static class Clock{internal static long Now=1_000_000;}
// One queue stands in for the window's own thread. The clock stands still while it works.
sealed class Desk:SynchronizationContext{
    readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback d,object? s)> work=new();
    public override void Post(SendOrPostCallback d,object? s)=>work.Add((d,s));
    internal void Settle(Func<bool> busy){bool was=false;for(;;){while(work.TryTake(out var x))x.d(x.s);bool now=busy();if(!now && !was)return;if(work.TryTake(out var y,now?50:25))y.d(y.s);else if(!now)return;was=now||was;}}
}
static class Libraries{
    // Lets the app's own assembly load outside Windows. Nothing in it that needs Windows is called.
    [System.Runtime.CompilerServices.ModuleInitializer] internal static void Find()=>System.Runtime.Loader.AssemblyLoadContext.Default.Resolving+=(c,n)=>{
        foreach(var d in new[]{AppContext.BaseDirectory,Environment.GetEnvironmentVariable("WINDOWS_DESKTOP")??""}){string f=Path.Combine(d,n.Name+".dll");if(File.Exists(f))return c.LoadFromAssemblyPath(f);}
        return null;};
}
