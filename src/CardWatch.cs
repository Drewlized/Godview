using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Vortice.DXGI;

namespace DrewOrbit;

// Looks at the graphics card every two seconds, but only while Godview's model is on it or
// waits to return. Windows also calls when Godview's own share shrinks, which can be sooner.
internal static class CardWatch{
    const int EveryMs=2000,FallingMs=500;
    static readonly CardRoom room=new(TimeProvider.System);
    static readonly object gate=new();
    static readonly Timer timer=new(_=>Look());
    static CardMemory? memory;
    static int looking;
    static bool watching,quick;
    // What every program had on the card when the model was in place, and the one that took most since.
    static Dictionary<int,long> had=[];
    static int taker;

    /// <summary>Another program needs the card, so no model may go there.</summary>
    internal static bool Aside=>room.Aside;
    internal const string Notice="Another program needs the graphics card, so I’m answering on the processor for now.";
    /// <summary>Raised when the model must leave, and with None when it may return.</summary>
    internal static event Action<CardNeed>? Changed;

    /// <summary>What the card has free now. Read right before the model loads.</summary>
    internal static int? Free(string card){using var now=CardMemory.Open(card,()=>{});return now.FreeMiB();}
    internal static void Placed(string card,long bytes,int? free){
        lock(gate){
            if(memory?.Card!=card){memory?.Dispose();memory=CardMemory.Open(card,Look);}
            room.Placed(bytes,free);
            watching=true;quick=false;taker=0;timer.Change(EveryMs,EveryMs);
        }
        // Counting what is on the card takes a while on a busy PC. The first answer doesn't wait for it.
        _=System.Threading.Tasks.Task.Run(()=>{var now=CardTaker.Read(Luid());lock(gate)had=now;});
    }
    // The engine closed. While it stands aside, the watching goes on, because it has to come back.
    internal static void Closed(){lock(gate)if(!room.Aside)Rest();}
    static string Luid(){lock(gate)return memory?.Luid??"";}
    static void Rest(){watching=false;taker=0;timer.Change(Timeout.Infinite,Timeout.Infinite);memory?.Dispose();memory=null;}
    internal static void Leave(){room.Leave();}
    static void Look(){
        if(Interlocked.Exchange(ref looking,1)!=0)return;
        try{
            CardNeed need;bool back;
            lock(gate){
                if(!watching)return;
                int? free=memory?.FreeMiB();
                need=room.Look(free);back=room.Return(free,taker==0?null:CardTaker.Ended(taker));
                if(back)Rest();
                else if(quick!=room.Falling){quick=!quick;int next=quick?FallingMs:EveryMs;timer.Change(next,next);}
            }
            if(need!=CardNeed.None){
                var now=CardTaker.Read(Luid());
                lock(gate)taker=CardTaker.Most(had,now,CardTaker.Own);
            }
            if(need!=CardNeed.None || back)Changed?.Invoke(need);
        }catch(Exception e)when(e is not OutOfMemoryException){System.Diagnostics.Debug.WriteLine(e);}
        finally{Volatile.Write(ref looking,0);}
    }
}

// The free memory of one whole card, from the counter that Task Manager shows. Reading it
// starts nothing on the card. Without the counter, Godview's own share has to do.
internal sealed class CardMemory:IDisposable{
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern int PdhOpenQueryW(string? source,nint user,out nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern int PdhAddEnglishCounterW(nint query,string path,nint user,out nint counter);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern int PdhGetFormattedCounterValue(nint counter,uint format,out uint type,out Value value);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(nint query);
    [StructLayout(LayoutKind.Explicit,Size=16)] struct Value{[FieldOffset(0)]public uint Status;[FieldOffset(8)]public long Large;}
    const uint AsLarge=0x400;

    internal string Card {get;}
    internal string Luid {get;private init;}="";
    readonly long total;
    readonly nint query,counter;
    readonly IDXGIAdapter3? shares;
    readonly int told;
    readonly AutoResetEvent shrank=new(false);
    readonly RegisteredWaitHandle? wait;

    CardMemory(string card,IDXGIAdapter3? adapter,long total,string? path,Action look){
        Card=card;shares=adapter;this.total=total;
        if(path!=null && total>0 && PdhOpenQueryW(null,0,out query)==0 && PdhAddEnglishCounterW(query,path,0,out counter)!=0){PdhCloseQuery(query);query=0;}
        if(adapter==null)return;
        try{
            told=adapter.RegisterVideoMemoryBudgetChangeNotificationEvent(shrank.SafeWaitHandle.DangerousGetHandle());
            wait=ThreadPool.RegisterWaitForSingleObject(shrank,(_,_)=>look(),null,Timeout.Infinite,false);
        }catch(Exception e)when(e is not OutOfMemoryException){}
    }
    internal static CardMemory Open(string card,Action look){
        try{
            using var factory=DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            for(uint i=0;factory.EnumAdapters1(i,out var found).Success;i++)using(found){
                var about=found.Description1;
                if(!string.Equals(about.Description.Trim(),card.Trim(),StringComparison.OrdinalIgnoreCase))continue;
                return new(card,found.QueryInterface<IDXGIAdapter3>(),checked((long)(ulong)about.DedicatedVideoMemory),Path(about.Luid.HighPart,about.Luid.LowPart),look){Luid=$"luid_0x{(uint)about.Luid.HighPart:X8}_0x{about.Luid.LowPart:X8}"};
            }
        }catch(Exception e)when(e is not OutOfMemoryException){System.Diagnostics.Debug.WriteLine(e);}
        return new(card,null,0,null,look);
    }
    internal static string Path(int high,uint low)=>$@"\GPU Adapter Memory(luid_0x{(uint)high:X8}_0x{low:X8}_phys_0)\Dedicated Usage";
    internal int? FreeMiB(){
        if(query!=0 && PdhCollectQueryData(query)==0 && PdhGetFormattedCounterValue(counter,AsLarge,out _,out var used)==0 && used.Status is 0 or 1)
            return (int)Math.Max(0,(total-used.Large)>>20);
        try{
            if(shares?.QueryVideoMemoryInfo(0,MemorySegmentGroup.Local) is {Budget:>0} own)
                return own.CurrentUsage>=own.Budget?0:(int)((own.Budget-own.CurrentUsage)>>20);
        }catch(SharpGen.Runtime.SharpGenException){}
        return null;
    }
    public void Dispose(){
        if(told!=0)try{shares!.UnregisterVideoMemoryBudgetChangeNotification(told);}catch(SharpGen.Runtime.SharpGenException){}
        wait?.Unregister(null);
        if(query!=0)PdhCloseQuery(query);
        shares?.Dispose();shrank.Dispose();
    }
}
