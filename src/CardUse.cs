using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DrewOrbit;

/// <summary>How busy the graphics card is with other programs, from the counters that the Task Manager shows. It costs the
/// card nothing. Used by one thread at a time.</summary>
internal sealed class CardUse:IDisposable
{
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source,nint user,out nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query,string path,nint user,out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(nint counter,uint format,ref uint size,out uint count,nint items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
    [StructLayout(LayoutKind.Sequential)] struct Item{public nint Name;public uint Status;public double Value;}
    const uint More=0x800007D2;

    nint query,counter;
    readonly string card;
    readonly Dictionary<int,bool> engines=new();
    /// <param name="card">As luid_0x00000000_0x0000ABCD. Empty: every card.</param>
    internal CardUse(string card=""){
        this.card=card;
        try{
            if(PdhOpenQueryW(null,0,out query)!=0){query=0;return;}
            if(PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",0,out counter)!=0 || PdhCollectQueryData(query)!=0)Dispose();
        }catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException){query=0;}
    }
    internal static string Name(uint high,uint low)=>$"luid_0x{high:X8}_0x{low:X8}";
    /// <summary>A film, a call or a recording was with the video part of the card at the last look. Watching costs the card little, but it is noticed when it stutters.</summary>
    internal bool Video{get;private set;}
    /// <summary>Since the last call or the start. Null when Windows doesn't say.</summary>
    internal unsafe (double Others,double Engine)? Look(){
        if(query==0 || PdhCollectQueryData(query)!=0)return null;
        uint size=0;if(PdhGetFormattedCounterArrayW(counter,0x200|0x8000,ref size,out _,0)!=More || size==0)return null;
        size+=4096;nint memory=Marshal.AllocHGlobal((int)size);
        try{
            if(PdhGetFormattedCounterArrayW(counter,0x200|0x8000,ref size,out uint count,memory)!=0)return null;
            var all=new List<(string,double)>();var items=(Item*)memory;
            for(uint i=0;i<count;i++)if(items[i].Status<=1 && items[i].Value>0)all.Add((Marshal.PtrToStringUni(items[i].Name)??"",items[i].Value));
            Video=OpeningPace.Video(all,Environment.ProcessId);
            return OpeningPace.Read(all,card,Environment.ProcessId,Engine);
        }finally{Marshal.FreeHGlobal(memory);}
    }
    // Godview's own local AI runs in a program of its own.
    bool Engine(int id){
        if(engines.TryGetValue(id,out bool known))return known;
        try{using var p=Process.GetProcessById(id);known=p.ProcessName.Equals("llama-server",StringComparison.OrdinalIgnoreCase);}
        catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        return engines[id]=known;
    }
    public void Dispose(){if(query!=0)PdhCloseQuery(query);query=0;}
}
