using System;
using System.Collections.Generic;
using System.Globalization;

namespace DrewOrbit;

// Speed over the last ten seconds, so the number and the time left stay readable.
internal sealed class TransferMeter
{
    const int WindowMs=10_000;
    readonly Queue<(long At,long Done)> samples=new();
    long last;
    internal double Speed {get;private set;} // Bytes per second. 0 until it is known.
    internal void Add(long done,long at){
        if(done<last || samples.Count==0)samples.Clear();
        last=done;samples.Enqueue((at,done));
        while(samples.Count>2 && at-samples.Peek().At>WindowMs)samples.Dequeue();
        var first=samples.Peek();
        Speed=at-first.At<1000?0:(done-first.Done)*1000d/(at-first.At);
    }
    internal void Clear(){samples.Clear();Speed=0;}
    internal string Describe(long done,long total)=>Amount(done,total)+Rate(total-done);
    internal string Rate(long left)=>Speed<1?"":$" · {(Speed/1e6).ToString(Speed<1e7?"0.0":"0",CultureInfo.InvariantCulture)} MB/s · {Left(left/Speed)}";
    internal static string Amount(long done,long total){
        bool large=total>=1_000_000_000;
        string Show(long n)=>large?(n/1e9).ToString("0.00",CultureInfo.InvariantCulture):(n/1e6).ToString("0",CultureInfo.InvariantCulture);
        return $"{Show(done)} of {Show(total)} {(large?"GB":"MB")}";
    }
    internal static string Left(double seconds){
        if(seconds<60)return "less than a minute left";
        long minutes=(long)Math.Min(Math.Ceiling(seconds/60),100*60);
        return "about "+(minutes<60?minutes+" min":minutes/60+" h"+(minutes%60==0?"":" "+minutes%60+" min"))+" left";
    }
}
