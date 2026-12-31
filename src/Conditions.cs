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
        "in on at of from to into onto by with for about out off up down over under inside there here where which who whose what as "+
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

    static string Stem(string w)=>w.Length>4 && w.EndsWith("ies",StringComparison.Ordinal)?w[..^3]+"y":w.Length>3 && w.EndsWith('s') && !w.EndsWith("ss",StringComparison.Ordinal)?w[..^1]:w;
    static string[] Words(string text)=>[..Regex.Matches(text.ToLowerInvariant().Replace("'s","").Replace("’s",""),@"[\p{L}\d]+").Select(m=>m.Value)];
    /// <summary>The words of a condition that the plan doesn't know. Known are the plan's own words and the names of the folder and of what is made.</summary>
    static bool Lost(string words,string which,string around){
        var has=Words(which+" "+around).Select(Stem).ToHashSet();
        return Words(words).Any(w=>!plain.Contains(w) && !has.Contains(Stem(w)) && !(w.Length==1 && !char.IsDigit(w[0])));
    }
    /// <summary>
    /// The first condition of the request that the choice of files leaves out, in the person's own words. Null when all of it is in there.
    /// Which is what the plan calls the files, around is what else it says: places and new names.
    /// </summary>
    internal static string? Unmet(string goal,string which,string around=""){
        // What stands in quotation marks or behind "called" is a name.
        string q=Regex.Replace(goal,"[\"“][^\"“”]*[\"”]"," ");
        q=Regex.Replace(q,@"\b(?:called|named|(?:call|name|rename) (?:it|them|these|those|the \p{L}+)(?: to)?|save (?:it|them) as)\b[^,.;!?]{1,60}?(?=,|[.;!?]|\band (?:put|move|copy|open|send|make|then)\b|$)"," ",Loose);
        bool leaves=Regex.IsMatch(which,@"\b(?:except|but not|other than|apart from|excluding|besides|without)\b",Loose);
        foreach(var r in said)foreach(Match m in r.Matches(q)){
            string part=m.Value.Trim();
            if(harmless.IsMatch(part))continue;
            bool out1=Regex.IsMatch(part,@"^(?:except|but not|not the|apart|other than|excluding|besides|unless|leave|keep|don|do not|skip|ignore|without)",Loose);
            // "Leave the PDFs" while only pictures move: nothing of it is in the plan, and nothing of it goes.
            if(out1 && !leaves && KindOnly(part) && !Regex.IsMatch(which,@"\b(?:files?|everything|all|stuff)\b(?! \p{L})",Loose) && !Overlap(part,which))continue;
            if(out1?!leaves || Lost(part.Split(' ',2)[^1],which,""):Lost(part,which,around))return part;
        }
        // "All the blurry photos", "photos of Ben", "pictures that I don't like": what stands right before and behind the files.
        string own=string.Join("|",Words(which).Where(w=>!plain.Contains(w) || Regex.IsMatch(w,"^(?:"+kinds+")$",Loose)).Where(w=>w.Length>2 && w is not ("one" or "ones")).Select(w=>Regex.Escape(Stem(w))+@"(?:s|es)?").Distinct());
        if(own!="")foreach(Match m in Regex.Matches(q,@"(?<![\p{L}\d])(?:"+own+@")(?![\p{L}\d])",Loose)){
            string before=q[..m.Index],after=q[(m.Index+m.Length)..];
            var pre=new List<string>();
            foreach(string w in Regex.Matches(before[(before.LastIndexOfAny([',','.',';','!','?'])+1)..],@"[\p{L}\d'’-]+").Select(x=>x.Value).Reverse().Take(4)){
                if(Regex.IsMatch(w,@"^(?:all|the|my|these|those|this|that|every|each|any|both|of|our|his|her|their|a|an|and|or|in|from|to|into|with|put|move|copy|get|grab|take|pull|zip|pack|bundle|stick|chuck|throw|drop|give|find|rename|name|sort|group|make|place|pick|save|keep|tidy|clean|organi[sz]e|up|out|some|which|only|just|me)$",Loose))break;
                pre.Insert(0,w);
            }
            if(pre.Count>0 && Lost(string.Join(" ",pre),which,around))return string.Join(" ",pre)+" "+m.Value;
            var post=Regex.Match(after,@"^ (?<w>(?:that|which|who|whose|from|of|with|about|in|on|at|by|taken|made|shot|where|showing|for|i|we|you|he|she|they)\b[^,.;!?]*?)(?=,|[.;!?]|\b(?:and|then|so|into|onto|to|but|because)\b|\b(?:in|inside|under) (?:(?:a|an|one|its|their|the same) )(?:\p{L}+ ){0,2}(?:folder|zip|archive|file|place)\b|\bfor (?:me|us)\b|$)",Loose);
            if(post.Success && Lost(post.Groups["w"].Value,which,around))return m.Value+" "+post.Groups["w"].Value.Trim();
        }
        return null;
    }
    /// <summary>"Except in the title", "only in the last part": a place in a text that a change has to leave alone.</summary>
    internal static string? Places(string goal)=>Regex.Match(Regex.Replace(goal,"[\"“][^\"“”]*[\"”]"," "),@"\b(?:except(?: for| in)?|but not (?:in|on|the)|apart from|other than|besides|only (?:in|on|the (?:first|second|third|last|next)|between|after|before)|(?:leave|keep) (?:the |my )?(?:title|heading|headline|first|last|second)\b)[^,.;!?]*?(?=,|[.;!?]|\b(?:and|then)\b|$)",Loose) is {Success:true} m?m.Value.Trim():null;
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
