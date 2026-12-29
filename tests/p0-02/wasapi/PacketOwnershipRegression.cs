using System;
using System.Threading;
internal static class PacketOwnershipRegression
{
    sealed class Source:IPacketSource{
        internal byte[] Data=new byte[8];
        internal int Frames=4,Released=-1,Calls;
        internal uint Flags;
        internal bool Empty,FailRelease;
        internal Action? OnRelease;
        public bool Acquire(out ReadOnlySpan<byte> data,out int frames,out uint flags){data=Data;frames=Frames;flags=Flags;return !Empty;}
        public void Release(int frames){Calls++;Released=frames;OnRelease?.Invoke();if(FailRelease)throw new InvalidOperationException("release");}
    }
    static void Check(bool ok){if(!ok)throw new Exception("Packet regression");}
    internal static void Run(){
        var s=new Source();var p=new PacketOwnership(s,2,4);var ring=new OwnedPacketRing(2,4,2,1);
        long seq=0;
        OwnedPacketRing.Stamp Meta(int f,uint flags){long n=seq++;return new(1,n,n*4,n*2500,f,flags,0);}
        s.Empty=true;Check(p.ReadOwned(ring,Meta,default)==PacketOwnership.Result.Empty);Check(s.Calls==0);s.Empty=false;
        Array.Fill(s.Data,(byte)9);
        Check(p.ReadOwned(ring,Meta,default)==PacketOwnership.Result.Consumed);Check(s.Released==4);
        s.Flags=2;Check(p.ReadOwned(ring,Meta,default)==PacketOwnership.Result.Silent);
        Check(p.ReadOwned(ring,Meta,default)==PacketOwnership.Result.Dropped);Check(s.Released==4);
        var dest=new byte[8];Check(ring.TryRead(dest,out _));Check(dest[0]==9);
        Check(ring.TryRead(dest,out _));Check(Array.TrueForAll(dest,x=>x==0));
        using var c=new CancellationTokenSource();s.OnRelease=c.Cancel;
        Check(p.ReadOwned(ring,Meta,c.Token)==PacketOwnership.Result.Cancelled);Check(!ring.TryRead(dest,out _));
        s.OnRelease=null;s.FailRelease=true;
        bool failed=false;try{p.ReadOwned(ring,Meta,default);}catch(InvalidOperationException e){failed=e.Message=="release";}
        Check(failed && p.Retired && !ring.TryRead(dest,out _));
        s=new Source{FailRelease=true};p=new PacketOwnership(s,2,4);
        failed=false;try{p.Read((d,f,z)=>throw new ArgumentException("copy"),default);}catch(AggregateException e){failed=e.InnerExceptions.Count==2 && e.InnerExceptions[0] is ArgumentException;}
        Check(failed && p.Retired && s.Calls==1);
        More();
        foreach(int seed in new[]{17,31,97,127})Concurrent(seed);
    }
    static void Concurrent(int seed){
        const int count=100000;
        var ring=new OwnedPacketRing(8,1,4,9);
        using var start=new Barrier(2);
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        Exception? error=null;
        int published=0,consumed=0,done=0;
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        var cpu=System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
        long allocated=GC.GetTotalAllocatedBytes(true);
        var reader=new Thread(()=>{
            try{
                var data=new byte[4];long previous=-1;var random=new Random(seed);
                start.SignalAndWait(stop.Token);
                while(!stop.IsCancellationRequested){
                    if(ring.TryRead(data,out var stamp)){
                        Check(stamp.Generation==9 && stamp.Sequence>previous);
                        Check(BitConverter.ToInt32(data)==stamp.Sequence);
                        previous=stamp.Sequence;consumed++;
                        if(random.Next(16)==0)Thread.Yield();
                    }else if(Volatile.Read(ref done)!=0)break;
                    else Thread.Yield();
                }
            }catch(Exception e){error=e;stop.Cancel();}
        });
        reader.IsBackground=true;reader.Start();
        try{
            start.SignalAndWait(stop.Token);
            var data=new byte[4];var random=new Random(seed+1);
            for(int i=0;i<count;i++){
                stop.Token.ThrowIfCancellationRequested();
                BitConverter.TryWriteBytes(data,i);
                if(ring.Stage(data,new(9,i,i,i*100L,1,0,0))){
                    Check(ring.Commit(default));published++;
                    if(random.Next(16)==0)Thread.Yield();
                }
            }
        }finally{Volatile.Write(ref done,1);Check(reader.Join(22000));}
        Check(error==null && !stop.IsCancellationRequested && published==consumed && published>0);
        Check(ring.LossEpoch>=count-published);
        Console.WriteLine($"SPSC seed={seed} attempts={count} published={published} consumed={consumed} dropped={count-published} loss={ring.LossEpoch} elapsedMs={elapsed.Elapsed.TotalMilliseconds:F2} processCpuMs={(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime-cpu).TotalMilliseconds:F2} processAllocatedBytes={GC.GetTotalAllocatedBytes(true)-allocated} timeout={stop.IsCancellationRequested}");
    }
    static void More(){
        var s=new Source();var p=new PacketOwnership(s,2,4);var ring=new OwnedPacketRing(2,4,2,7);
        bool failed=false;
        try{p.ReadOwned(ring,(f,g)=>new(7,0,0,0,f-1,g,0),default);}
        catch(InvalidOperationException){failed=true;}
        Check(failed && p.Retired && s.Released==0);
        var q=new OwnedPacketRing(2,4,2,7);var data=new byte[8];
        Check(!q.Stage(data,new(6,0,0,0,4,0,0)));
        Check(!q.Stage(data,new(7,long.MaxValue,0,0,4,0,0)));
        Check(!q.Stage(data,new(7,0,long.MaxValue,0,4,0,0)));
        Check(q.Stage(data,new(7,1,4,100,4,4,0)));Check(q.Commit(default));
        Check(q.TryRead(data,out var stamp));Check(!stamp.TimestampValid);
        long loss=q.LossEpoch;
        Check(!q.Stage(data,new(7,1,4,100,4,0,0)));Check(q.LossEpoch>loss);
        Exception? wrong=null;
        var thread=new Thread(()=>{try{q.Stage(data,new(7,2,8,200,4,0,0));}catch(Exception e){wrong=e;}});
        thread.Start();thread.Join();Check(wrong is InvalidOperationException);
        for(int i=2;i<1002;i++){
            data[0]=(byte)i;
            Check(q.Stage(data,new(7,i,i*4,i*100,4,0,0)));Check(q.Commit(default));
            data[0]=0;Check(q.TryRead(data,out stamp));Check(data[0]==(byte)i && stamp.Sequence==i);
        }
    }
}
