using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Typing at the cursor for "write hello", "type hello in the box" and "type hello and send".
/// Unclear means the words may name something to write, such as "write birthday wishes", so ask before typing them.
/// </summary>
internal sealed record TypeRequest(string Text,bool Send,bool Unclear=false)
{
    // Said as they are, and never the name of a text.
    const string Phrases=@"^(?:hello|hi|hey|yes|no|ok|okay|sure|thanks|thank you|please|sorry|bye|goodbye|good (?:morning|afternoon|evening|night|luck)|see you|happy (?:birthday|new year|holidays)|merry christmas|congratulations|test)\b(?!.*\b(?:wishes|card|text|speech|note|message|letter|poem|email|greetings?|cases?|plan|data|script|page)\b)";
    internal string Question=>$"Should I type “{Text}” exactly like that? If you want me to write it for you, say no, then “write me {Text}”.";
    // "Write a poem" and "write an email to Sam" ask for new text. Those words are not the text.
    const string Compose=@"^(?:a|an|the|me|my|us|our|your|his|her|some|something|anything|it|this|that|these|those|here|about|up|out|back|to|in|on|with|for|more|another|new|code|scripts?|poems?|poetry|haikus?|story|stories|essays?|letters?|e-?mails?|messages?|repl(?:y|ies)|responses?|summar(?:y|ies)|reports?|songs?|lyrics|reviews?|comments?|notes?|lists?|functions?|programs?|python|html|javascript|sql)\b|\b(?:about|describing|explaining|that (?:says|explains)|for me)\b";
    internal static TypeRequest? Read(string q)
    {
        if(Intent.IsDiscussion(q))return null;
        var m=Regex.Match(Actions.CommandText(q),@"(?i)^(?<verb>type|dictate|insert|write(?: down)?)(?<exact> this text| the following| here| this:)?[: ,]+(?<text>.{1,800})$");
        if(!m.Success)return null;
        string text=m.Groups["text"].Value.Trim();
        bool write=m.Groups["verb"].Value.StartsWith("write",System.StringComparison.OrdinalIgnoreCase),quoted=SpokenRepair.Unquote(text)!=text,send=false,placed=false;
        if(!quoted){
            var end=Regex.Match(text,@"(?i)[, ]+and (?:then )?(?:send(?: it| that)?|submit(?: it| that)?|(?:press|hit) (?:the )?(?:enter|return)(?: key)?)[.!]?$");
            if(end.Success){send=true;text=text[..end.Index].TrimEnd(' ',',');}
            // Only a place that means "where the cursor is". A named box such as the search box may be somewhere else.
            var place=Regex.Match(text,@"(?i) (?:in|into|on|inside) (?:the|this|my) (?:text )?(?:box|field|document|page|note|editor)[.!]?$");
            if(place.Success){placed=true;text=text[..place.Index].TrimEnd();}
        }
        // Everything else already has a route.
        if(!write && !send && !placed)return null;
        string words=SpokenRepair.Unquote(text);
        quoted|=words!=text;
        if(words.Length==0 || Regex.IsMatch(words,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]"))return null;
        if(!quoted && Regex.IsMatch(words,@"(?i)^(?:this|that|it|something|here)[.!]?$|\b(?:in|into|on) (?:the |this |my )?(?:\w+ ){0,2}(?:field|editor|box|document|notepad|browser|bar)\b|\band (?:then|click|send|press|submit|hit)\b"))return null;
        // "Then type in the address and hit enter" tells somebody what to do.
        if(!write && !quoted && !m.Groups["exact"].Success && !SaidLiterally.ToType(words))return null;
        if(write && !quoted && (words.Split(' ').Length>12 || Regex.IsMatch(words,"(?i)"+Compose)))return null;
        // "Write down", quotes and "here" say that these are the words themselves. A place doesn't.
        bool exact=m.Groups["verb"].Value.EndsWith("down",System.StringComparison.OrdinalIgnoreCase) || m.Groups["exact"].Success || quoted;
        return new(words,send,write && !exact && !Regex.IsMatch(words,"(?i)"+Phrases));
    }
}
