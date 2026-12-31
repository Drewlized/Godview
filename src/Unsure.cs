using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// What may start when nobody can be sure that a sentence asks for anything (Asked.Kind.Open): "come here for a second",
/// "the last sentence should be bold", "half of London, maybe". The model has to answer something, and with no better idea
/// it answers "refresh". Here an unclear sentence gets nothing that costs work, and no question nobody understands.
/// Presses in a window need no rule here: SecondCheck already asks before each one that lasts. See tests/unsure.
/// </summary>
internal static class Unsure
{
    // Only added when the sentence is unclear, so that every other request is asked exactly as before.
    internal const string Hint="\nIt is not certain that this utterance is meant for you. "+
        "It asks for something when it means a thing on this PC or a task for an assistant: a call, message, meeting, event, reminder, alarm, timer, list, music, radio, sound, file, page, text or setting. It needs no verb: 'some Mozart', 'ring Anna', 'the pictures from May', 'the title should be bigger', 'milk belongs on my list'. Then choose the same kind as for a clear request, and control when no other kind does exactly that. "+
        "It is chat when it is talk or an opinion, or when it speaks to a person about things that are not on a PC, such as a cup, a door or a car. "+
        "Never choose refresh only because nothing else fits.";

    static readonly Regex Reload=new(@"\b(?:refresh|re-?load|(?:load|try) (?:it|this|that|(?:the|this) (?:page|site|tab)) again|(?:latest|newest|current|fresh) (?:version|copy|one)|out ?dated|out of date|stale|up to date|update (?:it|this|the) ?(?:page|view|list|feed|tab)?|recarg\w*|actuali[sz]\w*|aktualisier\w*|neu laden|ricaric\w*|atuali[sz]\w*)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    /// <param name="window">The title and the names of the controls, as the model saw them.</param>
    internal static (string Kind,string Value) Settle(string text,string kind,string value,string window)
    {
        if(kind is "chat" or "see" or "search" or "youtube" or "art" || value is "time" or "date")return (kind,value);
        // "Put the green bottle by the sink", "head back to the safe", "open the wine". A shop may show such a thing,
        // so it counts when the window names it.
        if(Asked.InTheRoom(text) && !(Shown(text,window) ?? kind is "link" or "control"))return ("chat","");
        // A reload throws away what was typed into the page.
        if(kind is "view" or "navigation" && value.ToLowerInvariant() is "refresh" or "reload" or "refresh page" or "reload page" && !Reload.IsMatch(text))
            return (Asked.OnComputer(text)?"control":"chat","");
        return (kind,value);
    }
    /// <summary>A control in the window has a word of the sentence in its name: "open the blue mug" and "Blue Mug, 12 oz". Null when the controls aren't known.</summary>
    static bool? Shown(string text,string window)
    {
        int at=window.IndexOf("\nVisible controls",StringComparison.Ordinal);
        if(at<0)return null;
        var names=Words(window[at..].Split("): ",2)[^1]);
        // The verb comes first, and "close" or "back" is on every window.
        return Words(text).Skip(1).Any(w=>w.Length>=3 && !small.Contains(w) && names.Contains(w));
    }
    static string[] Words(string text)=>Regex.Split(text.ToLowerInvariant(),@"[^\p{L}\p{N}]+").Where(w=>w.Length>0).Select(w=>w.Length>3 && w[^1]=='s'?w[..^1]:w).ToArray();
    static readonly string[] small="the and you your for with from into onto over off out this that these those them him her his its our their one two back forward next right left down top bottom side front close open turn more all any new here there please".Split(' ');
}
