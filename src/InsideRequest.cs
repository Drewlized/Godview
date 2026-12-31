using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// "Rename my screenshots after what's in them" and "sort these into folders by what's in them". Pure code. Only words that
/// say so are taken: a new name that the person says, or sorting by date or type, belongs to the ordinary file jobs.
/// </summary>
internal static class InsideRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Them=@"(?:them|it|those|these|there|each(?: (?:one|file|picture|photo|image|screen ?shot|document|of them))?|the (?:files?|pictures?|photos?|images?|screen ?shots?|documents?))";
    // What a file holds, in the ways people say it.
    const string Content=
        @"(?:what(?:ever)?(?:['’]?s| is| are) (?:actually |really )?(?:(?:in|inside|on|shown (?:in|on)|written (?:in|on)) "+Them+@"|inside)"+
        @"|what (?:they|it|each(?: one)?)(?:['’](?:re|s)| are| is| shows?| says?| contains?| have| has)(?: (?:actually|really))?(?: (?:about|inside|in (?:them|it)))?"+
        @"|(?:(?:their|its|the) )?(?:actual |real )?(?:contents?|subjects?|topics?|subject matter)(?: (?:of|in) "+Them+@")?)";
    const string Good=@"(?:(?:much |some )?(?:proper|better|good|real|sensible|useful|meaningful|clear(?:er)?|descriptive|nice|understandable) )";
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);

    internal static FileJob? Read(string q,DateTime now)
    {
        var m=M(q,@"^(?:re-?name|name|label|title) (?<set>.+?),? (?:after|by|based on|for|according to|from|to (?:match|fit|say|show)|using|with) "+Content+"$");
        if(!m.Success)m=M(q,@"^give (?<set>.+?) (?:"+Good+@"names?(?: (?:based on|after|by|from|for|that (?:match|fit|say|show)) "+Content+@")?|(?:new )?names? (?:based on|after|by|from|for|that (?:match|fit|say|show)) "+Content+")$");
        if(!m.Success)m=M(q,@"^re-?name (?<set>.+?) (?:properly|sensibly|to something (?:useful|meaningful|sensible|better|clear(?:er)?)|so (?:that )?(?:i|we) (?:can|could) (?:tell|see|know) what (?:they|it|each(?: one)?) (?:is|are)|so (?:that )?the names? makes? sense)$");
        // "This folder" has one name of its own. "The files in this folder" are many.
        if(m.Success)return !M(m.Groups["set"].Value,"^(?:this|the|my|that) (?:folder|directory)$").Success && Set(m.Groups["set"].Value,now) is {} named?new(FileVerb.NameInside){Items=named}:null;
        m=M(q,@"^(?:sort|organi[sz]e|group|file|put|move|separate|split|arrange|tidy(?: up)?|clean up) (?<set>.+?)(?: up)? (?:(?:in|into|to) (?:(?:separate|different|their own|new|the right|sensible|proper|matching) )?(?:sub ?)?folders?,? )?(?:based on|by|after|according to|depending on) "+Content+"$");
        if(!m.Success)m=M(q,@"^(?:sort|organi[sz]e|group) (?<set>.+?)(?: up)? (?:in|into) (?:(?:separate|different|their own|new|the right|sensible|proper|matching) )?(?:sub ?)?folders?$");
        if(m.Success)return !M(m.Groups["set"].Value,"^(?:this|that|it)$").Success && Set(m.Groups["set"].Value,now) is {} sorted?new(FileVerb.SortInside){Items=sorted}:null;
        return Table(q,now)??Sum(q,now);
    }

    // ---- "Make a table from these receipts" and "add up these receipts"
    const string Bill=@"(?:(?:paper|scanned|shopping|expense|store|purchase|paid|unpaid) )?(?:receipts?|invoices?|bills?|expenses?)";
    const string Sheet=@"(?:(?:new|single|simple|little|nice|quick|clean|proper|neat|small|big|excel|calc|libre ?office|expense) )*(?:table|spread ?sheets?|sheet|excel(?: file)?|work ?book)";
    // What GODVIEW fills in, in the ways people say it, and what they ask for on top.
    const string Cols=@"(?:,? (?:with|showing|listing|that (?:has|shows|lists)|including|incl\.?|for) (?<cols>.+))?";
    const string Parts=@"(?:all )?(?:the |their )?(?<cols>(?:(?:and|&|,|the|all|total|totals|amounts?|prices?|costs?|sums?|dates?|names?|shops?|stores?|sellers?|senders?|vendors?|compan(?:y|ies)|data|details|info|information|numbers|figures|important|key)[ ,]*)+?),? (?:from|of|on|in|out of) ";
    static FileJob? Table(string q,DateTime now)
    {
        var m=M(q,$@"^(?:make|create|build|generate|start|prepare|do|write|give|get)(?: me| us)? (?:a|an|one|the) {Sheet} (?:from|of|out of|with|for|using|based on|about) (?:{Parts})?(?<set>.+?){Cols}$");
        if(!m.Success)m=M(q,$@"^(?:put|turn|collect|gather|enter|add|list|extract|type|write|get|pull|make|combine|merge|convert|organi[sz]e|summari[sz]e) (?:{Parts})?(?<set>.+?)(?: up)? (?:in|into|to|on|as) (?:a|an|one|the) {Sheet}{Cols}$");
        // "Make a list" can also be about the names of files, so it needs a word that only fits papers with money.
        if(!m.Success)m=M(q,$@"^(?:make|create|write|give|get)(?: me| us)? (?:a|an|one|the) (?:list|overview|summary) (?:from|of|out of|for|with) (?:{Parts})?(?<set>(?:.* )?{Bill}(?: .*)?|.+? {Bill}.*?){Cols}$");
        if(!m.Success)m=M(q,$@"^(?:extract|pull|collect|read|list) {Parts}(?<set>.+)$");
        if(!m.Success || Papers(m.Groups["set"].Value,now) is not var (set,kind))return null;
        string cols=m.Groups["cols"].Value;
        // "A table of these files" may mean their names and sizes.
        if(kind=="" && !M(m.Groups["set"].Value,@"\bpapers?\b").Success && !M(cols,@"\b(?:totals?|amounts?|prices?|costs?|sums?|dates?)\b").Success)return null;
        return new(FileVerb.TableInside){Items=set,By=kind,Names=Extra(cols)};
    }
    /// <summary>Asked for, and not among what is filled in. It has to be said, or an empty wish looks fulfilled.</summary>
    static string[] Extra(string cols)=>Regex.Split(cols,@",| and | & |\bplus\b",Options).Select(c=>Regex.Replace(c.Trim(),@"^(?:and |the |their |its |a |an |all |each |every |one |column for |columns? |in it )+","",Options).Trim())
        .Where(c=>c!="" && !M(c,@"^(?:(?:total|grand|final|full|invoice|receipt|purchase|due|paid) )?(?:totals?|amounts?|prices?|costs?|sums?|dates?|days?|names?|shops?|stores?|sellers?|senders?|vendors?|suppliers?|merchants?|compan(?:y|ies)|from|who|currenc(?:y|ies)|files?|file names?|data|details|info|information|numbers|figures|important|key|columns?|everything|(?:what|how much) .+|where .+|when .+|me|it|them)(?: (?:names?|columns?|amounts?|at the (?:bottom|end)|below|each|of each|per .+|spent|paid))?$").Success).Take(4).ToArray();
    static FileJob? Sum(string q,DateTime now)
    {
        const string of=@"(?:(?:all )?(?:the )?(?:(?:grand|combined|overall) )?(?:totals?|amounts?|prices?|costs?|sums?) (?:of|on|from|in|for) )";
        var m=M(q,$@"^(?:add up|sum up|total up|total|sum|tally up|tally|count up|calculate|work out|figure out|add together) {of}?(?<set>.+?)(?: (?:up|together|for me))?$");
        if(!m.Success)m=M(q,$@"^add {of}?(?<set>.+?) (?:up|together)$");
        if(!m.Success)m=M(q,$@"^(?:what(?:['’]?s| is| are)|tell me|give me|how much (?:is|are)) {of}(?<set>.+?)(?: (?:in total|altogether|together|all together|combined))?$");
        if(!m.Success)m=M(q,@"^(?:what|how much) (?:do|does|did|are|is) (?<set>.+?) (?:come to|add up to|cost|cost me|total|make|worth|sum up to|amount to)(?: (?:in total|altogether|together|all together|combined))?$");
        if(!m.Success)m=M(q,@"^how much (?:did|have) (?:i|we) (?:spend|spent|pay|paid) (?:on|for|with|in|according to|in total on|altogether on) (?<set>.+?)(?: (?:in total|altogether|together))?$");
        return m.Success && Papers(m.Groups["set"].Value,now) is ({} set,{Length:>0} kind)?new(FileVerb.SumInside){Items=set,By=kind}:null;
    }
    /// <summary>
    /// Selected papers, those in the open folder or in a known place. Kind is "receipt", "invoice" or the like when they were named.
    /// Anything with a condition, such as a month or a shop, is no plain pile and stays with others.
    /// </summary>
    static (FileSet Set,string Kind)? Papers(string words,DateTime now)
    {
        string s=Regex.Replace(words.Trim(),@"^(?:all (?:of )?|each of |every one of )","",Options);
        const string any=@"(?:"+Bill+@"|(?:scanned )?(?:papers?|files?|pdfs?|pdf files?|documents?|scans?|pictures?|photos?|images?))";
        string kind=M(s,@"\b(?<k>receipt|invoice|bill|expense)s?\b").Groups["k"].Value.ToLowerInvariant();
        if(M(s,$@"^(?:(?:these|those|this|that)(?: (?:\d{{1,2}}|two|three|four|five|six|seven|eight|nine|ten))?(?: selected)?(?: {any})?|(?:the |my )?(?:selected|highlighted|marked) {any})$").Success)return (new("selected"),kind);
        var m=M(s,$@"^(?:(?:the|my|our) )?{any} (?:(?:that are|that i have|saved) )?(?:in|inside|from|on) (?:(?<here>here|(?:this|the current|the open) (?:folder|directory|window))|(?:my |the )?(?<p>desktop|downloads?|documents|pictures|one ?drive)(?: folder)?)$");
        // "The PDFs in my downloads" are only the PDFs.
        if(m.Success && kind=="")return ExplorerRequest.Set(Regex.Replace(Regex.Replace(s,"^my ","the ",Options),@"\b(?:scanned )?(?:papers?|scans?)\b","files",Options),now) is {Kind:not "folder"} set?(set with{One=false},""):null;
        if(m.Success)return (m.Groups["here"].Success?new("all"):new("all"){Place=m.Groups["p"].Value.ToLowerInvariant().Replace(" ","") is var p && p=="download"?"downloads":p},kind);
        // "My receipts", with their folder in front.
        return kind!="" && M(s,$@"^(?:(?:the|my|our) )?{Bill}$").Success?(new("all"),kind):null;
    }
    /// <summary>The ordinary ways to say which files, and a whole place such as "my downloads".</summary>
    static FileSet? Set(string words,DateTime now)
    {
        string s=words.Trim();
        if(ExplorerRequest.Condition.IsMatch(s))return null;
        if(M(s,"^(?:all )?(?:of )?(?:these|those|this|the selected) screen ?shots?$").Success)return new("selected");
        // "The files in this folder", "this folder", "everything here".
        if(M(s,@"^(?:(?:all|every(?:thing)?)(?: of)?(?: the)? ?(?:files?|stuff)? ?(?:in|inside|from|on) |(?:the |my |all |all my |all the )?(?:files?|stuff|things) (?:in|inside|from|on) )?(?:this|the current|the open) (?:folder|directory|window)$").Success)return new("all");
        var place=M(s,@"^(?:(?:all|everything|(?:all )?(?:the |my )?(?:files?|stuff|things)) (?:in|inside|from|on) )?(?:my |the )?(?<p>desktop|downloads?|documents|one ?drive)(?: folder)?$");
        if(place.Success)return new("all"){Place=place.Groups["p"].Value.ToLowerInvariant().Replace(" ","") is var p && p=="download"?"downloads":p};
        // Windows saves screenshots in one place, so "my screenshots" needs no open folder.
        if(M(s,@"^(?:(?:all|all of) )?my (?:recent |new |last )?screen ?shots$").Success)return new("all"){Place="screenshots",Kind="picture"};
        if(M(s,@"^my (?:(?<n>\d{1,2}) )?(?:latest|newest|last) (?:(?<n>\d{1,2}|two|three|four|five|six|seven|eight|nine|ten) )?screen ?shots?$") is {Success:true} last)
            return new("all"){Place="screenshots",Kind="picture",Order="newest",Take=last.Groups["n"].Value is ""?1:int.TryParse(last.Groups["n"].Value,out int n)?n:Array.IndexOf(["","","two","three","four","five","six","seven","eight","nine","ten"],last.Groups["n"].Value.ToLowerInvariant())};
        // A folder can't be named or sorted this way, only what is in it.
        return ExplorerRequest.Set(s,now) is {} set && set.Kind!="folder"?set with{One=false}:null;
    }
}
