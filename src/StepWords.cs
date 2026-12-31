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
        var fits=controls.Where(c=>c.Label.Length is >0 and <=70 && label.Match(Plain(c.Label)) is {Success:true} m && (m.Groups["what"].Value is var called && (called==what || called.StartsWith(what+" for ",StringComparison.Ordinal)))).Distinct().ToArray();
        if(fits.Length!=1)return null;
        var (name,state)=fits[0];
        // "Disable shuffle" on the button means that it is on now. A switch that tells its state is believed first.
        bool? now=state ?? (label.Match(Plain(name)).Groups["on"].Value is {Length:>0} does && does!="toggle"?!On(does):null);
        return now==on?"":now==null?null:name;
    }
    /// <summary>"Search for whales on this page" as a search in the page's own box, or null. The box's name comes from the page, so it never gets into the request.</summary>
    internal static string? Search(string step)=>Regex.Match(step,"^search for (?<what>.+) on this page$",Loose) is {Success:true} m?$"search for {m.Groups["what"].Value} in the search box and press Enter":null;
    /// <summary>A click into the search box that such a step is about. It changes nothing, so its other name ("What do you want to play?") needs no question.</summary>
    internal static bool IntoSearch(string goal,string kind,bool searches)=>searches && (kind is "Edit" or "ComboBox") && goal.EndsWith(" in the search box and press Enter",StringComparison.Ordinal);
    /// <summary>The place in the list of the one box that searches this page, or -1. Only a name that is known as a whole counts, and the address bar is none: it would leave the site.</summary>
    internal static int SearchBox(IReadOnlyList<string> boxes,Func<string,bool> known)
    {
        var fits=Enumerable.Range(0,boxes.Count).Where(n=>known(boxes[n])).ToArray();
        return fits.Length==1?fits[0]:-1;
    }

    /// <summary>"Stop before paying": is this press the one that has to stay undone? Then the job ends in front of it, without a question.</summary>
    internal static bool StaysUndone(string left,string name)
    {
        if(left=="" || name=="")return false;
        string l=Plain(left),n=Plain(name);
        const string pays=@"\b(?:pay|pays|payment|buy|purchase|order|donate|subscribe|complete|confirm|book|reserve|continue with paypal|paypal|google pay|apple pay|shop pay)\b";
        foreach(var (said,press) in new[]{
            (@"^(?:pay|buy|order|purchas|confirm|book|the payment)",pays),
            (@"^(?:check(?:ing)? ?out|the checkout)",pays+@"|\bcheck ?out\b"),
            (@"^(?:send|submit|post|shar|confirm)",@"\b(?:send|submit|post|publish|share|tweet|reply|confirm)\b"),
            (@"^sav",@"\bsave\b"),(@"^delet",@"\b(?:delete|remove|trash|erase)\b"),(@"^clos",@"\bclose\b"),(@"^play",@"\bplay\b")})
            // "My orders" and "Order history" only show something.
            if(Regex.IsMatch(l,said) && Regex.IsMatch(n,press) && !Regex.IsMatch(n,@"^(?:my |your )?(?:orders?|purchase|payment) (?:history|details|options|methods?)$"))return true;
        return false;
    }

    static bool? On(string word)=>Regex.IsMatch(word,"^(?:enable|activate)$|on$",Loose)?true:Regex.IsMatch(word,"^(?:disable|deactivate)$|off$",Loose)?false:null;
    static string Plain(string text)=>Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();

    /// <summary>Whole names of switches that only change how something plays or looks here. The same button turns them back at once.</summary>
    internal static readonly Regex PlaysOnly=new(@"^(?:enable|disable|turn on|turn off) (?:smart )?(?:shuffle|repeat|repeat one|loop|captions|subtitles|closed captions|lyrics|theater mode|theatre mode|mini ?player|dark (?:mode|theme)|light (?:mode|theme))$",Loose);
}
