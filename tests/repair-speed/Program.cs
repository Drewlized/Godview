using System.Diagnostics;
using DrewOrbit;

foreach(var (said,wanted) in new[]{
    ("can you please type quote never mind unquote","can you please type \"never mind\""),
    ("would you please search for blue flowers","would you please search for blue flowers"),
    ("can you please do not send this","can you please do not send this")
}){
    var turn=SpokenRepair.Resolve(said);
    if(turn.Text!=wanted)throw new Exception($"Unexpected correction: {turn}");
}
if(SpokenRepair.Resolve("stop","search for roses",true).Kind!=SpokenRepair.Kind.Withdrawn)
    throw new Exception("Failed to withdraw pending search");

// Exercise the same hot path as normal final speech without WPF or action callbacks.
string[] requests=[
    "please search for blue flowers", "copy five blue flowers",
    "set volume to 88 percent", "volume down"
];
const int n=512;
long[] times=new long[n];
long bytes=0;
for(int i=-64;i<n;i++){
    string words=requests[(i+64)%requests.Length];
    long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
    var turn=SpokenRepair.Resolve(words);
    long elapsed=Stopwatch.GetTimestamp()-start;
    if(turn.Kind!=SpokenRepair.Kind.Same || turn.Text!=words)throw new Exception($"Changed request {turn}");
    if(i<0)continue;
    bytes+=GC.GetAllocatedBytesForCurrentThread()-before;
    times[i]=elapsed;
}
Array.Sort(times);
double us=1e6/Stopwatch.Frequency;
Console.WriteLine($"repair n={n} p50={times[n/2]*us:F2} us p95={times[n*95/100]*us:F2} us bytes/turn={bytes/n}");

// A stuttering transcript stays under Resolve's 400-character ceiling.
// The same prefix may arrive with a quoted or a non-dictation request.
foreach(var repeats in new[]{1,10,18}){
    string words=string.Concat(Enumerable.Repeat("can you please ",repeats))+"search for blue flowers";
    var timer=Stopwatch.StartNew();
    var result=SpokenRepair.Resolve(words);
    timer.Stop();
    Console.WriteLine($"prefixes={repeats} repair={timer.Elapsed.TotalMilliseconds:F3} ms");
    if(result.Text!=words)throw new Exception($"Changed request: {result}");
    if(timer.ElapsedMilliseconds>500)throw new Exception("Command repair blocked for over half a second");
}

if(bytes/n>60000)throw new Exception("Excessive warm speech repair allocations");
