using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

/// <summary>Something new that is off until the person turns it on. Sentence says in plain words what it does.
/// Words are other names people say for it, as "a|b". A new part adds itself with one line when Godview starts.</summary>
internal sealed record NewAbility(string Name,string Sentence,string Words,Func<bool> Get,Action<bool> Set);

internal static class NewAbilities{
    static readonly List<NewAbility> all=[];
    internal static void Add(NewAbility one){all.RemoveAll(a=>a.Name==one.Name);all.Add(one);}
    internal static IReadOnlyList<NewAbility> All=>all;
    internal static SettingRow[] Rows()=>all.Select(a=>(SettingRow)new SwitchRow(a.Name,a.Get,a.Set,a.Sentence){Words=a.Words,
        AskOn=new("Turn on “"+a.Name+"”? "+a.Sentence,"Turn on")}).ToArray();
    internal static string Now()=>all.Count(a=>a.Get()) is var on && on==0?"All off":on==all.Count?"All on":on+" on";
}
