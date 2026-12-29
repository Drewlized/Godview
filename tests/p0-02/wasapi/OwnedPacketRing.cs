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
    readonly long generation;
    long nextSequence, nextPosition;
    bool seen;
    int producer,consumer;
    static void Own(ref int owner){int id=Environment.CurrentManagedThreadId;int prior=Interlocked.CompareExchange(ref owner,id,0);if(prior!=0 && prior!=id)throw new InvalidOperationException("Wrong ring owner");}
    internal long LossEpoch=>Volatile.Read(ref loss);
    internal OwnedPacketRing(int capacity,int maxFrames,int blockAlign,long generation=0){
        if(capacity<2 || maxFrames<=0 || blockAlign<=0)throw new ArgumentOutOfRangeException();
        if(generation<0 || (long)capacity*maxFrames> (64L*1024*1024)/blockAlign)throw new ArgumentOutOfRangeException("Allocation budget");
        this.generation=generation;
        this.blockAlign=blockAlign;this.maxFrames=maxFrames;
        slots=new byte[capacity][];stamps=new Stamp[capacity];
        for(int i=0;i<capacity;i++)slots[i]=new byte[checked(maxFrames*blockAlign)];
    }
    internal void MarkLoss()=>Interlocked.Increment(ref loss);
    // Stage before native release; commit only after successful release.
    internal bool Stage(ReadOnlySpan<byte> data,Stamp stamp){
        Own(ref producer);
        if(staged)throw new InvalidOperationException("Pending packet");
        if(stamp.Frames<=0 || stamp.Frames>maxFrames || (stamp.Flags&~7u)!=0)throw new ArgumentException("Packet metadata");
        if(stamp.Generation!=generation || stamp.Sequence<0 || stamp.Sequence==long.MaxValue || stamp.Position<0 || stamp.Position>long.MaxValue-stamp.Frames){MarkLoss();return false;}
        if(seen && (stamp.Sequence!=nextSequence || stamp.Position!=nextPosition))MarkLoss();
        if(seen && stamp.Sequence<nextSequence)return false;
        seen=true;nextSequence=stamp.Sequence+1;nextPosition=stamp.Position+stamp.Frames;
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
        Own(ref producer);
        if(!staged)throw new InvalidOperationException("No staged packet");
        staged=false;
        if(cancellation.IsCancellationRequested){MarkLoss();return false;}
        Volatile.Write(ref write,checked(write+1));return true;
    }
    internal void Abort(){Own(ref producer);if(staged){staged=false;MarkLoss();}}
    internal bool TryRead(Span<byte> destination,out Stamp stamp){
        Own(ref consumer);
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
