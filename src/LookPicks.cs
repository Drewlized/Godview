using System;
using System.Collections.Generic;
using System.Linq;

namespace DrewOrbit;

/// <summary>One look to choose from. Picture makes a small live picture of about 132 by 74, a WPF FrameworkElement.
/// It is made only when its tile is on screen. Words are other names people say for it, as "a|b".
/// An orb brings its two colors, as "#RRGGBB". The settings take them as their accent.</summary>
internal sealed record LookPick(string Id,string Name,string Sentence,Func<object> Picture,string Words="",string Accent="",string Accent2="");

/// <summary>Looks of one kind, with the way to read and change the choice. The file that draws them also saves the choice.
/// Words are the names people say for the kind, as "a|b". Play shows one for real. Move lets a picture move or stand still.</summary>
internal sealed record LookPicks(string Name,string Words,Func<LookPick[]> All,Func<string> Get,Action<string> Set){
    internal Action<string>? Play {get;init;}
    internal Action<object,bool>? Move {get;init;}
    internal bool OwnVoice {get;init;} // Its own file already answers the spoken requests. The settings then leave them alone.
    internal SettingRow[] More {get;init;}=[]; // Rows below the tiles, such as a sound switch.
}

/// <summary>What the settings panel can choose by looks. A kind that isn't here yet has no line in the settings.
/// Openings and menu styles fill in their line when Godview starts.</summary>
internal static class LookChoices{
    internal static LookPicks? Orb {get;set;}
    internal static LookPicks? Opening {get;set;}
    internal static LookPicks? Menu {get;set;}
    /// <summary>The one accent of the settings. It follows the chosen orb while the panel is open.</summary>
    internal const string Cyan="#7FF3FF",Violet="#B39BFF";
    internal static (string One,string Two) Accent(){
        var orb=Orb?.All().FirstOrDefault(o=>o.Id==Orb.Get());
        return (orb is {Accent.Length:>0}?orb.Accent:Cyan,orb is {Accent2.Length:>0}?orb.Accent2:Violet);
    }
    internal static IEnumerable<LookPicks> All{get{foreach(var kind in new[]{Orb,Opening,Menu})if(kind!=null)yield return kind;}}
}
