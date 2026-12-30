using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One answer of the AI model: how long it loaded, and how long the first word took after that.</summary>
internal readonly record struct ModelStep(double LoadMs,double FirstMs,double TotalMs,bool Processor);

/// <summary>What the PC was doing. Numbers and yes or no only: never a word, a picture or a program's name.</summary>
internal readonly record struct PcState(bool DriverPause,bool CardTaken,bool LowPower,bool ModelResting,double? Processor);

/// <summary>
/// Remembers why the last requests took their time. Kept in memory until Godview closes, never saved or sent.
/// </summary>
internal sealed class WhySlow
{
    internal const double LongMs=8000,AgainMs=600_000;
    sealed class Request(long at){internal readonly long At=at;internal double Total;internal bool Failed;internal PcState Pc;internal readonly List<ModelStep> Steps=new();}
    readonly object gate=new();
    readonly Queue<Request> past=new();
    Request? now;
    long told=long.MinValue/2;

    internal void Begin(long at){lock(gate)now=new(at);}
    internal void Model(ModelStep step){lock(gate)if(now is {} r && r.Steps.Count<64)r.Steps.Add(step);}
    internal void End(long at,bool failed,PcState pc){
        lock(gate){
            if(now is not {} r)return;
            now=null;r.Total=Math.Max(0,at-r.At);r.Failed=failed;r.Pc=pc;
            past.Enqueue(r);while(past.Count>20)past.Dequeue();
        }
    }
    static double Model(Request r)=>r.Steps.Sum(s=>s.LoadMs+s.TotalMs);
    // Something outside the request itself. The most useful one first.
    static string? Cause(Request r){
        double load=r.Steps.Sum(s=>s.LoadMs);
        bool slowPlace=r.Steps.Any(s=>s.Processor);
        if(r.Pc.ModelResting)return "the AI model kept failing and is being restarted";
        if(r.Pc.DriverPause && (slowPlace || r.Failed))return "the graphics driver had a problem, so the AI model ran on the slower processor";
        if(r.Pc.CardTaken && (slowPlace || r.Failed))return "another program was using your graphics card, so the AI model ran on the slower processor";
        if(r.Pc.Processor>=90)return "other programs were keeping the processor busy";
        if(load>=2500 && load>=r.Total*.3)return $"the AI model had to load first, which took {Seconds(load)}";
        if(r.Pc.LowPower && Model(r)>=r.Total*.5)return "the PC is running on battery, which slows it down";
        return null;
    }
    static string Seconds(double ms){int s=(int)Math.Round(ms/1000);return s<=1?"about a second":s+" seconds";}

    /// <summary>One line after a real wait for the model, at most every ten minutes. Long tasks are not a delay.</summary>
    internal string? Remark(long at,PcState pc){
        lock(gate){
            if(now is not {} r || at-told<AgainMs || !r.Steps.Any(s=>s.LoadMs+s.FirstMs>=LongMs))return null;
            r.Total=Math.Max(0,at-r.At);r.Pc=pc;
            if(Cause(r) is not {} why)return null;
            told=at;return "That was slow because "+why+".";
        }
    }
    internal string Explain(){
        lock(gate){
            if(past.Count==0)return "I haven’t done anything yet that I could explain.";
            var r=past.Last();
            string start=r.Failed?"That didn’t work, and ":$"That took {Seconds(r.Total)}. ";
            if(Cause(r) is {} why)return r.Failed?start+why+".":start+char.ToUpperInvariant(why[0])+why[1..]+".";
            if(r.Failed)return "That didn’t work, but the PC wasn’t the reason. The message I showed then says what I know.";
            if(r.Steps.Count>0 && Model(r)>=1000)return start+$"The AI model needed {Seconds(Model(r))} of that. Nothing else on the PC was in the way.";
            return start+"I didn’t find anything on the PC that slowed it down.";
        }
    }

    static readonly Regex question=new(@"^(?:(?:and|so|okay|ok|but|wait|hey) )*(?:why (?:was|is|were|are|did|does) (?:that|this|it|you|godview|the answer)(?: (?:take|taking|took|being|working|respond|responding|answer|answering|react|reacting))?(?: (?:so|that|too|such))*(?: (?:long|slow|slowly|a long time|slow today|slow right now|slow now|laggy|late))(?: (?:today|now|right now|just now|to answer|to respond|this time))?|"+
        @"what (?:took|is taking|was taking) (?:you |it |that )?so long|what (?:made|makes) (?:that|this|it|you) so slow|why so slow|why (?:did|has) (?:that|it) (?:fail|failed)|why did(?:n t| not) (?:that|it) work)$",
        RegexOptions.CultureInvariant);
    internal static bool Asks(string words)=>question.IsMatch(Regex.Replace(words.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim());
}

/// <summary>How busy all programs together kept the processor between two moments.</summary>
internal sealed class ProcessorUse
{
    long idle,total;
    internal static double? Share(long idle,long total)=>total<=0?null:Math.Clamp(100d*(total-idle)/total,0,100);
    internal void Begin()=>(idle,total)=Read();
    internal double? SinceBegin(){
        if(total==0)return null;
        var (i,t)=Read();
        return t==0?null:Share(i-idle,t-total);
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    // The kernel's time includes the idle time.
    static (long,long) Read()=>GetSystemTimes(out long i,out long k,out long u)?(i,k+u):(0,0);
}
