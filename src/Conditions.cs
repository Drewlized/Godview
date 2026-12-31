using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "The pictures that were taken in 2025", "only the red ones", "all of them except the scans": words that leave some files out.
/// A plan that lost one of them would move files nobody meant. So every such word has to stand in the plan, and otherwise nothing is touched. Pure code.
/// </summary>
internal static class Conditions
{
    const RegexOptions Loose=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    // Words that leave nothing out: small words, how it is said, and where files lie.
    static readonly HashSet<string> plain=[..("the a an my your our their his her its this that these those them they it he she we i you me us one ones all every each any both everything anything stuff thing things item items file files "+
        "is are was were be been am do does did have has had can could will would should just really please ok okay so and or then also too now still currently already only actually kind sort type "+
        "go goes belong belongs live lives please thanks for me again back over away aside instead first in on at of from to into onto by with for about out off up down over under inside there here where which who whose what as "+
        "folder folders directory place desktop download downloads document documents picture pictures photo photos video videos music drive onedrive computer pc laptop screen "+
        "together lying laying sitting lie sit around somewhere everywhere open own new separate single same proper together zip named called name names order "+
        "newest latest recent recently most oldest largest biggest smallest first last top "+
        "two three four five six seven eight nine ten").Split(' ')];
    const string kinds=@"files?|pictures?|pics?|photos?|images?|screen ?shots?|shots?|snaps?|videos?|movies?|clips?|recordings?|pdfs?|songs?|music|tracks?|mp3s?|documents?|docs?|spreadsheets?|presentations?|notes?|ones?";
    const string time=@"(?:19|20)\d\d|january|february|march|april|may|june|july|august|september|october|november|december|today|yesterday|(?:last|this|past) (?:week(?:end)?|month|year|night|monday|tuesday|wednesday|thursday|friday|saturday|sunday|spring|summer|autumn|fall|winter)";
    static readonly Regex[] said=[
        new(@"\b(?:(?:taken|made|created|saved|downloaded|changed|edited|modified|dated|added|shot) )?(?:in|from|of|during|since|before|after|between|until|by|for) (?:the (?:month|year) (?:of )?|early |late )?(?:"+time+@")\b(?: (?:19|20)\d\d\b)?",Loose),
        new(@"\b(?:older|newer|bigger|larger|smaller|more|less|longer|shorter|over|under) than [^,.;!?]+?(?=,|[.;!?]|\b(?:and|into|to|onto|then)\b|$)",Loose),
        new(@"\b(?:except(?: for)?|but not|not the|apart from|other than|excluding|besides|unless)\b[^,.;!?]+?(?=,|[.;!?]|\b(?:into|onto|then|and (?:put|move|copy|name|call|make|save|zip))\b|$)",Loose),
        new(@"\b(?:leave|keep|don['’]?t (?:move|touch|take|include|copy)|do not (?:move|touch|take|include|copy)|skip|ignore)\b[^,.;!?]+?(?=,|[.;!?]|\b(?:then|and (?:put|move|copy|name|call|make|save|zip))\b|$)",Loose),
        new(@"\bonly\b[^,.;!?]+?(?=,|[.;!?]|\b(?:into|onto|to|then)\b|$)",Loose),
        new(@"\b(?:with|without|having|containing|starting with|that (?:start|end|begin)s? with|that (?:say|contain|have|has)s?)\b[^,.;!?]+?(?=,|[.;!?]|\b(?:into|onto|to|and|then)\b|$)",Loose)];
    // "But keep the old one", "without losing anything", "leave the rest where it is" change nothing about which files are meant.
    static readonly Regex harmless=new(@"^(?:(?:leave|keep) (?:the |my |all )?(?:old|original|other|rest|others|originals)\b.*|without (?:losing|deleting|changing|opening|touching|overwriting|asking)\b.*|(?:leave|keep) (?:it|them|everything else)\b.*|with (?:the |my )?(?:newest|oldest|largest|smallest) (?:on top|first|one first).*|with (?:the |a |an )?(?:new )?names?\b.*)$",Loose);

    // A purpose or a company is no choice: "for my mom", "the ones I want to print", "with the other photos", "with today's date".
    static readonly Regex purpose=new(@"^(?:(?:just )?for (?!(?:"+time+@")\b).*|(?:that |which )?(?:i|we)(?:['’](?:m|re|ll|d))? (?:want|need|have|got|going|am going|are going|will|would like|like|plan)(?: to)? \p{L}+.*|with (?:the |my |all |all the )?others?\b.*|with (?:today['’]?s?|the|a|an|its|their)\b.*\b(?:date|day|name|title|number)s?\b.*|(?:in|into|inside) (?:a|an|one|the|my) (?:\p{L}+ ){0,2}(?:folder|place|corner|zip|archive)\b.*|without .*\b(?:in|from) (?:the|their|its) names?\b.*)$",Loose);
    /// <summary>One word for every way to leave something out: "everything but the videos", "minus the PDFs", "save for", ", no screenshots".</summary>
    internal static string Canonical(string text){
        string q=Regex.Replace(text,@"\b(?<a>everything|everywhere|anything|all|every|each)(?<w>(?: (?!(?:and|but|to|into)\b)[\p{L}\d'’-]+){0,4}?) (?:but(?: for)?|minus|save for|without) (?!not\b|don|do not|never|keep|leave|please|then|also|make|put|move|with|losing|deleting|changing|opening|touching|asking|overwriting|only\b|first|now\b|i\b|it\b)","${a}${w} except ",Loose);
        q=Regex.Replace(q,@"\b(?:minus|save for|with the exception of|aside from|bar) (?=(?:the|my|any|all|those|these)\b)","except ",Loose);
        return Regex.Replace(q,@",? (?:but )?(?:not (?:the|my|any|those|these)|and no|but no) (?="+"(?:\\p{L}+ )?(?:"+kinds+@")\b)|, no (?=(?:\p{L}+ )?(?:"+kinds+@")\b)"," except ",Loose);
    }
    /// <summary>The request without what it leaves out and what it depends on. A kind of file that is only named there is not the one that is meant.</summary>
    internal static string Meant(string goal)=>Regex.Replace(Canonical(goal),@"\b(?:except(?: for)?|but not|apart from|other than|excluding|besides|unless|if|as long as|leave|keep|skip|ignore|don['’]?t (?:move|touch|take|include|copy)|do not (?:move|touch|take|include|copy))\b[^,.;!?]*?(?=,|[.;!?]|\b(?:into|onto|then|in an?|to an?|and (?:put|move|copy|name|call|make|save|zip))\b|$)"," ",Loose);

    static readonly (string Said,string Plan)[] orders=[("oldest|earliest","oldest|earliest|first"),("newest|latest|most recent|last","newest|latest|recent|last"),("biggest|largest","biggest|largest"),("smallest","smallest"),("first","first|oldest"),("longest","longest"),("shortest","shortest")];
    const string count=@"(?:\d{1,3}|two|three|four|five|six|seven|eight|nine|ten)";
    /// <summary>"The oldest photos", "the last three screenshots", "half of the photos": which and how many. These leave files out too.</summary>
    static string? Order(string q,string which){
        foreach(Match m in Regex.Matches(q,@"\b(?:(?<n>"+count+@") )?(?<o>oldest|earliest|newest|latest|most recent|last|biggest|largest|smallest|first|longest|shortest)(?: (?<n>"+count+@"))?(?: (?!(?:and|to|in|into|first|on|week|month|year|night|time|page|line|word)\b)[\p{L}'’-]+){0,2}? (?:of (?:the|my|these|those) )?(?:"+kinds+@")\b",Loose)){
            string plan=orders.First(x=>Regex.IsMatch(m.Groups["o"].Value,"^(?:"+x.Said+")$",Loose)).Plan;
            if(!Regex.IsMatch(which,@"\b(?:"+plan+@")\b",Loose) || m.Groups["n"].Success && !JobPlanNumber(which,m.Groups["n"].Value))return m.Value.Trim();
        }
        // Said behind the files: "the photos, only the newest".
        foreach(Match m in Regex.Matches(q,@"\b(?:half|a third|a quarter|some|most|a few|a couple|every (?:other|second|third)|(?:one|"+count+@")) (?:of )?(?:the |my |these |those )?(?:\p{L}+ )?(?:"+kinds+@")\b",Loose))
            if(!Regex.IsMatch(m.Value,@"^one\b(?! of)",Loose) && Regex.Match(m.Value,@"^(?:"+count+@"|one)\b",Loose) is var n && (n.Success?!JobPlanNumber(which,n.Value):!which.Contains(m.Value.Split(' ')[0],StringComparison.OrdinalIgnoreCase)))return m.Value.Trim();
        return null;
    }
    static readonly string[] counted=["zero","one","two","three","four","five","six","seven","eight","nine","ten"];
    static bool JobPlanNumber(string which,string n){
        int at=Array.IndexOf(counted,n.ToLowerInvariant());
        return Words(which).Any(w=>w==n.ToLowerInvariant() || at>=0 && w==at.ToString(System.Globalization.CultureInfo.InvariantCulture) || int.TryParse(n,out int d) && d<counted.Length && w==counted[d]);
    }

    // The plan says "pictures" where the person said "photos".
    static readonly string[] alike=[@"pictures?|pics?|photos?|images?|shots?|snaps?|photographs?",@"videos?|movies?|clips?|films?|recordings?",@"songs?|music|tracks?|mp3s?",@"documents?|docs?",@"files?|stuff|things?"];
    static string Stem(string w)=>w.Length>4 && w.EndsWith("ies",StringComparison.Ordinal)?w[..^3]+"y":w.Length>3 && w.EndsWith('s') && !w.EndsWith("ss",StringComparison.Ordinal)?w[..^1]:w;
    static string[] Words(string text)=>[..Regex.Matches(text.ToLowerInvariant().Replace("'s","").Replace("’s",""),@"[\p{L}\d]+").Select(m=>m.Value)];
    /// <summary>The words of a condition that the plan doesn't know. Known are the plan's own words and the names of the folder and of what is made.</summary>
    static bool Lost(string words,string which,string around){
        var has=Words(which+" "+around).Select(Stem).ToHashSet();
        return Words(words).Any(w=>!plain.Contains(w) && !has.Contains(Stem(w)) && !(w.Length==1 && !char.IsDigit(w[0])));
    }
    /// <summary>
    /// The first condition of the request that the choice of files leaves out, in the person's own words. Null when all of it is in there.
    /// Which is what the plan calls the files, around is what it calls new things and where they go, places is where the files lie.
    /// "Photos from Christmas" into a folder "Christmas": the new name says nothing about which photos, so around counts only for where they go.
    /// </summary>
    internal static string? Unmet(string goal,string which,string around="",string places="",bool read=false){
        // What stands in quotation marks or behind "called" is a name.
        string q=Canonical(Regex.Replace(goal,"[\"“][^\"“”]*[\"”]"," "));which=Canonical(which);
        string to=around+" "+places;
        // What was downloaded lies in Downloads, so there it says nothing more.
        if(Regex.IsMatch(places,@"\bdownloads?\b",Loose))q=Regex.Replace(q,@"\b(?:that |which )?(?:i|we)(?:['’]ve| have)? (?:just |already )?downloaded\b","",Loose);
        // "The pictures called beach" are some of them. "A folder called beach" is a new name.
        foreach(Match m in Regex.Matches(q,@"(?<!\b(?:zip|text|new|a|an|one|word|csv) )\b(?:"+kinds+@") (?:that (?:are|is) |which (?:are|is) )?(?:called|named) (?<n>[^,.;!?]+?)(?=,|[.;!?]|\b(?:in|into|onto|to|and|then)\b|$)",Loose))
            if(Lost(m.Groups["n"].Value,which,""))return m.Value.Trim();
        q=Regex.Replace(q,@"\b(?:called|named|(?:call|name|rename) (?:it|them|these|those|the \p{L}+)(?: to)?|save (?:it|them) as)\b[^,.;!?]{1,60}?(?=,|[.;!?]|\b(?:if|unless|as long as|because|since|so|but|except)\b|\band (?:put|move|copy|open|send|make|then|tell|show|name|zip)\b|$)"," ",Loose);
        // Why it is wanted, and what is wanted besides, says nothing about which files.
        q=Regex.Replace(q,@"\b(?:because|cause|so (?:that )?(?:i|we|it|they|he|she|my)\b)[^,.;!?]*","",Loose);
        q=Regex.Replace(q,@"\b(?:that |which )?(?:i|we)(?:['’](?:m|re|d|ll))? (?:want|need|have|got|plan|going|am going|are going|would like) to \p{L}+(?: (?:out|later|off|up|today|tomorrow|soon))?","",Loose);
        if(Order(q,which) is {} order)return order;
        // "If they are from Paris": the plan has no "if", so its words have to stand in the choice of files.
        foreach(Match m in Regex.Matches(q,@"\b(?:if|unless|as long as|provided(?: that)?|whenever|in case)\b[^,.;!?]+",Loose))
            if(!Regex.IsMatch(m.Value,@"^if (?:you can|possible|that['’]?s|it['’]?s (?:ok|okay|possible|not there)|you (?:want|like|don['’]?t mind)|(?:there|it) (?:is|isn['’]?t|is not|doesn['’]?t|does not)\b.*|needed|necessary)",Loose) && (m.Value.StartsWith("unless",StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(which,@"\b(?:except|unless|not)\b",Loose) || Lost(m.Value[(m.Value.IndexOf(' ')+1)..].Replace("long as ",""),which,"")))return m.Value.Trim();
        // "The open documents", "the same pictures": some of them, although "open" and "same" say nothing elsewhere.
        if(Regex.Match(q,@"\b(?:the|my|all|these|those) (?<w>open|same|new|separate|single) (?:"+kinds+@")\b",Loose) is {Success:true} state && !Words(which).Contains(state.Groups["w"].Value.ToLowerInvariant()))return state.Value;
        // "The good ones", "the duplicates": the only word for which ones.
        if(Regex.Match(q,@"(?<!\b(?:keep|leave|touch|lose) )\b(?:the|my|all|only|just) (?<w>[\p{L}'’-]+) ones?\b",Loose) is {Success:true} good && Lost(good.Groups["w"].Value,which,""))return good.Value;
        if(Regex.Match(q,@"^\W*(?:(?:please|now|just|ok|okay|hey|so|can you|could you|will you|would you) )*(?:put|move|copy|stick|chuck|throw|drop|zip|pack|bundle|rename|gather|collect|get|grab|take|pull) (?:up |together )?(?:(?:all|every one) (?:of )?)?(?:the |my |our )(?<w>[^,.;!?]+?)(?= (?:in|into|onto|on|to|from|out|off|up|together|and|that|which|under|inside|so|with|for)\b|[,.;!?]|$)",Loose) is {Success:true} what && !read && Lost(what.Groups["w"].Value,which,places))return what.Groups["w"].Value.Trim();
        bool leaves=Regex.IsMatch(which,@"\b(?:except|but not|other than|apart from|excluding|besides|without)\b",Loose);
        foreach(var r in said)foreach(Match m in r.Matches(q)){
            string part=m.Value.Trim();
            if(harmless.IsMatch(part) || purpose.IsMatch(part))continue;
            bool out1=Regex.IsMatch(part,@"^(?:except|but not|not the|apart|other than|excluding|besides|unless|leave|keep|don|do not|skip|ignore|without)",Loose);
            // "Leave the PDFs" while only pictures move: nothing of it is in the plan, and nothing of it goes.
            // With the names and texts already read, what is left out is checked entry by entry instead. See Papers.
            if(out1 && read)continue;
            if(out1 && !leaves && KindOnly(part) && !Regex.IsMatch(which,@"\b(?:files?|everything|all|stuff)\b(?! \p{L})",Loose) && !Overlap(part,which))continue;
            if(out1?!leaves || Lost(part.Split(' ',2)[^1],which,""):Lost(part,which,Regex.IsMatch(part,"^(?:with|only)",Loose)?to:places))return part;
        }
        // "All the blurry photos", "photos of Ben", "pictures that I don't like": every word right before and behind the files has to be known to the plan, whatever it is.
        string own=string.Join("|",Words(which).Where(w=>!read && !plain.Contains(w) || Regex.IsMatch(w,"^(?:"+kinds+")$",Loose)).Where(w=>w.Length>2 && w is not ("one" or "ones")).Select(w=>alike.FirstOrDefault(a=>Regex.IsMatch(w,"^(?:"+a+")$",Loose))??Regex.Escape(Stem(w))+@"(?:s|es)?").Distinct());
        if(own!="")foreach(Match m in Regex.Matches(q,@"(?<![\p{L}\d])(?:"+own+@")(?![\p{L}\d]| folders?\b)",Loose)){
            string before=q[..m.Index],after=q[(m.Index+m.Length)..];
            var pre=new List<string>();
            // "These holiday pictures" are the ones in front. The word only says what they are.
            if(!Regex.IsMatch(before,@"\b(?:these|those) (?:[\p{L}'’-]+ ){0,3}$",Loose))
            foreach(string w in Regex.Matches(before[(before.LastIndexOfAny([',','.',';','!','?'])+1)..],@"[\p{L}\d'’-]+").Select(x=>x.Value).Reverse().Take(4)){
                if(Regex.IsMatch(w,@"^(?:all|the|my|these|those|this|that|every|each|any|both|of|our|his|her|their|a|an|and|or|in|from|to|into|with|put|move|copy|get|grab|take|pull|zip|pack|bundle|stick|chuck|throw|drop|give|find|rename|name|sort|group|make|place|pick|save|keep|tidy|clean|organi[sz]e|up|out|some|so|too|many|much|lots|loads|tons|have|has|got|need|want|there|are|is|i|we|other|others|which|only|just|me)$",Loose))break;
                pre.Insert(0,w);
            }
            if(pre.Count>0 && Lost(string.Join(" ",pre),which,places))return string.Join(" ",pre)+" "+m.Value;
            var post=Regex.Match(after,@"^ (?<w>(?!(?:and|then|so|into|onto|to|but|because|or)\b)[\p{L}\d’'-]+\b[^,.;!?]*?)(?=,|[.;!?]|\b(?:and|then|so|into|onto|to|but|because)\b|\b(?:in|inside|under) (?:(?:a|an|one|its|their|the same) )(?:\p{L}+ ){0,2}(?:folder|zip|archive|file|place)\b|\bfor (?:me|us)\b|$)",Loose);
            if(post.Success && purpose.IsMatch(post.Groups["w"].Value.Trim()))continue;
            // "Of Ben and Anna": a second name behind "and".
            if(post.Success && Regex.Match(after[post.Length..],@"^\s*(?:and|or) (?<y>\p{L}+)(?=\s*(?:$|[,.;!?])| (?:in|into|to|on|onto)\b)",Loose) is {Success:true} second && !Regex.IsMatch(second.Groups["y"].Value,@"^(?:then|also|so|that|it|them|open|zip|close|save|copy|move|stop|please)$",Loose) && Lost(second.Groups["y"].Value,which,""))return m.Value+" "+post.Groups["w"].Value.Trim()+" "+second.Value.Trim();
            if(post.Success && Lost(post.Groups["w"].Value,which,Regex.IsMatch(post.Groups["w"].Value,"^(?:in|on|at|with|by)\\b",Loose)?to:places))return m.Value+" "+post.Groups["w"].Value.Trim();
        }
        return null;
    }
    /// <summary>"Except in the title", "only in the last part": a place in a text that a change has to leave alone.</summary>
    internal static string? Places(string goal)=>Regex.Match(Regex.Replace(goal,"[\"“][^\"“”]*[\"”]"," "),@"\b(?:except(?: for| in)?|(?<=\b(?:everywhere|everything|(?:every|all)(?: \p{L}+){1,3}) )but (?:in|the)\b|but not (?:in|on|the)|apart from|other than|besides|only (?:in|on|the (?:first|second|third|last|next)|between|after|before)|(?:leave|keep) (?:the |my )?(?:title|heading|headline|first|last|second)\b)[^,.;!?]*?(?=,|[.;!?]|\b(?:and|then)\b|$)",Loose) is {Success:true} m?m.Value.Trim():null;
    static bool KindOnly(string part)=>Words(part.Split(' ',2)[^1]).All(w=>plain.Contains(w) || Regex.IsMatch(w,"^(?:"+kinds+@"|move|touch|take|include|copy|not|t|for|than|from|alone|zips?)$",Loose));
    static bool Overlap(string part,string which){var w=Words(which).Where(x=>Regex.IsMatch(x,"^(?:"+kinds+")$",Loose)).Select(Stem).ToHashSet();return Words(part).Select(Stem).Any(w.Contains);}

    /// <summary>The one year that a name says, as in "Invoice 2025.pdf".</summary>
    internal static int? Year(string name)=>Regex.Matches(name,@"(?<!\d)(?:19|20)\d\d(?!\d)") is {Count:1} m?int.Parse(m[0].Value,System.Globalization.CultureInfo.InvariantCulture):null;
    /// <summary>The day a file is about: the date in its name, or the one a camera wrote into the picture. Null when neither says one.</summary>
    internal static DateTime? Day(string path){
        var m=Regex.Match(System.IO.Path.GetFileName(path),@"(?<!\d)(?<y>(?:19|20)\d\d)[-_. ]?(?<m>0[1-9]|1[0-2])[-_. ]?(?<d>0[1-9]|[12]\d|3[01])(?!\d)");
        if(m.Success && DateTime.TryParseExact(m.Groups["y"].Value+m.Groups["m"].Value+m.Groups["d"].Value,"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var day))return day;
        if(!Regex.IsMatch(path,@"\.(?:jpe?g|tiff?)$",Loose))return null;
        try{
            // A camera writes "2025:07:14 10:02:11" near the start. A program that changed the picture adds a later one, so the earliest counts.
            using var stream=System.IO.File.OpenRead(path);var head=new byte[65536];int read=stream.ReadAtLeast(head,head.Length,false);
            var days=Regex.Matches(System.Text.Encoding.Latin1.GetString(head,0,read),@"(?<!\d)(?:19|20)\d\d:[01]\d:[0-3]\d (?=[0-2]\d:[0-5]\d:[0-5]\d)").Select(x=>DateTime.TryParseExact(x.Value.Trim(),"yyyy:MM:dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var d)?d:(DateTime?)null).Where(d=>d!=null).ToArray();
            return days.Min();
        }catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){}
        return null;
    }
}
