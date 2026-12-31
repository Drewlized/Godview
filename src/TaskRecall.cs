using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>A question about the past: which part of it, and which thing.</summary>
/// <param name="Newest">Only the last request is asked for.</param>
/// <param name="Thing">What was done, for example "open spotify". Empty means everything.</param>
internal sealed record RecallAsk(DateTimeOffset From,DateTimeOffset To,string When,string Thing="",bool Newest=false);

/// <summary>
/// "What did you do this morning?", "what did I ask you at 3?", "when did you last open Spotify?"
/// It answers from the saved task history only: no picture, no model, nothing new is saved. Pure code.
/// </summary>
internal static class TaskRecall{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Doing=@"open(?:ed)?|launch(?:ed)?|start(?:ed)?|close[d]?|shut|install(?:ed)?|download(?:ed)?|turn(?:ed)? (?:on|off)|(?:un)?mute[d]?|move[d]?|rename[d]?|delete[d]?|click(?:ed)?|press(?:ed)?|save[d]?|switch(?:ed)? to|play(?:ed)?|search(?:ed)?(?: for)?|find|found|type[d]?|send|sent|write|wrote|visit(?:ed)?|go to";

    internal static RecallAsk? Read(string text,DateTimeOffset now,TimeZoneInfo zone){
        string q=Plain(text);
        if(q.Length is 0 or >160)return null;
        if(Regex.IsMatch(q,@"^what(?:'s| is| was) (?:(?:the )?(?:last|latest|most recent) (?:thing|task|job|request)(?: (?:that )?(?:you did|you've done|i asked(?: you)?(?: for| to do)?|i told you to do|i gave you))?|my (?:last|latest) (?:task|request))$",Options))
            return new(now-TaskHistory.Retention,now,"",Newest:true);
        var all=Regex.Match(q,@"^what(?: all| else)? (?:(?:did|have) you (?:just )?(?:do|done|been doing)|(?:did|have) i (?:just )?(?:(?:tell|told|ask|asked) you to do|(?:ask|asked)(?: you)?(?: for)?))(?: for me)?(?<when> .+)$",Options);
        if(all.Success){
            string when=all.Groups["when"].Value.Trim();
            // Without a time it is about what just happened, and that is a talk, not history.
            return Span(when,now,zone) is {} s?new(s.From,s.To,s.Label):null;
        }
        var once=Regex.Match(q,@"^when (?:did (?:you|i|we)|have you|was the last time (?:you|i|we)) (?:last )?(?:(?:ask|asked|tell|told) you to )?(?<what>(?:"+Doing+@") .+?)(?: last| for me)?$",Options);
        if(once.Success && Thing(once.Groups["what"].Value) is {} one)return new(now-TaskHistory.Retention,now,"",one);
        var whether=Regex.Match(q,@"^(?:did|have) (?:you|i (?:ask|asked|tell|told) you to) (?<what>(?:"+Doing+@") .+)$",Options);
        if(whether.Success){
            // Only with a time. "Did you open it?" is about what just happened.
            var words=whether.Groups["what"].Value.Split(' ');
            for(int i=2;i<words.Length;i++)
                if(Span(string.Join(' ',words[i..]),now,zone) is {} s && Thing(string.Join(' ',words[..i])) is {} two)return new(s.From,s.To,s.Label,two);
        }
        return null;
    }
    static string Plain(string text){
        string q=text.ToLowerInvariant().Replace('’','\'').Trim();
        q=Regex.Replace(q,@"\b([ap])\.? ?m\b\.?","$1m",Options);
        q=Regex.Replace(q,@"(?<!\d):|:(?!\d)|[,;.!?“”""]"," ");
        q=Regex.Replace(q,@"\s+"," ").Trim();
        q=Regex.Replace(q,@"^(?:(?:hey|ok|okay|so|and|please|now) )+|(?: please| again)$","");
        q=Regex.Replace(q,@"^(?:(?:can|could|would) you )?(?:tell|show|remind) me (?=what|when)","");
        // "Tell me what you did this morning."
        q=Regex.Replace(q,@"^what (you|i) (did|asked|told|have done|have asked)\b",m=>"what "+(m.Groups[2].Value switch{
            "did"=>$"did {m.Groups[1].Value} do","asked"=>"did i ask","told"=>"did i tell","have done"=>"have you done",_=>"have i asked"}));
        return Regex.Replace(q,@"^when (you|i) last ","when did $1 last ");
    }
    // A pronoun names nothing that could be looked up.
    static string? Thing(string what){
        what=Regex.Replace(what.Trim(),@" (?:the|my|a|an) "," ");
        return Regex.IsMatch(what,@" (?:it|that|this|them|those|these|something|anything|one)$")?null:what;
    }

    // ---- times ----
    static readonly string[] Days=["sunday","monday","tuesday","wednesday","thursday","friday","saturday"];
    static readonly Dictionary<string,int> Numbers=new(){["a"]=1,["an"]=1,["one"]=1,["two"]=2,["couple"]=2,["couple of"]=2,["a couple"]=2,["a couple of"]=2,["three"]=3,["few"]=3,["a few"]=3,
        ["four"]=4,["five"]=5,["six"]=6,["seven"]=7,["eight"]=8,["nine"]=9,["ten"]=10,["eleven"]=11,["twelve"]=12,["fifteen"]=15,["twenty"]=20,["thirty"]=30,["forty"]=40,["forty five"]=45,["forty-five"]=45,["fifty"]=50,["ninety"]=90};
    static readonly string Amount=@"(?<n>\d{1,3}|"+string.Join('|',Numbers.Keys.OrderByDescending(k=>k.Length))+")";
    const string Part=@"morning|afternoon|evening|night";
    static readonly string Clock=@"(?:noon|midday|midnight|(?:half past |quarter past |quarter to )?(?:\d{1,2}|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)(?:(?::| )[0-5]\d| fifteen| thirty| forty[ -]five)?(?: ?o'?clock)?(?: ?[ap]m)?)";

    internal static (DateTimeOffset From,DateTimeOffset To,string Label)? Span(string when,DateTimeOffset now,TimeZoneInfo zone){
        var local=TimeZoneInfo.ConvertTime(now,zone).DateTime;
        // After midnight the evening before still is "today".
        var today=local.Hour<4?local.Date.AddDays(-1):local.Date;
        (DateTimeOffset,DateTimeOffset,string)? Of(DateTime from,DateTime to,string label)=>(Fixed(from,-1),to>=local?now:Fixed(to,1),label);
        // An hour that the clocks skip still has to give a moment, and the span may only grow.
        DateTimeOffset Fixed(DateTime t,int side){
            if(zone.IsInvalidTime(t))t=t.AddHours(side);
            return new(t,zone.GetUtcOffset(t));
        }
        when=Regex.Replace(when.Trim(),@"^(?:for me |so far )+|(?: for me| so far| on (?:my|this) (?:pc|computer))+$","");
        if(when is "just now" or "a moment ago" or "a minute ago")return (now.AddMinutes(-10),now,"in the last 10 minutes");
        if(when is "recently" or "lately")return (now.AddDays(-1),now,"in the last 24 hours");
        if(when is "this week" or "last week" or "all week" or "in the last week" or "in the past week" or "the last week" or "the past week")return (now-TaskHistory.Retention,now,"in the last 7 days");
        var ago=Regex.Match(when,"^(?:about |around )?(?<half>half an hour|half hour)?"+"(?:"+Amount+@" (?<unit>minute|hour|day)s?)? ago$",Options);
        if(ago.Success && (ago.Groups["half"].Success || ago.Groups["unit"].Success)){
            double n=ago.Groups["half"].Success?30:Count(ago.Groups["n"].Value);
            string unit=ago.Groups["half"].Success?"minute":ago.Groups["unit"].Value;
            if(unit=="day")return Of(today.AddDays(-n),today.AddDays(1-n),Named(today.AddDays(-n)));
            double minutes=unit=="hour"?n*60:n,around=Math.Clamp(minutes/4,5,45);
            return Of(local.AddMinutes(-minutes-around),local.AddMinutes(-minutes+around),"around "+Time(local.AddMinutes(-minutes)));
        }
        var past=Regex.Match(when,"^(?:in |over |during |within )?(?:the )?(?:last|past) (?:(?<half>half hour|half an hour)|(?:"+Amount+@" )?(?<unit>minute|hour|day)s?)$",Options);
        if(past.Success){
            double n=past.Groups["n"].Success?Count(past.Groups["n"].Value):1;
            string unit=past.Groups["unit"].Value;
            if(past.Groups["half"].Success){n=30;unit="minute";}
            var length=unit switch{"day"=>TimeSpan.FromDays(n),"hour"=>TimeSpan.FromHours(n),_=>TimeSpan.FromMinutes(n)};
            return (now-length,now,$"in the last {(n==1?"":n+" ")}{unit}{(n==1?"":"s")}");
        }
        if(when is "last night")return Of(today.AddDays(-1).AddHours(18),today.AddHours(4),"last night");
        if(when is "tonight" or "this evening")return Of(today.AddHours(18),today.AddHours(28),when);

        // A day, with a part of it or a time in either order.
        var since=Regex.Match(when,@"^since (?<rest>.+)$");
        if(since.Success)
            return (Span(since.Groups["rest"].Value,now,zone) ?? Span("at "+since.Groups["rest"].Value,now,zone)) is {} s?
                (Regex.IsMatch(since.Groups["rest"].Value,"^(?:at )?"+Clock)?s.From.AddMinutes(Near):s.From,now,when):null;
        string day=@"(?:on )?(?<day>today|yesterday|the day before yesterday|(?:last |this )?(?:"+string.Join('|',Days)+"))";
        var whole=Regex.Match(when,"^(?:"+day+$"(?: (?<part>{Part}))?|this (?<part>morning|afternoon))$",Options);
        if(whole.Success){
            var date=Day(whole.Groups["day"].Value);
            string label=whole.Groups["day"].Success?Named(date):"";
            var (from,to)=whole.Groups["part"].Value switch{"morning"=>(4,12),"afternoon"=>(12,18),"evening"=>(18,24),"night"=>(18,28),_=>(0,24)};
            if(whole.Groups["part"].Success)label=label is "" or "today"?"this "+whole.Groups["part"].Value:label+" "+whole.Groups["part"].Value;
            // "Today" at one in the morning goes on until now.
            return Of(date.AddHours(from),date==today && to==24?local:date.AddHours(to),label);
        }
        var timed=Regex.Match(when,$"^(?:{day} )?(?:(?:at |around |about )+(?<at>{Clock})|between (?<a>{Clock}) and (?<b>{Clock})|from (?<a>{Clock}) (?:to|until|till) (?<b>{Clock})|(?<edge>before|after) (?<at>{Clock}))(?: {day})?$",Options);
        if(!timed.Success || timed.Groups["day"].Captures.Count>1)return null;
        bool named=timed.Groups["day"].Success;
        var on=Day(timed.Groups["day"].Value);
        if(timed.Groups["a"].Success){
            string b=timed.Groups["b"].Value,a=timed.Groups["a"].Value;
            // "Between 2 and 4 pm" means two in the afternoon.
            if(Regex.Match(b,"[ap]m$") is {Success:true} half && !Regex.IsMatch(a,"[ap]m$|noon|midday|midnight") && Moment(a+half.Value,on,named) is {} same && Moment(b,on,named) is {} end && same<end)a+=half.Value;
            if(Moment(a,on,named) is not {} first || Moment(b,on,named) is not {} second)return null;
            if(!Regex.IsMatch(b,"[ap]m$|noon|midday|midnight"))while(second<=first)second=second.AddHours(12);
            if(second<=first)return null;
            return Of(first,second,$"between {Time(first)} and {Time(second)}{Which(first)}");
        }
        if(Moment(timed.Groups["at"].Value,on,named) is not {} at)return null;
        return timed.Groups["edge"].Value switch{
            "before"=>Of(at.Date,at,$"before {Time(at)}{Which(at)}"),
            "after"=>Of(at,named?at.Date.AddDays(1):local,$"after {Time(at)}{Which(at)}"),
            _=>Of(at.AddMinutes(-Near),at.AddMinutes(Near),$"around {Time(at)}{Which(at)}")};

        string Which(DateTime t)=>t.Date==local.Date?"":Named(t.Date) is var d && d.StartsWith("on ")?" "+d:" "+d;
        string Named(DateTime d)=>d==today?"today":d==today.AddDays(-1)?"yesterday":today-d<TimeSpan.FromDays(7)?"on "+d.ToString("dddd",CultureInfo.GetCultureInfo("en-US")):"on "+d.ToString("MMMM d",CultureInfo.GetCultureInfo("en-US"));
        DateTime Day(string name){
            if(name is "" or "today")return today;
            if(name=="yesterday")return today.AddDays(-1);
            if(name.StartsWith("the day before"))return today.AddDays(-2);
            int back=((int)today.DayOfWeek-Array.IndexOf(Days,name.Split(' ')[^1])+7)%7;
            return today.AddDays(-(back==0 && name.StartsWith("last ")?7:back));
        }
        // "At 3" is the last three o'clock that has passed. On an earlier day it is the one people are awake for.
        DateTime? Moment(string said,DateTime date,bool dayNamed){
            if(said is "noon" or "midday")return date.AddHours(12);
            if(said=="midnight")return dayNamed?date.AddDays(1):local.Date;
            var m=Regex.Match(said,@"^(?<side>half past |quarter past |quarter to )?(?<h>\d{1,2}|[a-z]+)(?:(?::| )(?<m>[0-5]\d|fifteen|thirty|forty[ -]five))?(?: ?o'?clock)?(?: ?(?<half>[ap]m))?$");
            if(!m.Success)return null;
            double h=Count(m.Groups["h"].Value);
            if(h is <0 or >24 || m.Groups["half"].Success && h is 0 or >12 && m.Groups["half"].Success)return null;
            double minute=m.Groups["m"].Success?Count(m.Groups["m"].Value):m.Groups["side"].Value switch{"half past "=>30,"quarter past "=>15,"quarter to "=>-15,_=>0};
            if(m.Groups["half"].Success)return date.AddHours(h%12+(m.Groups["half"].Value=="pm"?12:0)).AddMinutes(minute);
            if(h>12 || h==0)return date.AddHours(h).AddMinutes(minute);
            if(dayNamed && date!=today)return date.AddHours(h<7?h+12:h).AddMinutes(minute);
            // Newest first: this afternoon, this morning, yesterday afternoon.
            foreach(double hour in new[]{h%12+12,h%12,h%12-12})
                if(local.Date.AddHours(hour).AddMinutes(minute) is var t && t<=local && (t.Hour>=5 || local.Hour<6))return t;
            return date.AddHours(h%12).AddMinutes(minute);
        }
    }
    const int Near=30;
    static double Count(string n)=>double.TryParse(n,NumberStyles.None,CultureInfo.InvariantCulture,out var v)?v:Numbers.GetValueOrDefault(n,-1);
    static string Time(DateTime t)=>t.ToString("t",CultureInfo.CurrentCulture);

    // ---- the answer ----
    internal static string Answer(RecallAsk ask,IReadOnlyList<PastTask> items,DateTimeOffset now,TimeZoneInfo zone){
        DateTime At(PastTask t)=>TimeZoneInfo.ConvertTime(t.Started,zone).DateTime;
        var local=TimeZoneInfo.ConvertTime(now,zone).DateTime;
        string Day(DateTime d)=>d.Date==local.Date?"today":d.Date==local.Date.AddDays(-1)?"yesterday":"on "+d.ToString("dddd",CultureInfo.GetCultureInfo("en-US"));
        if(ask.To<=now-TaskHistory.Retention)return "I only keep the last 7 days, so I can’t look that far back.";
        if(ask.From>=now)return "That time hasn’t come yet.";
        var found=items.Where(t=>t.Started>=ask.From && t.Started<=ask.To).OrderBy(t=>t.Started).ToList();
        if(ask.Thing!=""){
            if(Regex.IsMatch(ask.Thing,@"^(?:play|search|find|found|type|sen[dt]|write|wrote)",Options))
                return "I don’t save the words you search for, play, write or send, so I can’t look that up.";
            found=found.Where(t=>Did(t,ask.Thing)).ToList();
            string span=ask.When==""?"in the last 7 days":ask.When;
            if(found.Count==0)return $"I have no “{ask.Thing}” saved {span}. What you did yourself isn’t in my history.";
            return $"“{found[^1].Request}” was {Day(At(found[^1]))} at {Time(At(found[^1]))}{Note(found[^1])}."+(found.Count>1?$" I have it {found.Count} times {span}.":"");
        }
        if(ask.Newest){
            if(found.Count==0)return "I have nothing saved from the last 7 days.";
            var last=found[^1];
            return $"The last thing you asked for was “{last.Request}”, {Day(At(last))} at {Time(At(last))}{Note(last)}."+
                (last.Steps.Count>0?"\n"+string.Join("\n",last.Steps.TakeLast(6)):"");
        }
        if(found.Count==0)return $"I have nothing saved {ask.When}. I only save requests to do something.";
        // The same request several times in a row is one line.
        var lines=new List<(PastTask Task,int Times)>();
        foreach(var t in found)
            if(lines.Count>0 && lines[^1].Task is var before && before.Request.Equals(t.Request,StringComparison.OrdinalIgnoreCase) && Note(before)==Note(t))lines[^1]=(before,lines[^1].Times+1);
            else lines.Add((t,1));
        bool several=found.Select(t=>At(t).Date).Distinct().Count()>1;
        string head=$"You asked for {found.Count} thing{(found.Count==1?"":"s")} {ask.When}";
        if(lines.Count>Most)head+=$". These are the last {Most}";
        return head+":\n"+string.Join("\n",lines.TakeLast(Most).Select(l=>
            $"{(several?Day(At(l.Task)).Replace("on ","")+" ":"")}{Time(At(l.Task))} · {l.Task.Request}{(l.Times>1?$" · {l.Times} times":"")}{Note(l.Task)}"));
    }
    const int Most=8;
    // It says only what was recorded. An ended task isn't proof of success, but it isn't a problem either.
    static string Note(PastTask t)=>t.Outcome switch{TaskOutcome.Stopped=>" (you stopped it)",TaskOutcome.Failed=>" (stopped by a problem)",TaskOutcome.Interrupted=>" (not finished)",_=>""};

    static readonly string[][] Same=[["open","launch","start","switch","visit","go"],["close","shut","quit","exit"],["click","press","tap"],["delete","remove"]];
    static bool Did(PastTask task,string thing){
        var words=Words(thing).ToArray();
        if(words.Length<2)return false;
        return Fits(task.Request) || task.Steps.Any(Fits);
        bool Fits(string line){
            var said=Words(line).ToHashSet();
            // The first word is what was done, the others name the thing.
            return (said.Contains(words[0]) || Same.Any(group=>group.Contains(words[0]) && group.Any(said.Contains))) && words[1..].All(said.Contains);
        }
    }
    static IEnumerable<string> Words(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+").Select(m=>m.Value)
        .Where(w=>w is not ("the" or "my" or "a" or "an" or "app" or "to" or "please"))
        .Select(w=>w switch{"opened"=>"open","launched"=>"launch","started"=>"start","closed"=>"close","clicked"=>"click","pressed"=>"press","deleted"=>"delete","installed"=>"install","downloaded"=>"download","turned"=>"turn","muted"=>"mute","unmuted"=>"unmute","moved"=>"move","renamed"=>"rename","saved"=>"save","switched"=>"switch","visited"=>"visit",_=>w});
}
