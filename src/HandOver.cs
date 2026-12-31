using System;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop{
    /// <summary>
    /// A request that was typed leaves the keyboard with GODVIEW. Clicking then moved it to the other program, and the guard
    /// that watches for the person's own window changes took that for a change by the person and stopped every typed click.
    /// So the keyboard goes back first, before the guard starts to watch. Only from GODVIEW's own window, and only after a
    /// quarter of a second without any input: a held Enter must not arrive in the other program, and a key during that
    /// time means that the person goes on typing. Then the click stops here, before anything takes the keyboard.
    /// </summary>
    internal static async Task HandOver(IntPtr target,Func<bool> writing,CancellationToken token){
        const int quiet=250,limit=900;
        if(!OwnFront() || target==0 || IsIconic(target))return;
        long start=Environment.TickCount64;
        bool Late()=>Environment.TickCount64-start>limit;
        for(;InputHeld();await Task.Delay(20,token))if(Late())return; // The Enter itself.
        for(uint last=LastInputAt();unchecked((uint)Environment.TickCount-last)<quiet;await Task.Delay(20,token)){
            if(Late())return;
            var now=Measure();if(now.At==last)continue;
            // A hand that goes back to the mouse may move it. Any key, button or wheel means that the person goes on.
            if(InputHeld() || !MovementAt(now))throw GoesOn();
            last=now.At;
        }
        token.ThrowIfCancellationRequested();
        if(!OwnFront())return;
        if(writing() || Typing.Requested || Typing.Open)throw GoesOn();
        await ComeBack(target);
    }
    static InputTakeoverException GoesOn()=>new("You pressed something else, so I didn’t start. Ask again when you’re ready.",StopReason.YourInput);
    internal static bool OwnFront()=>GetForegroundWindow() is var front && front!=0 && GetWindowThreadProcessId(front,out uint pid)!=0 && pid==Environment.ProcessId;
}
public partial class Popup{
    // Sending empties the box, so words in it are new ones.
    Task HandOver(IntPtr target,CancellationToken token)=>Desktop.HandOver(target,()=>Input.Text.Trim().Length>0,token);
}
