// Softens a voice behind the person, block by block. Without arguments: made-up sounds only.
// With a folder of 32-bit float files (in.f32): writes what comes out, to compare with another build of the model.
using System.Diagnostics;
using DrewOrbit;

int failed=0;
void Check(bool ok,string name){Console.WriteLine((ok?"ok   ":"FAIL ")+name);if(!ok)failed++;}
using var voice=new MainVoice();
float[] Through(float[] x,Func<int> size){
    voice.Reset();var got=new List<float>();
    for(int i=0;i<x.Length;){int n=Math.Min(size(),x.Length-i);var y=voice.Clean(x[i..(i+n)]);if(y.Length!=n)throw new Exception("length");got.AddRange(y);i+=n;}
    return got.ToArray();
}
if(args.Length>0){
    var clock=new Stopwatch();double seconds=0;
    foreach(var f in Directory.GetFiles(args[0],"*.in.f32")){
        var x=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(f)).ToArray();
        clock.Start();var y=Through(x.Concat(new float[MainVoice.Delay]).ToArray(),()=>512)[MainVoice.Delay..];clock.Stop();seconds+=x.Length/16000.0;
        File.WriteAllBytes(f.Replace(".in.",".out."),System.Runtime.InteropServices.MemoryMarshal.AsBytes(y.AsSpan()).ToArray());
    }
    Console.WriteLine($"{1000*clock.Elapsed.TotalSeconds/seconds:F1} ms for each second of sound");return 0;
}
var random=new Random(3);
var tone=Enumerable.Range(0,32000).Select(i=>(float)(.1*Math.Sin(i*.07)*Math.Sin(i*.0008)+.03*Math.Sin(i*.19)+.002*(random.NextDouble()-.5))).ToArray();
var whole=Through(tone,()=>tone.Length);
var packets=Through(tone,()=>512);
var odd=Through(tone,()=>random.Next(1,900));
float Off(float[] a,float[] b)=>a.Zip(b,(x,y)=>MathF.Abs(x-y)).Max();
Check(Off(whole,packets)<1e-4 && Off(whole,odd)<1e-4,"Blocks of any length give the same sound as all at once");
Check(whole.Any(v=>MathF.Abs(v)>1e-4) && whole.All(float.IsFinite),"There is sound");
Check(Off(packets,Through(tone,()=>512))==0,"After a reset nothing of the last sound is left");
Check(Through(new float[16000],()=>512).All(v=>MathF.Abs(v)<1e-4),"Silence stays silent");
Check(Through(tone.Select(v=>MathF.Sign(v)*1f).ToArray(),()=>512).All(float.IsFinite),"The loudest sound breaks nothing");
var broken=Path.GetTempFileName();var bytes=File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,MainVoice.Model));bytes[5000000]^=1;File.WriteAllBytes(broken,bytes);
try{new MainVoice(broken).Dispose();Check(false,"A damaged model is refused");}catch(InvalidDataException){Check(true,"A damaged model is refused");}finally{File.Delete(broken);}
var block=new float[512];var times=new List<double>();
for(int i=0;i<600;i++){Array.Copy(tone,i%60*512,block,0,512);var t=Stopwatch.GetTimestamp();voice.Clean(block);times.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);}
times.Sort();Console.WriteLine($"     a block of 32 ms takes {times[300]:F2} ms, the slowest of 20 {times[570]:F2} ms");
Check(times[300]<16,"It keeps up with the microphone");
Console.WriteLine(failed==0?"All passed":failed+" failed");
return failed;
