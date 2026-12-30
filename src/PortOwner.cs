using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;

namespace DrewOrbit;

internal sealed class PortTakenException():IOException("Another program took the local engine's port. Retry to start it on a new one.");

// A port chosen for the engine is free only until another program binds it.
// Windows records which process listens, so a reply on that port can be
// attributed before any prompt or screen is sent to it.
internal static class PortOwner
{
    // Unknown ownership is not evidence of another program. A process that
    // started after the launch may belong to the engine itself.
    internal static bool IsOther(int port,int worker,DateTime launched)
    {
        bool other=false;
        foreach(int owner in Listeners(port))
        {
            if(owner==worker)return false;
            try{using var process=Process.GetProcessById(owner);if(process.StartTime<launched)other=true;}
            catch(ArgumentException){ /* It exited. */ }
            catch(InvalidOperationException){ /* It exited. */ }
            catch(System.ComponentModel.Win32Exception){other=true; /* A protected process is not our child. */ }
        }
        return other;
    }

    static int[] Listeners(int port)
    {
        const int ipv4=2,listeners=3,row=24;
        int size=0;
        _=GetExtendedTcpTable(null,ref size,false,ipv4,listeners,0);
        for(int attempt=0;attempt<4&&size>0;attempt++)
        {
            var table=new byte[size];
            uint error=GetExtendedTcpTable(table,ref size,false,ipv4,listeners,0);
            if(error==122)continue; // The table grew between the calls.
            if(error!=0)return [];
            var found=new System.Collections.Generic.List<int>();
            int count=BitConverter.ToInt32(table,0);
            for(int i=0,at=4;i<count&&at+row<=table.Length;i++,at+=row)
            {
                var address=new IPAddress(table.AsSpan(at+4,4));
                if((address.Equals(IPAddress.Loopback)||address.Equals(IPAddress.Any)) && (table[at+8]<<8|table[at+9])==port)
                    found.Add(BitConverter.ToInt32(table,at+20));
            }
            return found.ToArray();
        }
        return [];
    }

    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(byte[]? table,ref int size,[MarshalAs(UnmanagedType.Bool)] bool order,int family,int kind,uint reserved);
}
