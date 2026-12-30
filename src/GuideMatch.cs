using System;
using System.Linq;

namespace DrewOrbit;
public static partial class Desktop{
    static Choice? UniqueLabel(Choice[] items,string prior){
        var matches=items.Where(x=>x.Label==prior).Take(2).ToArray();
        return matches.Length==1 ? matches[0] : null;
    }
    internal static Choice? MatchGuide(Choice[] items,string name,Func<string?>? suggest=null){
        var ranked=items.Select(x=>(x,n:LabelScore(name,x.Label))).Where(x=>x.n>0)
            .OrderByDescending(x=>x.n).Take(2).ToArray();
        // A learned alias can fill a gap, but cannot break a visible tie.
        if(ranked.Length==0)
            return suggest?.Invoke() is string prior ? UniqueLabel(items,prior) : null;
        return ranked.Length==2 && ranked[0].n==ranked[1].n ? null : ranked[0].x;
    }
}
