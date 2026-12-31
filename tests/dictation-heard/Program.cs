using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using DrewOrbit;
using SherpaOnnx;
// Speaks made-up dictations of 30 seconds and longer with made-up voices, reads them the way the app does (a
// sentence ends at a pause, words so far every 0.3 seconds) and counts wrong words against the wanted text.
// dictation-heard <kokoro folder> <parakeet folder> [recordings.tsv]   recordings: file.f32 <tab> words
string kokoro=args[0],parakeet=args[1];
var rc=new OfflineRecognizerConfig();
rc.ModelConfig.Transducer.Encoder=Path.Combine(parakeet,"encoder.int8.onnx");rc.ModelConfig.Transducer.Decoder=Path.Combine(parakeet,"decoder.int8.onnx");
rc.ModelConfig.Transducer.Joiner=Path.Combine(parakeet,"joiner.int8.onnx");rc.ModelConfig.Tokens=Path.Combine(parakeet,"tokens.txt");rc.ModelConfig.ModelType="nemo_transducer";rc.ModelConfig.NumThreads=int.Parse(Environment.GetEnvironmentVariable("THREADS")??"4");
var reader=new OfflineRecognizer(rc);double reading=0,longest=0;
Reading Read(float[] s){var w=Stopwatch.StartNew();using var st=reader.CreateStream();st.AcceptWaveform(16000,s);reader.Decode(st);var r=st.Result;double t=w.Elapsed.TotalSeconds;reading+=t;longest=Math.Max(longest,t);return new(r.Text,r.Tokens,r.Timestamps);}
OfflineTts? tts=null;
float[] Speak(string text,int who,float speed){
    if(tts==null){var c=new OfflineTtsConfig();c.Model.Kokoro.Model=Path.Combine(kokoro,"model.int8.onnx");c.Model.Kokoro.Voices=Path.Combine(kokoro,"voices.bin");c.Model.Kokoro.Tokens=Path.Combine(kokoro,"tokens.txt");
        c.Model.Kokoro.DataDir=Path.Combine(kokoro,"espeak-ng-data");c.Model.Kokoro.Lang="en-us";c.Model.NumThreads=4;tts=new(c);}
    var g=tts.Generate(text,speed,who);var x=g.Samples;var o=new float[(int)((long)x.Length*16000/g.SampleRate)];
    for(int i=0;i<o.Length;i++){int q=(int)(i*1.5);float At(int z)=>z>0 && z+1<x.Length?.25f*x[z-1]+.5f*x[z]+.25f*x[z+1]:0;o[i]=i%2==0?At(q):(At(q)+At(q+1))/2;}
    int a=0,b=o.Length;while(a<b && Math.Abs(o[a])<.01)a++;while(b>a && Math.Abs(o[b-1])<.01)b--;
    return o[Math.Max(0,a-800)..Math.Min(o.Length,b+800)];
}
if(Environment.GetEnvironmentVariable("BREATH") is {} breath)Dictation.Breath=int.Parse(breath);
var random=new Random(7);int Streaming_Long=int.Parse(Environment.GetEnvironmentVariable("LONG")??"14")*16000;
// SOUNDS=<folder> keeps the made-up voices for the next run. PART=1/4 takes every fourth text.
float[] Take(string line,int who,float speed){
    if(Environment.GetEnvironmentVariable("SOUNDS") is not {} kept)return Make(line,who,speed);
    string file=Path.Combine(kept,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(line+who+speed)))[..16]+".f32");
    if(!File.Exists(file)){Directory.CreateDirectory(kept);File.WriteAllBytes(file,MemoryMarshal.AsBytes<float>(Make(line,who,speed)).ToArray());}
    return MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(file)).ToArray();
}
float[] Make(string line,int who,float speed){
    var all=new List<float>(new float[6400]);
    foreach(Match m in Regex.Matches(line,@"[^…/]+|[…/]")){
        string p=m.Value.Trim();if(p=="")continue;
        if(p is "…" or "/")all.AddRange(new float[p=="…"?11200:6400]);else all.AddRange(Speak(p,who,speed));
    }
    all.AddRange(new float[16000]);
    for(int i=0;i<all.Count;i++)all[i]+=(float)(random.NextDouble()*2-1)*.0006f;
    return all.ToArray();
}
// Sentences the way Streaming.Feed cuts them.
(string Final,int Flicker,double Delay) Dictate(float[] pcm){
    var d=new Dictation("",Read);var box=new Box();var typist=new DictationTypist(box);
    var rec=new List<float>();int quiet=0,voiced=0,readAt=0;double next=0;double floor=.00055;double now=0;
    for(int at=0;at+512<=pcm.Length;at+=512){
        var b=pcm.AsSpan(at,512);rec.AddRange(b);now=at/16000.0;
        double e=0;foreach(var v in b)e+=v*v;double rms=Math.Sqrt(e/512);floor=Math.Clamp(floor+(rms-floor)*(rms<floor?.12:.0018),.0001,.008);
        if(rms>Math.Max(.0015,floor*2.25)){voiced+=512;quiet=0;}else quiet+=512;
        if(quiet==0 && voiced>2400 && rec.Count>=6400 && rec.Count<=320000 && rec.Count-readAt>=4800 && now>=next){
            readAt=rec.Count;var w=Stopwatch.StartNew();var r=Read(rec.ToArray());next=now+w.Elapsed.TotalSeconds*3;
            d.Hear(Settled(r,rec.Count/16000f));typist.Update(d.Text);
        }
        int words=voiced/4800;int gap=rec.Count<Streaming_Long?words>=9?9600:5120:rec.Count<20*16000?3200:1600;
        if(voiced>=3072 && (quiet>=gap || rec.Count>=24*16000)){
            d.Ended();d.Finish(rec.ToArray());typist.Update(d.Text);rec.Clear();quiet=voiced=readAt=0;
        }else if(voiced==0 && rec.Count>4800)rec.RemoveRange(0,rec.Count-4800);
    }
    if(voiced>=1500){d.Ended();d.Finish(rec.ToArray());typist.Update(d.Text);}
    if(box.Text!=d.Text)Console.WriteLine("   THE BOX IS DIFFERENT: "+box.Text);
    return(d.Text,box.Taken,0);
}
static string Settled(Reading r,float length){
    int keep=r.Tokens.Length;for(int i=0;i<keep;i++)if(r.Times[i]>length-.32f){for(keep=i;keep>0 && r.Tokens[keep][0]!=' ';)keep--;break;}
    return keep==r.Tokens.Length?r.Text.Trim():string.Concat(r.Tokens.Take(keep)).Trim().TrimEnd(',','.','?','!');
}
static int Distance(string[] a,string[] b){var row=Enumerable.Range(0,b.Length+1).ToArray();for(int i=1;i<=a.Length;i++){int d=row[0];row[0]=i;for(int j=1;j<=b.Length;j++){int t=row[j];row[j]=Math.Min(Math.Min(row[j],row[j-1])+1,d+(a[i-1]==b[j-1]?0:1));d=t;}}return row[b.Length];}
static string[] Plain(string s)=>Regex.Replace(s.ToLowerInvariant().Replace("’","'"),@"[^\p{L}\p{N}'$%@.:]+|[.:](?!\w)"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);
static string[] Exact(string s)=>s.Replace("\n"," ⏎ ").Split(' ',StringSplitOptions.RemoveEmptyEntries);
int n=0,wrong=0,marks=0,total=0,exact=0,raw=0;double seconds=0;
void Score(string name,string want,float[] pcm,bool words){
    double before=reading;var r=Dictate(pcm);double cost=reading-before;
    string got=r.Final;
    // Books are written without marks and digits, so only plain words can be compared.
    var a=words?Regex.Replace(want.ToLowerInvariant(),@"[^a-z']+"," ").Trim().Split(' '):Plain(want);
    var b=words?Regex.Replace(got.ToLowerInvariant(),@"[^a-z']+"," ").Trim().Split(' '):Plain(got);
    int bad=Distance(a,b),marked=Distance(Exact(want),Exact(got));
    n++;wrong+=bad;total+=a.Length;exact+=Exact(want).Length;marks+=marked;seconds+=pcm.Length/16000.0;
    Console.WriteLine($"{name}: {pcm.Length/16000} s, {bad} of {a.Length} words wrong, {marked} with marks and capitals, {r.Flicker} letters taken back, reading {cost/(pcm.Length/16000.0):0.00} of real time");
    if(bad>0 || Environment.GetEnvironmentVariable("ALL")!=null)Console.WriteLine("   "+got.Replace("\n","⏎"));
}
if(args.Length>2)foreach(var line in File.ReadLines(args[2])){var f=line.Split('\t');Score(Path.GetFileName(f[0]),f[1],MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(f[0])).ToArray(),true);}
else{
    int[] voices=[3,16,21,26,2,20,11,24];int k=0;int.TryParse(Environment.GetEnvironmentVariable("ROUNDS")??"1",out int rounds);
    foreach(var line in File.ReadLines(Environment.GetEnvironmentVariable("TEXTS")??Path.Combine(AppContext.BaseDirectory,"dictations.txt")).Where(l=>l.Length>0 && l[0]!='#')){
        var f=line.Split("|||");
        if(Environment.GetEnvironmentVariable("PART")?.Split('/') is {} part && k%int.Parse(part[1])!=int.Parse(part[0])%int.Parse(part[1])){k++;continue;}
        for(int i=0;i<rounds;i++){int who=voices[(k+i*3)%8];Score($"text {k+1}, voice {who}",f[1].Trim().Replace("\\n","\n"),Take(f[0],who,i%3==1?1.2f:1f),false);}
        k++;
    }
}
Console.WriteLine($"{n} dictations, {seconds/60:0.0} minutes: {wrong} of {total} words wrong ({100.0*wrong/total:0.0} %), {marks} of {exact} with marks and capitals ({100.0*marks/exact:0.0} %). Longest reading {longest:0.0} s.");
sealed class Box:IDictationBox{internal string Text="";internal int Taken;public string? Before(int most)=>Text[Math.Max(0,Text.Length-most)..];public bool Touched()=>false;public bool? Selected=>false;public bool Write(string gone,string words){int back=gone.Length;Text=Text[..^back]+words;Taken+=back;return true;}}
