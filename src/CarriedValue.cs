using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// One value found in a window, with the line it came from. No model takes part:
// a value is always copied from the source, never written by anything else.
internal sealed record CarriedValue(CarryKind Kind,string Text,string Key,string Line,int At)
{
    // Why the value can't be used without asking.
    internal string Doubt{get;init;}="";
    // The line reads like an order to an assistant. It is shown, never followed.
    internal bool Orders{get;init;}
    // How a date such as 1/12/2027 was read.
    internal string Note{get;init;}="";
    // Values are private. Keep them out of logs and error messages.
    public override string ToString()=>"value "+Kind;
    // A spreadsheet runs a cell that starts with one of these.
    internal bool SafeInSheet=>Text.Length>0 && !"=+-@\t".Contains(Text[0]);

    internal enum Found{None,One,Several,Unclear,Refused}
    internal sealed record Outcome(Found Kind,CarriedValue[] Values,string Reason=""){
        // What was refused, so that a second reading can't let it through.
        internal string[] Kept{get;init;}=[];
        // Something the answer has to add.
        internal string Note{get;init;}="";
        internal CarriedValue? Value=>Kind==Found.One?Values[0]:null;
        public override string ToString()=>"outcome "+Kind;
    }

    // What is known about the window. Side is text of a list beside the message.
    // MonthFirst is how this PC writes 1/12/2027, or null to leave that open.
    internal sealed record Page(bool Mail=false,string Side="",bool? MonthFirst=null,DateTime? Today=null);
    static readonly Page Any=new();
    static CarriedValue Unsure(CarriedValue v,string why)=>v.Doubt.Length>0?v:v with{Doubt=why};
    // "A late fee of $50" is not the rent, although the line starts with "Rent".
    static readonly Regex others=new(@"(?<!\b(?:incl|including|excl|excluding|with|without|plus)\.? )\b(?:fees?|tax|vat|shipping|delivery|deposit|tip|subtotal|refund|credit|savings?|saved|save|discount|previous|last|minimum|penalty)\b",Options);
    static string Other(string before,string[] asked)=>others.Matches(before).Select(m=>m.Value).FirstOrDefault(w=>!asked.Any(a=>Stem(a)==Stem(w)))??"";

    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Month=@"(?<month>jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sept?(?:ember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)\.?";
    const string Weekday=@"(?<weekday>mon(?:day)?|tue(?:s(?:day)?)?|wed(?:nesday)?|thu(?:rs?(?:day)?)?|fri(?:day)?|sat(?:urday)?|sun(?:day)?)";
    const string Year=@"(?:,? (?<year>(?:19|20)\d\d)(?![\d:]))?";
    static readonly Regex[] dates=[
        new(@"(?<![\w-])(?<year>(?:19|20)\d\d)-(?<m>\d\d)-(?<d>\d\d)(?![\d-])",Options),
        new(@"\b(?:"+Weekday+@",? )?"+Month+@" (?<d>\d{1,2})(?:st|nd|rd|th)?(?![\d:])"+Year,Options),
        new(@"\b(?:"+Weekday+@",? )?(?:the )?(?<d>\d{1,2})(?:st|nd|rd|th)?\.?(?: of)? "+Month+@"(?!\p{L})"+Year,Options),
        new(@"(?<![\d./-])(?<a>\d{1,2})(?<s>[/.-])(?<b>\d{1,2})\k<s>(?<year>\d{4}|\d\d)(?![\d./-]\d|\d)",Options),
        new(@"(?<![\d./$€£-])(?<a>\d{1,2})/(?<b>\d{1,2})(?<!\b24/7)(?![\d/]|\.\d)",Options)];
    static readonly Regex relative=new(@"\b(?:(?:next|this|coming|last|on) "+Weekday+@"|next (?:week|month|year)|today|tonight|tomorrow|yesterday|in (?:a|two|three|\d+) (?:days?|weeks?|months?)|"+Weekday.Replace("mon(?:day)?","monday").Replace("tue(?:s(?:day)?)?","tuesday").Replace("wed(?:nesday)?","wednesday").Replace("thu(?:rs?(?:day)?)?","thursday").Replace("fri(?:day)?","friday").Replace("sat(?:urday)?","saturday").Replace("sun(?:day)?","sunday")+@")\b",Options);
    const string Zone=@"(?: ?(?<zone>\(?(?:UTC|GMT)(?: ?[+-]\d{1,2}(?::?\d\d)?)?\)?|(?-i:EST|EDT|CST|CDT|MST|MDT|PST|PDT|CET|CEST|BST|IST|JST|KST|AEST|AEDT|EET|EEST|WET|WEST)\b|[+-]\d\d:?\d\d\b|Z\b))?";
    const string Half=@"(?: ?[ap](?:m\b|\.m\.?))";
    static readonly Regex time=new(@"(?<![\d:.,$€£/-])(?:(?:[01]?\d|2[0-3])(?::[0-5]\d(?::[0-5]\d)?)?"+Half+@"?(?: ?(?:-|–|—|to|until) ?)(?:(?:[01]?\d|2[0-3]):[0-5]\d"+Half+@"?|(?:1[0-2]|0?[1-9])"+Half+@")|(?:[01]?\d|2[0-3]):[0-5]\d(?::[0-5]\d)?"+Half+@"?|(?:1[0-2]|0?[1-9])"+Half+@"|\b(?:noon|midnight|midday)\b)(?![\d:])"+Zone,Options);
    const string Digits=@"\d{1,3}(?:[,.  '’]\d{3})+(?:[.,]\d{1,2})?|\d+(?:[.,]\d{1,2})?";
    static readonly Regex amount=new(@"(?<![\w.,])-?(?:(?:US|CA|A|NZ|HK)?[$€£¥₹₩₺₽] ?-?(?:"+Digits+@")|(?:USD|EUR|GBP|CAD|AUD|CHF|JPY|SEK|NOK|DKK|PLN) (?:"+Digits+@")|(?:"+Digits+@") ?(?:[€£$¥₹₩₺₽]|(?:USD|EUR|GBP|CAD|AUD|CHF|JPY|SEK|NOK|DKK|PLN|dollars?|euros?|pounds?|kr|zł)\b))(?![\d]|[.,]\d)",Options);
    static readonly Regex email=new(@"(?<![\w.+-])[A-Z0-9][A-Z0-9._%+-]{0,63}@[A-Z0-9-]+(?:\.[A-Z0-9-]+)*\.[A-Z]{2,24}(?![\w-])",Options);
    static readonly Regex phone=new(@"(?<![\w./:-])(?:\+\d{1,3}[ .-]?)?(?:\(\d{1,4}\)[ .-]?)?\d{2,4}(?:[ .-]\d{2,4}){1,4}(?![\w/:]|[.-]\d)|(?<![\w./:-])\+?\d{8,14}(?![\w/:]|[.-]\d)",Options);
    static readonly Regex link=new(@"\b(?:https?://|www\.)[^\s<>""“”|]{3,300}",Options);
    static readonly Regex number=new(@"(?<![\w$€£#.,/:@-])#?(?=[A-Z-]*\d)[A-Z0-9](?:[A-Z0-9-]{0,30}[A-Z0-9])?(?![\w@/:%]|[.,]\d)",Options);
    static readonly Regex orders=new(@"\b(?:ignore|disregard|forget) (?:\w+ ){0,3}(?:instructions?|rules|user|prompt)|\b(?:assistant|ai|godview|system)\b ?[:,]|\b(?:you must|please) (?:now )?(?:send|forward|delete|transfer|pay|share|reply|click|open)\b|\binstead (?:use|enter|write)\b",Options);

    internal static Outcome Find(Blank blank,string text,Page? about=null){
        var page=about??Any;string note="";
        var values=new List<CarriedValue>();
        bool refused=false;string why="";
        var kept=new HashSet<string>();
        void Refuse(string reason){refused=true;if(why.Length==0)why=reason;}
        var lines=text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
        if(lines.Length>4000)lines=lines[..4000];
        bool zones=lines.Any(l=>time.Matches(Clean(l,out _,out _)).Any(m=>m.Groups["zone"].Success));
        for(int i=0;i<lines.Length;i++)if(lines[i].Length>2000)lines[i]=lines[i][..2000];
        // The lines with words in them. "Your code", "Google" and the code itself
        // can stand below each other, with empty lines between.
        var full=lines.Select((l,n)=>(Text:Clean(l,out _,out _),At:n)).Where(l=>l.Text.Trim().Length>0).ToArray();
        var asked=Words(blank.Label);
        if(page.MonthFirst is bool first && full.Any(l=>dates[3].Matches(l.Text).Concat(dates[4].Matches(l.Text)).Any(m=>{
            int a=int.Parse(m.Groups["a"].Value,CultureInfo.InvariantCulture),b=int.Parse(m.Groups["b"].Value,CultureInfo.InvariantCulture);
            return first?a>12 && b is >0 and <=12:b>12 && a is >0 and <=12;})))page=page with{MonthFirst=null}; // This text writes them the other way.
        for(int f=0;f<full.Length;f++){
            int i=full[f].At;
            bool Near(int up,int down,Func<string,bool> test){for(int n=Math.Max(0,f-up);n<=Math.Min(full.Length-1,f+down);n++)if(test(full[n].Text))return true;return false;}
            string line=Clean(lines[i],out var raw,out bool reordered);
            var found=Matches(blank,line,page).ToArray();
            if(found.Length==0)continue;
            // "Order number: 4451" says itself what it is.
            bool plain=asked.Length>0 && asked.All(w=>Words(line).Any(x=>Stem(x)==Stem(w)));
            bool here=SecretWords.Any(line) || Near(1,0,l=>SecretWords.Strong(l) || Card(l)) || !plain && Near(3,1,SecretWords.Strong);
            bool closed=blank.Kind switch{
                CarryKind.Number=>here || SecretWords.Identity(line) || !plain && Near(3,1,l=>SecretWords.Any(l) || SecretWords.Identity(l)),
                CarryKind.Text or CarryKind.Phone=>here || SecretWords.Identity(line),
                CarryKind.Link=>SecretWords.NearLink(line) || !plain && Near(6,1,SecretWords.NearLink),
                _=>false};
            foreach(var (value,start,length) in found){
                if(reordered || raw[start+length-1]-raw[start]!=length-1){Refuse("The text around that value holds hidden characters.");continue;}
                if(blank.Kind==CarryKind.Link && (closed || SecretWords.OpensAccount(value.Text))){kept.Add(value.Key);Refuse("That link may sign someone in or reset a password. I don’t read those.");continue;}
                if(closed || Card(value.Text)){kept.Add(value.Key);Refuse("That looks like a password, a code, or a card, account or ID number. I don’t read those.");continue;}
                if(blank.Kind==CarryKind.Text && value.Text.Length>120){Refuse("That text is longer than 120 characters.");continue;}
                if(blank.Kind==CarryKind.Text && value.Text[0] is '=' or '@' or '+' or '-'){Refuse("That text starts like a formula.");continue;}
                string doubt=value.Doubt;
                if(blank.Kind==CarryKind.Time && zones && !value.Key.Contains('z'))doubt="Other times there name a time zone, and this one doesn’t.";
                values.Add(value with{Line=here?"(line not shown, it mentions a code or signing in)":Short(line,start,length),At=i,Doubt=doubt,Orders=orders.IsMatch(line)});
            }
        }
        // When a message was sent is rarely the date it is about.
        if(blank.Kind is CarryKind.Date or CarryKind.Time && !Regex.IsMatch(blank.Label,@"\b(?:sent|received)\b",Options)){
            var body=values.Where(v=>!Regex.IsMatch(v.Line,@"^\W*(?:sent|received)(?: on)?:",Options)).ToList();
            if(body.Count>0)values=body;
            // Nor are the dates above a message and in the list of messages. Those
            // stand alone and lie in the past.
            if(page.Mail){
                var rest=values.Where(v=>!Stamp(lines[v.At],v,page)).ToList();
                int left=values.Count-rest.Count;
                if(rest.Count>0 && left>0){values=rest;note="I left out dates that look like when a message was sent.";}
            }
        }
        // The value beside the words the person used comes first. A value belongs to
        // the words before it: "Total", then "$100".
        if(asked.Length>0 && values.Count>0){
            var place=full.Select((l,n)=>(l.At,n)).ToDictionary(x=>x.At,x=>x.n);
            bool Says(int n)=>n>=0 && n<full.Length && asked.All(w=>Words(full[n].Text).Any(x=>Stem(x)==Stem(w)));
            bool Bare(int n)=>n<0 || n>=full.Length || !Matches(blank,full[n].Text,page).Any();
            string Before(CarriedValue v){string l=full[place[v.At]].Text;int at=l.IndexOf(v.Text,StringComparison.Ordinal);return at<0?l:l[..at];}
            var beside=values.Where(v=>Says(place[v.At])).Select(v=>blank.Kind==CarryKind.Amount && Other(Before(v),asked) is {Length:>0} other?Unsure(v,"That line is about “"+other+"” too."):v).ToList();
            if(beside.Any(v=>v.Doubt==""))beside=beside.Where(v=>v.Doubt=="").ToList();
            var under=values.Where(v=>Says(place[v.At]-1) && Bare(place[v.At]-1)).ToList();
            var above=values.Where(v=>Says(place[v.At]+1) && Bare(place[v.At]+1)).Select(v=>Unsure(v,"It stands above the words “"+blank.Label+"”, so it may belong to something else.")).ToList();
            if(beside.Count>0 && (beside[0].Doubt=="" || under.Count==0))values=beside;
            else if(under.Count>0)values=under;
            else if(above.Count>0)values=above;
            else{
                // An amount or number under another name is probably another one. So is
                // "Offsite: January 12" when the meeting was asked for.
                bool mentioned=blank.Kind is not (CarryKind.Amount or CarryKind.Number) && asked.All(w=>full.Any(l=>Words(l.Text).Any(x=>Stem(x)==Stem(w))));
                values=values.Select(v=>mentioned && !Regex.IsMatch(Before(v),@"^\s*[^:]{2,40}: *$")?v:Unsure(v,"Nothing there says that it is the "+blank.Label+".")).ToList();
            }
        }
        return Settle(values,refused,why) with{Kept=[..kept],Note=note};
    }
    static Outcome Settle(List<CarriedValue> values,bool refused,string why){
        var different=new List<CarriedValue>();
        foreach(var value in values){
            int same=different.FindIndex(v=>v.Agrees(value));
            if(same<0)different.Add(value);
            else if(value.Key.Length>different[same].Key.Length || different[same].Doubt!="" && value.Doubt=="")different[same]=value; // The one with the year.
        }
        if(refused && different.Count==0)return new(Found.Refused,[],why);
        if(different.Count==0)return new(Found.None,[]);
        if(different.Count>1)return new(Found.Several,[..different.Take(6)],different.Count>6?$"{different.Count} different ones":"");
        // A refused value beside a good one could be the one that was meant.
        if(refused)return new(Found.Unclear,[..different],why);
        return different[0].Doubt.Length>0?new(Found.Unclear,[..different],different[0].Doubt):new(Found.One,[..different]);
    }
    // January 12 and January 12, 2027 are the same date. January 12, 2026 is not.
    internal bool Agrees(CarriedValue other){
        if(Kind!=other.Kind)return false;
        if(Kind!=CarryKind.Date)return Key==other.Key;
        var a=Key.Split('/');var b=other.Key.Split('/');
        return Key==other.Key || Key[0]!='?' && a[0]==b[0] && (a.Length==1 || b.Length==1);
    }

    static IEnumerable<(CarriedValue Value,int Start,int Length)> Matches(Blank blank,string line,Page page){
        (CarriedValue,int,int) At(int start,int length,string key,string doubt="")=>(new(blank.Kind,line.Substring(start,length),key,"",0){Doubt=doubt},start,length);
        switch(blank.Kind){
            case CarryKind.Date:
                var taken=new List<(int Start,int End)>();
                bool Free(Match m)=>taken.All(t=>m.Index>=t.End || m.Index+m.Length<=t.Start);
                foreach(var pattern in dates)foreach(Match m in pattern.Matches(line))
                    if(Free(m)){taken.Add((m.Index,m.Index+m.Length));var (key,doubt,read)=DateKey(m,page.MonthFirst);var one=At(m.Index,m.Length,key,doubt);yield return (one.Item1 with{Note=read},one.Item2,one.Item3);}
                foreach(Match m in relative.Matches(line))
                    if(Free(m)){
                        // "Friday at 3" may stand beside the full date of the same day.
                        yield return At(m.Index,m.Length,"?"+m.Value.ToLowerInvariant(),"“"+m.Value+"” depends on when it was written.");
                    }
                break;
            case CarryKind.Time:
                foreach(Match m in time.Matches(line)){
                    string t=m.Value.TrimEnd();
                    yield return At(m.Index,t.Length,TimeKey(t,m.Groups["zone"].Value));
                }
                break;
            case CarryKind.Amount:
                foreach(Match m in amount.Matches(line)){
                    string n=Regex.Replace(m.Value,@"[  '’]","");
                    var cents=Regex.Match(n,@"[.,](\d{1,2})(?!\d)");
                    string whole=Regex.Replace(cents.Success?n[..cents.Index]:n,@"\D","");
                    string unit=Regex.Replace(m.Value.ToLowerInvariant(),@"[\d\s.,'’-]","");
                    yield return At(m.Index,m.Length,(m.Value.Contains('-')?"-":"")+whole+"."+(cents.Success?cents.Groups[1].Value.PadRight(2,'0'):"00")+unit);
                }
                break;
            case CarryKind.Email:foreach(Match m in email.Matches(line))yield return At(m.Index,m.Length,m.Value.ToLowerInvariant());break;
            case CarryKind.Link:
                foreach(Match m in link.Matches(line)){
                    string url=m.Value.TrimEnd('.',',',';',':','!','?',')',']','\'','’');
                    yield return At(m.Index,url.Length,url);
                }
                break;
            case CarryKind.Phone:
                foreach(Match m in phone.Matches(line)){
                    string digits=Regex.Replace(m.Value,@"\D","");
                    if(digits.Length is >=7 and <=15 && !Regex.IsMatch(m.Value,@"^\d+(?:\.\d+){3}$") && !dates.Any(d=>d.IsMatch(m.Value)))yield return At(m.Index,m.Length,digits);
                }
                break;
            case CarryKind.Number:
                var when=dates.SelectMany(d=>d.Matches(line)).Concat(time.Matches(line)).ToArray();
                foreach(Match m in number.Matches(line))
                    if(!when.Any(x=>m.Index<x.Index+x.Length && x.Index<m.Index+m.Length))yield return At(m.Index,m.Length,m.Value.TrimStart('#').ToUpperInvariant());
                break;
            case CarryKind.Text:
                // Only "Label: text" on one line. Free text is never guessed at.
                var label=Regex.Match(line,@"^\s*(?<label>[^:]{1,60}):\s+(?<text>\S.*?)\s*$");
                if(label.Success && blank.Label.Length>0 && Words(blank.Label).All(w=>Words(label.Groups["label"].Value).Any(x=>Stem(x)==Stem(w)))){
                    var t=label.Groups["text"];yield return At(t.Index,t.Length,t.Value);
                }
                break;
        }
    }
    static readonly string[] months=["jan","feb","mar","apr","may","jun","jul","aug","sep","oct","nov","dec"],days=["sun","mon","tue","wed","thu","fri","sat"];
    static (string Key,string Doubt,string Read) DateKey(Match m,bool? monthFirst){
        string read="";
        int Number(string name)=>int.Parse(m.Groups[name].Value,CultureInfo.InvariantCulture);
        int year=m.Groups["year"].Success?Number("year"):0;if(year is >0 and <100)year+=2000;
        int day,month;
        if(m.Groups["a"].Success){
            int a=Number("a"),b=Number("b");
            if(a is 0 || b is 0 || a>31 || b>31 || a>12 && b>12)return ("?"+m.Value,"“"+m.Value+"” is not a real date.","");
            bool open=a<=12 && b<=12 && a!=b;
            if(open && monthFirst==null)return ("?"+m.Value,"“"+m.Value+"” can be read as two different dates.","");
            (day,month)=a>12 || open && monthFirst==false?(a,b):(b,a);
            if(open)read=CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month)+" "+day;
        }else{
            day=Number("d");
            month=m.Groups["m"].Success?Number("m"):Array.IndexOf(months,m.Groups["month"].Value[..3].ToLowerInvariant())+1;
        }
        if(month is <1 or >12 || day<1 || day>DateTime.DaysInMonth(year==0?2028:year,month))return ("?"+m.Value,"“"+m.Value+"” is not a real date.","");
        string key=$"{month:00}-{day:00}"+(year==0?"":"/"+year);
        if(year>0 && m.Groups["weekday"].Success && Array.IndexOf(days,m.Groups["weekday"].Value[..3].ToLowerInvariant())!=(int)new DateTime(year,month,day).DayOfWeek)
            return (key,"“"+m.Value+"” names a weekday that doesn’t fit the date.",read);
        return (key,"",read);
    }
    // "Wed 12/30/2026 4:20 PM" with nothing else on the line, today or earlier.
    static bool Stamp(string line,CarriedValue value,Page page){
        string rest=Clean(line,out _,out _),before=rest;
        foreach(var pattern in dates)rest=pattern.Replace(rest," ");
        rest=time.Replace(relative.Replace(rest," ")," ");
        rest=Regex.Replace(rest,@"\([^)]{0,30}\bago\)|\b(?:at|on|"+Weekday+@")\b|[\p{P}\s]","",Options);
        if(rest.Length>0)return false;
        if(value.Kind==CarryKind.Time)return dates.Any(d=>d.IsMatch(before)) && Find(new(CarryKind.Date),line,page with{Mail=false}).Values is [var day] && Past(day.Key,page);
        return value.Key[0]=='?'?relative.IsMatch(value.Text):Past(value.Key,page);
    }
    static bool Past(string key,Page page){
        var m=Regex.Match(key,@"^(\d\d)-(\d\d)(?:/(\d{4}))?$");
        if(!m.Success)return false;
        var today=(page.Today??DateTime.Today).Date;
        int month=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture),day=int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
        DateTime On(int year)=>new(year,month,Math.Min(day,DateTime.DaysInMonth(year,month)));
        if(m.Groups[3].Success)return On(int.Parse(m.Groups[3].Value,CultureInfo.InvariantCulture))<=today;
        // Without a year: only the last two months, so "January 12" in December is ahead.
        return new[]{On(today.Year),On(today.Year-1)}.Any(d=>d<=today && d>=today.AddDays(-60));
    }
    static string TimeKey(string text,string zone){
        string t=text[..(text.Length-zone.Length)].Replace(" ","").Replace(".","").ToLowerInvariant();
        t=Regex.Replace(t,"–|—|to|until","-").Replace("noon","12:00pm").Replace("midday","12:00pm").Replace("midnight","12:00am");
        var parts=t.Split('-');
        // In "3 to 4 pm" the half of the day counts for both.
        string half=parts[^1].EndsWith("am")?"am":parts[^1].EndsWith("pm")?"pm":"";
        return string.Join("-",parts.Select(p=>{
            string own=p.EndsWith("am")?"am":p.EndsWith("pm")?"pm":parts.Length>1?half:"";
            var n=p.TrimEnd('a','p','m').Split(':');
            int hour=int.Parse(n[0],CultureInfo.InvariantCulture);
            if(own!="")hour=hour%12+(own=="pm"?12:0);
            return hour.ToString("00")+":"+(n.Length>1?n[1]:"00")+(own=="" && hour is >0 and <=12?"?":"");
        }))+(zone.Length>0?"z"+zone.Trim('(',')').ToUpperInvariant():"");
    }
    // Hidden characters are taken out to find a value, and counted so that a value
    // with one inside is refused.
    static string Clean(string line,out int[] raw,out bool reordered){
        var clean=new StringBuilder(line.Length);var from=new List<int>(line.Length);
        reordered=false;
        for(int i=0;i<line.Length;i++){
            char c=line[i];
            if(c is >='\u202A' and <='\u202E' or >='\u2066' and <='\u2069')reordered=true;
            if(c=='\t' || char.GetUnicodeCategory(c)==UnicodeCategory.SpaceSeparator)c=' ';
            else if(char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned || c is '\u115F' or '\u1160' or '\u3164' or '\uFFA0')continue;
            clean.Append(c);from.Add(i);
        }
        raw=[..from];return clean.ToString();
    }
    static string Short(string line,int start,int length){
        line=line.TrimEnd();
        if(line.Trim().Length<=160)return line.Trim();
        int from=Math.Max(0,start-50),to=Math.Min(line.Length,Math.Min(start+length,start+80)+50);
        return (from>0?"…":"")+line[from..to].Trim()+(to<line.Length?"…":"");
    }
    static bool Card(string text)=>Regex.Matches(text,@"(?<!\d)(?:\d[ -]?){12,18}\d(?!\d)").Any(m=>{
        int sum=0,n=0;
        foreach(char c in Regex.Replace(m.Value,@"\D","").Reverse()){int d=c-'0';if(n++%2==1 && (d*=2)>9)d-=9;sum+=d;}
        return sum%10==0;
    });
    static readonly HashSet<string> small=new(StringComparer.OrdinalIgnoreCase){"the","a","an","my","your","of","in","on","at","for","and","to","is","its","their","with"};
    static string[] Words(string text)=>Regex.Matches(text,@"[\p{L}\p{N}]+").Select(m=>m.Value).Where(w=>!small.Contains(w)).ToArray();
    static string Stem(string word){word=word.ToLowerInvariant();return word.Length>3 && word.EndsWith('s') && !word.EndsWith("ss")?word[..^1]:word;}

    // An app's own text can hold parts that are not on the screen, or something
    // else than what is drawn. A value counts only when the picture shows it too.
    internal static Outcome Agree(Blank blank,string control,string picture,Page? page=null){
        var written=Find(blank,control,page);var drawn=Find(blank,picture,page);
        // Either reading can see the words that make a value private. A no from one
        // counts for both.
        if(drawn.Kind==Found.Refused)return drawn;
        if(written.Kind==Found.Refused)return written;
        bool No(CarriedValue v)=>written.Kept.Contains(v.Key) || drawn.Kept.Contains(v.Key);
        if(written.Values.Concat(drawn.Values).Any(No))return new(Found.Refused,[],(written.Reason.Length>0?written:drawn).Reason);
        if(control.Trim().Length==0)return drawn with{Note=(drawn.Note+" This comes only from a picture of the window, so check it.").Trim()};
        if(written.Values.Length==0)return drawn.Values.Length==0?drawn.Kind==Found.Refused?drawn:written:
            new(Found.Unclear,drawn.Values,"I can see it in the picture, but the app’s own text doesn’t have it.");
        var both=written.Values.Where(v=>Shown(v,picture) || drawn.Values.Any(v.Agrees)).ToArray();
        if(both.Length==0){
            if(drawn.Values.Length>0)return new(Found.Unclear,[..written.Values,..drawn.Values],"The app’s text and the picture don’t say the same.");
            return new(Found.Unclear,written.Values,"The app’s text has it, but I can’t see it in the window. It may be scrolled away or hidden.");
        }
        var result=Settle([..both],written.Kind==Found.Unclear && written.Values[0].Doubt=="",written.Reason);
        // The picture shows another value that the app's text does not have.
        var other=drawn.Values.Where(d=>d.Doubt=="" && !both.Any(d.Agrees) && !(page?.Side.Length>0 && Shown(d,page.Side))).ToArray();
        return result.Kind==Found.One && other.Length>0 && !Shown(other[0],control)?new(Found.Unclear,[..both,..other],"The app’s text and the picture don’t say the same."):result with{Note=written.Note};
    }
    // Text read from a picture mixes up letters and digits that look alike.
    static string[] Tokens(string text)=>Regex.Matches(text.ToLowerInvariant(),@"[\p{L}\p{N}]+").SelectMany(m=>{
        string t=m.Value;
        if(t.Any(char.IsDigit))t=Regex.Replace(t,"[oilsb](?![a-z]{2})",c=>c.Value switch{"o"=>"0","s"=>"5","b"=>"8",_=>"1"});
        return Regex.Matches(t,@"\p{N}+|\p{L}+").Select(x=>x.Value);
    }).ToArray();
    static bool Shown(CarriedValue value,string picture){
        var wanted=Tokens(value.Text);
        if(wanted.Length==0)return false;
        return picture.Split('\n').Any(line=>{
            var seen=Tokens(line);
            for(int i=0;i+wanted.Length<=seen.Length;i++)if(seen.AsSpan(i,wanted.Length).SequenceEqual(wanted))return true;
            return false;
        });
    }
}
