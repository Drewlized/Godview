using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What a person should not hear from GODVIEW. Used on every answer of the conversation test and on every sentence in the source.</summary>
internal static class AnswerRules
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Quoted=new("“[^”]*”",RegexOptions.CultureInvariant);
    static readonly Regex Technical=new(@"\b(?:verif\w+|unverified|provider|handles?|layout|execut\w+|invalid|automation|parameter|candidates?|JSON|exception|foreground|snapshot|endpoint|enumerat\w+|initiali[sz]\w+|timed out|accessible|unambiguous|identif\w+|dispatch\w*|activat\w+|input focus|lost focus|focus changed|retry\w*|now reads|the requested|requested (?:tab|a normal|the)|normal close|not implemented|null|OCR|payload|token|process id|scroll (?:target|context|range|axis)|HTTP|schema|controls?(?! (?:it|that|this|panel|center))|Verified)\b",Options);
    static readonly Regex Again=new(@"\bplease (?:say|repeat|ask|name|try)\b|\b(?:say|repeat|ask|tell me) (?:it|that|me|the whole \w+)? ?again\b|\btry again\b|\bask again\b|\brepeat (?:that|it)\b|\bdidn['’]t catch\b(?! what you pointed)|\bpardon\b",Options);
    /// <summary>What is wrong with the words themselves. Empty when nothing is.</summary>
    internal static List<string> Words(string answer)
    {
        var bad=new List<string>();string own=Quoted.Replace(answer,"“”").Trim();
        if(own=="")return bad;
        if(Technical.Match(own) is {Success:true} t)bad.Add("technical word: "+t.Value);
        if(Again.IsMatch(own))bad.Add("asks to repeat");
        if(own.Length>140)bad.Add("long");
        if(Regex.Split(own,@"(?<=[.?!])\s+").Max(x=>x.Split(' ').Length)>24)bad.Add("long sentence");
        if(own.Count(c=>c=='?')>1)bad.Add("more than one question");
        if(Regex.IsMatch(own,@"[A-Z]:\\|\\\\\w"))bad.Add("a whole path");
        if(Regex.IsMatch(own,@"\ba (?:[aei]|o(?!ne)|u(?!n[ist]|s[aeiu]|k))\w",Options))bad.Add("a before a vowel");
        if(Regex.IsMatch(own,@"\bdisplay \d",Options))bad.Add("display with a number");
        if(Regex.IsMatch(own,@"  |\s[.,?!]|\.\.(?!\.)"))bad.Add("stray space or stop");
        return bad;
    }
    // Something that is only true when something was done.
    static readonly Regex Claims=new(@"^(?:Opening|Closed|Closing|Minimized|Moved|Copied|Typed|Zooming|Searching|Reopened|Louder|Quieter|Brighter|Darker|Sound (?:on|off)|Here’s (?!the (?:desktop|list))|.{2,30} (?:fills the screen|is back)\.)",Options);
    static readonly Regex Asks=new(@"^(?:(?:and|so|okay|hey) )?(?:what|where|which|when|who|how|did|is|was|are|have)\b",Options);
    /// <summary>What is wrong with one answer in a talk. Before: the last answers, newest last.</summary>
    internal static List<string> Turn(string said,string got,bool model,string answer,string small,IReadOnlyList<string> before)
    {
        var bad=Words(answer);
        if(got=="" && !model && Claims.IsMatch(answer) && !Asks.IsMatch(said))bad.Add("says it was done, but nothing was");
        // The small line under the orb counts as a word too.
        if(got!="" && !got.StartsWith("answer:") && answer=="" && small is "" or "Listening…")bad.Add("silent after doing something");
        if(answer.EndsWith('?') && before.Count>1 && before[^1]==answer && before[^2]==answer && got=="")bad.Add("the same question three times");
        // "Scrolled down." again and again is right. A longer sentence tires.
        if(answer.Split(' ').Length>3 && before.Count>1 && before[^1]==answer && before[^2]==answer)bad.Add("the same answer three times");
        return bad;
    }
}
