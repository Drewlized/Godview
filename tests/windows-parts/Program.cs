using System.Diagnostics;
using System.Reflection;
using DrewOrbit;
using Vortice.DXGI;

// Windows only. Do the calls into Windows for the card's free memory and the processor's load work, and do they
// leave anything open? A computer without a graphics card can't show the numbers of a real one.
int failed=0;
void Check(string what,bool good){if(!good)failed++;Console.WriteLine((good?"PASS ":"FAIL ")+what);}
int Handles(){using var self=Process.GetCurrentProcess();return self.HandleCount;}

var cards=new List<(string Name,string Path,long Bytes)>();
using(var factory=DXGI.CreateDXGIFactory1<IDXGIFactory1>())
    for(uint i=0;factory.EnumAdapters1(i,out var a).Success;i++)using(a){
        var d=a.Description1;cards.Add((d.Description.Trim(),CardMemory.Path(d.Luid.HighPart,d.Luid.LowPart),(long)(ulong)d.DedicatedVideoMemory));
        Console.WriteLine($"card {cards[^1]}");
    }
var instances=PerformanceCounterCategory.Exists("GPU Adapter Memory")?new PerformanceCounterCategory("GPU Adapter Memory").GetInstanceNames():[];
Console.WriteLine("counter instances: "+(instances.Length==0?"none":string.Join(", ",instances)));
var make=typeof(CardMemory).GetConstructors(BindingFlags.NonPublic|BindingFlags.Instance).Single();
CardMemory Counter(string path,long total)=>(CardMemory)make.Invoke(["counter",null,total,path,()=>{}]);
foreach(var c in cards){
    using var m=CardMemory.Open(c.Name,()=>{});
    Console.WriteLine($"{c.Name}: free {m.FreeMiB()?.ToString()??"unknown"} MiB");
    // As if the card had 16 GB, so that the counter is read on a computer without its own graphics memory.
    using var counter=Counter(c.Path,16L<<30);int? free=counter.FreeMiB();
    bool listed=instances.Any(i=>c.Path.Contains(i,StringComparison.OrdinalIgnoreCase));
    Console.WriteLine($"  counter {(listed?"listed":"not listed")}, free {free?.ToString()??"unknown"} of 16384 MiB");
    Check($"{c.Name}: the counter answers when Windows lists it",!listed || free is >0 and <=16384);
    var took=Stopwatch.StartNew();var each=CardTaker.Read(m.Luid);
    Console.WriteLine($"  {each.Count} programs hold {each.Values.Sum()>>20} MiB of it, read in {took.Elapsed.TotalMilliseconds:0} ms");
    Check($"{c.Name}: each program's part is known on a card in use",free is null or >16000 || each.Count>0);
}
using(var self=Process.GetCurrentProcess())Check("Windows lets a program wait behind others on the card",GraphicsShare.Yield(self));
using(var none=CardMemory.Open("No such card",()=>{}))Check("an unknown card has no number",none.FreeMiB()==null);
using(var bad=Counter(CardMemory.Path(0x7abc,0x1234),16L<<30))Check("a card that Windows doesn't count has no number",bad.FreeMiB()==null);
if(cards.Count>0){
    void Round(){using var m=CardMemory.Open(cards[0].Name,()=>{});m.FreeMiB();using var c=Counter(cards[0].Path,16L<<30);c.FreeMiB();}
    for(int i=0;i<20;i++)Round();
    GC.Collect();GC.WaitForPendingFinalizers();int before=Handles();
    var took=Stopwatch.StartNew();for(int i=0;i<200;i++)Round();
    GC.Collect();GC.WaitForPendingFinalizers();int after=Handles();
    Console.WriteLine($"200 times opened and closed: handles {before} to {after}, {took.Elapsed.TotalMilliseconds/200:0.0} ms each");
    Check("opening and closing the card's numbers leaves nothing open",after-before<20);
    using var one=Counter(cards[0].Path,16L<<30);took.Restart();for(int i=0;i<200;i++)one.FreeMiB();
    Console.WriteLine($"one look {took.Elapsed.TotalMilliseconds/200:0.00} ms");
}
// The whole watch, as the engine uses it.
CardWatch.Placed(cards.Count>0?cards[0].Name:"none",3L<<30,CardWatch.Free(cards.Count>0?cards[0].Name:"none"));await Task.Delay(5000);
Check("without a number nothing has to leave",!CardWatch.Aside);CardWatch.Closed();
var use=new ProcessorUse();
use.Begin();await Task.Delay(1500);double? quiet=use.SinceBegin();
bool stop=false;var busy=Enumerable.Range(0,Environment.ProcessorCount).Select(_=>{var t=new Thread(()=>{while(!Volatile.Read(ref stop)){}});t.Start();return t;}).ToList();
use.Begin();await Task.Delay(1500);double? full=use.SinceBegin();Volatile.Write(ref stop,true);busy.ForEach(t=>t.Join());
Console.WriteLine($"processor quiet {quiet:0}%, full {full:0}%");
Check("the processor's load is read",quiet is >=0 and <70 && full>85);
Console.WriteLine(failed==0?"All passed.":failed+" failed.");return failed;
