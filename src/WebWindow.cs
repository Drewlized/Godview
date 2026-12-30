using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// WhatsApp, Teams, Outlook and others show their whole content in Microsoft's web window. Its
// controls belong to another program, msedgewebview2.exe, even though they are part of the app.
public static partial class Desktop
{
    internal const string WebHost="msedgewebview2";
    /// <param name="inside">A window of that web process sits inside the app's own window.</param>
    /// <param name="started">The app itself started that web process.</param>
    internal static bool AppPage(string app,string web,bool inside,bool started)=>
        web==WebHost && app!=WebHost && (inside || started);

    // Process numbers are used again, so a parent that is younger than its child is another program.
    internal static bool StartedBy(uint host,uint parent,DateTime hostStart,DateTime childStart)=>
        parent!=0 && parent==host && hostStart<=childStart;
    static bool StartedBy(uint host,uint child){
        var handle=OpenProcess(0x1000,false,child);
        if(handle==IntPtr.Zero)return false;
        ProcessBasics basics;
        try{if(NtQueryInformationProcess(handle,0,out basics,Marshal.SizeOf<ProcessBasics>(),out _)!=0)return false;}
        finally{CloseHandle(handle);}
        try{
            using var app=Process.GetProcessById((int)host);
            using var web=Process.GetProcessById((int)child);
            return StartedBy(host,(uint)basics.Parent,app.StartTime,web.StartTime);
        }catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessBasics{public nint Exit,Block,Affinity,Priority,Id,Parent;}
    [DllImport("ntdll.dll")]
    static extern int NtQueryInformationProcess(IntPtr process,int kind,out ProcessBasics value,int size,out int needed);
}
