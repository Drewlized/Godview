using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// Questions that need today's facts: weather, a score, an exchange rate. GODVIEW opens the search in the browser
/// and reads the answer from the page. Pure code: the page text is only ever read, never followed.
/// </summary>
internal sealed record PageAnswer(string Kind,string Search,string Place="",string When="",bool Rain=false,string Team="")
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    const string Day=@"(?: (?<when>today|tonight|tomorrow(?: morning| afternoon| evening| night)?|next week|this (?:morning|afternoon|evening|week|weekend)|(?:on |this |next )?(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)))";
    const string Where=@"(?: (?:in|for|at|around) (?<p>(?!(?:all|this|that|here|home|my place|the (?:moment|area|rest|following|coming|next)|a|bed)\b)(?!(?:the |my |your )?(?:game|video|movie|app|computer|pc|background|oven|room|house|cpu|gpu)\b)[\p{L}][\p{L} .,'-]{1,40}?))";
    const string Tail=Where+"?"+Day+"?"+Where+@"?(?: (?:right )?now| currently| like| be like| going to be(?: like)?| looking(?: like)?| outside| out| out there)*$";

    internal static PageAnswer? Read(string cmd)
    {
        string s=QuickAnswer.Tidy(cmd);
        if(s.Length is 0 or >110 || Told.Only(cmd))return null;
        // An opinion is asked for, not the forecast.
        if(Regex.IsMatch(s,"^(?:do|did|does) (?:you|they|he|she|we) (?:like|love|hate|enjoy)\\b",Opt))return null;
        if(QuickNumbers.MoneyExchange(s) is {} rate)return new("rate",rate);
        if(QuickWords.Rate(s,QuickWords.Home(Money)) is {} free)return new("rate",free);
        return Usual(Weather(s))??Score(s)??QuickWords.Weather(s)??QuickWords.Stock(s);
    }
    static string Money{get{try{return new RegionInfo(CultureInfo.CurrentCulture.Name).ISOCurrencySymbol;}catch(ArgumentException){return "";}}}
    // "The weather in the document" is about what is on the screen.
    internal static bool OnScreen(string p)=>Regex.IsMatch(p,@"\b(?:documents?|docs?|files?|folder|photos?|pictures?|images?|screenshots?|screen|pages?|websites?|site|e-?mails?|messages?|letter|chat|articles?|stor(?:y|ies)|books?|chapter|paragraph|text|titles?|songs?|poems?|charts?|graphs?|tables?|spreadsheets?|sheets?|cells?|columns?|rows?|slides?|presentations?|pdfs?|notes?|reports?|lists?|windows?|tabs?|excel|powerpoint|photoshop|notepad)$",Opt);
    // "At noon", "in the evening" and "for me area" aren't places, and yesterday's weather isn't on the page.
    static PageAnswer? Usual(PageAnswer? w)=>w is {Place:"my area"}?w with{Place="",Search=w.Search.Replace(" my area","")}:w==null || Regex.IsMatch(w.Place,@"^(?:the(?! (?:[a-z]+ )+(?:area|coast|islands?|valley|mountains?|desert|keys)$)|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|noon|midnight|midday|home|me|here|lunch|dinner|work|night|city|my|our|your|\d.*)\b|\b(?:at|for|on|coming|[ap]m|and (?:what|how|when|who|where|will|is|are|do|the|time|tell|open|play)|what)\b",Opt) && !QuickPlaces.Known(w.Place)?null:w;
    static PageAnswer? Weather(string s)
    {
        Match m;bool rain=false;
        const string word="(?:weather(?: forecast| report| update| conditions?)?|forecast|temperature)",soon="(?: outside| out| like| be like| going to be(?: like)?| looking(?: like)?| doing)*";
        if((m=Regex.Match(s,"^(?:(?:what|how)(?:'s| is| will)? )?(?:the |a |today's |tomorrow's |this week's )?(?:current |latest |local )?"+word+soon+Tail,Opt)).Success ||
           (m=Regex.Match(s,"^(?:what|how) (?:the )?"+word+"(?: is| will be)?"+soon+Tail,Opt)).Success ||
           (m=Regex.Match(s,"^what(?:'s| is) it like (?:outside|out)"+Tail,Opt)).Success ||
           (m=Regex.Match(s,"^how (?:hot|cold|warm|chilly|windy) (?:is it|will it be|is it going to be|is it gonna be)(?: outside| out)?"+Tail,Opt)).Success ||
           (m=Regex.Match(s,"^(?:is it|will it be|is it going to be|is it gonna be) (?:hot|cold|warm|sunny|cloudy|windy|nice|chilly|humid|foggy)(?<o> outside| out)?"+Tail,Opt)).Success && (m.Groups["o"].Success || m.Groups["when"].Success || QuickPlaces.Known(m.Groups["p"].Value)) ||
           (m=Regex.Match(s,"^(?:do i need|will i need|should i (?:wear|take|bring)) (?:a|my|an) (?:coat|jacket|sweater|scarf)"+Tail,Opt)).Success){}
        else if((m=Regex.Match(s,"^(?:is it (?:going to |gonna |supposed to )?|will it |should it |(?:will there be|is there going to be|is there) (?:any |a chance of )?)(?<r>rain|snow)(?:ing|y)?(?: outside)?(?: at all)?(?: later)?"+Tail,Opt)).Success ||
                (m=Regex.Match(s,"^(?:what(?:'s| is|'re| are) )?the chances? of (?<r>rain|snow)"+Tail,Opt)).Success ||
                (m=Regex.Match(s,"^(?:do i need|will i need|should i (?:take|bring|carry)) (?:(?:an|my) )?umbrella"+Tail,Opt)).Success)rain=true;
        else if((m=Regex.Match(s,@"^(?<p>[\p{L}][\p{L} .'-]{1,30}) weather"+Day+"?$",Opt)).Success && QuickPlaces.Known(m.Groups["p"].Value)){}
        else return null;
        string when=m.Groups["when"].Value,place=m.Groups["p"].Value.Trim();
        if(OnScreen(place))return null;
        if(when=="" && s.Contains("tomorrow's",StringComparison.Ordinal))when="tomorrow";
        when=Regex.Replace(when,"^(?:on|this|next) (?=[a-z]+day$)","",Opt);
        if(when=="" && s.Contains("this week's",StringComparison.Ordinal))when="this week";
        if(Regex.IsMatch(s,@"\b(?:temperature|forecast)\b.*\b(?:cpu|gpu|computer|sales|oven|setting|ac|a c|fridge|freezer|heater|thermostat)\b",Opt))return null;
        return new("weather","weather"+(place==""?"":" "+place)+(when is "" or "today"?"":" "+when),place,when,rain);
    }
    static PageAnswer? Score(string s)
    {
        const string team=@"(?:the )?(?<t>(?!(?:my|your|our|this|that|it|credit|test|exam|high|a|his|her)\b)[\p{L}\d][\p{L}\d .&'-]{1,40}?)";
        const string end=@"(?: (?:game|match|fight|series))?(?: (?<when>last night|yesterday|today|tonight|right now|on (?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)))?$";
        var m=Regex.Match(s,@"^(?:(?:what's|what is|what was|what are|what were) )?the (?:final |current |latest )?scores? (?:of|in|for|from|on) "+team+end,Opt);
        if(!m.Success)m=Regex.Match(s,"^(?:what's |what is |what was )?(?:the )?"+team+" (?:game |match )?score"+end,Opt);
        if(!m.Success)m=Regex.Match(s,"^did "+team+" (?:win|lose)"+end,Opt);
        if(!m.Success)m=Regex.Match(s,"^who (?:won|is winning) (?=.* (?:game|match|fight|last night|yesterday|today|tonight)\\b)"+team+end,Opt);
        if(!m.Success)return null;
        string name=m.Groups["t"].Value.Trim();
        if(Regex.IsMatch(name,@"^(?:the|the (?:high|final|current|latest|last|best|top)|high|final|current|latest|game|match|sat|iq|fico|apgar|music|film|movie|video|games|matches)$|\b(?:lighthouse|test|exam|quiz|credit|argument|bet|lottery|election|war)\b",Opt))return null;
        if(OnScreen(name))return null;
        string when=m.Groups["when"].Value;
        return new("score",name+" score"+(when is "" or "right now" or "today" or "tonight"?"":" "+when),When:when,Team:name);
    }

    // ---- Reading the page ----------------------------------------------------------------------
    static readonly string[] Skies=["thunderstorm","thunderstorms","scattered thunderstorms","isolated thunderstorms","heavy rain","light rain","rain and snow","rain showers","scattered showers","showers","rain","drizzle","freezing rain","heavy snow","light snow","snow showers","flurries","snow","sleet","hail",
        "mostly sunny","partly sunny","sunny","mostly cloudy","partly cloudy","cloudy","overcast","mostly clear","clear with periodic clouds","clear","fog","mist","haze","smoke","dust","windy","blowing snow","wintry mix"];
    /// <summary>The answer the page itself shows, or null when it can't be read for certain.</summary>
    internal string? From(string page,DateTime now)
    {
        string text=Regex.Replace(page.Replace('\u00a0',' ').Replace("\r",""),@"[ \t]+"," ");
        return Kind switch{"weather"=>FromWeather(text,now),"score"=>FromScore(text),"stock"=>FromStock(text),_=>FromRate(text)};
    }
    string? FromWeather(string text,DateTime now)
    {
        // Google's own weather box has these three together. A page that only mentions a temperature has not.
        var box=Regex.Match(text,@"(?is)(?<t>[-−]?\d{1,3})\s*°?\s*(?<u>°\s*[FC])\b.{0,120}?Precipitation:?\s*(?<r>\d{1,3})\s*%.{0,60}?Humidity:?\s*\d{1,3}\s*%.{0,60}?Wind:?\s*[\d.,]+\s*(?:mph|km/h|m/s|kph)(?<after>.{0,160})");
        if(!box.Success)return null;
        string after=box.Groups["after"].Value;
        var day=Regex.Match(after,@"(?i)\b(?<d>monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b");
        if(!day.Success)return null;
        string want=When switch{"tomorrow" or "tomorrow morning" or "tomorrow afternoon" or "tomorrow evening" or "tomorrow night"=>now.AddDays(1).DayOfWeek.ToString(),"" or "today" or "tonight" or "this morning" or "this afternoon" or "this evening"=>now.DayOfWeek.ToString(),"this week" or "next week" or "this weekend"=>"",_=>When};
        // Another place can be a day ahead, so "today" there may be tomorrow here.
        bool near=When is not ("" or "today") || Place=="";
        if(want=="" || near && !day.Groups["d"].Value.Equals(want,StringComparison.OrdinalIgnoreCase))return null;
        string rest=after[(day.Index+day.Length)..].ToLowerInvariant();
        string? sky=Skies.Select(k=>(k,At:Regex.Match(rest,@"\b"+k+@"\b") is {Success:true} f?f.Index:-1)).Where(x=>x.At>=0).OrderBy(x=>x.At).ThenByDescending(x=>x.k.Length).Select(x=>x.k).FirstOrDefault();
        string where=Place==""?"":" in "+Title(Place),degrees=box.Groups["t"].Value.Replace('-','−')+box.Groups["u"].Value.Replace(" ","");
        string chance=box.Groups["r"].Value;
        string time=When switch{"" or "today"=>"",_=>" "+(When.EndsWith("day",StringComparison.Ordinal)?"on "+Title(When):When)};
        if(Rain)return $"The chance of rain{where}{(time==""?" now":time)} is {chance}%. "+(sky==null?$"It’s {degrees}.":$"The forecast says {sky}, {degrees}.");
        return $"It’s {degrees}{(sky==null?"":" with "+sky switch{"sunny" or "mostly sunny" or "partly sunny"=>sky.Replace("sunny","sunny skies"),"cloudy" or "mostly cloudy" or "partly cloudy"=>sky.Replace("cloudy","cloudy skies"),"clear" or "mostly clear"=>sky.Replace("clear","clear skies"),"overcast" or "windy"=>sky+" weather",_=>sky})}{where}{time}. The chance of rain is {chance}%.";
    }
    string? FromScore(string text)
    {
        string flat=Regex.Replace(text,@"\s*\n\s*"," | ");
        const string name=@"(?<{0}>[A-Z][\p{{L}}\d.&' -]{{1,34}}?)";
        var found=new List<(string A,int X,int Y,string B,int At)>();
        foreach(Match m in Regex.Matches(flat,string.Format(name,"a")+@" ?\| ?(?:\(\d{1,3} ?[-–] ?\d{1,3}(?: ?[-–] ?\d{1,3})?\) ?\| ?)?(?<x>\d{1,3}) ?(?:\| ?)?[-–:] ?(?:\| ?)?(?<y>\d{1,3}) ?\| ?(?:\(\d{1,3} ?[-–] ?\d{1,3}(?: ?[-–] ?\d{1,3})?\) ?\| ?)?"+string.Format(name,"b")+@" ?(?:\||$)",Opt))
            found.Add((m.Groups["a"].Value.Trim(),int.Parse(m.Groups["x"].Value),int.Parse(m.Groups["y"].Value),m.Groups["b"].Value.Trim(),m.Index));
        string key=Team.Split(' ')[^1];
        var ours=found.Where(f=>Has(f.A) || Has(f.B)).ToArray();
        if(ours.Length==0)return null;
        var one=ours[0];
        string around=flat[Math.Max(0,one.At-160)..Math.Min(flat.Length,one.At+260)];
        bool over=Regex.IsMatch(around,@"\b(?:Final|Full[- ]time|FT|Final/OT|AET|After penalties)\b",Opt),live=Regex.IsMatch(around,@"\b(?:Live|LIVE|Half[- ]?time|HT|Q[1-4]|[1-4](?:st|nd|rd|th) (?:quarter|period|half)|(?:Top|Bot|Bottom) \d)\b|\b\d{1,2}(?:\+\d)?['′]",Opt);
        if(over==live)return null;
        string result=one.X==one.Y?$"{one.A} and {one.B} {(over?"drew":"are level at")} {one.X} to {one.Y}":
            $"{(one.X>one.Y?one.A:one.B)} {(over?"beat":"lead")} {(one.X>one.Y?one.B:one.A)} {Math.Max(one.X,one.Y)} to {Math.Min(one.X,one.Y)}";
        return result+(over?".":" right now.");
        bool Has(string n)=>Regex.IsMatch(n,@"(?i)\b"+Regex.Escape(key)+@"\b");
    }
    string? FromStock(string text)
    {
        // "Apple Inc … 254.49 USD +4.70 (1.88%)". The price, its money and the change stand together only in that box.
        var m=Regex.Match(text,@"(?s)(?<p>\d[\d,]*\.\d{1,8})\s*(?<c>USD|EUR|GBP|GBX|CAD|AUD|JPY|INR|CHF|HKD|United States Dollar|Euro|Pound sterling)\b\s*(?<s>[+−-])?\s*[\d,]+(?:\.\d+)?\s*\((?<g>\d{1,3}(?:\.\d+)?)\s*%\)\s*(?<way>[↑↓]|arrow_upward|arrow_downward)?\s*(?<day>today)?");
        if(!m.Success)return null;
        // The name has to stand just above it, so it isn't the box of another company.
        string above=text[Math.Max(0,m.Index-400)..m.Index],first=Place.Split(' ')[0];
        if(!Regex.IsMatch(above,@"(?i)\b"+Regex.Escape(first)+@"\b"))return null;
        string money=m.Groups["c"].Value switch{"USD" or "United States Dollar"=>"dollars","EUR" or "Euro"=>"euros","GBP" or "Pound sterling"=>"pounds","GBX"=>"pence","CAD"=>"Canadian dollars","AUD"=>"Australian dollars","JPY"=>"yen","INR"=>"rupees","CHF"=>"francs",_=>"Hong Kong dollars"};
        bool down=m.Groups["s"].Value is "-" or "−" || m.Groups["way"].Value is "↓" or "arrow_downward",up=m.Groups["s"].Value=="+" || m.Groups["way"].Value is "↑" or "arrow_upward";
        string change=!m.Groups["day"].Success || up==down?"":$", {(down?"down":"up")} {m.Groups["g"].Value}% today";
        return $"{Title(Place)}{(Search.EndsWith("stock price",StringComparison.Ordinal)?" stock":"")} is at {m.Groups["p"].Value} {money}{change}.";
    }
    string? FromRate(string text)
    {
        var m=Regex.Match(text,@"(?s)(?<a>\d[\d,.]*)\s+(?<x>[\p{L}. ]{3,40}?)\s+equals\s+(?<b>\d[\d,.]*)\s*\n?\s*(?<y>[A-Z][\p{L}. ]{2,40})");
        if(!m.Success)return null;
        string asked=Search.Split(' ')[0],goal=Search[(Search.LastIndexOf(" in ",StringComparison.Ordinal)+4)..].Split(' ')[^1];
        // The box must be about the money that was asked for.
        if(!decimal.TryParse(asked,NumberStyles.Any,CultureInfo.InvariantCulture,out var n) || !decimal.TryParse(m.Groups["a"].Value,NumberStyles.Any,CultureInfo.InvariantCulture,out var shown) || n!=shown)return null;
        string stem=goal.TrimEnd('s')[..Math.Min(4,goal.TrimEnd('s').Length)];
        if(!m.Groups["y"].Value.Contains(stem,StringComparison.OrdinalIgnoreCase) && goal is not ("usd" or "eur" or "gbp" or "jpy" or "cad" or "aud" or "chf" or "mxn" or "inr" or "bucks" or "buck"))return null;
        return $"{m.Groups["a"].Value} {m.Groups["x"].Value.Trim()} is {m.Groups["b"].Value} {m.Groups["y"].Value.Trim()} right now.";
    }
    /// <summary>A sentence from the local AI model counts only when every number in it is on the page.</summary>
    const string Contact=@"(?i)@|\bwww\b|://|\b(?:dot (?:com|net|org)|[\p{L}\d-]{2,}\.(?!m\b)\p{L}{2,})\b|\b(?:call|phone|dial|text|whatsapp|subscribe|buy|order|discount|visit)\b|\+\d|\b(?:1[ .-]?)?8(?:00|33|44|55|66|77|88)-\p{L}|\d{7,}|\(\d{2,5}\)|\d{3,}[ -]\d{4}|\b\d{2,}(?:[ .-]\d{2,}){2,}";
    internal static string? Grounded(string reply,string page)
    {
        string s;
        try{
            using var json=System.Text.Json.JsonDocument.Parse(reply);
            if(json.RootElement.ValueKind!=System.Text.Json.JsonValueKind.Object || !json.RootElement.TryGetProperty("answer",out var said) || said.ValueKind!=System.Text.Json.JsonValueKind.String)return null;
            s=Regex.Replace(said.GetString()!.Trim(),@"\s+"," ");
        }catch(System.Text.Json.JsonException){return null;}
        if(s.Length is <4 or >220 || Regex.IsMatch(s,@"\bNONE\b|(?i)\b(?:i (?:can|could|am|don)|not (?:shown|listed|available|mentioned)|click|http)"))return null;
        // An advert on the page may hold a number too. Nothing to call or to open is read aloud.
        if(Regex.IsMatch(s,Contact,Opt))return null;
        var there=Regex.Matches(page,@"\d+(?:[.,]\d+)*").Select(m=>m.Value).ToHashSet();
        var used=Regex.Matches(s,@"\d+(?:[.,]\d+)*").Select(m=>m.Value).ToArray();
        return used.Length>0 && used.All(there.Contains)?s:null;
    }
    internal string Sorry=>Kind switch{"weather"=>"The weather is open in your browser. I couldn’t read it for certain, so please look there.",
        "score"=>"The score is open in your browser. I couldn’t read it for certain, so please look there.","stock"=>"The price is open in your browser. I couldn’t read it for certain, so please look there.",_=>"I don’t know today’s rate for certain, so I won’t guess. The search for it is open in your browser."};
    static string Title(string s)=>QuickPlaces.Find(s,out _,out _) is [var p]?p.Name:string.Join(" ",s.Split(' ').Select(w=>w.Length==0?w:char.ToUpperInvariant(w[0])+w[1..]));
}

/// <summary>What stands on a calendar that is already open on the screen.</summary>
internal static class CalendarAnswer
{
    const RegexOptions Opt=RegexOptions.CultureInvariant|RegexOptions.IgnoreCase;
    /// <summary>"today", "tomorrow" or "next", or null when the question is about something else.</summary>
    internal static string? Read(string cmd)
    {
        if(Told.Only(cmd))return null;
        string s=QuickAnswer.Tidy(cmd);
        const string thing="(?:meetings?|events?|appointments?|calls?)",day="(?: (?:for )?(?<d>today|tomorrow))";
        if(Regex.IsMatch(s,@"^(?:(?:what|when)(?:'s| is) (?:my |the )?next "+thing+"|what(?:'s| is) next on my (?:calendar|schedule|agenda))$",Opt))return "next";
        var m=Regex.Match(s,@"^(?:(?:can you )?(?:tell me |check |read )?(?:what(?:'s| is| do i have) )?(?:on |in )?(?:my |the )(?:calendar|schedule|agenda)"+day+"?|what (?:meetings|events|appointments|calls) do i have"+day+"?|(?:do i have|have i got) (?:any |a |an )?(?:"+thing+"|anything)(?: on my (?:calendar|schedule))?"+day+"?|what(?:'s| is) (?:on )?(?:my |the )?(?:schedule|agenda|calendar)(?: look like| looking like)?"+day+"?|how many "+thing+" do i have"+day+"?|what do i have"+day+"(?: on my calendar)?)$",Opt);
        if(!m.Success)return QuickWords.Calendar(s);
        if(s is "my calendar" or "the calendar" or "check my calendar" or "my schedule" or "the schedule" or "my agenda" or "the agenda")return null;
        return m.Groups["d"].Success?m.Groups["d"].Value:"today";
    }
    internal static bool Shows(string title)=>Regex.IsMatch(title,@"\bcalendar\b",Opt);
    sealed record Entry(string Title,DateTime Day,TimeSpan? Start);
    static readonly string[] Months="january february march april may june july august september october november december".Split(' ');
    static Entry? One(string name)
    {
        if(name.Length is <8 or >500)return null;
        string mo="(?<mo>"+string.Join("|",Months)+")";
        var d=Regex.Match(name,mo+@" (?<n>\d{1,2}),? (?<y>20\d\d)",Opt);
        if(!d.Success)d=Regex.Match(name,@"\b(?<n>\d{1,2}) "+mo+@",? (?<y>20\d\d)",Opt);
        if(!d.Success)return null;
        var t=Regex.Match(name,@"\b(?:from )?(?<h>\d{1,2})(?:[:.](?<m>\d{2}))? ?(?<ap>[ap]\.?m\.?)?\s*(?:to|–|-|until)\s*(?<h2>\d{1,2})(?:[:.](?<m2>\d{2}))? ?(?<ap2>[ap]\.?m\.?)?(?=\W|$)",Opt);
        bool all=Regex.IsMatch(name,@"\ball[- ]day\b",Opt);
        if(!t.Success && !all)return null;
        if(!DateTime.TryParseExact($"{d.Groups["y"].Value}-{Array.IndexOf(Months,d.Groups["mo"].Value.ToLowerInvariant())+1}-{d.Groups["n"].Value}","yyyy-M-d",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day))return null;
        TimeSpan? start=null;
        if(t.Success && !all){
            int h=int.Parse(t.Groups["h"].Value),min=t.Groups["m"].Success?int.Parse(t.Groups["m"].Value):0;
            string ap=(t.Groups["ap"].Success?t.Groups["ap"].Value:t.Groups["ap2"].Value).ToLowerInvariant();
            if(h>23 || min>59)return null;
            if(ap.StartsWith('p') && h<12)h+=12;if(ap.StartsWith('a') && h==12)h=0;
            start=new(h,min,0);
        }
        string rest=name.Remove(d.Index,d.Length);
        if(t.Success)rest=rest.Replace(t.Value,"");
        foreach(string part in rest.Split(',')){
            string p=Regex.Replace(part.Trim(),@"^(?:event:? |calendar event:? )","",Opt);
            if(p.Length<2 || Regex.IsMatch(p,@"^(?:all[- ]day(?: event)?|from|monday|tuesday|wednesday|thursday|friday|saturday|sunday|busy|free|tentative|accepted|declined|recurring.*|\d.*)$",Opt))continue;
            return new(p.Length>60?p[..57].TrimEnd()+"…":p,day,start);
        }
        return null;
    }
    internal static string Say(string which,IEnumerable<string> names,DateTime now,Func<DateTime,string> time)
    {
        var all=names.Select(One).OfType<Entry>().Distinct().OrderBy(e=>e.Day).ThenBy(e=>e.Start??TimeSpan.Zero).ToArray();
        if(which=="next"){
            var next=all.FirstOrDefault(e=>e.Start is {} s && e.Day+s>now);
            if(next==null)return "I see nothing coming up in the calendar on your screen.";
            string on=next.Day==now.Date?"today":next.Day==now.Date.AddDays(1)?"tomorrow":"on "+next.Day.ToString("dddd",CultureInfo.InvariantCulture);
            return $"Next is {next.Title}, {on} at {time(next.Day+next.Start!.Value)}.";
        }
        int ahead=Array.FindIndex(Enum.GetNames<DayOfWeek>(),d=>d.Equals(which,StringComparison.OrdinalIgnoreCase));
        var day=which=="tomorrow"?now.Date.AddDays(1):ahead>=0?now.Date.AddDays((ahead-(int)now.DayOfWeek+7)%7):now.Date;
        which=ahead>=0?"on "+Enum.GetNames<DayOfWeek>()[ahead]:"for "+which;
        var on1=all.Where(e=>e.Day==day).ToArray();
        if(on1.Length==0)return $"I see nothing {which} in the calendar on your screen.";
        var told=on1.Take(5).Select(e=>e.Title+(e.Start is {} s?" at "+time(day+s):", all day")).ToArray();
        string list=told.Length==1?told[0]:string.Join(", ",told[..^1])+" and "+told[^1];
        which=which[(which.IndexOf(' ')+1)..];
        return $"{char.ToUpperInvariant(which[0])+which[1..]}: {list}"+(on1.Length>5?$", and {on1.Length-5} more.":".");
    }
}
