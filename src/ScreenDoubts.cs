using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

// A small model often takes something similar for the answer: an advertised price for what was paid, somebody else's date for
// one's own, the day a song was added for the year it came out. Each of these can be seen in the rows the answer comes from.
// When in doubt GODVIEW says that it can't tell. Pure code: no model and no window.
internal static class ScreenDoubts
{
    const RegexOptions I=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Token=new(@"\d+(?:[.,:]\d+)*",I);
    static readonly Regex Offer=new(@"\b(?:advert(?:isement)?|sponsor(?:ed)?|find out more|learn more|new customers?|open an account|apply (?:now|today)|special offer|limited offer|offer ends|promoted|upgrade (?:now|today)|try it free)\b",I);
    static readonly Regex Mine=new(@"\b(?:my|mine|i|me|we|our|us)\b",I),Own=new(@"\bmy (?:own )?\w|\b(?:am|do|did|have|will) (?:i|we)\b",I);
    static readonly Regex Earlier=new(@"\b(?:last time|the time before|before that|previously|used to|originally)\b",I),
        EarlierSaid=new(@"\b(?:last|previous(?:ly)?|before|earlier|ago|original(?:ly)?|formerly|used to|history|(?:was|were)(?= ?[£$€\d])|rrp|list price|instead of|reduced|down from|sale|save|saved|discount|off)\b|[-–−]\s?\d+\s?%",I);
    // What an account, a bill or an order says about the person is no advertisement, whatever is offered below it.
    static readonly Regex Yours=new(@"\b(?:your?|you[’']re|balance|total|plan|bill|orders?|invoice|account|paid|due|refunds?|deposit|salary|wages?|pay|income)\b",I);
    static readonly Regex Year=new(@"\b(?:what|which) year\b|\bhow old is\b|\bwhen (?:was|were|did|has|have)\b.*\b(?:built|made|founded|released?|published|come out|came out|established|recorded|printed)\b",I),
        Made=new(@"\b(?:released?|out|published|made|built|founded|born|opened|recorded|printed|edition|year|copyright|established|since|dating|produced|debut|completed|finished|written|started|version)\b|[©℗]",I),
        Aged=new(@"\b(?:posted|updated|modified|created|sent|uploaded)\b",I),
        // "Hey Jude (Remastered 2015)" is another edition. "Blade Runner (1982)" is the year itself.
        Again=new(@"\b(?:re-?master\w*|re-?mix\w*|mix|live|edition|deluxe|anniversary|reissue|re-?release\w*)\b",I);
    static readonly Regex Coming=new(@"\bwhen(?:[’']?s| is| are| will| does| do)\b.*\b(?:coming|come|arriv\w+|deliver\w*|get(?:ting)? here|turn(?:ing)? up)\b",I),
        Comes=new(@"\b(?:com(?:e|es|ing)|arriv\w+|deliver\w*|expected|due|here|get it|by|between|today|tomorrow|tonight|minutes?|hours?|n[o’']t|not)\b|n[’']t\b|\d:\d\d|\b\d{1,2} ?[ap]m\b|\b(?:mon|tues|wednes|thurs|fri|satur|sun)day\b|\b(?:january|february|march|april|may|june|july|august|september|october|november|december)\b",I);

    // The day something was ordered or sent is not the day it comes.
    static readonly Regex Begun=new(@"\b(?:placed|ordered|sent|shipped|dispatched|posted)\b",I);

    internal static bool Any(ScreenNotes notes,string q,string text,string near="")=>Advertised(notes,q,text) || Theirs(notes,q,text) || AnotherTime(notes,q,text,near) || Coming.IsMatch(q) && (!Comes.IsMatch(text) || Begun.IsMatch(text) && !Regex.IsMatch(text,@"\b(?:com(?:e|es|ing)|arriv\w+|deliver\w*|expected|due)\b",I)) || Nowhere(q,text) || Undue(notes,q,text,near) || AnotherDay(notes,q,text) || Unit(notes,q,text) || Per(notes,q,text) || InAll(notes,q,text) || Ticked(notes,q,text) || Born(notes,q,text);
    static readonly Regex Due=new(@"^(?:and |so |but )?(?:when|what (?:day|date|time)|by when)\b.*\b(?:due|deadline|expires?|run(?:s|ning)? out|have to be|has to be|need(?:s)? to be)\b",I),
        DueSaid=new(@"\b(?:due|deadline|by|until|till|before|expir\w*|ends?|ending|run(?:s|ning)? out|valid|renew\w*|pay\w*|finish\w*|complet\w*|target|latest|not|no)\b|n[’']t\b",I);
    static readonly Regex Dated=new(@"\b(?:mon|tues|wednes|thurs|fri|satur|sun)day\b|\b\d{1,2}(?:st|nd|rd|th)?\.? (?:of )?(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)|\b(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)\w* \d{1,2}\b|\d[./-]\d\d?[./-]\d",I);
    // The time a mail came is not the day its bill is due.
    static bool Undue(ScreenNotes notes,string q,string text,string near)=>Due.IsMatch(q) && !DueSaid.IsMatch(near) && !Dated.IsMatch(text) && Sources(notes,q,text).ToArray() is {Length:>0} found &&
        found.All(s=>Regex.IsMatch(text,@"\d:\d\d|\b(?:am|pm)\b",I) && s.Rows.All(i=>!Around(notes,i,1).Any(r=>DueSaid.IsMatch(Whole(r)))));
    // "What did he say on Friday" is not answered by what he said on Monday.
    static bool AnotherDay(ScreenNotes notes,string q,string text){
        var days=Regex.Matches(q,@"\bon (?<d>mon|tue|wed|thu|fri|sat|sun)(?:s|nes|rs|ur)?(?:day)?\b",I);
        if(days.Count!=1)return false;
        string asked=days[0].Groups["d"].Value;
        const string Any=@"^(?:mon|tues?|wed(?:nes)?|thu(?:rs?)?|fri|sat(?:ur)?|sun)(?:day)?$|^yesterday$";
        var said=Regex.Matches(text,"[“\"](?<t>[^”\"]{4,})[”\"]").Select(m=>m.Groups["t"].Value.Trim(' ','.')).ToArray();
        var rows=Enumerable.Range(0,notes.Rows.Length).Where(i=>said.Any(t=>Whole(notes.Rows[i]).Contains(t,StringComparison.OrdinalIgnoreCase))).ToArray();
        // Only where a day stands alone, as in a list of messages.
        return rows.Length>0 && rows.All(i=>{
            // The day stands beside the name, in the same row or the one above.
            var found=notes.Rows.Skip(Math.Max(0,i-1)).Take(i==0?1:2).SelectMany(r=>r).Where(p=>Regex.IsMatch(p.Text,Any,I)).ToArray();
            return found.Length>0 && !found.Any(p=>p.Text.StartsWith(asked,StringComparison.OrdinalIgnoreCase));
        });
    }
    // "Estimated duration: 20" says nothing about days.
    static bool Unit(ScreenNotes notes,string q,string text)=>Regex.Matches(text,@"(?<![\d.,:])(?<n>\d+)[  ](?<u>day|week|month|year|hour|minute)s?\b",I).Any(m=>
        !Has(q,m.Groups["n"].Value) && notes.Pieces.Any(p=>p.Text.Trim()==m.Groups["n"].Value) && !notes.Pieces.Any(p=>p.Text.Trim()!=m.Groups["n"].Value && Has(p.Text,m.Groups["n"].Value)) &&
        !notes.Pieces.Any(p=>Regex.IsMatch(p.Text,m.Groups["u"].Value.ToLowerInvariant() switch{"minute"=>@"\bmin","hour"=>@"\bhours?\b|\bhrs?\b|\bh\b","day"=>@"days?\b","week"=>@"\bweek|\bwks?\b","month"=>@"\bmonth|\bmos?\b",_=>@"\byear|\byrs?\b|\bage\b"},I)));
    // "623 shares, 16 today": asked for today, 623 is wrong.
    static bool InAll(ScreenNotes notes,string q,string text)=>Regex.Match(q,@"\b(?:today|yesterday|this (?:week|month|year))\b",I) is {Success:true} time && Sources(notes,q,text).ToArray() is {Length:>0} found && found.All(s=>s.Rows.All(i=>{
        var timed=notes.Rows[i].Select(p=>Regex.Match(p.Text,@"^[+-]?(?<n>\d[\d.,]*) (?:new )?"+time.Value+"$",I)).Where(m=>m.Success).ToArray();
        return timed.Length>0 && !timed.Any(m=>Has(text,m.Groups["n"].Value));
    }));
    // "$139" with no word about months or years is not what it costs a year.
    // The amount stands there, only the period doesn't: give the amount and say what is missing.
    internal static string WithoutPeriod(ScreenNotes notes,string q,string text){
        if(!Per(notes,q,text))return text;
        string bare=Regex.Replace(text,@"\s*(?:/\s*|\b(?:a|per|each|every|for (?:a|one))\s+)(?:week|month|year)\b|\s*\b(?:weekly|monthly|yearly|annual(?:ly)?)\b","",I).TrimEnd(' ','.','!');
        return Per(notes,q,bare)?text:bare+". It doesn't say for how long.";
    }
    static bool Per(ScreenNotes notes,string q,string text)=>Regex.Match(q,@"\b(?:a|per|each|every|for (?:a|one)) (?<p>week|month|year)\b",I) is {Success:true} asked && Regex.IsMatch(text,@"[£$€]\s?\d|\d\s?[£$€]") &&
        Regex.IsMatch(text,@"\b"+asked.Groups["p"].Value+"|"+(asked.Groups["p"].Value.StartsWith("y",StringComparison.OrdinalIgnoreCase)?@"\bannual":"$^"),I) && !Regex.IsMatch(text,@"n[’']t\b|\b(?:not|no)\b",I) &&
        !notes.Pieces.Any(p=>Regex.IsMatch(p.Text+" "+p.Value,@"\b(?:weeks?|weekly|wk|months?|monthly|mo|years?|yearly|yr|annual\w*|p\.?[ma]\.?|days?|daily)\b",I));
    // A tick or a cross without a name in front of each line of a list: the text alone doesn't tell which one it is.
    static bool Ticked(ScreenNotes notes,string q,string text){
        if(!Regex.IsMatch(q,@"^(?:(?:so|and|but|ok|okay)[, ]+)*(?:does|do|is|are|has|have|can|will)\b",I) || Regex.IsMatch(text,@"\b(?:can[’']?t|cannot) (?:see|tell|say)\b",I))return false;
        var signs=notes.Pieces.Where(p=>p.Kind=="Image" && !p.Named && p.Box.Height is >=8 and <=26 && p.Box.Width<=26).ToArray();
        if(signs.Length<3)return false;
        var lines=notes.Pieces.Where(p=>p.Kind=="Text" && p.Text.Length is >2 and <50 && signs.Any(s=>s.Pane==p.Pane && s.Box.Right<=p.Box.Left+2 && p.Box.Left-s.Box.Right<16 && Math.Abs(s.Box.Top+s.Box.Height/2-p.Box.Top-p.Box.Height/2)<=6)).ToArray();
        return lines.Any(p=>Regex.Matches(p.Text,@"\p{L}{3,}") is {Count:>0} w && w.All(x=>Has(q,x.Value)) && lines.Count(o=>Math.Abs(o.Box.Left-p.Box.Left)<=60)>2);
    }
    // The day somebody started somewhere is no birthday.
    static bool Born(ScreenNotes notes,string q,string text)=>Regex.IsMatch(q,@"\b(?:birthday|born)\b",I) && Token.IsMatch(text) && !notes.Rows.Any(r=>Regex.IsMatch(Whole(r),@"\b(?:birth\w*|born|b-?day|dob|turns? \d+)\b|(?<!\S)\*\s?\d|\((?:[^()]* )?1\d\d\d ?[–—-] ?(?:[^()]* )?[12]\d\d\d\)",I));
    // Seat 12A, gate B14, or only a number.
    static readonly Regex Code=new(@"\b\p{L}{1,2}-?\d{1,4}\p{L}?\b|\b\d{1,4}\p{Lu}\b|^\W*\d{1,4}\W*$",RegexOptions.CultureInvariant);
    // "You are having lunch at 12:30" tells no place.
    static bool Nowhere(string q,string text)=>!Code.IsMatch(text) && Regex.IsMatch(q,@"^(?:and |so |but )?where\b",I) && !Regex.IsMatch(text,@"n[’']t\b|\b(?:not|no|cannot)\b",I) &&
        Regex.Matches(text,@"\p{L}{3,}").Select(m=>m.Value).All(w=>Has(q,w) || Regex.IsMatch(w,@"^(?:you|your|are|was|were|will|have|having|has|the|and|for|from|with|between|until|today|tomorrow|this|that|there|his|her|its|(?:mon|tues|wednes|thurs|fri|satur|sun)day|january|february|march|april|may|june|july|august|september|october|november|december)$",I));

    static string Whole(ScreenNotes.Piece[] row)=>string.Join(" ",row.Select(p=>(p.Text+" "+p.Value).Trim()));
    static bool Has(string line,string word)=>Regex.IsMatch(line,@"(?<![\p{L}\d.,])"+Regex.Escape(word)+@"(?![\p{L}\d]|[.,]\d)",I);
    // The rows an answer takes its numbers from. Numbers of the question say nothing.
    static IEnumerable<(string Number,int[] Rows)> Sources(ScreenNotes notes,string q,string text)=>
        Token.Matches(text).Select(m=>m.Value).Distinct().Where(n=>!Has(q,n)).Select(n=>(n,Enumerable.Range(0,notes.Rows.Length).Where(i=>Has(Whole(notes.Rows[i]),n)).ToArray())).Where(s=>s.Item2.Length>0);

    static bool Begins(ScreenNotes notes,string n)=>Enumerable.Range(0,notes.Rows.Length).Where(i=>Has(Whole(notes.Rows[i]),n)).ToArray() is {Length:>0} rows &&
        rows.All(i=>Regex.IsMatch(Whole(notes.Rows[i]),@"\b(?:from|starting at|as low as)\s*[£$€]?\s?"+Regex.Escape(n)+@"(?!\d)",I));
    // "It costs £19" where the window says "from £19": that word belongs to the price.
    internal static string Least(ScreenNotes notes,string text)=>Regex.IsMatch(text,@"\b(?:from|starts?|starting|at least|as low as|and up|upwards?|or more|and more|onwards?|minimum)\b",I)?text:
        Regex.Replace(text,@"(?<!\p{L}|\d)[£$€]\s?(?<n>\d[\d.,]*\d|\d)",m=>Begins(notes,m.Groups["n"].Value)?"from "+m.Value:m.Value,I) is var said && said.StartsWith("from",StringComparison.Ordinal)?"From"+said[4..]:said;
    static readonly Regex Paid=new(@"\b(?:paid|did .{1,20} pay|spent|did .{1,20} spend)\b",I);
    static bool Advertised(ScreenNotes notes,string q,string text){
        if(Offer.IsMatch(q) || Regex.IsMatch(q,@"\b(?:offer|ad|deal|from)\b",I))return false;
        foreach(Match m in Regex.Matches(text,@"[£$€]\s?(?<n>\d[\d.,]*\d|\d)|(?<n>\d[\d.,]*\d|\d)\s?%",I)){
            string n=m.Groups["n"].Value;var rows=Enumerable.Range(0,notes.Rows.Length).Where(i=>Has(Whole(notes.Rows[i]),n)).ToArray();
            if(rows.Length==0)continue;
            // "From £19" is where the prices begin, not what somebody paid.
            if(Paid.IsMatch(q) && !Regex.IsMatch(text,@"\b(?:from|starts?|starting|at least|up to|and up|upwards?|or more|and more|onwards?|minimum)\b",I) && rows.All(i=>Regex.IsMatch(Whole(notes.Rows[i]),@"\b(?:from|starting at|as low as|up to)\s*[£$€]?\s?"+Regex.Escape(n)+@"(?!\d)",I)))return true;
            // What an advertisement offers is not what the person has, pays or was paid.
            if((Own.IsMatch(q) || Paid.IsMatch(q)) && rows.All(i=>Offered(notes,i,q)))return true;
        }
        return false;
    }
    // The words of an offer in the same row, or close to the amount. An amount behind a name that was asked for is a fact.
    static bool Offered(ScreenNotes notes,int at,string q)=>!Around(notes,at,1).Take(at==0?1:2).Any(r=>Yours.IsMatch(Offer.Replace(Whole(r),""))) &&
        (Offer.IsMatch(Whole(notes.Rows[at])) || !(notes.Rows[at].Length==2 && Regex.Matches(notes.Rows[at][0].Text,@"\p{L}{4,}").Any(m=>Has(q,m.Value))) && Around(notes,at,3).Any(r=>Offer.IsMatch(Whole(r))));
    static IEnumerable<ScreenNotes.Piece[]> Around(ScreenNotes notes,int at,int far)=>notes.Rows.Skip(Math.Max(0,at-far)).Take(at-Math.Max(0,at-far)+far+1).Where(r=>r[0].Pane==notes.Rows[at][0].Pane);

    static readonly Regex For=new(@"(?:\b(?:for|of)\s+(?<who>\p{Lu}\p{Ll}+)(?: \p{Lu}\p{Ll}+)?\s*$)|^(?<who>\p{Lu}\p{Ll}+)[’']s\b",RegexOptions.CultureInvariant);
    static readonly HashSet<string> Times=new(["Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday","January","February","March","April","May","June","July","August","September","October","November","December","Today","Tomorrow"],StringComparer.OrdinalIgnoreCase);
    static bool Theirs(ScreenNotes notes,string q,string text){
        if(!Mine.IsMatch(q) || !Own.IsMatch(q))return false;
        bool Other(string who)=>!Times.Contains(who) && !Has(q,who) && !Has(text,who);
        foreach(var (number,rows) in Sources(notes,q,text)){
            if(rows.All(i=>{
                var row=notes.Rows[i];
                // A list of people: the row begins with a single name that the answer keeps quiet about.
                if(row.Length>2 && Regex.IsMatch(row[0].Text,@"^\p{Lu}\p{Ll}+$") && Other(row[0].Text) && row.Count(p=>p.Text.Any(char.IsDigit))>1)return true;
                // The heading above says whose it is.
                for(int k=i-1;k>=0 && k>=i-4 && notes.Rows[k][0].Pane==row[0].Pane;k--)
                    if(notes.Rows[k].Length==1 && !notes.Rows[k][0].Text.Any(char.IsDigit) && For.Match(notes.Rows[k][0].Text) is {Success:true} m)return Other(m.Groups["who"].Value);
                return false;
            }))return true;
        }
        return false;
    }
    static readonly Regex Began=new(@"\b(?:formed|founded|born|joined|started?|hired|added|established|since|employed|opened|built)\b",I);
    // The heading of a cell: the nearest text above it in the same column that holds no number.
    static string? Above(ScreenNotes notes,int row,ScreenNotes.Piece cell){
        for(int k=row-1;k>=0 && k>=row-40 && notes.Rows[k][0].Pane==cell.Pane;k--)
            if(notes.Rows[k].FirstOrDefault(p=>!p.Text.Any(char.IsDigit) && (Math.Abs(p.Box.Left-cell.Box.Left)<=6 || Math.Abs(p.Box.Left+p.Box.Right-cell.Box.Left-cell.Box.Right)<=12)) is {} head)return head.Text;
        return null;
    }
    static bool AnotherTime(ScreenNotes notes,string q,string text,string near){
        if(Earlier.IsMatch(q) && Sources(notes,q,text).ToArray() is {Length:>0} found && found.All(s=>s.Rows.All(i=>!Around(notes,i,1).Any(r=>EarlierSaid.IsMatch(Whole(r))))))return true;
        if(!Year.IsMatch(q))return false;
        // One date in a small window is the date of what is asked about. In a list, or beside "added", it may be something else.
        if(Regex.IsMatch(q,@"\bhow old is (?:this|that|it|the)\b",I) && notes.Pieces.Count(p=>Dated.IsMatch(p.Text))<3 && !notes.Pieces.Any(p=>Regex.IsMatch(p.Text,@"\b(?:added|liked|saved|downloaded|imported|joined)\b",I)))return false;
        // A year inside a full date is the day something was added or changed. In a title it belongs to the title.
        // A year under "Year formed" is when the band began, not when the song came out.
        if(Regex.IsMatch(q,@"\b(?:come|came|comes|coming) out\b|\breleased?\b|\bpublished\b",I) && Sources(notes,q,text).Where(s=>Regex.IsMatch(s.Number,@"^(?:1[5-9]|20)\d\d$")).ToArray() is {Length:>0} told &&
            told.All(s=>s.Rows.All(i=>notes.Rows[i].Where(p=>Has(p.Text,s.Number)).All(p=>Above(notes,i,p) is {} head && Began.IsMatch(head)))))return true;
        bool age=Regex.IsMatch(q,@"\bhow old is\b",I);bool byline=Regex.IsMatch(q,@"\b(?:published|written|posted)\b",I);
        bool Given(string t)=>Made.IsMatch(t) || byline && Regex.IsMatch(t,@"\bby \p{Lu}",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase) || age && Aged.IsMatch(t);
        // The words the model named as its proof count, if it named any.
        foreach(var (year,rows) in Sources(notes,q,text).Where(s=>Regex.IsMatch(s.Number,@"^(?:1[5-9]|20)\d\d$")))
            // A date in a column headed "Released" says it there, and so does "Release date" beside it.
            if(Has(near,year) && near.Length<120 && !near.Contains('(') && Given(near) || rows.Any(i=>notes.Rows[i].Where(p=>Has(p.Text,year)).Any(p=>Above(notes,i,p) is {} head && Given(head))))continue;
            else if((Has(near,year)?near.Split('|'):rows.SelectMany(i=>notes.Rows[i].Length==2?[Whole(notes.Rows[i])]:notes.Rows[i].Select(p=>p.Text+" "+p.Value)).Where(t=>Has(t,year))).Where(t=>Has(t,year)).All(t=>
                Regex.IsMatch(t,@"\([^)]*"+year+@"[^)]*\)") ? Again.IsMatch(t) :
                Regex.IsMatch(t,@"\d{1,2}\.? \p{L}{3,9},? "+year+@"|\p{L}{3,9} \d{1,2},? "+year+@"|\d[./-]\d\d?[./-]"+year+"|"+year+@"-\d\d|\b(?:in|since|until) \p{L}{3,9} "+year,I) && !Given(t)))return true;
        return false;
    }
}
