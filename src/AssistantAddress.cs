using System.Text.RegularExpressions;
namespace DrewOrbit;

internal static class AssistantAddress {
    // Match a leading vocative only. Never search inside an argument.
    static readonly Regex Lead=new(@"^\s*(?:(?:hey|hi|hello|okay|ok|well|so|um|uh|please|actually)[,\s]+)*(?:god\s*view|(?:drew\s+)?orbit)(?:[,:!]\s*|\s+)(?<body>.+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex Request=new(@"^(?:(?:can|could|would|will|do|did)\s+you|are you|please|actually|just|let['’]s|i (?:need|want|would like) you to|i['’]d like you to|i['’]m back|i m back|do not|don['’]?t|never|no|stop|cancel|pause|continue|resume|wake up|stand ?by|go|start|switch|open|close|bring|show|find|click|select|press|tap|type|write|copy|paste|search|look up|play|scroll|read|explain|help|what|where|why|how|who|when|which|tell|draw|make|give|launch|move|mark|point|highlight|locate|take|turn|minimi[sz]e|maximi[sz]e|visit|rename|insert|dictate|unmute|increase|decrease|check|change|capture|save|hide|focus|drag|drop|zoom|next tab|previous tab|new tab|go ahead|time$|date$|enable|disable|activate|deactivate|restore|return|leave|enter|exit|undo|control|mute|lower|raise|set|volume|angry mode (?:on|off)|serious mode (?:on|off)|puedes|abre|por favor)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string Body(string raw){
        var m=Lead.Match(raw);
        if(!m.Success)return raw;
        string body=m.Groups["body"].Value;
        if(Regex.IsMatch(body,@"(?i)^(?:open world|open source|start menu|play button|search bar|control panel|help menu|volume slider|click sound)\b") &&
           Regex.IsMatch(body,@"(?i)\b(?:is|was|are|were|has|looks|can be|lets|works|seems|means)\b"))return raw;
        return Request.IsMatch(body)?body:raw;
    }
    internal static bool Discussion(string text)=>Regex.IsMatch(text,@"(?i)\bgod\s*view\b") &&
        Regex.IsMatch(text,@"(?i)^(?:god\s+view\b|godview\s+(?:is|was|has|lets|allows|means|shows|opens|makes|gives|in|of|on|from|can be)\b|(?:if|when|suppose|imagine|what if|what happens|what does|what is|i (?:said|heard|read|like|love|saw|was|think)|the|this|he|she|they|my|a|in|someone|we|it|explain|tell me about)\b)");
}
