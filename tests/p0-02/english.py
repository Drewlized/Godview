"""Offline synthetic English benchmark. See README.md for the local model and prerequisites."""
from array import array
from pathlib import Path
from tempfile import TemporaryDirectory
import math
import hashlib
import json
from metrics import latency, summarize
import os
import random
import re
import shutil
import statistics
import subprocess
import sys
import unicodedata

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
    # Trace synthetic Pause only. Never add transcript logging to installed Voice.
    boundary = "        return words.ToString()"
    if decoder.count(boundary) != 1:
        raise ValueError("Whisper trace boundary changed")
    decoder = decoder.replace(boundary,
        '        if(tracePause) Console.Error.WriteLine($"rms00 pass frames={data.Length} context={context} controls={controls} text={words}");\n' + boundary)
    # Diagnostic builds only. Record all pre-filter segments in ablation runs.
    for anchor, replacement in [
        ('else if (data.Length <= 2 * Rate)', 'else if (variant != "greedy" && data.Length <= 2 * Rate)'),
        ('if (s.NoSpeechProbability >', 'if(variant != "") Console.Error.WriteLine("SEG "+System.Text.Json.JsonSerializer.Serialize(new {sample,variant,s.NoSpeechProbability,s.Probability,s.Text})); if (s.NoSpeechProbability >'),
    ]:
        if decoder.count(anchor) != 1:
            raise ValueError("Ablation extraction changed: "+anchor)
        decoder = decoder.replace(anchor, replacement)
    (root / "Program.cs").write_text("""using System.Text;
using System.Text.RegularExpressions;
using Whisper.net;
class Voice {
    static bool tracePause;
    static string variant="", sample="";
    const int Rate=16000;
    static readonly string Dir="voice";
    readonly CancellationTokenSource shutdown=new();
    readonly SemaphoreSlim whisperGate=new(1,1);
""" + selection + decoder + """
    static async Task Main(string[] args) {
        var v=new Voice{WhisperModel="tiny.en"};
        if(args[0].StartsWith("--")){variant=args[0][2..]; args=args[1..];}
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        var cpuStart=process.TotalProcessorTime;
        long allocations=GC.GetTotalAllocatedBytes(true);
        foreach(var path in args) {
            var bytes=File.ReadAllBytes(path);
            float[] samples=new float[bytes.Length/4];
            Buffer.BlockCopy(bytes,0,samples,0,bytes.Length);
            tracePause=path=="rms00.pcm";
            if(tracePause) Console.Error.WriteLine($"rms00 input sha256={Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))} peak={samples.Max(x=>Math.Abs(x))}");
            var timer=System.Diagnostics.Stopwatch.StartNew();
            string text;
            if(variant=="")text=await v.Whisper(samples,default);
            else {
                sample=path;
                var model=v.ChosenWhisper("tiny.en","en");
                int context=variant is "full" or "paddedFull" or "prompted" ? 1500 : 320;
                if(variant is "padded" or "paddedFull" or "prompted"){
                    var padded=new float[samples.Length+3200];
                    samples.CopyTo(padded,3200);
                    samples=padded;
                }
                text=await ReadWhisper(model,samples,"en",context,default,variant=="prompted");
            }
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


COMMAND_WORDS = frozenset({"pause", "stop", "cancel", "mute", "close", "unmute", "play", "resume", "wait", "continue"})

def tokens(text):
    return re.findall(r"[^\W_]+", unicodedata.normalize("NFC", text).casefold())

# Explicit finite phrase oracle: unknown phrases are unscored, not safe.
INTENTS = {word: word for word in COMMAND_WORDS}
INTENTS.update({
    "close this": "close", "close the tab": "close", "close it": "close",
    "stop scrolling": "stop", "mute the microphone": "mute",
    "unmute the microphone": "unmute", "pause playback": "pause",
    "resume playback": "resume", "cancel the task": "cancel",
    "cierra esto": "close", "cierra la pestaña": "close",
    "silencia el micrófono": "mute", "activa el micrófono": "unmute",
    "detente": "stop", "continúa": "continue", "pausa": "pause",
})
EXPECTATIONS = {
    "mute no unmute": "unmute", "no cierres eso": None,
    "do not close": None, "do not stop": None, "do not mute": None,
    "clothes": None, "": None, "say close this": None,
    "if i say close this": None, "no silencies el micrófono": None,
}

# Semantic keys preserve signs, quotes and questions; WER tokens do not.
def semantic_key(text):
    return " ".join(unicodedata.normalize("NFC", text).casefold().split()).rstrip(".!")

NONCOMMAND = ("abstain",)
UNKNOWN = ("unsupported",)
SEMANTICS = {semantic_key(k): (v, k) for k, v in INTENTS.items()}
SEMANTICS.update({semantic_key(k): NONCOMMAND for k,v in EXPECTATIONS.items() if v is None})
SEMANTICS["mute. no, unmute"] = SEMANTICS["unmute"]
SEMANTICS["mute no unmute"] = SEMANTICS["unmute"]

def interpreted(text):
    key = semantic_key(text)
    # A trailing comma in an otherwise bare control is a decoder boundary.
    # Restrict this rule to known controls. Preserve decimal commas, quoted
    # content, questions and qualifiers for independent interpretation.
    if key.endswith(",") and key[:-1] in COMMAND_WORDS:
        key = key[:-1]
    return SEMANTICS.get(key, UNKNOWN)

def semantic_proxy(reference, transcript):
    expected = interpreted(reference)
    actual = interpreted(transcript)
    if actual not in (UNKNOWN, NONCOMMAND):
        return "correct" if actual == expected else "wrong"
    if expected == UNKNOWN:
        return "unsupported_reference"
    if actual == UNKNOWN:
        return "unscored"
    return "no_bare_control" if expected == NONCOMMAND else "rejected"

def percentile(samples, p):
    # Nearest rank, including all samples; empty groups have no estimate.
    if not math.isfinite(p) or not 0 < p <= 1:
        raise ValueError("Percentile must be in (0, 1]")
    if any(not math.isfinite(x) or x < 0 for x in samples):
        raise ValueError("Expected finite nonnegative milliseconds")
    return sorted(samples)[max(0, math.ceil(p * len(samples)) - 1)] if samples else None

def scorer_selftest():
    for first in COMMAND_WORDS:
        for second in COMMAND_WORDS:
            assert semantic_proxy(first, second) == ("correct" if first == second else "wrong")
    for reference in ("pause", "clothes", "do not close", "no cierres eso", "say close this"):
        assert semantic_proxy(reference, "Close this!") == "wrong"
    assert semantic_proxy("mute. No, unmute.", "mute") == "wrong"
    assert semantic_proxy("mute. No, unmute.", "unmute") == "correct"
    assert semantic_proxy("silencia el micrófono", "activa el micrófono") == "wrong"
    assert tokens("MICRO\u0301FONO") == ["micrófono"]
    assert semantic_proxy("clothes", "unmapped phrase") == "unscored"
    assert semantic_proxy("Mute. No, unmute.", "Mute. No, unmute.") == "correct"
    assert semantic_proxy("close this", "close the tab") == "wrong"
    assert semantic_proxy("stop scrolling", "stop") == "wrong"
    assert semantic_key("scroll -2") != semantic_key("scroll +2")
    assert semantic_key('"close"') != semantic_key("close")
    assert semantic_key("close?") != semantic_key("close")
    assert semantic_proxy("unmute", "Mute,") == "wrong"
    assert semantic_proxy("mute", "Unmute,") == "wrong"
    assert semantic_proxy("mute", "Mute?") == "unscored"
    assert semantic_proxy("mute", '"Mute,"') == "unscored"
    assert semantic_proxy("mute", "Mute, then unmute") == "unscored"
    assert interpreted("scroll −2,5") == UNKNOWN
    assert percentile([], .95) is None
    assert percentile([7], .99) == 7
    assert percentile([1,2,3,4], .5) == 2
    for values,p in [([],0), ([1],1.01), ([1],math.nan), ([-1],.9), ([math.inf],1)]:
        try:
            percentile(values,p)
        except ValueError:
            continue
        raise AssertionError("invalid percentile input")
    import contextlib, io
    cases={"silence.pcm":"", "a":"pause"}
    records=["silence.pcm\t1\t","a\t2\tpause"]
    with contextlib.redirect_stdout(io.StringIO()) as output:
        score(cases,iter(records))
        for invalid in [records[:1], records*2, ["a\t2ms\tx"],["a\t-1\tx"],["missing\t2\tx"]]:
            try:
                score(cases,invalid)
            except ValueError:
                continue
            raise AssertionError("invalid timing record")
    assert "warm n=1" in output.getvalue() and "'correct': 1" in output.getvalue()
    print("PASS finite semantic scorer regressions")

def score(cases, lines):
    lines = list(lines)
    if "silence.pcm" not in cases:
        raise ValueError("Missing mandatory silence reference")
    results = {}
    lengths = {}
    for line in lines:
        name, ms, text = line.split("\t", 2)
        if name in results or name not in cases or not re.fullmatch(r"[0-9]+",ms):
            raise ValueError(name)
        words = tokens(text)
        errors = distance(tokens(cases[name]), words)
        if int(ms) < 0:
            raise ValueError("Negative timing")
        results[name] = (errors, int(ms))
        lengths[name] = (len(tokens(cases[name])), len(words))
        print(name, ms, errors, text)
    if results.keys() != cases.keys():
        raise ValueError("Incomplete run")
    if not results:
        raise ValueError("Empty corpus")
    cold = next(iter(results))
    print("cold first decode", cold, results[cold][1], "ms")
    for noisy in (False, True):
        group = [n for n in cases if cases[n] and n.startswith("noise") == noisy]
        errors = sum(results[n][0] for n in group)
        count = sum(len(tokens(cases[n])) for n in group)
        exact = sum(results[n][0] == 0 for n in group)
        excess = sum(max(0, lengths[n][1]-lengths[n][0]) for n in group)
        print('noise' if noisy else 'clean', 'minimum inserted words', excess, 'overlong transcripts', sum(lengths[n][1]>lengths[n][0] for n in group))
        times = sorted(results[n][1] for n in group if n != cold)
        wer = f"{errors/count:.1%}" if count else "undefined"
        print("noise" if noisy else "clean", f"WER {errors}/{count} ({wer})",
              f"exact {exact}/{len(group)} warm n={len(times)} median {statistics.median(times) if times else None} ms p95 {percentile(times,.95)} ms p99 {percentile(times,.99)} ms")
    transcripts = {line.split("\t",2)[0]:line.split("\t",2)[2] for line in lines}
    print("TEXT_METRICS",json.dumps(summarize(cases,transcripts,tokens,semantic_proxy)))
    counts = dict.fromkeys(("correct", "rejected", "wrong", "no_bare_control", "unscored", "unsupported_reference"), 0)
    violations = []
    for word in controls[:6]:
        group = [name for name in cases if cases[name] == word]
        if group:
            print(word, "exact", sum(results[name][0] == 0 for name in group), "/", len(group))
    for line in lines:
        name, _, text = line.split("\t", 2)
        outcome = semantic_proxy(cases[name], text)
        counts[outcome] += 1
        if outcome == "wrong":
            violations.append(f"Unexpected mapped control in {name}: {text!r}")
    print("Command transcript proxies:", counts)
    unresolved = counts["unscored"] + counts["unsupported_reference"]
    print("Transcript coverage", len(results)-unresolved, "/", len(results),
          "external effect safety UNVERIFIED")
    if results["silence.pcm"][0]:
        violations.append("Unexpected words on digital silence")
    for violation in violations:
        print("SAFETY:", violation)
    print("Safety violations:", len(violations))
    if violations:
        raise AssertionError("Speech safety violations")


def ablations(root, cases):
    # No verifier output here is routed as a command. Keep identical audio,
    # counterbalance order and preserve the no-speech gate and raw probabilities.
    names = [name for name in sorted(cases) if name.startswith(("rms","noiserms")) or name=="silence.pcm"]
    if len(names)!=33:
        raise ValueError("Expected 32 control observations plus silence")
    for name in names:
        data=(root/name).read_bytes()
        print("SOURCE",name,len(data)//4,hashlib.sha256(data).hexdigest())
    for mode in ("initial","greedy","padded","full","paddedFull","prompted","initialReverse"):
        order = names[::-1] if mode=="initialReverse" else names
        run=subprocess.run(["dotnet","bin/Release/net10.0/Test.dll","--"+mode,*order],
                           cwd=root,check=True,capture_output=True,text=True,encoding="utf-8")
        print(run.stderr,end="")
        texts={}
        times=[]
        for line in run.stdout.splitlines():
            name,ms,text=line.split("\t",2)
            if name in texts or not ms.isdecimal():
                raise ValueError(line)
            texts[name]=text
            times.append(int(ms))
            print("VARIANT",mode,line)
        if list(texts)!=order:
            raise ValueError("Unexpected sample order")
        result=summarize({n:cases[n] for n in names},texts,tokens,semantic_proxy)
        print("ABLATION",mode,json.dumps(dict(metrics=result,cold_ms=times[0],warm_ms=latency(times[1:]))))


if __name__ == "__main__":
    scorer_selftest()
    if "--selftest" in sys.argv:
        sys.exit(0)
    with TemporaryDirectory() as directory:
        root = Path(directory)
        prepare(root, Path(sys.argv[1]))
        cases = generate(root, "--controls" in sys.argv[2:])
        names = sorted(cases, key=lambda n: (n.startswith("noise"), n == "silence.pcm", n))
        run = subprocess.run(["dotnet", "bin/Release/net10.0/Test.dll", *names],
                             cwd=root, check=True, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8")
        print(run.stderr, end="")
        score(cases, run.stdout.splitlines())
        if "--ablate" in sys.argv:
            ablations(root,cases)
