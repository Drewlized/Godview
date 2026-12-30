using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// Microphone sound that still has to be read. When the PC is busy, reading falls behind. The sound waits
/// here in order and reading catches up, so no sentence is lost.
/// </summary>
internal sealed class SpeechBacklog
{
    internal const int PacketMs=32;
    /// <summary>40 seconds, about 3 MB. The speech model can still be loading.</summary>
    internal const int Most=40000/PacketMs;
    // Plain locking. A channel wakes its reader through the shared threads, and those may all be taken.
    readonly Queue<(float[] Pcm,long At,long Time)> queue=new();
    bool ended;
    Exception? failure;
    internal int Waiting{get{lock(queue)return queue.Count;}}
    /// <summary>Extra work has to wait until reading has caught up.</summary>
    internal bool Behind=>Waiting>12;
    /// <summary>When the packet that is being read arrived. Only the reading thread asks.</summary>
    internal long Time{get;private set;}
    internal bool Add(float[] pcm,long at,long time=0)
    {
        lock(queue){
            if(ended || queue.Count>=Most)return false;
            queue.Enqueue((pcm,at,time));
            Monitor.Pulse(queue);
            return true;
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
    (float[],long,long)? Next(CancellationToken token)
    {
        lock(queue)
            while(true){
                token.ThrowIfCancellationRequested();
                if(queue.Count>0)return queue.Dequeue();
                if(failure!=null)throw failure;
                if(ended)return null;
                Monitor.Wait(queue,250);
            }
    }
}
