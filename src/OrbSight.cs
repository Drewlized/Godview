using System;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Can anybody see the orb? WPF doesn't notice when its window is minimized, on another virtual
// desktop, put away from outside or behind a game that owns the display.
internal static class OrbSight{
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint h,uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(nint monitor,ref Display info);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Box box);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h,int what,out int value,int size);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    [StructLayout(LayoutKind.Sequential)] struct Box{public int L,T,R,B;}
    [StructLayout(LayoutKind.Sequential)] struct Display{public int Size;public Box Bounds,Work;public uint Flags;}

    /// <summary>The computer is locked, or its screen saver runs.</summary>
    internal static bool Away=>SHQueryUserNotificationState(out int state)==0 && state==1;

    // Shown: not minimized, hidden or on another desktop. State is what Windows says about the person:
    // 1 locked or away, 2 something fills a display, 3 a game owns one.
    internal readonly record struct Seen(bool Shown,int State,bool Fills,bool SameDisplay);
    // Nothing of it can be seen, so nothing is drawn, whatever Godview is doing.
    internal static bool Hidden(Seen s)=>!s.Shown || s.State==1 || s.State==3 && s.SameDisplay;
    // The person is in a full-screen game or film. A resting eye then stays still.
    internal static bool Busy(Seen s)=>Hidden(s) || s.State==3 || s.State==2 && s.Fills;

    internal static Seen Look(nint window){
        if(window==0)return new(true,0,false,false);
        bool shown=IsWindowVisible(window) && !IsIconic(window) && !(DwmGetWindowAttribute(window,14,out int cloaked,4)==0 && cloaked!=0);
        int state=SHQueryUserNotificationState(out int now)==0?now:0;
        if(!shown || state is not (2 or 3))return new(shown,state,false,false);
        nint front=GetForegroundWindow(),display=MonitorFromWindow(front,2);
        var info=new Display{Size=Marshal.SizeOf<Display>()};
        bool fills=front!=0 && front!=window && GetMonitorInfoW(display,ref info) && GetWindowRect(front,out var box) &&
            box.L<=info.Bounds.L && box.T<=info.Bounds.T && box.R>=info.Bounds.R && box.B>=info.Bounds.B;
        return new(shown,state,fills,display==MonitorFromWindow(window,2));
    }
}
