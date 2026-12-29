using System;
using System.Threading;
namespace DrewOrbit;

// Keep only timing and level data. A signal does not prove anyone spoke.
internal sealed class MicHealth(string name,int rate,int initialDrops){
    long packet=-1,first=-1,signal=-1;
    int clips;
    internal void Observe(float[] block,long now){
        if(block.Length==0)return;
        double energy=0;
        int clipped=0;
        foreach(float x in block){energy+=x*x;if(Math.Abs(x)>=.999f)clipped++;}
        if(clipped!=0)Interlocked.Add(ref clips,clipped);
        if(energy>block.Length*.000001)Interlocked.Exchange(ref signal,now);
        Interlocked.CompareExchange(ref first,now,-1);
        Interlocked.Exchange(ref packet,now);
    }
    internal string State(long now){
        long last=Interlocked.Read(ref packet);
        if(last<0)return "Starting mic";
        if(now-last>1300)return "Mic stalled";
        if(now-Math.Max(Interlocked.Read(ref first),Interlocked.Read(ref signal))>=5000)return "Low input";
        return "Listening";
    }
    internal string Details(int drops)=>$"{name} · {rate/1000} kHz · {Math.Max(0,drops-initialDrops)} dropped blocks · {Volatile.Read(ref clips)} clipped samples";
}
