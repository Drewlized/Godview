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


(root / "Program.cs").write_text(r"""
using SherpaOnnx;
using Whisper.net;
using System.Text;
using System.Text.RegularExpressions;
class Probe {
    const int Rate=16000;
    static string AssetPath(string file)=>Path.GetFullPath(file);
""" + extract("static readonly Lazy<OfflineRecognizer> accurate=", "internal async Task<string> Decode(")
    + extract("static async Task<string> ReadWhisper(", "static float Meter(")
    + extract("static bool SameAudioControl(", "static bool BareClose(")
    + r"""
    static async Task Main() {
        using var factory=WhisperFactory.FromPath("ggml-tiny.en.bin");
        var files=Directory.GetFiles("pcm","*.pcm").Order().ToArray();
        if(files.Length!=129)throw new Exception("Incomplete corpus");
        foreach(var file in files) {
            var id=Path.GetFileNameWithoutExtension(file);
            var bytes=File.ReadAllBytes(file);
            var data=new float[bytes.Length/4];
            Buffer.BlockCopy(bytes,0,data,0,bytes.Length);
            var primary=id=="silence"?"":FinalSpeech(data,default);
            bool target=Regex.IsMatch(primary,@"^(?:mute|unmute)[.,!]*$",RegexOptions.IgnoreCase);
            if(!target && !id.EndsWith("03") && !id.EndsWith("05")) continue;
            var plain=await ReadWhisper(factory,data,"en",320,default);
            var context=await ReadWhisper(factory,data,"en",320,default,true);
            var full=await ReadWhisper(factory,data,"en",1500,default,true);
            Console.WriteLine($"CASE {id} | {primary} | {plain} | {context} | {full}");
        }
    }
}
""", encoding="utf-8")
