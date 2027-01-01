using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace DrewOrbit;

// One allowance for the whole video request. Input and caller-provided
// callbacks must stay outside Read, even if they report a COM failure.
internal sealed class PageReadGuard(bool enabled,CancellationToken token)
{
    bool retried;
    internal bool ActivationStarted {get;private set;}
    internal void Activating()=>ActivationStarted=true;
    internal string Failure=>ActivationStarted
        ?"I tried to open the video, but couldn’t verify the destination. I didn’t click again."
        :"I couldn’t verify the video link in the browser. I stopped before opening it.";

    internal T RunOnce<T>(Func<T> operation,Func<string,T> stopped){
        try{return operation();}
        catch(COMException) when(enabled){
            token.ThrowIfCancellationRequested();
            return stopped(Failure);
        }
    }

    internal T Read<T>(Func<T> read,Action recheck){
        try{return read();}
        catch(COMException) when(enabled && !retried){
            retried=true;
            if(token.WaitHandle.WaitOne(90))token.ThrowIfCancellationRequested();
            recheck();
            token.ThrowIfCancellationRequested();
            return read();
        }
    }
}
