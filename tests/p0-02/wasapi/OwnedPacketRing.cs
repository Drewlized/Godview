using System;
using System.Threading;

// Single producer and single consumer. Owned slots; no native pointer escapes.
// Overflow drops newest and advances loss epoch. Consumer must invalidate any
// utterance spanning a loss epoch, including already queued packets.
internal sealed class OwnedPacketRing
{
    internal readonly record struct Stamp(long Generation,long Sequence,long Position,long Qpc100ns,int Frames,uint Flags,long LossEpoch)
    {
        internal bool TimestampValid => (Flags&4)==0 && Qpc100ns>=0;
    }
    readonly byte[][] slots;
    readonly Stamp[] stamps;
    readonly int blockAlign,maxFrames;
    long write,read,loss;
    bool staged;
    internal long LossEpoch=>Volatile.Read(ref loss);
    internal OwnedPacketRing(int capacity,int maxFrames,int blockAlign){
        if(capacity<2 || maxFrames<=0 || blockAlign<=0)throw new ArgumentOutOfRangeException();
        this.blockAlign=blockAlign;this.maxFrames=maxFrames;
        slots=new byte[capacity][];stamps=new Stamp[capacity];
        for(int i=0;i<capacity;i++)slots[i]=new byte[checked(maxFrames*blockAlign)];
    }
    internal void MarkLoss()=>Interlocked.Increment(ref loss);
    // Stage before native release; commit only after successful release.
    internal bool Stage(ReadOnlySpan<byte> data,Stamp stamp){
        if(staged)throw new InvalidOperationException("Pending packet");
        if(stamp.Frames<=0 || stamp.Frames>maxFrames || (stamp.Flags&~7u)!=0)throw new ArgumentException("Packet metadata");
        int bytes=stamp.Frames*blockAlign;
        bool silent=(stamp.Flags&2)!=0;
        if(!silent && data.Length!=bytes)throw new ArgumentException("Packet size");
        if(write-Volatile.Read(ref read)>=slots.Length){MarkLoss();return false;}
        if((stamp.Flags&1)!=0)MarkLoss();
        int index=(int)(write%slots.Length);
        var dest=slots[index].AsSpan(0,bytes);
        if(silent)dest.Clear();else data.CopyTo(dest);
        stamps[index]=stamp with {LossEpoch=LossEpoch};
        staged=true;return true;
    }
    internal bool Commit(CancellationToken cancellation){
        if(!staged)throw new InvalidOperationException("No staged packet");
        staged=false;
        if(cancellation.IsCancellationRequested){MarkLoss();return false;}
        Volatile.Write(ref write,checked(write+1));return true;
    }
    internal void Abort(){if(staged){staged=false;MarkLoss();}}
    internal bool TryRead(Span<byte> destination,out Stamp stamp){
        stamp=default;
        if(read==Volatile.Read(ref write))return false;
        int index=(int)(read%slots.Length);
        var current=stamps[index];
        int bytes=current.Frames*blockAlign;
        if(destination.Length<bytes)throw new ArgumentException("Destination too short");
        slots[index].AsSpan(0,bytes).CopyTo(destination);
        stamp=current;
        Volatile.Write(ref read,checked(read+1));return true;
    }
}
