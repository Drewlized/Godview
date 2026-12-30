using System;

namespace DrewOrbit;
// Deliberately not an InvalidOperationException. Verification loops retry that
// type after transient UI Automation reads and must never retry past a takeover.
internal sealed class InputTakeoverException(string reason,StopReason cause=StopReason.Other):Exception(reason){
    internal StopReason Cause=>cause;
}
internal enum StopReason{Other,YourInput,UnknownInput,HeldKey,TitleChanged,TargetChanged,Covered,NotInFront,WindowsRefused,PageType,PageNotReady,Administrator,Protected,AppBusy}

internal static class InspectionGuard{
    internal static void RequirePointer(System.Drawing.Point expected,System.Drawing.Point? observed){
        if(observed!=expected)
            throw new InputTakeoverException("The pointer moved or became unavailable. I stopped.");
    }
    internal static void RequireSame(object? expected,object? actual){
        if(expected!=null && !ReferenceEquals(expected,actual))
            throw new InvalidOperationException("The controls changed. Inspect the window again.");
    }
}
