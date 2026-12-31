using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One answer of the AI model: how long it loaded, how long the first word took after that, and the processor time it used.</summary>
internal readonly record struct ModelStep(double LoadMs,double FirstMs,double TotalMs,bool Processor,double? ProcessorMs=null);

/// <summary>What the PC was doing. Own is Godview's share of the processor without the AI model, which is a program of its own. Numbers and yes or no only: never a word, a picture or a program's name.</summary>
internal readonly record struct PcState(bool DriverPause,bool CardTaken,bool LowPower,bool ModelResting,double? Processor,double? Own=0);

/// <summary>
/// Remembers why the last requests took their time. Kept in memory until Godview closes, never saved or sent.
/// </summary>
internal sealed class WhySlow
{
    internal const double LongMs=8000,AgainMs=600_000;
    internal static int Processors=Environment.ProcessorCount;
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
    // Godview and its model are not "other programs". Without their share, nobody is blamed.
    static bool Crowded(Request r)=>r.Pc.Processor is >=90 and double all && r.Pc.Own is double own && r.Steps.All(s=>s.ProcessorMs!=null || !s.Processor) &&
        all-own-100*r.Steps.Sum(s=>s.ProcessorMs??0)/(Math.Max(1,r.Total)*Processors)>=50;
    // Something outside the request itself. The most useful one first.
    static string? Cause(Request r){
        double load=r.Steps.Sum(s=>s.LoadMs);
        bool slowPlace=r.Steps.Any(s=>s.Processor);
        if(r.Pc.ModelResting)return "the AI model kept failing and is being restarted";
        if(r.Pc.DriverPause && (slowPlace || r.Failed))return "the graphics driver had a problem, so the AI model ran on the slower processor";
        if(r.Pc.CardTaken && (slowPlace || r.Failed))return "another program was using your graphics card, so the AI model ran on the slower processor";
        if(Crowded(r))return "other programs were keeping the processor busy";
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
    /// <summary>The last request. Failure: the person asked why it failed, not why it was slow.</summary>
    internal string Explain(bool failure=false){
        lock(gate){
            if(past.Count==0)return "I haven’t done anything yet that I could explain.";
            var r=past.Last();
            if(failure && !r.Failed)return $"As far as I can tell, that worked. It took {Seconds(r.Total)}.";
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
    static string Plain(string words)=>Regex.Replace(words.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
    internal static bool Asks(string words)=>question.IsMatch(Plain(words));
    internal static bool AsksFailure(string words)=>Asks(words) && Regex.IsMatch(Plain(words)," (?:fail|failed|work)$",RegexOptions.CultureInvariant);
}

/// <summary>How busy all programs together kept the processor between two moments.</summary>
internal sealed class ProcessorUse
{
    long idle,total,wall;
    TimeSpan own;
    internal static double? Share(long idle,long total)=>total<=0?null:Math.Clamp(100d*(total-idle)/total,0,100);
    internal void Begin(){(idle,total)=Read();wall=Environment.TickCount64;own=Mine();}
    static TimeSpan Mine(){using var me=System.Diagnostics.Process.GetCurrentProcess();return me.TotalProcessorTime;}
    /// <summary>What Godview itself used of that.</summary>
    internal double? OwnSinceBegin(){
        long ms=Environment.TickCount64-wall;
        return wall==0 || ms<=0?null:Math.Clamp(100*(Mine()-own).TotalMilliseconds/(ms*(double)Environment.ProcessorCount),0,100);
    }
    internal double? SinceBegin(){
        if(total==0)return null;
        var (i,t)=Read();
        return t==0?null:Share(i-idle,t-total);
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    // The kernel's time includes the idle time.
    static (long,long) Read()=>GetSystemTimes(out long i,out long k,out long u)?(i,k+u):(0,0);
}
