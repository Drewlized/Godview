using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Automation;

namespace DrewOrbit;

// Read-only paired discovery experiment. Neither arm supplies an action target.
internal static class Discovery
{
    static readonly PropertyCondition Edits = new(AutomationElement.ControlTypeProperty, ControlType.Edit);

    static CacheRequest Configure()
    {
        var request = new CacheRequest { TreeScope = TreeScope.Element };
        request.Add(AutomationElement.NameProperty);
        request.Add(AutomationElement.IsOffscreenProperty);
        request.Add(AutomationElement.IsEnabledProperty);
        return request;
    }

    static string[] Observe(AutomationElement root, bool cached, CacheRequest? reusable=null)
    {
        if (!cached)
            return root.FindAll(TreeScope.Descendants, Edits).Cast<AutomationElement>()
                .Select(e => $"{e.Current.Name}|{e.Current.IsOffscreen}|{e.Current.IsEnabled}").ToArray();
        var request = reusable ?? Configure();
        using (request.Activate())
            return root.FindAll(TreeScope.Descendants, Edits).Cast<AutomationElement>()
                .Select(e => $"{e.Cached.Name}|{e.Cached.IsOffscreen}|{e.Cached.IsEnabled}").ToArray();
    }

    internal static void Compare(nint h)
    {
        var root = AutomationElement.FromHandle(h);
        var baseline = Observe(root, false);
        if (baseline.Length < 2 || !baseline.SequenceEqual(Observe(root, true)))
            throw new Exception("Discovery warm-up found inconsistent field evidence");
        var reusable = Configure();
        const int n = 24;
        var times = new[] { new double[n], new double[n], new double[n] };
        var allocated = new long[3];
        var cpu = new double[3];
        using var process = Process.GetCurrentProcess();
        for (int i=0; i<n; i++)
            for (int arm=0; arm<3; arm++) {
                int k=(arm+i)%3;
                var initial = process.TotalProcessorTime;
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                string[] fields = Observe(root, k!=0, k==2 ? reusable : null);
                times[k][i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                allocated[k] += GC.GetAllocatedBytesForCurrentThread()-bytes;
                cpu[k] += (process.TotalProcessorTime-initial).TotalMilliseconds;
                if (!fields.SequenceEqual(baseline)) throw new Exception("Field snapshot changed during comparison");
            }
        for (int k=0;k<3;k++) {
            var sorted = times[k].Order().ToArray();
            Console.WriteLine($"DISCOVERY cached={k!=0} reused={k==2} n={n} fields={baseline.Length} p50Ms={(sorted[11]+sorted[12])/2:F2} p95Ms={sorted[22]:F2} p99Ms={sorted[23]:F2} maxMs={sorted[^1]:F2} threadBytesPerRead={allocated[k]/n} processCpuMs={cpu[k]:F2} workingSetBytes={process.WorkingSet64}");
        }
    }
}
