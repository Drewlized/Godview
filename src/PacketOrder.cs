using System;
using System.Collections.Generic;

namespace DrewOrbit;

/// <summary>
/// Puts microphone packets back in the order they were recorded. NAudio looks through its buffers from the
/// first to the last. When a busy PC delays it, several are full at once, and the oldest may be in the middle
/// of the list. The words then arrived with their parts swapped.
/// </summary>
internal sealed class PacketOrder(int buffers)
{
    internal const long PatienceMs=100;
    sealed class Turn(byte[] buffer){internal readonly byte[] Buffer=buffer;internal byte[]? Data;}
    // Windows fills the buffers in the order they were handed back, which is the order of the callbacks.
    readonly LinkedList<Turn> turns=new();
    readonly HashSet<byte[]> seen=new(ReferenceEqualityComparer.Instance);
    long heldAt=-1;
    internal List<(byte[] Bytes,int Count)> Take(byte[] buffer,int count,long now)
    {
        var ready=new List<(byte[],int)>(1);
        // The first round goes from the first buffer to the last.
        if(seen.Add(buffer))ready.Add((buffer,count));
        else if(seen.Count==buffers && heldAt<0 && turns.First is {} next && ReferenceEquals(next.Value.Buffer,buffer)){
            turns.RemoveFirst();ready.Add((buffer,count));
        }
        else foreach(var turn in turns)if(turn.Data==null && ReferenceEquals(turn.Buffer,buffer)){
            // Copied, because the buffer goes back to Windows right after this.
            turn.Data=buffer.AsSpan(0,count).ToArray();
            if(heldAt<0)heldAt=now;
            break;
        }
        turns.AddLast(new Turn(buffer));
        if(heldAt<0 || seen.Count<buffers)return ready;
        Flush();
        // The missing one was empty. The others can't wait for it.
        while(heldAt>=0 && now-heldAt>=PatienceMs && turns.First?.Value.Data==null){turns.RemoveFirst();Flush();}
        return ready;

        void Flush()
        {
            while(turns.First?.Value.Data is {} data){turns.RemoveFirst();ready.Add((data,data.Length));}
            foreach(var turn in turns)if(turn.Data!=null)return;
            heldAt=-1;
        }
    }
}
