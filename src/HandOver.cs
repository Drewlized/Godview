using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop{
    /// <summary>
    /// A request that was typed leaves the keyboard with GODVIEW. Clicking then moved it to the other program, and the guard
    /// that watches for the person's own window changes took that for a change by the person and stopped every typed click.
    /// So the keyboard goes back first, before the guard starts to watch. Only from GODVIEW's own window, and only when no key
    /// is down any more: a held Enter must not arrive in the other program.
    /// </summary>
    internal static async Task HandOver(IntPtr target,CancellationToken token){
        if(!OwnFront() || target==0 || IsIconic(target))return;
        for(int i=0;i<30 && InputHeld();i++)await Task.Delay(20,token);
        token.ThrowIfCancellationRequested();
        if(InputHeld() || !OwnFront())return;
        await ComeBack(target);
    }
    static bool OwnFront()=>GetForegroundWindow() is var front && front!=0 && GetWindowThreadProcessId(front,out uint pid)!=0 && pid==Environment.ProcessId;
}
