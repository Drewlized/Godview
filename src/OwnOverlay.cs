using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace DrewOrbit;

// Godview's own glow, captions, arrows and numbers let clicks through. While they are left
// out of screen copies, the window behind them is copied in full.
internal static class OwnOverlay{
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(nint h,out uint affinity);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint h,uint affinity);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int WindowStyle(nint h,int index);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint process);
    internal static bool SeeThrough(nint h)=>
        GetWindowThreadProcessId(h,out uint process)!=0 && process==(uint)Environment.ProcessId &&
        GetWindowDisplayAffinity(h,out uint affinity) && SeeThrough(affinity,WindowStyle(h,-20));
    // Excluded from capture, click-through and layered. Nothing else qualifies.
    internal static bool SeeThrough(uint affinity,int style)=>affinity==LabelSurface.Hide17 && (style&0x20)!=0 && (style&0x80000)!=0;

    // Arrows and numbers stay visible in the person's own screenshots and recordings.
    // They are left out only while Godview itself copies the screen.
    static readonly object gate=new();
    static readonly HashSet<nint> shown=new();
    static int copies;
    internal static void Add(nint h){lock(gate){shown.Add(h);if(copies>0)SetWindowDisplayAffinity(h,0x11);}}
    internal static void Remove(nint h){lock(gate)shown.Remove(h);}
    internal static IDisposable LeaveOut(){
        lock(gate){
            // Windows needs a few frames before a copy leaves them out.
            if(copies++==0 && shown.Count(h=>SetWindowDisplayAffinity(h,0x11))>0)System.Threading.Thread.Sleep(80);
        }
        return new Copying();
    }
    sealed class Copying:IDisposable{
        bool done;
        public void Dispose(){
            lock(gate){
                if(done)return;
                done=true;
                if(--copies==0)foreach(var h in shown)SetWindowDisplayAffinity(h,0);
            }
        }
    }
}
