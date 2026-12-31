using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>The time here and elsewhere, dates, and how long until something. Works from the clock it is given.</summary>
internal static class QuickDates
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-US");
    static readonly string[] Months="january february march april may june july august september october november december".Split(' ');
    static readonly string[] Days="sunday monday tuesday wednesday thursday friday saturday".Split(' ');
    const string Ask=@"(?:(?:can|could) you )?(?:please )?(?:tell me |do you know |check |give me )?";
    const string Now=@"(?: (?:right )?now| at the moment| currently| today)?";
    const string Clock=@"(?:(?<h>\d{1,2})(?::(?<m>\d{2}))? ?(?<ap>a\.?m\.?|p\.?m\.?)?(?: o'?clock)?|(?<w>noon|midnight|midday))(?: in the (?:morning|afternoon|evening)| at night)?";

    /// <param name="utc">The moment now.</param>
    /// <param name="here">The time zone of this PC.</param>
    /// <param name="shown">How this PC writes a time.</param>
    internal static string? Read(string cmd,DateTime utc,TimeZoneInfo here,CultureInfo shown)
    {
        if(cmd.Length is 0 or >130)return null;
        string s=Reworded(Digits(cmd));
        // "What time is it in Tokyo when it's 9 am here" is the same question the other way round, and so is the difference to "here".
        s=Regex.Replace(s,@"^(?:so )?(what time (?:is it|will it be|would it be) (?:in |on )?[\p{L}. ,]+?),? (?:when|if) (it(?:'s| is) .+)$","$2, $1",Opt);
        s=Regex.Replace(s,@"^(?:(?:what's|what is) )?(?:the )?time difference between (?:(?<p>.+) and (?:here|me|us)|(?:here|me|us) and (?<p>.+))$","what's the time difference with ${p}",Opt);
        var now=TimeZoneInfo.ConvertTimeFromUtc(utc,here);
        string T(DateTime t)=>t.ToString("t",shown);
        return ZoneOf(s,utc,now,T)??NextHoliday(s,now,shown)??Time(s,utc,now,here,T)??Date(s,now,here)??QuickClock.Read(s,now,T)??Until(s,now,T);
    }

    /// <summary>Other words for the few questions that the rules below know: "in Rome, what time is it", "Italy's timezone", "miami time zone is what".</summary>
    static string Reworded(string s)
    {
        s=Regex.Replace(s,@"\btimezone\b","time zone",Opt);
        s=Regex.Replace(s,@"^(?:i want to|i wanna|i need to|i'd like to) know (?=what|which|the)","",Opt);
        if(Regex.IsMatch(s,@"^what (?:does the clock say|does it say on the clock|time is it (?:exactly|precisely|getting to be|by now))$",Opt))return "what time is it";
        const string p=@"(?<p>[\p{L}., ]+?)";
        const string zone="time zone";
        // "The central time zone" is a time of its own, and "the peruvian time zone" that of a country.
        s=Regex.Replace(s,@"\bin (?:the )?(?!what|which|a |my |this |that )(?<p>[\p{L}]+(?: [\p{L}]+)?) time zone\b","in ${p} time",Opt);
        Match m;
        if((m=Regex.Match(s,@"^(?:in|over in|for) "+p+@",? (?:what's|what is|what) (?:the )?(?:current )?time(?: is it)?(?<n> now| right now)?$",Opt)).Success ||
           (m=Regex.Match(s,@"^what time (?:would|will|might) it be (?:over )?in "+p+@"(?: right now| now| at the moment)$",Opt)).Success ||
           (m=Regex.Match(s,@"^(?:what's|what is|the|what) (?:the )?(?:current )?time (?:is it )?(?:right now |now |currently )?(?:over )?(?:in|on) "+p+@" time(?: right now| now)?$",Opt)).Success ||
           (m=Regex.Match(s,@"^(?:what's|what is|the|what) (?:the )?(?:current )?time (?:it is |is it )(?:right now |now )?(?:over )?(?:in|on) "+p+@" time(?: right now| now)?$",Opt)).Success)
            return "what time is it in "+Regex.Replace(m.Groups["p"].Value," time$","",Opt);
        if((m=Regex.Match(s,"^(?:in )?(?:what|which) "+zone+" (?:(?:is|are|does|do|would|should) |(?=.+ (?:is|are|be) (?:in|on)$))(?:the )?"+p+"(?: (?:in|have|use|on|be in|is in|are in|uses|has|is on))?$",Opt)).Success ||
           (m=Regex.Match(s,"^(?:for|in) "+p+",? (?:what|which) "+zone+"(?: is it| are they| do they use)?(?: in)?$",Opt)).Success ||
           (m=Regex.Match(s,"^"+p+" (?:is|are) (?:in|on) (?:what|which) "+zone+"$",Opt)).Success ||
           (m=Regex.Match(s,"^(?:(?:what's|what is|search for|search|check|please search for) )?(?:the )?(?:applicable |correct |right |current )?"+zone+" (?:for|of|in) "+p+"(?: is what)?$",Opt)).Success ||
           (m=Regex.Match(s,"^(?:(?:what's|what is|search for|search|check|please search for) )?"+p+"(?:'s)? "+zone+"(?: is what)?$",Opt)).Success)
            return QuickPlaces.Find(m.Groups["p"].Value,out _,out _).Length>0?"what time zone is "+m.Groups["p"].Value+" in":s;
        return s;
    }
    static string? ZoneOf(string s,DateTime utc,DateTime now,Func<DateTime,string> T)
    {
        var m=Regex.Match(s,@"^what time zone is (?<p>[\p{L}., ]+?) in$",Opt);
        if(!m.Success)return null;
        var found=QuickPlaces.Find(m.Groups["p"].Value,out string? country,out bool clock);
        if(found.Length==0 || clock)return null;
        string One((string Name,string Zone) x)
        {
            if(QuickPlaces.Zone(x.Zone) is not {} zone)return "";
            var gap=zone.GetUtcOffset(utc);
            string named=x.Zone switch{"America/New_York" or "America/Detroit" or "America/Indiana/Indianapolis" or "America/Kentucky/Louisville" or "America/Toronto"=>"Eastern time","America/Chicago" or "America/Winnipeg"=>"Central time","America/Denver" or "America/Boise" or "America/Edmonton"=>"Mountain time",
                "America/Phoenix"=>"Mountain time without daylight saving","America/Los_Angeles" or "America/Vancouver"=>"Pacific time","America/Anchorage"=>"Alaska time","Pacific/Honolulu"=>"Hawaii time",
                _=>gap==TimeSpan.Zero?"UTC, the same as Greenwich":$"UTC {(gap>TimeSpan.Zero?"plus":"minus")} {Math.Abs(gap.Hours)}{(gap.Minutes==0?"":":"+Math.Abs(gap.Minutes).ToString("00"))}"};
            return $"{Capital(x.Name)} is on {named}, where it’s {T(TimeZoneInfo.ConvertTimeFromUtc(utc,zone))} now.";
        }
        var texts=found.Select(One).ToArray();
        return texts.Contains("")?null:(country!=null && texts.Length>1?country+" has several time zones. ":"")+string.Join(" ",texts);
    }
    // Only for a PC that is set to the US. Elsewhere a page answers it.
    static string? NextHoliday(string s,DateTime now,CultureInfo shown)
    {
        if(s!="what is the next holiday" || !shown.Name.EndsWith("-US",StringComparison.Ordinal))return null;
        var next=new[]{"new years day","martin luther king day","presidents day","memorial day","juneteenth","independence day","labor day","columbus day","veterans day","thanksgiving","christmas"}
            .SelectMany(d=>new[]{now.Year,now.Year+1}.Where(y=>Holiday(d,y,out _,out _)).Select(y=>{Holiday(d,y,out var day,out _);return (Name:d,Day:day);})).Where(x=>x.Day>now.Date).MinBy(x=>x.Day);
        int days=(next.Day-now.Date).Days;
        string name=next.Name switch{"new years day"=>"New Year’s Day","martin luther king day"=>"Martin Luther King Jr. Day","presidents day"=>"Presidents’ Day",var n=>Capital(n)};
        return $"The next federal holiday is {name}, {(days==1?"tomorrow":$"in {days} days")}, on {next.Day.ToString("dddd, MMMM d",En)}.";
    }
    static readonly string[] Ones="one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen".Split(' ');
    static readonly string[] Firsts="first second third fourth fifth sixth seventh eighth ninth tenth eleventh twelfth thirteenth fourteenth fifteenth sixteenth seventeenth eighteenth nineteenth twentieth thirtieth".Split(' ');
    // "Eight thirty pm" is 8:30 pm, "the twenty first of May" is the 21st, "nineteen seventy two" is 1972.
    static string Digits(string s)
    {
        string one=string.Join("|",Ones.OrderByDescending(x=>x.Length)),low=string.Join("|",Ones.Take(9)),ten="twenty|thirty|forty|fifty";
        int Two(string w){int n=0;foreach(string x in w.Split([' ','-'],StringSplitOptions.RemoveEmptyEntries)){int i=Array.IndexOf(Ones,x);n+=i>=0?i+1:x switch{"twenty"=>20,"thirty"=>30,"forty"=>40,"fifty"=>50,"sixty"=>60,"seventy"=>70,"eighty"=>80,"ninety"=>90,_=>0};}return n;}
        s=Regex.Replace(s,@"\b(?<h>"+one+@")(?: (?:oh )?(?<m>(?:"+ten+@")(?:[ -](?:"+low+@"))?|"+one+@"))? (?<ap>[ap]\.?m\b\.?|o'?clock)",m=>
            Two(m.Groups["h"].Value) is >0 and <13 and var h?h+(m.Groups["m"].Success?":"+Two(m.Groups["m"].Value).ToString("00"):"")+" "+m.Groups["ap"].Value:m.Value,Opt);
        s=Regex.Replace(s,@"\b(?:(?<t>twenty|thirty)[ -])?(?<f>"+string.Join("|",Firsts)+@")\b(?! (?:tab|one|link|window|video|result|half|quarter)\b)",m=>{
            int i=Array.IndexOf(Firsts,m.Groups["f"].Value)+1,n=i==21?30:i;
            if(m.Groups["t"].Success)n=n<10?Two(m.Groups["t"].Value)+n:0;
            return n is 0 or >31?m.Value:n+(n is >10 and <14?"th":(n%10) switch{1=>"st",2=>"nd",3=>"rd",_=>"th"});},Opt);
        string month="(?:"+string.Join("|",Months)+")";
        s=Regex.Replace(s,"(?<="+month+@" )(?<n>(?:twenty|thirty)[ -](?:"+low+")|"+one+@"|twenty|thirty)(?=$| (?:nineteen|twenty|two thousand|\d))",m=>Two(m.Value).ToString(CultureInfo.InvariantCulture),Opt);
        return Regex.Replace(s,@"(?<=\d(?:th)? )(?<a>nineteen|twenty) (?<b>(?:"+ten+@"|sixty|seventy|eighty|ninety)(?:[ -](?:"+low+@"))?|"+one+@")$",m=>(Two(m.Groups["a"].Value)*100+Two(m.Groups["b"].Value)).ToString(CultureInfo.InvariantCulture),Opt);
    }

    // ---- Time --------------------------------------------------------------------------------
    static string? Time(string s,DateTime utc,DateTime now,TimeZoneInfo here,Func<DateTime,string> T)
    {
        if(Regex.IsMatch(s,"^"+Ask+@"(?:time|the time|what time is it|what time it is|what's the time|what is the time|what the time is|what time do you have|do you have the time|got the time|what's the time is it|the current time|current time|what's the current time|what is the current time|what time is it here|what time have we got|what time it currently is|what time is it currently|what the current time is|what time now|the time now)"+Now+"$",Opt))
            return $"It’s {T(now)}.";
        Match m;
        // "What time is 3 pm Eastern in London", "3 pm Tokyo time here".
        if((m=Regex.Match(s,"^"+Ask+@"(?:(?:what time is|what's|what is|when is|convert) )?"+Clock+@" (?:in )?(?<a>[\p{L}. ]+?)(?: time)? (?<b>here|my time|our time|local time)$",Opt)).Success ||
           (m=Regex.Match(s,"^"+Ask+@"(?:(?:what time is|what time would|what's|what is|when is|convert) )?"+Clock+@"(?: (?:in )?(?<a>[\p{L}. ]+?))?(?: be)? (?:in|to|for) (?<b>[\p{L}. ,]+)$",Opt)).Success ||
           (m=Regex.Match(s,@"^(?:(?:when|if) )?it(?:'s| is) "+Clock+@"(?: (?:in |on )?(?<a>[\p{L}. ]+?))?,? what time (?:is it|would it be|will it be) (?:in |on )?(?<b>[\p{L}. ,]+)$",Opt)).Success)
            return Convert(m,utc,now,here,T);
        string? place=null;
        if((m=Regex.Match(s,"^"+Ask+@"(?:what time is it|what time it is|what's the time|what is the time|what the time is|the time|time|current time|the current time|what's the current time|what is the current time|what's time|what is time|what time) (?:right now |now |currently )?(?:is it )?(?:over )?(?:in|at|for|on) (?<p>[\p{L}., ]+?)"+Now+"$",Opt)).Success ||
           (m=Regex.Match(s,"^"+Ask+@"(?:what's |what is )(?:the )?(?:current )?(?:time in )?(?<p>[\p{L}. ]+?) time"+Now+"$",Opt)).Success ||
           (m=Regex.Match(s,"^(?:the )?(?:current )?time (?<p>[\\p{L}. ]+?)"+Now+"$",Opt)).Success && QuickPlaces.Find(m.Groups["p"].Value,out _,out _).Length>0 ||
           (m=Regex.Match(s,@"^(?<p>[\p{L}. ]+?) time"+Now+"$",Opt)).Success)place=m.Groups["p"].Value;
        if(place!=null){
            bool named=s.Contains("time in ",StringComparison.Ordinal) || s.Contains("it in ",StringComparison.Ordinal);
            var several=Regex.Split(place,@" and (?:in )?",Opt);
            if(several.Length==2 && several.All(x=>QuickPlaces.Find(x,out _,out _).Length==1))return Elsewhere(several[0])+" "+Elsewhere(several[1]);
            return Elsewhere(place)??(named && Unknown(place) && !QuickPlaces.Known(place)?$"I don’t know which time zone {Capital(place)} is in.":null);
        }
        if((m=Regex.Match(s,"^"+Ask+@"(?:(?:what's|what is) )?(?:the )?(?:time )?difference (?:in time |in hours )?between (?<a>[\p{L}., ]+?) and (?<b>[\p{L}., ]+?)(?: time)?$",Opt)).Success && s.Contains("time",StringComparison.Ordinal) &&
            QuickPlaces.Find(m.Groups["a"].Value,out _,out bool ca) is {Length:1} x1 && QuickPlaces.Find(m.Groups["b"].Value,out _,out bool cb) is {Length:1} x2 && QuickPlaces.Zone(x1[0].Zone) is {} z1 && QuickPlaces.Zone(x2[0].Zone) is {} z2){
            double gap=(z2.GetUtcOffset(utc)-z1.GetUtcOffset(utc)).TotalHours;
            string one=Capital(x1[0].Name)+(ca && !x1[0].Name.StartsWith("the ")?" time":""),two=Capital(x2[0].Name)+(cb && !x2[0].Name.StartsWith("the ")?" time":"");
            return gap==0?$"{one} and {two} have the same time.":$"{two} is {Hours(gap)} {(gap>0?"ahead of":"behind")} {one}.";
        }
        if((m=Regex.Match(s,"^"+Ask+@"(?:(?:what's|what is) the time difference (?:between here and|with|to|between us and|from here to)|how (?:many hours|far) (?:ahead|behind)(?: of (?:us|me))? is|how many hours (?:is|are)) (?<p>[\p{L}., ]+?)(?: (?:ahead|behind|ahead of us|behind us|from here))?$",Opt)).Success){
            var found=QuickPlaces.Find(m.Groups["p"].Value,out _,out bool clock);
            if(found.Length!=1 || QuickPlaces.Zone(found[0].Zone) is not {} zone)return null;
            var gap=TimeZoneInfo.ConvertTimeFromUtc(utc,zone)-now;
            string name=clock?found[0].Name+" time":found[0].Name;
            if(gap==TimeSpan.Zero)return $"{Capital(name)} has the same time as you.";
            return $"{Capital(name)} is {Hours(gap.TotalHours)} {(gap>TimeSpan.Zero?"ahead of":"behind")} you. It’s {T(now+gap)} there.";
        }
        if((m=Regex.Match(s,"^"+Ask+@"(?:what day is it|what's the date|what is the date|what day of the week is it) (?:today |right now )?in (?<p>[\p{L}., ]+)$",Opt)).Success &&
            QuickPlaces.Find(m.Groups["p"].Value,out _,out _) is {Length:1} at && QuickPlaces.Zone(at[0].Zone) is {} there)
            return $"It’s {TimeZoneInfo.ConvertTimeFromUtc(utc,there).ToString("dddd, MMMM d",En)} in {at[0].Name}.";
        return null;

        string? Elsewhere(string p)
        {
            var found=QuickPlaces.Find(p,out string? country,out bool clock);
            if(found.Length==0)return null;
            string One((string Name,string Zone) x)
            {
                if(QuickPlaces.Zone(x.Zone) is not {} zone)return "";
                var t=TimeZoneInfo.ConvertTimeFromUtc(utc,zone);
                return T(t)+(t.Date==now.Date?"":" "+t.ToString("dddd",En))+(clock && !x.Name.StartsWith("the ")?" "+x.Name+" time":(clock?" on ":" in ")+x.Name);
            }
            var texts=found.Select(One).ToArray();
            if(texts.Contains(""))return null;
            return country!=null && texts.Length>1?$"{country} has several time zones. It’s {string.Join(" and ",texts)}.":$"It’s {string.Join(" and ",texts)}.";
        }
        // "What time is it in the video" isn't about a place.
        static bool Unknown(string p)=>p.Length is >2 and <40 && !Regex.IsMatch(p,@"\b(?:the|this|that|my|your|his|her|our|their|a|an|another|which|every|city|town|country|place|zones?|game|video|movie|real life|general|total|other|words?|is|are|was|were|physics|space|history|music|seconds|minutes|hours)\b",Opt);
    }
    static string? Convert(Match m,DateTime utc,DateTime now,TimeZoneInfo here,Func<DateTime,string> T)
    {
        (TimeZoneInfo Zone,string Name)? Side(string said)
        {
            said=said.Trim();
            if(said is "" or "here" or "my time" or "our time" or "local time" or "my time zone")return (here,"here");
            var f=QuickPlaces.Find(said,out _,out bool clock);
            return f.Length==1 && QuickPlaces.Zone(f[0].Zone) is {} z?(z,clock && !f[0].Name.StartsWith("the ")?f[0].Name+" time":(clock?"on ":"in ")+f[0].Name):null;
        }
        if(Side(m.Groups["a"].Value) is not {} a || Side(m.Groups["b"].Value) is not {} b || a.Zone.Id==b.Zone.Id)return null;
        if(At(m,out bool sure) is not {} clock || !sure)return null;
        var day=TimeZoneInfo.ConvertTimeFromUtc(utc,a.Zone).Date;
        DateTime from=DateTime.SpecifyKind(day+clock,DateTimeKind.Unspecified),to;
        try{to=TimeZoneInfo.ConvertTime(from,a.Zone,b.Zone);}catch(ArgumentException){return null;}
        string shift=to.Date>from.Date?" the next day":to.Date<from.Date?" the day before":"";
        return $"{T(from)} {a.Name} is {T(to)}{shift} {b.Name}.";
    }
    static string Hours(double h)
    {
        int all=(int)Math.Round(Math.Abs(h)*60),rest=all%60;
        return (all<60?"":Count(all/60,"hour")+(rest==0?"":" and "))+(rest==0?"":Count(rest,"minute"));
    }
    static TimeSpan? At(Match m,out bool sure)
    {
        sure=true;
        if(m.Groups["w"].Success)return m.Groups["w"].Value=="midnight"?TimeSpan.Zero:TimeSpan.FromHours(12);
        int h=int.Parse(m.Groups["h"].Value,CultureInfo.InvariantCulture),min=m.Groups["m"].Success?int.Parse(m.Groups["m"].Value,CultureInfo.InvariantCulture):0;
        string ap=m.Groups["ap"].Value;
        if(h>23 || min>59 || ap!="" && h is 0 or >12)return null;
        if(ap=="" && h is >0 and <13)sure=m.Groups["m"].Success && h>=10;
        if(ap.StartsWith('p') && h<12)h+=12;
        if(ap.StartsWith('a') && h==12)h=0;
        return new TimeSpan(h,min,0);
    }
    static string Capital(string s)=>string.Join(" ",s.Trim().Split(' ').Select(w=>w.Length==0?w:w is "the"?w:char.ToUpperInvariant(w[0])+w[1..])) is var t && t.Length>0?char.ToUpperInvariant(t[0])+t[1..]:t;

    // ---- Dates -------------------------------------------------------------------------------
    static string Long(DateTime d)=>d.ToString("dddd, MMMM d, yyyy",En);
    static string? Date(string s,DateTime now,TimeZoneInfo here)
    {
        if(Regex.IsMatch(s,"^"+Ask+@"(?:date|the date|the date today|today's date|today date|the current date|current date|(?:what's|what is) (?:the |today's |the current )?(?:date|day)(?: today)?|what (?:day|date) is (?:it|today|it today)|what day of the week is (?:it|today|it today)|what (?:day|date) it is(?: today)?|what day are we|what's today|what is today)"+Now+"$",Opt))return $"Today is {Long(now)}.";
        if(Regex.IsMatch(s,"^"+Ask+@"(?:what year is it|what's the year|what is the year|the year)"+Now+"$",Opt))return $"It’s {now.Year}.";
        if(Regex.IsMatch(s,"^"+Ask+@"(?:what month is it|what's the month|what is the month)"+Now+"$",Opt))return $"It’s {now.ToString("MMMM",En)}.";
        if(Regex.IsMatch(s,"^"+Ask+@"(?:what week (?:is it|are we in)|what week of the year is it|what week number is it|what's the week number|what is the week number|what's the current week number|week number|which week is it)"+Now+"$",Opt))return $"It’s week {ISOWeek.GetWeekOfYear(now)}.";
        if(Regex.IsMatch(s,"^"+Ask+@"(?:when do (?:the|our) clocks (?:change|go (?:forward|back|forwards|backwards))|when (?:does|is) daylight savings?(?: time)?(?: (?:start|end|begin|over))?|when does the time change|when do we change the clocks)(?: next| again| this year)?$",Opt))return Clocks(now,here);
        var left=Regex.Match(s,"^"+Ask+@"how many days (?:(?<a>are there in|are in|does|has|in)|(?:are |is )?(?:left|remain(?:ing)?|until the end)(?: of| in)) (?:(?<t>this|the|next|last) (?<u>month|year)|(?<mo>"+string.Join("|",Months)+")(?: (?<y>\\d{4}))?)(?: have)?$",Opt);
        if(left.Success){
            bool whole=left.Groups["a"].Success;string at=left.Groups["t"].Value;
            if(!whole && at is not ("this" or "the"))return null;
            if(left.Groups["u"].Value=="year"){
                int y=now.Year+(at=="next"?1:at=="last"?-1:0),all=DateTime.IsLeapYear(y)?366:365;
                return whole?$"{y} has {all} days.":$"{all-now.DayOfYear} day{(all-now.DayOfYear==1?"":"s")} left in {y}.";
            }
            var mo=left.Groups["mo"].Success?new DateTime(left.Groups["y"].Success?Math.Clamp(int.Parse(left.Groups["y"].Value,CultureInfo.InvariantCulture),1,9998):now.Year,Array.IndexOf(Months,left.Groups["mo"].Value)+1,1):new DateTime(now.Year,now.Month,1).AddMonths(at=="next"?1:at=="last"?-1:0);
            int days=DateTime.DaysInMonth(mo.Year,mo.Month);
            // February differs, so its year is said too.
            return whole?$"{mo.ToString(mo.Month==2?"MMMM yyyy":"MMMM",En)} has {days} days.":$"{days-now.Day} day{(days-now.Day==1?"":"s")} left in {mo.ToString("MMMM",En)}.";
        }
        var m=Regex.Match(s,"^"+Ask+@"(?:(?:what|which) (?:day|date|day of the week)(?: of the week)? (?:is|was|will|does|did) (?:it (?:be |on )?)?|(?:what's|what is|what was) the (?:date|day)(?: of| on| for)? |(?:what's|what is) |when(?:'s| is| was) |what day of the week (?:is|was) )(?<d>.+?)(?: (?:be|fall|land|be on|on|fall on|land on))*$",Opt);
        if(!m.Success)return null;
        string d=m.Groups["d"].Value;
        bool plain=Regex.IsMatch(s,@"^"+Ask+"(?:what's|what is) (?!the (?:date|day))",Opt);
        if(plain){
            // "What's tomorrow's date", but not "what's Christmas".
            var of=Regex.Match(d,@"^(?<d>.+?)'?s date$",Opt);
            if(!of.Success)return null;
            d=of.Groups["d"].Value;
        }
        bool past=Regex.IsMatch(s,@"\b(?:was|did)\b",Opt),when=Regex.IsMatch(s,@"^"+Ask+"when",Opt);
        if(when && !Holiday(d,now.Year,out _,out _) && !Regex.IsMatch(d,@"^(?:the )?(?:1st|2nd|3rd|4th|5th|last) (?:day|"+string.Join("|",Days)+") (?:of|in) ",Opt))return null;
        if(Day(d,now.Date,past) is not {} day)return null;
        string name=Shown(d);
        string verb=day.Date<now.Date?"was":"is";
        return $"{name} {verb} {(Regex.IsMatch(d,string.Join("|",Months),Opt)?"a "+day.ToString("dddd",En)+(day.Year==now.Year?"":" in "+day.Year):Long(day))}.";
    }
    static string? Clocks(DateTime now,TimeZoneInfo here)
    {
        if(!here.SupportsDaylightSavingTime)return "The clocks don’t change here.";
        for(int i=0;i<370;i++){
            DateTime a=DateTime.SpecifyKind(now.Date.AddDays(i).AddHours(12),DateTimeKind.Unspecified),b=a.AddDays(1);
            var step=here.GetUtcOffset(b)-here.GetUtcOffset(a);
            if(step!=TimeSpan.Zero)return $"The clocks go {(step>TimeSpan.Zero?"forward":"back")} on {Long(b)}.";
        }
        return "The clocks don’t change here in the coming year.";
    }
    static string Shown(string d)
    {
        d=Regex.Replace(d,@"^on |(?<=.) this year$","",Opt);
        d=Regex.Replace(d,@"\b("+string.Join("|",Months.Concat(Days))+@"|christmas|halloween|thanksgiving|easter|valentine|st|patrick|patricks|labor|memorial|independence|juneteenth|veterans|eve|cinco|mayo|fools?|father|mother|black|new|year|day)\b",x=>char.ToUpperInvariant(x.Value[0])+x.Value[1..],Opt);
        return char.ToUpperInvariant(d[0])+d[1..];
    }
    /// <summary>The coming day that words like "friday", "march 3rd" or "the twenty first of may" name, or null.</summary>
    internal static DateTime? Ahead(string said,DateTime today)=>Day(Digits(said),today,false);
    // The day a phrase names. "Was" looks back, everything else looks ahead.
    static DateTime? Day(string d,DateTime today,bool past)
    {
        d=Regex.Replace(d.Trim(),@"^(?:on |it be |be )|,","",Opt);
        d=Regex.Replace(d,@"^(?:the )?(?=\d{1,2}(?:st|nd|rd|th) of )","",Opt);
        switch(d){case "today":return today;case "tomorrow":return today.AddDays(1);case "yesterday":return today.AddDays(-1);case "the day after tomorrow":return today.AddDays(2);case "the day before yesterday":return today.AddDays(-2);}
        var m=Regex.Match(d,@"^(?:in )?(?<n>.+?) (?<u>day|week|month|year)s?(?<x> from (?:now|today)| ago| later)?$",Opt);
        if(m.Success && (d.StartsWith("in ",StringComparison.Ordinal) || m.Groups["x"].Success)){
            var w=m.Groups["n"].Value.Split(' ',StringSplitOptions.RemoveEmptyEntries);int i=0;
            decimal? n=w is ["a" or "an"]?1:QuickNumbers.Number(w,ref i);
            if(n==null || w is not ["a" or "an"] && i!=w.Length || n!=Math.Truncate(n.Value) || n>40000)return null;
            int by=(int)n.Value*(m.Groups["x"].Value==" ago"?-1:1);
            try{return m.Groups["u"].Value switch{"day"=>today.AddDays(by),"week"=>today.AddDays(7d*by),"month"=>today.AddMonths(by),_=>today.AddYears(by)};}catch(ArgumentOutOfRangeException){return null;}
        }
        m=Regex.Match(d,@"^(?<w>next|this|last|this coming|the coming)? ?(?<d>"+string.Join("|",Days)+")$",Opt);
        if(m.Success){
            int gap=(Array.IndexOf(Days,m.Groups["d"].Value)-(int)today.DayOfWeek+7)%7;string w=m.Groups["w"].Value;
            if(w=="last" || past && w=="")return today.AddDays(gap==0?-7:gap-7);
            // "Next Friday" means the one of next week for most people, and the date in the answer shows which.
            return today.AddDays(w=="next" && gap+(int)today.DayOfWeek<7 && gap>0?gap+7:gap==0?7:gap);
        }
        // "The third Monday of this month", "the last day of March".
        m=Regex.Match(d,@"^(?:the )?(?<n>1st|2nd|3rd|4th|5th|last) (?<d>day|"+string.Join("|",Days)+@") (?:of|in) (?:(?<x>this|the|next|last) month|(?<mo>"+string.Join("|",Months)+")(?: (?<y>\\d{4}))?)$",Opt);
        if(m.Success){
            var first=m.Groups["mo"].Success?new DateTime(m.Groups["y"].Success?Math.Clamp(int.Parse(m.Groups["y"].Value,CultureInfo.InvariantCulture),1,9998):today.Year,Array.IndexOf(Months,m.Groups["mo"].Value)+1,1):
                new DateTime(today.Year,today.Month,1).AddMonths(m.Groups["x"].Value switch{"next"=>1,"last"=>-1,_=>0});
            DateTime? In(DateTime f){
                int count=DateTime.DaysInMonth(f.Year,f.Month);
                var fit=Enumerable.Range(0,count).Select(i=>f.AddDays(i)).Where(x=>m.Groups["d"].Value=="day" || x.DayOfWeek==(DayOfWeek)Array.IndexOf(Days,m.Groups["d"].Value)).ToArray();
                int n=m.Groups["n"].Value=="last"?fit.Length:m.Groups["n"].Value[0]-'0';
                return n>fit.Length?null:fit[n-1];
            }
            var found=In(first);
            // A month without a year is the coming one, or the past one after "was".
            return found is {} f1 && m.Groups["mo"].Success && !m.Groups["y"].Success && (past?f1>today:f1<today)?In(first.AddYears(past?-1:1)):found;
        }
        if(Holiday(d,today.Year,out var feast,out _)){
            if(past)return feast<=today?feast:Again(d,today.Year-1);
            return feast>=today?feast:Again(d,today.Year+1);
        }
        // "The 21st" alone is the next one.
        m=Regex.Match(d,@"^(?:the )?(?<n>\d{1,2})(?:st|nd|rd|th)$",Opt);
        if(m.Success){
            int n=int.Parse(m.Groups["n"].Value,CultureInfo.InvariantCulture);
            for(int k=0;k<4;k++){
                var first=new DateTime(today.Year,today.Month,1).AddMonths(past?-k:k);
                if(n<1 || n>DateTime.DaysInMonth(first.Year,first.Month))continue;
                var at=first.AddDays(n-1);
                if(past?at<=today:at>=today)return at;
            }
            return null;
        }
        const string month=@"(?<mo>january|february|march|april|may|june|july|august|september|october|november|december|jan|feb|mar|apr|jun|jul|aug|sept|sep|oct|nov|dec)";
        m=Regex.Match(d,"^"+month+@" (?:the )?(?<n>\d{1,2})(?:st|nd|rd|th)?(?: (?<y>\d{4}))?$",Opt);
        if(!m.Success)m=Regex.Match(d,@"^(?<n>\d{1,2})(?:st|nd|rd|th)?(?: of)? "+month+@"(?: (?<y>\d{4}))?$",Opt);
        if(!m.Success)return null;
        int mo=Array.FindIndex(Months,x=>x.StartsWith(m.Groups["mo"].Value[..3],StringComparison.Ordinal))+1,day=int.Parse(m.Groups["n"].Value,CultureInfo.InvariantCulture);
        if(m.Groups["y"].Success){int y=int.Parse(m.Groups["y"].Value,CultureInfo.InvariantCulture);return y>0 && day>0 && day<=DateTime.DaysInMonth(y,mo)?new(y,mo,day):null;}
        for(int k=0;k<9;k++){
            int y=today.Year+(past?-k:k);
            if(day<1 || day>DateTime.DaysInMonth(y,mo))continue;
            var at=new DateTime(y,mo,day);
            if(past?at<=today:at>=today)return at;
        }
        return null;
    }
    static DateTime? Again(string d,int year)=>Holiday(d,year,out var day,out _)?day:null;
    static bool Holiday(string d,int year,out DateTime day,out bool own)
    {
        own=true;
        string k=Regex.Replace(d.Replace("'",""),@"^(?:the )?(?:next |this )?| (?:this|next) year$|(?<=.) this year$","",Opt);
        DateTime Nth(int month,DayOfWeek w,int n){var a=new DateTime(year,month,1);return a.AddDays(((int)w-(int)a.DayOfWeek+7)%7+7*(n-1));}
        DateTime Last(int month,DayOfWeek w){var a=new DateTime(year,month,DateTime.DaysInMonth(year,month));return a.AddDays(-(((int)a.DayOfWeek-(int)w+7)%7));}
        DateTime? at=k switch{
            "christmas" or "christmas day" or "xmas"=>new(year,12,25),"christmas eve"=>new(year,12,24),"boxing day"=>new(year,12,26),
            "new years" or "new years day" or "new year" or "new year day"=>new(year,1,1),"new years eve" or "new year eve"=>new(year,12,31),
            "halloween"=>new(year,10,31),"valentines day" or "valentines" or "valentine day"=>new(year,2,14),"st patricks day" or "saint patricks day" or "st. patricks day"=>new(year,3,17),
            "april fools" or "april fools day"=>new(year,4,1),"cinco de mayo"=>new(year,5,5),"juneteenth"=>new(year,6,19),"independence day" or "fourth of july" or "4th of july"=>new(year,7,4),"veterans day"=>new(year,11,11),
            "thanksgiving" or "thanksgiving day"=>Nth(11,DayOfWeek.Thursday,4),"black friday"=>Nth(11,DayOfWeek.Thursday,4).AddDays(1),"labor day"=>Nth(9,DayOfWeek.Monday,1),"memorial day"=>Last(5,DayOfWeek.Monday),
            "martin luther king day" or "mlk day"=>Nth(1,DayOfWeek.Monday,3),"presidents day"=>Nth(2,DayOfWeek.Monday,3),"columbus day"=>Nth(10,DayOfWeek.Monday,2),"mothers day"=>Nth(5,DayOfWeek.Sunday,2),"fathers day"=>Nth(6,DayOfWeek.Sunday,3),
            "easter" or "easter sunday"=>Easter(year),"good friday"=>Easter(year).AddDays(-2),_=>null};
        day=at??default;return at!=null;
    }
    static DateTime Easter(int y)
    {
        int a=y%19,b=y/100,c=y%100,d=(19*a+b-b/4-(b-(b+8)/25+1)/3+15)%30,e=(32+2*(b%4)+2*(c/4)-d-c%4)%7,f=(a+11*d+22*e)/451,n=d+e-7*f+114;
        return new(y,n/31,n%31+1);
    }

    // ---- How long until ------------------------------------------------------------------------
    static string? Until(string s,DateTime now,Func<DateTime,string> T)
    {
        var m=Regex.Match(s,"^"+Ask+@"how (?:many (?<u>days|weeks|months|hours|minutes)|long|much time)(?: is it| is there| are there| are left| is left| left| do (?:i|we) have(?: left)?| does it take)? (?:until|till|til|to|before) (?:it(?:'s| is) )?(?<d>.+?)(?: (?:starts?|comes?|is here|gets here|arrives|again))?$",Opt);
        if(m.Success){
            string d=m.Groups["d"].Value,u=m.Groups["u"].Value;
            var c=Regex.Match(d,"^"+Clock+"$",Opt);
            if(c.Success){
                if(u is "days" or "weeks" or "months" || At(c,out bool sure) is not {} at)return null;
                var then=now.Date+at;
                // "Until 5" is the next 5 o'clock.
                if(!sure)while(then<=now)then=then.AddHours(12);
                if(then<=now)then=then.AddDays(1);
                var left=then-now;int all=(int)Math.Ceiling(left.TotalMinutes);
                string text=u=="minutes"?Count(all,"minute"):all<60?Count(all,"minute"):Count(all/60,"hour")+(all%60==0?"":" and "+Count(all%60,"minute"));
                return $"{text} until {T(then)}.";
            }
            if(u is "hours" or "minutes" || Day(d,now.Date,false) is not {} day)return null;
            int days=(day-now.Date).Days;
            if(days==0)return "That’s today.";
            if(days==1)return "That’s tomorrow.";
            string name=Shown(d);
            if(u=="weeks")return $"{Weeks(days)} until {name}.";
            if(u=="months"){int n=0;while(now.Date.AddMonths(n+1)<=day)n++;int rest=(day-now.Date.AddMonths(n)).Days;return $"{(n==0?"":Count(n,"month")+(rest==0?"":" and "))}{(rest==0?"":Count(rest,"day"))} until {name}.";}
            return $"{Count(days,"day")} until {name}. It’s on {(day.Year==now.Year || days<90?day.ToString("dddd, MMMM d",En):Long(day))}.";
        }
        m=Regex.Match(s,"^"+Ask+@"how (?:many (?<u>days|weeks)|long)(?: is it| has it been| have passed| ago was| ago is)?(?: since)? (?<d>.+)$",Opt);
        if(m.Success && (s.Contains(" since ",StringComparison.Ordinal) || s.Contains(" ago was ",StringComparison.Ordinal)) && Day(m.Groups["d"].Value,now.Date,true) is {} before && before<now.Date){
            int days=(now.Date-before).Days;
            return $"{(m.Groups["u"].Value=="weeks"?Weeks(days):Count(days,"day"))} since {Shown(m.Groups["d"].Value)}.";
        }
        return null;
        static string Weeks(int days)=>(days/7==0?"":Count(days/7,"week"))+(days%7==0?"":(days/7==0?"":" and ")+Count(days%7,"day"));
    }
    static string Count(int n,string one)=>n.ToString("N0",CultureInfo.InvariantCulture)+" "+one+(n==1?"":"s");
}
