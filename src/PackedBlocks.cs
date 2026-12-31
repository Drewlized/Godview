using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SharpCompress.Compressors.BZip2;

namespace DrewOrbit;

/// <summary>Unpacks a bz2 file on several processor cores. The file is a row of blocks that don't need each other. Each one gets
/// a small file of its own and goes to the usual unpacker, and the results come out in order. It may also begin in the middle:
/// then it starts with the first whole block.</summary>
internal sealed class PackedBlocks : Stream
{
    const ulong Block=0x314159265359,End=0x177245385090,Mask=0xFFFFFFFFFFFF;
    // For each value of one byte: at which of the eight bit positions a mark could be. Everything else is skipped at once.
    static readonly byte[] maybe=Table();
    static byte[] Table(){
        var t=new byte[256];
        foreach(ulong mark in new[]{Block,End})for(int s=0;s<8;s++)t[(int)(mark>>(8-s)&255)]|=(byte)(1<<s);
        return t;
    }
    readonly BlockingCollection<(Task<byte[]> Plain,long Upto)> row;
    readonly CancellationTokenSource stop;
    readonly Task reader;
    byte[] now=[];int at;long consumed;bool closed;
    internal static int Workers=>Math.Clamp(Environment.ProcessorCount-1,1,12); // One stays free for the person.
    /// <summary>How much of the packed file has come out so far.</summary>
    internal long Consumed=>consumed;

    internal PackedBlocks(Stream source,CancellationToken ct,int workers=0){
        row=new(workers>0?workers:Workers);
        stop=CancellationTokenSource.CreateLinkedTokenSource(ct);
        reader=Task.Factory.StartNew(()=>Split(source,stop.Token),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    }

    void Split(Stream source,CancellationToken ct){
        long before=0;
        try{
            // kept: the bytes from the start of the open block. begin: its first bit in there, or -1.
            byte[] kept=new byte[4<<20];int filled=0;long begin=-1;ulong window=0;bool ended=false;
            for(;;){
                ct.ThrowIfCancellationRequested();
                if(filled>32<<20)throw new InvalidDataException("A packed block is too long.");
                if(filled==kept.Length)Array.Resize(ref kept,kept.Length*2);
                int n=source.Read(kept,filled,kept.Length-filled);
                if(n==0)break;
                int from=filled;filled+=n;
                for(int i=from;i<filled;i++){
                    window=window<<8|kept[i];
                    int s=maybe[(byte)(window>>8)];
                    if(s==0)continue;
                    for(int k=0;k<8;k++){
                        if((s>>k&1)==0)continue;
                        ulong mark=window>>k&Mask;
                        if(mark!=Block && mark!=End)continue;
                        long start=(i+1)*8L-k-48;
                        if(begin>=0){
                            byte[] one=Alone(kept,begin,start);
                            row.Add((Task.Run(()=>Unpack(one),ct),before+i),ct);
                        }
                        begin=mark==Block?start:-1;ended=mark==End;
                    }
                }
                // Only the open block is still needed, and the last bytes, where a mark may have begun.
                int drop=(int)Math.Max(0,Math.Min(begin>=0?begin/8:filled,filled-8));
                if(drop>0){Buffer.BlockCopy(kept,drop,kept,0,filled-drop);filled-=drop;before+=drop;if(begin>=0)begin-=drop*8L;}
            }
            if(!ended)throw new EndOfStreamException("The packed file ends too early.");
            row.CompleteAdding();
        }catch(Exception e){
            // It comes out after the blocks that were still good.
            // Stopped or closed: nobody takes anything from the row anymore.
            try{row.Add((Task.FromException<byte[]>(e),before),ct);row.CompleteAdding();}catch(OperationCanceledException){}
        }
    }
    // One block as a whole file: head, the block moved to a full byte, end mark, and the block's own check number.
    static byte[] Alone(byte[] from,long begin,long end){
        int bits=(int)(end-begin),whole=bits/8,rest=bits%8,shift=(int)(begin&7),first=(int)(begin>>3);
        var made=new byte[4+whole+(rest+80+7)/8];
        made[0]=(byte)'B';made[1]=(byte)'Z';made[2]=(byte)'h';made[3]=(byte)'9';
        int At(int i)=>shift==0?from[first+i]:(from[first+i]<<shift|from[first+i+1]>>(8-shift))&255;
        for(int i=0;i<whole;i++)made[4+i]=(byte)At(i);
        long place=(4L+whole)*8;
        void Put(ulong value,int count){for(int b=count-1;b>=0;b--,place++)if((value>>b&1)!=0)made[place>>3]|=(byte)(128>>(int)(place&7));}
        for(int b=0;b<rest;b++){long p=begin+whole*8L+b;Put((ulong)(from[p>>3]>>(7-(int)(p&7))&1),1);}
        Put(End,48);
        for(int i=6;i<10;i++)Put(made[4+i],8);
        return made;
    }
    static byte[] Unpack(byte[] one){
        using var packed=new MemoryStream(one,false);
        using var plain=BZip2Stream.Create(packed,SharpCompress.Compressors.CompressionMode.Decompress,false,true);
        var all=new MemoryStream(1<<20);plain.CopyTo(all,1<<17);
        return all.ToArray();
    }

    public override int Read(byte[] buffer,int offset,int count)=>Read(buffer.AsSpan(offset,count));
    public override int Read(Span<byte> buffer){
        while(at==now.Length){
            if(!row.TryTake(out var next,Timeout.Infinite,stop.Token))return 0;
            now=next.Plain.GetAwaiter().GetResult();at=0;consumed=next.Upto;
        }
        int n=Math.Min(buffer.Length,now.Length-at);
        now.AsSpan(at,n).CopyTo(buffer);at+=n;return n;
    }
    /// <summary>Passes over plain bytes, to the first whole file when it began in the middle.</summary>
    internal void Skip(long bytes){
        Span<byte> one=stackalloc byte[1];
        while(bytes>0){
            if(at==now.Length){if(Read(one)==0)throw new EndOfStreamException("The packed file ends too early.");at--;}
            int n=(int)Math.Min(bytes,now.Length-at);at+=n;bytes-=n;
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing && !closed){closed=true;stop.Cancel();try{reader.Wait();}catch(AggregateException){}while(row.TryTake(out var left))_=left.Plain.ContinueWith(t=>_=t.Exception,TaskScheduler.Default);row.Dispose();stop.Dispose();}
        base.Dispose(disposing);
    }
    public override bool CanRead=>true;
    public override bool CanSeek=>false;
    public override bool CanWrite=>false;
    public override long Length=>throw new NotSupportedException();
    public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
    public override void Flush(){}
    public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
    public override void SetLength(long value)=>throw new NotSupportedException();
    public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
}
