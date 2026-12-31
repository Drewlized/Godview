using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Find …", "copy …" and "type …" take the words behind them as they are: into the search box of the open page, onto the clipboard,
/// or to the cursor. The same words are said to people all day: "find me when you're done", "just copy everything I do", "then type in
/// your email address". Here is decided when the words behind the verb are really meant. If not, the request is read like any other.
/// </summary>
internal static class SaidLiterally
{
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    static bool Is(string s,string words)=>Regex.IsMatch(s.Replace('’','\''),words,Opt);
    static bool Remark(string said)=>Asked.Of(said)==Asked.Kind.Told;

    // Somebody is told where to look, or something is wanted that no shop or library page holds.
    const string People=@"\b(?:me|us|him|her|them|it|you|your|yours|yourself|my|mine|our|ours|his|their|someone|somebody|anyone|anybody|everyone|nobody|people|who|whom|whose|that|which|what|when|where|how|why|if|because|until|while|and|or|but|then|so|ones?|anything|something|nothing|everything)\b";
    const string Services=@"\b(?:ubers?|lyfts?|taxis?|cabs?|rides?|cleaners?|mechanics?|plumbers?|doctors?|dentists?|therapists?|lawyers?|restaurants?|cafes?|hotels?|motels?|bars?|pubs?|gas stations?|stations?|atms?|pharmac(?:y|ies)|stores?|shops?|supermarkets?|parking|places?|flights?|trains?|bus(?:es)?|tickets?|directions|route|way|phone|iphone|keys|wallet|glasses|remote|weather|news|time|date|answer|sum|podcasts?|jokes?|events?|jobs?|lists?|reminders?|alarms?|exchange|rates?|definition|meaning|capital|population|dice|coin|peace|love|happiness|courage|strength|comfort|joy|solution|excuse|reason|balance|help|seats?|truth|(?:happy )?medium|middle ground|compromise|common (?:ground|denominator)|opportunit(?:y|ies)|life)\b";
    const string Sometime=@"\b(?:tonight|today|tomorrow|yesterday|later|soon|now|near(?:by|est)?|close(?:st)?|around|local|latest|somewhere|anywhere|together|again|there)\b";

    /// <summary>May "find red shoes" go into the search box of the page in front, though nobody named that page?
    /// Only a short name of a thing. "Search for …" says more plainly that a search is wanted, so it may be longer.</summary>
    internal static bool ForThePage(string said,string term)
    {
        if(Asked.Of(said) is Asked.Kind.Told or Asked.Kind.Passed || Is(said,@",? (?:and|so|because|or) (?:i|you|we|he|she|they|it)(?:'\w+)?\b"))return false;
        if(Is(said,@"^(?:\W*(?:please|can you|could you|would you|just|okay|ok|now|then|and|so|hey|godview)\b)*\W*search\b"))return !Is(term,@"^(?:and|is|was|your|yourself|him|her|them|me|us)\b|\b(?:nearest|closest|near me|nearby|around here)\b");
        string t=Regex.Replace(term.Trim(),"^(?:the|a|an|some|any|all) ","",Opt);
        return !Is(said,@"\b(?:find|look for|look up) (?:me|us|him|her|them|you)\b") && !Is(t,People) && !Is(t,Services) && !Is(t,Sometime) && !Is(t,@"\b(?:to|from|of|on|at|by|about|like)\b") && t.Split(' ').Length<=5;
    }

    /// <summary>"Copy see you at nine" puts these words on the clipboard. "Copy everything I do" and "copy me" don't.</summary>
    internal static bool ToCopy(string said,string value)=>Is(said,@"\bcopy(?: to (?:the )?clipboard)?\s*[:,]") || Regex.IsMatch(value,"^[\"“].*[\"”]$") ||
        !Remark(said) && !Is(value,@"^(?:everything|anything|whatever|what|how|who|me|him|her|them|us|someone|somebody|everyone|people|off|from|like|and|or)\b") &&
        !(Is(value,@"^(?:my|your|his|her|their) ") && !Is(value,@"\b(?:is|are|was|were|will|has|have)\b|\d"));

    /// <summary>"Type I love your dress" writes these words. "Type in your email address" and "type whatever you like" tell somebody what to do.</summary>
    internal static bool ToType(string text)=>!Is(text,@"^(?:[12ab]|ab|one|two) (?:diabet\w+|errors?|personalit\w+|blood|people)\b|^in (?:your|my|his|her|their|the|a|an|this|that|what|whatever)\b(?! (?:morning|evening|afternoon|end|beginning|middle|meantime|future|past|case|event|name of|office|first|last|next)\b)|^(?:is|was|are|of)\b|^(?:the|these|those|some|a few) (?:words|text|letters|numbers)(?: (?:and|then|in|into|here|there)\b.*)?$|^(?:whatever|anything|something|as (?:fast|much|many|quickly|slowly))\b(?! (?:is|was|has|went|came|happened)\b)|^(?:your|his|her|their|the) (?:[\w-]+ ){0,2}(?:name|username|passwords?|passcode|e-?mail|address|login|details|pin|answers?)(?: (?:here|there|in|into|and|then|when|where|if|first|again|below|above|to|at)\b.*)?$");
}
