using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// One change that Godview made and checked. Kinds: "move", "copy", "folder", "cells", "document", "setting", "text",
/// and "none" for what can't be put back. Add one for each file, range or setting, right after the change.
/// </summary>
internal sealed record UndoStep(string Kind,string Say,string? From=null,string? To=null,string? Before=null,string? After=null,string? Why=null)
{
    // Null when it was put back, otherwise a short plain reason. Used instead of the shared way for its kind.
    internal Func<CancellationToken,Task<string?>>? Back{get;init;}
    // Putting it back removes something or could cut the person off, so it asks first.
    internal bool Asks{get;init;}
    internal bool CanGoBack=>Kind!="none" && (Back!=null || UndoLog.Ways.ContainsKey(Kind));
    // Paths and text never reach a log by accident.
    public override string ToString()=>Kind;
}

internal sealed class UndoJob(string title,DateTimeOffset at)
{
    readonly List<UndoStep> steps=new();
    internal string Title=>title;
    /// <summary>It is also kept for after a restart.</summary>
    internal bool Lasts{get;set;}
    internal DateTimeOffset At{get;private set;}=at;
    internal UndoStep[] Steps{get{lock(steps)return steps.ToArray();}}
    internal void Add(UndoStep step,DateTimeOffset now){lock(steps)steps.Add(step);At=now;}
    internal void First(UndoStep step){lock(steps)steps.Insert(0,step);if(Lasts)UndoLog.Keep();}
    internal void Remove(UndoStep step){lock(steps){int i=steps.FindLastIndex(s=>ReferenceEquals(s,step));if(i>=0)steps.RemoveAt(i);}if(Lasts)UndoLog.Keep();}
}

/// <summary>What Godview changed, kept only in memory. Closing Godview forgets it, except what UndoKept holds.</summary>
internal static class UndoLog
{
    internal const int Capacity=10;
    internal static readonly TimeSpan Kept=TimeSpan.FromHours(12);
    internal static Func<DateTimeOffset> Clock=()=>DateTimeOffset.UtcNow;
    internal static readonly ConcurrentDictionary<string,Func<UndoStep,CancellationToken,Task<string?>>> Ways=new(StringComparer.Ordinal){
        ["move"]=UndoFiles.MoveBack,["copy"]=UndoFiles.RemoveCopy,["folder"]=UndoFiles.RemoveFolder};
    static readonly object gate=new();
    static readonly List<UndoJob> jobs=new();
    static readonly UndoJob ignored=new("",default);
    // Follows a request into its background work, so a late step still joins its own job.
    static readonly AsyncLocal<UndoJob?> current=new();
    static UndoJob? latest;
    static bool asked;
    // From before the restart, only once somebody asks. Call with the gate held.
    static void Earlier(){if(asked)return;asked=true;jobs.InsertRange(0,UndoKept.Load(Clock()));}
    internal static void Keep(){UndoJob[] keep;lock(gate){Earlier();keep=jobs.Where(j=>j.Lasts).ToArray();}UndoKept.Save(keep);}
    /// <summary>As if Godview had just started. For the tests.</summary>
    internal static void Restart(){lock(gate){jobs.Clear();latest=null;asked=false;}}

    /// <summary>Call at the start of every request. A request that changes nothing leaves no job.</summary>
    internal static void Begin(string title){
        var job=new UndoJob(title,Clock());
        current.Value=job;lock(gate)latest=job;
    }
    internal static void Add(UndoStep step){
        var job=current.Value;
        if(ReferenceEquals(job,ignored))return;
        lock(gate){
            if(job==null)current.Value=latest=job=new("",Clock());
            job.Add(step,Clock());
            if(!jobs.Contains(job))jobs.Add(job);
            if(jobs.Count>Capacity)jobs.RemoveAt(0);
        }
    }
    /// <summary>For what has to come last when a job goes back, such as saving the old text again. A job that changed nothing gets none.</summary>
    internal static void Last(UndoStep step){if(Current is {Steps.Length:>0} job)job.First(step);}
    /// <summary>The job of the request that runs now, and back to it when its question is answered. "Undo that" then takes back all of it.</summary>
    internal static UndoJob? Current=>ReferenceEquals(current.Value,ignored)?null:current.Value;
    internal static void Resume(UndoJob? job){if(job==null)return;current.Value=job;lock(gate)latest=job;}
    /// <summary>Changes made while putting a job back are not a new job.</summary>
    internal static void Undoing(UndoJob job){current.Value=ignored;lock(gate)latest=job;}
    internal static string? Stamp(string path)=>UndoFiles.Stamp(path);
    internal static void Clear(){lock(gate){jobs.Clear();latest=null;}}

    /// <summary>The newest job that has something to put back, and whether nothing was asked after it.</summary>
    internal static (UndoJob? Job,bool Last) Newest(){
        lock(gate){
            Earlier();
            jobs.RemoveAll(j=>Clock()-j.At>(j.Lasts?UndoKept.For:Kept) || j.Steps.Length==0);
            var job=jobs.LastOrDefault(j=>j.Steps.Any(s=>s.CanGoBack));
            return (job,job!=null && ReferenceEquals(job,latest));
        }
    }
    /// <summary>Nothing was asked after this job.</summary>
    internal static bool IsLatest(UndoJob job){lock(gate)return ReferenceEquals(job,latest);}
    /// <summary>The last job that changed something, also when none of it can be put back.</summary>
    internal static UndoJob? LastChange(){lock(gate){Earlier();return jobs.LastOrDefault(j=>j.Steps.Length>0);}}
}
