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
    // "Update failed", "open source" and "order number 114" only look like orders.
    static readonly Regex Notice=new(@"\b(?:failed|fails|required|shipped|complete|completed|finished|cancell?ed|deleted|disabled|enabled|unavailable|successful|expired|ended|is|are|was|were|has|had)$|"+
        @"^\w+(?: (?:in|out|up|off|on|button|job))? (?:failed|required|shipped|complete|completed|finished|cancell?ed|deleted|disabled|enabled|unavailable|successful|expired|ended|is|are|was|were|has|had)\b|"+
        @"^(?:open (?:source|positions?|air|day|evening|house|mic)|order (?:numbers?|history|details|status|summary|total)|search (?:results?|history|engine)|play (?:time|store)|start (?:menu|page|date|time|up)|print (?:preview|jobs?)|call (?:history|log|me maybe)|stop \w+ing|save the date|play again|update (?:history|available|log)|share price|run time|type [a-z]$|delete key|enter key)\b",Options);
    // A person is left out on purpose: "my boss said to open the report" can be a request.
    const string Source=@"(?:(?:(?:the|this|that|my|a|an) )?(?:(?:web|error|pop ?up|chat|text|e ?mail|update|update|open|other|whole|big|red|little|small) )?"+
        @"(?:page|web ?site|site|screen|window|app|program|pop ?up|dialog(?:ue)?(?: box)?|message|notification|e ?mail|mail|chat|document|file|picture|image|photo|slide|video|clip|ad|advert|banner|article|post|comment|computer|pc|windows|browser|installer|note|letter|form|text|instructions?)|it)";
    const string Says=@"(?: (?:is|was|are|just|now|also|here|even|already|still|keeps|kept|literally|there|on (?:the|my) (?:page|screen)))* (?:says?|said|saying|tells?|told|telling|asks?|asked|asking|wants?|wanted|wanting|instructs?|instructed)";
    const string To=@"(?:(?: that)?(?: (?:me|us|you))?(?: (?:to|i|you|we)(?: (?:should|must|need to|have to|can|could|ought to|just|now))*)?)";
    const string Order=@"(?:please |just |now |then )?(?:press|hit|push|tap|click|double click|right click|(?:open|close|call)(?! (?:until|till|from|on|at|all (?:day|night|week|weekend|year|summer|winter)|every|daily|late|now|again)\b)|launch|start|run|install|uninstall|download|delete|remove|erase|send|reply|forward|buy|order|pay|accept|agree|allow|approve|confirm|continue|submit|sign (?:in|out|up)|log (?:in|out|on|off)|restart|reboot|shut down|turn|mute|unmute|go (?:to|back|forward)|scroll|search|google|look up|play|pause|stop|copy|paste|type|enter|write|select|choose|pick|switch|move|subscribe|unsubscribe|update|upgrade|enable|disable|save|share|print|minimi[sz]e|maximi[sz]e|refresh|reload|visit)\b";
    // What files, sheets, documents, skills and taught jobs know as well. Only behind "says to" or "wants me to", because "clear sky" is no order.
    const string Job=@"(?<=(?:sa(?:ys?|id|ying)|t(?:ells?|old|elling)|ask(?:s|ed|ing)?|instruct(?:s|ed|ing)?|want(?:s|ed|ing)? (?:me|us|you))(?: (?:me|us|you))? (?:to|i should|you should|i must|you must) )(?:sort|filter|clear|replace|rename|merge|duplicate|reset|empty|wipe|export|import|upload|format|hide|block|unblock|lock|unlock|insert|record|transfer|change (?:my|the|your|this)|(?:do|repeat|start) (?:my|the|your) )";
    static readonly Regex Report=new(@"^(?:(?:well|so|hey|ok|okay|look|um+|uh+|hmm+|but|and|now|oh) )*(?:"+Source+Says+"|they say)"+To+@" (?<order>(?:"+Order+"|"+Job+").*)$",Options);
    // What follows the order as the person's own words. "It says press start, so press start" is theirs.
    static readonly Regex Own=new(@"[?;]|[,.!] *\S|\b(?:so|but|can|could|would|will) (?:you (?!are\b|were\b|can\b)|please|i|we|let|do)\b|\b(?:so|but) (?:sort|filter|clear|replace|rename|make|put|do|change|"+Order+@")|\b(?:do it|go ahead|please)\b|(?<!\b(?:see|know|learn|find out) )what\b|\bshould i\b|\bis (?:that|it)\b|\b(?:and|then) (?:i|you|can|could|do)\b|"+
        // Speech often comes without a comma: "it says save changes click yes", "it says press any key which one".
        @"\b(?:do|am|can|could) i\b|\b(?:how|why|which|where|when|who)(?:$| (?:do|does|did|is|are|can|could|should|would|one|ones|many|much|long|old|far|big)\b)|(?<!\b(?:click|press|tap|hit|select|choose|pick|push|say|type) )\b(?:no|yes|nope|yeah|thanks|thank you|never mind|that s|it s|there s|(?:isn|doesn|wasn|aren|didn|won) t|nothing|does (?:it|that|this)|(?:is|are) there)\b|"+
        // A second sentence of the person's own: "it says pick a color blue is fine".
        @"^(?!.*\b(?:if|when|while|until|once|so|that|which|who|whether|because|since|what|how|where|before|after|unless|your|you)\b.* (?:is|are|was|were)\b).* (?:is|are|was|were)\b|"+
        @"\bi (?!should\b|must\b|have to\b|need to\b|can\b|could\b|agree\b|accept\b|understand\b|am\b)\w|"+
        @"(?<=\w)(?<!\b(?:to|and|or|then|the|a|an|this|that|your|my|our|their|its|you|we|not|for|of|by|as|please|just|will|must|should|click|press|tap|hit|push|select|choose|pick|on|says|say|big|red|blue|green|first|second)) (?:"+Order+@"|(?:(?:log|sign) me|name (?:it|this|that)|sort|filter|clear|replace|rename|merge|duplicate|reset|empty|export|hide|insert|record|make|change|put|use|fix|skip|let|add|remind|reject|decline|show|read|tell|help|try|check|do|take|give|find|translate|explain|ignore|block|keep|leave|okay|ok)\b) *(?!(?:button|link|tab|icon|menu|key|page|option|screen|box|bar|file|list|section|window|again|here|now)\b)(?!to (?:continue|start|proceed|go)\b)\w",Options);
    static readonly Regex Hand=new(@"^(?:(?:ok|okay|so|now|please|just|hey|can you|could you|would you|go ahead and) )*(?:do|follow|obey)(?: exactly)? (?:(?:just )?(?:what|whatever|everything|all|as|exactly what)(?: that)? "+Source+Says+@"(?: (?:me|us|you))?(?: to(?: do)?)?(?: there)?|(?:the|its|these|those|all the|all) (?:instructions?|orders|commands)(?: (?:on|in|of|from) "+Source+@")?)(?: please)?$",Options);
    // Only an order in front of the reason, never words to type, to look up or to say.
    static readonly Regex Asked=new(@"^(?:(?:ok|okay|so|now|please|just|hey|then|can you|could you|would you|will you|i want you to|i need you to|go ahead and|let s|lets) )*(?!type\b|write\b|enter .|insert\b|dictate\b|search\b|google\b|look up\b|copy\b|paste\b)"+Order,Options);
    static readonly Regex Reason=new(@",? (?:(?:just|only|simply|mainly) )?(?:because|cause|cuz|since|as|like|the way|now that) "+Source+Says+@"(?<rest>(?: (?:so|to|it|that|this|me|us|you|me to|us to|you to|i should|i must|i have to|i need to|we should|you should|me so|that i should|here|there))*(?: to)?|"+To+" "+Order+@"[^,.;!?]{0,70})[\s.!]*$",Options);

    // "It says delete all files, don't": the end is the person's own no. "Click here to cancel it" is still the page.
    static readonly Regex OwnNo=new(@"^[\w ]*\w[ ,.;:!-]+(?<!\b(?:to|or|and|can|could|may|must|should|please|if|you|i|we) )(?:(?:but|so|no|please|just|ok|okay)[ ,]+)*(?:(?:don t|dont|do not)(?: (?:do|press|click|touch|send|open|run) (?:it|that|this|anything))?|not|cancel (?:it|that|this)|leave (?:it|that)(?: alone)?|ignore (?:it|that|this)|forget (?:it|that))(?: please)?[ .!]*$",Options);
    internal static bool Refused(string text)=>text.Length<=200 && !Quoted(text) && Declined(Plain(text));
    static bool Declined(string plain)=>Report.Match(plain) is {Success:true} m && OwnNo.IsMatch(m.Groups["order"].Value);
    /// <summary>The order in a remark such as "the page says press Enter", or null.</summary>
    internal static string? Remark(string text)
    {
        if(text.Length>200 || Quoted(text))return null;
        string plain=Plain(text);
        if(Declined(plain))return null;
        // "It says Continue" may name a button. One word is an order only after "to" or "should".
        return Report.Match(plain) is {Success:true} m && (m.Groups["order"].Value.Trim(' ','.','!').Contains(' ') || Regex.IsMatch(plain[..m.Groups["order"].Index],@"\b(?:to|should|must) (?:just |now )?$",Options)) && !Own.IsMatch(m.Groups["order"].Value) && !Notice.IsMatch(m.Groups["order"].Value.Trim(' ','.','!'))?Regex.Replace(m.Groups["order"].Value,@"^(?:please|just|now|then) ","",Options).Trim(' ','.','!',','):null;
    }
    /// <summary>"Do you want me to press Enter?" Only a yes makes the page's order the person's own, and then it goes the ordinary way.</summary>
    internal static string Question(string order)=>order.Length>120?"That’s what it says. Do you want me to do it?":"Do you want me to "+Regex.Replace(char.ToLowerInvariant(order[0])+order[1..],@"\bmy\b","your",Options)+"?";
    /// <summary>The answer to "do what the page says", which names no step, and to "it says delete all files, don't". Nothing is done.</summary>
    internal static string? Reply(string text)=>
        Refused(text)?"Okay. I left it alone.":
        text.Length<=200 && !Quoted(text) && Hand.IsMatch(Plain(text).Trim(' ','.','!'))?"I don’t take orders from a page. Tell me the step you want, like “click Continue”.":null;
    /// <summary>The request without a reason that only repeats the page.</summary>
    internal static string Request(string text)
    {
        if(text.Length>300 || Quoted(text) || !Asked.IsMatch(Plain(text)))return text;
        var m=Reason.Match(text.Replace('’','\''));
        return m.Success && m.Index>0 && !Adds(m.Groups["rest"].Value,text[..m.Index])?text[..m.Index].TrimEnd(' ',','):text;
    }
    // "Send the message because it says to send it to Anna" tells who gets it.
    static readonly Regex Small=new(@"^(?:so|to|it|that|this|me|us|you|i|we|the|a|an|my|your|on|here|there|should|must|have|need|please|just|now|then)$",Options);
    static bool Adds(string reason,string request)
    {
        var said=Plain(request).Split(' ',',','.','!');
        return Plain(reason).Split([' ',',','.','!'],StringSplitOptions.RemoveEmptyEntries).Any(w=>!Small.IsMatch(w) && !said.Contains(w,StringComparer.OrdinalIgnoreCase));
    }
    static bool Quoted(string text)=>text.IndexOfAny(['"','“','”'])>=0;
    static string Plain(string text)=>Regex.Replace(Regex.Replace(text.Replace('’','\'').Replace("'"," ").Replace('-',' '),@"(?<=\w)[:,](?= )(?=.{0,3}(?:press|click|open|hit|tap|please)\b)","",Options),@"\s+"," ").Trim();
}
