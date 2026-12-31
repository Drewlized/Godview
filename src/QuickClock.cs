using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Clock questions about a length of time: "how long until five", "how long is it from 9:15 to 5", "what time is it in 45 minutes".
/// Works from the clock it is given. Null for anything not fully understood.</summary>
internal static class QuickClock
{
    const RegexOptions Opt=RegexOptions.CultureInvariant;
    static readonly string[] Hours="one two three four five six seven eight nine ten eleven twelve".Split(' ');
    static readonly string[] Days="sunday monday tuesday wednesday thursday friday saturday".Split(' ');
    const string Small="one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve",Teen="thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen",Tens="twenty|thirty|forty|fifty";
    const string Unit="seconds?|secs?|minutes?|mins?|hours?|hrs?";
    const string DayWord=@"today|tonight|tomorrow|yesterday|(?:this |next )?(?:sunday|monday|tuesday|wednesday|thursday|friday|saturday)";
    const string Part=@"(?:in the |this )(?:morning|afternoon|evening)|at night|tonight";
    // One time of day, with its day in front or behind when one is said.
    static string Clock(string n)=>$@"(?:(?<{n}d>{DayWord}) (?:at |by )?)?(?:(?<{n}half>half past|quarter past|quarter to|quarter till|quarter of) )?(?:(?<{n}w>noon|midday|midnight)|(?<{n}h>\d{{1,2}})(?::?(?<{n}m>\d{{2}}))?(?: ?o'?clock)? ?(?<{n}ap>a\.?m\b\.?|p\.?m\b\.?)?)(?: (?<{n}p>{Part}))?(?: (?:on )?(?<{n}e>{DayWord}))?";

    internal static string? Read(string s,DateTime now,Func<DateTime,string> T)
    {
        if(s.Length is 0 or >130)return null;
        s=Numbers(s);
        Match m;
        const string ask=@"^(?:(?:can|could) you )?(?:please )?(?:tell me |do you know |calculate |work out |figure out )?";
        // ---- Until
        if((m=Regex.Match(s,ask+@"how (?:many (?<u>hours|minutes)|(?:much )?(?:longer|long|time|more time))(?: do (?:i|we) have(?: left)?| have (?:i|we) got(?: left)?| is it(?: going to be)?| is there| are there| is left| are left| left| will it be| to go| to wait| does it take)? (?:until|till|til|to|before) (?:it(?:'s| is) )?"+Clock("a")+"$",Opt)).Success){
            if(At(m,"a",now,1) is not {} then || then<=now)return null;
            return $"{Length(then-now,m.Groups["u"].Value)} until {Said(then,now,T)}.";
        }
        // ---- Since
        if((m=Regex.Match(s,ask+@"how (?:many (?<u>hours|minutes)|long|much time)(?: has it been| has passed| have passed| is it| ago was| ago is| was it)?(?: since)? "+Clock("a")+"$",Opt)).Success && Regex.IsMatch(s,@"\b(?:since|ago)\b",Opt)){
            if(At(m,"a",now,-1) is not {} then || then>=now)return null;
            return $"{Length(now-then,m.Groups["u"].Value)} since {Said(then,now,T)}.";
        }
        // ---- Between two times
        if((m=Regex.Match(s,ask+@"how (?:many (?<u>hours|minutes)|long|much time)(?: is it| is there| are there| are| is| does it take| do i work(?: if i work)?| will it be)? (?:between|from) "+Clock("a")+" (?:and|to|until|till|-) "+Clock("b")+"$",Opt)).Success)return Between(m,now,T);
        // ---- Later and earlier
        if((m=Regex.Match(s,ask+@"what time (?:(?:is it|it is|it's|will it be|it will be|would it be|will that be|is that) )?(?<x>in |after )?(?<n>.+?)(?<y> from now| later)?$",Opt)).Success && (m.Groups["x"].Success || m.Groups["y"].Success) && Span(m.Groups["n"].Value) is {} ahead)
            return $"In {Length(ahead,"")} it will be {Said(now+ahead,now,T)}.";
        if((m=Regex.Match(s,ask+@"what time (?:was it|it was|is) (?<n>.+?) (?:ago|earlier|before now)$",Opt)).Success && Span(m.Groups["n"].Value) is {} back)
            return $"{Length(back,"")} ago it was {Said(now-back,now,T)}.";
        // "What's 45 minutes after 3:30", "what time is it 2 hours before noon".
        if((m=Regex.Match(s,ask+@"(?:what(?:'s| is)|what time (?:is|is it|will it be|would it be)) (?<n>.+?) (?<o>after|from|past|before) "+Clock("a")+"$",Opt)).Success && Span(m.Groups["n"].Value) is {} step && At(m,"a",now,0) is {} start){
            bool before=m.Groups["o"].Value=="before";
            var end=before?start-step:start+step;
            string shift=end.Date>start.Date?" the next day":end.Date<start.Date?" the day before":"";
            // Without am or pm the answer has none either: 45 minutes after 3:30 is 4:15.
            bool open=Open(m,"a");
            return $"{Length(step,"")} {(before?"before":"after")} {(open?Bare(start):T(start))} is {(open?Bare(end):T(end)+shift)}.";
        }
        return null;
    }
    static string? Between(Match m,DateTime now,Func<DateTime,string> T)
    {
        if(At(m,"a",now,0) is not {} a || At(m,"b",now,0) is not {} b)return null;
        bool openA=Open(m,"a"),openB=Open(m,"b"),dayA=Day(m,"a")!="",dayB=Day(m,"b")!="";
        if(dayA!=dayB)return null; // "From 9 to 5 tomorrow" would be a guess.
        // "9 to 5" is a working day, "9 am to 5" goes on to the next 5, "9 to 5 pm" begins at the 9 before it.
        if(openA && openB){while(b<=a)b=b.AddHours(12);while(b-a>TimeSpan.FromHours(12))b=b.AddHours(-12);}
        else if(openB){b=a.Date+b.TimeOfDay;while(b<=a)b=b.AddHours(12);while(b-a>TimeSpan.FromHours(12))b=b.AddHours(-12);}
        else if(openA){a=b.Date+a.TimeOfDay;while(a>=b)a=a.AddHours(-12);while(b-a>TimeSpan.FromHours(12))a=a.AddHours(12);}
        else if(!dayA)while(b<=a)b=b.AddDays(1);
        if(b<=a)return null;
        string from=openA && openB?Bare(a):dayA?Said(a,now,T):T(a),to=openA && openB?Bare(b):dayA?Said(b,now,T):T(b);
        return $"{Length(b-a,m.Groups["u"].Value)} from {from} to {to}.";
    }
    static string Bare(DateTime t)=>t.ToString("h:mm",CultureInfo.InvariantCulture);
    static string Day(Match m,string n)=>m.Groups[n+"d"].Success?m.Groups[n+"d"].Value:m.Groups[n+"e"].Success?m.Groups[n+"e"].Value:"";
    static bool Open(Match m,string n)=>!m.Groups[n+"w"].Success && !m.Groups[n+"ap"].Success && !m.Groups[n+"p"].Success && int.TryParse(m.Groups[n+"h"].Value,out int h) && h is >0 and <13;
    /// <param name="way">1: the next such time. -1: the last one. 0: on its day, or today.</param>
    static DateTime? At(Match m,string n,DateTime now,int way)
    {
        int h,min=0;bool open=Open(m,n);string part=m.Groups[n+"p"].Value,ap=m.Groups[n+"ap"].Value,word=m.Groups[n+"w"].Value,half=m.Groups[n+"half"].Value;
        if(word!="")h=word=="midnight"?0:12;
        else{
            h=int.Parse(m.Groups[n+"h"].Value,CultureInfo.InvariantCulture);
            if(m.Groups[n+"m"].Success)min=int.Parse(m.Groups[n+"m"].Value,CultureInfo.InvariantCulture);
            if(h>23 || min>59 || ap!="" && h is 0 or >12)return null;
            if(ap=="" && part!="" && h<=12)ap=part.Contains("morning") || part=="at night" && h is <5 or 12?"am":"pm";
            if(ap.StartsWith('p') && h<12)h+=12;
            if(ap.StartsWith('a') && h==12)h=0;
        }
        var at=new TimeSpan(h,min,0);
        if(half!=""){if(min!=0)return null;at+=TimeSpan.FromMinutes(half.StartsWith("half")?30:half=="quarter past"?15:-15);}
        string day=Day(m,n);
        if(m.Groups[n+"d"].Success && m.Groups[n+"e"].Success)return null;
        if(day==""){
            var t=now.Date+at;
            if(way>0)while(t<=now)t=t.AddHours(open?12:24);
            if(way<0)while(t>=now)t=t.AddHours(open?-12:-24);
            if(way<0 && open)while(t.AddHours(12)<now)t=t.AddHours(12);
            return t;
        }
        var date=now.Date;
        if(day=="tomorrow")date=date.AddDays(1);
        else if(day=="yesterday")date=date.AddDays(-1);
        else if(day is not ("today" or "tonight")){
            if(day.StartsWith("next ",StringComparison.Ordinal))return null; // People mean two different days by it.
            int to=Array.IndexOf(Days,day.Split(' ')[^1]);
            date=date.AddDays((to-(int)now.DayOfWeek+7)%7);
            if(way>0 && date+at<=now)date=date.AddDays(7);
            if(way<0)while(date+at>=now)date=date.AddDays(-7);
        }
        // "Tomorrow at 8" and "Friday at 8" could be morning or evening. Before 7 nobody means the night, and tonight is the evening.
        if(open && way!=0 && (day=="tonight" || h<7 && min+h>0))at+=TimeSpan.FromHours(h==12?0:12);
        if(day=="tonight" && word=="midnight" || day=="tonight" && h==12 && open)return now.Date.AddDays(1);
        if(day=="today" && open && way>0)while(date+at<=now && at.TotalHours<12)at+=TimeSpan.FromHours(12);
        return date+at;
    }
    static string Said(DateTime t,DateTime now,Func<DateTime,string> T)
    {
        int days=(t.Date-now.Date).Days;
        return T(t)+(days switch{0=>"",1=>" tomorrow",-1=>" yesterday",>1 and <7 or <-1 and >-7=>" on "+t.ToString("dddd",CultureInfo.GetCultureInfo("en-US")),_=>" on "+t.ToString("dddd, MMMM d",CultureInfo.GetCultureInfo("en-US"))});
    }
    static string Count(long n,string one)=>n.ToString("N0",CultureInfo.InvariantCulture)+" "+one+(n==1?"":"s");
    static string Length(TimeSpan t,string unit)
    {
        long sec=(long)Math.Ceiling(t.TotalSeconds),all=(sec+59)/60;
        if(unit=="minutes")return Count(all,"minute");
        if(sec<60)return Count(sec,"second");
        long d=unit=="hours"?0:all/1440,rest=all-d*1440,h=rest/60,min=rest%60;
        var said=new[]{d>0?Count(d,"day"):"",h>0?Count(h,"hour"):"",min>0?Count(min,"minute"):""}.Where(x=>x!="").ToArray();
        return said.Length>1?string.Join(", ",said[..^1])+" and "+said[^1]:said[0];
    }
    /// <summary>"45 minutes", "2 and a half hours", "an hour and 20 minutes".</summary>
    internal static TimeSpan? Span(string said)
    {
        string s=Regex.Replace(Numbers(said.Trim()),@"\b(?:a|an) (?=(?:"+Unit+@")\b)","1 ",Opt);
        s=Regex.Replace(s,@"^(?:a )?(?:half (?:an|a|1)|half) hour$","30 minutes",Opt);
        s=Regex.Replace(s,@"^(?:a )?quarter (?:of )?(?:an|1) hour$","15 minutes",Opt);
        s=Regex.Replace(s,@"^(?:a )?couple (?:of )?(?=hours|minutes)","2 ",Opt);
        s=Regex.Replace(s,@"^(\d+) (hours?|minutes?) and a half$","$1.5 $2",Opt);
        s=Regex.Replace(s,@"^(\d+) and a half (?=hours|minutes)","$1.5 ",Opt);
        var m=Regex.Match(s,@"^(?:(?<d>\d{1,3}) days?(?:,? and |,? |$))?(?:(?<h>\d{1,4}(?:\.\d+)?) (?:hours?|hrs?)(?:,? and |,? |$))?(?:(?<m>\d{1,5}(?:\.\d+)?) (?:minutes?|mins?)(?:,? and |,? |$))?(?:(?<s>\d{1,5}) (?:seconds?|secs?))?$",Opt);
        if(!m.Success || !m.Groups["h"].Success && !m.Groups["m"].Success && !m.Groups["s"].Success || Regex.IsMatch(s,"(?:and|,) ?$",Opt))return null;
        double N(string g)=>m.Groups[g].Success?double.Parse(m.Groups[g].Value,CultureInfo.InvariantCulture):0;
        var t=TimeSpan.FromSeconds(Math.Round(N("d")*86400+N("h")*3600+N("m")*60+N("s")));
        return t>TimeSpan.Zero && t<TimeSpan.FromDays(366)?t:null;
    }
    /// <summary>"Six thirty" is 6:30, "forty five minutes" is 45 minutes, "five" is 5.</summary>
    internal static string Numbers(string s)
    {
        s=Regex.Replace(s,$@"\b(?:(?<t>{Tens})(?:[ -](?<o>one|two|three|four|five|six|seven|eight|nine))?|(?<n>{Teen}))(?= (?:{Unit}|days?)\b)",m=>Value(m.Value).ToString(CultureInfo.InvariantCulture),Opt);
        s=Regex.Replace(s,$@"\b(?<h>{Small}) (?:(?:oh|o) (?<z>one|two|three|four|five|six|seven|eight|nine)|(?<m>(?:{Tens})(?:[ -](?:one|two|three|four|five|six|seven|eight|nine))?|{Teen}|ten|eleven|twelve))\b(?! (?:{Unit}|days?)\b)",m=>
            Value(m.Groups["h"].Value)+":"+Value(m.Groups["z"].Success?m.Groups["z"].Value:m.Groups["m"].Value).ToString("00",CultureInfo.InvariantCulture),Opt);
        return Regex.Replace(s,$@"\b(?:{Small})\b",m=>Value(m.Value).ToString(CultureInfo.InvariantCulture),Opt);
    }
    static int Value(string w)=>w.Split([' ','-'],StringSplitOptions.RemoveEmptyEntries).Sum(x=>Array.IndexOf(Hours,x)+1 is >0 and var i?i:Array.IndexOf(Teen.Split('|'),x) is >=0 and var t?13+t:Array.IndexOf(Tens.Split('|'),x) is >=0 and var z?20+10*z:0);
}
