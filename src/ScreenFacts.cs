using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// Compares the numbers in a window exactly. Small models are often wrong about which of
// three prices is the lowest, so they get the result and only have to say it.
internal static class ScreenFacts
{
    const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Asks=new(@"\b(?:which|compare|difference|cheap\w*|most|least|best|better|worst|worse|more|less|fewer|fewest|first|last(?! (?:year|time|week|month|night)\b)|(?:before|after)(?= (?:\S*\d|one\b|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|noon|lunch))|(?!(?:after|number|order|other|another|over|under|never|ever|paper|letter|computer|printer|server|user|folder|water|weather|summer|winter|customer|driver|owner|member|offer|answer|cent(?:er|re)|corner|dinner|power|manager|teacher|interest|request|test|rest|guest|west|invest|suggest|header|footer|poster|matter|remember|whether|either|together|later|letter|butter|tower|flower|shower|partner|speaker|player|browser|charger|buyer|seller|sender|writer|reader|mother|father|brother|sister|daughter|per|her|fewer|september|october|november|december)\b)\p{L}{3,}(?:er|est))\b",I);
    static readonly Regex Price=new(@"\b(?:cheap\w*|price|prices|costs?|expensive|afford\w*)\b",I);
    internal readonly record struct Value(string Kind,double Amount);
    const string Months="jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec";
    static double Number(string s)=>double.Parse(s.Replace(",",""),CultureInfo.InvariantCulture);
    const string N=@"(?<n>\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?)";
    internal static Value? Read(string text){
        text=text.Trim();
        if(text.Length is 0 or >60)return null;
        Match m;
        if((m=Regex.Match(text,@"(?<c>[$€£¥])\s?"+N+@"|"+N+@"\s?(?<c>€|£|kr|zł|USD|EUR|GBP)\b",I)).Success)
            return Regex.Matches(text,@"[$€£¥]").Count>1?null:new("money "+m.Groups["c"].Value+" "+Regex.Replace(text[(m.Index+m.Length)..].ToLowerInvariant(),@"[^\p{L}]+"," ").Trim(),Number(m.Groups["n"].Value));
        if((m=Regex.Match(text,@"^\D{0,20}?"+N+@"\s?(?<u>[KMGT]?B)\b(?!.*\d\s?[KMGT]?B\b)")).Success)
            return new("size",Number(m.Groups["n"].Value)*Math.Pow(1000,"BKMGT".IndexOf(m.Groups["u"].Value.Length==1?'B':m.Groups["u"].Value[0])));
        if((m=Regex.Match(text,@"\b(?<d>\d{1,2})(?:st|nd|rd|th)? (?<m>"+Months+@")[a-z]*\.?(?:,? (?<y>\d{4}))?|\b(?<m>"+Months+@")[a-z]*\.? (?<d>\d{1,2})(?:st|nd|rd|th)?\b(?:,? (?<y>\d{4}))?",I)).Success){
            int month=Array.IndexOf(Months.Split('|'),m.Groups["m"].Value.ToLowerInvariant())+1;
            bool year=m.Groups["y"].Success;
            return new(year?"date":"day",(year?int.Parse(m.Groups["y"].Value):0)*372+month*31+int.Parse(m.Groups["d"].Value));
        }
        if((m=Regex.Match(text,@"^(?:(?<h>\d+(?:\.\d+)?)\s?(?:h|hr|hrs|hours?)\b)?\s?(?:(?<m>\d+(?:\.\d+)?)\s?(?:m|min|mins|minutes?)\b)?",I)).Length>0)
            return new("duration",(m.Groups["h"].Success?Number(m.Groups["h"].Value)*60:0)+(m.Groups["m"].Success?Number(m.Groups["m"].Value):0));
        if((m=Regex.Match(text,@"^(?<h>[01]?\d|2[0-3]):(?<m>[0-5]\d)\s?(?<p>am|pm)?$",I)).Success){
            int h=int.Parse(m.Groups["h"].Value);string p=m.Groups["p"].Value.ToLowerInvariant();
            return new("time",(p==""?h:h%12+(p=="pm"?12:0))*60+int.Parse(m.Groups["m"].Value));
        }
        if((m=Regex.Match(text,@"^"+N+@"\s?(?<u>%|[\p{L}/²³°]{1,14})?$")).Success){
            string unit=m.Groups["u"].Value.ToLowerInvariant();double amount=Number(m.Groups["n"].Value);
            if(unit is "g" or "kg" or "mg")return new("weight",amount*(unit=="kg"?1000:unit=="mg"?.001:1));
            if(unit is "mm" or "cm" or "m" or "km")return new("length",amount*(unit=="km"?1000:unit=="cm"?.01:unit=="mm"?.001:1));
            return new("number "+unit,amount);
        }
        return null;
    }
    // A table: the names down the side, and the columns whose values can be compared.
    sealed record Column(string Head,string Kind,Dictionary<int,(string Said,double Amount)> Values);
    sealed record Table(string[] Names,ScreenNotes.Piece[][] Rows,List<Column> Columns);
    static readonly string[] Week=["monday","tuesday","wednesday","thursday","friday","saturday","sunday"];
    static readonly Regex Total=new(@"\b(?:total|altogether|in all|sum|add(?:s|ed)? up|come to|comes to|(?:have|did) (?:i|we) (?:spent?|pa(?:y|id))|spent|(?:whole|entire|full) (?:\w+ ){1,3}(?:cost(?:s|ing)?|come|comes)|cost(?:s|ing)? (?:us |me )?(?:altogether|in all|overall|together))\b",I);
    static readonly Regex Part=new(@"\b(?<from>\d[\d,]*)\s?(?:[–—-]|to)\s?(?<to>\d[\d,]*) (?:of|from|out of) (?<all>\d[\d,]*)\b",I);
    // Which numbers a question is about. Without a match all of them are given.
    static string[] Wanted(string q)=>
        Regex.IsMatch(q,@"\b(?:cheap\w*|expensive|dear(?:er|est)?|price|costs?)\b",I)?["money"]:
        Regex.IsMatch(q,@"\b(?:quick\w*|fast\w*|short\w*|long(?:er|est)|slow\w*)\b",I)?["duration"]:
        Regex.IsMatch(q,@"\b(?:new(?:er|est)|old(?:er|est)|latest|recent(?:ly)?)\b",I)?["date","day","weekday"]:
        Regex.IsMatch(q,@"\b(?:soon\w*|earl\w+|first|here|there)\b",I)?["time","day","date","weekday"]:[];
    static string Bare(string s)=>Regex.Replace(s.ToLowerInvariant().Replace("’","").Replace("'",""),@"[^\p{L}\p{N}]+"," ").Trim();
    static readonly HashSet<string> Empty=["many","much","have","spent","this","that","these","those","them","here","there","still","total","altogether","month","week","year","today","with","from","what","which","does","come","comes","list","they","been","more","most","left","need","about","screen","window","show","shown","things","whole","costs","cost"];
    static readonly Regex Soon=new(@"\bmy next\b|\bnext (?:thing|meeting|call|event|appointment|class|lesson)\b|\bwhat[’']?s next\b",I);
    static readonly Regex Slot=new(@"^(?<what>.{2,80}?),? (?<from>\d{1,2}:\d\d)\s?(?:[–—-]|to)\s?\d{1,2}:\d\d",I);
    // The next entry in the column of a calendar that says "today".
    static string Upcoming(ScreenNotes notes,string q,DateTime now){
        if(!Soon.IsMatch(q))return "";
        var day=notes.Pieces.Where(p=>Regex.IsMatch(p.Text,@"\d.*\(?\btoday\b\)?$",I)).Select(p=>p.Pane).Distinct().ToArray();
        if(day.Length!=1)return "";
        var next=notes.Pieces.Where(p=>p.Pane==day[0]).Select(p=>Slot.Match(p.Text)).Where(m=>m.Success && TimeSpan.TryParse(m.Groups["from"].Value,out var t) && t>now.TimeOfDay).OrderBy(m=>TimeSpan.Parse(m.Groups["from"].Value)).FirstOrDefault();
        if(next==null)return "";
        int wait=(int)Math.Ceiling((TimeSpan.Parse(next.Groups["from"].Value)-now.TimeOfDay).TotalMinutes);
        return $"Compared exactly for you. It is {now:HH:mm}. The next entry today is “{next.Groups["what"].Value}” at {next.Groups["from"].Value}, in {(wait>=60?$"{wait/60} h ":"")}{wait%60} min.\n";
    }
    static readonly string[] MonthNames=["jan","feb","mar","apr","may","jun","jul","aug","sep","oct","nov","dec"];
    static readonly Regex Dated=new(@"^(?:(?:mon|tue|wed|thu|fri|sat|sun)\w*,? )?(?:(?<d>\d{1,2})(?:st|nd|rd|th)?\.? (?<m>jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?|(?<m>jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.? (?<d>\d{1,2})(?:st|nd|rd|th)?)(?:,? (?<y>\d{4}))?\b",I);
    static DateTime? Day(string text,DateTime today,bool dayFirst){
        int y,m,d;
        if(Slashed.Match(text) is {Success:true} s){
            (d,m)=(int.Parse(s.Groups["a"].Value),int.Parse(s.Groups["b"].Value));if(!dayFirst)(d,m)=(m,d);
            y=int.Parse(s.Groups["y"].Value);if(y<100)y+=2000;
        }else if(Dated.Match(text) is {Success:true} w){
            d=int.Parse(w.Groups["d"].Value);m=Array.IndexOf(MonthNames,w.Groups["m"].Value.ToLowerInvariant())+1;y=w.Groups["y"].Success?int.Parse(w.Groups["y"].Value):today.Year;
        }else return text.Trim().ToLowerInvariant() switch{"today"=>today.Date,"yesterday"=>today.Date.AddDays(-1),_=>null};
        return y is >1900 and <2200 && m is >0 and <13 && d>0 && d<=DateTime.DaysInMonth(y,m)?new DateTime(y,m,d):null;
    }
    // "This month" and the like: the first day and the day after the last one.
    static (string Said,DateTime From,DateTime To)? Period(string q,DateTime today){
        var month=new DateTime(today.Year,today.Month,1);var week=today.Date.AddDays(-(((int)today.DayOfWeek+6)%7));
        var m=Regex.Match(q,@"\b(?:(?<this>this|last|next) (?<what>month|week|year)|(?<day>today|yesterday))\b",I);
        if(!m.Success)return null;
        bool last=m.Groups["this"].Value.Equals("last",StringComparison.OrdinalIgnoreCase);
        if(m.Groups["this"].Value.Equals("next",StringComparison.OrdinalIgnoreCase))return m.Groups["what"].Value.ToLowerInvariant() switch{
            "month"=>(m.Value,month.AddMonths(1),month.AddMonths(2)),"week"=>(m.Value,week.AddDays(7),week.AddDays(14)),_=>(m.Value,new DateTime(today.Year+1,1,1),new DateTime(today.Year+2,1,1))};
        return (m.Groups["what"].Success?m.Groups["what"].Value.ToLowerInvariant():m.Groups["day"].Value.ToLowerInvariant()) switch{
            "month"=>(m.Value,last?month.AddMonths(-1):month,last?month:month.AddMonths(1)),"week"=>(m.Value,last?week.AddDays(-7):week,last?week:week.AddDays(7)),
            "year"=>(m.Value,new DateTime(last?today.Year-1:today.Year,1,1),new DateTime(last?today.Year:today.Year+1,1,1)),
            "today"=>(m.Value,today.Date,today.Date.AddDays(1)),_=>(m.Value,today.Date.AddDays(-1),today.Date)};
    }
    static readonly Regex Week7=new(@"\b(?<from>\d{1,2})\s?[–—-]\s?(?<to>\d{1,2}) (?<m>jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*(?: (?<y>\d{4}))?\b",I);
    static readonly Regex Within=new(@"\b(?:within|in|net|after) (?<n>\d{1,3}) days\b",I);
    static readonly Regex FullDate=new(@"\b\d{1,2}(?:st|nd|rd|th)? (?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*,? \d{4}\b",I);
    // "Monday next week" as a date, so that nobody has to count.
    internal static string Dates(string q,DateTime today,ScreenNotes? notes=null){
        var said=new List<string>();var week=today.Date.AddDays(-(((int)today.DayOfWeek+6)%7));
        var span=notes==null?null:new[]{notes.Title}.Concat(notes.Pieces.Select(p=>p.Text)).Select(t=>Week7.Match(t)).FirstOrDefault(m=>m.Success);
        void Tell(string what,DateTime day){
            said.Add($"“{what}” is {day.ToString("dddd, d MMMM yyyy",CultureInfo.InvariantCulture)}.");
            // A calendar that shows another week has nothing to say about that day.
            if(span==null)return;
            int month=Array.IndexOf(MonthNames,span.Groups["m"].Value.ToLowerInvariant())+1,year=span.Groups["y"].Success?int.Parse(span.Groups["y"].Value):today.Year,to=int.Parse(span.Groups["to"].Value),from=int.Parse(span.Groups["from"].Value);
            if(to>DateTime.DaysInMonth(year,month) || from>=to)return;
            if(day<new DateTime(year,month,from) || day>new DateTime(year,month,to))said.Add($"This window only shows {span.Value}, so that day is not in it.");
        }
        foreach(Match m in Regex.Matches(q,@"\b(?:(?<next>next week(?: on)?) (?<day>monday|tuesday|wednesday|thursday|friday|saturday|sunday)|(?<day>monday|tuesday|wednesday|thursday|friday|saturday|sunday) (?<next>next week)|tomorrow|yesterday)\b",I)){
            if(m.Groups["day"].Success)Tell(m.Value,week.AddDays(7+Array.IndexOf(Week,m.Groups["day"].Value.ToLowerInvariant())));
            else if(notes==null || !notes.Pieces.Any(p=>p.Text.Contains(m.Value,StringComparison.OrdinalIgnoreCase)))Tell(m.Value,today.Date.AddDays(m.Value.StartsWith("t",StringComparison.OrdinalIgnoreCase)?1:-1));
        }
        if(said.Count==0 && Regex.IsMatch(q,@"\bnext week\b",I))said.Add($"“Next week” is from {week.AddDays(7).ToString("d MMMM",CultureInfo.InvariantCulture)} to {week.AddDays(13).ToString("d MMMM",CultureInfo.InvariantCulture)}.");
        // "Within 30 days of the invoice date": counted out.
        if(notes!=null && Regex.IsMatch(q,@"\b(?:when|what day|by|latest|deadline|due|how long)\b",I) && notes.Pieces.Select(p=>Within.Match(p.Text)).FirstOrDefault(m=>m.Success) is {} within){
            int days=int.Parse(within.Groups["n"].Value);
            var from=notes.Pieces.SelectMany(p=>FullDate.Matches(p.Text)).Select(m=>Day(m.Value,today,true)).OfType<DateTime>().Distinct().ToArray();
            if(days is >0 and <400 && from.Length is >0 and <5)said.AddRange(from.Select(d=>$"{days} days after {d.ToString("d MMMM yyyy",CultureInfo.InvariantCulture)} is {d.AddDays(days).ToString("dddd, d MMMM yyyy",CultureInfo.InvariantCulture)}."));
        }
        return said.Count==0?"":string.Join(" ",said)+"\n";
    }
    static readonly Regex Used=new(@"\bused:? (?<u>\d[\d.,]*)\s?(?<unit>[KMGT]?B|min(?:utes)?|h(?:ours)?)? (?:of|out of|/) (?<all>\d[\d.,]*)\s?(?<unit2>[KMGT]?B|min(?:utes)?|h(?:ours)?)?|(?<u>\d[\d.,]*)\s?(?<unit>[KMGT]?B|min(?:utes)?|h(?:ours)?)? (?:of|out of) (?<all>\d[\d.,]*)\s?(?<unit2>[KMGT]?B|min(?:utes)?|h(?:ours)?)? used\b",I);
    // "How much have I got left" where the window says how much of it is used.
    static string Left(ScreenNotes notes,string q){
        if(!Regex.IsMatch(q,@"\b(?:left|still|remain\w*)\b",I))return "";
        var said=new List<string>();
        foreach(var row in notes.Rows)foreach(var p in row){
            if(Used.Match(p.Text) is not {Success:true} m)continue;
            string unit=m.Groups["unit2"].Value,first=m.Groups["unit"].Value;
            if(first.Length>0 && !first.Equals(unit,StringComparison.OrdinalIgnoreCase))continue;
            double left=Number(m.Groups["all"].Value)-Number(m.Groups["u"].Value);
            if(left>=0)said.Add($"{(row[0]!=p && Of(row[0].Text)?row[0].Text+": ":"")}{p.Text}, so {left.ToString("#,0.##",CultureInfo.InvariantCulture)} {unit} left.");
        }
        static bool Of(string name)=>name.Length is >0 and <40;
        return said.Count is 0 or >6?"":"Compared exactly for you:\n"+string.Join("\n",said)+"\n";
    }
    static readonly Regex Open=new(@"^(?<t>\d{1,2}:\d\d)(?: ?[ap]m)?\W{0,3}\b(?<state>free|available|open|taken|booked|full|unavailable)\b",I);
    // Times to book, below the day they belong to.
    static string Slots(ScreenNotes notes,string q){
        if(!Regex.IsMatch(q,@"\b(?:free|available|open)\b",I))return "";
        var free=new List<string>();var all=new List<(string Day,TimeSpan At)>();string day="";int seen=0;
        foreach(var row in notes.Rows)foreach(var p in row){
            if(Regex.IsMatch(p.Text,@"^(?:today|tomorrow|(?:mon|tues?|wed(?:nes)?|thu(?:rs)?|fri|sat(?:ur)?|sun)(?:day)?\b.{0,24})$",I))day=p.Text;
            if(Open.Match(p.Text) is not {Success:true} m || !TimeSpan.TryParse(m.Groups["t"].Value,out var at))continue;
            seen++;
            if(m.Groups["state"].Value.ToLowerInvariant() is "free" or "available" or "open")all.Add((day,at));
        }
        if(seen<4 || all.Count==0 || all.Any(x=>x.Day.Length==0))return "";
        var limit=Limit(q,"time",all.Select(x=>x.At.TotalMinutes).ToArray());
        var fit=all.Where(x=>limit is not {} l || l.Fits(x.At.TotalMinutes)).ToArray();
        return "Compared exactly for you:\nFree times"+(limit is {} said?" "+said.Said:"")+", in order: "+(fit.Length==0?"none":string.Join("; ",fit.Take(12).Select(x=>$"{x.Day} {x.At:hh\\:mm}")))+".\n";
    }
    // "Did any go over their budget?" compares two columns, row by row.
    static string Beyond(Table table,string q){
        var m=Regex.Match(q,@"\b(?:(?<over>over|above|exceed(?:s|ed|ing)?|more than|beyond|past)|(?<under>under|below|less than|within))\b (?:(?:the|their|its|his|her|our|my|a|what was) )?(?<what>\p{L}{3,})",I);
        if(!m.Success || table.Columns.FirstOrDefault(c=>Match([Stem(Bare(m.Groups["what"].Value))],c.Head)>0) is not {} limit)return "";
        // The column that is as large as the limit is the one that is held against it.
        var other=table.Columns.Where(c=>c!=limit && c.Kind.Split(' ')[0]==limit.Kind.Split(' ')[0] && c.Values.Count>1)
            .Select(c=>(c,off:c.Values.Where(v=>limit.Values.TryGetValue(v.Key,out var l) && l.Amount!=0).Select(v=>Math.Abs(v.Value.Amount/limit.Values[v.Key].Amount-1)).DefaultIfEmpty(9).Average())).OrderBy(x=>x.off).FirstOrDefault();
        if(other.c==null || other.off>.6)return "";
        bool over=m.Groups["over"].Success;
        var hit=other.c.Values.Where(v=>limit.Values.TryGetValue(v.Key,out var l) && (over?v.Value.Amount>l.Amount:v.Value.Amount<l.Amount)).Select(v=>$"{table.Names[v.Key]} ({string.Join(", ",table.Rows[v.Key].Skip(1).Where(p=>p.Text.Any(char.IsLetter)).Take(1).Select(p=>p.Text+", "))}{v.Value.Said} against {limit.Values[v.Key].Said})").ToArray();
        return $"{other.c.Head} {(over?"over":"under")} {limit.Head}: {(hit.Length==0?"none of them":"only "+string.Join(" and ",hit))}.";
    }
    static string[] Rare(string q)=>Bare(q).Split(' ').Where(w=>w.Length>=3 && !Empty.Contains(w) && !Asks.IsMatch(w) && !Regex.IsMatch(w,"^(?:one|ones|the|and|for|how|are|did|you|can|our|all|any|was|has|its|whats|get|got|ive|out|who|not|add|sum)$")).Select(Stem).Distinct().ToArray();
    static int Match(string[] rare,string text){var words=Bare(text).Split(' ').Select(Stem).ToHashSet();return rare.Count(words.Contains);}
    static string Stem(string w)=>w.Length>3 && w.EndsWith('s') && !w.EndsWith("ss",StringComparison.Ordinal)?w[..^1]:w;
    // Lines such as "Price: lowest $29.50 (Fern kettle), highest $34.90 (Brook kettle)."
    internal static string For(ScreenNotes notes,string question,DateTime? today=null){
        bool many=Regex.IsMatch(question,@"\bhow many\b",I),sum=Total.IsMatch(question),compare=Asks.IsMatch(question) || Regex.IsMatch(question,@"\bcheapest\b",I);
        if(Upcoming(notes,question,today??DateTime.Now) is {Length:>0} next)return next;
        if(Left(notes,question) is {Length:>0} left)return left;
        if(Slots(notes,question) is {Length:>0} slots)return slots;
        bool beyond=Regex.IsMatch(question,@"\b(?:over|above|exceed\w*|more than|beyond|under|below|less than|within)\b",I);
        if(!many && !sum && !compare && !beyond)return "";
        var facts=new List<string>();var rows=notes.Grid;
        // "3/2/2026" is the third of February or the second of March. One day above twelve tells which.
        var slashed=notes.Pieces.Select(p=>Slashed.Match(p.Text)).Where(m=>m.Success).ToArray();
        bool dayFirst=slashed.Any(m=>int.Parse(m.Groups["a"].Value)>12) || !slashed.Any(m=>int.Parse(m.Groups["b"].Value)>12) && !CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern.StartsWith('M');
        int now=((int)(today??DateTime.Now).DayOfWeek+6)%7;
        Value? Of(string text){
            if(Slashed.Match(text) is {Success:true} m){
                int a=int.Parse(m.Groups["a"].Value),b=int.Parse(m.Groups["b"].Value),y=int.Parse(m.Groups["y"].Value);
                return new("date",(y<100?y+2000:y)*372+(dayFirst?b*31+a:a*31+b)+(m.Groups["h"].Success?(int.Parse(m.Groups["h"].Value)*60+int.Parse(m.Groups["m"].Value))/1440d:0));
            }
            string word=text.Trim().ToLowerInvariant();
            int day=Array.FindIndex(Week,d=>d==word || word.Length==3 && d.StartsWith(word,StringComparison.Ordinal));
            if(day>=0)return new("weekday",(day-now+7)%7);
            return word switch{"today"=>new("weekday",0),"tomorrow"=>new("weekday",1),_=>Read(text)};
        }
        bool Side(Rectangle a,Rectangle b)=>Math.Abs(a.Left-b.Left)<=14 || Math.Abs(a.Left+a.Width/2-b.Left-b.Width/2)<=10 || Math.Abs(a.Right-b.Right)<=6;
        bool Label(ScreenNotes.Piece p)=>p.Text.Length is >1 and <=60 && p.Text.Any(char.IsLetter) && Of(p.Text)==null && p.Kind is not "Image";
        var wanted=Wanted(question);
        static string[] Ends(string kind)=>kind is "date" or "day" or "time" or "weekday"?["earliest","latest"]:kind=="duration"?["shortest","longest"]:["lowest","highest"];
        string Line(string head,string kind,(string Name,string Said,double Amount)[] given){
            var low=given.MinBy(x=>x.Amount);var high=given.MaxBy(x=>x.Amount);
            if(low.Amount==high.Amount)return $"{head}: the same for all, {low.Said}.";
            // Two in the first place is worth saying.
            string Names(double amount)=>string.Join(" and ",given.Where(x=>x.Amount==amount).Select(x=>x.Name));
            return $"{head}: {Ends(kind)[1]} is {Names(high.Amount)} with {high.Said}, {Ends(kind)[0]} is {Names(low.Amount)} with {low.Said}.";
        }
        var lines=new List<(string Text,string Head,string Kind)>();
        void Add(string head,List<(string Name,string Said,double Amount)> list,string kind){
            var given=list.DistinctBy(x=>x.Name).ToArray();
            if(given.Length<2 || given.Any(x=>x.Name.Length==0))return;
            if(Limit(question,kind,given.Select(x=>x.Amount).ToArray()) is {} limit){
                var fit=given.Where(x=>limit.Fits(x.Amount)).Select(x=>$"{x.Name} ({x.Said})").ToArray();
                lines.Add(($"{head} {limit.Said}: {(fit.Length==0?"none":fit.Length==given.Length?"all of them":"only "+string.Join(" and ",fit))}.",head,"limit"));
            }
            lines.Add((Line(head,kind,given),head,kind.Split(' ')[0]));
        }
        var used=new HashSet<ScreenNotes.Piece>();var tables=new List<Table>();
        // Tables first: rows below each other with the same columns.
        for(int r=0;r<rows.Length;){
            int end=r+1;
            bool Row(int k)=>rows[k].Length>=2 && rows[k][0].Pane==rows[r][0].Pane && rows[k].Any(p=>Of(p.Text)!=null);
            if(Row(r))while(end<rows.Length && Row(end) && (Math.Abs(rows[end][0].Box.Left-rows[r][0].Box.Left)<=14 || Math.Abs(rows[end][0].Box.Left+rows[end][0].Box.Right-rows[r][0].Box.Left-rows[r][0].Box.Right)<=16) && rows[end].Count(p=>rows[r].Any(o=>Side(o.Box,p.Box)))>=Math.Min(rows[end].Length,rows[r].Length)*.6)end++;
            if(end-r<2){r++;continue;}
            var body=rows[r..end];
            var heads=r>0 && rows[r-1][0].Pane==rows[r][0].Pane && rows[r-1].Count(Label)>=2?rows[r-1]:[];
            // Without a heading and without names it is a row of cards, not a table.
            if(heads.Length<3 && !body.All(x=>Label(x[0]))){r++;continue;}
            // A row is called by its first cell. When that is a number or a date, the first words after it belong to the name.
            string Name(ScreenNotes.Piece[] row)=>Label(row[0])?row[0].Text:row.Skip(1).FirstOrDefault(p=>p.Kind!="Button" && Label(p)) is {} word && Of(row[0].Text)?.Kind is not "time"?$"{row[0].Text} {word.Text}":row[0].Text;
            var table=new Table(body.Select(Name).ToArray(),body,[]);
            var places=heads.Length>0?heads.Select(h=>(Box:h.Box,h.Text)).ToArray():body.MaxBy(x=>x.Length)!.Select(p=>(Box:p.Box,Text:"")).ToArray();
            foreach(var (box,text) in places){
                var values=new Dictionary<int,(string,double)>();var kinds=new List<string>();
                for(int k=0;k<body.Length;k++){
                    var cell=body[k].FirstOrDefault(p=>Side(p.Box,box));
                    // Numbers often stand at the right edge while their heading stands at the left one. They end before the next heading begins.
                    if(cell==null && heads.Length>=3){
                        int border=places.Where(p=>p.Box.Left>box.Left).Select(p=>p.Box.Left).DefaultIfEmpty(int.MaxValue).Min();
                        cell=body[k].FirstOrDefault(p=>p.Box.Left>=box.Left-6 && p.Box.Right<=border+6 && !places.Any(o=>o.Box!=box && Side(p.Box,o.Box)));
                    }
                    if(cell==null || cell==body[k][0] && heads.Length==0)continue;
                    if(Of(cell.Text) is {} v){values[k]=(cell.Text,v.Amount);kinds.Add(v.Kind);}
                    else if(Regex.IsMatch(cell.Text,"^free$",I))values[k]=(cell.Text,0);
                }
                // A running number says which row it is, not how much.
                if(kinds.Count>0 && kinds[0]=="number " && (values.Keys.All(k=>Side(body[k][0].Box,box)) || Regex.IsMatch(text,@"^(?:order|no|nr|id|#|number|year|page|code|room)\b(?!\.? of\b)\.?",I))){continue;}
                if(kinds.Count<2 || kinds.Distinct().Count()>1)continue;
                foreach(int k in values.Keys)if(body[k].FirstOrDefault(p=>p.Text==values[k].Item1) is {} counted)used.Add(counted);
                table.Columns.Add(new(text!=""?text:Plain(kinds[0]),kinds[0],values));
            }
            // From leaving to arriving is how long it takes.
            if(!table.Columns.Any(c=>c.Kind=="duration") && table.Columns.FirstOrDefault(c=>c.Kind=="time" && Regex.IsMatch(c.Head,"^(?:leave|depart|start)",I)) is {} from && table.Columns.FirstOrDefault(c=>c.Kind=="time" && Regex.IsMatch(c.Head,"^(?:arriv|end)",I)) is {} to){
                var took=new Dictionary<int,(string,double)>();
                foreach(int k in from.Values.Keys.Where(to.Values.ContainsKey)){double t=(to.Values[k].Amount-from.Values[k].Amount+1440)%1440;took[k]=((t>=60?$"{(int)t/60} h ":"")+$"{t%60} min",t);}
                if(took.Count>1)table.Columns.Add(new("Time needed","duration",took));
            }
            tables.Add(table);r=end;
        }
        var rare=Rare(question);
        foreach(var table in tables){
            // What is paid in the end counts, not the price before delivery.
            bool all=wanted is ["money"] && table.Columns.Any(c=>c.Kind.StartsWith("money",StringComparison.Ordinal) && Bare(c.Head).StartsWith("total",StringComparison.Ordinal));
            var columns=table.Columns.Where(c=>!all || !c.Kind.StartsWith("money",StringComparison.Ordinal) || Bare(c.Head).StartsWith("total",StringComparison.Ordinal)).ToArray();
            (string,string,double)[] Given(Column c,IEnumerable<int> which)=>which.Where(c.Values.ContainsKey).Select(k=>(table.Names[k],c.Values[k].Said,c.Values[k].Amount)).ToArray();
            var each=Enumerable.Range(0,table.Names.Length).ToArray();
            // "Which of these contracts": only the rows with that word.
            int Words(int k)=>rare.Count(w=>table.Rows[k].Any(p=>Match([w],p.Text)>0));
            int most=each.Length==0?0:each.Max(Words);
            var meant=each.Where(k=>most>0 && Words(k)>=Math.Min(most,2)).ToArray();
            if(beyond && Beyond(table,question) is {Length:>0} past)facts.Add(past);
            string of="";
            if(meant.Length>1 && meant.Length<each.Length){each=meant;of="Of those with “"+string.Join(" ",rare.Where(w=>meant.Any(k=>table.Rows[k].Any(p=>Match([w],p.Text)>0))))+"”, ";}
            if(compare)foreach(var c in columns)Add(of+c.Head,Given(c,each).ToList(),c.Kind);
            // "The cheapest one that gets there before twelve": first what fits, then the cheapest of those.
            var limited=columns.Where(c=>c.Values.Count>1).Select(c=>(c,limit:Limit(question,c.Kind,c.Values.Values.Select(v=>v.Amount).ToArray()))).Where(x=>x.limit!=null).ToArray();
            if(compare && limited.Length>0){
                bool there=Regex.IsMatch(question,@"\b(?:arriv\w*|(?:gets?|be) (?:me |us |him |her |them )?(?:there|here|in|home))\b",I);
                var by=limited.FirstOrDefault(x=>Regex.IsMatch(x.c.Head,there?"^(?:arriv|end)":"^(?:leave|depart|start)",I));if(by.c==null)by=limited[0];
                var fit=each.Where(k=>by.c.Values.TryGetValue(k,out var v) && by.limit!.Value.Fits(v.Amount)).ToArray();
                var joint=new List<string>();
                if(fit.Length>1)foreach(var c in columns.Where(c=>c!=by.c && (wanted.Length==0 || wanted.Contains(c.Kind.Split(' ')[0])))){
                    var some=Given(c,fit);
                    if(some.Length>1)joint.Add($"Of those with {by.c.Head} {by.limit!.Value.Said}, "+Line(c.Head,c.Kind,some));
                }
                if(joint.Count>0 && wanted.Length>0){lines.Clear();lines.AddRange(joint.Select(j=>(j,"","limit")));}
            }
        }
        // Along a row, as in cards and in tables that stand on their side. The name is above.
        if(compare)for(int r=1;r<rows.Length;r++){
            var values=rows[r].Where(p=>!used.Contains(p)).Select(p=>(p,v:Of(p.Text))).Where(x=>x.v!=null).ToArray();
            foreach(var group in values.GroupBy(x=>x.v!.Value.Kind).Where(g=>g.Count()>1)){
                var list=new List<(string,string,double)>();
                foreach(var (p,v) in group){
                    // The highest name in the unbroken block above this value.
                    string name="";
                    for(int k=r-1;k>=0 && rows[k][0].Pane==p.Pane && p.Box.Top-rows[k][0].Box.Bottom<260;k--){var above=rows[k].FirstOrDefault(a=>Side(a.Box,p.Box));if(above==null)continue;if(Label(above) && rows[k].Count(Label)>=group.Count())name=above.Text;}
                    list.Add((name,p.Text,v!.Value.Amount));
                }
                Add(Label(rows[r][0]) && Of(rows[r][0].Text)==null?rows[r][0].Text:Plain(group.Key),list,group.Key);
            }
        }
        if(compare && Price.IsMatch(question) && notes.Pieces.Count(p=>Read(p.Text) is {} v && v.Kind.StartsWith("money",StringComparison.Ordinal))<2 && !notes.Pieces.Any(p=>Regex.IsMatch(p.Text,@"\d\s?(?:€|£|kr)|[$€£¥]\s?\d")))
            return "There are no prices in this window.\n";
        if(wanted.Length>0 && lines.Any(l=>wanted.Contains(l.Kind)))lines.RemoveAll(l=>l.Kind!="limit" && !wanted.Contains(l.Kind));
        // Getting there first is about arriving, not about leaving.
        if(Regex.IsMatch(question,@"\b(?:arriv\w*|gets? (?:me |us |him |her |them )?(?:there|here|home))\b",I) && lines.Any(l=>Regex.IsMatch(l.Head,"^arriv",I)))lines.RemoveAll(l=>Regex.IsMatch(l.Head,"^(?:leav|depart|start)",I));
        facts.AddRange(lines.Select(l=>l.Text));
        // Better reviews are more stars. How many people wrote one is something else.
        if(Better.IsMatch(question) && facts.Any(f=>Rated.IsMatch(f)))facts.RemoveAll(f=>Regex.IsMatch(f,@"^(?:reviews|ratings|votes)\b",I));
        var part=notes.Pieces.Select(p=>Part.Match(p.Text)).FirstOrDefault(m=>m.Success && Number(m.Groups["to"].Value)-Number(m.Groups["from"].Value)+1<Number(m.Groups["all"].Value) && Number(m.Groups["from"].Value)<Number(m.Groups["to"].Value));
        // "1-18 of 413 people" does tell how many people there are.
        if(many && !sum && part!=null && Regex.Match(question,@"^(?:(?:so|and|ok|okay|hey)[, ]+)*how many (?<what>\p{L}{3,}) (?:(?:are|is) (?:there|here|that)|(?:do|have) (?:i|we|you|they) (?:have|got))(?: (?:in total|in all|altogether|all together|now|here))?[?.! ]*$",I) is {Success:true} everyone &&
            notes.Pieces.Any(p=>Regex.IsMatch(p.Text,Regex.Escape(part.Value)+@"\s+"+Regex.Escape(everyone.Groups["what"].Value)+@"\b",I)))return $"There are {part.Groups["all"].Value} {everyone.Groups["what"].Value.ToLowerInvariant()} in all, {part.Groups["from"].Value} to {part.Groups["to"].Value} of them in view.\n";
        if((many || sum) && part!=null)return $"Only {part.Value} are in view, so the total and the count for all of them are not on the screen.\n";
        if(many || sum)foreach(var table in tables.Where(t=>t.Names.Length>2)){
            int Hits(string text)=>Match(rare,text);
            int best=rare.Length==0?0:table.Rows.Max(r=>r.Max(p=>Hits(p.Text)));
            var fit=Enumerable.Range(0,table.Rows.Length).Where(k=>best>0 && table.Rows[k].Any(p=>Hits(p.Text)==best)).ToArray();
            // The same words in one column, such as a state or a type, are what is counted. A name that only contains them isn't.
            var repeated=fit.SelectMany(k=>table.Rows[k].Where(p=>Hits(p.Text)==best).Select(p=>(k,Text:p.Text))).GroupBy(x=>x.Text).Where(g=>g.Count()>1).OrderByDescending(g=>g.Count()).FirstOrDefault();
            // "This month" leaves out what is older.
            string when="";
            if(Period(question,today??DateTime.Now) is {} period && table.Rows.Select(r=>r.Select(p=>Day(p.Text,today??DateTime.Now,dayFirst)).FirstOrDefault(d=>d!=null)).ToArray() is var days && days.Count(d=>d!=null)*2>days.Length){
                bool In(int k)=>days[k] is {} d && d>=period.From && d<period.To;
                var kept=(fit.Length>0?fit:Enumerable.Range(0,table.Rows.Length)).Where(In).ToArray();
                if(kept.Length==0){facts.Add($"Nothing here is from {period.Said}.");continue;}
                if(kept.Length<(fit.Length>0?fit.Length:table.Rows.Length))repeated=null;
                fit=kept;when=" and are from "+period.Said;
            }
            if(many){
                if(repeated!=null)facts.Add($"Rows with “{repeated.Key}”: {repeated.Count()} ({string.Join("; ",repeated.Select(x=>table.Names[x.k]).Take(12))}).");
                else if(fit.Length>0)facts.Add($"Rows that match{when}: {fit.Length} ({string.Join("; ",fit.Select(k=>table.Names[k]).Take(12))}).");
                else facts.Add($"Rows in this table: {table.Names.Length}.");
            }
            if(sum){
                var which=fit.Length>0?fit:Enumerable.Range(0,table.Rows.Length).ToArray();
                foreach(var c in table.Columns.Where(c=>c.Kind.StartsWith("money",StringComparison.Ordinal) || c.Kind=="number " && Regex.IsMatch(c.Head,@"[$€£¥]|amount|value|price|cost|paid|spent|hours|total",I)).Where(c=>!Regex.IsMatch(c.Head,"balance",I))){
                    var list=which.Where(c.Values.ContainsKey).Select(k=>c.Values[k]).ToArray();
                    if(list.Length<(when.Length>0?1:2))continue;
                    string sign=Regex.Match(list[0].Said+c.Head,@"[$€£¥]").Value;
                    facts.Add($"{c.Head}{(fit.Length>0?" for the rows that match"+when:"")}: {list.Length} amounts, {string.Join(" + ",list.Take(20).Select(v=>v.Said))} = {sign}{list.Sum(v=>v.Amount).ToString("#,0.##",CultureInfo.InvariantCulture)} together.");
                }
            }
        }
        return facts.Count==0?"":"Compared exactly for you:\n"+string.Join("\n",facts.Distinct().Take(8))+"\n";
    }
    static readonly Regex Slashed=new(@"^(?<a>\d{1,2})[/.](?<b>\d{1,2})[/.](?<y>\d{4}|\d\d)(?:,? (?<h>\d{1,2}):(?<m>\d\d))?$");
    static readonly Regex Better=new(@"\b(?:better|best|good|highest|top|worst|worse)\b.*\b(?:review|rat(?:ed|ing)|score)",I);
    static readonly Regex Rated=new(@"^(?:stars?|rating|score)\b(?!s)",I);
    static readonly string[] Numbers=["zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"];
    // "Before nine", "under $50", "at least 16 GB": which ones fit, worked out instead of guessed.
    static (Func<double,bool> Fits,string Said)? Limit(string question,string kind,double[] given){
        bool time=kind=="time";
        var m=Regex.Match(question,@"\b(?<w>before|by|until|till|no later than|after|later than|from|under|below|less than|cheaper than|up to|at most|within|over|above|more than|at least)\s+(?<v>(?:[$€£¥]\s?)?\d[\d.,:]*(?:\s?(?:am|pm|[KMGT]B|kg|km|cm|mm|hours?|hrs?|h|minutes?|mins?|min|g|m|€|£))?|"+string.Join("|",Numbers)+@")\b(?<p>\s?(?:am|pm|o[’']?clock|hours?|minutes?))?",I);
        if(!m.Success)return null;
        string word=m.Groups["w"].Value.ToLowerInvariant(),value=m.Groups["v"].Value.Trim().TrimEnd('.',',')+m.Groups["p"].Value;
        value=Regex.Replace(value,@"^("+string.Join("|",Numbers)+@")\b",x=>Array.IndexOf(Numbers,x.Value.ToLowerInvariant()).ToString(CultureInfo.InvariantCulture),I);
        double limit;string shown;
        if(time){
            var t=Regex.Match(value,@"^(?<h>\d{1,2})(?::(?<m>[0-5]\d))?\s?(?<p>am|pm)?",I);
            if(!t.Success || Regex.IsMatch(value,@"[$€£]|hour|min|\d\s?[a-z]",I) && !t.Groups["p"].Success && !Regex.IsMatch(value,"clock",I))return null;
            int h=int.Parse(t.Groups["h"].Value);if(h>23)return null;
            string p=t.Groups["p"].Value.ToLowerInvariant();
            limit=(p==""?h:h%12+(p=="pm"?12:0))*60+(t.Groups["m"].Success?int.Parse(t.Groups["m"].Value):0);
            // "Nine" is the morning or the evening, whichever is nearer to what the window shows.
            if(p=="" && h is >0 and <12 && !value.StartsWith('0') && Math.Abs(limit+720-given.Average())<Math.Abs(limit-given.Average()))limit+=720;
            shown=$"{(int)limit/60:00}:{(int)limit%60:00}";
        }else{
            if(Read(value) is not {} v || v.Kind.Split(' ')[0]!=kind.Split(' ')[0] || v.Kind.StartsWith("number",StringComparison.Ordinal) || v.Kind.StartsWith("money",StringComparison.Ordinal) && v.Kind.Split(' ')[1]!=kind.Split(' ')[1])return null;
            limit=v.Amount;shown=value;
        }
        Func<double,bool> fits=word switch{"before" or "under" or "below" or "less than" or "cheaper than"=>a=>a<limit,"after" or "later than" or "over" or "above" or "more than"=>a=>a>limit,"from" or "at least"=>a=>a>=limit,_=>a=>a<=limit};
        return (fits,$"{word} {shown}");
    }
    static string Plain(string kind)=>kind.Split(' ')[0] switch{"money"=>"Price","size"=>"Size","date" or "day" or "weekday"=>"Date","duration"=>"Time needed","time"=>"Time","weight"=>"Weight","length"=>"Length",_=>kind.Contains(' ')&&kind.Length>7?kind[7..]:"Number"};
}
