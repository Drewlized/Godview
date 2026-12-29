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
    }
}
