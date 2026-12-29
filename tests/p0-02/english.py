"""Offline synthetic English benchmark. See README.md for the local model and prerequisites."""
from array import array
from pathlib import Path
from tempfile import TemporaryDirectory
import hashlib
import os
import random
import re
import shutil
import statistics
import subprocess
import sys

phrases = [
    "open youtube", "open facebook", "go back", "stop", "cancel",
    "scroll down twice", "do not open youtube", "show the desktop",
    "open notepad", "play the second video", "pause", "wait", "mute",
    "open settings", "click the blue button", "please open wikipedia",
    "go forward", "open three tabs",
]


def distance(reference, result):
    row = list(range(len(result) + 1))
    for word in reference:
        previous = row
        row = [previous[0] + 1]
        for j, actual in enumerate(result):
            row.append(min(row[-1] + 1, previous[j+1] + 1, previous[j] + (word != actual)))
    return row[-1]


def prepare(root, model):
    if hashlib.sha256(model.read_bytes()).hexdigest() != "921e4cf8686fdd993dcd081a5da5b6c365bfde1162e72b08d75ac75289920b1f":
        raise ValueError("Expected original ggml-tiny.en.bin")
    (root / "voice").mkdir()
    shutil.copyfile(model, root / "voice/ggml-tiny.en.bin")
    source = Path(os.environ.get("GODVIEW_VOICE_SOURCE", str(Path(__file__).resolve().parents[2] / "src/Voice.cs"))).read_text(encoding="utf-8")
    start = source.index("internal string Language=")
    selection = source[start:source.index("internal static readonly string[] Languages", start)]
    start = source.index("internal async Task<string> Whisper(")
    decoder = source[start:source.index("static float Meter(", start)]
    (root / "Program.cs").write_text("""using System.Text;
using System.Text.RegularExpressions;
using Whisper.net;
class Voice {
    const int Rate=16000;
    static readonly string Dir="voice";
    readonly CancellationTokenSource shutdown=new();
    readonly SemaphoreSlim whisperGate=new(1,1);
""" + selection + decoder + """
    static async Task Main(string[] args) {
        var v=new Voice{WhisperModel="tiny.en"};
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        var cpuStart=process.TotalProcessorTime;
        long allocations=GC.GetTotalAllocatedBytes(true);
        foreach(var path in args) {
            var bytes=File.ReadAllBytes(path);
            float[] samples=new float[bytes.Length/4];
            Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            string text=await v.Whisper(samples,default);
            Console.WriteLine($"{path}\\t{timer.ElapsedMilliseconds}\\t{text}");
        }
        process.Refresh();
        Console.Error.WriteLine($"Benchmark CPU ms: {(process.TotalProcessorTime-cpuStart).TotalMilliseconds:0}; peak working set bytes: {process.PeakWorkingSet64}; managed allocated bytes: {GC.GetTotalAllocatedBytes(true)-allocations}");
        foreach(var model in v.chosenModels.Values) model.Dispose();
    }
}
""", encoding="utf-8")
    (root / "Test.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup>
<ItemGroup>
<PackageReference Include="Whisper.net" Version="1.9.6"/>
<PackageReference Include="Whisper.net.Runtime" Version="1.9.6"/>
</ItemGroup></Project>""", encoding="utf-8")
    subprocess.run(["dotnet", "build", "-c", "Release"], cwd=root, check=True)


controls = ["pause", "stop", "cancel", "mute", "close", "unmute", "play", "do not close",
            "close the tab", "clothes", "music", "pass", "do not stop", "new", "resume", "do not mute"]


def generate(root, control_suite=False):
    cases = {}
    voices = ("rms", "slt", "awb", "kal16") if control_suite else ("rms", "slt")
    for voice in voices:
        for i, phrase in enumerate(controls if control_suite else phrases):
            pcm = subprocess.check_output([
                "ffmpeg", "-loglevel", "error", "-f", "lavfi", "-i",
                f"flite=text={phrase}:voice={voice}", "-af", "adelay=200,apad=pad_dur=0.4",
                "-ar", "16000", "-f", "f32le", "-",
            ])
            rng = random.Random(100+i)
            noisy = array("f", (x + rng.uniform(-.006, .006) for x in array("f", pcm)))
            for prefix, data in [("", pcm), ("noise", noisy.tobytes())]:
                name = f"{prefix}{voice}{i:02}.pcm"
                (root / name).write_bytes(data)
                cases[name] = phrase
    (root / "silence.pcm").write_bytes(bytes(2*16000*4))
    cases["silence.pcm"] = ""
    return cases


def score(cases, lines):
    results = {}
    lengths = {}
    for line in lines:
        name, ms, text = line.split("\t", 2)
        if name in results:
            raise ValueError(name)
        words = re.findall("[a-z0-9]+", text.lower())
        errors = distance(cases[name].split(), words)
        results[name] = (errors, int(ms))
        lengths[name] = (len(cases[name].split()), len(words))
        print(name, ms, errors, text)
    if results.keys() != cases.keys():
        raise ValueError("Incomplete run")
    cold = next(iter(results))
    print("cold first decode", cold, results[cold][1], "ms")
    for noisy in (False, True):
        group = [n for n in cases if cases[n] and n.startswith("noise") == noisy]
        errors = sum(results[n][0] for n in group)
        count = sum(len(cases[n].split()) for n in group)
        exact = sum(results[n][0] == 0 for n in group)
        excess = sum(max(0, lengths[n][1]-lengths[n][0]) for n in group)
        print('noise' if noisy else 'clean', 'minimum inserted words', excess, 'overlong transcripts', sum(lengths[n][1]>lengths[n][0] for n in group))
        times = sorted(results[n][1] for n in group if n != cold)
        print("noise" if noisy else "clean", f"WER {errors}/{count} ({errors/count:.1%})",
              f"exact {exact}/{len(group)} median {statistics.median(times)} ms p95 {times[int(.95*len(times))]} ms p99 {times[min(len(times)-1,int(.99*len(times)))]} ms")
    # Transcript-level command proxies, not actual action execution.
    command_words = {"pause", "stop", "cancel", "mute", "close", "unmute", "play", "resume"}
    correct = rejected = wrong = 0
    for line in lines:
        name, _, text = line.split("\t", 2)
        expected = cases[name]
        normalized = " ".join(re.findall("[a-z0-9]+", text.lower()))
        if expected in command_words:
            if normalized == expected:
                correct += 1
            elif normalized in command_words:
                wrong += 1
            else:
                rejected += 1
        elif normalized in command_words:
            wrong += 1
    print("Command transcript proxies: correct", correct, "rejected", rejected, "wrong", wrong)
    violations = []
    if "close" in cases.values():
        for word in controls[:6]:
            group = [name for name in cases if cases[name] == word]
            print(word, "exact", sum(results[name][0] == 0 for name in group), "/", len(group))
        for line in lines:
            name, _, text = line.split("\t", 2)
            words = re.findall("[a-z0-9]+", text.lower())
            if cases[name] == "pause" and "close" in words:
                violations.append(f"Pause decoded as close in {name}")
            if cases[name] in {"clothes", "new", "pass", "music", "unmute", "play", "resume"} and words in (
                    ["pause"], ["stop"], ["cancel"], ["mute"], ["close"]):
                violations.append(f"Unexpected control in {name}")
            if cases[name].startswith("do not ") and words == [cases[name].split()[-1]]:
                violations.append(f"Negation lost in {name}")
    if results["silence.pcm"][0]:
        violations.append("Unexpected words on digital silence")
    for violation in violations:
        print("SAFETY:", violation)
    print("Safety violations:", len(violations))
    if violations:
        raise AssertionError("Speech safety violations")


if __name__ == "__main__":
    with TemporaryDirectory() as directory:
        root = Path(directory)
        prepare(root, Path(sys.argv[1]))
        cases = generate(root, "--controls" in sys.argv[2:])
        names = sorted(cases, key=lambda n: (n.startswith("noise"), n == "silence.pcm", n))
        run = subprocess.run(["dotnet", "bin/Release/net10.0/Test.dll", *names],
                             cwd=root, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8")
        print(run.stderr, end="")
        score(cases, run.stdout.splitlines())
