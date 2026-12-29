using System;
using System.Runtime.ExceptionServices;
using System.Threading;

// Isolated synchronous adapter contract. Native implementation must expose only
// a borrowed span valid until Release; silent packets may have no backing data.
internal interface IPacketSource
{
    bool Acquire(out ReadOnlySpan<byte> data,out int frames,out uint flags);
    void Release(int frames);
}
internal sealed class PacketOwnership
{
    internal enum Result { Empty, Consumed, Silent, Rejected, Cancelled, Dropped }
    internal delegate bool CopyPacket(ReadOnlySpan<byte> data,int frames,bool silent);
    readonly IPacketSource source;
    readonly int owner=Environment.CurrentManagedThreadId,frameBytes,maxFrames;
    bool active,retired;
    internal bool Retired=>retired;
    internal PacketOwnership(IPacketSource source,int frameBytes,int maxFrames){
        this.source=source??throw new ArgumentNullException(nameof(source));
        if(frameBytes<=0 || maxFrames<=0 || maxFrames>int.MaxValue/frameBytes)throw new ArgumentOutOfRangeException();
        this.frameBytes=frameBytes;this.maxFrames=maxFrames;
    }
    // The adapter supplies metadata for the current acquisition. No publication
    // until native release has returned successfully.
    internal Result ReadOwned(OwnedPacketRing ring,Func<int,uint,OwnedPacketRing.Stamp> metadata,CancellationToken cancellation){
        bool staged=false;
        try{
            var result=Read((data,frames,silent)=>{
                throw new InvalidOperationException("Metadata callback required");
            },cancellation,(data,frames,flags)=>{
                var stamp=metadata(frames,flags);
                if(stamp.Frames!=frames || stamp.Flags!=flags)throw new InvalidOperationException("Conflicting native metadata");
                staged=ring.Stage(data,stamp);
                return staged;
            });
            if(staged && !ring.Commit(cancellation))return Result.Cancelled;
            if(!staged && result==Result.Cancelled)ring.MarkLoss();
            return result;
        }catch(Exception primary){
            try{if(staged)ring.Abort();else ring.MarkLoss();}
            catch(Exception cleanup){throw new AggregateException(primary,cleanup);}
            throw;
        }
    }
    internal delegate bool StagePacket(ReadOnlySpan<byte> data,int frames,uint flags);
    internal Result Read(CopyPacket copy,CancellationToken cancellation,StagePacket? stage=null){
        if(Environment.CurrentManagedThreadId!=owner || active || retired)throw new InvalidOperationException("Native owner unavailable");
        if(cancellation.IsCancellationRequested)return Result.Cancelled;
        active=true;
        try{
            ReadOnlySpan<byte> data;int frames;uint flags;
            try{if(!source.Acquire(out data,out frames,out flags))return Result.Empty;}
            catch{retired=true;throw;}
            int consumed=0;
            Exception? processing=null,release=null;
            Result result=Result.Rejected;
            try{
                bool silent=(flags&2)!=0;
                if(frames<=0 || frames>maxFrames || (flags&~7u)!=0 || (!silent && data.Length!=frames*frameBytes)){
                    retired=true;throw new InvalidOperationException("Invalid packet metadata");
                }
                if(cancellation.IsCancellationRequested){consumed=frames;result=Result.Cancelled;}
                else if(stage!=null ? stage(silent?ReadOnlySpan<byte>.Empty:data,frames,flags) : (flags&1)==0 && copy(silent?ReadOnlySpan<byte>.Empty:data,frames,silent)){
                    consumed=frames;result=silent?Result.Silent:Result.Consumed;
                }else{consumed=frames;result=Result.Dropped;}
            }catch(Exception e){processing=e;retired=true;}
            finally{
                try{source.Release(consumed);}
                catch(Exception e){release=e;retired=true;}
            }
            if(processing!=null && release!=null)throw new AggregateException(processing,release);
            if(processing!=null)ExceptionDispatchInfo.Capture(processing).Throw();
            if(release!=null)ExceptionDispatchInfo.Capture(release).Throw();
            return result;
        }finally{active=false;}
    }
}
