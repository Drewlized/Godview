using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace AllDay;

// Reads what this program holds. Works on Windows and on Linux.
internal static class Meter{
    internal static readonly bool Windows=OperatingSystem.IsWindows();
    static readonly byte[] work=new byte[8<<20];

    // Finalizers can free handles, and what they free can hold more. So collect until that is through.
    internal static void Settle(){
        for(int i=0;i<3;i++){GC.Collect(2,GCCollectionMode.Forced,true,true);GC.WaitForPendingFinalizers();}
    }
    internal static Dictionary<string,double> Read(){
        const double mb=1<<20;
        var n=new Dictionary<string,double>{["heap"]=GC.GetTotalMemory(false)/mb};
        using var me=Process.GetCurrentProcess();
        if(Windows){
            n["private"]=me.PrivateMemorySize64/mb;n["handles"]=me.HandleCount;n["threads"]=me.Threads.Count;
            n["gdi"]=GetGuiResources(me.Handle,0);n["user"]=GetGuiResources(me.Handle,1);n["children"]=Children(me.Id);
        }else{
            n["private"]=File.ReadLines("/proc/self/status").Where(l=>l.StartsWith("RssAnon:")).Select(l=>double.Parse(l.Split(' ',StringSplitOptions.RemoveEmptyEntries)[^2],CultureInfo.InvariantCulture)/1024).First();
            n["handles"]=Directory.GetFiles("/proc/self/fd").Length;n["threads"]=me.Threads.Count;
            n["children"]=Directory.GetDirectories("/proc").Count(d=>{
                try{var s=File.ReadAllText(d+"/stat");return s[(s.LastIndexOf(')')+2)..].Split(' ')[1]==Environment.ProcessId.ToString();}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}
            });
        }
        return n;
    }
    /// <summary>The time of one fixed piece of work. It only changes when the computer itself is slower.</summary>
    internal static double Yardstick()=>Enumerable.Range(0,3).Min(_=>{var w=Stopwatch.StartNew();SHA256.HashData(work);return w.Elapsed.TotalMilliseconds;});

    [DllImport("user32.dll")] static extern int GetGuiResources(nint process,int kind);
    [DllImport("kernel32.dll",SetLastError=true)] static extern nint CreateToolhelp32Snapshot(uint flags,uint process);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32FirstW(nint snapshot,ref Entry entry);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32NextW(nint snapshot,ref Entry entry);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Entry{
        public uint Size,Usage,Id;public nuint Heap;public uint Module,Threads,Parent;public int Priority;public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
    }
    static int Children(int parent){
        nint list=CreateToolhelp32Snapshot(2,0);if(list==-1)return 0;
        try{
            var e=new Entry{Size=(uint)Marshal.SizeOf<Entry>()};int n=0;
            for(bool more=Process32FirstW(list,ref e);more;more=Process32NextW(list,ref e))if(e.Parent==(uint)parent)n++;
            return n;
        }finally{CloseHandle(list);}
    }
}
