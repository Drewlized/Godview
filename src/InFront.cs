using System;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Point=System.Drawing.Point;

namespace DrewOrbit;

// Godview's bar and panel stay on top of other apps, so they must never count as
// something covering the page. They step aside for a check and return by themselves.
internal static class OwnBar{
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint h,int mode);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h,int mode);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h,out Edges edges);
    struct Edges{public int L,T,R,B;}
    const int Away=1500;
    static readonly object gate=new();
    static Window? window;
    static nint handle;
    static long until;
    static bool waiting;
    internal static void Set(Window w){lock(gate){window=w;handle=new WindowInteropHelper(w).Handle;}}
    // Windows looks through the bar's clear edges, so a click there reaches the app. UI Automation still
    // answers with the bar, as if it covered the control. Only for a check that asks UI Automation: hiding the
    // bar because somebody merely looks at a point would make it blink.
    internal static nint Over(Point p){
        nint bar;lock(gate)bar=window==null?0:handle;
        return bar!=0 && IsWindowVisible(bar) && GetWindowRect(bar,out var r) && p.X>=r.L && p.X<r.R && p.Y>=r.T && p.Y<r.B?bar:0;
    }
    // True when the window was in the way and is now hidden.
    internal static bool StepAside(nint top){
        Window owner;
        lock(gate){
            if(top==0 || top!=handle || window==null)return false;
            owner=window;
            until=Environment.TickCount64+Away;
            if(!waiting){waiting=true;_=Return(owner,handle);}
        }
        if(owner.Dispatcher.CheckAccess())ShowWindow(top,0);
        else{
            // Never wait on the window's own thread. It may be waiting for this check.
            ShowWindowAsync(top,0);
            for(int i=0;i<30 && IsWindowVisible(top);i++)Thread.Sleep(10);
        }
        if(IsWindowVisible(top))return false;
        Thread.Sleep(20); // Let the page's own hit testing catch up.
        return true;
    }
    static async Task Return(Window owner,nint h){
        while(true){
            long left;
            lock(gate){left=until-Environment.TickCount64;if(left<=0)waiting=false;}
            if(left<=0)break;
            await Task.Delay((int)left).ConfigureAwait(false);
        }
        // Hidden to the tray in the meantime means it stays hidden.
        try{await owner.Dispatcher.InvokeAsync(()=>{if(owner.IsVisible && new WindowInteropHelper(owner).Handle==h)ShowWindow(h,8);});}
        catch(TaskCanceledException){} // Godview is closing.
    }
}
public static partial class Desktop{
    // The window that would receive a click at p, with Godview's own bar out of the way.
    internal static nint TopAt(Point p){
        var top=GetAncestor(WindowFromPoint(p),2);
        return OwnBar.StepAside(top)?GetAncestor(WindowFromPoint(p),2):top;
    }
    // Browsers can answer a hit test from before the last change. Reading again is safe,
    // because every try repeats the whole check and nothing has been clicked yet.
    static bool Settled(Func<bool> check,CancellationToken token=default){
        for(int i=0;;i++){
            if(check())return true;
            if(i==3)return false;
            if(token.WaitHandle.WaitOne(65))token.ThrowIfCancellationRequested();
        }
    }
    // Names the program, never the window title or anything it shows.
    internal static string Covering(nint h,Point p,string what="That control"){
        var top=TopAt(p);
        // Windows names no window there, so nothing is known to cover it.
        if(top==0)return Monitors().Any(m=>m.Bounds.Contains(p))?"I couldn’t check what is in front of that window, so I stopped."
            :what+" is off the edge of the screen. Move that window onto one display.";
        if(top==h)return what+" may be covered by something on the page, like a pop-up. Close it or name a visible control.";
        GetWindowThreadProcessId(top,out uint pid);
        if(pid==(uint)Environment.ProcessId)return what+" is covered by one of my own windows. Close it, then ask again.";
        return what+" is covered by "+Program(pid)+". Move that window, then ask again.";
    }
    internal static string Program(uint pid){
        try{
            using var process=Process.GetProcessById((int)pid);
            string name=process.ProcessName;
            if(name.Equals("explorer",StringComparison.OrdinalIgnoreCase))return "File Explorer or the taskbar";
            if(name.Equals("ApplicationFrameHost",StringComparison.OrdinalIgnoreCase))return "another app";
            try{if(process.MainModule?.FileVersionInfo.FileDescription is {Length:>0 and <=40} full)name=full;}
            catch(Exception e)when(e is System.ComponentModel.Win32Exception or InvalidOperationException){}
            name=Regex.Replace(name,@"[^\p{L}\p{N} .+&'()-]"," ").Trim();
            return name.Length>0?name:"another program";
        }catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return "another program";}
    }
}
