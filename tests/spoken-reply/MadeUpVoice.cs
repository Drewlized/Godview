using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

// What SpeakAsync needs around it. Every letter takes a little longer or shorter, like a real voice.
partial class Voice{
    internal int Choice,Seed;internal bool Slow;
    readonly object selectionLock=new();
    readonly SemaphoreSlim audio=new(1,1);
    readonly CancellationTokenSource shutdown=new(),selection=new(),route=new();
    readonly double Speed=1;
    readonly int OutputDevice=-1;
    readonly Func<bool,int,int>? ResolveDevice=null;
    readonly PlaybackReference OutputReference=new();
    static readonly string[] Voices=["Kokoro","Piper","Windows"];
    static readonly Dictionary<string,int> PiperChoices=new(){["Piper"]=1};
    string selectedVoice=>Voices[Choice];
    static float Meter(ReadOnlySpan<short> pcm)=>0;
    internal sealed class PlaybackReference{internal sealed class Writer{internal Writer(PlaybackReference sink,int rate){}internal void Add(ReadOnlySpan<short> pcm){}}}

    // Bytes after each letter, in the order they were made.
    readonly List<long> made=new();
    internal int Letters(long bytes){lock(made)return made.Count(end=>end<=bytes);}
    byte[] Say(string text,int rate){
        var random=new Random(Seed+text.Length);
        double pace=11+random.NextDouble()*5;
        lock(made){
            long begin=made.Count==0?0:made[^1],end=begin;
            foreach(char c in text)if(!char.IsWhiteSpace(c)){end+=(long)(rate/pace*(.6+random.NextDouble()*.8))*2;made.Add(end);}
            var pcm=new byte[end-begin];
            for(int i=0;i<pcm.Length;i+=2)pcm[i]=1;
            return pcm;
        }
    }
    // The same order of calls as the real one.
    void GenerateKokoro(string text,int index,double speed,Action<byte[],int> append,CancellationToken ct){
        foreach(string part in SpeechParts(text)){
            ct.ThrowIfCancellationRequested();
            reading?.Part(part);
            if(Slow)Thread.Sleep(20);
            var pcm=Say(part,24000);append(pcm,pcm.Length);
            reading?.PartDone();
        }
    }
    async Task Piper(string text,Action<byte[],int> append,CancellationToken ct,double speed,string selected){
        var pcm=Say(text,22050);
        for(int i=0;i<pcm.Length;i+=4096){
            if(Slow && i%40960==0)await Task.Delay(2,ct);
            var piece=pcm[i..Math.Min(pcm.Length,i+4096)];append(piece,piece.Length);
        }
    }
    byte[] WindowsVoice(string text,double speed,int rate)=>Say(text,rate);
}
