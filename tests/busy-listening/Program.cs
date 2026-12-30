using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using DrewOrbit;
using NAudio.Wave;

// Usage: dotnet run -c Release -- <live speech model folder> <folder with clips.json and clip0.f32 ...>
// Speaks requests in real time while the PC is busy, and counts what is lost.
// --start: the first minute after a start. --half: a sentence whose beginning was left out.
// Compare with another copy of the app: add -p:App=<path from this folder>.
ModelStore.Root = args[0];
string link = Path.Combine(Path.GetTempPath(), "busy-listening-" + Environment.ProcessId); Directory.CreateDirectory(link);
foreach (var (want, start) in new[] { ("encoder.int8.onnx", "encoder*int8.onnx"), ("decoder.int8.onnx", "decoder*int8.onnx"), ("joiner.onnx", "joiner*128.onnx"), ("tokens.txt", "tokens.txt") })
    File.CreateSymbolicLink(Path.Combine(link, want), Directory.GetFiles(args[0], start)[0]);
ModelStore.Root = link;
var said = JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(args[1], "clips.json")))!;
float[] Read(int i) { var raw = File.ReadAllBytes(Path.Combine(args[1], $"clip{i}.f32")); var f = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, f, 0, raw.Length); return f; }
var clips = said.Select((_, i) => Read(i)).ToArray();
var sound = clips.SelectMany(c => c).ToArray();
var ends = new List<long>(); long sum = 0; foreach (var c in clips) { sum += c.Length; ends.Add(sum / 16); }
WaveInEvent.Sound = at => at < sound.Length ? (short)(sound[at] * 32000) : (short)0;
string Key(string s) => Regex.Replace(s.ToLowerInvariant().Replace("'", ""), "[^a-z]+", " ").Trim();

using var engine = new Streaming();
if (args.Contains("--half"))
{
    // "Don't! Close this tab." while reading is behind, from 40 start times. The oldest sound goes, and the cut can fall
    // right after "Don't". What is left must not count as a request. The next one must, and a "stop" always.
    float[] Part(string name) { var raw = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "half", name + ".s16")); return Enumerable.Range(0, raw.Length / 2).Select(i => BitConverter.ToInt16(raw, i * 2) / 32768f).ToArray(); }
    static float[] Still(double seconds) => new float[(int)(seconds * 16000)];
    int wrong = 0; var noise = new Random(3);
    foreach (var (second, pause) in new[] { ("close", .2), ("close", .35), ("stop", .28) })
        {
            int cut = 0, half = 0, ran = 0, next = 0, stopped = 0;
            for (int start = 0; start < 40; start++)
            {
                float[] first = [.. Still(.6 + start * .04), .. Part("dont")], close = [.. Still(pause), .. Part(second)];
                float[] all = [.. first, .. close, .. Still(1.1), .. Part("open"), .. Still(1.8)];
                for (int i = 0; i < all.Length; i++) all[i] += (float)(noise.NextDouble() - .5) * .0008f;
                var queue = new SpeechBacklog(); long now = 0; int arrived = 0, read = 0, begins = -1; const int Packet = 512;
                var heard = new List<(string Words, bool Half)>(); bool stop = false;
                using var feed = new Streaming.Feed(engine, (words, final, samples) => {
                    if (Streaming.Half && Key(words) == "stop") stop = true;
                    if (final) heard.Add((Key(words), Streaming.Half));
                });
                // Four seconds wait, and each packet takes as long to read as it lasts.
                while (arrived < 125) queue.Add(all.AsSpan(arrived++ * Packet, Packet).ToArray(), 0);
                while (queue.Waiting > 0)
                {
                    var (pcm, _, _) = queue.Next(default)!.Value; read++; queue.Pace(now);
                    int gone = queue.TakeDropped();
                    if (gone > 0) { read += gone; begins = read * Packet; feed.Restart(); }
                    else feed.Push(pcm);
                    now += 32; if ((arrived + 1) * Packet <= all.Length) queue.Add(all.AsSpan(arrived++ * Packet, Packet).ToArray(), 0);
                }
                if (args.Contains("--list")) Console.WriteLine($"   {start} cut {begins - first.Length}: " + string.Join(" / ", heard.Select(h => (h.Half ? "half " : "") + h.Words)));
                if (begins > first.Length - 3000 && begins < first.Length + close.Length) cut++;
                if (heard.Any(h => h.Half)) half++;
                if (heard.Any(h => !h.Half && h.Words.Contains("clos") && !h.Words.Contains("don"))) { ran++; wrong++; }
                if (heard.Any(h => !h.Half && h.Words.Contains("calculator"))) next++;
                if (stop) stopped++;
            }
            Console.WriteLine($"Don't, {pause:0.00} s, {second}: cut inside the sentence {cut} of 40, kept back {half}, \"close this tab\" taken as a request {ran}, the request after it heard {next} of 40{(second == "stop" ? $", stop in what was kept back {stopped}" : "")}");
            if (next < 40) wrong++;
        }
    Console.WriteLine(wrong == 0 ? "PASS half sentences" : "FAILED half sentences");
    Directory.Delete(link, true); Environment.Exit(wrong == 0 ? 0 : 1);
}
if (args.Contains("--began"))
{
    // Sound arrives as fast as it is spoken. The sentence must be dated to when its first sample was heard.
    var pcm = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "half", "open.s16"))).ToArray().Select(v => v / 32768f).ToArray();
    var all = new float[24000].Concat(pcm).Concat(new float[24000]).ToArray(); int fed = 0; double worst = 9999; long from = Environment.TickCount64;
    using var feed = new Streaming.Feed(engine, (words, final, samples) => {
        if (!final || samples.Length == 0) return;
        // Where these samples lie in what was fed.
        int at = Enumerable.Range(0, Math.Max(1, fed - samples.Length + 1)).FirstOrDefault(i => all.AsSpan(i, Math.Min(samples.Length, 32000)).SequenceEqual(samples.AsSpan(0, Math.Min(samples.Length, 32000))) && samples.Any(v => v != 0), -1);
        if (at >= 0) worst = Math.Abs(Streaming.Began - (from + at / 16)); Console.WriteLine($"   \"{words}\" began {Streaming.Began - from} ms, expected {at / 16} ms");
    });
    for (int i = 0; i + 512 <= all.Length; i += 512) { fed = i + 512; int wait = (int)(from + fed / 16 - Environment.TickCount64); if (wait > 0) Thread.Sleep(wait); Streaming.Late = Math.Max(0, -wait); feed.Push(all.AsSpan(i, 512).ToArray()); }
    Console.WriteLine(worst < 120 ? "PASS start of a sentence" : "FAILED start of a sentence"); Environment.Exit(worst < 120 ? 0 : 1);
}
if (args.Contains("--start"))
{
    // The first minute after a start on a busy PC. The speech model takes long to load, and reading is slow at first.
    // slow: how long each 32 ms of sound takes to read, on top of the work itself, and until when.
    foreach (var (name, loading, slow, until) in new[] { ("model ready after 2 s, normal PC", 2000, 0, 0), ("model ready after 12 s, normal PC", 12000, 0, 0), ("model ready after 12 s, reading at real time until 45 s", 12000, 27, 45000), ("model ready after 12 s, reading slower than real time until 45 s", 12000, 45, 45000), ("model ready after 25 s, slow until 60 s", 25000, 40, 60000) })
    {
        var heard = new List<(long At, string Words)>(); int restarts = 0; double worst = 0;
        WaveInEvent.Lost = 0; WaveInEvent.Clock.Restart(); using var end = new CancellationTokenSource();
        // The requests go round and round, so there is always somebody talking.
        WaveInEvent.Sound = at => (short)(sound[at % sound.Length] * 32000);
        var load = Task.Delay(loading).ContinueWith(_ => engine);
        var listening = new Thread(() => {
            while (!end.IsCancellationRequested)
                try
                {
                    Streaming.Listen(load, new Voice(), (words, final, samples) => {
                        long now = WaveInEvent.Clock.ElapsedMilliseconds;
                        lock (heard) { if (words != "") heard.Add((now, words)); worst = Math.Max(worst, Streaming.Late); }
                    }, _ => { if (WaveInEvent.Clock.ElapsedMilliseconds < until) Thread.Sleep(slow); }, end.Token).GetAwaiter().GetResult();
                }
                catch (IOException) when (!end.IsCancellationRequested) { restarts++; Thread.Sleep(360); }
                catch (OperationCanceledException) { }
        }) { IsBackground = true };
        listening.Start();
        // How old the sound is that is being read, seen from outside: what matters is whether it hears what is said now.
        int fresh = 0, looks = 0; var line = new System.Text.StringBuilder();
        while (WaveInEvent.Clock.ElapsedMilliseconds < 70000)
        {
            Thread.Sleep(1000);
            if (WaveInEvent.Clock.ElapsedMilliseconds < loading + 1000) continue;
            long now = WaveInEvent.Clock.ElapsedMilliseconds; bool any; lock (heard) any = heard.Any(h => now - h.At < 2500);
            bool ok = any && Streaming.Late <= 5000; looks++; if (ok) fresh++; line.Append(ok ? '#' : any ? 'o' : '.');
        }
        end.Cancel(); listening.Join(5000);
        Console.WriteLine($"{name}: hears what is said now in {fresh} of {looks} seconds after loading, oldest words {worst / 1000:0.0} s late, microphone restarts {restarts}");
        Console.WriteLine("   " + line + "   # hears now, o reads old words, . nothing");
        Thread.Sleep(500);
    }
    Directory.Delete(link, true); return;
}
foreach (var busy in new[] { "quiet PC", "every shared thread taken for 3 s, twice", "processor full, 4 threads each core", "both, and pauses" })
{
    var finals = new List<(long At, string Words)>(); int restarts = 0; long stopSeen = -1;
    WaveInEvent.Lost = 0; WaveInEvent.Clock.Restart();
    using var end = new CancellationTokenSource(); using var load = new CancellationTokenSource();
    if (busy.StartsWith("processor") || busy.StartsWith("both"))
        for (int i = 0; i < Environment.ProcessorCount * 4; i++) { var t = new Thread(() => { double x = 1; while (!load.IsCancellationRequested) { for (int k = 0; k < 100000; k++) x = Math.Sqrt(x + k); } }) { IsBackground = true }; t.Start(); }
    if (busy.StartsWith("every") || busy.StartsWith("both"))
        _ = new Thread(() => { foreach (int at in new[] { 4500, 16000 }) { while (WaveInEvent.Clock.ElapsedMilliseconds < at) Thread.Sleep(5); for (int i = 0; i < Environment.ProcessorCount * 6; i++) ThreadPool.QueueUserWorkItem(_ => Thread.Sleep(3000)); } }) { IsBackground = true }.Also(t => t.Start());
    var listening = new Thread(() => {
        while (!end.IsCancellationRequested)
            try
            {
                engine.Listen(new Voice(), (words, final, samples) => {
                    long now = WaveInEvent.Clock.ElapsedMilliseconds;
                    lock (finals) { if (final) finals.Add((now, words)); if (stopSeen < 0 && Key(words) == "stop") stopSeen = now; }
                }, _ => { }, end.Token).GetAwaiter().GetResult();
            }
            catch (IOException) when (!end.IsCancellationRequested) { restarts++; Thread.Sleep(360); }
            catch (OperationCanceledException) { }
    }) { IsBackground = true };
    listening.Start();
    while (WaveInEvent.Clock.ElapsedMilliseconds < sound.Length / 16 + 1000) Thread.Sleep(50);
    var wait = Stopwatch.StartNew(); while (wait.ElapsedMilliseconds < 15000) { int n; lock (finals) n = finals.Count; if (n >= said.Length) break; Thread.Sleep(50); }
    end.Cancel(); load.Cancel(); listening.Join(5000);
    string all = " " + string.Join(" ", finals.Select(f => Key(f.Words))) + " ";
    int words = 0, found = 0; var left = Key(string.Join(" ", finals.Select(f => f.Words))).Split(' ').GroupBy(w => w).ToDictionary(g => g.Key, g => g.Count());
    foreach (string w in said.SelectMany(s => Key(s).Split(' '))) { words++; if (left.TryGetValue(w, out int n) && n > 0) { found++; left[w] = n - 1; } }
    int whole = said.Count(s => finals.Any(f => Key(f.Words) == Key(s)));
    int stop = Array.FindIndex(said, s => Key(s) == "stop");
    Console.WriteLine($"{busy}: {whole} of {said.Length} requests complete, {found} of {words} words, microphone restarts {restarts}, packets Windows threw away {WaveInEvent.Lost}, \"stop\" read {(stopSeen < 0 ? "never" : stopSeen - (ends[stop] - 1250) + " ms after it was said")}");
    if (args.Contains("--list")) foreach (var f in finals) Console.WriteLine($"   {f.At,6} {f.Words}");
    Thread.Sleep(3200);
}
Directory.Delete(link, true);
static class More { internal static T Also<T>(this T t, Action<T> act) { act(t); return t; } }
