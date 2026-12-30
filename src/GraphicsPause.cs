using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DrewOrbit;

internal enum GraphicsSign{DriverError,EngineLost,UnexpectedShutdown}

// Decides when Godview may use the graphics card. After a driver problem it waits,
// and it waits longer each time, so a bad driver never meets a load and crash loop.
// Windows allows five resets in a minute before it stops the PC.
internal sealed class GraphicsPause{
    static readonly TimeSpan Day=TimeSpan.FromHours(24),Same=TimeSpan.FromMinutes(2),Reboot=TimeSpan.FromMinutes(10);
    readonly object gate=new();
    readonly TimeProvider clock;
    readonly ITimer resume;
    readonly List<(DateTimeOffset At,GraphicsSign Sign)> signs=new();
    DateTimeOffset until;
    GraphicsSign latest;
    bool announced;
    // Raised when a pause begins and when it ends. Nothing runs in between.
    internal event Action? Changed;
    internal GraphicsPause(TimeProvider clock){
        this.clock=clock;
        resume=clock.CreateTimer(_=>Settle(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
    }
    internal bool Paused {get{lock(gate)return clock.GetUtcNow()<until;}}
    internal DateTimeOffset Until {get{lock(gate)return until;}}
    internal string Reason {get{lock(gate)return latest==GraphicsSign.EngineLost?
        "The AI engine stopped while it was using the graphics card":"The graphics driver had a problem";}}

    internal void Report(GraphicsSign sign)=>Report([(clock.GetUtcNow(),sign)]);
    internal void Report(IEnumerable<(DateTimeOffset At,GraphicsSign Sign)> found){
        lock(gate){
            var now=clock.GetUtcNow();
            foreach(var sign in found)if(sign.At>now-Day)signs.Add(sign with{At=sign.At>now?now:sign.At});
            signs.RemoveAll(s=>s.At<=now-Day);
            signs.Sort((a,b)=>a.At.CompareTo(b.At));
            // A burst of errors keeps its ends only.
            for(int i=signs.Count-2;i>0;i--)
                if(signs[i-1].Sign==signs[i].Sign && signs[i].Sign==signs[i+1].Sign && signs[i+1].At-signs[i-1].At<=Same)signs.RemoveAt(i);
            (until,var sign2)=Judge(signs);
            if(sign2 is GraphicsSign last)latest=last;
        }
        Settle();
    }
    // One wait for the first problem in a day, longer waits for more. A PC that went
    // down soon after a driver problem counts twice. A shutdown alone counts for nothing.
    internal static (DateTimeOffset Until,GraphicsSign? Last) Judge(IReadOnlyList<(DateTimeOffset At,GraphicsSign Sign)> signs){
        int strikes=0;DateTimeOffset end=default;GraphicsSign? last=null;
        foreach(var (at,sign) in signs){
            if(sign==GraphicsSign.UnexpectedShutdown){
                if(strikes==0 || at-end>Reboot)continue;
                strikes++;end=at;continue;
            }
            if(strikes==0 || at-end>Same)strikes++;
            end=at;last=sign;
        }
        return strikes==0?(default,null):(end+Wait(strikes),last);
    }
    internal static TimeSpan Wait(int strikes)=>strikes switch{1=>TimeSpan.FromMinutes(5),2=>TimeSpan.FromMinutes(30),_=>TimeSpan.FromHours(6)};
    void Settle(){
        bool tell;
        lock(gate){
            var left=until-clock.GetUtcNow();
            bool paused=left>TimeSpan.Zero;
            resume.Change(paused?left+TimeSpan.FromMilliseconds(20):Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
            tell=paused!=announced;announced=paused;
        }
        if(tell)foreach(var listener in Changed?.GetInvocationList()??[])
            try{((Action)listener)();}catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
    }
    // Large models are too slow on the processor.
    internal static string Lighter(string model,Func<string,bool> present)=>
        model is "2B" or "4B" || model.EndsWith("cpu",StringComparison.OrdinalIgnoreCase)?model:
        new[]{"4B","2B"}.FirstOrDefault(present)??model;
    // With less than this free, even a partly placed model would crowd out the desktop.
    internal const int LeastFreeMiB=2560;
    internal static bool Crowded(int? free)=>free is int mib && mib<LeastFreeMiB;
}
