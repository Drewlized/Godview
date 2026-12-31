using System.Runtime.InteropServices;

namespace OrbLoad;

// The displays of this PC, only read, and putting a window on one of them.
internal static unsafe class Displays{
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Info{public int Size;public Box All,Work;public int Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Device;}
    delegate bool Each(nint display,nint dc,nint box,nint more);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc,nint clip,Each each,nint more);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(nint display,ref Info info);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device,int which,byte* mode);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(nint display,int kind,out uint x,out uint y);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window,nint after,int x,int y,int w,int h,uint flags);
    internal sealed record Place(string Name,int X,int Y,bool Main,DrewOrbit.OpeningPath.Display At,int Hz);
    // The main display first.
    internal static List<Place> All(){
        var all=new List<Place>();
        EnumDisplayMonitors(0,0,(display,_,_,_)=>{
            var info=new Info{Size=Marshal.SizeOf<Info>(),Device=""};if(!GetMonitorInfoW(display,ref info))return true;
            var mode=stackalloc byte[220];*(ushort*)(mode+68)=220;uint hz=EnumDisplaySettingsW(info.Device,-1,mode)?*(uint*)(mode+184):0;
            uint dpi=96;try{if(GetDpiForMonitor(display,0,out uint x,out _)==0)dpi=x;}catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException){}
            var a=info.All;bool main=(info.Flags&1)!=0;
            all.Add(new($"{a.R-a.L} x {a.B-a.T}, {(hz>1?hz:"?")} Hz, {dpi*100/96} %{(main?", the main one":"")}",(a.L+a.R)/2-(int)(212*dpi/96),(a.T+a.B)/2-(int)(276*dpi/96),main,new(a.L,a.T,a.R-a.L,a.B-a.T,dpi/96d),(int)hz));
            return true;
        },0);
        return all.OrderByDescending(p=>p.Main).ToList();
    }
    internal static void Put(nint window,int x,int y)=>SetWindowPos(window,0,x,y,0,0,0x0001|0x0004|0x0010);
    // Neither its size nor what is active changes.
    internal static void Move(nint window,Place at)=>SetWindowPos(window,0,at.X,at.Y,0,0,0x0001|0x0004|0x0010);
}
