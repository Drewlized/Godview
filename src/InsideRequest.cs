using System;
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
        return m.Success && !M(m.Groups["set"].Value,"^(?:this|that|it)$").Success && Set(m.Groups["set"].Value,now) is {} sorted?new(FileVerb.SortInside){Items=sorted}:null;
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
