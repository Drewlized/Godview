"""Synthetic benchmark of the production FinalSpeech path, without Whisper fallback."""
from pathlib import Path
from tempfile import TemporaryDirectory
import os
import subprocess
import sys
from english import generate, score

with TemporaryDirectory() as directory:
    root = Path(directory)
    (root / "voice").mkdir()
    (root / "voice/parakeet").symlink_to(Path(sys.argv[1]).resolve(), target_is_directory=True)
    source = Path(os.environ.get("GODVIEW_VOICE_SOURCE", str(Path(__file__).resolve().parents[2] / "src/Voice.cs"))).read_text()
    decoder = source[source.index("    static readonly Lazy<OfflineRecognizer> accurate="):source.index("    internal async Task<string> Decode(")]
    (root / "Program.cs").write_text("""using SherpaOnnx;
class Voice {
    const string Dir="voice";
""" + decoder + """
    static void Main(string[] args) {
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        var cpu=process.TotalProcessorTime;
        long allocated=GC.GetTotalAllocatedBytes(true);
        foreach(var path in args) {
            var bytes=File.ReadAllBytes(path);
            float[] samples=new float[bytes.Length/4];
            Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var text=FinalSpeech(samples,default);
            Console.WriteLine($"{path}\\t{timer.ElapsedMilliseconds}\\t{text}");
        }
        process.Refresh();
        Console.Error.WriteLine($"CPU ms: {(process.TotalProcessorTime-cpu).TotalMilliseconds:0}; peak working set bytes: {process.PeakWorkingSet64}; managed allocated bytes: {GC.GetTotalAllocatedBytes(true)-allocated}");
    }
}
""")
    (root / "Test.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup><PackageReference Include="org.k2fsa.sherpa.onnx" Version="1.13.8"/></ItemGroup></Project>""")
    subprocess.run(["dotnet","build","-c","Release"],cwd=root,check=True)
    cases=generate(root,True)
    names=sorted(cases,key=lambda n:(n.startswith("noise"),n=="silence.pcm",n))
    run=subprocess.run(["dotnet","bin/Release/net10.0/Test.dll",*names],cwd=root,check=True,capture_output=True,text=True)
    print(run.stderr)
    score(cases, [line for line in run.stdout.splitlines() if line.split("\t",1)[0] in cases])
