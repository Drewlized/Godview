using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What the person remembers about a file: "the PDF I downloaded yesterday about insurance".</summary>
internal sealed record FileRequest(bool Open,string Kind,string[] Terms,string Act,DateTime? From,DateTime? To,string When,bool Newest,string Place,bool NameOnly)
{
    // Only documents and media are ever listed or opened. A program or script is never a result.
    internal static readonly (string Kind,string Words,string Files)[] Kinds=[
        ("PDF","pdf(?: file| document)?s?|pdfs",".pdf"),
        ("spreadsheet",@"excel(?: file| sheet| spreadsheet| document)?s?|spread ?sheets?|workbooks?|csv(?: file)?s?",".xlsx .xls .xlsm .ods .csv"),
        ("presentation",@"power ?point(?: file| presentation)?s?|presentations?|slide ?(?:decks?|shows?)|slides",".pptx .ppt .ppsx .odp"),
        ("Word document",@"word (?:documents?|docs?|files?)|docx",".docx .doc .rtf .odt"),
        ("text file",@"text (?:files?|documents?)|txt(?: file)?s?|notes?",".txt .md .rtf"),
        ("video",@"(?:screen )?recordings?|videos?(?: files?)?|movies?|clips?|mp4s?",".mp4 .mov .mkv .avi .wmv .webm .m4v"),
        ("picture",@"(?:pictures?|photos?|images?|pics?)(?: files?)?|jpe?gs?|pngs?",".jpg .jpeg .png .gif .webp .heic .bmp .tif .tiff"),
        ("audio file",@"audio(?: files?| recordings?)?|voice memos?|songs?|mp3s?",".mp3 .m4a .wav .flac .aac .ogg .wma"),
        ("zip file",@"zip(?:ped)?(?: files?| folders?)?|archives?",".zip .7z .rar"),
        ("e-book",@"e ?books?|epubs?",".epub"),
        ("document",@"documents?|docs?|paperwork",".pdf .docx .doc .rtf .odt .txt .md .xlsx .xls .xlsm .ods .csv .pptx .ppt .ppsx .odp"),
        ("file",@"files?|downloads?|attachments?","")];
    // These name the kind of paper as well as something to look for.
    const string Papers=@"invoices?|receipts?|contracts?|resumes?|cv|reports?|letters?|essays?|manuals?|forms?|statements?|bills?|tickets?|screenshots?|screen shots?";
    static readonly HashSet<string> Openable=Kinds.SelectMany(k=>k.Files.Split(' ',StringSplitOptions.RemoveEmptyEntries)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    internal static bool CanOpen(string path)=>Openable.Contains(System.IO.Path.GetExtension(path));
    internal string[] Extensions=>Kinds.First(k=>k.Kind==Kind).Files is {Length:>0} files?files.Split(' '):Openable.ToArray();
    internal string Label=>Kind=="file"?"file":Kind;
    internal string Plural=>Kind=="PDF"?"PDFs":Kind+"s";

    const string Months="january|february|march|april|may|june|july|august|september|october|november|december";
    const string Days="monday|tuesday|wednesday|thursday|friday|saturday|sunday";
    const string Lead=@"^(?:(?:hey|ok|okay|so|um+|uh+|please|just|now|can you|could you|would you|will you|can we|help me|i want to|i want you to|i need to|i need you to|i would like to|id like to|lets|try to|orbit|godview) )*";
    const string Opens="open up|open|pull up|bring up|launch|play|watch|view";
    const string Shows="show me|show|get me|get|give me|search for|i need|i want|what was|whats the name of";
    const string Finds="find me|find|locate|look for|im looking for|i am looking for|where is|wheres|where are|where did i (?:put|save|leave|download)|i cant find|i lost|do i have|do i still have|did i (?:download|save|get|make|create)|search (?:my |this |the )?(?:pc|computer|laptop|files) for";
    const string Does=@"downloaded|download|saved|save|opened|used|viewed|looked at|read|watched|was reading|was looking at|was working on|been working on|worked on|had open|edited|changed|updated|wrote|typed|modified|finished|made|created|got|received|took|recorded|scanned|exported|captured|put|left|get|make|create";

    internal static FileRequest? Read(string text,bool browser,DateTime now)
    {
        if(text.Length>240 || Regex.IsMatch(text,"^\\s*[\"“]"))return null;
        string q=Regex.Replace(WindowsSettings.Words(text),@"(?: (?:please|for me|thanks|thank you|right now|now))+$","");
        var lead=Regex.Match(q,Lead+$"(?<verb>{Finds}|{Opens}|{Shows}) (?<rest>.+)$");
        // "I want to resume my audio book" is no file to look for.
        if(!lead.Success || lead.Groups["verb"].Value is "i want" or "i need" && lead.Groups["rest"].Value.StartsWith("to "))return null;
        string verb=lead.Groups["verb"].Value,r=" "+lead.Groups["rest"].Value+" ";
        bool finds=Regex.IsMatch(verb,$"^(?:{Finds})$"),opens=Regex.IsMatch(verb,$"^(?:{Opens})$") && !WindowsControl.OnlyAsks(text);
        var after=Regex.Match(r," and (?:then )?open (?:it|that|them) $");
        if(after.Success){r=r[..after.Index]+" ";opens=true;}
        // Another task, a condition, a negation or a later time belongs to other routes.
        if(Regex.IsMatch(r,@" (?:dont|do not|didnt|never|not|without|except|unless|if|instead|tomorrow|later|when) | (?:and|then) (?:then )?(?:delete|remove|move|rename|copy|send|share|email|attach|upload|print|edit|summari[sz]e|read|close|play|tell|show|find|search|put|turn|make) | in (?:\w+ )?(?:\w+ )?(?:seconds?|minutes?|hours?) "))return null;
        if(Regex.IsMatch(r,@" (?:on|from|in) (?:youtube|google|the web|the internet|the site|this site|the website|this website|wikipedia|(?:the|this|my) (?:page|screen|tab|window|email|inbox)|gmail|outlook|chrome|edge) | tabs? | file (?:explorer|manager|menu|location|history|tab|settings|name|type|size) | new (?:\w+ )?(?:documents?|files?|spreadsheets?|presentations?|notes?|docs?) "))return null;

        string act=verb.StartsWith("where did i ") || verb.StartsWith("did i ")?Action(verb.Split(' ')[^1]):"";
        // "Most recent" names the newest one. "Recent" alone means the last two weeks.
        r=Regex.Replace(r," (?:the )?most recent(?:ly)?(?= )",m=>m.Value.StartsWith(" the ")?" the latest":" latest");
        var time=Time(ref r,now);
        bool newest=false;
        r=Regex.Replace(r,$@" (?:that |which )?(?:i|ive|i have|i had|we|weve) (?<how>(?:just|recently|last|already|have|had|probably|think i) )*(?<act>{Does})(?: (?:on|to|onto|in) (?:my |this |the )?(?:pc|computer|laptop))?(?: from (?:the internet|online|the web|chrome|edge|gmail|my email|email))?(?= )",m=>{
            act=Action(m.Groups["act"].Value);newest|=Regex.IsMatch(m.Value," (?:just|last) ");return "";});
        r=Regex.Replace(r,@" (?:that )?(?:was |got |were )?(?<act>downloaded|sent|emailed)(?: (?:to )?me)?(?= )",m=>{if(act=="")act=m.Groups["act"].Value=="downloaded"?"downloaded":"made";return "";});
        string place="";bool screen=false;
        r=Regex.Replace(r,@" (?:(?:that|which) (?:is|was) )?(?:in|from|on|inside|to) (?:my |the )?(?<place>downloads|documents|desktop|pictures|photos|videos|music|one ?drive)(?: folder)?(?= )",m=>{
            // "On my desktop" usually means what is on the screens. The folder has to be clear.
            screen=m.Value.EndsWith("desktop");
            place=m.Groups["place"].Value.Replace(" ","") switch{"photos"=>"pictures",var p=>p};return "";});
        bool pc=false;
        r=Regex.Replace(r,@" (?:somewhere )?(?:on|in) (?:my |this |the )(?:pc|computer|laptop|machine|hard drive|files)(?= )",_=>{pc=true;return "";});
        bool named=false;
        r=Regex.Replace(r,@" (?:(?:that|which) (?:is|was) )?(?:called|named|titled|entitled|with the name|with the title)(?= )| in (?:the|its) (?:name|title|file name|filename)(?= )",_=>{named=true;return "";});
        bool mine=Regex.IsMatch(r,"^ my ") ,the=mine || Regex.IsMatch(r,"^ (?:the|that) ") || verb.StartsWith("do i");
        newest|=Regex.IsMatch(r," (?:latest|newest|most recent|last) ");
        r=Regex.Replace(r," (?:latest|newest|most recent|last)(?= )","");
        bool topic=named || Regex.IsMatch(r,@" (?:about|regarding|concerning|containing|mentioning|for|on|with|that (?:says|said|mentions|talks about|has|had)|related to|to do with) ");

        // The earliest kind in the sentence is the thing itself: "the PDF about photos".
        var kind=Kinds.Select(k=>(k.Kind,Match:Regex.Match(r," (?:"+k.Words+")(?= )"))).Where(k=>k.Match.Success).OrderBy(k=>k.Match.Index).ThenByDescending(k=>k.Match.Length).FirstOrDefault();
        var paper=Regex.Match(r," (?:"+Papers+")(?= )");
        string type;
        if(kind.Kind!=null && !(paper.Success && paper.Index<kind.Match.Index)){type=kind.Kind;r=r.Remove(kind.Match.Index,kind.Match.Length);}
        else if(paper.Success)type=paper.Value.Contains("shot")?"picture":"file";
        else return null;
        bool file=kind.Kind!=null && type!="picture" && type!="video";
        bool owned=act!="" || place!="" && (!screen || file) || pc || time.From!=null || named || newest && (browser?paper.Value.Contains("shot"):mine || the);
        // "The newest videos" is a list. "The newest video" is one.
        bool sorted=newest;
        if((kind.Match?.Value??paper.Value).EndsWith('s'))newest=false;
        if(!owned && Regex.IsMatch(r," (?:buttons?|icons?|menu|options?|settings?|window|app|links?|website|pages?|folder|outline|view) "))return null;

        r=Regex.Replace(r,@" (?:about|regarding|concerning|containing|mentioning|that (?:says|said|mentions|talks about|has|had)|related to|to do with|talking about)(?= )"," ");
        string[] terms=Fold(r).Split(' ',StringSplitOptions.RemoveEmptyEntries)
            .Where(w=>!Regex.IsMatch(w,"^(?:the|a|an|my|our|this|that|which|of|for|on|with|in|from|to|at|by|it|is|was|were|has|had|have|and|or|some|any|one|ones|i|me|we|he|she|they|you|someone|somebody|word|something|stuff|thing|old|all|there|about)$")).Distinct().ToArray();
        if(terms.Length>8)return null;
        // "My recent files" means the ones used lately.
        if(terms.Length==0 && act=="" && time.Said=="the last two weeks")act="opened";
        if(terms.Length==0 && act=="" && time.From==null && !sorted)return null;
        // Over a browser, "my invoice" may be on the page.
        owned|=mine && terms.Length>0 && !browser;
        if(!owned){
            // "The document about insurance" can be on a web page or in the open app. Finding is clear, opening needs a topic.
            if(browser || !the || type is "picture" or "video" or "audio file" || terms.Length==0 || !finds && !topic)return null;
        }
        if(verb is "play" or "watch" && !(type is "video" or "audio file" && act!=""))return null;
        return new(opens,type,terms,act,time.From,time.To,time.Said,newest,place,named);
    }
    static string Action(string verb)=>verb switch{
        "downloaded" or "download"=>"downloaded",
        "opened" or "used" or "viewed" or "looked at" or "read" or "watched" or "was reading" or "was looking at" or "had open"=>"opened",
        "edited" or "changed" or "updated" or "wrote" or "typed" or "modified" or "finished" or "worked on" or "was working on" or "been working on"=>"edited",
        _=>"made"};

    internal static (DateTime? From,DateTime? To,string Said) Time(ref string r,DateTime now)
    {
        DateTime today=now.Date,monday=today.AddDays(-(((int)today.DayOfWeek+6)%7)),month=new(today.Year,today.Month,1);
        const string count=@"(?<n>\d{1,3}|an?|one|two|three|four|five|six|seven|eight|nine|ten|a couple(?: of)?|a few|several)";
        (DateTime? From,DateTime? To,string Said) found=(null,null,"");
        string rest=r;
        bool Take(string pattern,Func<Match,(DateTime,DateTime)?> range)
        {
            var m=Regex.Match(rest," (?:(?:from|(?<!work(?:ed|ing) )on|back in|in|during|sometime|earlier|some time) )?(?<said>"+pattern+")(?= )");
            if(!m.Success || range(m) is not {} span)return false;
            found=(span.Item1,span.Item2,m.Groups["said"].Value);
            rest=rest.Remove(m.Index,m.Length);
            return true;
        }
        static (int Low,int High) Count(string s)=>s.StartsWith("a couple")?(2,3):s is "a few" or "several"?(2,6):int.TryParse(s,out int n)?(n,n):
            Array.IndexOf(["a","one","two","three","four","five","six","seven","eight","nine","ten"],s=="an"?"a":s) is var i && i<2?(1,1):(i,i);
        bool done=
            Take("this morning",_=>(today,today.AddHours(12))) || Take("this afternoon",_=>(today.AddHours(12),today.AddHours(18))) || Take("tonight|this evening",_=>(today.AddHours(17),today.AddDays(1))) ||
            Take("last night",_=>(today.AddHours(-7),today.AddHours(5))) || Take("the day before yesterday",_=>(today.AddDays(-2),today.AddDays(-1))) ||
            Take("yesterday(?: (?:morning|afternoon|evening|night))?",m=>m.Value.EndsWith("morning")?(today.AddDays(-1),today.AddHours(-12)):m.Value.EndsWith("afternoon")?(today.AddHours(-12),today.AddHours(-6)):
                m.Value.EndsWith("evening") || m.Value.EndsWith("night")?(today.AddHours(-7),today.AddHours(5)):(today.AddDays(-1),today)) ||
            Take("today",_=>(today,today.AddDays(1))) || Take("the other day",_=>(today.AddDays(-7),now)) || Take("recent(?:ly)?|lately",_=>(today.AddDays(-14),now)) ||
            Take(count+" (?<unit>minutes?|hours?|days?|weeks?|months?|years?) ago",m=>{
                var (low,high)=Count(m.Groups["n"].Value);string unit=m.Groups["unit"].Value;
                return unit[..2] switch{
                    "mi"=>(now.AddMinutes(-high*1.5-5),now),"ho"=>(now.AddHours(-high*1.5-.5),now),
                    "da"=>(today.AddDays(-high),today.AddDays(1-low)),"we"=>(today.AddDays(-7*high-3),today.AddDays(-7*low+4)),
                    "mo"=>(today.AddMonths(-high).AddDays(-15),today.AddMonths(-low).AddDays(16)),_=>(today.AddYears(-Math.Min(high,50)).AddMonths(-6),today.AddYears(-Math.Min(low,50)).AddMonths(6))};
            }) ||
            Take("(?:the )?(?:last|past) "+count+" (?<unit>days?|weeks?|months?|hours?)",m=>{
                int n=Count(m.Groups["n"].Value).High;
                return m.Groups["unit"].Value[0] switch{'d'=>(today.AddDays(-n),now),'w'=>(today.AddDays(-7*n),now),'h'=>(now.AddHours(-n),now),_=>(today.AddMonths(-n),now)};
            }) ||
            // People mean different first days of the week, so Sunday counts for both.
            Take("this week",_=>(monday.AddDays(-1),now)) || Take("last week",_=>(monday.AddDays(-8),monday)) ||
            Take("this month",_=>(month,now)) || Take("last month",_=>(month.AddMonths(-1),month)) ||
            Take("this year",_=>(new(today.Year,1,1),now)) || Take("last year",_=>(new(today.Year-1,1,1),new(today.Year,1,1))) ||
            Take("(?:last |this )?(?<day>"+Days+")",m=>{
                int want=(Array.IndexOf(Days.Split('|'),m.Groups["day"].Value)+1)%7,back=((int)today.DayOfWeek-want+7)%7;
                if(back==0)back=7;
                return (today.AddDays(-back),today.AddDays(1-back));
            }) ||
            Regex.IsMatch(rest," (?:"+Months+") ") && Take("(?:last )?(?<month>"+Months+")(?: (?<day>\\d{1,2})(?:st|nd|rd|th)?)?(?: (?<year>20\\d\\d))?",m=>{
                int number=Array.IndexOf(Months.Split('|'),m.Groups["month"].Value)+1;
                // "May" and "March" are ordinary words too.
                if(number is 3 or 5 && !m.Groups["day"].Success && !m.Groups["year"].Success && !Regex.IsMatch(m.Value,"^ (?:from|in|during|back in|last) "))return null;
                int year=m.Groups["year"].Success?int.Parse(m.Groups["year"].Value,CultureInfo.InvariantCulture):number>today.Month?today.Year-1:today.Year;
                var start=new DateTime(year,number,1);
                if(!m.Groups["day"].Success)return (start,start.AddMonths(1));
                int day=int.Parse(m.Groups["day"].Value,CultureInfo.InvariantCulture);
                if(day<1 || day>DateTime.DaysInMonth(year,number))return null;
                return (start.AddDays(day-1),start.AddDays(day));
            });
        if(done)r=rest;
        return found with{Said=found.Said.StartsWith("recent") || found.Said=="lately"?"the last two weeks":Regex.Replace(found.Said,"^(last|past) (?="+count+" )","the $1 ")};
    }

    /// <summary>Lower case letters and digits, without accents.</summary>
    internal static string Fold(string s)
    {
        var plain=new StringBuilder();
        foreach(char c in s.Normalize(NormalizationForm.FormD))
            if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)plain.Append(char.IsLetterOrDigit(c)?char.ToLowerInvariant(c):' ');
        return Regex.Replace(plain.ToString()," +"," ").Trim();
    }
    internal static string Stem(string word)=>word.Length>4 && word.EndsWith("ies")?word[..^3]:word.Length>3 && word.EndsWith('s') && !word.EndsWith("ss")?word[..^1]:word;
    static string Spaced(string name)=>Fold(Regex.Replace(name,@"(?<=\p{Ll})(?=\p{Lu})|(?<=\p{L})(?=\d)|(?<=\d)(?=\p{L})"," "));
    /// <summary>The name has this very word, apart from a plural. "Car" is not in "career.pdf".</summary>
    internal static bool Names(string name,string term)=>(Spaced(name)+" "+Fold(name)).Split(' ').Any(w=>Stem(w)==Stem(term));
    internal static bool Has(string name,string term)
    {
        string stem=Stem(term),spaced=Spaced(name);
        return (" "+spaced+" "+Fold(name)).Split(' ').Any(w=>stem.Length>=3?w.StartsWith(stem,StringComparison.Ordinal):w==term) || stem.Length>=5 && spaced.Replace(" ","").Contains(stem,StringComparison.Ordinal);
    }
}

/// <summary>One file as Windows reported it. Its name and folder are only ever shown, never read as a request.</summary>
internal sealed record FoundFile(string Path,DateTime Created,DateTime Modified,DateTime? Opened=null,bool Inside=false,bool Downloaded=false)
{
    static string Tail(string path)=>path[(path.LastIndexOfAny(['\\','/'])+1)..];
    internal string FileName=>Tail(Path);
    internal string Folder=>Path.LastIndexOfAny(['\\','/']) is var i && i>0?Path[..i]:"";
    internal string Name=>Clean(FileName,90);
    internal string Where{get{var parts=Folder.Split(['\\','/'],StringSplitOptions.RemoveEmptyEntries);return Clean(string.Join(" › ",parts.TakeLast(2).Where(p=>!p.EndsWith(':'))),70);}}
    // No line breaks, hidden characters or direction changes, so a name can't imitate this app's own text.
    static string Clean(string s,int most)
    {
        var plain=new StringBuilder();
        foreach(char c in s)plain.Append(char.IsControl(c) || char.IsSurrogate(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator?' ':c is '“' or '”' or '"'?'\'':c);
        string line=Regex.Replace(plain.ToString(),@"\s+"," ").Trim();
        // The end carries the file type, so shorten in the middle.
        return line.Length<=most?line:line[..(most-20)]+"…"+line[^19..];
    }
}

/// <summary>Matches in order. Exact means that each file fits every word by its own name, and not by its folder or its text.</summary>
internal sealed record FileMatches(FoundFile[] Files,string Note,bool Exact)
{
    internal static FileMatches Rank(FileRequest q,IReadOnlyCollection<FoundFile> found)
    {
        bool InPlace(FoundFile f)=>q.Place=="" || FileRequest.Fold(f.Folder).Split(' ').Contains(q.Place);
        bool Within(DateTime? t)=>t>=q.From && t<q.To;
        bool OnTime(FoundFile f)=>q.From==null || q.Act switch{
            "downloaded"=>Within(f.Created),"opened"=>Within(f.Opened),"edited"=>Within(f.Modified),"made"=>Within(f.Created) || Within(f.Modified),
            _=>Within(f.Created) || Within(f.Modified) || Within(f.Opened)};
        DateTime Latest(FoundFile f)=>q.Act switch{"downloaded"=>f.Created,"opened"=>f.Opened??DateTime.MinValue,"edited"=>f.Modified,
            _=>new[]{f.Created,f.Modified,f.Opened??DateTime.MinValue}.Max()};
        int Hits(FoundFile f)=>q.Terms.Count(t=>FileRequest.Has(f.FileName,t) || FileRequest.Has(f.Folder.Split(['\\','/'])[^1],t));
        // Some apps never report what they open, and the person can switch that list off.
        if(q.Act=="opened" && !found.Any(f=>f.Opened!=null && Hits(f)==q.Terms.Length && InPlace(f) && OnTime(f))){
            var rest=Rank(q with{Act="",Newest=false},found);
            return rest.Files.Length==0?rest:new(rest.Files,"Windows has no record of opening one like that. The closest",false);
        }
        var all=found.Where(f=>q.Extensions.Contains(System.IO.Path.GetExtension(f.FileName),StringComparer.OrdinalIgnoreCase) && InPlace(f) && (q.Act!="opened" || f.Opened!=null))
            .GroupBy(f=>f.Path,StringComparer.OrdinalIgnoreCase)
            .Select(g=>g.First() with{Opened=g.Max(f=>f.Opened),Inside=g.Any(f=>f.Inside),Downloaded=g.Any(f=>f.Downloaded)})
            .Select(f=>(File:f,Hits:Hits(f))).ToArray();
        // "Downloaded" means Downloads or a file Windows marked as downloaded, when there is one.
        FoundFile[] Order(IEnumerable<(FoundFile File,int Hits)> list)
        {
            var group=list.ToArray();
            if(q.Act=="downloaded" && group.Any(f=>f.File.Downloaded))group=group.Where(f=>f.File.Downloaded).ToArray();
            return group.OrderByDescending(f=>f.Hits).ThenByDescending(f=>Latest(f.File)).Select(f=>f.File).ToArray();
        }
        bool Full((FoundFile File,int Hits) f)=>f.Hits==q.Terms.Length || f.File.Inside && !q.NameOnly;
        string what=string.Join(" ",q.Terms);
        var best=Order(all.Where(f=>Full(f) && OnTime(f.File)));
        if(best.Length>0){
            if(q.Newest)best=best.OrderByDescending(Latest).Take(1).ToArray();
            return new(best,"",best.All(f=>q.Terms.All(t=>FileRequest.Names(f.FileName,t)) && (q.Act!="downloaded" || f.Downloaded)));
        }
        if(q.From!=null && q.Terms.Length>0 && Order(all.Where(Full)) is {Length:>0} other)return new(other,$"Nothing from {q.When} fits. Without the date, I found",false);
        if(q.Terms.Length>1 && Order(all.Where(f=>f.Hits>0 && OnTime(f.File))) is {Length:>0} some)return new(some,"Nothing matches all of that. The closest",false);
        if(q.Terms.Length>0 && q.From!=null && Order(all.Where(f=>OnTime(f.File))) is {Length:>0} dated)return new(dated,$"I didn’t find “{what}” in a name or text. From {q.When} there",false);
        return new([],"",false);
    }
}

/// <summary>The files that fit, best first. The question is about one of them, and the next reply can name another.</summary>
internal sealed record FileList(FileRequest Request,FileMatches Matches,int Start,bool Partial)
{
    // One file at a time, the best first. Start says how many the person has said no to.
    FoundFile Now=>Matches.Files[Start];
    internal bool Next=>Start+1<Matches.Files.Length;
    internal FileList Later()=>this with{Start=Start+1};
    internal FileList At(FoundFile file)=>this with{Start=Array.IndexOf(Matches.Files,file)};
    internal bool Single=>Matches.Files.Length==1;
    static readonly string[] Ordinals=["first","second","third","fourth","fifth","sixth","seventh","eighth","ninth","tenth","eleventh","twelfth","thirteenth","fourteenth","fifteenth"];
    static readonly string[] Numbers=["one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen","fourteen","fifteen"];

    static string Date(DateTime t,DateTime now)=>(t.Date==now.Date?"today":t.Date==now.Date.AddDays(-1)?"yesterday":t.ToString(t.Year==now.Year?"ddd d MMM":"d MMM yyyy",CultureInfo.InvariantCulture))+
        (now-t<TimeSpan.FromDays(7)?t.ToString(" HH:mm",CultureInfo.InvariantCulture):"");
    string Line(FoundFile f,DateTime now)
    {
        string date=Request.Act switch{"opened" when f.Opened is {} o=>"opened "+Date(o,now),"edited"=>"changed "+Date(f.Modified,now),"downloaded"=>"downloaded "+Date(f.Created,now),_=>Date(f.Created>f.Modified?f.Created:f.Modified,now)};
        return $"“{f.Name}” in {f.Where}, {date}";
    }
    internal string Text(DateTime now)
    {
        string limit=Partial?" I couldn’t check everything, so there may be more.":"";
        if(Matches.Files.Length==0){
            string about=Request.Terms.Length>0?" about “"+string.Join(" ",Request.Terms)+"”":"";
            return $"I didn’t find {("aeiou".Contains(char.ToLowerInvariant(Request.Label[0]))?"an":"a")} {Request.Label}{about}{(Request.When!=""?" from "+Request.When:"")} in your folders.{(Partial?limit:" Another word from its name may help.")}";
        }
        if(Start>0)return (Next?"The next one is ":"The last one is ")+Line(Now,now)+"."+limit+" Should I open it?";
        string head=Matches.Note.EndsWith("found")?Matches.Note+" ":Matches.Note!=""?Matches.Note+" is ":
            Single?"I found ":$"I found {Matches.Files.Length} {Request.Plural} that fit. The best match is ";
        return head+Line(Now,now)+"."+limit+" Should I open it?";
    }

    /// <summary>Requests the app already has a fixed meaning for, on any PC.</summary>
    internal static bool Command(string ask)=>Regex.IsMatch(WindowsSettings.RequestWords(ask),
        "^(?:open|play|show me|show) (?:up )?(?:the |my |a |an )?(?:google chrome|chrome|edge|browser|(?:windows )?settings|file explorer|explorer|downloads?|documents?|desktop|pictures|photos|videos?|music|one ?drive|recycle bin|this pc|start menu|history|bookmarks|task manager|new (?:tab|window)|tabs?|menu|notifications)(?: (?:folder|app))?$");
    /// <summary>
    /// Named and Maybe are choices by words, and any command can have the same words. "Open Chrome" is not
    /// "Chrome extension notes.pdf". The caller lets an app, site or folder with that name win. Named opens
    /// the file otherwise, and Maybe asks first.
    /// </summary>
    internal enum Reply{None,Open,No,More,Repeat,Named,Maybe}
    internal (Reply Kind,FoundFile? File) Choose(string cmd)
    {
        string q=Regex.Replace(WindowsSettings.Words(cmd),@"^(?:(?:um+|uh+|please|i mean|i want|id like|i think|its|it is|thats|yes|yeah|ok|okay|no|nope|nah) )+(?=\w)|(?: (?:please|thanks|thank you|for me|now))+$","");
        string plain=WindowsSettings.Words(cmd);
        // "No" goes on with the next file while there is one. "No thanks" and "none of them" end it.
        // After three wrong files another word helps more than a fourth guess.
        if(Regex.IsMatch(plain,"^(?:no|nope|nah|wrong|wrong one|not that|not that one|not this one|(?:the )?other(?: one)?|(?:the )?next(?: one)?|another(?: one)?)(?: (?:no|not that one|the other one|the next one|next one|next|another one))?$"))return (Next && (Start<2 || !plain.StartsWith('n') || plain.StartsWith("next"))?Reply.More:Reply.No,null);
        if(plain is "none" or "no more" or "thats enough" or "enough" or "none of them" or "none of these" or "none of those" or "neither" or "not any of them" || WindowsControl.YesNo(cmd)==false)return (Reply.No,null);
        if(Regex.IsMatch(q,"^(?:show (?:me )?)?(?:more|the rest|the others|more of them|more files|next page)$"))return (Reply.More,null);
        if(Regex.IsMatch(q,"^open (?:it|that|that one|this one|the file)$") && !Regex.IsMatch(plain,"^(?:no|nope|nah) "))return (Reply.Open,Now);
        if(WindowsControl.Unclear(cmd) || Regex.IsMatch(plain,"^(?:no|nope|nah) open it$"))return (Reply.Repeat,null);
        if(WindowsControl.YesNo(cmd)==true)return (Reply.Open,Now);
        string verb=Regex.Match(q,"^(?:open|pick|choose|select|take|play|show me|show) (?:up )?").Value;
        q=q[verb.Length..];
        string slot=Regex.Replace(Regex.Replace(q,"^(?:the )?(?:number |option |file number )?",""),"(?: (?:one|file|option|result))$","");
        int at=int.TryParse(slot,out int n)?n:Math.Max(Array.IndexOf(Ordinals,slot),Array.IndexOf(Numbers,slot))+1;
        if(q is "last one" or "the last one" or "the last" or "the bottom one")at=Matches.Files.Length;
        // Only the named file was shown, so any other place gets its own question.
        if(at>0)return at<=Matches.Files.Length?(at==Start+1?Reply.Open:Reply.Maybe,Matches.Files[at-1]):(Reply.Repeat,null);
        if(int.TryParse(slot,out _))return (Reply.Repeat,null);
        if(slot is "newest" or "latest" or "most recent")return (Reply.Open,Matches.Files.MaxBy(f=>f.Created>f.Modified?f.Created:f.Modified));
        if(slot=="oldest")return (Reply.Open,Matches.Files.MinBy(f=>f.Modified));
        // Words from one name or folder. Everything the person said must fit exactly one.
        string[] words=FileRequest.Fold(slot).Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>!Regex.IsMatch(w,"^(?:the|a|in|on|from|my|one|file|folder|with|called|named|that|is)$")).ToArray();
        if(words.Length is 0 or >8)return (Reply.None,null);
        // A folder alone names a file only as "the one in Downloads".
        bool pointed=Regex.IsMatch(q,@"\b(?:one|file)\b"),placed=Regex.IsMatch(q,@"\b(?:one|file) (?:that is |that s |thats )?(?:in|on|from) ");
        var fits=Matches.Files.Where(f=>words.All(w=>FileRequest.Has(f.FileName,w) || FileRequest.Has(f.Where,w)) && (placed || words.Any(w=>FileRequest.Has(f.FileName,w)))).ToArray();
        // "Take a screenshot" is another task.
        if(fits.Length==0 || verb.StartsWith("take") && !pointed)return (Reply.None,null);
        // Clear only as "the … one", as an answer without a command, or with every word of the name.
        string[] name=FileRequest.Fold(System.IO.Path.GetFileNameWithoutExtension(fits[0].FileName)).Split(' ');
        bool listed=pointed || verb.TrimEnd() is "pick" or "choose" or "select" || words.Any(w=>FileRequest.CanOpen("x."+w) || w is "document" or "spreadsheet" or "presentation"),whole=name.All(words.Contains);
        if(fits.Length>1)return (Reply.Maybe,fits.FirstOrDefault(f=>Array.IndexOf(Matches.Files,f)>=Start) ?? fits[0]);
        return (listed?Reply.Open:whole || verb==""?Reply.Named:Reply.Maybe,fits[0]);
    }
}
