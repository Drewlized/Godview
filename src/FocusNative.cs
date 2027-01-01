using System;
using System.Runtime.InteropServices;
namespace DrewOrbit;

public static partial class Desktop{
    static readonly System.Threading.AsyncLocal<Action<string>?> trace=new();
    static Action<string>? FocusTrace=>focusScope.Value==0?null:trace.Value;
    internal static void ObserveFocusTest(Action<string> report){
        if(focusScope.Value==0)throw new InvalidOperationException();
        trace.Value=report;
    }
    [DllImport("user32.dll")]static extern bool ShowWindow(nint window,int command);
    [DllImport("user32.dll")]static extern bool BringWindowToTop(nint window);
    [DllImport("user32.dll")]static extern bool AttachThreadInput(uint from,uint to,bool attach);
    [DllImport("kernel32.dll",EntryPoint="GetCurrentThreadId")]static extern uint FocusThreadId();
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")]
    static extern nint ProbeFocusWindow(nint window,uint message,nuint wp,nint lp,uint flags,uint timeout,out nuint result);

    static bool SafeFocusSource(nint front){
        if(focusScope.Value!=0 && !FocusEligible(front))return false;
        if(front==0 || !IsWindowVisible(front) || IsHungAppWindow(front) || GetForegroundWindow()!=front ||
           GetWindowThreadProcessId(front,out var pid)==0 || !StandardUser(pid) ||
           SHQueryUserNotificationState(out int state)!=0 || OccupiedForeground(front,state))return false;
        // WM_NULL, SMTO_ABORTIFHUNG | SMTO_ERRORONEXIT
        return ProbeFocusWindow(front,0,0,0,0x22,35,out _)!=0 && GetForegroundWindow()==front;
    }
}
