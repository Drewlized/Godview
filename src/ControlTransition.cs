using System;
using System.Threading;

namespace DrewOrbit;
internal static class ControlTransition{
    // Dispatch once. Only observations may repeat, even if the provider is slow.
    internal static void Toggle<T>(Func<T> read,Action before,Action dispatch,Action after,
        CancellationToken token) where T:struct,Enum{
        token.ThrowIfCancellationRequested();
        var original=read();
        before();
        token.ThrowIfCancellationRequested();
        if(!original.Equals(read()))
            throw new InvalidOperationException("The switch changed before I could toggle it. I stopped.");
        token.ThrowIfCancellationRequested();
        dispatch();
        after();
        for(int i=0;i<=25;i++){
            token.ThrowIfCancellationRequested();
            var observed=read();
            token.ThrowIfCancellationRequested();
            if(!original.Equals(observed))return;
            if(i<25)token.WaitHandle.WaitOne(40);
        }
        throw new InvalidOperationException("I sent one toggle but couldn’t verify a change. Check the control before retrying.");
    }
}
