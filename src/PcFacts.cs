using System;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32;

namespace DrewOrbit;

/// <summary>Reads the facts from Windows. Nothing leaves the PC.</summary>
internal static class PcFacts
{
    [StructLayout(LayoutKind.Sequential)] struct Memory{internal uint Size,Load;internal ulong Total,Free,TotalPage,FreePage,TotalVirtual,FreeVirtual,Extended;}
    [DllImport("kernel32.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref Memory memory);
    [DllImport("kernel32.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Device{internal int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]internal string Name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Text;internal int Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Key;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)][return:MarshalAs(UnmanagedType.Bool)] static extern bool EnumDisplayDevices(string? device,uint index,ref Device found,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern nint SendMessageTimeout(nint h,uint message,nint w,string l,uint flags,uint time,out nint result);
    const string Themes=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",Version=@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    internal static string Read(string fact,nint window,CancellationToken token)
    {
        const string no="Windows didn’t tell me that.";
        switch(fact){
            case "name":return $"This PC is called {Environment.MachineName}.";
            case "windows":
                return Registry.GetValue(Version,"ProductName",null) is string product?QuickPc.Edition(product,Registry.GetValue(Version,"DisplayVersion",null) as string??"",Environment.OSVersion.Version.Build):no;
            case "ip":
                var ip=Network()?.GetIPProperties().UnicastAddresses.Select(a=>a.Address).FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork);
                return ip==null?"This PC isn’t connected to a network.":$"On your own network, this PC is {ip}. Websites see another address, the one of your router.";
            case "ram" or "ram used":
                var m=new Memory{Size=(uint)Marshal.SizeOf<Memory>()};
                if(!GlobalMemoryStatusEx(ref m))return no;
                // Windows keeps a little for the hardware, so 31.8 is 32.
                return fact=="ram"?$"This PC has {Math.Ceiling(m.Total/(double)(1L<<30))} GB of memory.":$"{m.Load}% of the memory is in use. {QuickPc.Size(m.Free)} of {Math.Ceiling(m.Total/(double)(1L<<30))} GB is free.";
            case "cpu":
                return Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",null) is string cpu && cpu.Trim()!=""?$"The processor is {QuickPc.Chip(cpu)}.":no;
            case "cpu used":
                if(!GetSystemTimes(out long i0,out long k0,out long u0))return no;
                if(token.WaitHandle.WaitOne(700))token.ThrowIfCancellationRequested();
                if(!GetSystemTimes(out long i1,out long k1,out long u1) || k1+u1==k0+u0)return no;
                return $"The processor is {Math.Clamp(Math.Round(100-100.0*(i1-i0)/(k1+u1-k0-u0)),0,100)}% busy.";
            case "gpu":
                var names=new System.Collections.Generic.List<string>();
                for(uint i=0;i<32;i++){
                    var d=new Device{Size=Marshal.SizeOf<Device>()};
                    if(!EnumDisplayDevices(null,i,ref d,0))break;
                    // Mirroring drivers aren't a card.
                    if((d.Flags&8)==0 && !string.IsNullOrWhiteSpace(d.Text) && !names.Contains(QuickPc.Chip(d.Text)))names.Add(QuickPc.Chip(d.Text));
                }
                return names.Count==0?no:$"The graphics {(names.Count==1?"card is":"cards are")} {string.Join(" and ",names)}.";
            case "uptime":return $"This PC has been running for {QuickPc.Time(TimeSpan.FromMilliseconds(Environment.TickCount64))} since its last start. Sleep counts too.";
            case "resolution":
                var screens=System.Windows.Forms.Screen.AllScreens;
                var here=window!=0?System.Windows.Forms.Screen.FromHandle(window):System.Windows.Forms.Screen.PrimaryScreen??screens[0];
                return $"This display is set to {here.Bounds.Width} by {here.Bounds.Height}."+(screens.Length>1?$" You have {screens.Length} displays.":"");
            case "network" or "online":
                var on=Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
                bool net=on?.GetNetworkConnectivityLevel()==Windows.Networking.Connectivity.NetworkConnectivityLevel.InternetAccess;
                if(on==null)return fact=="online"?"No, this PC has no internet connection right now.":"This PC isn’t connected to a network.";
                string to=$"{(on.IsWlanConnectionProfile?"the Wi-Fi network ":"")}{on.ProfileName}";
                return fact=="online"?net?$"Yes, you’re online through {to}.":$"You’re connected to {to}, but it has no internet right now.":$"You’re connected to {to}.";
        }
        return no;
    }
    static NetworkInterface? Network()=>NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) &&
        n.GetIPProperties().GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any))).OrderByDescending(n=>n.Speed).FirstOrDefault();

    internal static bool? Dark()=>Registry.GetValue(Themes,"AppsUseLightTheme",null) is int light?light==0:null;
    /// <summary>The same two values that Settings, Personalization, Colors writes.</summary>
    internal static void SetDark(bool dark)
    {
        foreach(string name in new[]{"AppsUseLightTheme","SystemUsesLightTheme"})Registry.SetValue(Themes,name,dark?0:1,RegistryValueKind.DWord);
        // Tells open windows to paint themselves again. A window that hangs is skipped.
        SendMessageTimeout(0xffff,0x1A,0,"ImmersiveColorSet",2,300,out _);
    }
    internal static void Open(string tool)
    {
        var t=QuickPc.Tools.Single(x=>x.Name==tool);
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows),file=Path.Combine(t.File=="explorer.exe"?windows:Path.Combine(windows,"System32"),t.File);
        using var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file,t.Args){UseShellExecute=true});
    }
    internal static int Next(int low,int high)=>RandomNumberGenerator.GetInt32(low,high);
}
