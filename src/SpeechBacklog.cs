using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// Microphone sound that still has to be read. When the PC is busy, reading falls behind. The sound waits
/// here in order and reading catches up, so no sentence is lost. After a start on a busy PC reading may not
/// catch up at all. Then the oldest sound goes, because what is said now matters more than what is long past.
/// </summary>
internal sealed class SpeechBacklog
{
    internal const int PacketMs=32;
    /// <summary>40 seconds, about 3 MB. The speech model can still be loading.</summary>
    internal const int Most=40000/PacketMs;
    // Plain locking. A channel wakes its reader through the shared threads, and those may all be taken.
    readonly Queue<(float[] Pcm,long At,long Time,long Came)> queue=new();
    /// <summary>When the sound that is being read now came from the microphone.</summary>
    internal long Came{get;private set;}
    bool ended;
    Exception? failure;
    internal int Waiting{get{lock(queue)return queue.Count;}}
    /// <summary>Extra work has to wait until reading has caught up.</summary>
    internal bool Behind=>Waiting>12;
    /// <summary>When the packet that is being read arrived. Only the reading thread asks.</summary>
    internal long Time{get;private set;}
    /// <summary>False only when it has ended. A full queue makes room by dropping its oldest sound.</summary>
    internal bool Add(float[] pcm,long at,long time=0)
    {
        lock(queue){
            if(ended)return false;
            if(queue.Count>=Most)Keep(Recent);
            queue.Enqueue((pcm,at,time,Environment.TickCount64));
            Monitor.Pulse(queue);
            return true;
        }
    }
    const int Recent=5000/PacketMs,Fresh=2500/PacketMs,CaughtUp=1000/PacketMs;
    int dropped;
    /// <summary>Packets that were dropped since the last call. The sentence before that gap can't be finished.</summary>
    internal int TakeDropped(){lock(queue){int n=dropped;dropped=0;return n;}}
    void Keep(int packets)
    {
        int most=queue.Count-packets;if(most<=0)return;
        // Begin in the quietest place of that second, so the first sentence isn't cut in the middle.
        int from=Math.Max(0,most-1000/PacketMs),best=most,i=0;double least=double.MaxValue;
        foreach(var (pcm,_,_,_) in queue){
            if(i>most)break;
            if(i>=from){double e=0;foreach(float v in pcm)e+=v*v;if(e<=least){least=e;best=i;}}
            i++;
        }
        for(i=0;i<best;i++)queue.Dequeue();
        dropped+=best;
    }
    const int StartMs=60000;
    bool started;long first,since,last;int read,stalls;
    /// <summary>
    /// Call before each packet is read. In the first minute, and after that until reading has caught up once, it
    /// measures its own speed. When it would need more than three seconds to catch up, only the last seconds stay.
    /// </summary>
    internal void Pace(long now)
    {
        lock(queue){
            if(started)return;
            if(first==0)first=since=last=now;
            // One long hold-up says nothing about how fast it goes on after that. Several in a row do.
            if(now-last>500 && ++stalls<4){since=now;read=0;}
            else if(now-last<=500)stalls=0;
            last=now;read++;
            if(queue.Count<=CaughtUp){since=now;read=0;started=now-first>=StartMs;return;}
            long took=now-since;if(took<700)return;
            double speed=read*(double)PacketMs/took;
            // Reading at the pace of the sound never catches up. That is fine for the few seconds that stay.
            if((speed<=1.02 || queue.Count*PacketMs/(speed-1)>3000) && queue.Count>Fresh+1000/PacketMs)Keep(Fresh);
            if(took>1500){since=now;read=0;}
        }
    }
    internal void End(Exception? error)
    {
        lock(queue){if(ended)return;ended=true;failure=error;Monitor.PulseAll(queue);}
    }
    /// <summary>
    /// Reads every packet in order on a thread of its own. A shared thread can be kept waiting for seconds
    /// while screen reading and models use all of them.
    /// </summary>
    internal Task Read(Action<float[],long> each,CancellationToken token)
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{
            try{
                using var stop=token.UnsafeRegister(static q=>{lock(q!)Monitor.PulseAll(q);},queue);
                while(Next(token) is var (pcm,at,time)){Time=time;each(pcm,at);}
                done.SetResult();
            }catch(Exception error){done.SetException(error);}
        }){IsBackground=true,Name="Live speech",Priority=ThreadPriority.AboveNormal};
        thread.Start();
        return done.Task;
    }
    internal (float[],long,long)? Next(CancellationToken token)
    {
        lock(queue)
            while(true){
                token.ThrowIfCancellationRequested();
                if(queue.Count>0){var (pcm,at,time,came)=queue.Dequeue();Came=came;return (pcm,at,time);}
                if(failure!=null)throw failure;
                if(ended)return null;
                Monitor.Wait(queue,250);
            }
    }
}
