using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// More pages that answer a request: mail from one person, the calendar for a week or one appointment, trains and flights,
// events, places and news in freer words. Only an address is made here. Nothing on the page is pressed.
internal sealed partial record QuickPage
{
    // What may stand before and after without changing the request.
    static string Bare(string s)
    {
        s=Regex.Replace(s,@"\b(what|where|who|how|when|here|there|it|that)s\b","$1's",Opt);
        return Regex.Replace(s,"^(?:do you know |can i (?:see|get|have) |i'd like (?:to (?:see|know|hear) )?|let me (?:see|know|hear) |(?:could|can) you (?:please )?|please |would you (?:please )?(?:mind )?)+","",Opt).Trim();
    }
    static bool Rejects(string s)=>Regex.IsMatch(s,@"\b(?:don't|do not|didn't|not|never|stop|delete|remove|send|reply|forward|archive|unsubscribe|mark|move|notify|notifications?|alert|remind|every (?:day|hour|time|morning)|hourly|from now on|in future|as soon as|once|when(?:ever)? (?:there|i|he|she|they)|if|unless|filter)\b",Opt);

    /// <summary>These come after the older rules, so that nothing they know changes.</summary>
    static QuickPage? Further(string said,DateTime now)
    {
        string s=Bare(said);
        if(s.Length is <4 or >140 || s.Contains('"') || Regex.IsMatch(s,@"\b(?:this|that) (?:news|story|event|place|shop|store|restaurant|train|flight)\b|\b(?:this|the|that|current) (?:page|site|website|document|doc|file|folder|chat|article|tab|window|screen|pdf|sheet|email thread)\b",Opt))return null;
        if(Rejects(s))return null;
        return MailOf(s)??CalendarOf(s,now)??Apart(s)??Travel(s)??Happening(s)??Movies(s)??Around(s)??Headlines(s)??Asked(s,now);
    }

    // ---- Mail from one person or about one thing. Gmail's own search shows it, and GODVIEW reads none of it. ----
    const string Mails="(?:e-?mails?|mails?)",
        Day=@"(?<day>(?: (?:today|this morning|yet|recently|lately|now|this week|in the (?:past|last) (?:day|week|24 hours)|(?:over|within|from) the (?:past|last) (?:day|week)))?)",
        Who=@"(?<p>(?!(?:me|my|him|her|them|us|you|it|this|that|these|those|the|a|an|any|some|all|someone|somebody|anyone|anybody|everyone|work|home|school|who|what|people|here|there|today|yesterday|last|past|noon|now|new|your|our|his|their|i|we|he|she|they)\b)[\p{L}][\p{L}\d'&.-]*(?: (?!(?:about|today|yesterday|this|in|on|since|at|for|with|and|or|that|yet|recently|lately|regarding|now|from|to|over|within|within|before|after|last|via)\b)[\p{L}][\p{L}\d'&.-]*)?)";
    static QuickPage? MailOf(string s)
    {
        if(!Regex.IsMatch(s,@"\b(?:e-?mail(?:s|ed)?|mails?|inbox)\b",Opt) || Regex.IsMatch(s,@"\b(?:outlook|yahoo|address|attachments?|write|compose|draft|type|and (?:tell|open|send|then)|yesterday|contact|account|password|app|settings?|subscribe)\b",Opt))return null;
        const string any="(?:(?:any|all|the|my|some|an?|new|unread|recent|recently|latest|last|most recent|other|personal|sent|of) )*",
            look=@"(?:(?:check|show|find|read|open|pull up|bring up|look for|look up|look at|look|search|search for|see|get|list|tell me|give me|me|for|if|whether|are|is|was|there|there's|do|did|have|had|has|i|i've|got|gotten|get|received|receive|what|what's|what is|were|in|inbox|through) )*";
        Match m;
        if((m=Regex.Match(s,$"^{look}{any}{Mails}(?: (?:messages?|that (?:are|were|came|come)|sent|received|which came|to me|i got|i have|i received|in my inbox))* (?:from|by) {Who}{Day}$",Opt)).Success ||
           (m=Regex.Match(s,$"^(?:check|search|look in|look through|see) (?:my |the )?(?:{Mails}|inbox)(?: inbox)? (?:for|if there(?:'s| is| are)) (?:(?:anything|something|any|a|an|new|messages?|{Mails}|the|latest|recent) )+from {Who}{Day}$",Opt)).Success ||
           (m=Regex.Match(s,$"^(?:check |see )?(?:if |whether )?(?:did|has|have|had) {Who} (?:e-?mail(?:ed)?|(?:sent?|written|write|replied|reply|answered|responded)(?: to)?(?: me| my| us)*(?: any| an?| new| other| more| the)* {Mails})(?: me| us| back)*{Day}$",Opt)).Success ||
           (m=Regex.Match(s,$"^(?:what|when) (?:was|is|were) (?:the |my )?(?:last|latest|most recent|newest) {Mails} (?:that )?{Who} (?:sent|wrote)(?: me| to me)?$",Opt)).Success ||
           (m=Regex.Match(s,$"^what (?:did|has) {Who} e-?mail(?:ed)? me(?: about)?{Day}$",Opt)).Success){
            string who=m.Groups["p"].Value;
            if(Regex.IsMatch(who,"'s$",Opt))return null;
            string span=Regex.IsMatch(m.Groups["day"].Value,"week",Opt)?" newer_than:7d":Regex.IsMatch(m.Groups["day"].Value,"today|morning|day|24",Opt)?" newer_than:1d":"";
            return Gmail("from:("+who+")"+span,$"Here’s the mail from {Up(who)} in Gmail.");
        }
        if((m=Regex.Match(s,$"^(?:find|search(?: for)?|show(?: me)?|look for|get(?: me)?|pull up|bring up|are there|do i have|is there) {any}{Mails} (?:about|regarding|concerning|containing|that mentions?|mentioning|with the (?:subject|word)(?: line)?) (?<x>.+)$",Opt)).Success ||
           (m=Regex.Match(s,$"^(?:search|look through|look in|check) (?:my |the )?(?:gmail|{Mails}|inbox)(?: inbox)? (?:for|about) (?<x>.+)$",Opt)).Success){
            string x=Regex.Replace(m.Groups["x"].Value,"^(?:the |a |an |my |any |something about |anything about )+","",Opt);
            // What was meant is a kind of message there, or a time, not a word to look for.
            if(Vague(x) || x.Split(' ').Length>5 || Regex.IsMatch(x,@"\b(?:new|unread|today|yesterday|hours?|days?|weeks?|last|past|messages?|from|since|between|e-?mails?|and|then|updates?|important|urgent)\b",Opt))return null;
            return Gmail(x,$"Here’s what Gmail finds for {x}.");
        }
        if(Regex.IsMatch(s,$"^(?:(?:read|show|open|check|list|see|get|find|pull up)(?: me)? )?(?:all )?(?:of )?(?:my |the )?unread {Mails}$|^how many (?:new |unread )+{Mails} (?:do i have|have i got|are there|did i get)(?: in my inbox)?(?: today| now)?$",Opt))
            return Gmail("is:unread in:inbox","Here’s your unread mail in Gmail.");
        if(Regex.IsMatch(s,$"^(?:(?:write|compose|create|start|draft|begin|make) (?:a |an )?(?:new )?|open (?:a )?new )e-?mail(?: message)?$|^(?:i (?:want|need) to )?(?:write|compose|draft) (?:a |an )?(?:new )?{Mails}$",Opt))
            return new("https://mail.google.com/mail/?view=cm&fs=1","Gmail","A new message is open in Gmail.");
        return null;
    }
    static QuickPage Gmail(string find,string say)=>new("https://mail.google.com/mail/u/0/#search/"+Esc(find).Replace("%20","+"),"Gmail",say+" If you use other mail, say open Outlook.");

    // ---- The person's own calendar, when the question needs more than one day of it. ----
    static QuickPage? CalendarOf(string s,DateTime now)
    {
        const string root="https://calendar.google.com/calendar/u/0/r";
        if(Regex.IsMatch(s,@"\b(?:add|put|create|make|schedule (?:a|an|the|my|me)|book|cancel|clear|move|change|reschedule|invite|erase|set|update|edit|export|import|print|app|outlook|teams)\b",Opt))return null;
        if(Regex.IsMatch(s,"^(?:open|show|show me|bring up|pull up|go to|see|check|view|display|look at)(?: up)? (?:my |the )?(?:google )?(?:calendar|agenda|schedule)$",Opt))return new(root,"your calendar","Here’s your Google Calendar.");
        // A week or a month of it.
        var m=Regex.Match(s,@"\b(?:for |on |over |during |in )?(?:the )?(?:(?<w>(?:this |the )?(?:coming |rest of (?:the|this) )?week(?:end)?|next week(?:end)?|upcoming week|this month|next month|coming month))$",Opt);
        if(m.Success){
            string rest=s[..m.Index].Trim();
            if(rest.Length>0 && Own(rest)){
                string w=m.Groups["w"].Value.ToLowerInvariant();
                bool next=w.StartsWith("next",StringComparison.Ordinal),month=w.EndsWith("month",StringComparison.Ordinal);
                var day=month?new DateTime(now.Year,now.Month,1).AddMonths(next || w.Contains("coming")?1:0):now.Date.AddDays(w.EndsWith("weekend",StringComparison.Ordinal)?((int)DayOfWeek.Saturday-(int)now.DayOfWeek+7)%7+(next?7:0):next || w.Contains("upcoming")?7:0);
                return new($"{root}/{(month?"month":"week")}/{day.Year}/{day.Month}/{day.Day}","your calendar",$"Here’s {(month?(next?"next month":"the month"):next?(w.EndsWith("weekend",StringComparison.Ordinal)?"the week with that weekend":"next week"):"the week")} in Google Calendar.");
            }
        }
        // "When is my dentist appointment", "what time is the budget meeting".
        m=Regex.Match(s,@"^(?:tell me |check |find out |see )?(?:when(?:'s| is| does| will)|what (?:time|day|date) (?:is|does|will)|where is|find|look up|show me|show) (?:my |the |our )(?:next )?(?<x>(?:[\p{L}'&-]+ ){1,4}?(?:appointment|meeting|interview|reservation|checkup|class|lesson))(?: (?:start|begin|be|end|scheduled|on (?:the |my )calendar|at|(?:on )?(?:today|tomorrow|this week|next week)))*$",Opt);
        if(m.Success && !Regex.IsMatch(m.Groups["x"].Value,@"^(?:next|last|first|current|upcoming|same|other|new|new year|zoom|teams) |\b(?:when|what|is|and|of|with)\b",Opt)){
            string x=Regex.Replace(m.Groups["x"].Value,"'s\\b","",Opt);
            // "Doctor appointment" finds "Doctor", the word "appointment" may not be in the title.
            string word=Regex.Replace(x," (?:appointment|reservation)$","",Opt);
            return new(root+"/search?q="+Esc(word),"your calendar",$"Here’s what Google Calendar finds for {word}.");
        }
        return null;
    }
    // Every word is about what is planned, and it is the person's own.
    static bool Own(string s)
    {
        var known="what what's whats are is am do does i have i've got my the any anything something me show tell give check read list see look like for on in about to there things events event meetings meeting appointments appointment schedule scheduled calendar agenda plans planned plan busy happening going coming up of all how many know remind upcoming week's".Split(' ').ToHashSet(StringComparer.OrdinalIgnoreCase);
        return s.Split([' ',','],StringSplitOptions.RemoveEmptyEntries).All(known.Contains) && Regex.IsMatch(s,@"\b(?:events?|meetings?|appointments?|schedule|scheduled|calendar|agenda|plans?|planned|busy)\b",Opt) && Regex.IsMatch(s,@"\b(?:i|my|i've)\b",Opt);
    }

    static QuickPage Google(string words)=>new("https://www.google.com/search?q="+Esc(words),"Google",$"Here’s what Google finds for {words}.");
    static string Topic(string s)=>Regex.Replace(Regex.Replace(s,@"^(?:(?:find(?: out)?|show|tell|give|get|look up|look for|check|search for|search|list|see|google|display|what(?:'s| is| are| were)|i(?:'m| am) looking for|i (?:want|need)(?: to know| to see| to find)?|are there|is there|do you have|me|of|about|for|the|any|some|all) )+","",Opt),@"(?: (?:please|for me|right now|now))+$","",Opt).Trim();

    // ---- Trains, flights and buses. A search shows times and prices. Buying is the person's. ----
    static QuickPage? Travel(string s)
    {
        if(!Regex.IsMatch(s,@"\b(?:trains?|flights?|bus(?:es)?|greyhound|amtrak|airfares?|plane tickets?)\b",Opt) || Regex.IsMatch(s,@"\b(?:buy|book|purchase|order|reserve|get me|need|call|my|this|that|simulator|game|driver|training|pay|repurchase|schedule a|there|model|toy|song|video|movie|mode|status bar|wheels|here|stole)\b",Opt))return null;
        // "The train leaves at nine", "he took the bus to Boston": something told, not asked.
        if(Regex.IsMatch(s,@"^(?!(?:when|what|how|which|where|is|are|does|do|find|show|tell|check|can|could|please|search|look|give|list|i want|i would|i'd)\b).*\b(?:leaves|departs|arrives|goes|was|were|is|are|should|will|might|may|must|would|left|stopped|took|had|got|came|went|missed)\b",Opt))return null;
        bool about=Regex.IsMatch(s,@"\b(?:tickets?|times?|timings?|schedules?|leaves?|leaving|departs?|departures?|arrivals?|arrives?|next|prices?|costs?|how much|how long|cheap(?:est)?|fares?|going|from .+ to)\b",Opt);
        bool place=Regex.IsMatch(s,@"\b(?:to|from|between|for|leave|leaves|in|depart|departs) (?!(?:the|a|an|this|that|it|be|see|know|get|take|go|find)\b)[\p{L}]{2,}",Opt);
        if(!about || !place || s.Split(' ').Length<4)return null;
        // "How does a train go from zero to sixty", "the train going in circles": without a time or a price one of the places has to be a town.
        if(!Regex.IsMatch(s,@"\b(?:tickets?|times?|timings?|timetables?|schedules?|leaves?|leaving|departs?|departures?|arrivals?|arrives?|next|last|first|prices?|costs?|how (?:much|long)|cheap(?:est)?|fares?)\b",Opt) &&
            !Regex.Matches(s,@"\b(?:to|from|between|for|leaves?|in|departs?|and) (?:the )?(?<p>[\p{L}][\p{L}.'-]*(?: [\p{L}][\p{L}.'-]*){0,2})",Opt).Any(m=>{var w=m.Groups["p"].Value.Split(' ');return Enumerable.Range(1,w.Length).Any(n=>QuickPlaces.Known(string.Join(" ",w[..n]).ToLowerInvariant()));}))return null;
        string x=Topic(s);
        // "How long does it take by train" without a place says too little.
        return Vague(x)?null:Google(x);
    }

    // "What's the time difference between London and New York".
    const string Zones="(?:eastern|central|mountain|pacific|est|cst|mst|pst|gmt|utc|ist|cet|uk|us|usa)(?: (?:standard |daylight )?time)?(?: zone)?";
    static QuickPage? Apart(string s)
    {
        var m=Regex.Match(s,@"^(?:(?:what's|what is|what|tell me|show me|give me|find|check|do you know|the|is) )*(?:time (?:zone )?difference|difference in time|how many hours(?: of)? (?:difference|apart)(?: (?:is|are)(?: there)?)?|how many hours are) (?:between |from |is )?(?<a>[\p{L}][\p{L} .]{1,28}?) (?:and|to|from) (?<b>[\p{L}][\p{L} .]{1,28}?)(?: (?:apart|please))?$",Opt);
        bool Place(string name)=>QuickPlaces.Known(name) || Regex.IsMatch(name,"^"+Zones+"$",Opt);
        return m.Success && Place(m.Groups["a"].Value) && Place(m.Groups["b"].Value)?Google($"time difference between {m.Groups["a"].Value} and {m.Groups["b"].Value}"):null;
    }

    // Every word is about traffic. A road or a town may follow.
    static QuickPage? Traffic(string s)
    {
        if(!Regex.IsMatch(s,@"\btraffic\b",Opt) || Rejects(s) || Regex.IsMatch(s,@"\b(?:network|website|web|site|data|server|air|light|lights|cone|ticket|internet|data|game)\b",Opt))return null;
        var p=Regex.Match(s,@" (?:in|on|near|along|over|around) (?<p>(?!(?:the (?:way|road|roads|moment)|my|this|that|here|me)\b)[\p{L}\d][\p{L}\d .'-]{1,40}?)(?: (?:right now|now|today|at the moment|currently|like|please))*$",Opt);
        string place=p.Success?p.Groups["p"].Value:"";
        if(place!="" && !QuickPlaces.Known(place) && !Regex.IsMatch(place,@"\b(?:street|avenue|road|route|interstate|highway|freeway|bridge|boulevard|lane|parkway|turnpike|expressway|motorway|tunnel)\b|^the i \S",Opt))return null;
        string rest=p.Success?s[..p.Index]:s;
        var known="how how's what what's is are the there any much a lot of traffic heavy bad light smooth slow report reports update issues issue problems jam jams congestion conditions condition situation status current currently right now today at moment like look does do you have give me tell about information info please check road live latest show nearby near my location outside i would know to can this morning evening tonight want see get out be going".Split(' ').ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(!rest.Split([' ',','],StringSplitOptions.RemoveEmptyEntries).All(known.Contains) || Regex.IsMatch(rest,"^(?:i have|there is|there's|the traffic is|traffic is)\\b",Opt))return null;
        return place==""?new("https://www.google.com/maps/@?api=1&map_action=map&layer=traffic","Google Maps","Here’s the traffic map."):Google("traffic "+Regex.Match(p.Value.Trim(),"^\\w+",Opt).Value+" "+place);
    }

    // ---- What is on somewhere ----
    static QuickPage? Happening(string s)
    {
        const string near=@"(?:near ?by(?: me| here)?|near(?: me| here)?|around (?:me|here|town)|in (?:the |my |this )?(?:local )?(?:area|city|town|neighborhood)|close (?:by|to me)|locally)",
            when=@"(?:today|tonight|tomorrow|this (?:week|weekend|month|evening|afternoon)|next (?:week|weekend|month)|(?:on )?(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)(?: night)?|right now)";
        const string thing=@"(?:(?:upcoming|local|fun|free|live|music|sports?|sporting|cultural|good|best|cool|special|public|big|family|kids|outdoor|art|food|other|new) )*(?:events?|concerts?|festivals?|gigs|exhibitions?|marathons?|gun shows?|craft fairs?|farmers'? markets?|parades?|things to do)";
        var m=Regex.Match(s,$@"^(?:(?:what|what's|which|find|show|tell|give|list|me|about|are|is|there|any|some|the|all|look|for|up|search|see|check|get|of|kind|sort|sorts|can|i|do|to|out|recommend|suggest|anything) )*(?<x>{thing})(?: (?:are|is|going on|happening|coming up|taking place|there|being held|that are|occurring|scheduled|on|i can (?:attend|go to|find)|can i (?:attend|go to)|to (?:attend|go to|do)))*(?<where>(?: (?:{near}|{when}|(?:in|around|near|at) (?!(?:the|my|this|that|a|an|me|here|by)\b)(?![\p{{L}} ]*\b(?:are|is|happening|going|with)\b)[\p{{L}}][\p{{L}} .'-]{{1,30}}?))*)$",Opt);
        if(Regex.IsMatch(s,@"\b(?:was|were|went|had)\b",Opt))return null;
        if(!m.Success){
            m=Regex.Match(s,$@"^what(?:'s| is) (?:(?:fun|special|interesting|there to do|going on|happening|on) ?)+(?<where>(?: ?(?:{near}|{when}|(?:in|around) (?!(?:the|my|this|that|a|an|me|here)\b)[\p{{L}}][\p{{L}} .'-]{{1,30}}?))+)$",Opt);
            // "What's happening today" is the news, and "what's on tonight" may be the TV.
            if(!m.Success || !Regex.IsMatch(m.Groups["where"].Value,near,Opt) && !Regex.Matches(m.Groups["where"].Value,@"\b(?:in|around) (?<p>[\p{L} .'-]+?)(?: "+when+")?$",Opt).Any(p=>QuickPlaces.Known(p.Groups["p"].Value)))return null;
        }
        string where=m.Groups["where"].Value.Trim();
        // Without a place or "near me" they may be the person's own events, or those of an app.
        if(where=="" || Regex.IsMatch(where,"^"+when+"$",Opt) && !Regex.IsMatch(s,@"\b(?:local|concerts?|festivals?|things to do|marathons?)\b",Opt) || Regex.IsMatch(where,@"\b(?:calendar|schedule|agenda|history|log|file|list|app|game|movie|book|week \d|march|april|outlook)\b",Opt))return null;
        where=Regex.Replace(where,"^(?:in (?:the |my |this )?(?:local )?(?:area|city|town|neighborhood)|near ?by(?: me| here)?|near(?: here| me)?|around (?:me|here|town)|close (?:by|to me)|locally)\\b","near me",Opt);
        // "The events in chapter two", "the concert in Paris starts at eight": what follows "in" has to be a place.
        if(Regex.Matches(where,@"\b(?:in|around|at) (?<p>[\p{L} .'-]+?)(?= "+when+"|$)",Opt).Any(p=>!QuickPlaces.Known(p.Groups["p"].Value)))return null;
        // "What's going on in France" can be about more than events, so those words are searched as they are.
        if(!m.Groups["x"].Success && !where.StartsWith("near me",StringComparison.Ordinal))return Google("what's happening "+where);
        return Google((m.Groups["x"].Success?m.Groups["x"].Value:"events")+" "+where);
    }
    static QuickPage? Movies(string s)=>
        Regex.IsMatch(s,@"^(?:(?:what|what's|which|show|tell|give|list|me|are|is|the|any|good|new|find|see|check|there|current|latest) )*(?:movies?|films?|movie times?|showtimes?|movie showtimes?)(?: (?:are|is|times|that are|currently|now|good))*(?: (?:playing|showing|out|on|in (?:the )?(?:theaters?|theatres?|cinemas?)|at the (?:movies|cinema|theater|movie theater)|near(?:by| me| here)|around (?:me|here)|in (?:my|the|this) area|right now|now|today|tonight|this weekend|in town))+$",Opt) &&
        Regex.IsMatch(s,@"\b(?:playing|showing|theaters?|theatres?|cinemas?|movies near|showtimes?|movie times?)\b",Opt)?Google(Regex.IsMatch(s,@"\b(?:tonight|today|weekend)\b",Opt)?"movies playing near me "+Regex.Match(s,"tonight|today|this weekend",Opt).Value.ToLowerInvariant():"movies playing near me"):null;

    // ---- Places in freer words. The kind of place has to be one of these. ----
    static QuickPage? Around(string s)
    {
        const string kind=@"(?:(?:[\p{L}]+ )?restaurants?|(?:chinese|mexican|italian|indian|thai|japanese|greek|korean|fast|vegan|seafood|sushi) (?:food|places?|restaurants?)|pizza(?: places?)?|burgers?|sushi|tacos?|steak ?house|(?:coffee|clothing|clothes|book|shoe|pet|liquor|grocery|toy|hardware|furniture|flower|music|bike|barber|repair|electronics|department|convenience|thrift|jewelry|shopping|tea|gift|surf|canoe|beer|wine) (?:shops?|stores?|malls?|markets?|centers?)|shops?|stores?|bars?|pubs?|night ?clubs?|clubs?|caf[eé]s?|bakery|bakeries|hotels?|motels?|gas stations?|pharmac(?:y|ies)|super ?markets?|hospitals?|banks?|atms?|parks?|gyms?|museums?|theaters?|theatres?|cinemas?|malls?|farmers'? markets?|farm markets?|post offices?|dentists?|libraries|zoos?|bowling alleys?|car wash(?:es)?|hair salons?|barbers?|places to eat|takeaways?|delis?|diners?)",
            near=@"(?:(?:that(?:'s| is| are) )?(?:near(?:by|est|est to me)?(?: (?:me|here|to me|to here|my (?:location|house|place|home)))?|around(?: (?:me|here|town))?|close(?:st)?(?: (?:by|to me|to here|from here))?|in (?:the |my |this )?(?:local )?(?:area|vicinity|town|city|neighborhood)|within (?:a|one|two|three|five|ten|\d+) miles?(?: of (?:me|here))?|from (?:here|my location)))";
        const string fill=@"(?:(?:what|what's|which|where|where's|find|show|tell|give|list|me|are|is|there|any|some|the|a|an|all|look|looking|for|i'm|i|am|out|up|search|see|check|get|want|to|need|of|can|good|great|nice|best|cheap|cheapest|top|popular|well|rated|decent|local|nearest|closest|kind|do|recommend|suggest|have|you|name|locate|we|other|reasonably|priced|affordable|go|one|please|know|about|tasty|cool) )*";
        var m=Regex.Match(s,$"^{fill}(?<x>{kind})(?: (?:are|is|there|open|located|that are|can i find|do you recommend|to (?:eat|eat at|go to|visit)|right|now|today|tonight|late))*(?: (?<n>{near}|(?:in|around|near) (?!(?:the|my|this|that|a|an|me|here)\\b)(?<p>[\\p{{L}}][\\p{{L}} .'-]{{1,30}}?)))*(?: (?:open now|open|right now|now|please|today|tonight))*$",Opt);
        if(!m.Success)return null;
        if(Regex.IsMatch(s,@"^we (?:want|need)|\bmore\b",Opt))return null;
        string x=m.Groups["x"].Value,p=m.Groups["p"].Value;
        bool by=Regex.IsMatch(s,@"\b(?:nearest|closest|local)\b",Opt) || m.Groups["n"].Success && p=="";
        if(!by && p=="" || p!="" && !QuickPlaces.Known(p) || Regex.IsMatch(s,@"\b(?:app store|play store|microsoft store|store app|bookmarks?|tool ?bar|task ?bar|menu bar|side ?bar|address bar|search bar)\b",Opt))return null;
        // "What stores are around" is a search. A bar on the screen is found by its own words above.
        if(Regex.IsMatch(x,"^(?:the|a|an|my|which|what|any|best|good|nearest|closest|local|nice) ",Opt))x=x[(x.IndexOf(' ')+1)..];
        string open=Regex.IsMatch(s,@"\bopen\b",Opt)?" open now":"";
        return new("https://www.google.com/maps/search/?api=1&query="+Esc(x+(p==""?" near me":" in "+p)+open),"Google Maps",$"Here’s the map for {x}{(p==""?" near you":" in "+p)}.");
    }

    // ---- The news in freer words. A paper or a channel counts by its own name. ----
    static readonly (string Words,string Name)[] Papers=[("cnn","CNN"),("fox news|fox","Fox News"),("bbc(?: news)?","BBC"),("nbc(?: news)?","NBC News"),("abc news","ABC News"),("cbs(?: news)?","CBS News"),("msnbc","MSNBC"),("npr","NPR"),("reuters","Reuters"),("al jazeera","Al Jazeera"),("(?:the )?(?:new york times|ny times|nyt)","New York Times"),("(?:the )?washington post","Washington Post"),("(?:the )?wall street journal","Wall Street Journal"),("(?:the )?guardian","The Guardian"),("espn","ESPN"),("sky news","Sky News"),("(?:the )?associated press","Associated Press"),("(?:the )?times of india","Times of India"),("(?:the )?huffington post","HuffPost"),("usa today","USA Today"),("bloomberg","Bloomberg")];
    static readonly (string Words,string Name)[] Topics=[("world|international|global|worldwide","world"),("politics|political","politics"),("sports?|sporting","sports"),("tech|technology","technology"),("science|scientific","science"),("business|financial|finance|economic|economy","business"),("entertainment|celebrity|celebrities|hollywood","entertainment"),("health","health"),("local","local"),("national|domestic|us|american","US")];
    static QuickPage? Headlines(string s)
    {
        if(Regex.IsMatch(s,@"\b(\w+) \1\b",Opt))return null;
        string paper="",topic="",rest=" "+s+" ";
        foreach(var (words,name) in Papers){
            var m=Regex.Match(rest,@"(?<=[ ,])(?:"+words+@")(?:'s)?(?=[ ,])",Opt);
            if(!m.Success)continue;
            if(paper!="")return null;
            paper=name;rest=rest.Remove(m.Index,m.Length);
        }
        bool news=Regex.IsMatch(rest,@"\b(?:news|headlines?|stories|story|current events|trending|breaking|top story)\b",Opt);
        foreach(var (words,name) in Topics){
            var m=Regex.Match(rest,@"(?<=[ ,])(?:"+words+@")(?:'s)?(?=[ ,])",Opt);
            if(!m.Success)continue;
            // "Local politics" is two of them.
            if(topic!="")return null;
            topic=name;rest=rest.Remove(m.Index,m.Length);
        }
        bool world=topic=="world" && Regex.IsMatch(s,@"\b(?:happening|going on|happened)\b",Opt);
        // "What's new on CNN" is the news. "Open CNN" is the site, and "the story" alone is anything.
        bool latest=paper!="" && Regex.IsMatch(rest,@"\b(?:latest|new|happening|reporting|saying)\b",Opt);
        if(!news && !world && !latest)return null;
        var known="what what's whats is are was the a an any some all me my i to in on of from at for about by with and tell show give get read bring check find see hear know want need like would let's let look up out there today today's todays now right currently current latest recent newest new top main breaking biggest big major important most hot daily morning evening morning's tonight this week day day's front page news headline headlines story stories events topics topic trending update updates happening going happened world on right how here please article articles paper channel can you could i'd do have please".Split(' ').ToHashSet(StringComparer.OrdinalIgnoreCase);
        if(!rest.Split([' ',','],StringSplitOptions.RemoveEmptyEntries).All(known.Contains))return null;
        if(Regex.IsMatch(s,@"\b(?:story|stories|update|updates|topics?|article|page|channel)\b",Opt) && !Regex.IsMatch(s,@"\b(?:news|headlines?|trending|breaking|top stories|front page news)\b",Opt) && paper=="" && topic=="")return null;
        // "Any good news", "I have news", "the news app" and "what's new" are something else.
        if(Regex.IsMatch(s,@"^(?:i have|do you have (?:a|an)|can i have)\b|\bgood\b",Opt))return null;
        string x=string.Join(" ",new[]{paper,topic}.Where(w=>w!=""));
        return x==""?new("https://news.google.com/","Google News","Here’s the news."):new("https://news.google.com/search?q="+Esc(x),"Google News",paper==""?$"Here’s the {topic} news.":$"Here’s the news from {paper}{(topic==""?"":" about "+(topic=="world"?"the world":topic))}.");
    }
}
