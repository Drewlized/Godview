using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop{
    /// <summary>
    /// A request that was typed leaves the keyboard with GODVIEW. Clicking then moved it to the other program, and the guard
    /// that watches for the person's own window changes took that for a change by the person and stopped every typed click.
    /// So the keyboard goes back first, before the guard starts to watch. Only from GODVIEW's own window, and only after a
    /// quarter of a second without any input: a held Enter, or the next letters of somebody who goes on typing, must not
    /// arrive in the other program. When it doesn't happen, the click stops as before.
    /// </summary>
    internal static async Task HandOver(IntPtr target,Func<bool> writing,CancellationToken token){
        const int quiet=250,limit=900;
        if(!OwnFront() || target==0 || IsIconic(target))return;
        for(long start=Environment.TickCount64;InputHeld() || unchecked((uint)Environment.TickCount-LastInputAt())<quiet;await Task.Delay(20,token))
            if(Environment.TickCount64-start>limit)return;
        token.ThrowIfCancellationRequested();
        if(writing() || Typing.Requested || Typing.Open || !OwnFront())return;
        await ComeBack(target);
    }
    static bool OwnFront()=>GetForegroundWindow() is var front && front!=0 && GetWindowThreadProcessId(front,out uint pid)!=0 && pid==Environment.ProcessId;
}
public partial class Popup{
    // Sending empties the box, so words in it are new ones.
    Task HandOver(IntPtr target,CancellationToken token)=>Desktop.HandOver(target,()=>Input.Text.Trim().Length>0,token);
}
