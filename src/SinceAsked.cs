using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>
/// While a question about a menu entry waits: whether the person clicked or typed in another window since. The cursor, a tick
/// in a page or the marked words can be elsewhere then, and no name or number of a control tells that. Moving the mouse,
/// clicks and keys in GODVIEW's own windows, and its shortcuts change nothing there.
/// </summary>
internal sealed class SinceAsked
{
    [DllImport("user32.dll",EntryPoint="GetAsyncKeyState")] static extern short Key(int key);
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point at);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point at);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h,out uint pid);

    volatile bool touched,over,stop;
    /// <summary>Asked once, when the yes is there, and that ends the watch. Also true when its time was over, because then nobody looked.</summary>
    internal bool Touched{get{bool so=touched || over;stop=true;return so;}}

    internal SinceAsked(int seconds=60)
    {
        foreach(int k in Enumerable.Range(1,254))Key(k); // What was pressed before the question doesn't count.
        var ready=new ManualResetEventSlim();
        new Thread(()=>{
            var down=Down();ready.Set(); // Held since before, such as the keys of the request itself.
            for(long end=Environment.TickCount64+seconds*1000L;Environment.TickCount64<end && !touched && !stop;Thread.Sleep(12)){
                var now=Down();
                var fresh=now.Except(down).ToArray();down=now;
                if(fresh.Any(Counts))touched=true;
            }
            over=true;
        }){IsBackground=true}.Start();
        ready.Wait(1000);
    }
    // Down now, or pressed and let go between two looks.
    static HashSet<int> Down()=>[..Enumerable.Range(1,254).Where(k=>(Key(k)&0x8001)!=0)];
    static bool Counts(int key)
    {
        bool mouse=key is 1 or 2 or 4 or 5 or 6;
        nint at=mouse && GetCursorPos(out var p)?WindowFromPoint(p):GetForegroundWindow();
        GetWindowThreadProcessId(at,out uint pid);
        if(pid==Environment.ProcessId)return false;
        return mouse || Matters(key,Key(0x11)<0,Key(0x12)<0,Key(0x10)<0);
    }
    /// <summary>Ctrl, Alt, Shift, Windows and the volume keys alone change nothing. GODVIEW's own shortcuts have two of the first three, or one with F1 to F24.</summary>
    internal static bool Matters(int key,bool ctrl,bool alt,bool shift)
    {
        if(key is 0x10 or 0x11 or 0x12 or >=0xA0 and <=0xA5 or 0x5B or 0x5C or 0x14 or 0x90 or 0x91 or >=0xAD and <=0xB3 or 0xFF or 0x07)return false;
        int held=(ctrl?1:0)+(alt?1:0)+(shift?1:0);
        bool function=key is >=0x70 and <=0x87;
        // Ctrl, Shift and an arrow marks words.
        return key is 8 or 9 or 13 or 46 or >=0x21 and <=0x28 || !(held>=2 || function && held==1);
    }
}
