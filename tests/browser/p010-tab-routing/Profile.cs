using System.Diagnostics;
using System.Globalization;

// Runs in a fresh process/profile each block. The timing builds only add
// synchronous probes during timing. Forced fallback runs separately afterwards.
// The uninstrumented product is tested separately.
internal static partial class Chrome
{
    static void Profile(string label, nint window, Process browser,
        Func<string,int> relative, Func<string,int> ordinal,
        Func<nint,int,CancellationToken,bool,Action?,string> choose,
        Action guard, Action<string> verify, Func<int> count, CancellationToken token) {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        using var process = Process.GetCurrentProcess();
        var marks = new Dictionary<string,long>(12);
        long Now() => Stopwatch.GetTimestamp();
        double Elapsed(long start, long end) => Stopwatch.GetElapsedTime(start,end).TotalMilliseconds;
        double Stage(string first, string last) => Elapsed(marks[first],marks[last]);
        int finds=0, reads=0;
        long readStart=0, readTicks=0;
        void Mark(string stage) {
            switch(stage) {
                case "lastRead": case "properties": break;
                case "findAll": finds++; break;
                case "document": reads++; readStart=Now(); break;
                case "documentEnd": readTicks+=Now()-readStart; break;
                default: marks.Add(stage, Now()); break;
            }
        }
        AppDomain.CurrentDomain.SetData("P010.probe", (Action<string>)Mark);
        Console.WriteLine("fields parse_ms discovery_ms resolve_ms guard_ms bridge_pre_ms native_ms " +
            "bridge_post_ms readiness_ms receipt_ms total_ms cpu_ms alloc_B rss_MiB private_MiB handles threads browser_main_cpu_ms browser_main_rss_MiB " +
            "dispatch_start_ms document_lookup_ms document_reads controls_findall_calls");
        const double MiB = 1024 * 1024;
        for (int i = 0; i <= 40; i++) {
            guard();
            int initial = count();
            // Pick a different fixture even if startup restored the second tab.
            bool bravo = browser.MainWindowTitle.StartsWith("P010 Bravo");
            string expected = bravo ? "Alpha" : "Bravo";
            string command = bravo ? "previous tab" : "select tab two";
            marks.Clear();
            process.Refresh();
            var cpu = process.TotalProcessorTime;
            var chromeCpu = browser.TotalProcessorTime;
            long bytes = GC.GetTotalAllocatedBytes(true);
            finds=reads=0;
            readTicks=0;
            Mark("start");
            int index = relative(command);
            if (index == 0) index = ordinal(command);
            Mark("choose");
            string reply = choose(window,index,token,false,guard);
            Mark("ready");
            Require(reply.StartsWith("Showing tab "), "Unverified timed selection: " + reply);
            verify(expected);
            Mark("verified");
            long allocated = GC.GetTotalAllocatedBytes(true) - bytes;
            Require(count() == initial + 1, "Missing or additional visibility transition");
            process.Refresh();
            browser.Refresh();
            var edge = marks.ContainsKey("uia") ? "uia" : "msaa";
            double[] costs = [
                Stage("start","choose"), Stage("choose","discovered"), Stage("discovered","resolved"),
                Stage("resolved","bridge"), Stage("bridge",edge), Stage(edge,"returned"),
                Stage("returned","settle"), Stage("settle","ready"), Stage("ready","verified"),
                Stage("start","verified"), (process.TotalProcessorTime-cpu).TotalMilliseconds, allocated,
                process.WorkingSet64/MiB, process.PrivateMemorySize64/MiB, process.HandleCount,
                process.Threads.Count, (browser.TotalProcessorTime-chromeCpu).TotalMilliseconds, browser.WorkingSet64/MiB,
                Stage("start",edge), Elapsed(0,readTicks), reads, finds
            ];
            Console.WriteLine($"sample {label} {(i==0?"cold":"warm")} " +
                string.Join(" ",costs.Select(v => v.ToString("F5"))));
            Console.WriteLine($"dispatch {label} sample={i} backend={edge}");
        }

        // Simulate a speech correction before commit, near the call, and
        // on its return. No retry or second action while outcome is uncertain.
        foreach (bool fallback in new[] { false, true })
        foreach (string phase in new[] { "before", "discovered", "properties", "lastRead", "commit", "concurrent", "returned" }) {
            AppDomain.CurrentDomain.SetData("P010.noMSAA",fallback);
            for (int i = 0; i < (phase is "before" or "discovered" ? 1 : 4); i++) {
                guard();
                int initial = count();
                bool bravo = browser.MainWindowTitle.StartsWith("P010 Bravo");
                var prior = bravo ? "Bravo" : "Alpha";
                var expected = bravo ? "Alpha" : "Bravo";
                marks.Clear();
                using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
                using var entering = new ManualResetEventSlim(false);
                int readNumber=0;
                long cancelled = 0;
                void Interrupt() {
                    Interlocked.Exchange(ref cancelled, Now());
                    cancel.Cancel();
                }
                var correction = phase == "concurrent" ? Task.Run(() => {
                    if (!entering.Wait(5000,token)) throw new TimeoutException("No native boundary");
                    Interrupt();
                }) : Task.CompletedTask;
                AppDomain.CurrentDomain.SetData("P010.probe", (Action<string>)(stage => {
                    Mark(stage);
                    if (stage == phase && (stage!="lastRead" || ++readNumber==2)) Interrupt();
                    if (stage is "msaa" or "uia") entering.Set();
                }));
                if (phase=="before") Interrupt();
                bool stopped = false;
                try {
                    choose(window, bravo ? -2 : 2, cancel.Token, false, guard);
                } catch (OperationCanceledException) when (cancel.IsCancellationRequested) { stopped = true; }
                long completed = Now();
                correction.GetAwaiter().GetResult();
                bool dispatched = marks.ContainsKey("uia") || marks.ContainsKey("msaa");
                string backend = marks.ContainsKey("uia") ? "uia" : dispatched ? "msaa" : "none";
                Require(!fallback || backend!="msaa","Forced fallback used MSAA");
                Require(dispatched==marks.ContainsKey("returned"),"Unreconciled native entry");
                Require(cancelled != 0 && stopped, "Correction was not observed");
                if(phase is "before" or "discovered" or "properties" || (phase=="commit" || phase=="lastRead") && !fallback)
                    Require(!dispatched,"Dispatched despite cancellation before native call");
                if(phase is "concurrent" or "returned")Require(dispatched,"Missing native entry");
                // A known shared fallback gap is recorded independently from safety assertions.
                // Reconcile even if the request was cancelled before UIA Select.
                if((phase=="commit" || phase=="lastRead") && dispatched)
                    Console.WriteLine($"BLOCKER {label} UIA entered after cancellation at {phase}");
                verify(dispatched ? expected : prior);
                Thread.Sleep(100);
                Require(count() == initial + (dispatched ? 1 : 0), "Late or additional transition");
                Console.WriteLine($"cancel {label} {phase} fallback={fallback} backend={backend} inside_envelope={dispatched && cancelled < marks["returned"]} " +
                    $"dispatched={dispatched} latency_ms={Elapsed(cancelled,completed):F4}");
            }
        }
    }
}
