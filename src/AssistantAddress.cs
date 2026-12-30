using System.Text.RegularExpressions;
namespace DrewOrbit;

internal static class AssistantAddress {
    // Match a leading vocative only. Never search inside an argument.
    // The careful reading writes its own name in many ways: "God View. Open Notepad", "God's view", "A God view what's on my screen".
    const RegexOptions Rules=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Before=@"^\s*(?:(?:hey|hi|hello|okay|ok|well|so|um|uh|please|actually|yo|alright|all right|a|e|ay|hay|tay)[,.!\s]+)*";
    const string After=@"(?:\s*[,:!.…]\s*|\s+)(?<body>.+)$";
    static readonly Regex Lead=new(Before+@"(?:god(?:['’]?s)?\s*view(?:s|ed)?|god\s*(?:gyu|vue|vew)|gods\s*view|(?:drew\s+)?orbit)"+After,Rules);
    // These are ordinary words too, so only a short, plain and harmless request may follow. "God, you close everything" stays talk.
    static readonly Regex Likely=new(Before+@"(?:god(?:['’]?s)?,?\s+(?:you|few)|(?:good|got|gut|guard|cod)\s*view)"+After,Rules);
    static readonly Regex Plain=new(@"^(?:(?:open|launch|scroll|minimi[sz]e|maximi[sz]e|unmute|pause|resume|search for|go to|switch to)\s+(?!.*\b(?:too|so|every|everything|always|never|not|wrong|like|when|because|before|after|and|is|are|was)\b)\S+(?:\s+\S+){0,4}|go back|pause|stop|cancel)\s*[.!?]*$",Rules);
    // Ways to begin when something didn't work the first time.
    static readonly Regex Impatient=new(@"^\s*(?:(?:hey|okay|ok|so|well|um|uh|oh|please|just|now|alright|all right)[,.!\s]+)*(?:come on(?:\s+(?:now|man|bro|dude))?|(?:oh )?my (?:god|gosh)|jesus(?: christ)?|yo|dude|bro|man|listen|i said(?!\W+(?:un)?mute\b)|i (?:asked|told) you to|(?:okay|ok|so|just|(?:can|could) you)[,\s]+like|(?:oh )?god(?=\W+(?:stop|cancel)\b))(?:\s*[,.!…]+\s*|\s+)(?<body>.+)$",Rules);
    static readonly Regex Statement=new(@"\b(?:is|are|was|were|has|looks?|works?|seems?|means?|sucks?)\b",Rules);
    static readonly Regex Request=new(@"^(?:(?:can|could|would|will|do|did)\s+you|are you|please|actually|just|let['’]s|i (?:need|want|would like) you to|i['’]d like you to|i['’]m back|i m back|do not|don['’]?t|never|no|stop|cancel|pause|continue|resume|wake up|stand ?by|go|start|switch|open|close|bring|show|find|click|select|press|tap|type|write|copy|paste|search|look up|play|scroll|read|explain|help|what|where|why|how|who|when|which|tell|draw|make|give|launch|move|mark|point|highlight|locate|take|turn|minimi[sz]e|maximi[sz]e|visit|rename|insert|dictate|unmute|increase|decrease|check|change|capture|save|hide|focus|drag|drop|zoom|next tab|previous tab|new tab|go ahead|time$|date$|enable|disable|activate|deactivate|restore|return|leave|enter|exit|undo|control|mute|lower|raise|set|volume|angry mode (?:on|off)|serious mode (?:on|off)|puedes|abre|por favor)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string Body(string raw){
        string text=raw;
        for(int i=0;i<4;i++){
            string next=Named(Begun(text));
            if(next==text)break;
            text=next;
        }
        return text;
    }
    static string Begun(string raw){
        var m=Impatient.Match(raw);
        if(!m.Success)return raw;
        string body=m.Groups["body"].Value;
        if(Impatient.IsMatch(body) || Lead.IsMatch(body))return body;
        if(!Request.IsMatch(body))return raw;
        // "Dude, turn signals are annoying" is talk. A question or something to look up may hold those words.
        return Statement.IsMatch(body) && !Regex.IsMatch(body,@"^(?:what|where|why|how|who|when|which|tell|explain|search|look up|type|write|say|can|could|would|will|do|did|are)\b",Rules)?raw:body;
    }
    static string Named(string raw){
        var likely=Likely.Match(raw);
        if(likely.Success)return Plain.IsMatch(likely.Groups["body"].Value)?likely.Groups["body"].Value:raw;
        var m=Lead.Match(raw);
        if(!m.Success)return raw;
        string body=m.Groups["body"].Value;
        if(Regex.IsMatch(body,@"(?i)^(?:open world|open source|start menu|play button|search bar|control panel|help menu|volume slider|click sound)\b") &&
           Regex.IsMatch(body,@"(?i)\b(?:is|was|are|were|has|looks|can be|lets|works|seems|means)\b"))return raw;
        if(Begun(body) is var rest && rest!=body)return rest;
        // Heard as "Godview scrolled down" and "Godview plays some music".
        body=Regex.Replace(body,@"^scroll(?:ed|s) (?=(?:up|down|left|right|a (?:little|bit))\b)","scroll ",Rules);
        body=Regex.Replace(body,@"^play(?:ed|s) (?=(?:some|my)\b)","play ",Rules);
        return Request.IsMatch(body)?body:raw;
    }
    internal static bool Discussion(string text)=>Regex.IsMatch(text,@"(?i)\bgod\s*view\b") &&
        Regex.IsMatch(text,@"(?i)^(?:god\s+view\b|godview\s+(?:is|was|has|lets|allows|means|shows|opens|makes|gives|in|of|on|from|can be)\b|(?:if|when|suppose|imagine|what if|what happens|what does|what is|i (?:said|heard|read|like|love|saw|was|think)|the|this|he|she|they|my|a|in|someone|we|it|explain|tell me about)\b)");
}
