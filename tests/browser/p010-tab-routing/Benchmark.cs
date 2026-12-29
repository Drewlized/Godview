#:property PublishAot=false
using System.Diagnostics;
using System.Reflection;

// Run once per Release DLL in separate processes so Regex caches cannot leak
// between builds. This measures only routing CPU work, not browser latency.
// dotnet run -c Release --file tests/browser/p010-tab-routing/Benchmark.cs -- artifacts/program/DrewOrbit.dll
var dll = Assembly.LoadFrom(Path.GetFullPath(args.Single()));
var desktop = dll.GetType("DrewOrbit.Desktop", true)!;
Func<string,int> Read(string method) =>
    desktop.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<Func<string,int>>();
var relative = Read("RelativeTab");
var ordinal = Read("TabPosition");

Measure("unrelated", [
    ("open Paint", 0), ("go back", 0), ("turn volume down", 0), ("what is on this screen?", 0),
    ("refresh this page", 0), ("pause the video", 0), ("please stop", 0), ("don't open that link", 0)
]);
Measure("tabs", [
    ("show me tab two", 2), ("go to the first tab", 1), ("next tab", -4), ("switch to the previous tab", -2),
    ("bring my third tab to the front", 3), ("select the last tab", -1),
    ("go to the right tab", -4), ("switch to the other tab", -3)
]);

void Measure(string label, (string text, int expected)[] corpus) {
    const int batches = 100, warmup = 5, repeats = 10;
    int count = repeats * corpus.Length;
    double[] elapsed = new double[batches], allocated = new double[batches];
    for (int i = -warmup; i < batches; i++) {
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int n = 0; n < repeats; n++) {
            foreach (var (text, expected) in corpus) {
                int result = relative(text);
                if (result == 0) result = ordinal(text);
                if (result != expected) throw new Exception($"{text}: expected {expected}, got {result}");
            }
        }
        if (i < 0) continue;
        elapsed[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / count;
        allocated[i] = (GC.GetAllocatedBytesForCurrentThread() - bytes) / (double)count;
    }
    Array.Sort(elapsed);
    Array.Sort(allocated);
    double Median(double[] values) => (values[batches/2 - 1] + values[batches/2]) / 2;
    Console.WriteLine($"{label} batches={batches} requests_per_batch={count} " +
        $"median_us={Median(elapsed):F3} p95_us={elapsed[(int)Math.Ceiling(.95*batches)-1]:F3} " +
        $"p99_us={elapsed[(int)Math.Ceiling(.99*batches)-1]:F3} " +
        $"median_allocated_bytes={Median(allocated):F1}");
}
