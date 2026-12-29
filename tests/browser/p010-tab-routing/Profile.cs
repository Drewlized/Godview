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
        Action guard, Action<string> verify, Func<int> count, Func<string> observed, int block, CancellationToken token) {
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
                case "readName":case "readBounds":case "readEnabled":case "readOffscreen":case "readSelected":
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
            // Counterbalance backend against direction and block order.
            bool forceUIA=((i + block) & 3)<2;
            AppDomain.CurrentDomain.SetData("P010.noMSAA",forceUIA);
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
            Require(edge==(forceUIA?"uia":"msaa"),"Unexpected timing backend");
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
            Console.WriteLine($"dispatch {label} sample={i} backend={edge} block={block}");
        }

        // Keep diagnostic collection independent from the mandatory release gate.
        // Never reissue a selection, even when the local task reports cancellation.
        string[] original={"before","discovered","properties","transition","lastRead","commit","revoked","concurrent","returned"};
        string[] properties={"readName","readBounds","readEnabled","readOffscreen","readSelected"};
        var extra=properties.SelectMany(name=>new[]{"cancel-"+name,"revoke-"+name}).Append("revoke-transition");
        foreach(bool fallback in new[] {false,true})
        foreach(string phase in original.Concat(extra)){
            bool extension=!original.Contains(phase);
            bool revoke=phase=="revoked" || phase.StartsWith("revoke-",StringComparison.Ordinal);
            string hook=extension?phase.Split('-')[1]:phase;
            if(hook=="transition" && !fallback)continue;
            AppDomain.CurrentDomain.SetData("P010.noMSAA",fallback);
            for(int i=0;i<(extension?1:4);i++){
                guard();
                string prior=observed();
                Require(prior is "Alpha" or "Bravo","Unexpected initial document");
                verify(prior);
                string expected=prior=="Alpha"?"Bravo":"Alpha";
                int initial=count();
                marks.Clear();
                using var cancel=CancellationTokenSource.CreateLinkedTokenSource(token);
                using var entering=new ManualResetEventSlim(false);
                long interrupted=0;
                bool revoked=false,stopped=false;
                int readNumber=0,propertyNumber=0;
                void Guard(){
                    guard();
                    if(revoked)throw new UnauthorizedAccessException("Fixture grant withdrawn");
                }
                void Interrupt(){
                    Interlocked.Exchange(ref interrupted,Now());
                    if(revoke)revoked=true;
                    else cancel.Cancel();
                }
                var correction=phase=="concurrent" ? Task.Run(()=>{
                    if(!entering.Wait(5000,token))throw new TimeoutException("No native boundary");
                    Interrupt();
                }) : Task.CompletedTask;
                AppDomain.CurrentDomain.SetData("P010.probe",(Action<string>)(stage=>{
                    Mark(stage);
                    bool finalRead=stage=="lastRead" && ++readNumber==2;
                    if(extension && stage==hook && (stage=="transition" || ++propertyNumber==2)){
                        Interrupt();
                        // Simulate slow validation after the read and before the next check.
                        Thread.Sleep(5+block*5);
                    }
                    if((phase is "lastRead" or "revoked")?finalRead:stage==phase){
                        // Vary scheduling without moving the deterministic injection point.
                        switch((block+i)%4){
                            case 1: Thread.Yield();break;
                            case 2: Thread.Sleep(1);break;
                            case 3: Task.Run(Interrupt).GetAwaiter().GetResult();return;
                        }
                        Interrupt();
                    }
                    if(stage is "msaa" or "uia")entering.Set();
                }));
                if(phase=="before")Interrupt();
                try{choose(window,prior=="Bravo"?-2:2,cancel.Token,false,Guard);}
                catch(OperationCanceledException) when(cancel.IsCancellationRequested){stopped=true;}
                catch(UnauthorizedAccessException) when(revoked){stopped=true;}
                long completed=Now();
                correction.GetAwaiter().GetResult();
                Require(interrupted!=0,"Injection point missed");
                string backend=marks.ContainsKey("uia")?"uia":marks.ContainsKey("msaa")?"msaa":"none";
                bool entered=backend!="none";
                // The browser's visibility beacon and foreground title are the oracle.
                // Do not infer the observed page from the native return or exception.
                if(entered)SpinWait.SpinUntil(()=>count()!=initial,4000);
                Thread.Sleep(120+30*i);
                string actual=observed();
                verify(actual);
                int changes=count()-initial;
                bool accepted=marks.TryGetValue("returned",out long returned);
                Console.WriteLine($"{(extension?"extra":"effect")} {label} block={block} fallback={fallback} phase={phase} trial={i} " +
                    $"prior={prior} target={expected} actual={actual} changes={changes} backend={backend} " +
                    $"stopped={stopped} returned={accepted} inside={accepted && interrupted<returned} " +
                    $"local_ms={Elapsed(interrupted,completed):F4} observed_ms={Elapsed(interrupted,Now()):F4}");
                Require(entered==accepted,"Uncertain native entry. Stop without retry.");
                Require(changes is 0 or 1 && (changes==0?actual==prior:actual==expected),"Unexpected or duplicate effect");
                if(phase is not ("concurrent" or "returned") && (changes!=0 || entered))
                    Console.WriteLine($"BLOCKER {label} {backend} {phase} actual={actual} changes={changes}");
            }
        }
    }
}
