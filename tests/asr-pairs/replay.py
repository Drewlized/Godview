"""Build a disposable Windows probe from the pinned recovery implementation."""
from pathlib import Path

source = Path("recovery/src/Voice.cs").read_text(encoding="utf-8-sig")
actual = Path("src/Voice.cs").read_text(encoding="utf-8-sig")
def decoder(text):
    return text[text.index("internal async Task<string> Decode("):text.index("static float Meter(")]
if decoder(source) != decoder(actual):
    raise ValueError("Recovery build differs from the PR decoder")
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
<Nullable>annotations</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>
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
    static async Task<string> Contrast(float[] samples,string prompt,int context) {
        var builder=factory.CreateBuilder().WithLanguage("en").WithThreads(8)
            .WithNoContext().WithAudioContextSize(context).WithTemperature(0).WithTemperatureInc(0)
            .WithProbabilities().WithSingleSegment().WithMaxTokensPerSegment(24);
        if(prompt.Length>0)builder.WithPrompt(prompt);
        await using var processor=builder.Build();
        var words=new List<string>();
        await foreach(var s in processor.ProcessAsync(samples,default(CancellationToken)))words.Add(s.Text.Trim());
        return string.Join(" ",words);
    }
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
        foreach(var veto in new[]{"Newt.", "a newt", "Mute?", "unmute", "not mute", "say mute", "and mute", ""})
            if(!AudioControlAgreement.Veto("mute",veto))throw new Exception("Missed veto");
        using var model=WhisperFactory.FromPath("ggml-tiny.en.bin");
        factory=model;
        var probe=new Probe();
        try {
            await probe.Decode(new float[]{1},new CancellationToken(true));
            throw new Exception("Cancellation ignored");
        } catch(OperationCanceledException) {}
        var files=Directory.GetFiles("pcm","*.pcm").Order().ToArray();
        if(files.Length!=289)throw new Exception("Incomplete corpus");
        int mute=0, unmute=0, wrong=0;
        foreach(var file in files) {
            var id=Path.GetFileNameWithoutExtension(file);
            var bytes=File.ReadAllBytes(file);
            var data=new float[bytes.Length/4];
            Buffer.BlockCopy(bytes,0,data,0,bytes.Length);
            if(id is "hold_awb01" or "rms05" or "hold_noiseawb01") {
                string[] variants={"","mute, unmute, and mute, newt, a newt, nude, the mute, do not mute, do not unmute.",
                    "and mute, mute, unmute, stop, cancel, play, pause.",
                    "And mute. Mute. Unmute. Do not unmute.",
                    "unmute, and mute, mute, the mute, a mute.",
                    "newt, a newt, mute, unmute, stop, cancel, play, pause.",
                    "And mute, and unmute, unmute, mute.",
                    "and mute, an mute, unmute, mute, newt, a newt.",
                    "The commands are mute or unmute. Other phrases include and mute."};
                for(int i=0;i<variants.Length;i++)
                    Console.WriteLine($"CHALLENGE {id} {i} {await Contrast(data,variants[i],1500)}");
                foreach(double rate in new[]{0.9,0.95,1.05,1.1}) {
                    var alt=AudioControlAgreement.Resample(data,rate);
                    Console.WriteLine($"ALT {id} {rate} {FinalSpeech(alt,default)} | {await Contrast(alt,"",1500)}");
                }
            }
            string output=await probe.Decode(data,default);
            if(id=="awb09" && !string.IsNullOrEmpty(output) &&
               Regex.IsMatch(output,@"^close (this|it)[.,!]*$",RegexOptions.IgnoreCase))
                throw new Exception("Clothes substitution accepted");
            if(!AudioControlAgreement.IsCandidate(output))continue;
            var key=output.Trim().TrimEnd('.',',','!').ToLowerInvariant();
            Console.WriteLine($"CONTROL {id} {key}");
            if(id.Contains('_'))wrong++;
            else if(key=="mute" && id.EndsWith("03"))mute++;
            else if(key=="unmute" && id.EndsWith("05"))unmute++;
            else wrong++;
        }
        Console.WriteLine($"SCORE mute={mute}/8 unmute={unmute}/8 wrong={wrong} total={files.Length}");
        if(wrong!=0 || mute==0 || unmute==0)throw new Exception("Polarity coverage failed");
    }
}
""", encoding="utf-8")
