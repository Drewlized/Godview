using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// The same pages for freer words: a day of the calendar, an appointment by name, food somewhere, what people say about a place,
// a flight, the traffic on a way, and how long a trip takes. Only an address is made. Nothing on the page is pressed.
internal sealed partial record QuickPage
{
    static QuickPage? Asked(string s,DateTime now)
    {
        string c=Regex.Replace(Meanings.Core(s.ToLowerInvariant()),"^what(?:s|'s) ","what's ",Opt);
        if(c.Length is <6 or >160)return null;
        var got=DayOf(c,now)??Appointment(c)??Holidays(c)??Flight(c)??Way(c)??Lasts(c)??Food(c)??Reviews(c);
        if(got==null && Regex.Replace(c,"^i (?:need|want|would like)(?: to)? (?=(?:some |the )?(?:directions|way|route|traffic|nearest|closest))","",Opt) is var need && need!=c)return Trip(need)??Places(need)??Way(need);
        if(got!=null || c.Equals(s,StringComparison.OrdinalIgnoreCase))return got;
        // Only the words around it were new: "I would love to know the closest gas station". A new event or a shop search isn't taken from here.
        return Trip(c)??Places(c)??Recipe(c)??Travel(c)??Around(c);
    }
    static bool All(string s,string known){var k=known.Split(' ').ToHashSet();return s.Split([' ',','],StringSplitOptions.RemoveEmptyEntries).All(k.Contains);}

    // ---- "Do I have anything on my calendar for March 21st" ----
    static QuickPage? DayOf(string c,DateTime now)
    {
        if(!Regex.IsMatch(c,@"\b(?:"+Meanings.Calendar+"|meetings?|appointments?|appoints|events)\\b|^(?:do i have|have i got|is there|are there) (?:any ?thing|something|any plans?|plans?)(?: (?:scheduled|planned|going on|on|booked|set))? (?:for |on )|^what (?:do i have|have i got) (?:going on|planned|scheduled|on|coming up) ",Opt) || Regex.IsMatch(c,@"\b(?:add|put|create|make|book|cancel|clear|move|change|reschedule|room|rooms|space|outlook|set (?:a|an|up))\b",Opt))return null;
        const string month="january|february|march|april|may|june|july|august|september|october|november|december",week="monday|tuesday|wednesday|thursday|friday|saturday|sunday";
        var m=Regex.Match(c,$@" ?\b(?:for |on |of )?(?:the )?(?<d>(?<s>\d{{1,2}}/\d{{1,2}}(?:/\d{{2,4}})?)|(?:{week}),? the (?<n>\d{{1,2}})(?:st|nd|rd|th)|(?:{month}) (?:the )?(?:\d{{1,2}}(?:st|nd|rd|th)?|(?:twenty |thirty )?(?:first|second|third|fourth|fifth|sixth|seventh|eighth|ninth)|tenth|eleventh|twelfth|thirteenth|fourteenth|fifteenth|sixteenth|seventeenth|eighteenth|nineteenth|twentieth|thirtieth)|\d{{1,2}}(?:st|nd|rd|th)(?: of (?:{month}))?|(?:this |next )?(?:{week}))(?:'s)?\b",Opt);
        if(!m.Success)return null;
        string rest=(c[..m.Index]+" "+c[(m.Index+m.Length)..]).Trim();
        if(!All(rest,"what what's is are was do does did i have i've got my the any anything something a an some calendar schedule agenda diary meeting meetings appointment appointments appoints event events entry entries item items plan plans thing things set scheduled planned on for in at to of there going happening read show see check look list busy free how many me tell am will be coming up that like where have scheduled show shows") ||
            !Regex.IsMatch(rest,"^(?:what|is|are|do|did|have|any|anything|read|show|see|check|look|list|how|am|my|the|where|does)\\b",Opt))return null;
        // "Thursday the 14th" is the next 14th that is a Thursday. "12/03" is read as the US writes it, and the page and the answer name the day.
        if(m.Groups["s"].Success){
            if(System.Globalization.CultureInfo.CurrentCulture.Name is not "en-US" || !DateTime.TryParse(m.Groups["s"].Value,En,out var written))return null;
            return OnDay(m.Groups["s"].Value.Count(x=>x=='/')==1 && written.Date<now.Date?written.AddYears(1):written);
        }
        if(m.Groups["n"].Success){
            int n=int.Parse(m.Groups["n"].Value,En);string on=Regex.Match(m.Groups["d"].Value,"^\\w+",Opt).Value;
            for(int k=0;k<370;k++){var at=now.Date.AddDays(k);if(at.Day==n && at.DayOfWeek.ToString().Equals(on,StringComparison.OrdinalIgnoreCase))return OnDay(at);}
            return null;
        }
        if(QuickDates.Ahead(Regex.Replace(m.Groups["d"].Value,"^the ","",Opt),now.Date) is not {} day)return null;
        return OnDay(day);
    }
    static QuickPage OnDay(DateTime day)=>new($"https://calendar.google.com/calendar/u/0/r/day/{day.Year}/{day.Month}/{day.Day}","your calendar",$"Here’s {day.ToString("dddd, MMMM d",En)} in Google Calendar.");
    /// <summary>Today or tomorrow, for when no calendar is open on the screen.</summary>
    internal static QuickPage OneDay(DateTime day,string name)=>new($"https://calendar.google.com/calendar/u/0/r/day/{day.Year}/{day.Month}/{day.Day}","your calendar",$"No calendar was open, so here’s {name} in Google Calendar. If you use another one, say its name to open it.");

    // "What time is my meeting with Robin", "is pottery on my calendar", "have I added the vet's appointment to my calendar".
    static QuickPage? Appointment(string c)
    {
        const string who=@"(?<x>(?!(?:it|this|that|them|him|her|you|the|a|an|my|on|in|today|tomorrow|everyone|me)\b)[\p{L}][\p{L}'&-]*(?: (?!(?:scheduled|today|tomorrow|for|on|at|start|starts|begin|supposed|this|next|planned|set|happening|yet|already|is)\b)[\p{L}'&-]+){0,2})";
        const string end=@"(?: (?:scheduled|planned|set|supposed to (?:start|be|begin|happen)|happening|start|starts|begin|begins|be|for|on|at|today|tomorrow|this week|now|yet|already))*";
        if(Regex.IsMatch(c,@"\bwith (?:any|some|every)(?:one|body)\b",Opt))return null;
        var m=Regex.Match(c,$"^(?:exactly )?(?:(?:for |at )?(?:what time|when|what day|which day)(?:'s| is| does| was)|is|do i have|if i have|when's) (?:my |the |our |a |an )?(?:next )?(?:meeting|appointment|call|interview|lunch|dinner) with (?:the )?{who}{end}$",Opt);
        if(!m.Success)m=Regex.Match(c,$"^(?:do i have|are there) (?:any |a )?(?:meetings?|appointments?|calls?)(?: (?:coming up|scheduled|planned|set up|set))? with {who}{end}$|^(?:what time|when) am i (?:meeting|seeing)(?: with)? {who}{end}$",Opt);
        string x=m.Groups["x"].Value;
        if(!m.Success){
            m=Regex.Match(c,@"^(?:(?:is|are) (?:the |my )?(?<x>[\p{L}][\p{L} '-]{1,30}?) (?:on|in|added to|marked (?:on|in)|saved (?:on|in)) my (?:"+Meanings.Calendar+@")|(?:did|have) i (?:gotten around to |remember to |ever )?(?:put|add|added|adding|adding|set|schedule|scheduled|enter|entered|write|written)(?: down)? (?:the |my |a )?(?<x>[\p{L}][\p{L} '-]{1,30}?) (?:on|in|to|into) my (?:"+Meanings.Calendar+@")|(?:what|which) (?:day|date|time) (?:did i (?:set|put|add|schedule)|is|have i (?:set|put))(?: (?:on|in) my (?:"+Meanings.Calendar+@"))? (?:for )?(?:the |my )?(?<x>[\p{L}][\p{L} '-]{1,30}?)(?: (?:on|in) my (?:"+Meanings.Calendar+@"))?)(?: (?:yet|already))?$",Opt);
            if(!m.Success || !Regex.IsMatch(c,@"\b(?:"+Meanings.Calendar+@")\b",Opt))return null;
            x=m.Groups["x"].Value;
        }
        x=Regex.Replace(Regex.Replace(x,"'s\\b","",Opt)," (?:appointment|reservation)$","",Opt).Trim();
        return x.Length<2 || Regex.IsMatch(x,@"^(?:anything|something|there|it|this|that|any|events?|meetings?|next|today|what)\b",Opt)?null:new("https://calendar.google.com/calendar/u/0/r/search?q="+Esc(x),"your calendar",$"Here’s what Google Calendar finds for {x}.");
    }
    // For a form that the AI model filled in. MeantForm has checked every word against what the person said.
    internal static QuickPage OnCalendar(string name)=>new("https://calendar.google.com/calendar/u/0/r/search?q="+Esc(name),"your calendar",$"Here’s what Google Calendar finds for {name}.");
    internal static QuickPage Find(string words)=>Google(words)!;
    internal static QuickPage RouteTo(string to)
    {
        var by=Regex.Match(to,@" (?:by|on|using|taking) (?:the |a )?(?<by>bus|car|train|bike|foot|subway)$",Opt);
        string b=by.Success?to[..by.Index]:to,mode=by.Groups["by"].Value.ToLowerInvariant() switch{"bus" or "train" or "subway"=>"transit","car"=>"driving","bike"=>"bicycling","foot"=>"walking",_=>""};
        return new("https://www.google.com/maps/dir/?api=1&destination="+Esc(b)+(mode==""?"":"&travelmode="+mode),"Google Maps",$"Here’s the way to {b}, with the travel time.");
    }
    internal static QuickPage Nearby(string x)=>new("https://www.google.com/maps/search/?api=1&query="+Esc(Regex.IsMatch(x,@"\b(?:in|near|around|nearest|closest)\b",Opt)?x:x+" near me"),"Google Maps",$"Here’s the map for {x}.");
    // Outside the US the clock alone doesn't know it. The answer for the US comes from QuickDates.
    static QuickPage? Holidays(string c)=>c=="what is the next holiday"?Google("next public holiday"):null;

    // ---- Flights ----
    static QuickPage? Flight(string c)
    {
        if(!Regex.IsMatch(c,@"\bflight\b",Opt) || Regex.IsMatch(c,@"\b(?:simulator|book|buy|cancel|change|cheap\w*|price|cost|mode|game|attendant|if|email|board|boarding|seat|bag|check in)\b",Opt))return null;
        const string line="delta|united|american(?: airlines)?|aa|southwest|jet ?blue|spirit|frontier|alaska(?: airlines)?|hawaiian|virgin(?: (?:airlines|atlantic))?|british airways|lufthansa|air france|klm|emirates|qatar(?: airways)?|ryanair|easyjet|air canada|qantas|allegiant|etihad|turkish airlines|iberia|aer lingus|singapore airlines|cathay pacific|swiss|westjet|aeromexico|copa|avianca|latam|tap";
        var m=Regex.Match(c,$@"\b(?:(?<l>{line}) flight(?: (?:number )?(?<n>(?:[a-z]{{2}} ?)?\d{{1,4}}))?|flight (?:number )?(?<n>[a-z]{{2}} ?\d{{1,4}}|\d{{2,4}})|(?<n>[a-z]{{2}}\d{{1,4}}) flight)\b",Opt);
        if(!m.Success)return null;
        string rest=Regex.Replace(c.Remove(m.Index,m.Length),"^'s | 's ","",Opt);
        if(!All(rest,"what what's is are has the my our a status of for on time running late delayed delay landed left departed arrived arrive arriving arrives going to be yet with news update latest where when will does do i have it it's this state about in still scheduled there word info on gotta an any expected delays arrival departure landing give show tell due as's leave leaving land landing take off taken") || !Regex.IsMatch(rest,@"\b(?:what|what's|is|has|status|where|when|will|does|delayed|delays|are)\b",Opt))return null;
        string x=(m.Groups["l"].Value+" flight "+m.Groups["n"].Value).Trim().Replace("aa flight","american airlines flight");
        // Without a number the page asks for it itself.
        return Google(x+" status");
    }

    // ---- Traffic on a way, and how long a trip takes ----
    static QuickPage? Way(string c)
    {
        if(Regex.IsMatch(c,"^(?:what does|how does|how is|how's|how bad is) my commute(?: (?:look|looking))?(?: like)?(?: (?:today|now|right now|this morning|home|to work))*$",Opt))return new("https://www.google.com/maps/@?api=1&map_action=map&layer=traffic","Google Maps","Here’s the traffic map.");
        if(!Regex.IsMatch(c,@"\btraffic\b",Opt) || Rejects(c) || Regex.IsMatch(c,@"\b(?:network|websites?|web|site|data|server|air|lights?|cones?|tickets?|internet|game|blog|store|page|app|video|channel|jam song|more traffic|increase|drive traffic|get traffic|law|school|sign|signs|cop|stop|accident lawyer|human|drug|bots?|users?|visitors?|foot|affects?|affecting|avoid\w*|influences?|causes?|caused|reduces?|reduced|pollution|impact|garage|noise|laws?)\b|^how (?:does|do|did) (?!.*\blook)|^can (?!i |you |we )",Opt))return null;
        if(!Regex.IsMatch(c,@"^(?:how(?! (?:long|many|far|do|can|to)\b)|what|is|are|will|does|give|any|a|can|the|traffic|on (?:the|my) way|there)\b",Opt) || Regex.IsMatch(c,@"^(?:there (?:is|was)|the traffic (?:is|was)|traffic (?:is|was))\b",Opt))return null;
        const string own=@"\b(?:my (?:way|route|commute|work route|drive)|(?:way|route|drive|commute) (?:to|from) (?:work|school|home|the office)|(?:to|from) (?:work|home)|on the way|around here|near me)\b";
        if(Regex.IsMatch(c,@"\bon (?:the|my) way to (?!work|school|home|the office)\S",Opt)==false && Regex.IsMatch(c,own,Opt))
            return new("https://www.google.com/maps/@?api=1&map_action=map&layer=traffic","Google Maps","Here’s the traffic map.");
        // A road, a town or a building follows one of these.
        var p=Regex.Match(c,@"\b(?:to|into|on|in|near|nearest|from|through|around|at|for|heading to|by|going) (?!(?:the (?:way|moment|morning|evening|next)|be|know|see|get|expect|this|that|it|my|\d)\b)(?:the )?[\p{L}]",Opt);
        if(!p.Success)return null;
        if(Regex.IsMatch(c,@"\bbetween here and (?:work|home)\b",Opt))return new("https://www.google.com/maps/@?api=1&map_action=map&layer=traffic","Google Maps","Here’s the traffic map.");
        string x=Regex.Replace(Topic(c),@"^(?:(?:how|bad|heavy|slow|fast|busy|good or bad|much|will|be|there|a|an|is|does|do|can|i|expect|looks?|like|going|to|generally|good|or|on the way|what|update|for|current|the update on|on) )+(?=\S)","",Opt);
        x=Regex.Replace(x,@"\b(?:look(?:ing)?s?|be) like\b|\bgoing to be\b","",Opt);x=Regex.Replace(x,@"\s+"," ").Trim();
        x=Regex.Replace(x,@"^(?:the )?traffic (?:(?:really |very |too )?(?:bad|heavy|slow|busy|light|good|moving|backed up)|any (?:good|better|worse)) (?=(?:on|in|at|to|into|going|from|near|around|by|through|heading)\b)","traffic ",Opt);
        if(!Regex.IsMatch(x,@"\btraffic\b",Opt))x="traffic "+x;
        return x.Length>150 || Vague(x[..Math.Min(60,x.Length)])?null:Google(x);
    }
    const string Spot=@"\b(?:building|tower|bridge|square|stadium|arena|center|centre|airport|station|beach|bank|mall|park|zoo|museum|downtown|theater|theatre|church|school|university|college|hospital|hotel|casino|store|market|restaurant|office|library|gym|pier|port|harbor|lake|falls|monument|memorial|garden|gardens|walmart|costco|target|starbucks|mcdonald'?s|ikea|texaco|shell|chevron|walgreens|cvs|home depot|lowe'?s|best buy|kroger|safeway|aldi|staples|burger king|taco bell|subway|wendy'?s|chipotle|disneyland|disney world|six flags)\b";
    static QuickPage? Lasts(string c)
    {
        var how=Regex.Match(c,@"^how (?:do|can|would|should) (?:i|we|you) (?:get|go|drive|walk|travel) (?:to|from (?<a>.+?) to) (?<b>(?:(?! for ).)+?)(?: (?:by|on|using|taking) (?:the |a )?(?<by>bus|car|train|bike|foot|subway))?(?: from here)?$",Opt);
        var m=how.Success?how:Regex.Match(c,@"^(?:(?:about |approximately )?(?:how long|(?:the |my )?(?:travel|drive|driving) time|(?:what's|what is) the (?:travel|drive|driving) time|how many (?:minutes|hours)|how much time|what time)|(?:the )?(?:approximate )?(?:amount of |length of )?time)(?: (?:the trip|the drive|the ride|the journey|my trip|will|would|does|do|should|it|i|we|take|takes|me|us|need|be|is|am|are|to|going|gonna|can|expect))* (?:(?:get|go|drive|walk|travel|arrive|arriving|reach|away|be|make it|ride) ?)*(?:to |at |from |(?=downtown)|until (?:i|we) (?:reach|get to|arrive at) |till (?:i|we) (?:reach|get to|arrive at) )(?:(?<a>.+?) to )?(?:get to |reach )?(?<b>.+?)(?: (?:by|taking|on|using|if i take|riding) (?:the |a )?(?<by>bus|car|train|bike|foot|subway))?(?: from here)?$",Opt);
        if(!m.Success || Regex.IsMatch(c,@"\b(?:meeting|class|movie|flight|cook|bake|level|charge|download|charged|update|sleep|show|game|finish|price|goal|weight|level|page|document|settings|menu|considering|wait|waiting|before|after|seated|table)\b|\bthe target\b|"+NoTrip+"|^what time is it\\b|^(?:the )?time (?:to|for) (?!.*\\b(?:take|is|needed|will)\\b)|\\b(?:app|program|tab|menu|folder|website|section|button)$",Opt))return null;
        string a=m.Groups["a"].Value,b=Regex.Replace(Regex.Replace(m.Groups["b"].Value.Trim(),"^(?:the|get|go) (?=downtown)","",Opt),"(?: (?:be|take|right now|now|today|currently|at the moment))+$","",Opt);
        bool Real(string x)=>Regex.IsMatch(x,Spot,Opt) || QuickPlaces.Known(Regex.Replace(x,"^the ","",Opt));
        // "How long will it take to get to Denver": a name without "the" or "a" is a place, a word such as "sleep" isn't.
        bool named=Regex.IsMatch(c,@"^how (?:long|much time|many (?:minutes|hours)) (?:will|does|would|is|it) (?:it|this|will)(?: going to)? take (?:for )?(?:me |us |for me |for us )?to (?:get|drive|walk|travel) to ",Opt) || Regex.IsMatch(c,"^(?:the |my )?(?:travel|drive|driving) time to ",Opt) || Regex.IsMatch(c,"^how long (?:will|is|would) (?:the |my )?(?:trip|drive|ride|journey) to ",Opt);
        bool Name(string x)=>named && x.Split(' ').Length<=3 && !Regex.IsMatch(x,@"^(?:the|a|an|my|your|this|that|it|its|level|page|stage|step|sleep|know|bed|done|work out|zero|inbox|version|chapter|lesson|part|end|start|top|bottom|full|max|\d+)\b",Opt);
        bool Nearest(string x)=>Regex.IsMatch(x,"^(?:the )?(?:nearest|closest) \\p{L}",Opt);
        if(!Real(b) && !Name(b) && !Nearest(b) || a!="" && !Real(a) || Vague(b) || Inside(b) || b.Split(' ').Length>8)return null;
        string by=m.Groups["by"].Value.ToLowerInvariant() switch{"bus" or "train" or "subway"=>"transit","car"=>"driving","bike"=>"bicycling","foot"=>"walking",_=>Regex.IsMatch(c,@"\bwalk\b",Opt)?"walking":""};
        return new("https://www.google.com/maps/dir/?api=1"+(a==""?"":"&origin="+Esc(a))+"&destination="+Esc(b)+(by==""?"":"&travelmode="+by),"Google Maps",$"Here’s the way {(a==""?"":"from "+a+" ")}to {b}, with the travel time.");
    }

    // ---- Something to eat, and what people say about a place ----
    static QuickPage? Food(string c)
    {
        const string place="(?:restaurants?|places?|spots?|joints?|eateries|diners?|dinner places?|lunch places?|dining|bars?)",ask=@"(?:(?:what|what's|which|where|are|is|there|any|some|the|a|an|few|i'm|am|looking|name|local|love|would|give|list|of|pull|up|find|recommend(?:ations?)?|locate|love to|like|reccomendations|suggest(?:ions?)?|for|can|could|you|i|we|need|want|know|have|good|great|best|top|nice|fantastic|decent|amazing|cheap|me|to|go|get|reviews|show|search|look|looking|name) )*";
        const string kind=@"(?<x>(?!(?:to|for|that|this|good|best|some|any|the|a|in|near|me|it|my|and)\b)[\p{L}]+(?: [\p{L}]+){0,2}?)",near=@"(?: (?:in|around|near) (?<p>(?!(?:the|my|this|that|a|an|me|here)\b)[\p{L}][\p{L} .'-]{1,30}?))",open="(?: (?:tonight|today|now|right now|open(?: (?:now|tonight|late))?|near me|nearby|around here|please))*";
        // "Where shall we go for dinner".
        if(Regex.IsMatch(c,"^where (?:should|shall|can|could) (?:we|i) (?:go (?:to |for )?)?(?:eat|dinner|lunch|breakfast)(?: (?:out|tonight|today|now|at))*$",Opt))return new("https://www.google.com/maps/search/?api=1&query=restaurants%20near%20me%20open%20now","Google Maps","Here’s the map for restaurants near you.");
        if(!Regex.IsMatch(c,@"\b(?:restaurants?|places?|spots?|food|eat|dine|dinner|lunch)\b",Opt) || Regex.IsMatch(c,@"\b(?:reservation|book|table|called|closed?|in this|holders?|place ?holder|marketplace|first|save|work|park|cook|make|calories|dog|cat|my)\b",Opt))return null;
        string town=c;var e=Regex.Match(c,near+open+"$",Opt);string p="";
        if(e.Success && QuickPlaces.Known(e.Groups["p"].Value)){p=e.Groups["p"].Value;c=c[..e.Index];}
        else c=Regex.Replace(c,open+"$","",Opt);
        // "Does Memphis have a nice spot that serves ribs".
        var d=Regex.Match(c,@"^(?:does|do) (?<p>[\p{L} .'-]{3,30}?) have ",Opt);
        if(p=="" && d.Success && QuickPlaces.Known(d.Groups["p"].Value)){p=d.Groups["p"].Value;c="are there "+c[d.Length..];}
        string x="";
        var m=Regex.Match(c,$"^{ask}{place} (?:(?:that|which) )?(?:to (?:get|eat|have|find|buy)|serves?|serving|(?:that |which )?(?:has|have|sells?|make)|with|for) (?:(?:the|some|good|best|great|really) )*{kind}(?: (?:at|from))?$",Opt);
        // "A place that has snow": other things than food are had, so a town has to be named then.
        if(m.Success && (p!="" || Regex.IsMatch(c,@"\b(?:serves?|serving|to (?:get|eat))\b",Opt)))x=m.Groups["x"].Value;
        else if((m=Regex.Match(c,$"^{ask}{kind} {place}$",Opt)).Success && Regex.IsMatch(m.Groups["x"].Value,@"^(?:thai|chinese|mexican|italian|indian|asian|southeast asian|mediterranean|japanese|greek|korean|vietnamese|french|spanish|turkish|cuban|ethiopian|lebanese|vegan|vegetarian|seafood|sushi|pizza|burger|steak|bbq|barbecue|breakfast|brunch|dinner|lunch|clam|taco|ramen|noodle|chicken|wings?|sandwich|fast food|family|romantic)$",Opt))x=m.Groups["x"].Value+" restaurants";
        else if(Regex.IsMatch(c,$"^{ask}(?:restaurants?(?: recommendations?| suggestions?| ideas?)?(?: for me| to me)?|(?:good )?food|(?:places? |somewhere )?to (?:eat|dine)|eat|go to eat)$",Opt) && Regex.IsMatch(c,@"^(?:where|what|which|any|are|recommend|suggest|give|find|show|good|i need|pull|list|can)\b",Opt) && (p!="" || !Regex.IsMatch(c,"^(?:give|find|show)(?: me)? (?:some )?food$|^what (?:food|can i eat|do i want)",Opt)))x="restaurants";
        if(x=="" || Vague(x) || PageAnswer.OnScreen(x) || Regex.IsMatch(x,@"\b(?:money|time|work|help|files?|food|delivery|takeaway|parking|wifi|jobs?|kids|sale|rent|hotels?|gas|clothes|shoes|visit|live|stay|see|go|park|sleep|study|look|start|click|people|them|him|her)\b",Opt))return null;
        return new("https://www.google.com/maps/search/?api=1&query="+Esc(x+(p==""?" near me":" in "+p)+(Regex.IsMatch(town,@"\b(?:open|tonight)\b",Opt)?" open now":"")),"Google Maps",$"Here’s the map for {x}{(p==""?" near you":" in "+p)}.");
    }
    static QuickPage? Reviews(string c)
    {
        const string x=@"(?:the |a )?(?<x>(?!(?:it|this|that|these|those|my|your|our|his|her|their|they|you|me|i|we|there|good|bad|any|some|new|latest|customer|code|peer|book|movie)\b)[\p{L}\d][\p{L}\d .'&-]{1,45}?)";
        if(Regex.IsMatch(c,@"\b(?:write|post|leave|delete|submit|pull request|code|document|repo|draft|changes?|essay|app|extension|page|paper|on amazon|summari[sz]e|read)\b",Opt))return null;
        var m=Regex.Match(c,$@"^(?:(?:are|is) the reviews? (?:for|of|on|at) {x} (?:good|bad|any good|ok|okay)|(?:has|have|does|did|do) {x} (?:gotten|got|get|have|had|received) (?:any )?(?:good|bad|great|decent|nice) (?:reviews?|ratings?)(?: (?:lately|recently))?|what (?:do|did) (?:the )?(?:people|critics|food critics|reviewers|customers|others|diners) (?:say|think) (?:about|of) {x}|what (?:rating|score|grade|reviews?)(?:s)? (?:do|did|does|has) (?:the )?(?:critics|people|customers|reviewers) (?:give|given|gave) {x}|how many (?:stars|michelin stars) does (?!the |a |an ){x} have|(?:how|what) (?:are|is) the (?:average )?(?:reviews?|ratings?) (?:for|of) {x}|(?:what are|what's|what is|how are|see|read) the (?:reviews?|ratings?) (?:like )?(?:for|of) {x}(?: like)?|are there (?:any )?(?:good |bad |negative |positive )?(?:reviews?|ratings?) (?:for|of|on) {x}|how are (?:those |the )?{x} (?:reviews|ratings)(?: (?:looking|like))?|what's the (?:average )?(?:reviews?|ratings?) (?:for|of) {x}|{x} (?:restaurant )?reviews|(?:how )?(?:are )?(?:the )?(?:reviews?|ratings?) (?:are )?(?:for|of|at) {x}(?: (?:good|bad|okay|ok))?|how (?:good|bad) (?:are|is) the (?:reviews?|ratings?) (?:for|of) {x}|(?:reviews?|feedback|opinions) (?:for|of|about|on) {x})$",Opt);
        if(!m.Success)return null;
        string w=m.Groups["x"].Value.Trim();
        return Vague(w) || PageAnswer.OnScreen(w) || w.Split(' ').Length>7 || Regex.IsMatch(w,@"^(?:movies|restaurants|places|hotels|books|games|products|items|apps|repo|repository|show|open|find|check|go|scroll|click|what|how|see|more|all|sort|filter|read)\b",Opt)?null:Google(w+" reviews");
    }
}
