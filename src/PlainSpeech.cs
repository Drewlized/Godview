using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace DrewOrbit;

// People talk around a request: "I'm bored, so, uh, go to, go to YouTube, man". The fixed rules only know the
// request itself. This finds it, and only when what is left is a complete, harmless request that they know.
// Everything else stays as it was said. Dictated and quoted text is never touched, and neither is a sentence
// that says not to, reports someone else's words, asks something, or puts it off until later.
internal static class PlainSpeech{
    const RegexOptions Opt=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Is(string s,string p)=>Regex.IsMatch(s,p,Opt);
    static string Swap(string s,string p,string to)=>Regex.Replace(s,p,to,Opt);
    static string Ends(string s)=>s.Trim(' ',',','.','!','?',';',':','\u2026','\u2014','\u2013','-');
    static string[] Words(string s)=>Swap(s.ToLowerInvariant(),@"[^\p{L}\p{N}'%]+"," ").Split(' ',StringSplitOptions.RemoveEmptyEntries);

    /// <param name="name">The exact name of an app or website the rules can open, or null.</param>
    /// <returns>The requests to run, in order, or null to leave the words as they are.</returns>
    internal static string[]? Read(string said,Func<string,string?> name){
        string text=said.Trim().Replace('\u2019','\'');
        if(text.Length is 0 or >300 || text.IndexOfAny(['"','\u201c','\u201d','\r','\n','\0'])>=0)return null;
        if(Content(text))return null;
        text=Restart(text,name);
        if(Whole(text,name) is {} whole)return Changed(whole,said);
        if(Chain(text,name) is {} chain)return chain;
        if(Around(text,name) is {} inside)return [inside];
        return Changed(null,said,text);
    }
    // Talk that asks nothing of the computer. It still gets an answer, but no model may turn it into an action.
    const string Thing=@"(?:front |back |car |bathroom |bedroom |garage )?(?:door|doors|oven|stove|fridge|freezer|garage|gate|curtains?|blinds|faucet|sink|remote|dishes|trash|ketchup|salt|eyes|mouth|book|hand|hands|jacket|shoes)";
    static readonly Regex Remarks=new("^(?:"+Filler+@"[\s,.!?]+)*(?:"+
        @"(?:(?:can|could|would|will) you )?(?:please )?(?:open|close|shut|lock|turn (?:on|off)|pass(?: me)?|hand(?: me)?|grab|bring me|give me|hold) (?:the|your|my|that|this|his|her) "+Thing+@"\b(?: (?:for me|please|now|real quick))*(?:[,.!?].*| and say .*)?$|"+
        @"(?:tell|ask) (?:him|her|them|mom|dad|everyone)\b.*$|go (?:back )?to (?:your|his|her) (?:room|bed)\b.*$|hey \w+, (?:come|look|check this|guess)\b.*$|"+
        @"i (?:really |just |kind of )?(?:love|hate|like) (?:how|it when|when|that)\b.*$|(?:i|we|he|she|they) might\b.*$|you already (?:opened|closed|did|said|told|muted|played|searched)\b.*$|"+
        @"(?:that|this) was (?:a |an |so |really )?(?:nice|good|great|funny|cool|weird|fast|slow|crazy|awesome)\b.*$|in the (?:video|song|movie|show|game|tutorial|book),? (?:he|she|they|it)\b.*$|"+
        @"(?:no[, ]+)*i(?:'m not| wasn't| was not| am not| was| am|'m) (?:talking|speaking) (?:to|with)\b.*$|not now\b.*$|(?:thank you|thanks|perfect|great)[,. ]+that's (?:all|it|everything)$|"+
        @"the (?:volume|sound|brightness|screen) is (?:perfect|fine|good|great|okay|ok|just right)\b.*$|(?!(?:the |my )?(?:mouse|pointer|cursor|video|text|screen|sound|volume)\b)(?:my |the )?\w+ is (?:so|really|pretty|super) (?:slow|fast|annoying|cool|good|nice|weird|funny|crazy)(?: (?:today|lately|now|right now))?$|"+
        @"the (?:word|phrase|line) (?:is|was)\b.*$|(?=\S+[,. ]+\S)(?:(?:uh[- ]huh|mm[- ]?hmm|yeah|yep|yes|okay|ok|right|sure|haha+|cool|nice)[,. ]*)+$)",Opt);
    // A stop inside a remark is still a stop: "I hate that, no, stop".
    internal static bool Remark(string text)=>text.Length<300 && !Is(text,@"\b(?:stop|cancel|never ?mind|forget (?:it|that)|hold on|hang on|scratch that|no,? wait|wait,? no|quit it|abort)\b") && text.IndexOfAny(['"','\u201c'])<0 && Remarks.IsMatch(Ends(text.Replace('\u2019','\''))) && !Followed(text.Replace('\u2019','\''));
    // "Not now, open Chrome" and "this was nice, no, forget about it" go on after the remark. What someone else says does not.
    const string Act=@"(?:(?:(?:left|right|double)[- ]?)?click|press|tap|hit|copy|cut|paste|sort|filter|delete|remove|erase|scroll|undo|redo|save|submit|send|print|close|minimi[sz]e|maximi[sz]e|open|launch|select|highlight|drag|move|rename|type|fix|correct (?:it|that|this|the)|switch|go (?:back|ahead|to|forward|on)|next(?= (?:page|tab|one|slide|song|video|track|window)\b|$)|do (?:it|that|this)|try|refresh|reload|download|install|zoom|turn|(?:un)?mute|pause|play|resume|search|google|start|put|add|change|replace|make (?:it|that|this)|write(?=.* (?:in|into|on|here)\b))\b";
    static readonly Regex Later=new(@"[,.!?;:]\s*(?:(?:"+Filler+@"|no|and|but)[\s,]+)*"+Act,Opt);
    static readonly Regex Reported=new(@"^(?:"+Filler+@"[\s,.!?]+)*(?:(?:tell|ask) |hey |go (?:back )?to |in the |the (?:word|phrase|line) |(?:i|we|he|she|they) might\b|(?:no[, ]+)*i(?:'m| am| was).* (?:talking|speaking) )",Opt);
    static bool Followed(string text)=>Is(text,@"[,.!?;:]\s*(?:no[, ]+)?(?:(?:quit|pause)(?: (?:it|that|this))?|(?<=no[, ]+)not (?:that|this)(?: one)?|forget about (?:it|that|this))[\s.!?]*$") || Later.IsMatch(text) && !Reported.IsMatch(text);

    static string[]? Changed(string? found,string said,string text="")=>found!=null?
        Ends(found).Equals(Ends(said),StringComparison.OrdinalIgnoreCase)?null:[found]:null;
    static bool Content(string text)=>Is(Core(text),@"^(?:type|dictate|insert|write(?! (?:something|stuff|some things)\b)|copy|rename|say|send|reply|text|message|email|note)\b");
    static bool Dictates(string text)=>Is(text,@"^(?:type|dictate|insert|write|copy|rename|say|send|reply|answer|remind|tell|message|text|email|note)\b");

    // ---- Words around a request ----------------------------------------------------------
    const string Filler=@"(?:um+|uh+|er+m*|hmm+|mm+|okay|ok|alright|all right|right|so|like|well|yeah|yep|yo|hey|hi|dude|bro|man|bruh|girl|guys|basically|literally|honestly|anyway|anyways|now|then|please|just|maybe|cool|you know what|you know|come on|look(?=,)|listen(?=,)|let's see|let me see(?=,)|oh|i mean|i guess|go ahead and|for real|real quick)";
    const string Ask=@"(?:(?:can|could|would|will) (?:you|we|u)(?: guys)?(?: maybe)?|i(?:'m| am) (?:gonna|going to) need you to|i (?:just |really )?(?:want|need|would like|wanna have|have to have) you to|i'd (?:really )?(?:like|love|appreciate it if) you (?:to|could|would)|(?:it would|it'd) be (?:great|nice|good|cool|awesome) if you (?:could|would)|(?:what|the thing|all) i (?:want|need)(?: (?:you to do|from you))?(?: right now)? is(?: for you to)?|(?:i think |maybe )?(?:you|we) (?:should|can|could|may)(?: (?:probably|maybe|now))?|let's|let us|do me a favou?r and|if you (?:can|could|don't mind)|(?:when|whenever) you(?:'re| are) (?:ready|done|free)|(?:when|whenever|if) you (?:get|have) (?:a|the) (?:chance|second|sec|minute|moment|time)|i (?:want|need|have) to|i wanna|i gotta|time to)";
    const string Tail=@"(?:please|thanks?(?: (?:you|a lot|so much))*(?: very much)?|and thank you|real quick|really quick|quickly|right now|now|already|for me|for a (?:second|sec|minute|bit)|man|bro|dude|bruh|buddy|i guess|i think|if you can|if you could|if that's (?:okay|ok|fine|possible)|or (?:something|whatever)|you know|okay|ok|yeah|again|too|then|will you|would you|could you|can you)";
    static string Core(string text){
        string s=Ends(text);
        for(int i=0;i<12;i++){
            string next=Ends(Swap(Swap(s,"^(?:"+Filler+@")(?=[\s,.!?;:\u2026-]|$)[\s,.!?;:\u2026-]*(?=\S)",""),"^"+Ask+@"(?=[\s,])[\s,]+(?=\S)",""));
            if(next==s)break;s=next;
        }
        for(int i=0;i<6;i++){
            // "Google how to say please" and "search for thank you" end with what is looked for.
            string next=Ends(Swap(s,@"(?<=\S)(?<!\b(?:for|say|says|saying|mean|means|spell|called|word|about))[\s,]+"+Tail+"$",""));
            if(next==s || next.Length==0)break;s=next;
        }
        // Hesitations inside the request.
        s=Swap(s,@"(?<=\w)\s*,?\s+(?:um+|uh+|erm+|hmm+)\b[,.]?(?=\s)","");
        s=Swap(s,@"(?<=\b(?:to|at|for|a|the|on|from|in)),? like,?(?= )(?! an? \w+$)","");
        return Swap(s,@"\s+"," ");
    }

    // ---- The requests that the fixed rules know --------------------------------------------
    const string Ordinal=@"first|second|third|fourth|forth|fifth|sixth|seventh|eighth|ninth|tenth|last|next|previous|\d{1,2}(?:st|nd|rd|th)";
    const string Count=@"one|two|three|four|five|six|seven|eight|nine|ten|\d{1,2}";
    const string Number=@"\d{1,3}|zero|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|(?:twenty|thirty|forty|fourty|for tea|fifty|sixty|seventy|eighty|ninety)(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?|(?:a |one )?hundred";
    const string Little=@"(?: (?:a (?:little|tiny|bit|lot)(?: (?:bit|more))?|some more|some|more|slightly|a couple of times))?";
    const string Site=@"(?<site>you ?tube|google|the (?:web|internet)|wikipedia)";
    const string Search=@"(?:search|searched|such|serge|surge)";

    // The whole request in the rules' own words, or null when it is anything else.
    // "We should close this tab" and "you could press enter" think aloud. Opening something then is harmless. These are not.
    static readonly Regex Musing=new(@"\b(?:we (?:should|could|can|may|might|ought to|have to|need to)|(?<!\bif )you (?:should|could|might)|i (?:have|need|ought) to|i gotta|i should|time to|(?:now|then|so|and),? you can|you can (?:now|just|then|simply))\b",Opt);
    internal static string? Whole(string text,Func<string,string?> name)=>Request(text,name) is {} found && !(Careful.IsMatch(found) && Musing.IsMatch(text))?found:null;
    static string? Request(string text,Func<string,string?> name){
        string raw=Swap(Core(text),@"\b(?:no|know) pad$","notepad"),s=Ends(raw).ToLowerInvariant();
        if(s.Length==0 || Is(s,@"\b(?:don't|do not|never|not|no|didn't|won't|without|instead)\b") && !Lookup(s))return null;
        if(text.TrimEnd().EndsWith('?') && !Is(text,@"\b(?:can|could|would|will) (?:you|we|u)\b|\bplease\b"))return null;
        if(Find(raw) is {} find)return find;
        if(Lookup(s))return null;
        Match m;
        Match Try(string p)=>m=Regex.Match(s,"^(?:"+p+")$",Opt);
        if(Try(@"(?:go|switch|jump|move|skip|change|get|take me|bring me)(?: (?:back|over))? (?:to|too) (?:the )?(?<n>"+Ordinal+@") (?:tab|tap|top|tabs)").Success)return "go to the "+m.Groups["n"].Value.Replace("forth","fourth")+" tab";
        if(Try(@"(?:go|switch|jump|move|get|take me) (?:to|too) (?:tab|tap)(?: number)? (?<n>"+Count+")").Success)return "go to tab "+m.Groups["n"].Value;
        if(Try(@"(?:open|opened|opening|make|create|give me|start|get me)(?: up)? (?:a |another )?(?:new|knew) (?:tab|tap)").Success)return "open a new tab";
        if(Try(@"(?:close|clothes) (?:this|these|the) (?:tab|tap)").Success)return "close this tab";
        if(Try(@"(?:scroll|scrolled|stroll|scrawl|school) (?<all>all the way )?(?:back )?(?<way>down|dawn|town|up|op)(?: (?:the|this) page)?"+Little).Success){
            string way=m.Groups["way"].Value is "up" or "op"?"up":"down";
            if(m.Groups["all"].Success)return "scroll all the way "+way;
            return "scroll "+way+(Is(s," (?:a (?:little|tiny|bit)|slightly)")?" a little":"");
        }
        const string sound=@"(?:it|that|this|the (?:volume|volumes|sound|audio|music)|volume)";
        if(Try("(?:turn|turned|crank|bring|put) "+sound+@" (?:back )?(?<way>up|app|down|dawn)"+Little+@"|(?:turn|turned|crank|bring) (?<way>up|down) (?:the )?(?:volume|sound|audio|music)"+Little+@"|(?:the )?volume (?<way>up|down)").Success)
            return "turn the volume "+(m.Groups["way"].Value is "up" or "app"?"up":"down");
        if(Try(@"(?:make|play) (?:it|that|the (?:music|sound)) (?:a (?:little|bit) (?:bit )?)?(?<way>louder|quieter|softer)").Success)return "turn the volume "+(m.Groups["way"].Value=="louder"?"up":"down");
        if(Try(@"(?:set|said|put|turn|change|make|bring|keep)(?: (?:up|down))? (?:the |my )?(?<what>volume|sound|brightness|brightest|bright)(?: (?:up|down))?(?: (?:to|at|two|too|on))?(?: (?:about|around|like|maybe))? (?<n>"+Number+@")(?: ?%| percent)?").Success)
            return "set the "+(m.Groups["what"].Value.StartsWith("bright")?"brightness":"volume")+" to "+Spelled(m.Groups["n"].Value);
        if(Try(@"(?<un>un ?)?(?:mute|mewt)(?: (?:it|everything|the (?:sound|volume|computer|pc|audio)|my (?:computer|pc)))?").Success)return m.Groups["un"].Success?"unmute":"mute the computer";
        if(Try(@"(?:go|take me|bring me|bring it) (?:back|bag)(?: (?:one|a) page| to (?:the|that) (?:last|previous) page)?").Success)return "go back";
        if(Try(@"(?:go|take me|move) forwards?(?: (?:one|a) page)?").Success)return "go forward";
        if(Try(@"(?:minimi[sz]e|hide) (?:everything|all|it all|all (?:of )?(?:the|my|these) windows|all windows)|show me (?:the|my) desktop|show (?:the|my) desktop").Success)return "show the desktop";
        if(Try(@"(?:press|hit|push) (?:the )?(?<key>escape|enter|space|spacebar)(?: key| button)?").Success)return "press "+m.Groups["key"].Value;
        if(Try("(?<do>undo|redo)(?: (?:that|it|this))?").Success)return m.Groups["do"].Value+" that";
        if(Try("select (?:all|everything|all of (?:it|this|that))").Success)return "select all";
        if(Try(@"(?<do>pause|resume)(?: (?:it|this|that|the (?:video|music|song)))?").Success)return s;
        if(Try(@"(?:open|opened|opening|launch|start|pull|bring|fire|load|show me|show|go to|take me to|get me to|let me see|bring me to)(?: up)? (?:the |my )?(?<n>\w+(?: \w+)?) settings").Success)return "open "+m.Groups["n"].Value+" settings";
        if(Try(@"(?<do>minimi[sz]e|maximi[sz]e) (?:the |my )?(?<n>.+?)(?: window| app)?").Success && Named(m.Groups["n"].Value,name) is {} window)return m.Groups["do"].Value.Replace("ise","ize")+" "+window;
        if(Try(@"(?:open|opened|opening|hoping|upon|launch|start|load|pull|bring|fire|boot|get|go to|go too|go on|get on|get me to|take me to|bring me to|let me (?:see|use|open)|show me)(?: up)? (?:the |my |a |that )?(?<n>.+?)(?: (?:app|application|browser|program|website|site|folder))?(?: (?:open|up|going|running))?").Success ||
           Try(@"(?:i (?:just |really )?need|get|give me|have) (?:the |my |a )?(?<n>.+?)(?: (?:open|opened|opened up|up))?").Success)
            // "Upon" and "hoping" are only ever "open" in front of a name. "Go too" and "start" need one as well.
            return Named(m.Groups["n"].Value,name) is {} app?"open "+app:null;
        return null;
    }
    static string Spelled(string number)=>number.Replace("for tea","forty").Replace("fourty","forty").Replace("one hundred","100").Replace("a hundred","100");
    static bool Lookup(string s)=>Is(s,@"^(?:"+Search+@"|google|goggle|look|find|find me|do a)\b|\bon (?:you ?tube|google)\b|\bto (?:you ?tube|google)\b.*\b(?:search|look|find|play|put|pull)\b|^you ?tube search\b");

    // "Search on YouTube for X", "look up X on YouTube", "go on YouTube and find X". Where the site is named
    // first, everything after it is the search, also when it names a site again.
    static string? Find(string s){
        s=Swap(s,@"\byou (?:tube|too|two)\b(?=.)","YouTube");
        const string look=@"(?:search(?:ed)?|such|serge|surge|look|find|check|pull|show)";
        string[] forms=[
            "^"+Search+" "+Site+@"(?:,? (?:for|four))? (?<x>.+)$",
            "^"+look+@"(?: (?:up|me|for))*,? (?:on|in|through) "+Site+@"(?:,? (?:for|four|up))?,? (?<x>.+)$",
            @"^(?:go|get|hop|head|take me)(?: back)? (?:on|to|onto|into|in) "+Site+@",?(?: and(?: then)?| then| to)? (?:search|look|find|play|put on|pull)(?: (?:up|for|me|some))* (?<x>.+)$",
            "^(?:on|in) "+Site+",? (?:search|look|find|pull)(?: (?:up|for|me|some))* (?<x>.+)$",
            "^(?:do|make|run) (?:a|an) (?:quick )?"+Site+" search (?:for|on|about) (?<x>.+)$",
            "^"+Site+" search(?: for)? (?<x>.+)$",
            "^"+look+@"(?: (?:up|me|for|some))* (?<x>.+?),? (?:on|in) "+Site+"$"];
        foreach(var form in forms){
            var m=Regex.Match(s,form,Opt);
            if(!m.Success)continue;
            string x=Payload(m.Groups["x"].Value),site=m.Groups["site"].Value.ToLowerInvariant();
            // "Search YouTube history" and "look on Google Maps" name something else.
            if(x.Length<2 || Is(x,@"^(?:it|this|that|them|these|those|something|chrome|maps|docs|drive|photos|play|calendar|music|history|settings|studio)$|^(?:chrome|maps|docs|drive|photos|calendar)\b"))return null;
            return "search "+(site.StartsWith("you")?"YouTube":site.StartsWith("wiki")?"Wikipedia":"Google")+" for "+x;
        }
        var g=Regex.Match(s,@"^(?:google|goggle)(?:,? (?:google|goggle))*,? (?<x>.+)$",Opt);
        if(!g.Success || Is(g.Groups["x"].Value,@"^(?:chrome|maps|docs|drive|photos|play|calendar|earth|translate|crom\w*)\b"))return null;
        string words=Payload(g.Groups["x"].Value);
        return words.Length<2?null:"google "+words;
    }
    static string Payload(string x){
        x=Ends(x);
        // The reason for a search is not part of it. "Why ... because" is a question about one.
        if(!Is(x,@"^(?:why|what|is|does)\b"))x=Swap(x,@"^(?<x>\S+ \S.*?),? (?:because|cause|'cause|so (?:that )?(?:i|we)) (?:i|we|my|it|he|she|they|the)\b.*$","${x}");
        // "Some nights" and "like a virgin" are titles. Of "some lofi beats" two words are left.
        for(int i=0;i<3;i++)x=Ends(Swap(Swap(x,@"^(?:(?:some|something like|like(?! an?\b)|for)[ ,]+(?=\S+ \S)|(?:um+|uh+)[ ,]+(?=\S))",""),@"(?<=\S)(?<!\b(?:for|say|says|saying|mean|means|spell|called|word|about|please)),? (?:please|real quick|for me|thank you|thanks)$",""));
        return x;
    }

    // ---- Names that were heard almost right --------------------------------------------------
    static readonly Dictionary<string,string> Heard=new(){
        ["crome"]="Google Chrome",["grome"]="Google Chrome",["crom"]="Google Chrome",["chrom"]="Google Chrome",["krome"]="Google Chrome",["googlecrom"]="Google Chrome",["googlegrome"]="Google Chrome",["googlechrom"]="Google Chrome",
        ["youtoo"]="YouTube",["youtwo"]="YouTube",["utube"]="YouTube",["youtub"]="YouTube",["yourtube"]="YouTube",
        ["nopad"]="Notepad",["knowpad"]="Notepad",["notepat"]="Notepad",["notebad"]="Notepad",["calc"]="Calculator",["pain"]="Paint",["mspaint"]="Paint",
        ["spotafly"]="Spotify",["spotifly"]="Spotify",["spotfy"]="Spotify",["spottyfi"]="Spotify",["spotted"]="Spotify",["microsofted"]="Microsoft Edge",["microsoftedgebrowser"]="Microsoft Edge"};
    static readonly string[] Common=["Google Chrome","Microsoft Edge","Notepad","Calculator","Spotify","File Explorer","YouTube","Wikipedia","Discord","Downloads","Documents","Pictures","Instagram","Facebook","Snipping Tool","CapCut"];
    static string? Named(string said,Func<string,string?> name){
        said=Swap(said.Trim(),@"'s$","");
        if(name(said) is {} exact)return exact;
        string letters=Swap(said.ToLowerInvariant(),@"[^\p{L}\p{N}]+","");
        if(Heard.TryGetValue(letters,out var known))return name(known);
        if(letters.Length<6)return null;
        var near=Common.Where(c=>Distance(letters,c.Replace(" ","").ToLowerInvariant())<=(letters.Length>9?2:1)).ToArray();
        return near.Length==1?name(near[0]):null;
    }
    static int Distance(string a,string b){
        if(Math.Abs(a.Length-b.Length)>2)return 9;
        var d=new int[a.Length+1,b.Length+1];
        for(int i=0;i<=a.Length;i++)d[i,0]=i;for(int j=0;j<=b.Length;j++)d[0,j]=j;
        for(int i=1;i<=a.Length;i++)for(int j=1;j<=b.Length;j++)d[i,j]=Math.Min(Math.Min(d[i-1,j],d[i,j-1])+1,d[i-1,j-1]+(a[i-1]==b[j-1]?0:1));
        return d[a.Length,b.Length];
    }

    // ---- Started again: "go to, go to the third tab" --------------------------------------------
    internal static string Restart(string text,Func<string,string?> name){
        if(text.Length>300 || text.IndexOfAny(['"','\u201c'])>=0 || Content(text))return text;
        // A recognizer often drops the comma of "No, Edge" and "No, open Edge".
        var bare=Regex.Match(text,@"^\s*(?<no>no|nope|wait|sorry|actually|oops) (?<x>(?:(?:the|i (?:said|meant|mean)|make (?:it|that)) )?(?<n>[^,.!?]+?)(?: instead| please)?)[.!]*\s*$",Opt);
        if(bare.Success && (Named(bare.Groups["n"].Value,name)!=null || Is(bare.Groups["n"].Value,@"^(?:open|turn|scroll|play|mute|set|search|go) \S") && Whole(bare.Groups["n"].Value,name)!=null))text=bare.Groups["no"].Value+", "+bare.Groups["x"].Value;
        text=Corrections(text,name);
        var parts=Regex.Split(text.Trim(),@"\s*(?:[,.\u2026]+|\s[-\u2014\u2013]+)(?:\s+|$)").Where(p=>p.Length>0).ToList();
        parts.RemoveAll(p=>parts.Count>1 && Is(p,@"^(?:um+|uh+|erm+|hmm+)$"));
        bool changed=false;
        // "No, down, down".
        for(int i=parts.Count-1;i>1;i--)if(parts[i].Length<16 && parts[i].Equals(parts[i-1],StringComparison.OrdinalIgnoreCase)){parts.RemoveAt(i);changed=true;}
        for(int i=0;i+1<parts.Count;i++){
            if(Join(parts[i],parts[i+1],name) is not {} joined)continue;
            parts[i]=joined;parts.RemoveAt(i+1);changed=true;i=-1;
        }
        // "Google, google" loses its comma to some recognizers.
        string whole=changed?string.Join(", ",parts)+(text.EndsWith('?')?"?":""):text;
        return Swap(whole,@"^(?<w>open|close|go|scroll|search|google|turn|set|mute|press) \k<w>\b","${w}");
    }
    // People explain a correction while they make it. The rule for corrections needs only its two halves.
    static string Corrections(string text,Func<string,string?> name){
        const string no=@"(?<no>,? (?:no+|nope|wait|no wait|actually|sorry|hold on)[,.]*)";
        text=Swap(text,no+@" (?:i'm sorry|my bad|not that(?: one)?|that's (?:way )?too (?:much|loud|quiet|low|high|bright|dark)|what's it called|what is it called|what's the name)[,.]+ (?=\S)","${no} ");
        text=Swap(text,@"(?<=\S), that's (?:way )?too (?:much|loud|quiet|low|high|bright|dark)[,.]+ (?=\S)",", no, ");
        text=Swap(text,no+@" (?:let's (?:say|do|try|go with)|let me (?:use|try|do)|i(?:'d| would) rather have) (?=\S)","${no} ");
        text=Swap(text,@",? (?:or )?(?:on second thoughts?|(?:or )(?:actually )?you know what)[,.]+ (?=\S)",", no wait, ");
        text=Swap(text,@"(?<=\btab\b.*\b(?:open|make) a new )one\b","tab");
        text=Swap(text,@"(?<=\bit )(?:louder|quieter|softer)"+no+@" (?=(?:louder|quieter|softer)\b)","");
        // "Turn it down. Sorry, I was talking to my computer."
        text=Swap(text,@"(?<=\S[.!?]) (?:no|sorry|oh)[,.]* (?:sorry[,.]* )?i(?:'m| was) (?:just )?(?:talking|speaking) to [^.!?]+[.!?]*$","");
        var moved=Regex.Match(text,@"^(?<x>.*\bsearch )(?:google|you ?tube)(?<for> for .+?)"+no+@" (?:on )?(?<site>google|you ?tube)[.!?]*$",Opt);
        if(moved.Success)text=moved.Groups["x"].Value+moved.Groups["site"].Value+moved.Groups["for"].Value;
        var rather=Regex.Match(text,@"^(?<do>.+?) (?:instead of|rather than) (?<not>[^,.]+)[.!?]*$",Opt);
        return rather.Success && Whole(rather.Groups["do"].Value,name) is {} wanted && Is(wanted,"^(?:open|go to)\\b")?wanted:text;
    }
    static string? Join(string first,string then,Func<string,string?> name){
        string[] a=Words(first),b=Words(then);
        if(a.Length is 0 or >6 || b.Length==0)return null;
        // Said twice, or the start of what follows.
        if(b.Length>=a.Length && Starts(a,b) && (b.Length>a.Length || Whole(then,name)!=null))return then;
        // "I need to, can you open the calculator?"
        if(Is(string.Join(' ',a),@"^(?:so |okay |and )?(?:i|we)(?:'m| am| are)? (?:just )?(?:need to|was gonna|was going to|want to|wanna|have to|gotta|need|want|gonna|going to|was)$"))return then;
        // "Chrome. Open Chrome."
        if(a.Length<=2 && b.Length>a.Length && a.All(b.Contains) && Whole(then,name)!=null)return then;
        if(Is(string.Join(' ',a),"^(?:the )?(?:volume|sound|music)$") && Is(string.Join(' ',b),"^turn it (?:up|down)"))return then;
        // "Turn the bright, turn the brightness to sixty". Two complete requests are not a restart.
        int same=0;while(same<a.Length && same<b.Length && a[same]==b[same])same++;
        if(same>0 && a.Length<=4 && a.Length-same<=1 && Whole(first,name)==null && !Is(first,@"\b(?:don't|not|never)\b"))return then;
        // "Set the volume to, to twenty five", "open the calc, the calculator".
        for(int k=Math.Min(3,Math.Min(a.Length-1,b.Length));k>0;k--)
            if(Starts(a[^k..],b) && (a[^k..].Length>1 || a[^1].Length>1) && (k==b.Length?a[^1]!=b[k-1]||Whole(first,name)==null:true)){
                var kept=first.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                return kept.Length==a.Length?string.Join(' ',kept[..^k])+" "+then:null;
            }
        return null;
    }
    static bool Starts(string[] a,string[] b){
        if(a.Length>b.Length)return false;
        for(int i=0;i<a.Length-1;i++)if(a[i]!=b[i])return false;
        return a[^1]==b[a.Length-1] || a[^1].Length>=3 && b[a.Length-1].StartsWith(a[^1],StringComparison.Ordinal);
    }

    // ---- Several requests: "turn it down and then open Spotify" ------------------------------------
    static string[]? Chain(string text,Func<string,string?> name){
        string s=Swap(Core(text),@"^first(?: of all)?,? ","");
        var parts=Regex.Split(s,@",?\s+(?:and (?:then )?(?:after that,? )?(?:also )?|then |after that,? )",Opt);
        if(parts.Length is <2 or >3)return null;
        var found=parts.Select(p=>Whole(p,name)).ToArray();
        if(found.Any(f=>f==null))return null;
        // Closing, typing and keys act on what is in front. After another step that may be something else.
        if(found.Skip(1).Any(f=>Is(f!,"^(?:close|press|undo|redo|select|minimize|maximize)\\b")))return null;
        return found!;
    }

    // ---- A request with a reason or a remark to someone else ------------------------------------------
    const string Told=@"\b(?:said|says|say|saying|told|tells|tell (?:him|them|you)|asked|asks|typed|types|wrote|reads|called|means?|word|words|phrase|command|example|lyrics?|video|if|when|whenever|after|before|until|till|once|unless|tomorrow|yesterday|later|tonight|next week|remember|remind|forget|imagine|suppose|pretend|should|would|might|maybe|wonder|how|why|joke|joking|kidding|goes|went|yells?|yelled|yelling|shouts?|shouted|shouting|screams?|screamed|screaming|sang|sings?|singing|the line|(?:he|she|they|people|everyone) go|keeps?|kept|repeats?|repeating|telling|label(?:l?ed)?|labels|instructions?|steps?|rules?|quot(?:e|es|ing))\b|\b(?:is|are|was|were|he's|she's|it's|they're|all|i'm) like\b";
    const string TakesBack=@"^(?:no|nope|nah|don't|do not|never ?mind|wait|stop|cancel|not (?:yet|now|that|this|it|really)|actually|my (?:bad|mistake)|oops|whoops|rather|or|and|but|then|also|instead|except|unless|if|when|after|before|i mean|i meant|sorry|scratch|forget|undo)\b(?!,? i was (?:talking|speaking))|\b(?:changed my mind|never ?mind|forget (?:it|that|about)|(?:it's|that's|we're|i'm) (?:fine|good|okay|ok|enough|wrong)\b|don't (?:do|need (?:you|it to))|(?:don't|do not) think so|(?:guess|hope|think|believe) not\b|hope you|you wish|take (?:that|it) back|still (?:need|want|using|reading|have)|not (?:done|finished|ready|sure|what)|bad idea|stupid|dumb|a mistake|too early|joking|quoting|got you|oh no|hold on|hang on|my ass|be the day|that's (?:the|my|what)\b|crazy|yeah,? right|as if|no way|in your dreams|but (?:keep|leave|don't|not|do not)|(?:didn't|don't|did not|do not) (?:want|mean|say|ask)|i'd rather|not yet|just kidding|i said)";
    const string Doing=@"^(?:open|close|type|write|click|press|play|pause|scroll|go|turn|set|put|make|search|find|google|move|copy|paste|send|call|read|show|delete|save|select|drag|reply|email|create|add|remove|start|resume|mute|unmute|minimi[sz]e|maximi[sz]e|download|install|book|buy|order|switch|change|use|try|do|keep|leave)\b";
    static string? Around(string text,Func<string,string?> name){
        // Whole sentences: one request, and the rest is for someone else.
        var lines=Regex.Split(text,@"(?<=[.!?])\s+").Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
        if(lines.Length is >1 and <5){
            string? only=null;int at=-1;
            for(int i=0;i<lines.Length;i++){
                var found=Whole(lines[i],name) ?? Clause(lines[i],name);
                if(found==null)continue;
                if(only!=null)return null;
                only=found;at=i;
            }
            if(only==null || Careful.IsMatch(only) && lines.Where((_,i)=>i!=at).Any(l=>!Harmless(l)))return null;
            for(int i=0;i<lines.Length;i++){
                if(i==at)continue;
                string other=Core(lines[i]);
                if(Is(other,Doing) || Dictates(other) && !Is(other,"^tell (?:her|him|them|mom|dad)\\b"))return null;
                if(i>at && Is(other,TakesBack))return null;
                if(i<at && (Is(other,@"\b(?:said|says|say|like|told me|typed|reads|wrote|step is|word is|goes|went|yells?|yelled|yelling|shouted|shouting|screamed|telling me)$") || Is(lines[i],@"^(?:if|when|before|after|unless|don't|do not|never|remember|remind)\b")))return null;
            }
            return only;
        }
        return lines.Length==1?Clause(text,name):null;
    }
    // Closing, keys, undo and select can lose work. Around those only politeness or a clear reason may be left out.
    static readonly Regex Careful=new(@"^(?:close|press|undo|redo|select)\b",Opt);
    static bool Harmless(string rest)=>Core(rest) is var s && (s.Length==0 || Is(s,"^(?:"+Filler+"|"+Tail+")$") ||
        !Is(s,TakesBack) && !Is(s,Told) && !Is(s,@"\b(?:don't(?! need)|do not|not|never|wait|but|you)\b") && Is(s,@"^(?:(?:i|we) (?:already|don't need (?:it|this|that)(?: anymore| any more)?$)|(?:i|we)(?:'m| am|'re| are|'ve| have) (?:already |all )?(?:done|finished|through|read|seen|bored)\b|(?:since|because) (?:i|we)(?:'m| am|'re| are) (?:done|finished)\b|(?:yeah|yes|no|okay|ok)?,? ?i'll be (?:right )?(?:there|back)\b)"));
    static string? Clause(string text,Func<string,string?> name){
        string? found=Inside(text,name,out string around);
        return found!=null && Careful.IsMatch(found) && !Harmless(around)?null:found;
    }
    static string? Inside(string text,Func<string,string?> name,out string around){
        around="";
        // "Scroll down because I want to read the rest".
        var m=Regex.Match(text,@"^(?<do>.+?),? (?:because|cause|'cause|since|so (?:that )?(?=(?:i|we|he|she|they|it|my|the)\b))\b(?<why>.+)$",Opt);
        if(m.Success)around=text[m.Groups["do"].Length..].Trim(' ',',');
        if(m.Success && Whole(m.Groups["do"].Value,name) is {} reasoned && !Is(m.Groups["why"].Value,@"\b(?:never ?mind|forget it|changed my mind|stupid|dumb|crazy|bad)\b") && !Is(m.Groups["why"].Value,TakesBack) && !Is(m.Groups["why"].Value,Told))return reasoned;
        // "My eyes hurt so set the brightness to twenty", "I'm bored, so open YouTube".
        foreach(Match so in Regex.Matches(text,@",?\s+(?:and |but )?(?:so|anyway|anyways)\b,?\s+",Opt).Reverse())
            if(Whole(text[(so.Index+so.Length)..],name) is {} after){around=text[..so.Index];return Lead(around)?after:null;}
        for(int comma=text.LastIndexOf(", ",StringComparison.Ordinal);comma>0;comma=text.LastIndexOf(", ",comma-1,StringComparison.Ordinal)){
            string before=text[..comma],after=text[(comma+2)..];
            if(Whole(after,name) is {} last){around=before;return Lead(before)?last:null;}
            // "You can close this tab, I already read it".
            if(Whole(before,name) is {} first){
                around=after;
                return Is(after,@"^(?:i|i'm|i've|you|it|it's|she|she's|he|he's|we|we're|they|they're|my|this|that|that's|there|there's)\b") && !Is(after,TakesBack) && !Is(after,Told)?first:null;
            }
        }
        return null;
    }
    // A statement or a call for attention. It may not limit, report or question the request.
    // "I need to write something down" gives a reason. It is not a request to write.
    static bool Lead(string before)=>(Is(before,@"^(?:"+Filler+@"[\s,]+)*i(?:'m| am)? (?:need to|have to|gotta|want to|wanna|gonna|going to)\b")?Swap(before,"^(?:"+Filler+@"[\s,]+)*",""):Core(before)) is var said && !Is(said,Told) && !Is(said,Doing) && !Dictates(said) && !Is(before,@"\?|\b(?:don't|do not|never) (?!know|like|have|see|feel|understand)\w+|^(?:no|wait|not)\b") &&
        !Is(said,@"\b(?:to|like|can't|cannot|won't|refuse|if|that|is|let me)$") &&
        Is(said,@"^(?:i|i'm|i've|i'll|my|it|it's|the|this|that|that's|we|we're|he|she|they|there|there's|since|watch|hold|one|give me|mom|dad|look|check|see|"+Filler+@")\b");
}
