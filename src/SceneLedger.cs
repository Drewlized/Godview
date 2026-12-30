using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;

namespace DrewOrbit;

// How the index's answer compares with what Godview did.
// Elsewhere is the serious one: a confident answer in a different place.
internal enum SceneVerdict{Agree,Elsewhere,OnlyIndex,NotFound,Unsure,Unread,BothAsk}
// Named: a control matched by name. Point: a position from reading text or from
// the model. Planner: a control the model chose. Asked: Godview stopped to ask.
internal enum SceneRoute{Named,Point,Planner,Asked}

// Writes counts, times and fixed words only. No method here accepts text, so a
// label, title, request or address cannot reach the file.
internal sealed class SceneLedger(string path,long limitBytes=1_000_000){
    readonly object gate=new();
    readonly List<double> text=new(),controls=new(),frames=new();
    long minute=long.MinValue;

    internal static SceneVerdict Judge(SceneFind index,Rectangle? today)=>today is not {} place
        ?index.Match==SceneMatch.Unique?SceneVerdict.OnlyIndex:SceneVerdict.BothAsk
        :index.Match switch{
            SceneMatch.Unique=>place.Contains(SceneIndex.Middle(index.Box)) || index.Box.Contains(SceneIndex.Middle(place))?SceneVerdict.Agree:SceneVerdict.Elsewhere,
            SceneMatch.Ambiguous=>SceneVerdict.Unsure,
            SceneMatch.Stale=>SceneVerdict.Unread,
            _=>SceneVerdict.NotFound
        };

    internal void Lookup(DateTime utc,SceneVerdict verdict,SceneRoute today,SceneFind index,double lookupMs,long frameAgeMs,int gaps)=>
        Write(string.Create(CultureInfo.InvariantCulture,
            $"{utc:yyyy-MM-ddTHH:mm:ssZ} lookup verdict={verdict} today={today} source={index.Source} candidates={index.Candidates} motion={index.Motion} lookupMs={lookupMs:F2} frameAgeMs={frameAgeMs} gaps={gaps}"));

    internal void Frame(double ms){lock(gate)Keep(frames,ms);}
    internal void Read(SceneRead kind,double ms){lock(gate)Keep(kind==SceneRead.Text?text:controls,ms);}
    static void Keep(List<double> list,double ms){if(list.Count<2000)list.Add(ms);}

    // At most one cost line a minute.
    internal void Cost(DateTime utc,int items,int gaps,int failures){
        string line;
        lock(gate){
            long now=utc.Ticks/TimeSpan.TicksPerMinute;
            if(minute==long.MinValue)minute=now;
            if(now==minute)return;
            minute=now;
            line=string.Create(CultureInfo.InvariantCulture,
                $"{utc:yyyy-MM-ddTHH:mm:ssZ} cost frames={frames.Count} frameP95Ms={P95(frames):F1} textReads={text.Count} textP95Ms={P95(text):F0} controlReads={controls.Count} controlP95Ms={P95(controls):F0} items={items} gaps={gaps} failures={failures}");
            frames.Clear();text.Clear();controls.Clear();
        }
        Write(line);
    }
    static double P95(List<double> list){
        if(list.Count==0)return 0;
        var sorted=list.OrderBy(v=>v).ToArray();
        return sorted[(int)Math.Ceiling(sorted.Length*.95)-1];
    }
    void Write(string line){
        lock(gate)try{
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var file=new FileInfo(path);
            if(file.Exists && file.Length+line.Length+1>limitBytes)return;
            File.AppendAllText(path,line+"\n");
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
    }
}
