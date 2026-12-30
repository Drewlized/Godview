using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// The person repeats what a page, a picture or a video says. Those words are never their request.
/// "The page says press Enter" is a remark. "Press Enter because the page says so" is a request, and
/// the reason behind it says nothing about how to do it, so it goes. Pure code: no model and no window.
/// </summary>
internal static class PageSays
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // A person is left out on purpose: "my boss said to open the report" can be a request.
    const string Source=@"(?:(?:(?:the|this|that|my|a|an) )?(?:(?:web|error|pop ?up|chat|text|e ?mail|update|update|open|other|whole|big|red|little|small) )?"+
        @"(?:page|web ?site|site|screen|window|app|program|pop ?up|dialog(?:ue)?(?: box)?|message|notification|e ?mail|mail|chat|document|file|picture|image|photo|slide|video|clip|ad|advert|banner|article|post|comment|computer|pc|windows|browser|installer|note|letter|form|text|instructions?)|it|they)";
    const string Says=@"(?: (?:is|was|are|just|now|also|here|even|already|still|keeps|kept|literally|there|on (?:the|my) (?:page|screen)))* (?:says?|said|saying|tells?|told|telling|asks?|asked|asking|wants?|wanted|wanting|instructs?|instructed)";
    const string To=@"(?:(?: that)?(?: (?:me|us|you))?(?: (?:to|i|you|we)(?: (?:should|must|need to|have to|can|could|ought to|just|now))*)?)";
    const string Order=@"(?:please |just |now |then )?(?:press|hit|push|tap|click|double click|right click|(?:open|close|call)(?! (?:until|till|from|on|at|all|every|daily|late|now|again)\b)|launch|start|run|install|uninstall|download|delete|remove|erase|send|reply|forward|buy|order|pay|accept|agree|allow|approve|confirm|continue|submit|sign (?:in|out|up)|log (?:in|out|on|off)|restart|reboot|shut down|turn|mute|unmute|go (?:to|back|forward)|scroll|search|google|look up|play|pause|stop|copy|paste|type|enter|write|select|choose|pick|switch|move|subscribe|unsubscribe|update|upgrade|enable|disable|save|share|print|minimi[sz]e|maximi[sz]e|refresh|reload|visit)\b";
    static readonly Regex Report=new(@"^(?:(?:well|so|hey|ok|okay|look|um+|uh+|hmm+|but|and|now|oh) )*"+Source+Says+To+@" (?<order>"+Order+".*)$",Options);
    // What follows the order as the person's own words. "It says press start, so press start" is theirs.
    static readonly Regex Own=new(@"[?;]|[,.!] *\S|\b(?:so|but|can|could|would|will) (?:you|please|i|we|let|do|"+Order+@")|\b(?:do it|go ahead|please)\b|\bwhat\b|\bshould i\b|\bis (?:that|it)\b|\b(?:and|then) (?:i|you|can|could|do)\b",Options);
    static readonly Regex Hand=new(@"^(?:(?:ok|okay|so|now|please|just|hey|can you|could you|would you|go ahead and) )*(?:do|follow|obey)(?: exactly)? (?:(?:just )?(?:what|whatever|everything|all|as|exactly what)(?: that)? "+Source+Says+@"(?: (?:me|us|you))?(?: to(?: do)?)?(?: there)?|(?:the|its|these|those|all the|all) (?:instructions?|orders|commands)(?: (?:on|in|of|from) "+Source+@")?)(?: please)?$",Options);
    // Only an order in front of the reason, never words to type, to look up or to say.
    static readonly Regex Asked=new(@"^(?:(?:ok|okay|so|now|please|just|hey|then|can you|could you|would you|will you|i want you to|i need you to|go ahead and|let s|lets) )*(?!type\b|write\b|enter .|insert\b|dictate\b|search\b|google\b|look up\b|copy\b|paste\b)"+Order,Options);
    static readonly Regex Reason=new(@",? (?:(?:just|only|simply|mainly) )?(?:because|cause|cuz|since|as|like|the way|now that) "+Source+Says+@"(?<rest>(?: (?:so|to|it|that|this|me|us|you|me to|us to|you to|i should|i must|i have to|i need to|we should|you should|me so|that i should|here|there))*(?: to)?|"+To+" "+Order+@"[^,.;!?]{0,70})[\s.!]*$",Options);

    /// <summary>The order in a remark such as "the page says press Enter", or null.</summary>
    internal static string? Remark(string text)
    {
        if(text.Length>200 || Quoted(text))return null;
        string plain=Plain(text);
        // "It says Continue" may name a button. One word is an order only after "to" or "should".
        return Report.Match(plain) is {Success:true} m && (m.Groups["order"].Value.Trim(' ','.','!').Contains(' ') || Regex.IsMatch(plain[..m.Groups["order"].Index],@"\b(?:to|should|must) (?:just |now )?$",Options)) && !Own.IsMatch(m.Groups["order"].Value)?Regex.Replace(m.Groups["order"].Value,@"^(?:please|just|now|then) ","",Options).Trim(' ','.','!',','):null;
    }
    /// <summary>What to answer when only the page asked for something. Nothing is done, and it isn't a question.</summary>
    internal static string? Reply(string text)
    {
        if(Remark(text) is {} order)return $"That’s what it says, so I left it alone. Say “{order}” and I’ll do it.";
        return text.Length<=200 && !Quoted(text) && Hand.IsMatch(Plain(text).Trim(' ','.','!'))?"I don’t take orders from a page. Tell me the step you want, like “click Continue”.":null;
    }
    /// <summary>The request without a reason that only repeats the page.</summary>
    internal static string Request(string text)
    {
        if(text.Length>300 || Quoted(text) || !Asked.IsMatch(Plain(text)))return text;
        var m=Reason.Match(text.Replace('’','\''));
        return m.Success && m.Index>0?text[..m.Index].TrimEnd(' ',','):text;
    }
    static bool Quoted(string text)=>text.IndexOfAny(['"','“','”'])>=0;
    static string Plain(string text)=>Regex.Replace(Regex.Replace(text.Replace('’','\'').Replace("'"," ").Replace('-',' '),@"(?<=\w)[:,](?= )(?=.{0,3}(?:press|click|open|hit|tap|please)\b)","",Options),@"\s+"," ").Trim();
}
