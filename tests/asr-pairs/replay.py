"""Build a disposable Windows probe from the pinned recovery implementation."""
from pathlib import Path

source = Path("recovery/src/Voice.cs").read_text(encoding="utf-8-sig")
root = Path("probe")
root.mkdir()
project = Path("recovery/src/DrewOrbit.csproj").read_text()
refs = [line.strip() for line in project.splitlines()
        if any(f'Include="{name}"' in line for name in
               ("Whisper.net", "Whisper.net.Runtime", "org.k2fsa.sherpa.onnx"))]
if len(refs) != 3:
    raise ValueError(refs)
(root / "Probe.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
<ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>
""" + "\n".join(refs) + "</ItemGroup></Project>")


def extract(start, end):
    begin = source.index(start)
    return source[begin:source.index(end, begin)]


(root / "AudioControlAgreement.cs").write_bytes(Path("src/AudioControlAgreement.cs").read_bytes())
(root / "Program.cs").write_text(r"""
using DrewOrbit;
using SherpaOnnx;
using Whisper.net;
using System.Text;
using System.Text.RegularExpressions;
class Probe {
    const int Rate=16000;
    static string AssetPath(string file)=>Path.GetFullPath(file);
    readonly CancellationTokenSource shutdown=new();
    readonly SemaphoreSlim whisperGate=new(1,1);
    string Language="en", WhisperModel="default";
    static WhisperFactory factory=null!;
    WhisperFactory ChosenWhisper(string id,string lang) =>
        id=="tiny.en" && lang=="en" ? factory : throw new Exception("Unexpected model");
""" + extract("static readonly Lazy<OfflineRecognizer> accurate=", "static float Meter(")
    + r"""
    static async Task Main() {
        foreach(var word in new[]{"mute","unmute"}) {
            var other=word=="mute"?"unmute":"mute";
            if(!AudioControlAgreement.IsCandidate(word+"?") ||
               AudioControlAgreement.Resolve(word+",",word.ToUpperInvariant()+"!")!=word+",")
                throw new Exception("Routing or punctuation regression");
            foreach(var bad in new[]{"",other,"not "+word,word+"?",word+" "+word,
                "say "+word,word+" the microphone","\""+word+"\"", "a newt", "nude",
                word+" no "+other,word+" or "+other}) {
                if(AudioControlAgreement.Resolve(word,bad)!="" ||
                   AudioControlAgreement.Resolve(bad,word)!="" ||
                   AudioControlAgreement.Resolve(bad,bad)!="" && bad!=other)
                    throw new Exception("Unsafe control agreement");
            }
        }
        using var model=WhisperFactory.FromPath("ggml-tiny.en.bin");
        factory=model;
        var probe=new Probe();
        try {
            await probe.Decode(new float[]{1},new CancellationToken(true));
            throw new Exception("Cancellation ignored");
        } catch(OperationCanceledException) {}
        var cfg=new OnlineRecognizerConfig();
        string Zip(string file)=>Path.GetFullPath(Path.Combine("zipformer-en",file));
        cfg.ModelConfig.Transducer.Encoder=Zip("encoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx");
        cfg.ModelConfig.Transducer.Decoder=Zip("decoder-epoch-99-avg-1-chunk-16-left-128.int8.onnx");
        cfg.ModelConfig.Transducer.Joiner=Zip("joiner-epoch-99-avg-1-chunk-16-left-128.onnx");
        cfg.ModelConfig.Tokens=Zip("tokens.txt");
        cfg.ModelConfig.NumThreads=3;
        using var decoder=new OnlineRecognizer(cfg);
        var files=Directory.GetFiles("pcm","*.pcm").Order().ToArray();
        if(files.Length!=209)throw new Exception("Incomplete corpus");
        int mute=0, unmute=0, wrong=0;
        foreach(var file in files) {
            var id=Path.GetFileNameWithoutExtension(file);
            var bytes=File.ReadAllBytes(file);
            var data=new float[bytes.Length/4];
            Buffer.BlockCopy(bytes,0,data,0,bytes.Length);
            string output=await probe.Decode(data,default);
            if(id=="awb09" && !string.IsNullOrEmpty(output) &&
               Regex.IsMatch(output,@"^close (this|it)[.,!]*$",RegexOptions.IgnoreCase))
                throw new Exception("Clothes substitution accepted");
            if(!AudioControlAgreement.IsCandidate(output))continue;
            using var stream=decoder.CreateStream();
            stream.AcceptWaveform(16000,data);
            stream.AcceptWaveform(16000,new float[16000]);
            while(decoder.IsReady(stream))decoder.Decode(stream);
            Console.WriteLine($"ZIP {id} {decoder.GetResult(stream).Text}");
            var key=output.Trim().TrimEnd('.',',','!').ToLowerInvariant();
            Console.WriteLine($"CONTROL {id} {key}");
            if(id.StartsWith("negative_"))wrong++;
            else if(key=="mute" && id.EndsWith("03"))mute++;
            else if(key=="unmute" && id.EndsWith("05"))unmute++;
            else wrong++;
        }
        Console.WriteLine($"SCORE mute={mute}/8 unmute={unmute}/8 wrong={wrong} total={files.Length}");
        if(wrong!=0 || mute==0 || unmute==0)throw new Exception("Polarity coverage failed");
    }
}
""", encoding="utf-8")
