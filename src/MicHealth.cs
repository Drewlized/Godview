using System;
using System.Threading;
namespace DrewOrbit;

// Keep only timing and level data. A signal does not prove anyone spoke.
internal sealed class MicHealth(string name,int rate,int initialDrops){
    internal const long DiscontinuityMs=500;
    long started=-1,packet=-1,first=-1,signal=-1,maxGap,gaps;
    int clips,cut;long cutFrom=-1,told=long.MinValue/2;
    // A microphone that is set too high cuts the tops off the sound. Turning the level down later
    // can't bring them back, so the person has to know. Look at the packet as Windows gave it:
    // the change to 16 kHz rounds the flat tops and hides them.
    internal bool TooLoud(ReadOnlySpan<byte> packet,long now){
        var pcm=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,short>(packet);
        int flat=0;
        foreach(short v in pcm)if(v>=32700 || v<=-32700)flat++;
        if(flat<8)return false;
        // One slam on the desk isn't it. Three separate moments within ten seconds are.
        if(cutFrom<0 || now-cutFrom>10000){cutFrom=now;cut=0;}
        if(++cut<6 || now-cutFrom<600 || now-told<600000)return false;
        told=now;cutFrom=-1;return true;
    }
    // Windows gives whole steps of 1/32768. A voice that moves only a handful of them has lost its words, and no
    // lifting brings those back. Measured: at 0.5% of a usual level half of the words are right, at 0.3% hardly any.
    const float Heard=.0006f;
    readonly System.Collections.Generic.Queue<float> soft=new();
    volatile bool enough;long softAt=long.MinValue/2;
    /// <summary>Something like speech comes in, but too softly for any words. Never true once this microphone was loud
    /// enough, or in a silent room. The caller says it once; until then it comes back every ten seconds.</summary>
    /// <param name="gain">GODVIEW's own gain, which is already in the block and adds no words.</param>
    internal bool TooSoft(float[] block,float gain,long now){
        if(enough || block.Length==0)return false;
        double sum=0;foreach(float v in block)sum+=v*v;
        float rms=(float)Math.Sqrt(sum/block.Length)/Math.Max(gain,.01f);
        if(rms>=Heard){enough=true;soft.Clear();return false;}
        soft.Enqueue(rms);if(soft.Count>625)soft.Dequeue(); // Twenty seconds.
        if(soft.Count<150 || now-softAt<10000)return false;
        var order=new System.Collections.Generic.List<float>(soft);order.Sort();
        // More than a second of sound clearly above the rest. A steady hiss or an empty room has none.
        float room=Math.Max(order[order.Count/5],.00001f);int over=0;
        for(int i=order.Count-1;i>=0 && order[i]>room*2.5f;i--)over++;
        if(over<40)return false;
        softAt=now;return true;
    }
    // After a long gap: when it began, how much sound came since, and by when the rest must be here.
    long gapFrom=-1,gapSound,gapUntil;
    internal const long CatchUpMs=250;
    internal void Start(long now)=>Interlocked.Exchange(ref started,now);
    // A long callback gap may indicate missing audio. Never splice across it. But on a busy PC only the
    // callback is late: Windows kept the sound and hands it over at once. Then nothing is missing.
    internal bool Observe(float[] block,long now){
        if(block.Length==0)return true;
        double energy=0;
        int clipped=0;
        foreach(float x in block){energy+=x*x;if(Math.Abs(x)>=.999f)clipped++;}
        if(clipped!=0)Interlocked.Add(ref clips,clipped);
        // A microphone that was loud enough before is only out of order when it gives next to nothing.
        if(energy>block.Length*(enough?2.5e-11:.000001))Interlocked.Exchange(ref signal,now);
        Interlocked.CompareExchange(ref first,now,-1);
        long previous=Interlocked.Exchange(ref packet,now);
        if(previous<0)return true;
        long gap=Math.Max(0,now-previous);
        if(gap>Interlocked.Read(ref maxGap))Interlocked.Exchange(ref maxGap,gap);
        if(gap>=100)Interlocked.Increment(ref gaps);
        if(gapFrom<0){
            if(gap<DiscontinuityMs)return true;
            gapFrom=previous;gapSound=0;gapUntil=now+CatchUpMs;
        }
        gapSound+=block.Length/16; // Always 16 kHz here.
        if(now-gapFrom-gapSound<DiscontinuityMs/2){gapFrom=-1;return true;}
        if(now<gapUntil)return true;
        gapFrom=-1;return false;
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
