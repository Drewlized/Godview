using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// One request in many people's words. First the words around it go ("I need to know", "would you kindly"). Then each kind of request
/// names the ideas that it needs, in all the words people use for them. Every word that is left over has to be a small one, or it isn't
/// that request. The result is the same request in the words that GODVIEW's older rules know, and those rules still decide.
/// Words of one idea stand here once, so a new one is added in one place.
/// </summary>
internal static class Meanings
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;

    // ---- One idea, all its words. EntryWords uses the same names for the same ideas. ----
    internal const string Next="next|upcoming|following|coming|another",
        Song="song|track|tune",
        Speaker="speakers?|headphones?|stereo|radio",
        Loud="louder|loud",Quiet="quieter|quiet|softer|soft",
        Raise="increased?|raised?|rise|boost(?:ed)?|up|higher",Lower="decreased?|lower(?:ed)?|reduced?|down|dropp?(?:ed)?",
        Slight="a (?:little|bit|notch|little bit|tad|touch)",
        Shopping=@"shopping|grocery|groceries|(?:to[- ])?buy(?:ing)?|purchas(?:e|es|ing)",
        ToDo=@"to[- ]?do'?s?|tasks?|chores?|(?:things|stuff) to do",
        Meeting="meetings?|conferences?|appointments?|appoints?|events?|entries|plans?|items?|anything|something",
        Calendar="calendar|schedule|agenda|diary",
        Money="exchange|convert|conversion|worth|equals?|rate";

    // Said around a request. None of it says what is wanted.
    static readonly Regex Before=new(@"^(?:(?:hey|hi|ok|okay|ai|godview|computer|assistant|so|well|um+|uh+|and|now|just|please|kindly|do(?! (?:i|you|we|they|people|the|my)\b)|go ahead and|let's|might (?:we|i|you)|may (?:we|i)|(?:can|could|would|will) you(?: please| kindly| just)*|(?:can|could|shall) we(?: please| just)*|(?:are you able|is it possible(?: for you)?|would it be possible(?: for you)?|(?:would|are) you (?:be )?willing) to|i(?:'d| would|'m| am)? (?:just |really )?(?:need|want|like|needing|wanting)(?: for)? you to|needing you to|help me (?=set|start|make|create|convert|spell|find|add)|do you mind|(?:do|would) you (?:happen to )?know|any idea|"+
        @"i(?:'d| would)? (?:really |just |kind of )?(?:need|want|like|love|have|got|must|wish|wanna|gotta)(?: you)?(?: to)? (?:know|find out|understand|see|hear|be told)(?: again)?|i (?:wanna|gotta) (?:know|see|hear)|(?:want|need|like) to (?:know|see|hear)|i(?:'m| am) (?:wondering|curious|not sure|unsure)|i (?:wonder|forgot|forget|can't remember|don't know)|"+
        @"(?:let|tell|give|show|inform) (?:me|us)(?: (?:know|see|hear|about|again))?|remind me(?: again)?,?(?= (?:what|who|when|where|how|which)\b)|find out|figure out|look up|check(?: on| if| whether)?|assist me (?:to|in|with)|help me(?: to| with)?|if|whether)[, ]+)+(?=\S)",Opt);
    static readonly Regex After=new(@"(?:[, ]+(?:back to me|please(?: if you (?:would|could|can))?|if you (?:would|could|can|don't mind)|thanks|thank you|for (?:me|us)|ai|godview|again|exactly|real quick))+$",Opt);
    /// <summary>The request without what people say around it.</summary>
    internal static string Core(string s)
    {
        string c=Before.Replace(s,"");
        return After.Replace(c,"").Trim(' ',',');
    }
    const string Small="a an the my our your this that these those it it's its is are was be been am i i'm i've me we we're us you do does did have has had got get can could would will should to of for in on at by with from as and so what what's which who who's when when's where how how's there here now right just currently current moment today please any some if whether know tell";
    static string Need(string c)=>Regex.Replace(c,"^i (?:just |really )?(?:need|want|would like)(?: to)? (?=\\S)","",Opt);
    static bool Only(string s,string more)
    {
        var known=(Small+" "+more).Split(' ').ToHashSet();
        return s.Split([' ',','],StringSplitOptions.RemoveEmptyEntries).All(known.Contains);
    }
    static bool Has(string s,string words)=>Regex.IsMatch(s,@"(?<![\p{L}\d'-])(?:"+words+@")(?![\p{L}\d'])",Opt);
    static Match Try(string s,string form)=>Regex.Match(s,"^(?:"+form+")$",Opt);

    /// <param name="s">Already tidied by QuickAnswer.Tidy.</param>
    /// <returns>The same request in words that an older rule knows, or null.</returns>
    internal static string? Usual(string s,DateTime now)
    {
        string c=Core(s);
        if(c.Length is >2 and <121 && c.EndsWith(" instead",StringComparison.Ordinal) && Skip(c) is {} skip)return skip;
        if(c.Length is <3 or >120 || Regex.IsMatch(c,@"\b(?:don't|do not|didn't|not|never|instead|unless|when i(?! go shopping)|if i|every (?:day|time|hour|morning))\b",Opt) && !Regex.IsMatch(c,"^(?:not so loud|i (?:don't|do not) need .+ on (?:my|the) .+|(?:add|put) .+ (?:if|unless) .+|(?:i|we) (?:don't have any|do not have any) .+ (?:put|add) .+|(?:do i have|is|are) .+ if not )",Opt))return null;
        if(Try(c,"(?:(?:say|do) )?(?:something|anything)(?: (?:you have|you've got|you know))?(?: that's| that is| that)? ?(?:really )?(?:funny|hilarious|to make me laugh|(?:makes|will make) me laugh)|make me (?:giggle|smile|chuckle|crack up)|(?:how about |would )?you (?:like to )?(?:tell|telling) me a joke|(?:have you )?heard any (?:good|great|funny|new) (?:jokes|ones)(?: lately| recently)?|(?:hear )?a joke").Success && s!="tell me a joke")return "tell me a joke";
        return Zone(Need(c))??Clock(c)??Date(c,now)??Holiday(c)??Sound(c)??Skip(c)??Playing(c)??Ring(s,c)??Coin(c)??Dice(c)??Play(c)??List(c)??Reminders(c)??Units(Need(c))??Spell(c)??Rate(c)??Weather(c)??Plans(c)??Again(s,c);
    }
    // Only the words around it were new.
    static string? Again(string s,string c)
    {
        if(c==s || !c.Contains(' '))return null;
        // Asked of GODVIEW in so many words. "Is it possible to open two of them" may only want to know.
        // What lasts keeps the words that the person used, and its own rules.
        if(Asked.IsMatch(s) && Regex.IsMatch(c,"^(?:open|show|play|pause|skip|set|tell|find|read|check|search|look|give|list|remind|wake|start|mute|unmute|turn (?:up|down|the volume|it up|it down)|raise|lower|increase|decrease|add|put|convert|spell|flip|roll|toss|create|make)\\b",Opt) && !Regex.IsMatch(c,@"\b(?:delete|remove|erase|send|empty|close|quit|exit|shut|kill|end|post|publish|buy|order|pay|book|submit|format|reset|restart|uninstall|install|clear|wipe|sign|log|call|text|message|email|reply|share|stop|cancel|discard|replace|move|rename|restore|factory|run|print|forward|download|upload|turn off)\b",Opt))return c;
        // "I need to close this window" stays with the rules that know when somebody thinks aloud. A question is safe.
        return Regex.IsMatch(c,"^(?:what|what's|who|when|when's|where|which|how|how's|is|are|do i|does|the (?:time|date|weather|forecast))\\b",Opt)?c:null;
    }
    static readonly Regex Asked=new(@"^(?:now,? )?(?:i(?:'d| would|'m| am)? (?:just |really )?(?:need|want|like|needing|wanting)(?: for)? you to|needing you to|(?:would|are) you (?:be )?(?:willing|able) to|(?:is it|would it be) possible for you to)\b",Opt);

    // ---- Time ----
    static string? Zone(string c)
    {
        if(!Regex.IsMatch(c,@"\btime ?zones?\b",Opt))return null;
        // The place first: "Peru is in which time zone", "the time zone of Peru is what".
        var m=Try(c,@"(?<p>[\p{L}][\p{L} .]*?) (?:is|are|falls|lies|would be) (?:in|on|under|within) (?:what|which) time ?zone|(?:the )?time ?zone (?:of|in|for) (?<p>[\p{L}][\p{L} .]*?) is (?:what|which)(?: one)?");
        // Who lives there: "which time zone do people use in Peru".
        if(!m.Success)m=Try(c,@"(?:what|which) time ?zone (?:do|does|would) (?:they|people|you|someone|everyone|one) (?:use|have|follow|observe|live in|go by|keep) in (?<p>[\p{L}][\p{L} .]*?)");
        if(!m.Success)m=Try(c,@"(?:(?:what|which|what's|what is|the|current|name|of|is|in) )*time ?zone (?:(?:is|for|in|of|does|do|would|will|currently|that|at) )*(?<p>[\p{L}][\p{L} .,]*?)(?: (?:in|is in|be in|reside|located|is located|use|uses|on|have|observe|now|right now|at))*");
        if(!m.Success)m=Try(c,@"(?:(?:what|what's|what is|the|in|which) )*(?<p>[\p{L}][\p{L} .]*?)'s time ?zone");
        if(!m.Success)return null;
        string p=m.Groups["p"].Value.Trim(' ',',');
        return QuickPlaces.Known(p) || QuickPlaces.Find(p,out _,out _).Length>0?"what time zone is "+p+" in":null;
    }
    // "The time is what", "what's the exact time", "what time is it right now at home".
    static string? Clock(string c)
    {
        // "How late is it", "what hour is it in Oslo", "what time of day is it".
        string t=Regex.Replace(c,"^(?:how late|what hour|what time of (?:the )?day) (?:is it|it is)(?: now)?","what time is it",Opt);
        if(t!=c)return t;
        if(!Has(c,"time") || Has(c,"i|my|we|did|was|last|next|when|there|have|has|do|does|for|of|should|would|will"))return null;
        if(Only(Regex.Replace(c,"\\bat home\\b|\\bon the clock\\b","",Opt),"time exact correct precise local actual") && Has(c,"what|what's|exact|local") && !Regex.IsMatch(c,"^what is time$",Opt))return "what time is it";
        var m=Try(c,@"what(?: time is it|'s the time| is the time) in (?:the )?(?<p>eastern|central|mountain|pacific)(?: standard| daylight)?(?: time)?(?: ?zone)?(?: right now| now)?");
        return m.Success?"what time is it in "+m.Groups["p"].Value+" time":null;
    }
    const string Count=@"\d{1,4}|an?|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fourteen|fifteen|twenty|thirty|forty five|forty|sixty|ninety";
    static string? Date(string c,DateTime now)
    {
        if(!Has(c,"date|day|today|today's|tomorrow|tomorrow's"))return null;
        if(Try(c,"(?:the )?(?:(?:what|date|day|today|day of the week|which|is|it's|the|current|of) )*(?:today|today's date)(?: (?:is|is which day(?: of the week)?|is what day(?: of the week)?|'s date))*").Success && Only(c,"date day week today's") && Has(c,"what|which|date|day|what's"))return "what day is it today";
        if(Try(c,"(?:i(?:'d| would)? (?:want|need|like)(?: to)? )?(?:get |have |check )?(?:the )?(?:today's date|date today|current date|date for today)|what day (?:of the week )?(?:are we on|are we at|have we got)").Success)return "what day is it today";
        if(Try(c,"(?:(?:what|the|date|day|is|what's|will|be|of|for|it) )*(?:tomorrow|tomorrow's date|tomorrow's)(?: (?:is|date|will be|be))*").Success)return "what is tomorrow's date";
        var m=Regex.Match(c,$@"\b(?:in )?(?<n>{Count}) (?<u>day|week|month)s?(?: from (?:now|today)\b| from$)?",Opt);
        if(m.Success && (m.Value.StartsWith("in ",StringComparison.Ordinal) || m.Value.Contains("from")) && Has(c,"date|what day|which day") && Only(c.Remove(m.Index,m.Length),"date day week exact now"))
            return $"what is the date in {m.Groups["n"].Value} {m.Groups["u"].Value}s";
        return null;
    }
    static string? Holiday(string c)=>Has(c,"holidays?") && Has(c,"coming up|celebrate next|do we celebrate") && Only(c,"holiday holidays coming up celebrate next soon comes line") || Has(c,"holidays?") && !Has(c,"next (?:week|month|year)") && Has(c,Next+"|soonest|nearest|first|until|till|before|left") && !Has(c,"last|song|music|movie|special|sale|calendar") &&
        Only(c,"arrives arrive comes come line falls fall federally recognized observed scheduled soon next upcoming following coming soonest nearest first public national federal bank legal official holiday holidays until till before left many days long wait day name date happening us united states")?"what is the next holiday":null;

    // ---- Sound and music ----
    static string? Sound(string c)
    {
        const string sound="volume|sound|audio|decibels?(?: level)?|loudness";
        const string level="(?:level )?(?<n>\\d{1,3}|zero|one|two|three|four|five|six|seven|eight|nine|ten|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|a hundred|one hundred|max|maximum|half)(?: percent| ?%)?";
        const string put="set|adjust|change|turn|put|keep|make|move|bring|make sure|have|leave";
        var m=Try(c,$"(?:(?:{put}) )*(?:(?:the|my|your|system|computer|pc) )*(?:{sound})(?: (?:setting|level|control))?(?: (?:set|stays?|is|should be|remains?|up|down|setting))* (?:to|at|on) {level}|(?:set|turn|put|change)(?: it)? (?:to )?(?:{sound}) {level}|(?:set|put|use|make) {level} (?:as|for) (?:the |my )?(?:{sound})(?: level)?|(?:i(?:'d| would)? (?:want|need|like|prefer) )?(?:a |the |your |my )?(?:{sound}) (?:(?:to be |be )?(?:at|of|to)) {level}(?: (?:is|would be|sounds) (?:ideal|good|perfect|great|nice|fine|best))?");
        if(m.Success)return "set the volume to "+m.Groups["n"].Value switch{"max" or "maximum" or "one hundred" or "a hundred"=>"100","half"=>"50",var n=>n};
        // Said to GODVIEW about how loud it is.
        if(Try(c,"(?:speak|talk|be|play|get|say it|a (?:little|bit)|much|even|way|more|bit|little| )*(?:up|louder|more loud(?:ly)?)(?: (?:a (?:little|bit)|now))?").Success && Has(c,"louder|loud|loudly|speak up|talk up"))return "turn the volume up"+(Has(c,Slight)?" a bit":"");
        if(Try(c,"(?:(?:speak|talk|be|play|get|a (?:little|bit)|much|more|bit|little) )*(?:quieter|softer|more (?:quiet|quietly|softly|soft))(?: (?:a (?:little|bit)|now))?|(?:not|less) (?:so |that |quite so )?loud(?: (?:please|now))?|you(?:'re| are) (?:too|so) loud").Success)return "turn the volume down"+(Has(c,Slight)?" a bit":"");
        // Two of the ideas, and nothing but small words beside them.
        c=Regex.Replace(c,"\\b(?:your voice)\\b(?= (?:up|down|louder|quieter|softer|raised|lowered|higher|lower|to be|turned)|$)","your volume",Opt);
        if(!Has(c,sound) || Has(c,"video|settings?|mixer|how"))return null;
        string rest=Regex.Replace(c,@"^i can(?:'t|not) (?:quite |really |even )?hear (?:you|it|anything)(?:,| so| and)?(?: (?:please|need you to|i need you to|you need to|can you|could you))* ?","",Opt);
        bool up=Has(rest,Raise+"|"+Loud),down=Has(rest,Lower+"|"+Quiet);
        return up!=down && Only(rest,"volume sound audio decibel decibels level loudness turn bring put make set need "+"increase increased raise raised boost boosted up higher decrease decreased lower lowered reduce reduced down drop dropped want be louder loud quieter quiet softer soft"+" little bit lot much more notch computer system pc speaker speakers")?"turn the volume "+(up?"up":"down")+(Has(rest,Slight)?" a bit":""):null;
    }
    static string? Skip(string c)
    {
        // "I don't like this song, skip it" names what to do itself.
        c=Regex.Replace(c,$@"^i (?:hate|dislike|am tired of|'m tired of|am sick of) (?:this|the|that) (?:{Song}|one)(?:,| so| and)? (?:please |can you |just )*(?=skip|next|play|change)","",Opt);
        c=Regex.Replace(c,"(?<=\\b(?:next|upcoming|following)(?: very)? (?:song|track|tune|one)) (?:on|in|from|of) (?:the|this|my|that)(?: particular| current)? (?:playlist|list|album|queue)$","",Opt);
        if(Try(c,$"(?:(?:go|jump|move|skip|switch|play) ?)+(?:on )?(?:to )?the (?:{Song}) (?:that comes |that's |coming )?after (?:this(?: one| {Song})?)").Success)return "next song";
        // "Stop this one and play the next" is the same wish. "The next hit" is a song too.
        c=Regex.Replace(c,$"^(?:stop|end|quit|cut) (?:playing )?(?:this|the|that)(?: current)? (?:{Song})(?=,? and (?:then )?(?:play|go to|start|move to|put on|listen to) (?:the next|another))","skip this song",Opt);
        c=Regex.Replace(c,$"(?<=\\b(?:play|hear|start|to) (?:the |another )?(?:next|following|upcoming) )(?:hit|jam|number)$","song",Opt);
        if(!Has(c,Song+"|songs") || Has(c,"previous|last|back|name|called|list|playlist|video|by|what|who|when|which"))return null;
        // "Skip over this song and listen to the next one" is one wish in two halves.
        c=Regex.Replace(c,"(?<=skip .*),? and (?:just )?(?:then )?(?:listen to|play|go to|hear|move to|start) (?:the next(?: one| song| track| tune)?|what comes next|another(?: one| song)?)(?: instead)?$","",Opt);
        bool skip=Has(c,"skip|skipped|change|switch"),next=Has(c,Next+"|different");
        if(!skip && !next)return null;
        return Only(c,"instead comes very past passed hop hear need needing want played skipped be skip change switch next upcoming following song track tune go move play start put jump advance proceed swipe swap hit ahead forward over onto one another different new other songs") && !Has(c,"what|when|who|how|does|is|was|were|are|has|had|songs") && (!Has(c,"i") || Regex.IsMatch(c,"^i (?:need|want|would like|am needing|'m needing) ",Opt))?"next song":null;
    }
    static string? Playing(string c)
    {
        // "Lovely song, what is it", "what am I listening to".
        if(Try(c,$"(?:(?:cool|nice|great|good|lovely|beautiful|fun|love|like|i like|i love|catchy|awesome) )*(?:the |this |that )?(?:{Song}),? (?:what|which one|what song) (?:is it|is this|is that)|what am i (?:listening to|hearing)(?: right now| now| currently)?|what (?:is|are) (?:this|we listening to)(?: right now| now)? on the (?:{Speaker})|(?:the )?(?:{Song}) on the (?:{Speaker})(?: (?:right now|now))?").Success)return "what's playing";
        bool song=Has(c,Song+"|music|artist|singer|band|singing|sings|playing|listening to");
        if(!song || !Has(c,"what|what's|who|who's|which|name|title|identify|recognize") || !Has(c,"this|that|playing|coming|on|listening|hearing|current|currently|now"))return null;
        if(Has(c,"name that|play|songs|do i|video|movie|game|tv|channel|app|year|album|lyrics|words|when|about"))return null;
        if(!Has(c,Song+"|music|artist|singer|band") && !Has(c,Speaker))return null;
        if(!Only(c,"we very moment time song track tune music artist singer band singing sings sang playing listening hearing name names title called identify recognize find out being played speaker speakers headphones stereo radio coming over through that's need"))return null;
        return Has(c,"who|who's|artist|singer|sings|singing|band") && !Has(c,"what|title|name")?"who sings this":"what's playing";
    }
    // "The song Anna sent me" says which one it is. "The track pad" is no track.
    static readonly Regex Aside=new($@"\b(?:{Song}) (?:[\p{{L}}'-]+ ){{1,3}}(?:sent|told|gave|showed|wrote|made|likes?|loves?|liked|loved|shared|recommended|mentioned|played|plays|sings|sang|recorded|posted|wants|wanted|was|is|has|had|put|picked|chose|bought|found)\b(?: (?:me|us|to|for|about|on|in|last|yesterday|today|so|most|the|it|you|my|her|him|this)\b|$)|\btrack ?(?:pad|ball|suit|record|field|and field|meet)s?\b",Opt);
    static string? Play(string c)
    {
        if(c.Length>90 || Aside.IsMatch(c))return null;
        var m=Try(c,$@"(?:(?:play|put on|start|let me hear|turn on|hear|listen to) )?(?:me )?(?:the|that|a|this) (?:{Song}) (?:called|named|titled|entitled|that goes(?: like)?|that says|that starts(?: with)?|with the (?:words|lyrics)):?,? (?:like )?(?:this:? )?[""“']?(?<x>(?!(?:out|up|in|off|by|for)\b)[^""“”]{{2,60}}?)[""”']?");
        if(m.Success && Has(c,"play|put on|start|hear|turn on|listen to"))return "play "+m.Groups["x"].Value.Trim(' ',',')+" on YouTube";
        // "Start the song Penny Lane". "The song that I like" and "the song on my phone" say which one, not its name.
        m=Try(c,$@"(?:play|put on|start|let me hear|turn on|hear|listen to)(?: me)? the (?:{Song}) (?<x>(?!(?:of|immediately|title|instantly|quietly|called|named|titled|playing|played|sung|used|featured|made|written|heard|that|which|you|i|we|he|she|they|in|on|from|by|for|at|with|again|over|now|next|before|after|once|twice|please|please|is|was|where|when|and|or|to|too|loud|louder|out|up|back|we're|i'm|my|your)\b)[\p{{L}}\d][^""“”]{{1,45}})");
        if(m.Success && !Has(m.Groups["x"].Value,"again|from|playlist|album|spotify|times|loop|repeat|mode|and"))return "play "+m.Groups["x"].Value.Trim(' ',',')+" on YouTube";
        m=Try(c,@"(?:play|put on|start|turn on|hear|listen to)(?: me)? (?:the |some )?(?:music|songs?|tracks?|tunes?|something(?= by)) (?:by|of) (?<x>(?!(?:my|the|this|that|here|where|it|a|an|now|playlist|phone|spotify|youtube)\b)[\p{L}\d][\p{L}\d .'&-]{1,40}?)(?: with(?:out)? shuffle)?");
        if(m.Success)return "play songs by "+m.Groups["x"].Value+" on YouTube";
        m=Try(c,@"(?:turn on|put on|hear) (?:some )?(?<x>(?!(?:my|the|this|that|a|an|some|more|playing|playlist|up|favou?rite|better|other|music|songs|apple|youtube|amazon|google|spotify|windows|media|sound|audio|hold|background)\b)[\p{L}\d][\p{L}\d .'&-]{1,40}? (?:greatest hits|songs|music|album|tunes))");
        return m.Success?"play "+m.Groups["x"].Value+" on YouTube":null;
    }

    // ---- Alarms, timers ----
    static string? Ring(string s,string c)
    {
        bool alarm=Has(c,"alarms?"),timer=Has(c,"timers?|countdown");
        const string clock=@"(?:noon|midnight|\d{1,2}(?:[:.]\d\d)? ?(?:[ap]\.?m\.?|o'?clock)?|(?:one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)(?: (?:thirty|fifteen|forty five|o'?clock))?(?: ?[ap]\.?m\.?)?)(?: (?:tomorrow|today|tonight|in the (?:morning|afternoon|evening)|tomorrow (?:morning|afternoon|evening)|on (?:mon|tues|wednes|thurs|fri|satur|sun)day))*";
        const string span=@"(?:(?:\d{1,3}|an?|one|two|three|four|five|six|seven|eight|nine|ten|fifteen|twenty|thirty|forty five|forty|half an) (?:seconds?|minutes?|mins?|hours?))";
        const string want=@"(?:i(?:'d| would)? (?:need|want|like|have|must|wish|wish to have)(?: you)?(?: to)? )?(?:(?:please|can you|could you) )?";
        // "430am" is 4:30 am.
        s=Regex.Replace(s,@"\b(?<h>1[0-2]|[1-9])(?<m>[0-5]\d) ?(?<ap>[ap]\.?m\b)","${h}:${m} ${ap}",Opt);
        string t=After.Replace(Regex.Replace(s,"^(?:(?:please|ai|hey|so|can you|could you|will you|would you)[, ]+)+","",Opt),"");
        Match m;
        if(alarm || Has(t,"wake me|wake up")){
            if((m=Try(t,want+$@"(?:(?:set|make|create|have|put on|start) )?(?:me )?(?:an? |the |my )?alarm(?: set)?(?: (?:to|that will|that|so it))? (?:wake|wakes|get|gets) me(?: up)? (?:at|by|for) (?<w>{clock})")).Success ||
               (m=Try(t,want+$@"(?:(?:wake|get) me )?up (?:with|using) (?:an? |the |my )?alarm (?:at|by|for) (?<w>{clock})")).Success ||
               (m=Try(t,want+$@"(?:to )?be (?:woken|awake|awakened|up)(?: up)? (?:at|by) (?<w>{clock})")).Success ||
               (m=Try(t,want+$@"(?:an? |the |my )?alarm (?:to )?(?:go off|ring|sound|be set)(?: for)? ?(?:at|by|for)? (?<w>{clock})")).Success ||
               (m=Try(t,want+$@"(?:have|get) (?:an? |the |my )?alarm set (?:at|by|for) (?<w>{clock})")).Success || (m=Try(t,want+$@"(?:set|make|create|schedule) (?:an? |the )?(?<w>{clock}) alarm")).Success)return "set an alarm for "+m.Groups["w"].Value;
            // Without a time GODVIEW says what is missing.
            if(alarm && Try(t,want+@"(?:(?:set|make|create|start|turn on|use|have|get|schedule) )?(?:me )?(?:an |the |my |another |a new )?alarm(?: (?:set|to be set|on|now|for me|created|up))*").Success && Regex.IsMatch(t,"^(?:i\\b|set|make|create|start|have|get|schedule)",Opt) && !Has(t,"do|see|know|check|turn"))return "set an alarm";
        }
        if(timer){
            if((m=Try(t,want+$@"(?:(?:set|start|make|create|have|begin|run) )?(?:a |the |my )?(?:timer|countdown)(?: (?:to|that|should|will|which|is|set))* (?:go off|goes off|ring|rings|sound|end|ends|run out|stop|be up|finish)(?: in| after)? (?<w>{span})(?: from now)?")).Success ||
               (m=Try(t,want+$@"(?:(?:set|start|make|create|have) )?(?:a |the |my )?timer (?:(?:that is |that's |should be |must be |needs to be )?set (?:at|to|for)|for|of) (?<w>{span})")).Success ||
               (m=Try(t,$@"(?<w>{span}) (?:is|should be) (?:the (?:setting|time|length) (?:for|of)|what|how long) (?:the |my )?timer(?: should be(?: set(?: at| to| for)?)?)?")).Success ||
               (m=Try(t,want+$@"in (?<w>{span}),? (?:(?:set|have|make) )?(?:a |the |my )?timer (?:should |must |to |has to |needs to )?(?:go off|goes off|ring|sound|end)")).Success ||
               (m=Try(t,want+$@"(?:have )?(?:a |an )?(?<w>{span}) (?:timer|countdown)")).Success && t.StartsWith("i ",StringComparison.Ordinal))return "set a timer for "+m.Groups["w"].Value;
            if(Try(t,want+@"(?:(?:set|make|create|start|begin|use|have|get|run) )?(?:me )?(?:a |the |my |another |a new )?(?:timer|countdown)(?: (?:set|to be set|started|now|for me|up|going|running))*").Success && Regex.IsMatch(t,"^(?:i\\b|set|make|create|start|begin|have|get|run)",Opt) && !Has(t,"do|see|know"))return "set a timer";
        }
        m=Try(t,$@"(?:(?:let me know|tell me|alert me|notify me|ping me|warn me|beep) (?:when|once|after|in)|when) (?:it'?s been |it has been |after )?(?<w>{span})(?: (?:have|has|is|are) (?:passed|gone by|up|over|elapsed))?");
        if(!m.Success && t!=c && Regex.IsMatch(c,"^(?:set|start|create|make|add) .*\\b(?:alarm|timer)\\b",Opt) && Asked.IsMatch(t))return Ring(c,c)??c;
        return m.Success && (Has(t,"been|passed|gone by|elapsed|are up|have passed") || !t.StartsWith("when",StringComparison.Ordinal) && Has(t,"after|in|up|over"))?"set a timer for "+m.Groups["w"].Value:null;
    }

    // ---- Chance ----
    static string? Coin(string c)=>Has(c,"coin|coins") && Has(c,"flip|toss|throw|flipping|tossing") && !Has(c,"how|why|who|did|odds|chances?|probability|many|times|video|game|two|if") &&
        Only(c,"flip toss throw flipping tossing coin two sided side lands land tell decide let let's it which normal regular fair ordinary or wanna simulated simulate virtual fake heads tails call choose pick say choosing guess result results outcome give let's quick need want make")?"flip a coin":null;
    static string? Dice(string c)
    {
        if(!Has(c,"dice|die|dices") || !Has(c,"roll|rolls|rolling|throw|toss|shake|cast") || Has(c,"why|odds|chances?|probability|if|video|game|times"))return null;
        var side=Regex.Match(c,@"\b(?<n>\d{1,3}|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|eighteen|twenty)[- ]?sided\b|\b(?:has|with|have) (?<n>\d{1,3}|four|five|six|seven|eight|nine|ten|twelve|fourteen|sixteen|twenty) (?:sides|faces)\b",Opt);
        string rest=side.Success?c.Remove(side.Index,side.Length):c;
        var many=Regex.Match(rest,@"\b(?<n>two|three|four|five|six|[2-6])\b(?= dice)",Opt);
        if(many.Success)rest=rest.Remove(many.Index,many.Length);
        if(!Only(rest,"complete need roll rolls rolling throw toss shake cast dice die dices fake virtual simulate simulated regular normal standard result results outcome lands land number make give much many then cup table one pair let's"))return null;
        if(Has(rest,"pair"))return "roll two dice";
        if(side.Success)return $"roll a {Number(side.Groups["n"].Value)}-sided die";
        return many.Success?$"roll {many.Groups["n"].Value} dice":"roll a dice";
    }
    static string Number(string n)=>int.TryParse(n,out _)?n:(Array.IndexOf("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty".Split(' '),n)).ToString(CultureInfo.InvariantCulture);

    // ---- Lists ----
    static string? List(string c)
    {
        // The list first, in any of its words. "Chores" and "things to do" need "my", or they are about anything.
        const string name="(?<shop>(?:(?:my|the|our) )?(?:"+Shopping+") lists?|(?:my|our) list for (?:"+Shopping+"))|(?<todo>(?:(?:my|the|our) )?(?:list of (?:"+ToDo+")|(?:"+ToDo+")[- ]lists?|to[- ]do'?s))";
        var at=Regex.Match(c,@"(?<![\p{L}-])(?:"+name+@")(?![\p{L}])",Opt);
        // "I'm out of rice, put that on my list": what is used up goes on the shopping list.
        if(!at.Success && Regex.Match(c,"^(?:i'm|i am|we're|we are|i have no|we have no|i don't have any|we don't have any) .* (?:my|the|our) list$",Opt).Success && Regex.IsMatch(c,"\\b(?:out of|low on|have no|have any)\\b",Opt)){c=c[..^4]+"shopping list";at=Regex.Match(c,@"(?<![\p{L}-])(?:"+name+@")(?![\p{L}])",Opt);}
        if(!at.Success){
            // "What must I get done today", "what do I have to buy".
            if(Try(c,"what(?: kinds? of)?(?: things| stuff| else)? (?:must|do) i (?:(?:have|need|want|plan) to )?(?:do|get done) (?:today|this week)|what(?:'s| is) (?:there )?(?:left )?(?:for me )?to do today").Success)return "what's on my to-do list";
            if(Try(c,"(?:(?:recite|read|list|name) )?(?:(?:the|all|my) )*(?:items|things|stuff|what) (?:that )?(?:i'm|i am|i|do i) (?:planning|plan|going|supposed|need|have|want)(?: on)? (?:to )?(?:buy|purchase|purchasing|buying)").Success)return "what's on my shopping list";
            // "What do I need from the store", "what must I buy when I go shopping".
            if(Try(c,"what(?: all)? (?:do|did|must|should) (?:i|we) (?:have to |need to |want to )?(?:need|get|buy|pick up|go shopping for|shop for|grab)(?: to (?:go shopping for|shop for|buy|get|pick up))?(?: (?:when|if|while) (?:i|we)(?:'m| am|'re| are)? (?:go(?:ing)? )?shopping| (?:at|from) the (?:grocery store|store|supermarket|market|shop))?").Success && Has(c,"shop|shopping|store|supermarket|market"))return "what's on my shopping list";
            var buy=Try(c,"(?:do i (?:have|need) to|am i supposed to|should i|was i going to|did i need to) (?:buy|get|pick up) (?<x>(?!(?:it|this|that|these|those|them|one|a new|the)\\b)[\\p{L}][\\p{L} -]{1,25})");
            return buy.Success && buy.Groups["x"].Value.Split(' ').Length<=2 && c.Contains("buy",StringComparison.Ordinal)?$"is {buy.Groups["x"].Value} on my shopping list":null;
        }
        string list=at.Groups["shop"].Success?"my shopping list":"my to-do list";
        string l=(c[..at.Index]+"§"+c[(at.Index+at.Length)..]).Trim();
        l=Regex.Replace(l,"§ items?\\b","§",Opt);
        const string x=@"[""“']?(?<x>[\p{L}\d][^""“”§]{0,80}?)[""”']?",end="(?: (?:yet|already|too|as well|today|right now|now))*";
        Match m;
        if(Try(l,@"(?:(?:check|read|recite|list|name|go (?:over|through|though)|run through|see|hear|open|repeat|view|display|what|what's|which|are|is|have i got|do i have|the|all|of|bullet|points|to do's|things|items|stuff|everything|out|written|listed|currently|still|left|already|on|in|from|that are|i have|i put|did i put|kind|kinds) )*§(?: (?:to me|again|today|now|right now|items|for today|out loud|aloud|out))*").Success &&
            Regex.IsMatch(l,"^(?:check|read|recite|list|name|go|run|see|hear|open|repeat|view|display|what|what's|which|everything|the (?:things|items)|all|things|items|§)",Opt) && (l!="§" || c!=at.Value || c.StartsWith("my",StringComparison.Ordinal)))return "what's on "+list;
        if(Try(l,"(?:is there|do i have|have i (?:put|added|got)|are there|is) (?:any ?thing|any (?:items|things|tasks)|something)(?: left| still| to do| written)? (?:on|to|in) §(?: (?:today|now|yet))?|is § (?:empty|free|clear|done)").Success)return "what's on "+list;
        if((m=Try(l,$"(?:do i|have i) (?:already|still|got|have| )+ ?{x} (?:on|in) §{end}")).Success || (m=Try(l,$"(?:did i (?:forget|remember) to (?:put|add)|have i (?:forgotten|remembered) to (?:put|add)|(?:is|are) (?:there )?(?:any )?) ?{x} (?:on|to|in) §{end}")).Success)return Plain(m)?$"is {m.Groups["x"].Value} on {list}":null;
        if(Try(l,"what (?:all )?(?:did|have) (?:i|we) (?:put|add|added|write|written|got|have)(?: down)? (?:on|to|in) §(?: (?:so far|already|yet|today|until now))?").Success)return "what's on "+list;
        if(Try(l,"(?:what|which)(?: (?:products|purchases|groceries|foods?|goods|tasks|chores|jobs|entries|things|items))? (?:are|is|do i have|have i got) (?:on|in) §|what (?:does|do) § (?:entail|contain|include|have|say|consist of|look like)(?: (?:on it|that i should (?:get|buy|do)))?|§ (?:contains|has|includes|says|is) what|(?:say|give|tell) (?:all )?(?:of )?(?:the )?(?:points|items|tasks|things|entries|rundown|a rundown) (?:on|of|in|from) §").Success)return "what's on "+list;
        if((m=Try(l,$"(?:does )?§ (?:have|has|include|contain|consist of|say|show) {x}(?: (?:written |listed |already )?(?:on|in) it| written| listed)?{end}")).Success && (l.StartsWith("does",StringComparison.Ordinal) || c.StartsWith("§",StringComparison.Ordinal) || !Regex.IsMatch(l,"^§",Opt)) || (m=Try(l,$"(?:did|have|has) (?:i |we )?(?:put|add|added|get|got|include|included|write|remember to (?:put|add)|written) {x} (?:on|to|onto|in){end} §{end}")).Success ||
           (m=Try(l,$"(?:did|has) {x} (?:get|got|make it|made it|been (?:put|added))(?: put| added)?(?: already)? (?:on|to|onto|in) §{end}")).Success || (m=Try(l,$"is {x} (?:one of|among|part of|listed (?:on|in)|written (?:on|in)|already (?:on|in)|still (?:on|in)) §{end}")).Success)
            return Plain(m)?$"is {m.Groups["x"].Value} on {list}":null;
        l=Regex.Replace(l,"^(?:make sure|be sure|ensure)(?: that)? ","",Opt);
        if((m=Try(l,$"{x} (?:is|are|gets?) (?:added|put|written|placed|included) (?:to|on|onto|in) §{end}")).Success && c.Contains("sure",StringComparison.Ordinal))return Plain(m)?$"add {m.Groups["x"].Value} to {list}":null;
        if((m=Try(l,$"(?:i(?:'d)? (?:need|want|would like|like) )?{x} (?:(?:should|must|needs? to|has to|have to|to) be |needs? |)(?:added|put|written|placed|included)(?: down)? (?:to|on|onto|in) §{end}")).Success ||
           (m=Try(l,$"(?:add|put|include|get|note|note down|write|write down|jot down|place|stick|throw) {x} (?:to|on|onto|in|into) §(?: (?:if|unless) (?:it is already|it's not|it is not|it isn't|they aren't|they're not|they are not|i haven't|i already did|it's already|they're already)(?: (?:already|there|on it|on there|yet|added it))*)?{end}")).Success ||
           (m=Try(l,$"(?:do i have|is|are|is there) {x} on §,? if (?:not|it isn't|they aren't),? (?:please )?(?:add|put) (?:it|them|some)(?: on(?: it| there)?| to it| there)?")).Success ||
           (m=Try(l,$"(?:i(?:'m| am) (?:(?:almost |all )?out of|low on|running (?:out of|low on))|we(?:'re| are) (?:(?:almost |all )?out of|low on|running (?:out of|low on))|(?:i|we) (?:have no|don't have any|need|need some|need more))(?: more)? {x}(?: left)?,? (?:so |and )?(?:will you |can you |could you |please |would you )*(?:put|add) (?:that|it|them|those|some)(?: back| down)? (?:on|onto|to) §")).Success ||
           (m=Try(l,$"if {x} (?:isn't|is not) (?:already )?on §,? (?:then )?(?:please )?(?:go ahead and )?(?:add|put) (?:it|them)(?: on| to it| there)?")).Success ||
           (m=Try(l,$"(?:on|to) §,? (?:please )?(?:add|put|write|include) {x}")).Success)return Plain(m)?$"add {m.Groups["x"].Value} to {list}":null;
        if(Try(l,"(?:blank|blank out|make) § (?:blank|empty|clear)|blank out §|(?:clear|empty|erase|delete|remove|take|wipe|get rid of|clean)(?: out| off)? (?:(?:the )?contents of|everything (?:off|from|on|in|out)(?: of)?|all (?:of )?(?:the )?(?:items|things|entries|tasks)? ?(?:off|from|on|in)(?: of)?|(?:the )?(?:whole|entire|items (?:on|from|in)|things (?:on|from|in)|tasks (?:on|from|in))) §|cancel §").Success)return "clear "+list;
        if((m=Try(l,$"(?:on|from|off) §,? (?:please )?(?:remove|delete|take off|cross off|erase) {x}")).Success ||
           (m=Try(l,$"(?:take|remove|delete|cross|scratch|strike|check|get)(?: off| out)? {x}(?: off| out| from| of| away)+ §{end}")).Success ||
           (m=Try(l,$"i (?:no longer need|already (?:have|bought|got|did|finished)|(?:have )?(?:bought|finished)|am done with) {x},? (?:so )?(?:take|remove|cross) (?:it|them) (?:off|from) §")).Success || (m=Try(l,$"i (?:don't|do not) need {x} on §(?: any ?more| any longer| now)?")).Success)return Plain(m)?$"remove {m.Groups["x"].Value} from {list}":null;
        return null;
        // Two requests in one sentence, or a word that points at the screen, belong to other rules.
        static bool Plain(Match m)=>!Regex.IsMatch(m.Groups["x"].Value,@"^(?:it|this|that|these|those|them|everything|all|something|anything|what|which|could|can|would|should|will|an? (?:item|thing|extra)|the (?:last|first|next))\b|\b(?:and (?:add|remove|put|take|delete)|if|then|list|lists|to do to|not|also remove|possible|you|make sure|away|as i|because|since|cart|basket)\b|\b(?:and|to|on|in)$",Opt);
    }
    // "The reminders I have set" are there already. Nothing is set.
    static string? Reminders(string c)=>Waiting(Regex.Replace(c,"\\b(?:i have|i've|have i|are) set(?: up)?\\b","i have",Opt));
    static string? Waiting(string c)=>Has(c,"reminders?|remind me of|remind me about") && !Has(c,"add|set|create|make|put|delete|remove|cancel|clear|app|settings?|new|email") &&
        (Try(c,"(?:(?:read|list|check|go (?:over|through|though)|recite|hear|see|show|what|what's|which|are|is|have|i|do|the|all|of|my|any|to|do's|to do's|things|items|bullet|points|list|on|in|currently|active|pending|upcoming|left|set) )*(?:my |the )?reminders?(?: list)?(?: (?:do i have|back to me|to me|have i (?:set|got)|are (?:set|there|active|pending|coming up)|i have|for today|today|set|now|again|i set))*").Success &&
          Regex.IsMatch(c,"^(?:read|list|check|go|recite|hear|see|show|what|what's|which|my|the|all|any|do i have)\\b",Opt) ||
         Try(c,"what (?:(?:kinds?|sort) of )?(?:(?:things|stuff|items) )?(?:are|were|did|do|have) (?:you|i) (?:(?:supposed|going|meant|asked?|have|want|wanted|told|tell|set)(?: you)? )*(?:to )?remind me (?:of|about)(?: today)?").Success)?"what reminders do I have":null;

    // ---- Numbers, words, money, weather ----
    static string? Units(string c)
    {
        const string one=@"(?<{0}>(?:fluid |square |cubic |metric |nautical )?[a-z]{{1,14}}(?: per hour)?)";
        string A=string.Format(CultureInfo.InvariantCulture,one,"a"),B=string.Format(CultureInfo.InvariantCulture,one,"b");
        const string n="(?:an? |one |1 )?";
        var m=Try(c,$@"(?:(?:need|want|how) (?:to |do (?:i|you) |can i )?)?(?:convert|converting|change|turn) {n}{A} (?:to|into) {n}{B}|(?:(?:need|the|what's|what is|a|find) )*(?:conversion|ratio)(?: rate| factor)? (?:between|from|of|for) {n}{A} (?:and|to|into) {n}{B}|{n}{A} (?:to|into) {n}{B} conversion|how do(?:es)? {n}{A} (?:convert|compare|translate) to {n}{B}");
        if(!m.Success)m=Try(c,$@"{A} (?:to|into|in) {B}");
        string? from=null,to=null;
        if(m.Success){from=m.Groups["a"].Value;to=m.Groups["b"].Value;}
        else if((m=Try(c,$@"(?:(?:the|what's|what is|correct|right|total|a) )*(?:number|amount) of {B} (?:in|per|to) {n}{A}")).Success){from=m.Groups["a"].Value;to=m.Groups["b"].Value;}
        else if((m=Try(c,$@"how many {B} (?:will |would |does it take to |do i need to |(?:are|is) needed to |it takes to )?(?:makes?|equals?|equal|fit in(?:to)?|go in(?:to)?|are equal to|per|in|to) {n}{A}")).Success){from=m.Groups["a"].Value;to=m.Groups["b"].Value;}
        if(from==null || to==null)return null;
        string ask=$"how many {to} in 1 {from}";
        return QuickNumbers.Convert(ask)!=null?ask:null;
    }
    static string? Spell(string c)
    {
        var m=Try(c,@"(?:(?:the|a|what's|what is|what's the|proper|correct|right|exact) )*(?:spelling (?:of|for)|way to spell|way of spelling|spell(?=:))(?: the (?:word|name))?[,:]? [""“']?(?<w>[\p{L}'-]{2,30})[""”']?|(?:need |want )?(?:help |with |me )*(?:to spell|spelling|how to spell|how do (?:i|you) spell|how (?:is|would (?:i|you) spell)|how you spell)(?: the (?:word|name))?[,:]? [""“']?(?<w>[\p{L}'-]{2,30})[""”']?(?: spelled)?|how (?:is|do they spell) [""“']?(?<w>[\p{L}'-]{2,30})[""”']? spelled");
        if(!m.Success)m=Try(c,@"i need help (?:with )?spelling(?: the (?:word|name))?[,:]? [""“']?(?<w>[\p{L}'-]{2,30})[""”']?");
        return m.Success && !Regex.IsMatch(m.Groups["w"].Value,"^(?:it|this|that|words?|check|checker|mistakes?|errors?|bee|better|correctly|on|off|here|names?|things?)$",Opt)?"how do you spell "+m.Groups["w"].Value:null;
    }
    static string? Rate(string c)
    {
        if(!Regex.IsMatch(c,@"\$|\b(?:dollars?|usd|euros?|eur|pounds?|gbp|yen|jpy|pesos?|mxn|cad|aud|rupees?|inr|francs?|chf|yuan|cny)\b",Opt))return null;
        string s=Regex.Replace(c,@"\bexhange\b","exchange",Opt);
        s=Regex.Replace(s,@"\$ ?(?<n>\d[\d,.]*)(?: (?:usd|us dollars?|us|dollars?))?(?= |,|$)","${n} us dollars",Opt);
        // The money that is wanted first: "in Canadian dollars, what is 30 dollars", "35 yen equals how many dollars".
        var m=Try(s,@"in (?<b>[a-z ]+?),? (?:what|how much)(?:'s| is| are| does) (?<a>\d[\d,.]* [a-z ]+?)(?: (?:worth|equal|be))?|(?<a>\d[\d,.]* [a-z ]+?) (?:equals?|is|are|makes?|gets me|is worth|are worth|converts to) (?:how (?:many|much)(?: in)?|what in) (?<b>[a-z ]+)|(?:what is |what's )?(?:the )?(?:conversion|value|worth) (?:of|for) (?<a>\d[\d,.]* [a-z ]+?) (?:in|to|into) (?<b>[a-z ]+)|(?:please )?convert (?<a>\d[\d,.]* [a-z ]+?) (?:to|into|in) (?<b>[a-z ]+)|how much is (?<a>\d[\d,.]* [a-z ]+?) in (?<b>[a-z ]+)|(?:(?:what's|what is|the|current|exchange|rate|rates|between|for|of) )*(?<a>[a-z ]+?) (?:and|to|vs|versus) (?<b>[a-z ]+?)(?: exchange rate)?");
        if(!m.Success || !m.Value.Any(char.IsDigit) && !Has(s,"exchange|rate|rates"))return null;
        string a=m.Groups["a"].Value.Trim(),b=m.Groups["b"].Value.Trim();
        if(!a.Any(char.IsDigit))a="1 "+a;
        return QuickWords.Rate($"how much is {a} worth in {b}",null)!=null?$"how much is {a} worth in {b}":null;
    }
    static string? Weather(string c)
    {
        c=Regex.Replace(c,"\\b(?:climate(?= (?:like|in|today|now|right now|outside)\\b)|(?:atmospheric|outside|outdoor) conditions?)","weather",Opt);
        if(!Has(c,"weather|forecast") || Has(c,"app|widget|page|site|channel|song|there|yesterday|last|was|storm|report on|video") || Regex.IsMatch(c,"^(?:do|did) (?:you|they|we) (?:like|love|hate|enjoy)\\b",Opt))return null;
        var m=Try(c,@"(?<l>.*\b(?:weather|forecast)\b.*?)(?: (?:in|for|at|around|near) (?<p>(?!(?:the|my|this|that|store|for|today|tomorrow|tonight|now|right|(?:mon|tues|wednes|thurs|fri|satur|sun)day|next|noon)\b)[\p{L}][\p{L} .,'-]{1,30}?))?(?<d> (?:today|tomorrow|tonight|this week|this weekend|now|right now))?");
        if(!m.Success || !Only(m.Groups["l"].Value,"info information predicted projected suppose supposed current weather forecast kind sort type state outlook report status condition conditions happening going doing like look looking looks expect expected outside up give report update latest be about with"))return null;
        string p=m.Groups["p"].Value,d=m.Groups["d"].Value.Trim();
        if(p!="" && Regex.IsMatch(p,@"\b(?:and|or|if|is|will|when|what|to|who)\b",Opt))return null;
        return "what's the weather"+(p==""?"":" in "+p)+(d is "" or "now" or "right now"?"":" "+d);
    }
    // One day of the calendar. "Meetings today" goes where "what's on my calendar today" goes.
    static string? Plans(string c)
    {
        if(!Has(c,Calendar+"|meetings?|appointments?|appoints") || Has(c,"add|put|create|make|book|schedule (?:a|an|the|my|me)|cancel|clear|move|change|reschedule|room|rooms|space|notes|link|join|start a|agenda for the"))return null;
        var m=Regex.Match(c,@" ?\b(?:for |on )?(?<d>today's|today|tomorrow's|tomorrow)\b",Opt);
        if(!m.Success || !QuickWords.LooksAtDay(c))return null;
        string rest=(c[..m.Index]+" "+c[(m.Index+m.Length)..]).Trim();
        return Only(rest,"calendar schedule agenda diary meeting meetings appointment appointments appoints event events anything something scheduled supposed attend time start starts begin begins happen happens planned going be list look see read check busy many")
            && Has(c,"i|my|meetings?") && !Has(rest,"with|where|who")?"what's on my calendar "+m.Groups["d"].Value.Replace("'s",""):null;
    }
}
