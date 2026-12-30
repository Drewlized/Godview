using System;
using System.Threading;

namespace DrewOrbit;
internal static class ControlTransition{
    // Dispatch once. Only observations may repeat, even if the provider is slow.
    internal static void Toggle<T>(Func<T> read,Action before,Action dispatch,Action after,
        CancellationToken token) where T:struct,Enum{
        token.ThrowIfCancellationRequested();
        var original=read();
        token.ThrowIfCancellationRequested();
        before();
        token.ThrowIfCancellationRequested();
        var current=read();
        token.ThrowIfCancellationRequested();
        if(!original.Equals(current))
            throw new InvalidOperationException("The switch changed before I could toggle it. I stopped.");
        token.ThrowIfCancellationRequested();
        DispatchAndVerify(dispatch,after,()=>!original.Equals(read()),token,
            "I sent one toggle but couldn’t verify a change. Check the control before retrying.");
    }
    internal static void Select(Func<bool> selected,Action before,Action dispatch,Action after,CancellationToken token){
        token.ThrowIfCancellationRequested();
        before();
        DispatchAndVerify(dispatch,after,selected,token,
            "I couldn’t confirm the selection. Check the control before retrying.");
    }
    static void DispatchAndVerify(Action dispatch,Action after,Func<bool> confirmed,CancellationToken token,string failure){
        token.ThrowIfCancellationRequested();
        dispatch();
        after();
        for(int i=0;i<=25;i++){
            token.ThrowIfCancellationRequested();
            bool observed=confirmed();
            token.ThrowIfCancellationRequested();
            if(observed)return;
            if(i<25)token.WaitHandle.WaitOne(40);
        }
        throw new InvalidOperationException(failure);
    }
}
