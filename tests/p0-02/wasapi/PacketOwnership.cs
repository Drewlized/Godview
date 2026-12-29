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
    internal enum Result { Empty, Consumed, Silent, Rejected, Cancelled }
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
    internal Result Read(CopyPacket copy,CancellationToken cancellation){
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
                if(cancellation.IsCancellationRequested)result=Result.Cancelled;
                else if((flags&1)!=0){retired=true;result=Result.Rejected;}
                else if(copy(silent?ReadOnlySpan<byte>.Empty:data,frames,silent)){
                    consumed=frames;result=silent?Result.Silent:Result.Consumed;
                }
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
