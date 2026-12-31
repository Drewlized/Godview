using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Requests that one web page answers: an event for the calendar, a route, places nearby, traffic, the news, a search on a
/// shop or a site, a post for X. Pure code: it only makes the address. The page opens in the person's own browser, and
/// nothing on it is pressed, saved or posted.
/// </summary>
/// <param name="Name">What opens, for the button when automatic actions are off.</param>
/// <param name="Say">What the person hears.</param>
internal sealed partial record QuickPage(string Url,string Name,string Say)
{
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    // The only places an address may lead to.
    static readonly string[] Hosts=["www.google.com","calendar.google.com","news.google.com","mail.google.com","x.com","fast.com"];
    internal static bool Allowed(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u) && u.Scheme=="https" && u.UserInfo=="" && (Hosts.Contains(u.Host) || Shops.Values.Any(s=>new Uri(s.Url).Host==u.Host));

    /// <param name="cmd">The person's own words after Actions.CommandText. Never model output or screen text.</param>
    internal static QuickPage? Read(string cmd,DateTime now)
    {
        if(cmd.Length is 0 or >300 || cmd.IndexOfAny(['\n','\r'])>=0)return null;
        string raw=Regex.Replace(cmd.Trim().Replace('’','\''),@"\s+"," ").TrimEnd('.','!','?',' ');
        if(Post(raw) is {} post)return post;
        if(raw.Length>160 || Told.Only(raw))return null;
        string s=Lead(raw);
        if(Regex.IsMatch(s,@"\b(?:don't|do not|never|without|instead of|when i|if i|if it)\b",Opt))return null;
        // A second request in the sentence: the part of GODVIEW that does several things takes it apart first.
        if(More.IsMatch(s))return null;
        return Mail(s)??Event(s,now)??Site(s)??News(s)??Trip(s)??Places(s)??Recipe(s)??Further(s,now);
    }
    internal static readonly Regex More=new(@"(?:,? and|,? then|,? and then|,) (?:please )?(?:then )?(?:open|play|close|send|tell|show|set|turn|start|stop|click|press|go to|scroll|read|remind|remove|delete|take|search|call|text|email|message|what|how|add|put|make|copy|save|mute|pause)\b",Opt);
    static string Lead(string s)=>Regex.Replace(Regex.Replace(s,@"^(?:(?:hey|hi|ok|okay|please|now|so|and|just|godview)[, ]+|(?:can|could|would|will) you (?:please )?(?:just )?|i (?:want|need|would like|'d like) (?:you )?to (?=add|put|schedule|book|search|look|find|see|watch|know|get)|i'd like (?:you )?to |go ahead and |let's )+","",Opt),@"(?:,? (?:please|for me|thanks|thank you|right now))+$","",Opt);
    /// <summary>A place on the map or the person's own post, without a number, a code or an address of somebody in it.</summary>
    internal static bool Harmless(string page,string said)=>page is "Google Maps" && !PrivateText.Details(said) || page is "X" && !Secret(said);
    // The words of a post reach X with the address of the page, before anybody presses Post. Only a name with "@" and the bare word "bank" are nothing private there.
    // "12 Oak Street" and "0151 23456" say where somebody lives and how to call them, without the words "address" or "number".
    static readonly Regex Home=new(@"\b(?:\d{1,5}[a-z]?|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|\w+teen|(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?:[ -]\w+)?),? (?:(?!(?:all|the|was|were|is|are|of|in|on|miles?|minutes?|hours?|days?|years?|times|people|cars|percent|more|down|up|and|to|from|for|at)\b)[\p{L}'.-]+ ){1,3}(?:street|str|st|road|rd|avenue|ave|lane|ln|drive|way|court|boulevard|blvd|terrace|crescent)\b|(?<![\d.,])\+?\d(?:[ ()/.-]*\d){6,}(?![\d,])",Opt);
    static bool Secret(string post)=>SecretRule.Found(post) || Home.IsMatch(post) || PrivateText.Mentions(Regex.Replace(post,@"(?<![\w.])@\w{2,}(?![\w.]*\.\w)|\bbank\b(?! (?:account|details|card|balance|statement|login|number))","",Opt)) || Regex.IsMatch(post,@"\b(?:pin|combination|passwords?|passcode|key ?code)\b.*\b(?:is|are|was)\b|\bcode\b.*\b(?:is|are|was) (?:\S*\d|(?:zero|oh|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|\w+teen|\w+ty)\b)|\b(?:is|are) (?:the|my|our) (?:code|pin|password|combination)\b|\b[\w.]+ at (?:[\w-]+ )+dot \w+\b|\b(?:my|our|his|her|their) (?:home |new |full )?(?:address|phone|number|cell|mobile)\b|\b(?:zero|oh|one|two|three|four|five|six|seven|eight|nine)(?:[ ,-]+(?:zero|oh|one|two|three|four|five|six|seven|eight|nine)){3,}\b",Opt);
    static string Esc(string s)=>Uri.EscapeDataString(s);
    static string Up(string s)=>s.Length==0?s:char.ToUpperInvariant(s[0])+s[1..];
    /// <summary>Words that point at something here, or at nothing, can't be looked up elsewhere.</summary>
    static bool Vague(string s)=>s.Length is <2 or >90 || PageAnswer.OnScreen(s) || Regex.IsMatch(s,@"^(?:(?:the |my |your |a |an |some |any )*(?:it|this|that|these|those|them|something|anything|stuff|things?|one|ones|item|same|there|here|somewhere|me|you|place|city|name|topic|subject|thing|end|top|bottom|start|beginning|next|last|previous|other|first|second)(?: one| again| else| page)?)$|^(?:this|that|these|those) ",Opt);

    // ---- The inbox. Only new mail in general: what one person wrote, or reading aloud, is another job. ----
    static QuickPage? Mail(string s)=>Regex.IsMatch(s,@"^(?:(?:check|show me|show|open|see|look at|go to|bring up|pull up|get)(?: me)? (?:my |the |for )?(?:(?:any |new |unread |latest )*(?:e-?mails?|mail|inbox|mailbox)|(?:e-?mail|mail) inbox)|(?:do i have|have i got|have i gotten|have i received|did i get|did i receive|are there|is there|any|check if i have|tell me if i have|see if i have|got) (?:any |some )?(?:new |unread |recent )*(?:e-?mails?|mail|messages? in my inbox))(?: (?:today|recently|now|yet|for new messages|account))?$",Opt) && !Regex.IsMatch(s,"^(?:open|get|show) (?:an? |the )?(?:e-?mail|mail)$",Opt)?
        new("https://mail.google.com/mail/u/0/#inbox","Gmail","Here’s your Gmail inbox. If you use other mail, say open Outlook."):null;

    // ---- A new event ------------------------------------------------------------------------
    const string EventNoun=@"(?:meeting|appointment|event|lunch|dinner|breakfast|brunch|coffee|call|video call|phone call|party|interview|session|class|lesson|checkup|check-up|haircut|date|game|practice|visit|reservation|birthday|trip|webinar|standup|review|conference|deadline|dentist|doctor's appointment|dentist appointment)";
    const string Cal=@"(?:(?:on|in|to|onto|into) )?(?:my |the |our )?(?:google )?(?:calendar|schedule|agenda|diary)";
    static QuickPage? Event(string s,DateTime now)
    {
        // What repeats, moves or goes away needs the calendar itself.
        if(Regex.IsMatch(s,@"\b(?:every|each|daily|weekly|monthly|yearly|repeat\w*|recurring|move|cancel|delete|remove|reschedule|change|invite|outlook|teams|zoom link|remind me|reminder|settings?|app|file|page|button|cell|sheet|listener|(?:make|schedule|book|set up|arrange|get)(?: me| us)? (?:a |the )?(?:\w+ )?reservation|under the name|(?:meeting|event|party|call) (?:agenda|notes|minutes|template|summary|link|room|planner|poster|flyer|invitation|script|plan|list))\b",Opt))return null;
        string title,rest;
        Match m;
        if((m=Regex.Match(s,@"^(?:create|add|make|set up|schedule|start|open|put)(?: up)? (?:a |an |the )?(?:new )?(?:calendar )?(?:event|appointment|meeting|entry)(?: (?=on|in|to)"+Cal+")?$|^new (?:calendar )?(?:event|appointment|meeting)$",Opt)).Success)
            return new(Template("",null,null,false),"Google Calendar","A new event is open in Google Calendar. It’s only saved when you press Save.");
        if((m=Regex.Match(s,"^(?:add|put|place|write|note|enter|save|mark|include) (?<t>.+?) (?:on|in|to|onto|into) (?:my |the |our )?(?:google )?(?:calendar|schedule|agenda|diary)(?<w> .+)?$",Opt)).Success){title=m.Groups["t"].Value;rest=m.Groups["w"].Value;}
        else if((m=Regex.Match(s,@"^(?:schedule|set up|set (?=a (?:meeting|call|appointment|lunch|dinner) (?:with|at|for|on))|book|create|make|add|plan|arrange|organi[sz]e)(?: me)? ?(?:a |an |the |my )?(?<t>(?:new |quick |short |team |one hour |half hour |lunch |dinner |calendar )*"+EventNoun+@"\b.*)$",Opt)).Success){title=Regex.Replace(m.Groups["t"].Value," (?:on|in|to|onto|into) (?:my |the |our )?(?:google )?(?:calendar|schedule|agenda|diary)\\b","",Opt);rest="";}
        else return null;
        bool named=Regex.IsMatch(s,@"\b(?:calendar|agenda|diary)\b",Opt);
        if(!When(ref title,rest.Trim(),now,out var day,out var from,out var length))return null;
        // "Schedule a call" alone may be about anything. With a time or the word calendar it is an event.
        if(!named && day==null && from==null)return null;
        title=Regex.Replace(title.Trim(' ',',','-'),@"^(?:a |an |the |new (?!year)|calendar |event (?:called |named |for |to )?|entry (?:called |named |for )?)+|\s+(?:event|entry)$|^(?:called|named|for|to|that) ","",Opt).Trim(' ',',');
        title=Regex.Replace(title,@"\s+(?:on|at|for|from|in|to|of)$","",Opt);
        // A piece of a time or an address that is left over means that the sentence wasn't understood whole.
        if(Regex.IsMatch(title,@"\b(?:[ap]m|o'?clock|hundred|thousand|january|february|april|june|july|august|september|october|november|december|thirteenth|fourteenth|fifteenth|sixteenth|seventeenth|eighteenth|nineteenth|twelfth|twelveth|twentieth|thirtieth)\b",Opt) || from==null && Regex.IsMatch(s,@"\b(?:one|half|two)[ -]hour",Opt))return null;
        title=Regex.Replace(title,"^(?:labell?ed|titled) ","",Opt);if(title.StartsWith("with ",StringComparison.OrdinalIgnoreCase))title="Event "+title;
        if(title.Length>100 || Regex.IsMatch(title,@"^(?:all\b|following|name (?:location|and)|(?:my )?(?:upcoming|next)|starting|mention|date\b)|\b(?:feb|jan|reminders|appointments|in the (?:morning|afternoon|evening))\b",Opt) || title.Length>0 && Regex.IsMatch(title,@"^(?:it|this|that|these|those|something|everything|them)$",Opt))return null;
        if(title.Length==0)title="";
        string shown=title==""?"":$"“{Up(title)}”";
        DateTime? start=day is {} d?from is {} f?d+f:d:from is {} g?(now.Date+g>now?now.Date+g:now.Date.AddDays(1)+g):null;
        string when=start is not {} at?"":from==null?at.ToString("dddd, MMMM d",En)+", all day":at.ToString("dddd, MMMM d",En)+" at "+at.ToString("h:mm tt",En);
        string told=string.Join(", ",new[]{shown,when}.Where(x=>x!=""));
        return new(Template(Up(title),start,start==null || from==null?null:start+length,from==null),"Google Calendar",(told==""?"A new event is":$"The event is filled in: {told}. It’s")+" open in Google Calendar, and only saved when you press Save.");
    }
    static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-US");
    static string Template(string title,DateTime? start,DateTime? end,bool all)
    {
        string dates=start is not {} a?"now":all?a.ToString("yyyyMMdd",En)+"/"+a.AddDays(1).ToString("yyyyMMdd",En):a.ToString("yyyyMMdd'T'HHmmss",En)+"/"+(end??a.AddHours(1)).ToString("yyyyMMdd'T'HHmmss",En);
        return "https://calendar.google.com/calendar/render?action=TEMPLATE"+(title==""?"":"&text="+Esc(title))+"&dates="+dates;
    }
    const string Num=@"\d{1,2}|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve";
    const string Minutes=@"thirty|fifteen|forty[- ]five|twenty|ten|forty|fifty|twenty[- ]five|\d{2}";
    static readonly string Clock=$@"(?:(?<half>half past|quarter past|quarter to) )?(?<h>{Num})(?:(?::| )(?<m>{Minutes}))?(?: ?(?<ap>[ap]\.? ?m\b\.?)| o'?clock)?(?<part> in the (?:morning|afternoon|evening)| at night)?";
    /// <summary>Takes the day and the time out of the words. False when a part of them isn't understood, so that nothing is filled in wrong.</summary>
    static bool When(ref string title,string rest,DateTime now,out DateTime? day,out TimeSpan? from,out TimeSpan length)
    {
        day=null;from=null;length=TimeSpan.FromHours(1);
        string s=(title+" \u0001 "+rest).Trim();
        var m=Regex.Match(s,@"\bfor (?<n>an?|half an|\d{1,3}|one|two|three|four|five|six|ten|fifteen|twenty|thirty|forty[- ]five|ninety|one and a half) (?<u>hours?|minutes?)\b",Opt);
        if(m.Success){
            string n=m.Groups["n"].Value.ToLowerInvariant();double v=n switch{"a" or "an"=>1,"half an"=>.5,"one and a half"=>1.5,_=>Value(n)};
            if(v<=0)return false;
            length=m.Groups["u"].Value.StartsWith("h",StringComparison.OrdinalIgnoreCase)?TimeSpan.FromHours(v):TimeSpan.FromMinutes(v);
            if(length>TimeSpan.FromHours(16))return false;
            s=s.Remove(m.Index,m.Length);
        }
        else if((m=Regex.Match(s,@"\b(?<n>one|two|three|half)[- ]hour\b",Opt)).Success){length=TimeSpan.FromHours(m.Groups["n"].Value.ToLowerInvariant() switch{"one"=>1,"two"=>2,"three"=>3,_=>.5});s=s.Remove(m.Index,m.Length);}
        // "From 3 to 4 pm", "at three", "3 pm", "noon".
        m=Regex.Match(s,$@"\b(?:from |between )?{Clock}(?: to | until | till | and | ?[-–] ?)(?<h2>{Num})(?:(?::| )(?<m2>{Minutes}))?(?: ?(?<ap2>[ap]\.? ?m\b\.?)| o'?clock)\b",Opt);
        if(!m.Success)m=Regex.Match(s,$@"\bfrom {Clock}(?: to | until | till )(?<h2>{Num})(?:(?::| )(?<m2>{Minutes}))?\b",Opt);
        if(m.Success){
            string last=m.Groups["ap2"].Value,first=m.Groups["ap"].Success?m.Groups["ap"].Value:"";
            if(At(m.Groups["h2"].Value,m.Groups["m2"].Value,last,"") is not {} end)return false;
            // "From 3 to 4 pm": both in the afternoon. "From 11 to 1 pm" starts in the morning.
            if(At(m.Groups["h"].Value,m.Groups["m"].Value,first!=""?first:last,m.Groups["part"].Value) is not {} begin)return false;
            if(begin>=end && first=="" && begin>=TimeSpan.FromHours(12))begin-=TimeSpan.FromHours(12);
            if(begin>=end)return false;
            from=begin;length=end-begin;s=s.Remove(m.Index,m.Length);
        }else{
            m=Regex.Match(s,@"\b(?:at |around )?(?<w>noon|midday)\b",Opt);
            if(m.Success){from=TimeSpan.FromHours(12);s=s.Remove(m.Index,m.Length);}
            else{
                m=Regex.Match(s,$@"\b(?:at|around|by) {Clock}(?=\W|$)",Opt);
                if(!m.Success)m=Regex.Match(s,$@"\b(?<h>{Num})(?:(?::| )(?<m>{Minutes}))?(?: ?(?<ap>[ap]\.? ?m\b\.?)| o'?clock)(?<part> in the (?:morning|afternoon|evening)| at night)?",Opt);
                if(m.Success){
                    if(m.Groups["half"].Success){
                        if(At(m.Groups["h"].Value,"",m.Groups["ap"].Value,m.Groups["part"].Value) is not {} hour || m.Groups["m"].Success)return false;
                        from=hour+TimeSpan.FromMinutes(m.Groups["half"].Value.ToLowerInvariant() switch{"half past"=>30,"quarter past"=>15,_=>-15});
                    }else from=At(m.Groups["h"].Value,m.Groups["m"].Value,m.Groups["ap"].Value,m.Groups["part"].Value);
                    if(from==null)return false;
                    s=s.Remove(m.Index,m.Length);
                }
            }
        }
        s=Regex.Replace(s,@"\bthe date (?=[a-z\d])","",Opt);
        const string month="january|february|march|april|may|june|july|august|september|october|november|december",week="monday|tuesday|wednesday|thursday|friday|saturday|sunday";
        const string nth=@"\d{1,2}(?:st|nd|rd|th)?|(?:twenty|thirty)[- ](?:first|second|third|fourth|fifth|sixth|seventh|eighth|ninth)|first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|eleventh|twelfth|thirteenth|fourteenth|fifteenth|sixteenth|seventeenth|eighteenth|nineteenth|twentieth|thirtieth";
        m=Regex.Match(s,$@"\b(?:on |for )?(?:(?:(?:{week}),? )?(?<d>(?:{month}) (?:the )?(?:{nth})(?: \d{{4}}(?!\d))?|(?:the )?(?:{nth}) of (?:{month})|(?:this |next |this coming )?(?:{week})|today|tonight|tomorrow|the day after tomorrow|(?:the )(?:{nth})(?= *(?:\W|$))))(?<part> (?:morning|afternoon|evening|night))?\b",Opt);
        if(m.Success){
            string said=m.Groups["d"].Value.ToLowerInvariant(),part=m.Groups["part"].Value.Trim().ToLowerInvariant();
            if(said=="tonight"){said="today";part="evening";}
            day=QuickDates.Ahead(said,now.Date);
            if(day==null)return false;
            if(part!="" && from is {} f && f.Hours is >0 and <12 && part is "afternoon" or "evening" or "night" && from<TimeSpan.FromHours(12) && !Regex.IsMatch(title+rest,@"\d ?a\.?m",Opt))from+=TimeSpan.FromHours(12);
            // "Tomorrow morning" without an hour isn't a time to fill in.
            if(part!="" && from==null)return false;
            s=s.Remove(m.Index,m.Length);
        }
        // Something about time is left: a second day, "next week", "in two hours". Then this isn't understood whole.
        if(Regex.IsMatch(s,$@"\b(?:{week}|today|tomorrow|tonight|next (?:week|month|year)|this (?:week|weekend|month|morning|afternoon|evening)|weekend|in (?:an?|\w+|\d+) (?:minutes?|hours?|days?|weeks?|months?)|\d{{1,2}}(?::\d\d)? ?[ap]\.?m|before|after|until|all day|hours?|minutes?)\b|\b(?:on|for|in) (?:{month})\b",Opt)){
            var all=Regex.Match(s,@"\b(?:for )?(?:the whole|all) day\b",Opt);
            if(!all.Success || from!=null)return false;
            s=s.Remove(all.Index,all.Length);
            if(Regex.IsMatch(s,$@"\b(?:{week}|today|tomorrow|next week|weekend|before|after|until)\b",Opt))return false;
        }
        var parts=s.Split('\u0001');
        // What follows "to my calendar" has to be the time, whole, or a name such as "called lunch with Anna".
        string left=Regex.Replace(parts[^1],@"\s+"," ").Trim(' ',',');
        left=Regex.Replace(left,@"^(?:for|on|at|and|starting|from|called|named|titled)\b ?","",Opt).Trim();
        title=Regex.Replace(parts[0],@"\s+"," ").Trim(' ',',');
        if(left!=""){if(!Regex.IsMatch(title,@"^(?:a |an )?(?:new )?(?:event|appointment|meeting|entry)$",Opt) || left.Length>60)return false;title=Regex.IsMatch(left,"^with ",Opt)?title+" "+left:Regex.Replace(left,"^(?:name|names?) (?:it )?(?:as )?","",Opt);}
        return true;
    }
    static int Value(string n)=>int.TryParse(n,out int v)?v:n.Replace('-',' ') switch{"one"=>1,"two"=>2,"three"=>3,"four"=>4,"five"=>5,"six"=>6,"seven"=>7,"eight"=>8,"nine"=>9,"ten"=>10,"eleven"=>11,"twelve"=>12,"fifteen"=>15,"twenty"=>20,"twenty five"=>25,"thirty"=>30,"forty"=>40,"forty five"=>45,"fifty"=>50,"ninety"=>90,_=>-1};
    static TimeSpan? At(string h,string m,string ap,string part)
    {
        int hour=Value(h.ToLowerInvariant()),min=m==""?0:Value(m.ToLowerInvariant());
        if(hour is <0 or >23 || min is <0 or >59)return null;
        ap=ap.ToLowerInvariant();
        if(ap!="" && hour is 0 or >12 && ap!="")return null;
        bool late=ap.StartsWith('p') || Regex.IsMatch(part,"afternoon|evening|night",Opt),early=ap.StartsWith('a') || part.Contains("morning",StringComparison.OrdinalIgnoreCase);
        if(late && hour<12)hour+=12;
        else if(early && hour==12)hour=0;
        // Without am or pm, an hour from 1 to 7 is the afternoon. The answer and the page both show it before anything is saved.
        else if(!late && !early && hour is >0 and <8)hour+=12;
        return new(hour,min,0);
    }

    // ---- A search on a shop or a site ----------------------------------------------------------
    static readonly Dictionary<string,(string Name,string Url)> Shops=new(StringComparer.OrdinalIgnoreCase){
        ["amazon"]=("Amazon","https://www.amazon.com/s?k="),["ebay"]=("eBay","https://www.ebay.com/sch/i.html?_nkw="),["walmart"]=("Walmart","https://www.walmart.com/search?q="),["etsy"]=("Etsy","https://www.etsy.com/search?q="),
        ["best buy"]=("Best Buy","https://www.bestbuy.com/site/searchpage.jsp?st="),["target"]=("Target","https://www.target.com/s?searchTerm="),["reddit"]=("Reddit","https://www.reddit.com/search/?q="),["netflix"]=("Netflix","https://www.netflix.com/search?q="),
        ["wikipedia"]=("Wikipedia","https://en.wikipedia.org/w/index.php?search="),["imdb"]=("IMDb","https://www.imdb.com/find/?q="),["pinterest"]=("Pinterest","https://www.pinterest.com/search/pins/?q="),["github"]=("GitHub","https://github.com/search?q="),["twitch"]=("Twitch","https://www.twitch.tv/search?term="),
        ["steam"]=("Steam","https://store.steampowered.com/search/?term="),["tiktok"]=("TikTok","https://www.tiktok.com/search?q="),["twitter"]=("X","https://x.com/search?q="),
        ["google images"]=("Google Images","https://www.google.com/search?udm=2&q="),["google maps"]=("Google Maps","https://www.google.com/maps/search/?api=1&query="),["google news"]=("Google News","https://news.google.com/search?q=")};
    /// <summary>A shop or site with a search page of its own.</summary>
    internal static bool Searches(string site)=>Shops.ContainsKey(site);
    static QuickPage? Site(string s)
    {
        string site="(?<s>"+string.Join("|",Shops.Keys)+")";
        var m=Regex.Match(s,$"^search (?:on |in |through )?{site} for (?<x>.+)$",Opt);
        if(!m.Success)m=Regex.Match(s,$"^(?:search|look|shop|browse)(?: for| up)? (?<x>.+?) (?:on|in|at) {site}$",Opt);
        if(!m.Success)m=Regex.Match(s,$"^(?:find|show|get|look up)(?: me)? (?<x>.+?) on {site}$",Opt);
        if(!m.Success)m=Regex.Match(s,$"^(?:open|go to) {site},? and (?:then )?(?:search|look)(?: for| up)? (?<x>.+)$",Opt);
        if(!m.Success)m=Regex.Match(s,"^(?:watch|find|put on|play) (?<x>.+?) on (?<s>netflix|twitch)$",Opt);
        // "Target" and "steam" are ordinary words too.
        if(!m.Success)return null;
        string x=Regex.Replace(m.Groups["x"].Value.Trim(),"^(?:for|some) ","",Opt);
        if(Vague(x) || Regex.IsMatch(x,@"\b(?:and|then) (?:add|buy|order|click|open|play|put|sort|message|send|save|download|tell|compare)\b|^(?:my |the )?(?:settings?|account|profile|orders?|messages?|notifications?|cart|basket|wish ?list|playlists?|history|list|inbox|feed|front page|home ?page|search (?:bar|box|button|field)|menu|button|link|tab|latest|new releases)$|\b(?:button|icon|link|checkbox|drop ?down|text box)$",Opt))return null;
        var (name,url)=Shops[m.Groups["s"].Value];
        return new(url+Esc(x),name,$"Searching {name} for {x}.");
    }

    // ---- News ---------------------------------------------------------------------------------
    static QuickPage? News(string s)
    {
        const string paper="(?:news|headlines|top stories|news headlines|news stories)",which="(?:(?:latest|current|recent|newest|top|breaking|today's|main|daily|morning|most recent) )*";
        const string day="(?: (?:today|now|for today|of the day|for the day|this morning|this evening|tonight|this week|right now|from today))?";
        var m=Regex.Match(s,$"^(?:(?:what(?:'s| is| are|s)|tell me|show me|give me|get me|read me|read|open|find|find me|check|let me (?:hear|see)|i want (?:to (?:hear|see|know) )?|play|bring up|get|see|know|what about) )?(?:me )?(?:about )?(?:all )?(?:the |some )?{which}{paper}{day}(?: (?:about|on|of|from|in|for|regarding|concerning) (?<x>.+?))?{day}$",Opt);
        if(!m.Success)m=Regex.Match(s,$"^(?:(?:what(?:'s| is| are|s)|tell me|show me|give me|get me|read me|read|open|find|find me|check) )?(?:the |some )?{which}(?<x>(?:world|international|global|national|us|u\\.s\\.|american|uk|local|sports?|football|soccer|basketball|baseball|tech|technology|science|business|financial|stock market|entertainment|celebrity|movie|gaming|game|music|health|politics|political|weather|space|crypto|ai)) {paper}{day}$",Opt);
        if(!m.Success)m=Regex.Match(s,"^(?:what's|what is) (?:happening|going on) in (?<x>the world|the news|world news|politics|sports)"+day+"$|^what(?:'s| is) the latest (?:news )?(?:on|about|with|from) (?<x>.+)$",Opt);
        if(!m.Success)return null;
        string x=m.Groups["x"].Value.Trim();
        if(x!="" && (Vague(x) || Regex.IsMatch(x,@"\b(?:made|makes|was|were|has|had|came|said|broke|spread|spreads)\b",Opt) || Regex.IsMatch(x,@"^(?:the |my |your )?(?:project|task|download|update|work|job|build|test|order|file|call|email|conversation|godview|train|feed|provider|company)s?\b|\b(?:meeting|someone|something|particular|my|our|hundred|[ap]m)\b|^in\b|\btell me\b|\b(?:and|then) (?:open|click|send|save|tell)\b",Opt)))return null;
        x=Regex.Replace(x,"^(?:the )?(?=world$)|^the news$","",Opt);
        return x==""?new("https://news.google.com/","Google News","Here’s the news."):new("https://news.google.com/search?q="+Esc(x),"Google News",Regex.IsMatch(s,"\\b"+Regex.Escape(x)+" (?:news|headlines|top stories|stories)",Opt) || x=="world"?$"Here’s the {x} news.":Regex.IsMatch(s,"\\bfrom "+Regex.Escape(x),Opt)?$"Here’s the news from {x}.":$"Here’s the news about {x}.");
    }

    // ---- Routes, traffic and places ------------------------------------------------------------
    // A level, a page or a goal is reached, not driven to.
    const string NoTrip=@"\b(?:levels?|stages?|chapters?|pages?|steps?|rounds?|ranks?|rows?|slides?|lines?|episodes?|versions?|points?|percent|followers|subscribers|zero|sixty)(?: (?:\d\S*|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|\w+teen|twenty))?$";
    // "The library in Steam", "the store in the Xbox app": what stands behind "in" has to be a place on the map.
    static bool Inside(string to)=>Regex.Match(to,@" (?:in|inside|on|within) (?<p>(?!(?:the (?:city|town|area|mall|center|centre|neighborhood|north|south|east|west)|town|my area|my town|this town)\b).+)$",Opt) is {Success:true} m && !QuickPlaces.Known(Regex.Replace(m.Groups["p"].Value,"^the ","",Opt).ToLowerInvariant()) && !Regex.IsMatch(m.Groups["p"].Value,@"\b(?:street|st|avenue|ave|road|rd|boulevard|blvd|drive|lane|way|highway|square|county|park|downtown|heights|village|beach|valley|hills?|springs|falls|city|bay)\b|\d",Opt) && Regex.IsMatch(to,@"^(?:the |my |a )?(?:[\p{L}]+ )?(?:library|store|shop|bank|home|page|menu|market|settings|house|work|station|center|centre|park|school|office|mall)\b",Opt);
    static QuickPage? Trip(string s)
    {
        const string dir="https://www.google.com/maps/dir/?api=1";
        if(Regex.IsMatch(s,"^(?:(?:how(?:'s| is)|what(?:'s| is)|show me|show|check|tell me(?: about)?|is there(?: any| much| a lot of)?|how bad is|how heavy is|what(?:'s| is) up with) )(?:the |my |any )?(?:current |local |live )?traffic(?: (?:report|update|map|conditions?|like|looking))*(?: (?:like|today|now|right now|here|around here|near me|outside|this morning|this evening|in my area))*$|^(?:the )?traffic(?: (?:report|update|map|conditions?|today|now))+$",Opt))
            return new("https://www.google.com/maps/@?api=1&map_action=map&layer=traffic","Google Maps","Here’s the traffic map.");
        if(Traffic(s) is {} jam)return jam;
        var m=Regex.Match(s,@"^(?:(?:show|give|get|find|bring up|look up|i need|need|map out|open)(?: me)? )?(?:the |some |driving |walking )*(?:directions?|route|way|fastest route|best route|quickest route|fastest way|best way|quickest way) (?:from (?<a>.+?) to (?<b>.+?)|to (?<b>.+?)(?: from (?<a>.+?))?)(?: (?:by|on|using) (?<by>car|foot|bike|bicycle|train|bus|public transport|transit|walking|driving))?(?: on google maps| on the map| in google maps)?$",Opt);
        bool ask=false;
        if(!m.Success){ask=true;m=Regex.Match(s,@"^(?:what(?:'s| is) the (?:travel|drive|driving|walking) time|how long (?:does it take|will it take|would it take|is the (?<by>drive|walk|bike ride|train ride|bus ride))(?: me)?(?: to (?<by>drive|walk|bike|cycle|get|go|travel))?|how (?:far|long) of a (?<by>drive|walk) is it|how far(?: away)? is it)(?: from (?<a>.+?))? to (?:get to )?(?:go to )?(?<b>.+?)(?: from (?<a>.+?))?(?: (?:by|on|using) (?<by>car|foot|bike|bicycle|train|bus))?$",Opt);}
        if(m.Success && Regex.IsMatch(m.Groups["b"].Value+" "+m.Groups["a"].Value,@"\b(?:considering|tomorrow|tonight|by (?:train|car|bus|bike|boat|foot|plane)|distance|here to|this|that|these|those|it)\b|^(?:go|get)\b",Opt))return null;
        if(!m.Success)m=Regex.Match(s,@"^how (?:is|'s|bad is|heavy is) (?:the )?traffic (?:from (?<a>.+?) )?to (?<b>.+?)(?: (?:right now|now|today))?$|^how far(?: away)? is (?<b>.+?) from (?<a>here|my (?:house|home|place|location)|me|.+)$",Opt);
        if(!m.Success)return null;
        string a=Here(m.Groups["a"].Value),b=m.Groups["b"].Value.Trim();
        // Nobody here knows it. The form step says so.
        if(Regex.IsMatch(b,"^(?:my|the|our) destination$",Opt))return null;
        // "The way to fix this", "the best way to learn Spanish" and "directions to assemble it" aren't trips.
        string head=Regex.Match(s,@"\b(?:way|route)\b",Opt).Value;
        if(Vague(b) || a!="" && Vague(a) || Regex.IsMatch(b,@"^(?:the )?(?:moon|sun|mars|settings|desktop|download|install|load|finish|space|stars?)\b|\b(?:file|app|program|website|menu|tab|page|settings?|folder|screen|button|section|dialog|window)$|"+NoTrip,Opt) || Inside(b))return null;
        bool place=Regex.IsMatch(b,@"^(?:the |a |my )?(?:nearest |closest )?(?:airport|station|train station|bus station|beach|mall|hospital|office|work|home|house|school|university|gym|store|bank|library|museum|park|downtown|center|centre|zoo|stadium|post office|pharmacy|doctor|dentist|hotel|church|city|supermarket)\b|\d",Opt) || QuickPlaces.Known(b) || Regex.IsMatch(b,@"\b(?:street|st|avenue|ave|road|rd|boulevard|drive|lane|airport|station|beach|mall|university|park|hotel|hospital|museum|city|center|centre|square)$",Opt);
        if(head!="" && !place || Regex.IsMatch(b,@"^(?:level|stage|round|page|chapter|episode|season|rank|version|step) (?:\d+|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty)$|^(?:the )?(?:last|next|final) (?:level|stage|round|chapter|episode)$",Opt))return null;
        // "How long does it take to go to sleep", "how far is it to finish".
        if(ask && !place && !Regex.IsMatch(s,@"\b(?:drive|driving|walk|walking|bike|cycle|by (?:car|train|bus|foot)|travel time)\b",Opt))return null;
        string by=m.Groups["by"].Value.ToLowerInvariant() switch{"foot" or "walking" or "walk"=>"walking","bike" or "bicycle" or "cycle" or "bike ride"=>"bicycling","train" or "bus" or "public transport" or "transit" or "train ride" or "bus ride"=>"transit","car" or "driving" or "drive"=>"driving",_=>Regex.IsMatch(s,"\\bwalking\\b",Opt)?"walking":""};
        if(Regex.IsMatch(b,"^(?:my )?(?:home|house|work|office|place)$",Opt))b=Regex.Replace(b,"^my ","",Opt);
        return new(dir+(a==""?"":"&origin="+Esc(a))+"&destination="+Esc(b)+(by==""?"":"&travelmode="+by),"Google Maps",$"Here’s the way {(a==""?"":"from "+a+" ")}to {b}, with the travel time.");
    }
    static string Here(string a)=>Regex.IsMatch(a.Trim(),"^(?:here|me|my (?:current )?(?:location|place|position)|where i am)$",Opt)?"":a.Trim();
    static QuickPage? Places(string s)
    {
        const string near="(?:near me|nearby|near here|around here|close by|close to me|close to here|in my area|in this area|in the area|in (?:the |my )?local area|in town|that are in (?:the|this|my) area|around me|near my (?:location|house|place|home)|near by|near to me)";
        const string kind="(?:restaurants?|hotels?|caf[eé]s?|coffee shops?|bars?|pubs?|gas stations?|pharmac(?:y|ies)|supermarkets?|grocery stores?|hospitals?|banks?|atms?|parks?|gyms?|museums?|theaters?|cinemas?|movie theaters?|parking|bakery|bakeries|mechanics?|shops?|stores?|malls?|airports?|libraries|library|post offices?|dentists?|doctors?)";
        const string ask=@"(?:(?:where(?:'s| is| are| can i find)|find(?: me)?|show(?: me)?|get me|give me|tell me|what(?:'s| is| are)|which|are there|is there|search(?: for)?|look for|look up|i(?:'m| am) looking for|recommend|suggest|list|any|name|(?:take|direct|bring|guide|lead) me to(?= the (?:nearest|closest)|.* (?:near me|nearby|around here)$)|what(?:'s| is) the (?:quickest|fastest|best) way to(?= the (?:nearest|closest))) )+(?:me )?";
        string x="";
        s=Regex.Replace(s,@"^where (?:can|could|should) (?:i|we) (?:find|get|buy|go for|eat) (?=.)","find ",Opt);
        // "Where is the nearest gas station", "coffee shops near me", "Italian restaurants in Boston".
        var m=Regex.Match(s,$"^(?:{ask})?(?:the |a |an |some |any |all )*(?<x>(?:nearest|closest) .+?)(?: (?:to me|to here|{near}))?$",Opt);
        if(m.Success && m.Groups["x"].Value.Split(' ').Length<=6)x=m.Groups["x"].Value;
        else if((m=Regex.Match(s,$"^(?:{ask})?(?:the |a |an |some |any |all |good |best |local |cheap(?:est)? |place to (?:get|buy|eat) )*(?<x>.+?),? {near}(?: open now| open today)?$",Opt)).Success)x=m.Groups["x"].Value+" near me";
        else if((m=Regex.Match(s,$"^(?:{ask})?(?:the |a |an |some |any |all )*(?<x>(?:(?:good|best|cheap|nice|top|italian|chinese|mexican|indian|thai|japanese|french|greek|korean|vegan|vegetarian|local|sushi|pizza|steak|seafood) )*{kind} (?:in|near|around|at|close to) .+)$",Opt)).Success)x=m.Groups["x"].Value;
        else if((m=Regex.Match(s,"^(?:(?:show|find|get|open|give|look up|bring up|pull up)(?: me)? )?(?:where )?(?<x>.+?)(?: is)? on (?:the |a )?(?:google )?maps?$|^where(?:'s| is| are) (?<x>.+?) on (?:the |a )?(?:google )?maps?$|^(?:(?:show|find|get|open|give|bring up|pull up)(?: me)? )?(?:a |the )map of (?<x>.+)$",Opt)).Success)x=Regex.Replace(m.Groups["x"].Value,"^(?:where )","",Opt);
        // "The best hotels in London are expensive" says something, and asks for nothing.
        if(!Regex.IsMatch(s,"^(?:which|what|where|find)\\b",Opt) && Regex.IsMatch(x,@"\w (?:is|are|was|were) \w",Opt))return null;
        // "It's probably a car alarm somewhere nearby": a guess, not a wish to go there.
        if(Regex.IsMatch(s,@"^(?:so |well |but |and )*(?:it|that|this|there|he|she|they|someone|somebody)(?:'s|'re| is| are| was| were| must| might)\b",Opt))return null;
        // "Stores in this game", "bars in that chart" are on the screen or in a story.
        if(Regex.IsMatch(x,@"\b(?:in|around|at) (?:this|that|these|those) (?!(?:time|moment|hour|town|city|area|neighborhood)\b)",Opt))return null;
        if(x=="" || Vague(Regex.Replace(x," near me$","",Opt)) || Regex.IsMatch(x,@"\b(?:button|icon|link|tab|window|option|settings?|menu|exit|word|result|number|cell|corner|edge|star|planet|friend|person|value|match|devices?|printers?|networks?|wi-?fi|bluetooth|speakers?|users?|traffic|weather|news|events?|movies?|people|jobs?|locations?|the web|going on|worth|look up|search|is|ubers?|lyfts?|thing|rank|name of|everywhere|happening|interesting|until|after|will|need)\b|[,:“”]|^(?:hold|stay|sit|stand|come|keep|lie|sleep|walk|lean|snuggle|cuddle)\b|\b(?:outages?|rental car)\b|^(?:am|are|you|where|schedule|ask|know|planned|web|google|anything|olly|whats|what|who|how|why|do|does|did|can|i|you|we)\b",Opt))return null;
        return new("https://www.google.com/maps/search/?api=1&query="+Esc(x),"Google Maps",Regex.IsMatch(x," near me$",Opt)?$"Here’s the map for {Regex.Replace(x," near me$","",Opt)} near you.":Regex.IsMatch(x,"^(?:nearest|closest)",Opt)?$"Here’s the {x} on the map.":$"Here’s the map for {x}.");
    }
    static QuickPage? Recipe(string s)
    {
        var m=Regex.Match(s,"^(?:show me|give me|get me|find me|look up|google|i need|i want|pull up|bring up|open|(?=recipes? for )|find (?=an? )|what(?:'s| is) (?=an? (?:good|easy|simple|quick) ))(?: me(?= ))? ?(?:a |an |the |some |any )?(?:(?:really |very )?(?:good|easy|simple|quick|best) )*(?:recipes? (?:for|of|to make) (?:making )?(?<x>.+)|(?<x>.+?) recipes?)$",Opt);
        if(!m.Success)return null;
        string x=Regex.Replace(m.Groups["x"].Value,"^(?:a|an|the|some) ","",Opt);
        return Vague(x) || x.Split(' ').Length>6 || Regex.IsMatch(x,"^(?:best|good|easy|simple|quick|some|nice)$|\\b(?:tab|page|about|site|website|book|app|video)\\b",Opt) || Regex.IsMatch(x,"^(?:my|your|our|his|her|new|good|easy|more|other|another|last|next|saved)\\b",Opt)?null:new("https://www.google.com/search?q="+Esc(x+" recipe"),"Google",$"Here are recipes for {x}.");
    }

    // ---- A post for X, ready to be sent by the person ----------------------------------------------
    static QuickPage? Post(string raw)
    {
        string s=Lead(raw);
        var m=Regex.Match(s,@"^(?:(?:post|send|write|make|create|compose|publish)(?: out)? (?:a |an |this |the )?(?:new )?(?:tweet|post (?:on|to|for) (?:x|twitter))(?: (?:saying|that says|which says|with the text|that|reading)[:,]?|[:,]) ?|tweet(?: (?:that|this|out|saying)[:,]?|[:,])? )(?<x>.+)$",Opt);
        if(!m.Success)return null;
        string x=m.Groups["x"].Value.Trim(' ','"','“','”');
        // "Tweet hello and then open YouTube", "tweet good morning, don't post it yet": more than the words of the post.
        if(SecretRule.Found(x) || More.IsMatch(x) || Regex.IsMatch(x,@"\b(?:don't|do not|without|before you|not) (?:\w+ )?(?:post|send|publish|tweet|submit)\w*\b|\b(?:just|only) (?:draft|write) it\b|\bas a draft\b",Opt))return null;
        if(x.Length is <2 or >280 || Regex.IsMatch(x,@"^(?:it|this|that|something|about\b.*|my (?:current )?location|(?:the |a |this )?(?:picture|photo|link|page|video)\b.*|to .+|at .+|(?:an? |the |my |this )*(?:(?:customer|negative|positive|short|long|funny|quick|angry) )*(?:complaints?|complain|errors? reports?|reviews?|response|reply|message|joke|poem|status|feedback|thread|consumer service|customer service)\b.*|(?:the )?following\b.*|for me\b.*|(?:on|with) .*|the current .*|.*\b(?:complaint|consumer service|error log)\b.*|(?:[\p{L}\d'@]+ ){1,4}(?:about|to let|that (?:i|we|there|my|their|your|the|its)|and (?:tell|let|ask|say))\b.*|[\p{L}']+(?: [\p{L}']+)? customer service\b.*)$",Opt))return null;
        if(Secret(x))return null;
        return new("https://x.com/intent/tweet?text="+Esc(Up(x)),"X","The post is filled in on X. It only goes out when you press Post.");
    }
}
