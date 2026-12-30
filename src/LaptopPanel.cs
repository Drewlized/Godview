using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Which display is the laptop's own panel, according to Windows.
internal static class LaptopPanel{
    // Replaceable so tests never depend on the displays of the machine they run on.
    internal static Func<IReadOnlyDictionary<string,bool>> Read=ReadWindows;

    // Known: Windows described every display in the layout. Panel is then the one
    // built-in display, or null when there is none or more than one.
    internal static (bool Known,Desktop.Monitor? Panel) Find(Desktop.Monitor[] screens){
        var builtIn=Read();
        if(screens.Length==0 || !screens.All(s=>builtIn.ContainsKey(s.Device)))return(false,null);
        var panels=screens.Where(s=>builtIn[s.Device]).ToArray();
        return(true,panels.Length==1?panels[0]:null);
    }

    // DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY: LVDS, embedded DisplayPort,
    // embedded UDI and the general internal flag.
    internal static bool BuiltIn(uint technology)=>technology is 6 or 11 or 13 or 0x80000000;

    [StructLayout(LayoutKind.Sequential)] internal struct Adapter{public uint Low;public int High;}
    [StructLayout(LayoutKind.Sequential)] internal struct Source{public Adapter Adapter;public uint Id,Mode,Status;}
    [StructLayout(LayoutKind.Sequential)] internal struct Output{
        public Adapter Adapter;public uint Id,Mode,Technology,Rotation,Scaling,RateTop,RateBottom,ScanLine;
        public int Available;public uint Status;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct Route{public Source Source;public Output Output;public uint Flags;}
    // Only the size matters. The contents are never read.
    [StructLayout(LayoutKind.Sequential,Size=64)] internal struct Mode{public uint Kind,Id;public Adapter Adapter;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct SourceName{
        public uint Type,Size;public Adapter Adapter;public uint Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
    }
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags,out uint routes,out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags,ref uint routeCount,[Out] Route[] routes,ref uint modeCount,[Out] Mode[] modes,IntPtr topology);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int DisplayConfigGetDeviceInfo(ref SourceName request);

    static IReadOnlyDictionary<string,bool> ReadWindows(){
        const uint activeOnly=2;
        var found=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        // The layout can change between the two calls, so allow one more try.
        for(int attempt=0;attempt<2;attempt++){
            if(GetDisplayConfigBufferSizes(activeOnly,out uint routeCount,out uint modeCount)!=0)return found;
            var routes=new Route[routeCount];
            if(QueryDisplayConfig(activeOnly,ref routeCount,routes,ref modeCount,new Mode[modeCount],IntPtr.Zero)!=0)continue;
            foreach(var route in routes.Take((int)routeCount)){
                var name=new SourceName{Type=1,Size=(uint)Marshal.SizeOf<SourceName>(),Adapter=route.Source.Adapter,Id=route.Source.Id};
                if(DisplayConfigGetDeviceInfo(ref name)!=0 || string.IsNullOrEmpty(name.Device))continue;
                // Mirrored outputs share one desktop display.
                found[name.Device]=found.GetValueOrDefault(name.Device) || BuiltIn(route.Output.Technology);
            }
            return found;
        }
        return found;
    }
}
