// Offline diagnostic only. Never attaches to a running process.
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Etlx;
using Microsoft.Diagnostics.Tracing.Parsers.Clr;

if(args.Length!=2)throw new ArgumentException("Supply the exact baseline and candidate nettrace files.");
foreach(string path in args){
    string name=Path.GetFileName(path);
    string variant=name.StartsWith("baseline-")?"baseline":name.StartsWith("candidate-")?"candidate":throw new ArgumentException("Unexpected fixture trace.");
    string expected=variant=="baseline"?"7c9ae958e596be865988b43190909db75c8ef831dab4db270b2b6750dfd0c5a3":"d81a5cf4641ce000356f3b50b64c7a96cfc1edef102ecc48350c8ddf768f28e5";
    using(var input=File.OpenRead(path)){
        string hash=Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
        if(hash!=expected)throw new InvalidDataException("Artifact trace hash differs: "+name);
    }
    int ticks=0,stackTicks=0,classifiedTicks=0;
    long weighted=0,stackWeighted=0;
    var groups=new Dictionary<string,(int Samples,long Weight)>();
    var types=new Dictionary<string,(int Samples,long Weight)>();
    var sites=new Dictionary<string,(int Samples,long Weight)>();
    static void Add(Dictionary<string,(int Samples,long Weight)> map,string key,long weight){
        var old=map.GetValueOrDefault(key);
        map[key]=(old.Samples+1,old.Weight+weight);
    }
    string etlx=TraceLog.CreateFromEventPipeDataFile(path);
    using(var log=new TraceLog(etlx)){
        foreach(var e in log.Events.ByEventType<GCAllocationTickTraceData>()){
            long weight=e.AllocationAmount64>0?e.AllocationAmount64:e.AllocationAmount;
            if(weight<=0)continue;
            ticks++;weighted+=weight;
            var stack=e.CallStack();
            string group="unknown",site="unresolved";
            bool scroll=false,telemetry=false,fixture=false,uia=false;
            if(stack!=null){stackTicks++;stackWeighted+=weight;}
            for(int depth=0;stack!=null&&depth<128;depth++,stack=stack.Caller){
                string frame=stack.CodeAddress.FullMethodName??"";
                if(frame.Contains("DrewOrbit.Desktop.NavigateScroll",StringComparison.Ordinal)||
                    frame.Contains("DrewOrbit.Desktop.ApplyScroll",StringComparison.Ordinal))scroll=true;
                if(frame.Contains("DrewOrbit.ScrollIntegration",StringComparison.Ordinal)){
                    fixture=true;
                    if(frame.Contains("Serve",StringComparison.Ordinal))telemetry=true;
                }
                if(frame.Contains("System.Windows.Automation",StringComparison.Ordinal)||
                    frame.Contains("MS.Internal.Automation",StringComparison.Ordinal))uia=true;
                if(site=="unresolved"&&(frame.Contains("DrewOrbit.",StringComparison.Ordinal)||frame.Contains("System.Windows.Automation",StringComparison.Ordinal)||frame.Contains("MS.Internal.Automation",StringComparison.Ordinal)))
                    site=frame.Length>240?frame[..240]:frame;
            }
            if(scroll)group=uia?"scroll-with-uia-frame":"scroll-other-frame";
            else if(telemetry)group="telemetry-handler";
            else if(fixture)group="other-harness";
            else if(uia)group="uia-without-scroll-frame";
            if(group!="unknown")classifiedTicks++;
            Add(groups,group,weight);
            Add(types,string.IsNullOrEmpty(e.TypeName)?"unknown":e.TypeName,weight);
            Add(sites,group+" | "+site,weight);
        }
    }
    if(ticks==0)throw new InvalidDataException("No allocation tick events parsed.");
    Console.WriteLine("TRACE_SUMMARY "+JsonSerializer.Serialize(new{variant,trace=name,ticks,weightedTickBytes=weighted,stackTicks,stackWeightedBytes=stackWeighted,classifiedTicks}));
    foreach(var (category,map) in new[]{("group",groups),("type",types),("site",sites)})
        foreach(var row in map.OrderByDescending(x=>x.Value.Weight).Take(25))
            Console.WriteLine("TRACE_SAMPLE "+JsonSerializer.Serialize(new{variant,category,key=row.Key,samples=row.Value.Samples,weightedTickBytes=row.Value.Weight}));
}
Console.WriteLine("PASS offline allocation-tick extraction; sampled weights are not exact object-type or native allocation bytes.");
