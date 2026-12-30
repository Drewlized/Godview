using System;

namespace DrewOrbit;
internal static class InspectionGuard{
    internal static void RequireSame(object? expected,object? actual){
        if(expected!=null && !ReferenceEquals(expected,actual))
            throw new InvalidOperationException("The controls changed. Inspect the window again.");
    }
}
