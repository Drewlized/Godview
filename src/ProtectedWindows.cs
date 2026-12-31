using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DrewOrbit;

// A picture of a whole display must leave out the same windows that a picture of
// one window refuses. Anything that can't be checked counts as protected.
public static partial class Desktop
{
    // A window keeps its process, and a process keeps its name and rights.
    static readonly Dictionary<(IntPtr Window,uint Process),(string Name,bool Standard)> owners=new();
    static readonly object ownerGate=new();

    // The protected parts of the desktop right now. Take this before and after a
    // copy and hide both, because a window can open, close or move in between.
    internal static Rectangle[] ProtectedAreas()
    {
        for(int attempt=0;attempt<3;attempt++)
            if(WindowsInOrder() is {} order)
                lock(ownerGate){
                    var panes=order.Select(Pane).OfType<ScreenMask.Pane>().ToArray();
                    var open=order.ToHashSet();
                    foreach(var gone in owners.Keys.Where(k=>!open.Contains(k.Window)).ToArray())owners.Remove(gone);
                    return ScreenMask.Hidden(panes);
                }
        throw Error("The open windows kept changing, so I didn’t take a picture. Please ask again.");
    }
    // Front to back. This also finds system windows that EnumWindows leaves out.
    // Null means a window closed on the way and the rest is unknown.
    static List<IntPtr>? WindowsInOrder()
    {
        var order=new List<IntPtr>();
        var seen=new HashSet<IntPtr>();
        for(var h=IntPtr.Zero;;)
        {
            h=FindWindowEx(IntPtr.Zero,h,null,null);
            if(h==IntPtr.Zero)return Marshal.GetLastWin32Error()==1400 || order.Count==0?null:order;
            if(order.Count>4096 || !seen.Add(h))return null;
            order.Add(h);
        }
    }
    static ScreenMask.Pane? Pane(IntPtr h)
    {
        if(!IsWindowVisible(h) || IsIconic(h))return null;
        if(DwmGetWindowAttribute(h,14,out int cloaked,4)==0 && cloaked!=0)return null;
        // A window without a rectangle has just closed. The other check covers it.
        if(!GetWindowRect(h,out var r) || r.Right<=r.Left || r.Bottom<=r.Top)return null;
        var area=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
        // Layered, shaped and self-drawn windows can be see-through. The frame
        // excludes the invisible border.
        Rectangle[] solid=[];
        int style=NativeStyle(h,-20);
        if((style&(0x80000|0x200000|0x20))==0 && WindowShape(h,out _)==0 &&
           DwmFrame(h,9,out var f,Marshal.SizeOf<Rect>())==0){
            var frame=Rectangle.Intersect(area,Rectangle.FromLTRB(f.Left,f.Top,f.Right,f.Bottom));
            solid=IsZoomed(h)?[frame]:ScreenMask.Rounded(frame);
        }
        return new(area,Guarded(h,(style&0x80020)==0x80020),solid);
    }
    static bool Guarded(IntPtr h,bool clickThrough)
    {
        try
        {
            GetWindowThreadProcessId(h,out uint pid);
            if(pid==Environment.ProcessId)return false;
            var name=new StringBuilder(200);
            GetClassName(h,name,name.Capacity);
            string kind=name.ToString();
            if(h==GetShellWindow() || kind is "WorkerW" or "Progman" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return false;
            if(!owners.TryGetValue((h,pid),out var owner))owners[(h,pid)]=owner=(ProcessName(pid),StandardUser(pid));
            // An overlay that lets clicks through, such as a frame counter, often covers
            // the whole display and runs as administrator. Judge it by its name only.
            return ProtectedApp(owner.Name,kind,Name(h)) || !owner.Standard && !clickThrough;
        }
        catch(Exception){return true;}
    }
    static void Blacken(Graphics g,Rectangle[] parts)
    {
        // Replace the pixels. Never blend with what is underneath.
        g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
        foreach(var part in parts)g.FillRectangle(Brushes.Black,part);
    }

    [DllImport("user32.dll",EntryPoint="FindWindowExW",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string? kind,string? title);
    [DllImport("user32.dll",EntryPoint="GetWindowRgnBox")] static extern int WindowShape(IntPtr h,out Rect box);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int DwmFrame(IntPtr h,int attribute,out Rect value,int length);
}
