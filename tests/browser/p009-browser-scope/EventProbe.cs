using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

// Test-only dynamic document. Invoke is a controlled fixture stimulus. It is
// never counted as a Godview action or a production authorization receipt.
internal static class EventProbe
{
    internal const string Page = """
        <button id="go">Publish marker</button><section id="out"></section>
        <script>
        let n=0;
        document.querySelector('#go').onclick=()=>{
          const id=++n, delay=[0,55,170][Math.floor((id-1)/3)%3];
          setTimeout(()=>{
            const el=document.createElement('button');
            el.textContent='Result '+id;
            document.querySelector('#out').replaceChildren(el);
            navigator.sendBeacon('/marker?q='+id);
          },delay);
        };
        </script>
        """;

    internal static void Compare(nint h,Func<int,int> count)
    {
        Exception? fault=null;
        var thread=new Thread(()=>{
            try { Measure(h,count); }
            catch(Exception e){fault=e;}
        }) {IsBackground=true};
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        if(!thread.Join(TimeSpan.FromMinutes(3)))
            throw new TimeoutException("Observation worker still active. Retirement unproven.");
        if(fault!=null)throw new Exception("UIA observer comparison",fault);
    }

    static void Measure(nint h,Func<int,int> count)
    {
        var root=AutomationElement.FromHandle(h);
        var doc=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
        var button=doc.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Publish marker"));
        var invoke=(InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern);
        using var wake=new AutoResetEvent(false);
        object gate=new();
        bool accepting=true;
        int callbacks=0,late=0;
        StructureChangedEventHandler handler=(_,_)=>{
            lock(gate){
                if(!accepting){late++;return;}
                callbacks++;
                wake.Set();
            }
        };
        using var process=Process.GetCurrentProcess();
        var timer=Stopwatch.StartNew();
        Automation.AddStructureChangedEventHandler(doc,TreeScope.Subtree,handler);
        double setup=timer.Elapsed.TotalMilliseconds;
        const int rounds=36;
        var times=new double[3,rounds];
        int[] reads=new int[3],noHints=new int[3],multiple=new int[3],signals=new int[3];
        double[] cpu=new double[3];
        long[] bytes=new long[3];
        int sequence=0;
        try {
            for(int r=0;r<rounds;r++){
                for(int slot=0;slot<3;slot++){
                    // Six permutations, each under all three fixture delays.
                    int order=r/3;
                    int k=((order%2==0?slot:2-slot)+order/2)%3;
                    int id=++sequence;
                    var target=new PropertyCondition(AutomationElement.NameProperty,"Result "+id);
                    int before;
                    lock(gate){wake.Reset();before=callbacks;}
                    var initial=process.TotalProcessorTime;
                    long allocated=GC.GetAllocatedBytesForCurrentThread();
                    timer.Restart();
                    invoke.Invoke();
                    int interval=k==0?125:30;
                    while(true){
                        reads[k]++;
                        var marker=doc.FindFirst(TreeScope.Descendants,target);
                        if(marker!=null && !marker.Current.IsOffscreen)break;
                        if(timer.ElapsedMilliseconds>=2500)throw new Exception($"Missing live marker {id}");
                        if(k==2){
                            if(wake.WaitOne(interval))Thread.Sleep(5); // coalesce bursts
                        }else Thread.Sleep(interval);
                        if(k!=0)interval=Math.Min(interval*2,200);
                    }
                    times[k,r]=timer.Elapsed.TotalMilliseconds;
                    bytes[k]+=GC.GetAllocatedBytesForCurrentThread()-allocated;
                    cpu[k]+=(process.TotalProcessorTime-initial).TotalMilliseconds;
                    lock(gate){
                        int delta=callbacks-before;
                        signals[k]+=delta;
                        if(delta==0)noHints[k]++;
                        if(delta>1)multiple[k]++;
                    }
                    if(!SpinWait.SpinUntil(()=>count(id)>0,1500) || count(id)!=1)
                        throw new Exception($"Wrong marker cardinality {id}");
                }
            }
        }finally{
            lock(gate)accepting=false;
            timer.Restart();
            Automation.RemoveStructureChangedEventHandler(doc,handler);
            double removal=timer.Elapsed.TotalMilliseconds;
            lock(gate)Console.WriteLine($"SUBSCRIPTION addMs={setup:F2} removeMs={removal:F2} callbacks={callbacks} lateAtRemoval={late}");
        }
        for(int k=0;k<3;k++){
            var sorted=Enumerable.Range(0,rounds).Select(i=>times[k,i]).Order().ToArray();
            Console.WriteLine($"OBSERVE mode={new[]{"fixed","adaptive","event"}[k]} n={rounds} p50={(sorted[17]+sorted[18])/2:F2} p95={sorted[34]:F2} p99={sorted[^1]:F2} max={sorted[^1]:F2} reads={reads[k]} signals={signals[k]} noSignal={noHints[k]} multiSignal={multiple[k]} cpuMs={cpu[k]:F2} threadBytesPerTrial={bytes[k]/rounds}");
        }
        for(int i=1;i<=sequence;i++)if(count(i)!=1)throw new Exception("Late duplicate marker");
    }
}
