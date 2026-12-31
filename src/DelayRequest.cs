using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// QuietBack is the end of "don't disturb me until six".
// SoundBack is the end of "mute for an hour". "Unmute at five", asked for by itself, is an Action.
internal enum DelayKind{Timer,Reminder,Action,SoundBack,QuietBack}

/// <summary>
/// "Set a timer for ten minutes", "remind me at five to call Sam", "pause the music in ten minutes".
/// Pure code: it reads the words and the time, and starts nothing. An action is only text here. The app
/// decides whether it may wait, and checks it again when its time comes.
/// </summary>
internal sealed record DelayRequest(DelayKind Kind,string Text,DateTimeOffset Due)
{
    internal static readonly TimeSpan Longest=TimeSpan.FromDays(7);
    internal const string AskTime="When? Say it in one sentence, for example “remind me in ten minutes to stretch” or “set a timer for ten minutes”.";
    internal const string Once="I can ring once, up to 7 days ahead, but not again and again. Say the next time you need it, for example “wake me up tomorrow at seven”.";
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Ones="one|two|three|four|five|six|seven|eight|nine";
    const string Count=@"(?:\d{1,4}(?:\.\d)?|a couple(?: of)?|couple of|an?|(?:twenty|thirty|forty|fifty|sixty|ninety)(?:[ -](?:"+Ones+"))?|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|"+Ones+")";
    const string Unit="(?:seconds?|secs?|minutes?|mins?|hours?|hrs?|days?)";
    const string Span="(?:(?:half an?|an? half) (?:hour|minute)|(?:an? )?quarter of an hour|three quarters of an hour|"+Count+"(?: and a half)?[ -]?"+Unit+"(?: and a half)?(?:,? (?:and )?"+Count+" "+Unit+")?)";
    const string Hour=@"(?:\d{1,2}|"+Ones+"|ten|eleven|twelve)";
    const string Clock="(?:noon|midnight|midday|(?:half past|quarter past|quarter to) "+Hour+"|"+Hour+@"(?:[:.]\d\d|(?: (?:o'?clock|fifteen|thirty|forty[ -]five)))?(?: ?[ap]\.?m\.?)?)";
    const string Weekday="(?:(?:on |this |next )?(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday))";
    const string Part="(?:"+Weekday+"(?: (?:morning|afternoon|evening|night))?|in the (?:morning|afternoon|evening)|at night|tonight|tomorrow(?: (?:morning|afternoon|evening|night))?|today|this (?:morning|afternoon|evening))";
    const string When="(?:(?:in|after) "+Span+"|"+Span+" from now|(?:"+Part+",? )?at "+Clock+"(?: "+Part+")?|"+Part+",? (?:noon|midnight|midday))";
    const string Lead=@"^(?:(?:hey|ok|okay|please|just|now|so|um+|uh+|god ?view|orbit|(?:can|could|would|will) you|i (?:want|need|would like|'d like) you to|i (?:really |just )?(?:want|need|would like|have|must|gotta|wish) to|i (?:must|gotta)(?= set)|i'd like to|i(?:'ll| will) need you to|you need to|help me(?: to)?|make sure (?:to )?|lets|go ahead and|let's)[, ]+)*";
    const string Make="(?:set|sound|start|run|create|make|begin|give me|add|put on|put in|turn on|schedule|place|arrange|initiate|get|have|i want|i need|i would like|i'd like|i gotta have|need)(?: up)?(?: me)? ";
    static Regex Form(string pattern)=>new(pattern,Options);
    static readonly Regex
        NamedTimer=Form("^(?:"+Make+")?(?:an? |the |my |another )?(?:new )?(?<span>"+Span+")[ -](?:long )?(?:timer|countdown)(?:,? (?:for|called|named) (?:the |my )?(?<what>.+))?$"),
        TimerFor=Form("^(?:"+Make+")?(?:an? |the |my |another )?(?:new )?(?:(?<what>[a-z]+(?: [a-z]+)?) )?(?:timer|countdown)(?:,? (?:called|named) (?<what>.+?))?,? (?:(?:for|to|of|on) )?(?<span>"+Span+")(?:,? (?:for|called|named) (?:the |my )?(?<what>.+))?$"),
        Alarm=Form("^(?:(?:"+Make+")?(?:an? |the |my )?(?:new )?(?:(?:reminder )?alarm(?: set)?|wake[ -]?up call)|wake me(?: up)?|alert me|(?:tell|warn) me when it(?: is|'s)|"+Make+"(?:an? )?(?:alarm set|alert)) (?:for |to )?(?<when>"+When+"|"+Clock+"(?: "+Part+")?)(?:,? (?:(?:to|for|called|named|labell?ed)|(?:and )?(?:label|name|call|title) (?:it|this|that)(?: as)?) (?<what>.+))?$"),
        // "…, I need to catch the train" says why. It is not another time, a condition or a correction.
        Why=Form(@"(?:,|\.| because| cause| so) (?:i|we)(?:'ve| have)? (?:need|have|want|got|must|gotta|am|'m|can)\b(?!.*\b(?:no|not|n't|mean|meant|instead|or|if|unless|actually|at \d|in \d|until|every|remind|wake|open|cancel)\b).*$"),
        Rings=Form("^(?:"+Make+"|fix (?=an? ))?(?:an? |the |my )?(?:\\w+ )?(?:alarm|reminder|timer)\\b|^(?:wake|remind) me\\b"),
        Again=Form(@"\b(?:every (?:single )?(?:day|night|morning|evening|afternoon|week|weekday|weekend|month|year|hour|minute|monday|tuesday|wednesday|thursday|friday|saturday|sunday|other day|\w+ (?:minutes|hours|days|weeks))|repeat(?:s|ing|edly)?|recurring|daily|weekly|monthly|hourly|each (?:day|week|morning|night|month)|everyday|all (?:the )?(?:days|weekdays|mornings)|(?:week)?days of the week)\b"),
        BareTimer=Form("^(?:start|run|begin)(?: up)? (?:the |my )?(?:timer|countdown) now$|^(?:fix|set) (?:up )?an? alarm$|^"+Make+"(?:an? |my )alarm for (?!.*\\d).+$|^"+Make+"(?:an? |another )(?:new )?(?:timer|countdown|reminder|alarm)$|^set (?:up )?(?:the |my )?(?:timer|alarm)$|^"+Make+"(?:new )?(?:timer|countdown|reminder|alarm)$|^"+Make+"(?:an? |another |the |my )(?:new )?(?:timer|countdown|reminder|alarm) (?:right )?now$|^"+Make+"an? (?:timer|reminder) for (?!.*\\d).+$|^(?:can|could|may) i (?:get|have|set) (?:an? |another )?(?:new )?(?:timer|countdown|reminder|alarm)(?: set)?$|^remind me(?: later)?$"),
        Remind=Form("^(?:remind me|(?:set|create|add|make|give me)(?: up)?(?: me)? an? reminder)(?<rest> .+)$"),
        TimeFirst=Form("^(?<when>"+When+"),? (?:to |that |about |for )?(?<what>.+)$"),
        TimeLast=Form("^(?:to |that |about |of |for )?(?<what>.+?),? (?<when>"+When+")$"),
        TimeOnly=Form("^(?<when>"+When+")$"),
        Wait=Form("^wait (?:for )?(?<span>"+Span+"),? (?:(?:and then|and|then) )?(?<what>.+)$"),
        Negative=Form(@"^(?:don'?t|do not|never|if|when|unless|how|why|what|who|which|is|are|does|did|should)\b"),
        // A title or typed text can end in a time: "play Gone in 60 seconds".
        OwnWords=Form(@"^(?:search|google|look up|type|write|say|dictate|find|ask|tell|call it|name|rename|play (?!(?:the |my |some )?(?:music|song|track|podcast|playlist)\b)|watch)\b");

    /// <summary>A null request with a null problem means that the words are about something else.</summary>
    internal static (DelayRequest? Request,string? Problem) Read(string text,DateTimeOffset now,TimeZoneInfo zone)
    {
        string q=Regex.Replace(text.Trim().Replace('’','\''),@"\s+"," ").TrimEnd(' ','!','?');
        if(q.Length>240 || q.IndexOfAny(['"','“','”'])==0)return default;
        // "5 p.m." keeps its last dot.
        if(!Regex.IsMatch(q,@"[ap]\.m\.$",Options))q=q.TrimEnd('.');
        q=Regex.Replace(q,"^"+Lead.TrimStart('^'),"",Options);
        q=Regex.Replace(q,@"(?:,? (?:please|thanks|thank you|for me))+$","",Options);
        q=SpokenClock(q);
        q=Regex.Replace(q,@"\b(?:12|twelve)(?: o'?clock)? (?=(?:noon|midnight)\b)","",Options);
        // "I need a timer set for five minutes", "count down ten minutes", "a 5 am alarm", "6:30 in the morning tomorrow".
        if(Regex.IsMatch(q,"^(?:i |get |have |need |let)",Options))q=Regex.Replace(q,@"\b(timer|alarm|reminder) set(?: up)?(?= (?:for|at|to)\b|$)","$1",Options);
        q=Regex.Replace(q,"^(?:start |begin )?count(?:ing)? ?down (?:from |for )?(?="+Span+"$)","timer for ",Options);
        q=Regex.Replace(q,"^("+Make+")an? ("+Hour+@"(?:[:.]\d\d)? ?[ap]\.?m\.?) alarm\b","$1an alarm for $2",Options);
        q=Regex.Replace(q,@"\bin the (morning|afternoon|evening) tomorrow\b","tomorrow $1",Options);
        q=Regex.Replace(q,@"(?<=o'?clock) (?=(?:morning|afternoon|evening)\b)"," in the ",Options);
        q=Regex.Replace(q,"\\balarm (?:on|fro) (?="+Hour+@"(?:[:.]\d\d)?(?: ?[ap]\.?m| o'?clock))","alarm at ",Options);
        // "330 pm", "an alarm for me at five", "a reminder for myself".
        q=Regex.Replace(q,@"(?<![\d:.])(\d{1,2})([0-5]\d) ?(?=[ap]\.?m\b)","$1:$2 ",Options);
        q=Regex.Replace(q,@"\b(alarm|reminder|timer) for (?:me|myself)(?= (?:at|for|to|about|that|in|on)\b|$)","$1",Options);
        // "Don't forget to tell me to call my mother" is a reminder. "Don't forget to lock the door" is said to someone.
        q=Regex.Replace(q,@"^(?:don'?t|do not) (?:forget|fail) to (?:remind me |tell me (?=(?:to|about|that|at|in|on)\b))|^(?:don'?t|do not) let me forget (?=(?:to|about|that)\b)|^(?:make sure|be sure) (?:to|you) (?:remind me |tell me (?=(?:to|about|that|at|in|on)\b))","remind me ",Options);
        if(q=="" || Negative.IsMatch(q))return default;
        if(Alarm.Match(q) is {Success:false} && Why.Match(q) is {Success:true} why && Alarm.IsMatch(q[..why.Index].Trim(' ',',')))q=q[..why.Index].Trim(' ',',');
        // "Remind me at five to read the daily news" rings once.
        if(Rings.IsMatch(q) && Again.Match(q) is {Success:true} again && (again.Value.StartsWith("every",StringComparison.OrdinalIgnoreCase) || !Regex.IsMatch(q[..again.Index],"\\b(?:to|about|called|named)\\b",Options)))return (null,Once);
        if(NamedTimer.Match(q) is {Success:true} named)return Make1(DelayKind.Timer,What(named),SpanOf(named.Groups["span"].Value),now);
        if(TimerFor.Match(q) is {Success:true} timer)return Make1(DelayKind.Timer,What(timer),SpanOf(timer.Groups["span"].Value),now);
        if(Alarm.Match(q) is {Success:true} alarm)return At(DelayKind.Timer,What(alarm) is {Length:>0} label?label:"Alarm",alarm.Groups["when"].Value,now,zone);
        if(BareTimer.IsMatch(q))return (null,AskTime);
        // "In ten minutes remind me to …"
        var first=TimeFirst.Match(q);
        var remind=Remind.Match(q);
        if(!remind.Success && first.Success && Remind.Match(first.Groups["what"].Value+" ") is {Success:true} inside)
            return At(DelayKind.Reminder,Regex.Replace(inside.Groups["rest"].Value.Trim(),"^(?:to|that|about|of|for) ","",Options),first.Groups["when"].Value,now,zone);
        if(!remind.Success && first.Success && Regex.IsMatch(first.Groups["what"].Value,"^remind me$",Options))return At(DelayKind.Reminder,"",first.Groups["when"].Value,now,zone);
        if(remind.Success){
            string rest=remind.Groups["rest"].Value.Trim();
            if(rest=="")return (null,AskTime);
            rest=Regex.Replace(rest,"^for (?="+Clock+"(?: |$))","at ",Options);
            if(TimeOnly.Match(rest) is {Success:true} only)return At(DelayKind.Reminder,"",only.Groups["when"].Value,now,zone);
            if(TimeFirst.Match(rest) is {Success:true} early)return At(DelayKind.Reminder,early.Groups["what"].Value,early.Groups["when"].Value,now,zone);
            // "Remind me on Friday to call Anna at five": the day and the time belong together.
            if(Regex.Match(rest,"^(?<day>"+Part+"),? (?:to |that |about |for )?(?<what>.+?),? (?<at>at "+Clock+")$",Options) is {Success:true} apart)return At(DelayKind.Reminder,apart.Groups["what"].Value,apart.Groups["day"].Value+" "+apart.Groups["at"].Value,now,zone);
            if(TimeLast.Match(rest) is {Success:true} late)return At(DelayKind.Reminder,late.Groups["what"].Value,late.Groups["when"].Value,now,zone);
            // "Remind me what this app does" is a question.
            return Regex.IsMatch(rest,"^(?:to|about|that|later|in|at|on|tomorrow|tonight|(?:next |this )?(?:monday|tuesday|wednesday|thursday|friday|saturday|sunday)) ?",Options)?(null,AskTime):default;
        }
        Match act=Wait.Match(q);
        string when=act.Success?"in "+act.Groups["span"].Value:"";
        if(!act.Success){act=first;if(!act.Success)act=TimeLast.Match(q);if(!act.Success)return default;when=act.Groups["when"].Value;}
        string what=act.Groups["what"].Value.Trim(' ',',');
        what=Regex.Replace(what,"^"+Lead.TrimStart('^')+"(?:then )?","",Options);
        if(Negative.IsMatch(what) || OwnWords.IsMatch(what))return default;
        // "Set the brightness at 20" is a level.
        if(Regex.IsMatch(when,@"^at \d+$",Options) && (Regex.IsMatch(what,"bright|volume|sound|zoom|speed",Options) || Regex.IsMatch(when,@"^at (?:0|1[3-9]|\d\d\d|[2-9]\d)$",Options)))return default;
        return At(DelayKind.Action,what,when,now,zone);
    }
    // Only where a clock time can stand, and only when nothing follows that would belong to the number: "at five to ten" is a
    // time, "at five to call Anna" and "at six ten people arrive" are not.
    const string ClockLead=@"(?<=\b(?:at|until|alarm for|call for) )",ClockEnd=@"(?:(?<ap> ?[ap]\.?m\b)|(?= o'?clock\b|,|$| (?:to|that|about|for|and|on|i|we|so|because|tomorrow|today|tonight|this|in the|at night)\b))";
    static readonly Regex
        MinutesFrom=Form(ClockLead+"(?:an? )?(?<n>quarter|"+Count+")(?: minutes?)? (?<way>past|after|to|before|till?) (?<h>"+Hour+")"+ClockEnd),
        HourMinutes=Form(ClockLead+"(?<h>"+Hour+")[ -](?:(?:oh|o|zero) (?<n>"+Ones+")|(?<n>ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|(?:twenty|thirty|forty|fifty)(?:[ -](?:"+Ones+"))?))"+ClockEnd);
    /// <summary>"Ten past six", "a quarter to seven pm" and "five oh five" written as on a clock.</summary>
    static string SpokenClock(string q)
    {
        string Digits(Match m,bool before){
            double? n=m.Groups["n"].Value.Equals("quarter",StringComparison.OrdinalIgnoreCase)?15:NumberOf(m.Groups["n"].Value);
            if(n is not (>=1 and <=59) || n%1!=0 || NumberOf(m.Groups["h"].Value) is not (>=0 and <=23) || NumberOf(m.Groups["h"].Value) is not {} hour)return m.Value;
            int h=(int)hour,minute=(int)n;string half=m.Groups["ap"].Value.Trim();
            if(before){
                minute=60-minute;
                // Ten to twelve pm is still the morning.
                if(half!="" && h==12)half=half[0] is 'p' or 'P'?"am":"pm";
                h=h==1?12:h==0?23:h-1;
            }
            return $"{h}:{minute:00}"+(half==""?"":" "+half);
        }
        q=MinutesFrom.Replace(q,m=>Digits(m,m.Groups["way"].Value.ToLowerInvariant() is not ("past" or "after")));
        return HourMinutes.Replace(q,m=>Digits(m,false));
    }
    static readonly Regex Silent=Form("^(?:mute(?: (?:it|everything|sound|audio|the (?:sound|volume|computer|pc|audio)|my (?:computer|pc|laptop)))?|go silent|(?:(?:be|stay|keep|(?:keep|make) (?:it|this|everything|the (?:sound|computer|pc))) )?(?:quiet|silent)|silence|turn (?:off the sound|the sound off)) (?:for (?:the next )?(?<span>"+Span+")|until (?<clock>"+Clock+"(?: "+Part+")?))$");
    /// <summary>"Mute for an hour": when the sound comes back, or null.</summary>
    internal static DateTimeOffset? MuteUntil(string text,DateTimeOffset now,TimeZoneInfo zone)
    {
        string q=Regex.Replace(Regex.Replace(text.Trim().TrimEnd('.','!',' '),@"\s+"," "),"^"+Lead.TrimStart('^'),"",Options);
        q=Regex.Replace(q,@"(?:,? (?:please|thanks|thank you|for me))+$","",Options);
        q=SpokenClock(q);
        q=Regex.Replace(q,"\\bfor the next (?=(?:hour|minute)$)","for one ",Options);
        if(q.Length>80 || Silent.Match(q) is not {Success:true} m)return null;
        var due=m.Groups["span"].Success?now+SpanOf(m.Groups["span"].Value):ClockOf(m.Groups["clock"].Value,now,zone);
        return due>now+TimeSpan.FromSeconds(1) && due<=now+Longest?due:null;
    }
    static readonly Regex During=Form("^(?<what>.+?),? (?:for (?:the next )?(?<span>"+Span+")|(?:until|till) (?<clock>"+Clock+"(?: "+Part+")?))$");
    /// <summary>"Darker for an hour", "volume 20 until nine": what to do now, and when it goes back. The caller knows which things can.</summary>
    internal static (string What,DateTimeOffset Due)? While(string text,DateTimeOffset now,TimeZoneInfo zone)
    {
        string q=Regex.Replace(Regex.Replace(text.Trim().TrimEnd('.','!',' '),@"\s+"," "),"^"+Lead.TrimStart('^'),"",Options);
        q=Regex.Replace(q,@"(?:,? (?:please|thanks|thank you|for me))+$","",Options);
        q=Regex.Replace(SpokenClock(q),"\\bfor the next (?=(?:hour|minute)$)","for one ",Options);
        if(q.Length>90 || Negative.IsMatch(q) || During.Match(q) is not {Success:true} m)return null;
        var due=m.Groups["span"].Success?now+SpanOf(m.Groups["span"].Value):ClockOf(m.Groups["clock"].Value,now,zone);
        return due is {} at && at>now+TimeSpan.FromSeconds(1) && at<=now+Longest?(m.Groups["what"].Value.Trim(' ',','),at):null;
    }
    static readonly Regex QuietTime=Form("^(?:for (?:the next )?(?<span>"+Span+")|until (?<clock>"+Clock+"(?: "+Part+")?|"+Part+"(?: at)? "+Clock+"))$");
    /// <summary>The time behind "don't disturb me": "until six", "for an hour".</summary>
    internal static DateTimeOffset? QuietUntil(string when,DateTimeOffset now,TimeZoneInfo zone)
    {
        string q=Regex.Replace(SpokenClock(when.Trim()),"\\bfor the next (?=(?:hour|minute)$)","for one ",Options);
        q=Regex.Replace(q,"^until tomorrow at ","until tomorrow ",Options);
        if(QuietTime.Match(q) is not {Success:true} m)return null;
        var due=m.Groups["span"].Success?now+SpanOf(m.Groups["span"].Value):ClockOf(m.Groups["clock"].Value,now,zone);
        return due>now+TimeSpan.FromSeconds(1) && due<=now+Longest?due:null;
    }
    static string What(Match m){
        string what=m.Groups["what"].Captures.Select(c=>c.Value.Trim()).LastOrDefault()??"";
        return Regex.IsMatch(what,"^(?:me|a|an|the|my|new|another|it)$",Options)?"":what;
    }
    static (DelayRequest?,string?) Make1(DelayKind kind,string text,TimeSpan? span,DateTimeOffset now)=>
        span is not {} wait?(null,AskTime):wait<TimeSpan.FromSeconds(1)?(null,AskTime):wait>Longest?(null,"I can wait for up to 7 days. Choose an earlier time."):(new(kind,text.Trim(' ',',','.'),now+wait),null);
    static (DelayRequest?,string?) At(DelayKind kind,string text,string when,DateTimeOffset now,TimeZoneInfo zone){
        var span=Regex.Match(when,"^(?:in |after )?(?<span>"+Span+")(?: from now)?$",Options);
        if(span.Success)return Make1(kind,text,SpanOf(span.Groups["span"].Value),now);
        return ClockOf(Regex.Replace(when,"(?<=^|, | )at (?!night)","",Options),now,zone) is {} due?Make1(kind,text,due-now,now):(null,AskTime);
    }

    static double? NumberOf(string s){
        s=s.ToLowerInvariant().Replace('-',' ').Trim();
        if(double.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double n))return n;
        if(s is "a" or "an")return 1;
        if(s.Contains("couple"))return 2;
        string[] small=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen","sixteen","seventeen","eighteen","nineteen"];
        string[] tens=["","","twenty","thirty","forty","fifty","sixty","seventy","eighty","ninety"];
        var parts=s.Split(' ');
        int ten=Array.IndexOf(tens,parts[0]);
        if(ten>1)return ten*10+(parts.Length>1?Array.IndexOf(small,parts[1]):0);
        int one=Array.IndexOf(small,s);
        return one<0?null:one;
    }
    internal static TimeSpan? SpanOf(string s){
        s=s.ToLowerInvariant();
        if(s.Contains("three quarters"))return TimeSpan.FromMinutes(45);
        if(s.Contains("quarter"))return TimeSpan.FromMinutes(15);
        if(Regex.IsMatch(s,"^(?:half an?|an? half) "))return s.EndsWith("hour")?TimeSpan.FromMinutes(30):TimeSpan.FromSeconds(30);
        double total=0;
        foreach(Match m in Regex.Matches(s,"(?<n>"+Count+")(?<half> and a half)?[ -]?(?<unit>"+Unit+")(?<half> and a half)?",Options)){
            if(NumberOf(m.Groups["n"].Value) is not {} n)return null;
            total+=(n+(m.Groups["half"].Success?.5:0))*(m.Groups["unit"].Value[0] switch{'s'=>1,'m'=>60,'h'=>3600,_=>86400});
        }
        return total is >0 and <1e8?TimeSpan.FromSeconds(total):null;
    }
    /// <summary>The next moment that fits. Without "am" or "pm" it is the next such time on a clock.</summary>
    static DateTimeOffset? ClockOf(string s,DateTimeOffset now,TimeZoneInfo zone){
        s=s.ToLowerInvariant();
        int ahead=s.Contains("tomorrow")?1:0;
        for(int d=1;d<=7;d++)if(Regex.IsMatch(s,"\\b"+TimeZoneInfo.ConvertTime(now,zone).AddDays(d).DayOfWeek+"\\b",Options))ahead=d;
        bool tomorrow=ahead>0,morning=s.Contains("morning"),later=Regex.IsMatch(s,"afternoon|evening|night(?!.*midnight)")&&!s.StartsWith("midnight");
        var m=Regex.Match(s,"(?:^|, | )(?<c>"+Clock+")(?= |$)(?! ?(?:o'clock|fifteen|thirty))",Options);
        if(!m.Success)return null;
        string c=m.Groups["c"].Value;
        int hour,minute=0;bool fixedHour=false;
        if(c is "noon" or "midday"){hour=12;fixedHour=true;}
        else if(c=="midnight"){hour=0;fixedHour=true;}
        else{
            var p=Regex.Match(c,@"^(?:(?<side>half past|quarter past|quarter to) )?(?<h>"+Hour+@")(?:[:.](?<m>\d\d)| (?<w>o'?clock|fifteen|thirty|forty[ -]five))?(?: ?(?<ap>[ap])\.?m\.?)?$",Options);
            if(!p.Success || NumberOf(p.Groups["h"].Value) is not {} h)return null;
            hour=(int)h;
            if(p.Groups["m"].Success)minute=int.Parse(p.Groups["m"].Value,CultureInfo.InvariantCulture);
            else minute=p.Groups["w"].Value switch{"fifteen"=>15,"thirty"=>30,"" or "o'clock" or "oclock"=>0,_=>45};
            if(p.Groups["side"].Value=="half past")minute=30;
            if(p.Groups["side"].Value=="quarter past")minute=15;
            if(p.Groups["side"].Value=="quarter to"){minute=45;hour=hour==1?12:hour-1;}
            if(hour>23 || minute>59)return null;
            string ap=p.Groups["ap"].Value;
            if(ap!="" && hour is <1 or >12)return null;
            if(ap=="p" || ap=="" && later && hour<12){hour=hour%12+12;fixedHour=true;}
            else if(ap=="a" || morning){hour=hour==12?0:hour;fixedHour=true;}
            else fixedHour=hour is 0 or >12 || p.Groups["h"].Value.StartsWith('0');
        }
        var today=TimeZoneInfo.ConvertTime(now,zone).Date;
        // On a Wednesday, "Wednesday at 9 pm" is today while that is still to come.
        bool same=ahead==7 && !Regex.IsMatch(s,"\\bnext\\b",Options),either=!fixedHour;
        int plain=hour;
        // "Tomorrow at nine" is the morning. "Tomorrow at three" is the afternoon.
        if(tomorrow && !fixedHour){hour=hour<7?hour+12:hour;fixedHour=true;}
        for(int day=same?0:ahead;day<=Math.Max(2,ahead);day=same && day==0?7:day+1)
            foreach(int h in day==0 && same && either?new[]{plain%12,plain%12+12}:fixedHour?new[]{hour}:new[]{hour%12,hour%12+12}){
                var local=DateTime.SpecifyKind(today.AddDays(day).AddHours(h).AddMinutes(minute),DateTimeKind.Unspecified);
                // An hour that a clock change skips happens one hour later.
                if(zone.IsInvalidTime(local))local=local.AddHours(1);
                var at=new DateTimeOffset(local,zone.GetUtcOffset(local));
                if(at>now)return at;
            }
        return null;
    }
}

/// <summary>What a person says about requests that already wait.</summary>
internal sealed record DelayCommand(string Action,string Name="",DelayKind? Kind=null,string Day="",bool Newest=false)
{
    // list, cancel (Name or Kind narrows it down), cancel-all, keep, forget
    const RegexOptions Options=RegexOptions.CultureInvariant;
    const string Nouns="(?<noun>timers?|reminders?|alarms?|countdowns?|waiting requests?|delayed requests?|waiting actions?|delayed actions?)";
    const string Ends="(?:cancel|stop|delete|remove|clear|end|turn off|switch off|shut off|forget|dismiss|get rid of|disable|erase|kill)";
    internal static DelayCommand? Read(string text)
    {
        if(text.Length>120)return null;
        string q=WindowsSettings.RequestWords(text);
        q=Regex.Replace(q,"^(?:(?:hey|ok|okay|now|pls|please|godview|orbit|can you|could you|will you|would you) )+","");
        // "Delete the alarm I just set" is the newest one.
        if(Regex.Match(q,"^(?<rest>"+Ends+" (?:the |that |my )?(?:wake up )?"+Nouns+")(?: that)? (?:i|we|you)(?: have| ve)? just (?:set(?: up)?|made|created|added|started)$",Options) is {Success:true} newest)
            return Of(newest.Groups["noun"].Value) is var kind && newest.Groups["noun"].Value.EndsWith('s')?new("cancel","",kind):new("cancel","",kind,Newest:true);
        // "Cancel all alarms for tomorrow".
        string day="";
        if(Regex.Match(q,"^(?<rest>"+Ends+" (?:.+ )?"+Nouns+")(?: set)?(?: for| on)? (?<day>today|tonight|tomorrow|monday|tuesday|wednesday|thursday|friday|saturday|sunday)(?: (?:morning|afternoon|evening|night))?$",Options) is {Success:true} dated){day=dated.Groups["day"].Value;q=dated.Groups["rest"].Value;}
        if(Regex.IsMatch(q,"^what (?:alarms?|timers?|reminders?) will\\b|^(?:whats|what is) (?:the|my) (?:alarm|timer|reminder)s? (?:situation|status)\\b|^(?:tell me|let me know)(?: more)? about (?:the|my) (?:alarm|timer|reminder)s?(?: (?:called|named|for) .+)?$|^(?:(?:change|open|show(?: me)?|go to) )?(?:the |my )?(?:alarm|timer|reminder)s? settings?$",Options))return new("list");
        // "Have I set any alarms in the morning", "when does my alarm go off". Only the list can answer that.
        if(Regex.IsMatch(q,"^(?:(?:at )?what time|what|which|when|how many|is|are|do|did|have(?= (?:i|we|you)\\b))\\b(?!.*\\b(?:in (?:the|this|that) (?:video|movie|film|show|song|game|clip|picture)|have to|should|hear|if|idea|codes?|systems?|company|app|apps|clock|best|difference|website)\\b)(?:.*\\b(?:my|any|the|an|a|some))?.* ?\\b(?:timers?|reminders?|alarms?)\\b.*$",Options) &&
           Regex.IsMatch(q,"\\b(?:set|have|go(?:es)? off|going off|rings?|running|on|left|due|coming up|active)\\b",Options))return new("list");
        if(Regex.IsMatch(q,"^(?:the |my )?(?:alarms|timers|reminders)$",Options))return new("list");
        if(Regex.IsMatch(q,"^(?:what are you waiting for|whats waiting|what is waiting|what is still waiting|(?:show|list|read|check)(?: me)? (?:all )?(?:the |my )?"+Nouns+"|(?:what|which|how many) "+Nouns+" (?:do i have|are (?:set|running|on|waiting|there)|have i set)|do i have (?:any |a )?"+Nouns+"(?: running| set)?|how (?:much time|long|much longer) (?:is |do i have )?(?:left|to go|until)(?: (?:on|for) (?:the |my )?(?:[a-z]+ )?"+Nouns+")?|how much time (?:is |does )?(?:the |my )?(?:[a-z]+ )?"+Nouns+" (?:have )?left)$",Options))return new("list");
        if(Regex.IsMatch(q,"^"+Ends+" (?:everything|all(?: of)?(?: (?:the|my))?(?: requests)?)(?: thats| that is)? waiting$|^"+Ends+" (?:all(?: of)?|every|both)(?: (?:the|my))? "+Nouns+"$",Options)){
            var all=Regex.Match(q,Nouns+"$",Options);return new("cancel-all",Kind:Of(all.Groups["noun"].Value),Day:day);}
        var about=Regex.Match(q,"^"+Ends+" (?:the |my |that |this )?(?:wake up )?"+Nouns+" (?:(?:(?:that|which) (?:is|was|i|you)|thats) (?=set ))?(?:to|about|(?:set )?for|(?:set )?at|called|named|that says) (?<name>.+)$",Options);
        if(about.Success)return new("cancel",about.Groups["name"].Value,Of(about.Groups["noun"].Value));
        var one=Regex.Match(q,"^"+Ends+" (?:the |my |that |this )?(?:(?<name>(?!(?:last|new|current|wake up)\\b).+?) )?(?:last |new |current |wake up )?"+Nouns+"$",Options);
        if(one.Success)return new("cancel",one.Groups["name"].Value,Of(one.Groups["noun"].Value),day);
        if(Regex.IsMatch(q,"^(?:cancel|stop|forget) (?:the |that )?unmut(?:e|ing)$|^(?:dont|do not) unmute(?: (?:it|the (?:sound|volume|computer|pc)))?$",Options))return new("cancel","unmute");
        const string after=" (?:after|through|over|when) (?:a |the |i |my |you )?(?:pc |computer |godview )?(?:restarts?|reboots?)(?: (?:the |my )?(?:pc|computer|godview))?";
        if(Regex.IsMatch(q,"^(?:keep|save|remember|restore) (?:the |my |all )*"+Nouns+after+"$",Options))return new("keep");
        if(Regex.IsMatch(q,"^(?:dont|do not|stop) (?:keep|save|remember|restore|keeping|saving|remembering) (?:the |my |all )*"+Nouns+after+"$|^forget (?:the |my |all )*"+Nouns+after+"$",Options))return new("forget");
        return null;
    }
    static DelayKind? Of(string noun)=>noun.StartsWith("timer") || noun.StartsWith("alarm") || noun.StartsWith("count")?DelayKind.Timer:noun.StartsWith("remind")?DelayKind.Reminder:noun==""?null:noun.Contains("action")?DelayKind.Action:null;
}
