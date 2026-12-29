"""Synthetic benchmark of the production FinalSpeech path, without Whisper fallback."""
from pathlib import Path
from tempfile import TemporaryDirectory
import os
import shutil
import subprocess
import sys
from english import generate, score

with TemporaryDirectory() as directory:
    root = Path(directory)
    (root / "voice").mkdir()
    (root / "voice/parakeet").symlink_to(Path(sys.argv[1]).resolve(), target_is_directory=True)
    source = Path(os.environ.get("GODVIEW_VOICE_SOURCE", str(Path(__file__).resolve().parents[2] / "src/Voice.cs"))).read_text()
    decoder = source[source.index("    static readonly Lazy<OfflineRecognizer> accurate="):source.index("    internal async Task<string> Decode(")]
    combined = len(sys.argv)>2
    if combined:
        shutil.copyfile(sys.argv[2],root / "voice/ggml-small.en.bin")
        start=source.index("internal string Language=")
        selection=source[start:source.index("internal static readonly string[] Languages",start)]
        start=source.index("internal async Task<string> Decode(")
        decoder += selection + source[start:source.index("static float Meter(",start)]
    if combined and os.environ.get("GODVIEW_FULL_CONTEXT")=="1":
        old = "int context = Math.Clamp(data.Length / 320 + 120, 320, 1500);"
        if old not in decoder:
            raise ValueError("Encoder context experiment anchor missing")
        decoder = decoder.replace(old, "int context = 1500;")
    if combined:
        anchors = {
            "var full=await Task.Run(()=>FinalSpeech(data,ct),ct);": 'var primaryTimer=System.Diagnostics.Stopwatch.StartNew(); var full=await Task.Run(()=>FinalSpeech(data,ct),ct); Console.Error.WriteLine($"primary ms={primaryTimer.ElapsedMilliseconds} transcript={full}");',
            "try { second=await Whisper(data,ct); }": 'try { var verifyTimer=System.Diagnostics.Stopwatch.StartNew(); second=await Whisper(data,ct); Console.Error.WriteLine($"verification ms={verifyTimer.ElapsedMilliseconds} primary={full} secondary={second}"); }',
        }
        for old,new in anchors.items():
            if old not in decoder:
                raise ValueError("Diagnostic anchor missing: "+old)
            decoder=decoder.replace(old,new)
    (root / "Program.cs").write_text("""using SherpaOnnx;
using Whisper.net;
using System.Text;
using System.Text.RegularExpressions;
class Voice {
    const string Dir="voice";
    const int Rate=16000;
    readonly CancellationTokenSource shutdown=new();
    readonly SemaphoreSlim whisperGate=new(1,1);
""" + decoder + """
    static async Task Main(string[] args) {
        var v=new Voice();
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        var cpu=process.TotalProcessorTime;
        long allocated=GC.GetTotalAllocatedBytes(true);
        foreach(var path in args) {
            var bytes=File.ReadAllBytes(path);
            float[] samples=new float[bytes.Length/4];
            Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);
            Console.Error.WriteLine($"sample={path} frames={samples.Length} peak={samples.Select(Math.Abs).DefaultIfEmpty().Max()}");
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var text=""" + ("await v.Whisper(samples,default)" if combined and os.environ.get("GODVIEW_VERIFIER_ONLY")=="1" else "await v.Decode(samples,default)" if combined else "FinalSpeech(samples,default)") + """;
            Console.WriteLine($"{path}\\t{timer.ElapsedMilliseconds}\\t{text}");
        }
        process.Refresh();
        Console.Error.WriteLine($"CPU ms: {(process.TotalProcessorTime-cpu).TotalMilliseconds:0}; peak working set bytes: {process.PeakWorkingSet64}; managed allocated bytes: {GC.GetTotalAllocatedBytes(true)-allocated}");
    }
}
""")
    (root / "Test.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><PackageReference Include="org.k2fsa.sherpa.onnx" Version="1.13.8"/><PackageReference Include="Whisper.net" Version="1.9.6"/><PackageReference Include="Whisper.net.Runtime" Version="1.9.6"/></ItemGroup></Project>""")
    subprocess.run(["dotnet","build","-c","Release"],cwd=root,check=True)
    cases=generate(root,True)
    # Preserve original samples; independently vary leading/trailing context.
    import hashlib
    padding = int(os.environ.get("GODVIEW_PADDING_MS","0"))
    pre = int(os.environ.get("GODVIEW_PRE_MS",str(padding)))
    post = int(os.environ.get("GODVIEW_POST_MS",str(padding)))
    if not all(0 <= n <= 1000 for n in (pre,post)):
        raise ValueError("Padding must be 0-1000 ms")
    for name in cases:
        path = root / name
        original = path.read_bytes()
        if len(original)%4:
            raise ValueError("Malformed float PCM: "+name)
        print("PCM",name,"sha256",hashlib.sha256(original).hexdigest(),"frames",len(original)//4)
        path.write_bytes(bytes(64*pre)+original+bytes(64*post))
    print("Padding pre/post ms:",pre,post)
    names=sorted(cases,key=lambda n:(n.startswith("noise"),n=="silence.pcm",n))
    run=subprocess.run(["dotnet","bin/Release/net10.0/Test.dll",*names],cwd=root,check=True,capture_output=True,text=True)
    print(run.stderr)
    score(cases, [line for line in run.stdout.splitlines() if line.split("\t",1)[0] in cases])
