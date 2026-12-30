using System;

namespace DrewOrbit;
internal static class InspectionGuard{
    internal static void RequirePointer(System.Drawing.Point expected,System.Drawing.Point? observed){
        if(observed!=expected)
            throw new InvalidOperationException("The pointer moved or became unavailable. I stopped.");
    }
    internal static void RequireSame(object? expected,object? actual){
        if(expected!=null && !ReferenceEquals(expected,actual))
            throw new InvalidOperationException("The controls changed. Inspect the window again.");
    }
}
