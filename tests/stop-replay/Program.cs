using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using DrewOrbit;
using SherpaOnnx;

// Run from repository root. Only the pinned public/synthetic test corpus is read.
var source=JsonSerializer.Deserialize<Source>(File.ReadAllText("tests/stop-replay/source.json"))!;
var clips=JsonSerializer.Deserialize<Clip[]>(File.ReadAllText("inputs/inputs.json"))!;
using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
foreach(var clip in clips){
    if(Path.GetFileName(clip.file)!=clip.file || !clip.file.EndsWith(".wav"))throw new InvalidDataException();
    hash.AppendData(File.ReadAllBytes(Path.Combine("inputs",clip.file)));
}
if(!Convert.ToHexString(hash.GetHashAndReset()).Equals(source.sha256,StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("Corpus mismatch");

var online=new OnlineRecognizerConfig();
string Zip(string name)=>Directory.GetFiles("models/current",name+"*.onnx").Single();
online.ModelConfig.Transducer.Encoder=Zip("encoder");
online.ModelConfig.Transducer.Decoder=Zip("decoder");
online.ModelConfig.Transducer.Joiner=Zip("joiner");
online.ModelConfig.Tokens="models/current/tokens.txt";
online.ModelConfig.NumThreads=3;
using var live=new OnlineRecognizer(online);
var cfg=new OfflineRecognizerConfig();
cfg.ModelConfig.Transducer.Encoder="models/final/encoder.int8.onnx";
cfg.ModelConfig.Transducer.Decoder="models/final/decoder.int8.onnx";
cfg.ModelConfig.Transducer.Joiner="models/final/joiner.int8.onnx";
cfg.ModelConfig.ModelType="nemo_transducer";
cfg.ModelConfig.Tokens="models/final/tokens.txt";
cfg.ModelConfig.Provider="cpu";
cfg.ModelConfig.NumThreads=5;
using var local=new OfflineRecognizer(cfg);

Reading Final(float[] samples,bool pad){
    var clock=Stopwatch.StartNew();
    using var stream=local.CreateStream();
    if(pad){
        var padded=new float[2560+samples.Length+5120];
        samples.CopyTo(padded,2560);
        samples=padded;
    }
    stream.AcceptWaveform(16000,samples);
    local.Decode(stream);
    return Score(stream.Result.Text.Trim(),clock);
}

Reading Streamed(float[] samples){
    var clock=Stopwatch.StartNew();
    using var stream=live.CreateStream();
    string words="";
    for(int at=0;at<samples.Length+16000;at+=512){
        var block=new float[512];
        if(at<samples.Length)Array.Copy(samples,at,block,0,Math.Min(512,samples.Length-at));
        stream.AcceptWaveform(16000,block);
        while(live.IsReady(stream))live.Decode(stream);
        words=live.GetResult(stream).Text.Trim();
    }
    return Score(words,clock);
}

static Reading Score(string words,Stopwatch clock){
    clock.Stop();
    return new(words,StopRequest.Is(words),clock.Elapsed.TotalMilliseconds);
}

var rows=new List<Trial>();
void Measure(int index,Clip clip,bool expected){
    var samples=ReadWave(Path.Combine("inputs",clip.file));
    if(StopRequest.Is(clip.text)!=expected)throw new InvalidDataException("Label mismatch "+index);
    var stream=Streamed(samples);
    bool first=rows.Count%2==0;
    var a=Final(samples,first);
    var b=Final(samples,!first);
    rows.Add(new(index,clip,expected,samples.Length,stream,first?b:a,first?a:b));
}
var ids=Enumerable.Range(0,clips.Length).Where(i=>clips[i].kind is "command" or "babble" &&
    clips[i].text is "stop" or "wait stop" or "cancel that").ToArray();
if(ids.Length!=36 || source.controls.Length<10)throw new InvalidDataException("Incomplete comparison");
var warm=ReadWave(Path.Combine("inputs",clips[ids[0]].file));
Streamed(warm);Final(warm,false);Final(warm,true);
foreach(int i in ids)Measure(i,clips[i],true);
int next=0;
foreach(int rate in new[]{-2,2})foreach(var phrase in source.controls){
    Measure(clips.Length+next,new($"control-{next}.wav",phrase,"negative "+rate),false);
    next++;
}
File.WriteAllText("stop-replay.json",JsonSerializer.Serialize(new{source.run,source.sha256,rows}));
foreach(var group in rows.GroupBy(t=>t.Input.kind)){
    Console.WriteLine($"STOP {group.Key} n={group.Count()} zip={group.Count(t=>t.Zip.Stop)} raw={group.Count(t=>t.Raw.Stop)} padded={group.Count(t=>t.Padded.Stop)}");
}
foreach(var row in rows.Where(t=>t.Index is 293 or 301 or 302 or 307 or 315))
    Console.WriteLine($"MISSED {row.Index} zip={row.Zip.Words} raw={row.Raw.Words} padded={row.Padded.Words}");

static float[] ReadWave(string file){
    using var reader=new BinaryReader(File.OpenRead(file));
    string Id()=>new string(reader.ReadChars(4));
    if(Id()!="RIFF")throw new InvalidDataException(file);
    reader.ReadUInt32();
    if(Id()!="WAVE")throw new InvalidDataException(file);
    bool pcm=false;
    while(reader.BaseStream.Position+8<=reader.BaseStream.Length){
        var id=Id();
        int n=checked((int)reader.ReadUInt32());
        long end=reader.BaseStream.Position+n;
        if(end>reader.BaseStream.Length)throw new InvalidDataException(file);
        if(id=="fmt " && n>=16){
            pcm=reader.ReadInt16()==1 && reader.ReadInt16()==1 && reader.ReadInt32()==16000 &&
                reader.ReadInt32()==32000 && reader.ReadInt16()==2 && reader.ReadInt16()==16;
        }
        if(id=="data" && pcm && n>0 && n%2==0){
            var a=new float[n/2];
            for(int i=0;i<a.Length;i++)a[i]=reader.ReadInt16()/32768f;
            return a;
        }
        reader.BaseStream.Position=end+(n&1);
    }
    throw new InvalidDataException(file);
}
record Source(long run,string sha256,string[] controls);
record Clip(string file,string text,string kind);
record Reading(string Words,bool Stop,double Ms);
record Trial(int Index,Clip Input,bool Expected,int Samples,Reading Zip,Reading Raw,Reading Padded);
