using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AllDay;

/// <summary>What was measured after a number of rounds, once everything was settled.</summary>
internal sealed record Sample(int Round,IReadOnlyDictionary<string,double> Numbers);
/// <summary>How long one request took, in milliseconds.</summary>
internal readonly record struct Answer(int Round,string Kind,double Ms);
/// <summary>The most growth in 1,000 rounds that still counts as normal.</summary>
internal sealed record Limit(string Name,double PerThousand,string Unit="");
internal enum Outcome{Ok,Fail,TooShort}
internal sealed record Finding(string Name,Outcome Outcome,string Line);

// Judges a long run. No clock, no file and no app in here, so its rules are tested on their own.
internal static class Verdict{
    // The start of a run fills caches and loads code, so it says nothing about a leak.
    internal const double WarmUp=.2;
    internal const int FewestSamples=16,FewestAnswers=20,FewestRounds=1000,Parts=5;
    // A late answer has to be this much slower, and slower by this many milliseconds.
    internal const double Slower=1.25,SlowerMs=30,SlowerP95=1.5,SlowerP95Ms=120;
    internal const string Yardstick="yardstick";

    internal static List<Finding> Judge(IReadOnlyList<Sample> samples,IReadOnlyList<Answer> answers,IReadOnlyList<Limit> limits){
        var found=new List<Finding>();
        if(samples.Count==0)return [new("samples",Outcome.TooShort,"nothing was measured")];
        double first=samples.Min(s=>s.Round),last=samples.Max(s=>s.Round),start=first+(last-first)*WarmUp;
        var warm=samples.Where(s=>s.Round>=start).OrderBy(s=>s.Round).ToArray();
        foreach(var limit in limits)found.Add(Growth(limit,warm.Where(s=>s.Numbers.ContainsKey(limit.Name)).Select(s=>((double)s.Round,s.Numbers[limit.Name])).ToArray()));
        var late=answers.Where(a=>a.Round>=start).ToArray();
        // A shared computer can slow down by itself. The same fixed piece of work, timed all along, shows by how much.
        double machine=1;
        var fixedWork=late.Where(a=>a.Kind==Yardstick).OrderBy(a=>a.Round).Select(a=>a.Ms).ToArray();
        if(fixedWork.Length>=6)machine=Math.Max(1,Median(Late(fixedWork))/Math.Max(.001,Median(Early(fixedWork))));
        foreach(var kind in late.Where(a=>a.Kind!=Yardstick).GroupBy(a=>a.Kind).OrderBy(g=>g.Key,StringComparer.Ordinal))
            found.Add(Speed(kind.Key,kind.OrderBy(a=>a.Round).Select(a=>a.Ms).ToArray(),machine));
        return found;
    }

    /// <summary>Fails when the number grows faster than its limit and keeps growing through the whole run.</summary>
    internal static Finding Growth(Limit limit,(double Round,double Value)[] points){
        if(points.Length<FewestSamples)return new(limit.Name,Outcome.TooShort,$"{limit.Name}: {points.Length} samples after the warm-up, at least {FewestSamples} are needed");
        if(points[^1].Round-points[0].Round<FewestRounds)return new(limit.Name,Outcome.TooShort,$"{limit.Name}: {points[^1].Round-points[0].Round:0} rounds after the warm-up, at least {FewestRounds} are needed, {Text(points[0].Value)} to {Text(points[^1].Value)}{limit.Unit}");
        if(points.All(p=>p.Value==0))return new(limit.Name,Outcome.TooShort,$"{limit.Name}: 0 in every sample, so it was not really measured");
        double slope=Slope(points)*1000;
        bool steady=Steady(points.Select(p=>p.Value).ToArray());
        bool fail=slope>limit.PerThousand && steady;
        return new(limit.Name,fail?Outcome.Fail:Outcome.Ok,
            $"{limit.Name}: {Signed(slope)}{limit.Unit} per 1,000 rounds (limit {Text(limit.PerThousand)}), {(steady?"steady growth":"no steady growth")}, {Text(points[0].Value)} to {Text(points[^1].Value)}{limit.Unit}");
    }

    /// <summary>Compares the last third with the first third. Fails when most late answers are clearly slower.</summary>
    internal static Finding Speed(string kind,double[] ms,double machine=1){
        double[] early=Early(ms),late=Late(ms);
        if(early.Length<FewestAnswers)return new(kind,Outcome.TooShort,$"{kind}: {ms.Length} answers after the warm-up, at least {FewestAnswers*3} are needed");
        machine=Math.Max(1,machine);
        double a=Median(early)*machine,b=Median(late),pa=Quantile(early,.95)*machine,pb=Quantile(late,.95);
        bool middle=b>a*Slower && b>a+SlowerMs && Share(early,late,machine)>=.7;
        // One slow minute is not a slow app. Answers well beyond the early slow end must be common in most of the late part.
        double[] beyond=Enumerable.Range(0,4).Select(i=>late[(i*late.Length/4)..((i+1)*late.Length/4)]).Select(p=>p.Count(x=>x>pa*1.2)/(double)p.Length).ToArray();
        bool tail=pb>pa*SlowerP95 && pb>pa+SlowerP95Ms && beyond.Average()>=.1 && beyond.Count(x=>x>=.08)>=3;
        return new(kind,middle||tail?Outcome.Fail:Outcome.Ok,
            $"{kind}: median {Text(Median(early))} to {Text(b)} ms, 95% under {Text(Quantile(early,.95))} to {Text(pb)} ms{(machine>1.05?$", the computer itself got {Text((machine-1)*100)}% slower":"")}{(middle||tail?", clearly slower":"")}");
    }

    // Theil-Sen: the median of the slopes between all pairs of points. Single wild points don't move it.
    internal static double Slope((double X,double Y)[] points){
        var slopes=new List<double>(points.Length*(points.Length-1)/2);
        for(int i=0;i<points.Length;i++)for(int j=i+1;j<points.Length;j++)
            if(points[j].X!=points[i].X)slopes.Add((points[j].Y-points[i].Y)/(points[j].X-points[i].X));
        return slopes.Count==0?0:Median(slopes.ToArray());
    }

    // A leak adds something in every part of the run. A single step adds it once, and a sawtooth takes it back.
    internal static bool Steady(double[] values){
        var parts=Enumerable.Range(0,Parts).Select(i=>Median(values[(i*values.Length/Parts)..((i+1)*values.Length/Parts)])).ToArray();
        double mean=(parts[^1]-parts[0])/(Parts-1);
        if(mean<=0)return false;
        var gaps=Enumerable.Range(1,Parts-1).Select(i=>parts[i]-parts[i-1]).ToArray();
        return gaps.Count(g=>g>=mean*.25)>=Parts-2 && gaps.Max()<=mean*(Parts-1)*.7 && gaps.Min()>-mean;
    }

    static double[] Early(double[] v)=>v[..(v.Length/3)];
    static double[] Late(double[] v)=>v[(v.Length-v.Length/3)..];
    // How often a late answer is slower than an early one. Half is chance.
    static double Share(double[] early,double[] late,double machine){
        var sorted=early.Select(x=>x*machine).Order().ToArray();
        double above=0;
        foreach(double x in late){int i=Array.BinarySearch(sorted,x);above+=i<0?~i:i;}
        return above/((double)early.Length*late.Length);
    }
    internal static double Median(double[] v)=>Quantile(v,.5);
    internal static double Quantile(double[] v,double at){
        if(v.Length==0)return 0;
        var s=v.Order().ToArray();double p=(s.Length-1)*at;int i=(int)p;
        return i+1<s.Length?s[i]+(s[i+1]-s[i])*(p-i):s[i];
    }

    /// <summary>One line for the log: what was measured, and how long the answers since the last sample took.</summary>
    internal static string Line(Sample s,double minutes,IEnumerable<Answer> since)=>
        $"SAMPLE round {s.Round} min {minutes.ToString("0.0",CultureInfo.InvariantCulture)} | "+string.Join(" ",s.Numbers.Select(n=>n.Key+" "+Text(n.Value)))+" | "+
        string.Join(" ",since.GroupBy(a=>a.Kind).OrderBy(g=>g.Key,StringComparer.Ordinal).Select(g=>{var v=g.Select(a=>a.Ms).ToArray();return $"{g.Key.Replace(' ','-')} {Text(Median(v))}/{Text(Quantile(v,.95))}";}));
    /// <summary>The end of the log. A run that was too short is never called good.</summary>
    internal static (string[] Lines,int Code) Report(IReadOnlyList<Finding> found){
        var lines=found.OrderByDescending(f=>f.Outcome==Outcome.Fail).ThenByDescending(f=>f.Outcome==Outcome.TooShort)
            .Select(f=>(f.Outcome switch{Outcome.Fail=>"FAIL ",Outcome.TooShort=>"SHORT ",_=>"OK "})+f.Line).ToList();
        int bad=found.Count(f=>f.Outcome==Outcome.Fail),brief=found.Count(f=>f.Outcome==Outcome.TooShort);
        lines.Add(bad>0?$"VERDICT failed: {bad} of {found.Count}":brief>0?$"VERDICT not enough measured for {brief} of {found.Count}":$"VERDICT passed: {found.Count} of {found.Count}");
        return ([..lines],bad>0?1:brief>0?2:0);
    }
    static string Text(double v)=>Math.Abs(v)<100?v.ToString("0.##",CultureInfo.InvariantCulture):v.ToString("0",CultureInfo.InvariantCulture);
    static string Signed(double v)=>(v>=0?"+":"")+Text(v);
}
