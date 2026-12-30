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
    static readonly ScreenMask.Fading fading=new();
    // Zero once the windows have been watched long enough for a picture.
    static int UnsettledFor(){lock(ownerGate)return fading.Wait(Environment.TickCount64);}
    // For a single picture. Wait out a window that was closing before the first look.
    static Rectangle[] SettledAreas()
    {
        var areas=ProtectedAreas();
        int wait=UnsettledFor();
        if(wait>0)System.Threading.Thread.Sleep(wait);
        return areas;
    }

    // The protected parts of the desktop right now. Take this before and after a
    // copy and hide both, because a window can open, close or move in between.
    internal static Rectangle[] ProtectedAreas()
    {
        for(int attempt=0;attempt<3;attempt++)
            if(WindowsInOrder() is {} order)
                lock(ownerGate){
                    // A preview can also show a window that is minimized or on another desktop.
                    bool any=order.Any(h=>IsWindowVisible(h) && Guarded(h,(NativeStyle(h,-20)&0x80020)==0x80020));
                    var shown=order.Select(h=>(Window:h,Pane:Pane(h,any))).Where(x=>x.Pane!=null).ToArray();
                    var panes=shown.Select(x=>x.Pane!).ToArray();
                    var left=fading.Update(shown.Where(x=>x.Pane!.Guarded).ToDictionary(x=>x.Window,x=>x.Pane!.Area),Environment.TickCount64);
                    var open=order.ToHashSet();
                    foreach(var gone in owners.Keys.Where(k=>!open.Contains(k.Window)).ToArray())owners.Remove(gone);
                    return [..ScreenMask.Hidden(panes),..left];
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
    static ScreenMask.Pane? Pane(IntPtr h,bool previews)
    {
        if(!IsWindowVisible(h) || IsIconic(h))return null;
        if(DwmGetWindowAttribute(h,14,out int cloaked,4)==0 && cloaked!=0)return null;
        // A window without a rectangle has just closed. The other check covers it.
        if(!GetWindowRect(h,out var r) || r.Right<=r.Left || r.Bottom<=r.Top)return null;
        var area=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
        // Layered, shaped and self-drawn windows can be see-through, and a window that
        // is left out of screen copies shows what is behind it. The frame excludes the
        // invisible border, which can reach onto the next display.
        Rectangle[] solid=[];
        int style=NativeStyle(h,-20);
        if(DwmFrame(h,9,out var f,Marshal.SizeOf<Rect>())==0){
            var frame=Rectangle.Intersect(area,Rectangle.FromLTRB(f.Left,f.Top,f.Right,f.Bottom));
            if(frame.Width>0 && frame.Height>0){
                area=frame;
                if((style&(0x80000|0x200000|0x20))==0 && WindowShape(h,out _)==0 && ShownInCopies(h))
                    solid=IsZoomed(h)?[frame]:ScreenMask.Rounded(frame);
            }
        }
        return new(area,Guarded(h,(style&0x80020)==0x80020) || previews && Preview(h),solid);
    }
    static bool ShownInCopies(IntPtr h)=>WindowAffinity(h,out uint affinity) && affinity==0;
    static bool Preview(IntPtr h)
    {
        var kind=new StringBuilder(200);
        GetClassName(h,kind,kind.Capacity);
        // Guarded has just looked this window up. A window it couldn't check is protected already.
        GetWindowThreadProcessId(h,out uint pid);
        return owners.TryGetValue((h,pid),out var owner) && ScreenMask.Previews(owner.Name,kind.ToString());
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
            return ProtectedApp(owner.Name,kind,ScreenMask.TitleNamesProgram(owner.Name)?Name(h):"") || !owner.Standard && !clickThrough;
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
    [DllImport("user32.dll",EntryPoint="GetWindowDisplayAffinity")] static extern bool WindowAffinity(IntPtr h,out uint affinity);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int DwmFrame(IntPtr h,int attribute,out Rect value,int length);
}
