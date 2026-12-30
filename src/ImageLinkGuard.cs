using System;

namespace DrewOrbit;

internal readonly record struct ImageLinkGuard(string Name,string Url){
    internal void RequireCurrent(bool sameParent,bool usable,bool containsCenter,string name,string url){
        if(!sameParent || !usable || !containsCenter || name!=Name || url!=Url)
            throw new InvalidOperationException("The image link changed or is unavailable. Inspect the window again.");
    }
}
