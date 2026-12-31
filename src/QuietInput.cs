using System;
using System.Threading;
using System.Threading.Tasks;
namespace DrewOrbit;

public static partial class Desktop {
    // Only for a new request, before inspecting controls. Never retry an issued action.
    internal static bool InputHeld()=>AnyInputHeld(GetAsyncKeyState);
    internal static bool AnyInputHeld(Func<int,short> state){
        return HeldKey(state)>0;
    }
    internal static int HeldKey()=>HeldKey(GetAsyncKeyState);
    internal static int HeldKey(Func<int,short> state){
        for(int key=1;key<=254;key++)
            if(state(key)<0)return key;
        return 0;
    }
    internal static int[] HeldKeys()=>HeldKeys(GetAsyncKeyState);
    internal static int[] HeldKeys(Func<int,short> state){
        var held=new System.Collections.Generic.List<int>();
        for(int key=1;key<=254;key++)if(state(key)<0)held.Add(key);
        return held.ToArray();
    }
    internal static Task<Activity> ReadyForRequest(CancellationToken token)=>
        AwaitQuiet(Measure,InputHeld,()=>Environment.TickCount64,token,HeldKey);

    internal static async Task<Activity> AwaitQuiet(Func<Activity> sample,Func<bool> held,
        Func<long> clock,CancellationToken token,Func<int>? key=null){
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
                throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);
            if(now-start>=limit)throw busy?new InputTakeoverException(StopReasons.Held(key?.Invoke()??0),StopReason.HeldKey):
                next.Cursor!=current.Cursor?new InputTakeoverException("The mouse is still moving. Ask again when you’re ready.",StopReason.YourInput):
                new InputTakeoverException("Input keeps coming in, so I didn’t start."+StopReasons.UnknownSource,StopReason.UnknownInput);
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

