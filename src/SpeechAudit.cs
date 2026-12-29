using NAudio.Wave;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
namespace DrewOrbit;
static class SpeechAudit {
    static async Task SelectorSmoke(){
        using var log=new StreamWriter("model-selector-smoke.txt"){AutoFlush=true};
        try {
            if(!Voice.SupportsWhisperModel("small.en") || !Voice.SupportsWhisperModel("large-v3-turbo") || Voice.SupportsWhisperModel("../small.en")) throw new Exception("Model ID validation failed.");
            using var voice=new Voice();
            voice.Language="es"; voice.WhisperModel="small.en";
            try { await voice.Decode(new float[16000],default); throw new Exception("English-only incompatibility was accepted."); }
            catch(InvalidOperationException) { log.WriteLine("PASS English-only language guard"); }
            voice.Language="en"; voice.WhisperModel="../small.en";
            try { await voice.Decode(new float[16000],default); throw new Exception("Unsupported model was accepted."); }
            catch(ArgumentException) { log.WriteLine("PASS unsupported model guard"); }
            using var reader=new RawSourceWaveStream(new MemoryStream(Voice.WindowsVoice("Open YouTube",1,16000)),new WaveFormat(16000,16,1));
            var samples=new float[(int)(reader.TotalTime.TotalSeconds*16000)+16000];
            int count=reader.ToSampleProvider().Read(samples,0,samples.Length); Array.Resize(ref samples,count);
            foreach(var id in new[]{"small.en","large-v3-turbo"}) {
                if(!File.Exists(Path.Combine(AppContext.BaseDirectory,"voice","ggml-"+id+".bin"))) { log.WriteLine("SKIP missing "+id); continue; }
                voice.WhisperModel=id; var timer=Stopwatch.StartNew();
                string decoded=await voice.Decode(samples,default);
                log.WriteLine(id+" "+timer.ElapsedMilliseconds+"ms: "+decoded);
                if(string.IsNullOrWhiteSpace(decoded)) throw new Exception("Empty synthetic transcription for "+id);
            }
            log.WriteLine("PASS selector smoke");
        } catch(Exception ex) { log.WriteLine("FAIL "+ex); throw; }
    }
    internal static async Task Benchmark(){
        if(Environment.GetEnvironmentVariable("ORBIT_MODEL_SMOKE")=="1") { await SelectorSmoke(); return; }
        using var log=new StreamWriter("languages.txt"){AutoFlush=true};
        using var voice=new Voice();
        static string[] Words(string s)=>System.Text.RegularExpressions.Regex.Matches(s.ToLowerInvariant(),@"[\p{L}\d]+").Select(m=>m.Value).ToArray();
        foreach(string code in new[]{"en","es","fr","de"}){
            var bytes=File.ReadAllBytes(code+".pcm");var data=new float[bytes.Length/4+6400];Buffer.BlockCopy(bytes,0,data,12800,bytes.Length);
            var reference=Words(File.ReadLines(code+".txt").First());
            foreach(string lang in code=="en"?new[]{"en","small","auto"}:new[]{code,"auto"}){
                voice.Language=lang=="small"?"en":lang;var timer=Stopwatch.StartNew();
                var text=lang=="small"?await voice.Whisper(data,default):await voice.Decode(data,default);
                var result=Words(text);
                var d=Enumerable.Range(0,result.Length+1).ToArray();
                foreach(var word in reference){int old=d[0]++;for(int i=1;i<=result.Length;i++){int t=d[i];d[i]=Math.Min(Math.Min(d[i]+1,d[i-1]+1),old+(result[i-1]==word?0:1));old=t;}}
                log.WriteLine($"{code} {lang} {data.Length/16}ms audio {timer.ElapsedMilliseconds}ms decode edits {d[^1]}/{reference.Length} {text[..Math.Min(42,text.Length)]}");
            }
        }
    }
    internal static async Task Listen(){
        using var log=new StreamWriter("mic-audit.txt"){AutoFlush=true};
        using var voice=new Voice();AudioSetup.Restore(voice);
        using var engine=new Streaming();
        using var ct=new CancellationTokenSource();
        var timer=Stopwatch.StartNew();
        int count=0,clipped=0;float peak=0;long previous=0,gap=0;
        var rms=new List<double>();
        var finals=new List<(string first,float[] audio)>();
        string Match(string s)=>Desktop.Destination(s)=="Facebook"?"facebook":Intent.MicCheck(s)?"mic-check":s.Contains("back",StringComparison.OrdinalIgnoreCase)?"back":s.Contains("open",StringComparison.OrdinalIgnoreCase)&&s.Contains("this",StringComparison.OrdinalIgnoreCase)?"open-this":"other";
        engine.Observe=b=>{
            long now=timer.ElapsedMilliseconds;if(previous!=0)gap=Math.Max(gap,now-previous);previous=now;
            double sum=0;
            foreach(var v in b){count++;peak=Math.Max(peak,Math.Abs(v));if(Math.Abs(v)>=.9999)clipped++;sum+=v*v;}
            rms.Add(Math.Sqrt(sum/b.Length));
        };
        log.WriteLine($"input {voice.InputDevice} gain {voice.Gain} 16000Hz mono PCM16");
        ct.CancelAfter(22000);
        try{await engine.Listen(voice,(s,done,b)=>{
            log.WriteLine($"{timer.ElapsedMilliseconds}ms {(done?"endpoint":"partial")} {s.Length} chars intent {Match(s)}");
            if(done)finals.Add((s,b));
        },_=>{},ct.Token);}catch(OperationCanceledException){}
        log.WriteLine($"samples {count} peak {peak:F4} clipped {clipped} dropped {engine.Dropped} longest callback gap {gap}ms noise p10 RMS {rms.Order().Skip(rms.Count/10).FirstOrDefault():F5}");
        foreach(var f in finals){
            timer.Restart();string d=await voice.Decode(f.audio,default);
            log.WriteLine($"refined {Match(d)} {timer.ElapsedMilliseconds}ms equivalent {string.Equals(f.first.Trim('.','?'),d.Trim('.','?'),StringComparison.OrdinalIgnoreCase)}");
        }
    }
}
