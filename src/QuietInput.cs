using System;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

public static partial class Desktop {
    // Only for a new request, before inspecting controls. Never retry an issued action.
    internal static bool InputHeld()=>AnyInputHeld(GetAsyncKeyState);
    internal static bool AnyInputHeld(Func<int,short> state){
        for(int key=1;key<=254;key++)
            if(state(key)<0)return true;
        return false;
    }
    internal static Task<Activity> ReadyForRequest(CancellationToken token)=>
        AwaitQuiet(Measure,InputHeld,()=>Environment.TickCount64,token);

    internal static async Task<Activity> AwaitQuiet(Func<Activity> sample,Func<bool> held,
        Func<long> clock,CancellationToken token){
        const int settle=150,limit=650;
        token.ThrowIfCancellationRequested();
        var current=sample();
        long start=clock();
        bool previouslyHeld=false;
        long since=start-Math.Min((uint)settle,unchecked((uint)start-current.At));
        while(true){
            token.ThrowIfCancellationRequested();
            var next=sample();
            bool busy=held();
            long now=clock();
            if(next.Window!=current.Window || next.Window==0)
                throw new InputTakeoverException("The active window changed. Ask again in the intended window.");
            if(now-start>=limit)throw new InputTakeoverException("You’re still using the controls. Ask again when ready.");
            if(busy || previouslyHeld || next!=current)since=now;
            previouslyHeld=busy;
            if(!busy && now-since>=settle){
                token.ThrowIfCancellationRequested();
                return next;
            }
            current=next;
            await Task.Delay(20,token).ConfigureAwait(false);
        }
    }
}

