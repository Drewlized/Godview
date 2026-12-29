using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// Read-only paired discovery experiment. No arm supplies an action target.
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

    internal static void Compare(nint h,bool reverse=false)
    {
        // Independent roots and cache configurations in each COM apartment.
        if(!reverse)Measure(h,"STA-first");
        Exception? failure=null;
        var worker=new Thread(()=>{
            try { Measure(h,reverse?"MTA-first":"MTA-second"); }
            catch(Exception e){failure=e;}
        }) {IsBackground=true};
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        if(!worker.Join(TimeSpan.FromMinutes(2)))
            throw new TimeoutException("MTA discovery has not retired. Do not reuse this profile.");
        if(failure!=null)throw new InvalidOperationException("MTA discovery failed",failure);
        if(reverse)Measure(h,"STA-second");
    }

    static void Measure(nint h,string worker)
    {
        var root = AutomationElement.FromHandle(h);
        var baseline = Observe(root, false);
        if (baseline.Length < 2 || !baseline.SequenceEqual(Observe(root, true)))
            throw new Exception("Discovery warm-up found inconsistent field evidence");
        var reusable = Configure();
        const int n = 120;
        var times = new[] { new double[n], new double[n], new double[n] };
        var allocated = new long[3];
        var cpu = new double[3];
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        long privateStart=process.PrivateMemorySize64;
        long initialRam=process.WorkingSet64;
        int initialHandles=process.HandleCount, initialThreads=process.Threads.Count;
        for (int i=0; i<n; i++)
            for (int arm=0; arm<3; arm++) {
                int k=((i%2==0?arm:2-arm)+i/2)%3; // all six permutations
                var initial = process.TotalProcessorTime;
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                string[] fields = Observe(root, k!=0, k==2 ? reusable : null);
                times[k][i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                allocated[k] += GC.GetAllocatedBytesForCurrentThread()-bytes;
                cpu[k] += (process.TotalProcessorTime-initial).TotalMilliseconds;
                if (!fields.SequenceEqual(baseline)) throw new Exception("Field snapshot changed during comparison");
            }
        process.Refresh();
        Console.WriteLine($"RESOURCES worker={worker} privateStart={privateStart} privateEnd={process.PrivateMemorySize64} startRam={initialRam} endRam={process.WorkingSet64} startHandles={initialHandles} endHandles={process.HandleCount} startThreads={initialThreads} endThreads={process.Threads.Count}");
        for (int k=0;k<3;k++) {
            var sorted = times[k].Order().ToArray();
            Console.WriteLine($"DISCOVERY worker={worker} apartment={Thread.CurrentThread.GetApartmentState()} cached={k!=0} reused={k==2} n={n} fields={baseline.Length} p50Ms={(sorted[n/2-1]+sorted[n/2])/2:F2} p95Ms={sorted[(int)Math.Ceiling(.95*n)-1]:F2} p99Ms={sorted[(int)Math.Ceiling(.99*n)-1]:F2} maxMs={sorted[^1]:F2} threadBytesPerRead={allocated[k]/n} processCpuMs={cpu[k]:F2} workingSetBytes={process.WorkingSet64}");
        }
    }
}
