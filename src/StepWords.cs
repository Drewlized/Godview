using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Steps of a job that need no model once the window is there: "scroll down to the ingredients", and "turn on shuffle" where the button is called
/// "Enable shuffle". The words only become the control's own name. The press then goes the ordinary way, with every check and question it has.
/// </summary>
internal static class StepWords
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex place=new(@"^(?:scroll|page|jump|move|go)(?: (?:all the way|back|right))?(?: (?<way>up|down))? (?:un)?(?:to|till) (?:where it says |the (?:part|section|bit) (?:about|on|with) )?(?:the |its |their )?(?<what>\S.*?)(?: (?:section|part|chapter|heading|bit))?$",Loose);
    static readonly Regex turns=new(@"^(?:(?:turn|switch) (?<on>on|off) (?:the )?(?<what>\S.*)|(?:turn|switch) (?:the )?(?<what>\S.*) (?<on>on|off)|(?<on>enable|disable|activate|deactivate) (?:the )?(?<what>\S.*))$",Loose);
    static readonly Regex label=new(@"^(?:(?<on>enable|activate|turn on|switch on|disable|deactivate|turn off|switch off|toggle) )?(?<what>.+?)(?: (?<on>on|off))?$",Loose);

    /// <summary>What to scroll to, or "". "Go to" alone means a page or a link, so it needs "scroll" or a direction.</summary>
    internal static string Place(string step)=>place.Match(step.Trim()) is {Success:true} m && (step.TrimStart().StartsWith("scroll",StringComparison.OrdinalIgnoreCase) || m.Groups["way"].Success) &&
        m.Groups["what"].Value is {Length:>=3 and <=60} what && !Regex.IsMatch(what,@"^(?:top|bottom|end|beginning|start|left|right|next|previous|last|first|\d)\b|^(?:it|that|this|there)$",Loose)?what:"";

    /// <summary>"Play the first song", "start the last playlist": one press does it.</summary>
    internal static bool OnePlay(string goal)=>Regex.IsMatch(goal.Trim(),@"^(?:play|start|watch|listen to) (?!.*\b(?:and|then|every|all|both|twice|times)\b)\S",Loose);
    internal static bool Switches(string step)=>turns.IsMatch(step.Trim());
    /// <summary>The name of the one control that turns this on or off. "" when it already is that way, null when no control or several fit.</summary>
    internal static string? Switch(string step,IEnumerable<(string Label,bool? On)> controls)
    {
        if(turns.Match(step.Trim()) is not {Success:true} asked)return null;
        bool on=On(asked.Groups["on"].Value)==true;string what=Plain(asked.Groups["what"].Value);
        var fits=controls.Where(c=>c.Label.Length is >0 and <=70 && label.Match(Plain(c.Label)) is {Success:true} m && m.Groups["what"].Value==what).Distinct().ToArray();
        if(fits.Length!=1)return null;
        var (name,state)=fits[0];
        // "Disable shuffle" on the button means that it is on now. A switch that tells its state is believed first.
        bool? now=state ?? (label.Match(Plain(name)).Groups["on"].Value is {Length:>0} does && does!="toggle"?!On(does):null);
        return now==on?"":now==null?null:name;
    }
    /// <summary>"Search for whales on this page" with the page's own search box named, or null. The browser's address bar is never that box: it would leave the site.</summary>
    internal static string? Search(string step,IEnumerable<string> boxes)
    {
        if(Regex.Match(step,"^search for (?<what>.+) on this page$",Loose) is not {Success:true} m)return null;
        var fits=boxes.Where(b=>Regex.IsMatch(b,@"(?:search|find|what do you want to (?:play|listen|watch))",Loose) && !Regex.IsMatch(b,@"address|url|search with",Loose)).Distinct().ToArray();
        return fits.Length==1?$"search for {m.Groups["what"].Value} in the {fits[0].Trim()} box and press Enter":null;
    }
    static bool? On(string word)=>Regex.IsMatch(word,"^(?:enable|activate)$|on$",Loose)?true:Regex.IsMatch(word,"^(?:disable|deactivate)$|off$",Loose)?false:null;
    static string Plain(string text)=>Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();

    /// <summary>Whole names of switches that only change how something plays or looks here. The same button turns them back at once.</summary>
    internal static readonly Regex PlaysOnly=new(@"^(?:enable|disable|turn on|turn off) (?:smart )?(?:shuffle|repeat|repeat one|loop|captions|subtitles|closed captions|lyrics|theater mode|theatre mode|mini ?player|dark (?:mode|theme)|light (?:mode|theme))$",Loose);
}
