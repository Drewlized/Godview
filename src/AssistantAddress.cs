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
    static readonly Regex Likely=new(Before+@"(?:god(?:['’]?s)?,?\s+(?:you|few)|(?:good|got|gone|gut|guard|gard|cod|card|cart|bot|bod|pod|go on)\s*views?|balvieu|pardieu|gaudi)"+After,Rules);
    // "Got you open Notepad" and "Card you open Notepad". These begin ordinary sentences, so what follows must also be a bare target.
    static readonly Regex Faint=new(Before+@"(?:got|gone|gut|guard|gard|cod|card)\s+(?:you|few)"+After,Rules);
    static readonly Regex Loose=new(@"\b(?:it|its|them|me|him|her|us|my|your|yours|our|their|for|with|at|to|from|of|in|by|if|as|can|gets?|got|door|doors|box|often|again|late|first|yesterday|today|tomorrow|tonight|\w+ly)\b",Rules);
    // The readers often add an ending to the verb after the name: "God View switched to Chrome", "Guard View paused the video", "God view go backs".
    static readonly Regex Ending=new(@"^(?:(?<verb>open|launch|switch|scroll|search|pause|resume|minimi[sz]e|maximi[sz]e)(?:e?s|e?d)(?=\s)|(?<verb>go back)s(?=\W*$))",Rules);
    static readonly Regex Report=new(@"\b(?:it|its|them|me|him|her|us|yesterday|today|again|up|at|late|first|fast|faster|slow|slower|fine|well|when|if|while|with|by|from|\w+ly)\b",Rules);
    static string Unended(string body){
        body=Regex.Replace(body,@"^(open (?:a |another )?new tab)s(?=\W*$)","$1",Rules);
        string plain=Ending.Replace(body,"${verb}");
        return plain!=body && Plain.IsMatch(plain) && !Report.IsMatch(plain)?plain:body;
    }
    static readonly Regex Plain=new(@"^(?:(?:open|launch|scroll|minimi[sz]e|maximi[sz]e|unmute|pause|resume|search for|go to|switch to)\s+(?!.*\b(?:too|so|every|everything|always|never|not|wrong|like|when|because|before|after|and|is|are|was|all (?:day|night|the time))\b)\S+(?:\s+\S+){0,4}|go back|pause|stop|cancel)\s*[.!?]*$",Rules);
    // Ways to begin when something didn't work the first time.
    static readonly Regex Impatient=new(@"^\s*(?:(?:hey|okay|ok|so|well|um|uh|oh|please|just|now|alright|all right)[,.!\s]+)*(?:come on(?:\s+(?:now|man|bro|dude))?|(?:oh )?my (?:god|gosh)|jesus(?: christ)?|yo|dude|bro|man|listen|i said(?!\W+(?:un)?mute\b)|i (?:asked|told) you to|(?:okay|ok|so|just|(?:can|could) you)[,\s]+like|(?:oh )?god(?=\W+(?:stop|cancel)\b))(?:\s*[,.!…]+\s*|\s+)(?<body>.+)$",Rules);
    static readonly Regex Statement=new(@"\b(?:is|are|was|were|has|looks?|works?|seems?|means?|sucks?)\b",Rules);
    static readonly Regex Request=new(@"^(?:(?:can|could|would|will|do|did)\s+you|are you|please|actually|just|let['’]s|i (?:need|want|would like) you to|i['’]d like you to|i['’]m back|i m back|do not|don['’]?t|never|no|stop|cancel|pause|continue|resume|wake up|stand ?by|go|start|switch|open|close|bring|show|find|click|select|press|tap|type|write|copy|paste|search|look up|play|scroll|read|explain|help|what|where|why|how|who|when|which|tell|draw|make|give|launch|move|mark|point|highlight|locate|take|turn|minimi[sz]e|maximi[sz]e|visit|rename|insert|dictate|unmute|increase|decrease|check|change|capture|save|hide|focus|drag|drop|zoom|next tab|previous tab|new tab|go ahead|time$|date$|enable|disable|activate|deactivate|restore|return|leave|enter|exit|undo|control|mute|lower|raise|set|volume|angry mode (?:on|off)|serious mode (?:on|off)|puedes|abre|por favor)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>True when the words speak to GODVIEW by name, at the start or the end.</summary>
    internal static bool SaysName(string raw)=>!Discussion(raw) &&
        (Lead.IsMatch(raw) || Regex.IsMatch(raw,Before+@"god(?:['’]?s)?\s*view(?:s|ed)?\s*[.,!?]*\s*$|[,.!?]\s*god\s*view\s*[.!?]*\s*$",Rules));
    internal static string Body(string raw){
        string text=raw;
        for(int i=0;i<4;i++){
            string next=NameBody(Begun(text));
            if(next==text)break;
            text=next;
        }
        // The one place where Spanish becomes the words that all other rules read.
        return SpokenSpanish.Read(text);
    }
    static string Begun(string raw){
        var m=Impatient.Match(raw);
        if(!m.Success)return raw;
        string body=m.Groups["body"].Value;
        if(Impatient.IsMatch(body) || Lead.IsMatch(body))return body;
        // "Oh my god, stop, you closed everything" is a stop. The rest is talk.
        if(Regex.IsMatch(body,@"^(?:stop|cancel)(?: (?:it|that))?\s*[,.!…]",Rules))return "stop";
        if(!Request.IsMatch(body) || Complaint(body))return raw;
        // "Dude, turn signals are annoying" is talk. A question or something to look up may hold those words.
        return Statement.IsMatch(body) && !Regex.IsMatch(body,@"^(?:what|where|why|how|who|when|which|tell|explain|search|look up|type|write|say|can|could|would|will|do|did|are)\b",Rules)?raw:body;
    }
    // "I told you to close it and you closed everything" tells what went wrong. It asks for nothing.
    static readonly Regex Politely=new(@"\b(?:(?:can|could|would|will|did|do|are|if|want|need|like|thank|what|where|as|that) you\b(?: (?:can|could|want|need|see|like|think|have|know))?)",Rules);
    static bool Complaint(string body)=>
        Regex.IsMatch(Politely.Replace(body," "),@"\byou(?:['’](?:re|ve|d))?\b|\b(?:it|that|this|nothing|everything) (?:did|does|is|was|went|just|never|still|keeps?|kept|happen(?:s|ed)|work(?:s|ed)|opened|closed|broke)\b|\b(?:did|does|do|was|is|wo|ca|has)n['’]?t\b(?<!^don['’]?t)|\bdid (?:nothing|not)\b|\b(?:yesterday|earlier|last time|before that|(?:minutes?|hours?|days?) ago|(?:two|three|four|five|ten|many|several|\d+) times)\b",Rules);
    /// <summary>Begins the way requests begin. The text is already without a name or a lead-in.</summary>
    internal static bool Asks(string request)=>!Complaint(request) && !Regex.IsMatch(request,@"^(?:no|never|don['’]?t|do not)\b",Rules) &&
        (Request.IsMatch(request) || More.IsMatch(request));
    static readonly Regex More=new(@"^(?:refresh|reload|next|previous|skip|rewind|fast forward|forward|back|replay|repeat|restart|lock|sleep|unplug|remind|add|delete|remove|download|install|uninstall|empty|quit|kill|shut|dim|brighten|google|describe|summari[sz]e|translate|remember|forget|count|compare|fix|run|use|watch|wait|put|get|send|pull|fill|submit|compose|reply|louder|quieter|full ?screen|scroll|page (?:up|down)|call|email|create|new|sort|select|pin|unpin|join|connect|disconnect|is|are|does|did|do)\b",Rules);
    internal static bool Named(string raw)=>NameBody(raw)!=raw;
    static string NameBody(string raw){
        var likely=Likely.Match(raw);
        if(likely.Success)return Unended(likely.Groups["body"].Value) is var asked && Plain.IsMatch(asked)?asked:raw;
        var faint=Faint.Match(raw);
        if(faint.Success)return Unended(faint.Groups["body"].Value) is var bare && Plain.IsMatch(bare) && !Loose.IsMatch(Regex.Replace(bare,@"^(?:search for|go to|switch to)\s","",Rules))?bare:raw;
        var m=Lead.Match(raw);
        if(!m.Success)return raw;
        string body=m.Groups["body"].Value;
        if(Regex.IsMatch(body,@"(?i)^(?:open world|open source|start menu|play button|search bar|control panel|help menu|volume slider|click sound)\b") &&
           Regex.IsMatch(body,@"(?i)\b(?:is|was|are|were|has|looks|can be|lets|works|seems|means)\b"))return raw;
        if(Begun(body) is var rest && rest!=body)return rest;
        // Heard as "Godview scrolled down" and "Godview plays some music".
        body=Regex.Replace(body,@"^scroll(?:ed|s) (?=(?:up|down|left|right|a (?:little|bit))\b)","scroll ",Rules);
        body=Regex.Replace(body,@"^play(?:ed|s) (?=(?:some|my)\b)","play ",Rules);
        body=Unended(body);
        return Request.IsMatch(body)?body:raw;
    }
    internal static bool Discussion(string text)=>Regex.IsMatch(text,@"(?i)\bgod\s*view\b") &&
        Regex.IsMatch(text,@"(?i)^(?:god\s+view\b|godview\s+(?:is|was|has|lets|allows|means|shows|opens|makes|gives|in|of|on|from|can be)\b|(?:if|when|suppose|imagine|what if|what happens|what does|what is|i (?:said|heard|read|like|love|saw|was|think)|the|this|he|she|they|my|a|in|someone|we|it|explain|tell me about)\b)");
}
