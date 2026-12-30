using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Windows ends every process in this job when Godview's last handle to it closes,
// including after a crash or End task. Without it the engine keeps the GPU memory.
internal static class EngineJob{
    [StructLayout(LayoutKind.Sequential)] struct Basic{public long ProcessTime,JobTime;public uint Flags;public nuint MinSet,MaxSet;public uint Active;public nuint Affinity;public uint Priority,Scheduling;}
    [StructLayout(LayoutKind.Sequential)] struct Counters{public ulong A,B,C,D,E,F;}
    [StructLayout(LayoutKind.Sequential)] struct Extended{public Basic Limits;public Counters Io;public nuint ProcessMemory,JobMemory,PeakProcess,PeakJob;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateJobObject(nint security,string? name);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(nint job,int kind,ref Extended value,int length);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(nint job,nint process);
    // Kept for the life of the app. It is not inheritable, so the engine cannot hold it open.
    static readonly Lazy<nint> Job=new(()=>{
        nint job=CreateJobObject(0,null);
        if(job==0)return 0;
        var limits=new Extended{Limits=new(){Flags=0x2000}}; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        return SetInformationJobObject(job,9,ref limits,Marshal.SizeOf<Extended>())?job:0;
    });
    // False leaves the engine running normally, only without this protection.
    internal static bool Bind(Process process){
        try{return Job.Value!=0 && AssignProcessToJobObject(Job.Value,process.Handle);}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
    }
}
