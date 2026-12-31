// Downloads the speech files the way GODVIEW does, from their real addresses, into a new folder, and says how long each part takes.
// Then: a download that was cut off goes on, a folder from the version before counts as installed, and what that version had begun is removed.
// dotnet run -c Release -- <new empty folder>
using System.Diagnostics;
using System.Security.Cryptography;
using DrewOrbit;
string root = Path.GetFullPath(args[0]);
if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any()) { Console.WriteLine("The folder must be new or empty."); return 2; }
Directory.CreateDirectory(root); AppPaths.UseIsolatedLocalDataRoot(root);
int passed = 0, failed = 0;
void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + what); } }
string Hash(string path) { using var s = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant(); }
async Task<(double Seconds, bool Downloaded, long First)> Install(string id)
{
    var clock = Stopwatch.StartNew(); string stage = ""; double since = 0; bool downloaded = false; long first = -1; var times = new List<string>();
    void Report(ModelInstaller.Progress p)
    {
        if (p.Stage == "Downloading") { downloaded = true; if (first < 0) first = p.Completed; }
        if (p.Stage != stage) { if (stage != "") times.Add($"{stage.ToLowerInvariant()} {clock.Elapsed.TotalSeconds - since:0.0} s"); stage = p.Stage; since = clock.Elapsed.TotalSeconds; }
    }
    await ModelInstaller.InstallComponentAsync(id, Report, default);
    Console.WriteLine($"{id}: {clock.Elapsed.TotalSeconds:0.0} s ({string.Join(", ", times)})"); return (clock.Elapsed.TotalSeconds, downloaded, first);
}
string downloads = Path.Combine(ModelStore.Root, "Downloads"), stream = Path.Combine(ModelStore.ManagedVoiceRoot, "stream"), old = Path.Combine(downloads, "sherpa-onnx-streaming-zipformer-en-2023-06-26.tar.bz2.partial");
Directory.CreateDirectory(downloads); File.WriteAllBytes(old, new byte[70_000_000]);
double all = 0; foreach (string id in new[] { "vad", "tiny.en" }) all += (await Install(id)).Seconds;
// The first 20 million bytes, as a cut-off download leaves them.
using (var web = new HttpClient())
{
    using var ask = new HttpRequestMessage(HttpMethod.Get, "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-streaming-zipformer-en-2023-06-26.tar.bz2");
    ask.Headers.Range = new(248_448_469, 248_448_469 + 19_999_999); using var got = await web.SendAsync(ask);
    File.WriteAllBytes(Path.Combine(downloads, "end-of-" + Path.GetFileName(old)), await got.Content.ReadAsByteArrayAsync());
}
Check(!ModelInstaller.ComponentPresent("zipformer-en") && ModelInstaller.PartialBytes("zipformer-en") == 20_000_000, "a cut-off download keeps what it has");
var rest = await Install("zipformer-en"); all += rest.Seconds; Check(rest.First >= 20_000_000, "and goes on from there");
Check(!File.Exists(old), "what the version before had begun is removed");
foreach (var (file, hash) in new[] { ("encoder.int8.onnx", "5022b2eca5b19d1bc104fcf33e26bc32604b7df553cd2e1f62e31dc7b05e9c87"), ("decoder.int8.onnx", "780c63ee94c7cfa314211172e5d09b406c0da2beab5c40ea2f54cc95670b76a5"), ("joiner.onnx", "5fe99bb91ea035ab82765f65955b6a9cd2f8b7ebd320761e432d16e432dcaad9"), ("tokens.txt", "49e3c2646595fd907228b3c6787069658f67b17377c60aeb8619c4551b2316fb") })
    Check(Hash(Path.Combine(stream, file)) == hash, "the same " + file + " as in the complete file");
Check(File.ReadAllText(Path.Combine(stream, ".godview-model")).Trim() == "639e25b578e9e997131402199419c13a941f8e4e198e2da1ce57dbf5cf401282", "the folder has the mark that the version before looks for");
Check(!(await Install("zipformer-en")).Downloaded, "an installed one isn't downloaded again");
string tokens = Path.Combine(stream, "tokens.txt"); File.AppendAllText(tokens, "x"); Check((await Install("zipformer-en")).Downloaded && Hash(tokens).StartsWith("49e3c2"), "a damaged one is");
all += (await Install("parakeet")).Seconds; Check(ModelInstaller.SpeechCorePresent(), "everything for hearing is there");
Check(Hash(Path.Combine(ModelStore.ManagedVoiceRoot, "parakeet", "encoder.int8.weights")) == "b6678f0e972a038eb45f0f891c3a6be4a810131570e1d4b4702112a7b5aacfbb", "the same parakeet as before");
Check(!Directory.EnumerateFiles(downloads).Any(), "no download is left behind");
Console.WriteLine($"{passed} passed, {failed} failed. All speech files: {all:0} s on {Environment.ProcessorCount} processors"); return failed;
