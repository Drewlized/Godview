using System;
using System.Diagnostics;
using System.Threading;

namespace DrewOrbit;

public static partial class Desktop{
    // Only focus is retried. The caller still has to verify the control and
    // the window after this routine, before issuing any application input.
    internal static bool ActivateForeground(nint window,uint pid,Action guard,CancellationToken token,Action<string>? log=null){
        const int budget=475; // Leave time for the last Windows scheduler tick.
        var timer=Stopwatch.StartNew();
        bool Right()=>GetForegroundWindow()==window && !IsIconic(window);
        bool Valid(){
            token.ThrowIfCancellationRequested();
            guard();
            return Check(window)==pid && timer.ElapsedMilliseconds<budget;
        }
        bool Wait(int ms){
            long end=Math.Min(budget,timer.ElapsedMilliseconds+ms);
            while(!Right() && timer.ElapsedMilliseconds<end){
                token.ThrowIfCancellationRequested();
                token.WaitHandle.WaitOne(5);
            }
            return Right();
        }
        bool Request(string stage){
            if(!Valid())return false;
            bool accepted=SetForegroundWindow(window);
            bool actual=Right();
            log?.Invoke($"{stage} accepted={accepted} foreground={actual}");
            return actual || Wait(accepted?60:20);
        }
        if(!Valid())return false;
        if(Right())return true;
        var front=GetForegroundWindow();
        if(IsIconic(window)){
            ShowWindow(window,9); // SW_RESTORE. Return value means previously visible.
            if(Right())return true;
        }
        if(Request("initial"))return true;
        // An unexpected third window is a new focus event. Never send it F24.
        if(!Valid() || front==0 || GetForegroundWindow()!=front)return Right();
        if(!SafeFocusSource(front))return false;
        if(!Valid() || GetForegroundWindow()!=front)return Right();
        bool pulse=TryFocusPulse(front,token);
        log?.Invoke($"F24 sent={pulse}");
        if(Right())return true;
        if(!Valid() || GetForegroundWindow()!=front)return false;
        if(pulse && Request("after F24"))return true;
        if(!Valid() || GetForegroundWindow()!=front || !SafeFocusSource(front))return Right();
        uint other=GetWindowThreadProcessId(front,out uint owner),mine=FocusThreadId();
        if(other==0 || mine==0 || other==mine || owner==0)return false;
        if(!Valid() || GetForegroundWindow()!=front)return Right();
        bool attached=AttachThreadInput(mine,other,true);
        if(!attached)return Wait(budget);
        // Do not wait on a target, inspect UIA or run a user callback while
        // the input queues are linked. Always unlink before checking again.
        bool detached=false,accepted=false;
        try{
            token.ThrowIfCancellationRequested();
            if(GetForegroundWindow()==front && GetWindowThreadProcessId(front,out uint now)==other && now==owner &&
                GetWindowThreadProcessId(window,out uint target)!=0 && target==pid){
                BringWindowToTop(window);
                accepted=SetForegroundWindow(window);
            }
        }finally{detached=AttachThreadInput(mine,other,false);}
        if(!detached)return false;
        log?.Invoke($"attached accepted={accepted} foreground={Right()}");
        return Wait(budget) && Check(window)==pid;
    }
}
