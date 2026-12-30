using System;
using System.Threading;
namespace DrewOrbit;

// Keep only timing and level data. A signal does not prove anyone spoke.
internal sealed class MicHealth(string name,int rate,int initialDrops){
    internal const long DiscontinuityMs=500;
    long started=-1,packet=-1,first=-1,signal=-1,maxGap,gaps;
    int clips;
    internal void Start(long now)=>Interlocked.Exchange(ref started,now);
    // A long callback gap may indicate missing audio. Never splice across it.
    internal bool Observe(float[] block,long now){
        if(block.Length==0)return true;
        double energy=0;
        int clipped=0;
        foreach(float x in block){energy+=x*x;if(Math.Abs(x)>=.999f)clipped++;}
        if(clipped!=0)Interlocked.Add(ref clips,clipped);
        if(energy>block.Length*.000001)Interlocked.Exchange(ref signal,now);
        Interlocked.CompareExchange(ref first,now,-1);
        long previous=Interlocked.Exchange(ref packet,now);
        if(previous<0)return true;
        long gap=Math.Max(0,now-previous);
        if(gap>Interlocked.Read(ref maxGap))Interlocked.Exchange(ref maxGap,gap);
        if(gap>=100)Interlocked.Increment(ref gaps);
        return gap<DiscontinuityMs;
    }
    internal string State(long now){
        long last=Interlocked.Read(ref packet);
        if(last<0)return "Starting mic";
        if(now-last>1300)return "Mic stalled";
        if(now-Math.Max(Interlocked.Read(ref first),Interlocked.Read(ref signal))>=5000)return "Low input";
        return "Listening";
    }
    internal string Details(int drops){
        long begin=Interlocked.Read(ref started),arrival=Interlocked.Read(ref first);
        string startup=begin<0 || arrival<0?"waiting for packet":$"first packet {Math.Max(0,arrival-begin)} ms";
        return $"{name} · {rate/1000} kHz · {Math.Max(0,drops-initialDrops)} dropped blocks · {Volatile.Read(ref clips)} clipped samples · {startup} · max gap {Interlocked.Read(ref maxGap)} ms · {Interlocked.Read(ref gaps)} gaps ≥100 ms";
    }
}
