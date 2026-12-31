using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Which program took the graphics card's memory. When that one ends, nobody has to wait whether the room stays.
// Only its number is kept, in memory, and only until the model is back.
internal static class CardTaker{
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source,nint user,out nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query,string path,nint user,out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(nint counter,uint format,ref uint size,out uint count,nint items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Item{[FieldOffset(0)]public nint Name;[FieldOffset(8)]public uint Status;[FieldOffset(16)]public long Bytes;}
    const uint More=0x800007D2,AsLarge=0x400;

    /// <summary>The memory of each program on this card, by process number. Empty when Windows doesn't say.</summary>
    /// <param name="card">As luid_0x00000000_0x0000ABCD.</param>
    internal static unsafe Dictionary<int,long> Read(string card){
        nint query=0,memory=0;
        try{
            if(card=="" || PdhOpenQueryW(null,0,out query)!=0 || PdhAddEnglishCounterW(query,@"\GPU Process Memory(*)\Dedicated Usage",0,out nint counter)!=0 || PdhCollectQueryData(query)!=0)return [];
            uint size=0;if(PdhGetFormattedCounterArrayW(counter,AsLarge,ref size,out _,0)!=More || size==0)return [];
            size+=4096;memory=Marshal.AllocHGlobal((int)size);
            if(PdhGetFormattedCounterArrayW(counter,AsLarge,ref size,out uint count,memory)!=0)return [];
            var all=new List<(string,long)>();var items=(Item*)memory;
            for(uint i=0;i<count;i++)if(items[i].Status<=1 && items[i].Bytes>0)all.Add((Marshal.PtrToStringUni(items[i].Name)??"",items[i].Bytes));
            return Sum(all,card);
        }catch(Exception e)when(e is DllNotFoundException or EntryPointNotFoundException){return [];}
        finally{if(memory!=0)Marshal.FreeHGlobal(memory);if(query!=0)PdhCloseQuery(query);}
    }
    // The names look like pid_1234_luid_0x00000000_0x0000ABCD_phys_0.
    internal static Dictionary<int,long> Sum(IEnumerable<(string Name,long Bytes)> all,string card){
        var sum=new Dictionary<int,long>();
        foreach(var (name,bytes) in all)
            if(name.StartsWith("pid_",StringComparison.OrdinalIgnoreCase) && name.IndexOf('_',4) is >4 and var end && int.TryParse(name.AsSpan(4,end-4),out int id) &&
                name.AsSpan(end+1).StartsWith(card+"_",StringComparison.OrdinalIgnoreCase))sum[id]=sum.GetValueOrDefault(id)+bytes;
        return sum;
    }
    /// <summary>The program that grew most since then, when that alone explains a real part of it. 0 when none does.</summary>
    internal static int Most(Dictionary<int,long> before,Dictionary<int,long> now,Func<int,bool> own){
        var grew=now.Select(p=>(Id:p.Key,Mib:(p.Value-before.GetValueOrDefault(p.Key))>>20)).Where(p=>p.Mib>=CardRoom.GrewMiB).OrderByDescending(p=>p.Mib).ToArray();
        long all=grew.Where(p=>!own(p.Id)).Sum(p=>p.Mib);
        var first=grew.FirstOrDefault(p=>!own(p.Id));
        // Two that share it: the end of one doesn't tell that the other is done.
        return first.Id!=0 && first.Mib*4>=all*3?first.Id:0;
    }
    internal static bool Own(int id){
        if(id==Environment.ProcessId)return true;
        try{using var p=Process.GetProcessById(id);return p.ProcessName.ToLowerInvariant() is "llama-server" or "dwm";}
        catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
    }
    /// <summary>Needs no right to open the program. A number that another program has got since only means the ordinary wait.</summary>
    internal static bool Ended(int id){
        if(id==0)return false;
        try{using var p=Process.GetProcessById(id);return false;}
        catch(ArgumentException){return true;}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
    }
}
