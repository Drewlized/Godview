using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum FrontApp{Other,Explorer,Excel,Browser,Word,PowerPoint}

/// <summary>Which files are meant: the selected ones, one by name, or all that fit a description.</summary>
internal sealed record FileSet(string Which)
{
    // selected, named, or all. For downloads: newest, it, or any
    internal string Name{get;init;}="";
    internal string Kind{get;init;}="";      // "" is anything, "folder", or a kind from FileRequest
    internal string[] Terms{get;init;}=[];
    internal string Prefix{get;init;}="";
    internal DateTime? From{get;init;}
    internal DateTime? To{get;init;}
    internal long? Over{get;init;}
    internal long? Under{get;init;}
    internal int Year{get;init;}             // all of this year
    internal bool Taken{get;init;}           // "taken in 2025" is about the day of the picture, not of the file
    internal string Order{get;init;}="";     // newest, oldest, largest, smallest, first, last
    internal int Take{get;init;}
    internal int Exactly{get;init;}          // "the three PDFs": another number needs a question
    internal bool One{get;init;}             // "the PDF": more than one match needs a question
    internal bool Just{get;init;}            // "what I just downloaded": an old one needs a question
    internal FileSet? Except{get;init;}
    internal string Place{get;init;}="";     // "" is the folder in front
}
internal enum FileVerb{Sort,View,Select,Deselect,Invert,Count,Create,Move,Copy,Rename,Recycle,Name,Zip,Open,Search,Properties,NameInside,SortInside,Download}
internal sealed record FileJob(FileVerb Verb)
{
    internal FileSet? Items{get;init;}
    internal string[] Names{get;init;}=[];
    internal string By{get;init;}="";        // sort column, view name, or "size" for a count
    internal bool Down{get;init;}
    /// <summary>The path of a folder that was pointed at. Words never set this.</summary>
    internal string? Into{get;init;}
    /// <summary>A known place, "@new:name", "@made" for the folder made a moment ago, or a folder name.</summary>
    internal string Dest{get;init;}="";
    internal string Place{get;init;}="";     // where a new folder goes
    /// <summary>The words leave no doubt that files are meant, whatever is in front.</summary>
    internal bool Sure{get;init;}
    /// <summary>It only looks and answers, so a question is a request.</summary>
    internal bool Asks=>Verb==FileVerb.Count || Verb==FileVerb.Download && By is "where" or "done";
    /// <summary>The destination was called a folder. Otherwise an unknown name belongs to another route.</summary>
    internal bool SureDest{get;init;}
}

/// <summary>Reads requests about files in File Explorer. Pure code: it looks at nothing and changes nothing.</summary>
internal static class ExplorerRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    const string Place=@"(?<place>desktop|downloads|documents|pictures|photos|videos|music|one ?drive)(?: folder)?";
    const string Numbers="one two three four five six seven eight nine ten";
    internal static readonly Regex Condition=new(@"\b(?:if|unless|until|when|whenever|while|after|before|once|as soon as|not yet|tomorrow|tonight|later|don['’]?t|do not|never|instead|every (?:time|day|week|hour))\b|\bin (?:an?|\d+|\w+) (?:seconds?|minutes?|hours?)\b",Options);
    static readonly Regex OnScreen=new(@"\b(?:windows?|screens?|monitors?|displays?|tabs?|left|right|top|bottom|side|corner|middle|cent(?:er|re)|taskbar|clipboard|front|back|bookmarks?|favou?rites|page|site|website|email|cart|list|cell|column|row|sheet|table|word|text)\b",Options);
    static string Key(string place)=>place.ToLowerInvariant().Replace(" ","") switch{"photos"=>"pictures",var p=>p};
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);

    internal static FileJob? Read(string cmd,FrontApp front,DateTime now)
    {
        string q=Regex.Replace(cmd.Trim(),@"\s+"," ").TrimEnd('.','!','?',',').Trim();
        q=Regex.Replace(q,@"^(?:please|just|go ahead and|i (?:want|need) (?:you )?to|let['’]?s|can we) |,? (?:please|for me|now|right now|thanks|thank you)$","",Options);
        if(q.Length is 0 or >240 || q.IndexOfAny(['\n','\r'])>=0)return null;
        bool explorer=M(q,@"\b(?:in|from) (?:the |my )?(?:windows |file )?explorer(?: window)?\b").Success;
        q=Regex.Replace(q,@" (?:in|from) (?:the |my )?(?:windows |file )?explorer(?: window)?$","",Options);
        var job=InsideRequest.Read(q,now)??Create(q,now)??Names(q)??Rename(q,now)??Recycle(q,now)??Zip(q,now)??Carry(q,now)??Sort(q)??View(q)??Select(q,now)??Count(q,now)??Search(q,now)??Properties(q,now);
        if(job==null)return null;
        // A condition or a later time belongs to other routes. A name may have any words in it.
        string outside=q;
        foreach(string name in job.Names.Append(job.Dest.Replace("@new:","")).Append(job.Items?.Name??"").Where(n=>n.Length>0))outside=outside.Replace(name,"",StringComparison.OrdinalIgnoreCase);
        // "After what's in them" is no later time. InsideRequest looks at the rest of its words itself.
        if(job.Verb is not (FileVerb.NameInside or FileVerb.SortInside) && Condition.IsMatch(outside))return null;
        job=job with{Sure=job.Sure || explorer || job.Place!="" || job.Items is {} i && (i.Place!="" || i.Which=="selected" && M(q,@"\b(?:selected|highlighted)\b.*\b(?:files?|folders?)\b|\b(?:files?|folders?)\b.*\bselected\b").Success)};
        // "Sort by date" or "delete this" in a browser or a document is about that app.
        return front==FrontApp.Explorer || job.Sure?job:null;
    }

    static string Clean(string name)=>Regex.Replace(name.Trim().Trim('"','“','”','\'').Trim(),@"\s+"," ");
    // People say lists as "A, B and C". A single folder may have "and" in its name, so only a plural is a list.
    static string[] List(string s)=>Regex.Split(s,@"\s*,\s*(?:and\s+)?|\s+and\s+",Options).Select(Clean).Where(x=>x.Length>0).ToArray();
    static (string Left,string Place) TakePlace(string s)
    {
        var m=M(s,@"(?:^| )(?:(?:that are|which are|saved|located) )?(?:in|on|from|inside|under|to) (?:my |the )?"+Place+"$");
        if(m.Success)return (s[..m.Index].Trim(),Key(m.Groups["place"].Value));
        return (Regex.Replace(s,@"(?:^| )(?:in |inside |from )?(?:here|this folder|the current folder|this window)$","",Options).Trim(),"");
    }

    static FileJob? Create(string q,DateTime now)
    {
        var m=M(q,@"^(?:make|create|add|start|set up)(?: me)? (?:(?:a|an|the|another|one|two|three|four|five|some|\d+) )?(?:new |empty )*(?<many>folders?|sub ?folders?|director(?:y|ies))(?<rest>(?: .*)?)$");
        if(m.Success){
            string rest=m.Groups["rest"].Value.Trim(),place="";
            var named=M(rest,@"^(?<before>.*?)(?:^| )(?:called|named|with the names?|by the names?(?: of)?|and (?:call|name) (?:it|them)|for) (?<name>.+)$");
            if(!named.Success){
                (rest,place)=TakePlace(rest);
                return rest==""?new(FileVerb.Create){Place=place,Sure=true}:null;
            }
            string before=named.Groups["before"].Value.Trim(),name=named.Groups["name"].Value;
            bool literal=M(name,"^[\"“].+[\"”]$").Success;
            string where;(before,where)=TakePlace(before);
            if(before!="")return null;
            if(!literal)(name,place)=TakePlace(name);
            if(where!="")place=where;
            bool plural=M(m.Groups["many"].Value,"(?:s|ies)$").Success;
            // The sentence goes on with something else.
            if(!literal && M(name,@"(?:,| and| then) (?:then )?(?:move|copy|put|open|delete|sort|select|rename|drag|save|send|share)\b|, then\b").Success)return null;
            return new(FileVerb.Create){Names=plural?List(name):[Clean(name)],Place=place,Sure=true};
        }
        // "Make a Taxes folder on my desktop"
        m=M(q,@"^(?:make|create|add) (?:me )?(?:a|an) (?:new )?(?<name>(?!new\b)[^,]{1,60}?) folder(?<rest>(?: .*)?)$");
        if(!m.Success || M(m.Groups["name"].Value,@"\b(?:in|on|for|to|called|named|shared|zip|copy|playlist|list|email|bookmarks?)\b").Success)return null;
        var (left,at)=TakePlace(m.Groups["rest"].Value.Trim());
        return left==""?new(FileVerb.Create){Names=[Clean(m.Groups["name"].Value)],Place=at,Sure=at!=""}:null;
    }
    // "Name them Invoice 1, Invoice 2 and Invoice 3": one name for each, in the order of the folder.
    static FileJob? Names(string q)
    {
        var m=M(q,@"^(?:name|call|rename) (?:them(?: all)?|these(?: files)?|those(?: files)?|the files)(?: to| as)? (?<names>.+)$");
        return m.Success && List(m.Groups["names"].Value) is {Length:>1} names?new(FileVerb.Name){Items=new("selected"),Names=names}:null;
    }
    static FileJob? Zip(string q,DateTime now)
    {
        const string zip=@"(?:zip(?: file| folder| archive)?|compressed (?:file|folder))",name=@"(?:(?:,? (?:and |then )*(?:call|name) (?:it|the zip(?: file)?)| called| named| as) (?<name>.+))?$";
        var m=M(q,@"^(?:put|pack|place|add|turn|make) (?<what>.+?) (?:in|into) (?:a|an|one) (?:new |single )?"+zip+name);
        if(!m.Success)m=M(q,@"^(?:zip|compress)(?: up)? (?<what>.+?)(?: (?:in|into|to) (?:a|one) (?:new |single )?"+zip+")?"+name);
        if(!m.Success || Set(Regex.Replace(m.Groups["what"].Value,"^(?:this|that) folder$","the selected folder",Options),now) is not {} set || M(m.Groups["name"].Value,@"(?:,| and| then) (?:then )?(?:move|copy|put|open|delete|send|email|share|upload)\b").Success)return null;
        return new(FileVerb.Zip){Items=set with{One=false},Names=m.Groups["name"].Success?[Regex.Replace(Clean(m.Groups["name"].Value),@"\.zip$","",Options)]:[]};
    }
    static FileJob? Rename(string q,DateTime now)
    {
        var m=M(q,@"^(?:rename|change the name of) (?<what>.+?) (?:to|as) (?<name>.+)$");
        if(!m.Success)m=M(q,@"^(?:name|call) (?<what>this file) (?<name>.+)$");
        if(!m.Success || M(m.Groups["what"].Value,@"\b(?:folder|tab|sheet|window)\b").Success || Set(m.Groups["what"].Value,now) is not {} set)return null;
        return new(FileVerb.Rename){Items=set with{One=true},Names=[Clean(m.Groups["name"].Value)]};
    }
    static FileJob? Recycle(string q,DateTime now)
    {
        if(M(q,@"\b(?:permanently|forever|empty the|for good)\b").Success)return null;
        var m=M(q,@"^(?:delete|remove|trash|recycle|erase|throw away|throw out|get rid of) (?<what>.+)$");
        if(!m.Success)m=M(q,@"^(?:move|put|send|throw|drag|drop) (?<what>.+?) (?:in|into|to) (?:the |my )?(?:recycle bin|recycling bin|trash|trash can|bin)$");
        return m.Success && Set(m.Groups["what"].Value,now) is {} set?new(FileVerb.Recycle){Items=set}:null;
    }
    static FileJob? Carry(string q,DateTime now)
    {
        var m=M(q,@"^(?<verb>move|transfer|drag|put|drop|copy|duplicate|place|back up) (?<rest>.+)$");
        if(!m.Success)return null;
        string verb=m.Groups["verb"].Value.ToLowerInvariant(),rest=m.Groups["rest"].Value;
        bool copies=verb is "copy" or "duplicate" or "back up";
        if(M(rest,@"^(?<what>.+?) (?:in |into |to )?(?:there|(?:in|into|to|inside) (?:it|that folder|the new folder|that new folder|that one))$") is {Success:true} made && Set(made.Groups["what"].Value,now) is {} into)
            return new(copies?FileVerb.Copy:FileVerb.Move){Items=into,Dest="@made",SureDest=true};
        // The first split whose left side means files. "In" belongs to the files unless the verb is "put".
        string joins=verb is "put" or "drop" or "place"?"over to|into|onto|inside|to|in|on":"over to|into|onto|inside|to";
        foreach(Match at in Regex.Matches(rest,$" (?:{joins}) ",Options)){
            if(Set(rest[..at.Index],now) is not {} set || Destination(rest[(at.Index+at.Length)..]) is not {} dest)continue;
            return new(copies?FileVerb.Copy:FileVerb.Move){Items=set,Dest=dest.Name,SureDest=dest.Sure,Place=dest.Place};
        }
        return null;
    }
    internal static (string Name,bool Sure,string Place)? Destination(string s)
    {
        s=s.Trim();
        var m=M(s,"^(?:my |the )?"+Place+"$");
        if(m.Success)return (Key(m.Groups["place"].Value),true,"");
        if(M(s,"^(?:the )?other (?:window|folder|explorer window)$").Success)return ("@other",true,"");
        if(OnScreen.IsMatch(Regex.Replace(s,"[\"“].*?[\"”]","")))return null;
        m=M(s,@"^(?:a|another) (?:new |separate )?folder (?:called|named|for) (?<name>.+)$");
        if(!m.Success)m=M(s,@"^(?:a|another) new folder (?<name>.+)$");
        if(!m.Success)m=M(s,@"^(?:a|an) (?:new )?(?<name>[^,]{1,60}?) folder(?<tail>(?: (?:in|on) .+)?)$");
        if(m.Success){
            var (name,place)=TakePlace(m.Groups["name"].Value+m.Groups["tail"].Value);
            return name=="" || M(name," (?:in|on) (?:a|the|my) ").Success?null:("@new:"+Clean(name),true,place);
        }
        m=M(s,@"^(?:the |my )?folder (?:called |named )?(?<name>.+)$");
        if(!m.Success)m=M(s,@"^(?:the |my )?(?<name>.{1,80}?) folder(?<tail>(?: (?:in|on) .+)?)$");
        bool sure=m.Success;
        var (plain,at)=TakePlace(sure?m.Groups["name"].Value+m.Groups["tail"].Value:Regex.Replace(s,"^(?:the|my) ","",Options));
        plain=Clean(plain);
        if(plain.Length is 0 or >80 || M(plain,@"\b(?:called|named)\b| (?:and|then) (?:then )?(?:move|copy|put|open|delete|sort|select|rename|close)\b| and (?:the|all|my) .+ (?:in|into|to) |^(?:a|an) ").Success || Condition.IsMatch(plain) && !sure)return null;
        return (plain,sure,at);
    }

    static FileJob? Sort(string q)
    {
        const string what=@"(?:(?:it|them|these|this|everything|(?:(?:the|my|all|this|these|those) )*(?:files?|folders?|items?|view|stuff|documents|downloads)(?: here| in here| in this folder)?) )?";
        var m=M(q,@"^(?:sort|order|arrange|organi[sz]e) "+what+@"by (?:the )?(?<by>file names?|names?|date(?: modified| changed| created)?|(?:last )?modified(?: date)?|creation date|time|age|(?:file )?size|(?:file )?type|kind|extension)(?<dir>.*)$");
        if(m.Success){
            string by=m.Groups["by"].Value.ToLowerInvariant();
            string column=by.Contains("name")?"name":by.Contains("creat") || by.Contains("creation")?"created":by.Contains("size")?"size":by is "file type" or "type" or "kind" or "extension"?"type":"date";
            string dir=WindowsSettings.Words(m.Groups["dir"].Value);
            // The newest and the largest are what people look for first.
            bool down=column is "date" or "created" or "size";
            if(dir!=""){
                if(M(dir,@"^(?:with )?(?:the )?(?:newest|latest|most recent|largest|biggest|z|z to a|descending|high to low|reverse|in reverse|backwards|new to old|big to small)(?: (?:on top|first|at the top|order))*$|^in (?:descending|reverse) order$|^(?:from )?(?:newest to oldest|largest to smallest|biggest to smallest|z to a)$").Success)down=true;
                else if(M(dir,@"^(?:with )?(?:the )?(?:oldest|smallest|a|a to z|ascending|low to high|old to new|small to big|alphabetically)(?: (?:on top|first|at the top|order))*$|^in ascending order$|^(?:from )?(?:oldest to newest|smallest to largest|a to z)$").Success)down=false;
                else return null;
            }
            return new(FileVerb.Sort){By=column,Down=down};
        }
        m=M(q,@"^(?:sort|order|arrange) "+what.TrimEnd('?')+@"?(?<how>alphabetically|newest first|oldest first|largest first|biggest first|smallest first)$");
        if(!m.Success)m=M(q,@"^(?:show|put|list|get)(?: me)?(?: the| my)? (?<how>newest|latest|most recent|oldest|largest|biggest|smallest)(?: files?| ones?| items?)?(?: first| on top| at the top)$");
        if(!m.Success)return null;
        string how=m.Groups["how"].Value.ToLowerInvariant().Split(' ')[0];
        return how switch{"alphabetically"=>new(FileVerb.Sort){By="name"},"newest" or "latest" or "most"=>new(FileVerb.Sort){By="date",Down=true},"oldest"=>new(FileVerb.Sort){By="date"},
            "smallest"=>new(FileVerb.Sort){By="size"},_=>new(FileVerb.Sort){By="size",Down=true}};
    }
    static FileJob? View(string q)
    {
        var m=M(q,@"^(?:show|view|display|switch|change|set)(?: (?:it|them|this|these|everything|the view|the files|the folder|files|this folder|these files))?(?: as| to| in| with)(?: a| the)? (?<by>details?|list|tiles?|content|(?:extra large|large|big|medium|small) (?:icons?|thumbnails?|previews?)|icons|thumbnails)(?: view| mode)?$");
        if(!m.Success)m=M(q,@"^(?<by>details|list|tiles|content|(?:extra large|large|medium|small) icons) view$");
        if(!m.Success)return null;
        string by=m.Groups["by"].Value.ToLowerInvariant();
        return new(FileVerb.View){By=by.StartsWith("detail")?"details":by.StartsWith("tile")?"tiles":by is "list" or "content"?by:
            by.StartsWith("extra")?"extra large icons":by.StartsWith("small")?"small icons":by.StartsWith("medium")?"medium icons":"large icons"};
    }
    static FileJob? Select(string q,DateTime now)
    {
        if(M(q,@"^(?:invert|reverse|flip) (?:the |my )?selection$|^select (?:the others|everything else|the other files)(?: instead)?$").Success)return new(FileVerb.Invert);
        if(M(q,@"^(?:select (?:none|nothing)|(?:deselect|unselect|clear)(?: (?:everything|all|all (?:the )?files|the selection|all of them|these|them))?)$").Success)
            return M(q,"^clear$").Success?null:new(FileVerb.Deselect);
        var m=M(q,@"^(?:(?<not>deselect|unselect)|select|highlight|mark) (?<what>.+)$");
        // "Select all" is a key press, and it works in every app.
        if(!m.Success || M(m.Groups["what"].Value,"^(?:all|it|this|them|these|those)$").Success || Set(m.Groups["what"].Value,now) is not {Which:not "selected"} set)return null;
        return new(m.Groups["not"].Success?FileVerb.Deselect:FileVerb.Select){Items=set};
    }
    // With a folder in front, "search for pancakes" is about that folder. Naming the web, an app or a kind of file is not.
    static FileJob? Search(string q,DateTime now)
    {
        const string here=@"(?:this|the|that|the current|the open) folder|here|in here|this window";
        var m=M(q,$@"^(?:do a )?(?:search|look)(?: (?:in |inside |through )?(?<here>{here}))? for (?<what>.+)$");
        if(!m.Success && !(m=M(q,$@"^(?:search|look|find)(?: for)? (?<what>.+?) (?:(?:in|inside) (?<here>{here})|(?<here>here))$")).Success)return null;
        string what=m.Groups["what"].Value.Trim(),place=m.Groups["here"].Value;
        if(M(what,$@"^(?<what>.+?) (?:(?:in|inside) (?<here>{here})|(?<here>here))$") is {Success:true} end){what=end.Groups["what"].Value;place=end.Groups["here"].Value;}
        // "Here" and "anything with" are about the window in front. Only the words folder and file mean a folder from anywhere.
        bool plain=place=="",sure=place.EndsWith("folder",StringComparison.OrdinalIgnoreCase);
        bool quoted=M(what,"^[\"“][^\"“”]+[\"”]$").Success;
        var named=M(what,@"^(?:(?:the|a|an|any|all(?: the)?|my|some) )?(?:(?<file>files?|folders?)|items?|anything|everything|something)(?: (?:that (?:is|are) )?(?:called|named|with)| (?:that )?(?:contain(?:s|ing)?|ha(?:s|ve))) (?:the (?:word|name) )?(?<what>.+)$");
        if(named.Success){what=named.Groups["what"].Value;plain=false;sure|=named.Groups["file"].Success;}
        if(!quoted && plain){
            if(M(what,@"\b(?:online|google|bing|youtube|wikipedia|amazon|reddit|ebay|netflix|spotify|(?:the|this) (?:web|internet|net|page|site|website|store|screen)|\w+\.(?:com|org|net|io))\b|\b(?:on|in|with|using) (?:the |my )?(?:chrome|edge|firefox|browser|settings|start menu|pc|computer|laptop|c drive|app store|microsoft store|maps|gmail|email|inbox|outlook)$|^(?:how|what|why|who|when|where|which|is|are|can|does|do)\b|\b(?:tomorrow|tonight|later)$|\b(?:near me|weather|flights?|news|price of)\b|\bapp$|^(?:the )?(?:settings|control panel|task manager)$").Success)return null;
            // "The PDF I saved yesterday" describes a file, and GODVIEW's own file search understands that.
            if(FileRequest.Read(q,false,now)!=null)return null;
        }
        if(!quoted && (TakePlace(what).Place!="" || M(what,@"^(?:this|that|it|them|him|her|these|those|something|anything)$|(?:,| and| then) (?:then )?(?:move|copy|put|open|delete|sort|select|rename|drag|save|send|share|play|show|tell|read)\b|, then\b").Success))return null;
        what=Clean(what);
        return what.Length is 0 or >120 || what.Any(char.IsControl)?null:new(FileVerb.Search){Names=[what],Sure=sure};
    }
    static FileJob? Properties(string q,DateTime now)
    {
        const string show="(?:open(?: up)?|show(?: me)?|see|view|bring up|pull up|get|check|display)";
        var m=M(q,$@"^{show} (?:the )?properties(?: (?:of|for|on) (?<what>.+))?$");
        if(!m.Success)m=M(q,$@"^{show} (?<what>.+?)(?:['’]s?)? properties$");
        if(!m.Success)return null;
        string what=m.Groups["what"].Value.Trim();
        // Speech often drops the mark: "this folders properties".
        if(M(what,"^(?:this|the|that) (?:folder|file)s$").Success)what=what[..^1];
        if(what=="" || M(what,"^(?:the|its?|this|that)$").Success)return new(FileVerb.Properties);
        if(M(what,"^(?:this|the|the current|the open|that) folder$").Success)return new(FileVerb.Properties){By="folder",Sure=true};
        if(M(what,"^(?:the|that) (?:selected )?(?:file|item)$").Success)what="this file";
        return Set(what,now) is {} set?new(FileVerb.Properties){Items=set with{One=true}}:null;
    }
    static FileJob? Count(string q,DateTime now)
    {
        if(M(q,@"^(?:what|which)(?: files?| items?| folders?)?(?: is|['’]s| are| have i| did i| do i have) (?:currently )?select(?:ed)?(?: right now)?$|^what do i have selected$").Success)return new(FileVerb.Count){Items=new("selected")};
        var m=M(q,@"^how (?:big|large)(?: is| are) (?<what>.+)$|^what(?: is|['’]s) the (?:total )?size of (?<what>.+)$");
        if(m.Success)return Set(m.Groups["what"].Value,now) is {} sized?new(FileVerb.Count){Items=sized,By="size"}:null;
        m=M(q,@"^(?:how many|count(?: the| all| all the)?) (?<what>.+?)(?: are| is| do i have| have i got| did i)?(?: there)?(?<sel> selected| select)?(?<tail> (?:in|on) .+| here)?$");
        if(!m.Success)return null;
        string what=m.Groups["what"].Value;
        if(m.Groups["sel"].Success)return M(what,@"^(?:\w+ )?(?:files?|folders?|items?|things)$").Success?new(FileVerb.Count){Items=new("selected")}:null;
        return Set("all "+Regex.Replace(what,"^(?:the|all) ","",Options)+m.Groups["tail"].Value,now) is {} set?new(FileVerb.Count){Items=set}:null;
    }

    /// <summary>Reads what comes after the verb. Null when it does not clearly mean files.</summary>
    internal static FileSet? Set(string raw,DateTime now)
    {
        raw=raw.Trim();
        var m=M(raw,@"^(?:the )?(?:file|folder|item)s? (?:called|named) (?<name>.+)$");
        if(!m.Success)m=M(raw,"^[\"“](?<name>[^\"“”]+)[\"”]$");
        if(m.Success){var (name,at)=TakePlace(m.Groups["name"].Value);return Clean(name)==""?null:new("named"){Name=Clean(name),Place=at,One=true};}
        var (bare,where)=TakePlace(raw);
        FileSet? except=null;
        // First, because "all PDFs except a.pdf" also ends like a file name.
        if(M(bare,@"^(?<all>.+?),? (?:except|but not|but|minus|save|other than|apart from|excluding|besides)(?: for)? (?<out>.+)$") is {Success:true} split){
            except=Set(split.Groups["out"].Value,now);
            if(except==null)return null;
            except=except with{One=false};bare=split.Groups["all"].Value;
        }
        if(M(bare,@"^(?:the )?(?<name>[^\\/:*?""<>|]{1,120}\.(?<ext>[a-z0-9]{2,5}))$") is {Success:true} file && (FileRequest.CanOpen("x."+file.Groups["ext"].Value) || M(file.Groups["ext"].Value,"^(?:exe|msi|lnk|html?|json|xml|js|py|cs|log|ini|iso|psd|ai|svg)$").Success))
            return new("named"){Name=Clean(file.Groups["name"].Value),Place=where,One=true};

        string s=WindowsSettings.Words(bare);
        if(Regex.IsMatch(s,@"\b(?:not|dont|without|never|or|if|unless|until|when|later|tomorrow|link|links|button|buttons|tab|tabs|window|windows|text|word|words|sentence|paragraph|page|pages|email|emails|message|messages)\b") &&
            !Regex.IsMatch(s,@"\btext (?:files?|documents?)\b|\bword (?:documents?|docs?|files?)\b"))return null;
        string kinds=string.Join("|",FileRequest.Kinds.Select(k=>k.Words));
        if(Regex.IsMatch(s,$@"^(?:these|this|those|that|them|it|(?:(?:all|both)(?: of)? )?(?:(?:the|my|these|those|this|that) )?(?:currently )?(?:selected|highlighted|marked)(?: (?:files?|folders?|items?|ones?|stuff|things?|{kinds}))?|(?:all (?:of )?)?(?:these|this|those|that)(?: \d+| two| three)? (?:files?|folders?|items?|ones?|{kinds})|all of (?:these|those|them)|(?:(?:the|my|this|current) )*selection|(?:(?:the|all the) )?(?:files?|folders?|items?|ones?|things?|what)(?: that)? (?:i )?(?:have |ive |are |is )?(?:selected|highlighted)|what i (?:have )?selected)$"))
            return new("selected"){Except=except,Place=""};

        string r=" "+s+" ";
        DateTime? from=null,to=null;long? over=null,under=null;string order="",prefix="";int take=0;
        var terms=new List<string>();
        const string count=@"(?<n>\d{1,3}|an?|one|two|three|four|five|six|seven|eight|nine|ten)";
        int Number(string n)=>int.TryParse(n,out int i)?i:n is "a" or "an"?1:Array.IndexOf(Numbers.Split(' '),n)+1;
        r=Regex.Replace(r,@" (?:(?:that|which) (?:are|is) )?(?:over|larger than|bigger than|greater than|more than|above|(?<u>under|smaller than|less than|below)) (?<n>\d{1,5}) ?(?<unit>kb|kilobytes?|mb|megs?|megabytes?|gb|gigs?|gigabytes?)(?= )",x=>{
            long size=long.Parse(x.Groups["n"].Value,CultureInfo.InvariantCulture)*(x.Groups["unit"].Value[0] switch{'k'=>1L<<10,'m'=>1L<<20,_=>1L<<30});
            if(x.Groups["u"].Success)under=size;else over=size;
            return "";});
        r=Regex.Replace(r,@" (?:(?:that|which) (?:are|is) )?(?<how>older|newer) than "+count+@" (?<unit>days?|weeks?|months?|years?)(?= )",x=>{
            int n=Number(x.Groups["n"].Value);
            var limit=x.Groups["unit"].Value[0] switch{'d'=>now.AddDays(-n),'w'=>now.AddDays(-7*n),'m'=>now.AddMonths(-n),_=>now.AddYears(-Math.Min(n,100))};
            if(x.Groups["how"].Value=="older")to=limit;else{from=limit;to=DateTime.MaxValue;}
            return "";});
        r=Regex.Replace(r,@" (?:(?:that|which) )?(?:start|starts|starting|begin|begins|beginning) with (?<x>[^ ]+(?: [^ ]+){0,3})(?= )",x=>{prefix=x.Groups["x"].Value;return "";});
        r=Regex.Replace(r,@" (?:(?:that|which) )?(?:contain|contains|containing|have|has|with|say|says|include|including) (?:the word |the name )?(?<x>(?!the )[^ ]+(?: [^ ]+){0,3}?)(?: (?:in|on) (?:the |their |its )?(?:file ?)?(?:names?|titles?))?(?= $)",x=>{terms.AddRange(x.Groups["x"].Value.Split(' '));return "";});
        r=Regex.Replace(r,@" (?:(?<a>\d{1,3}|one|two|three|four|five|six|seven|eight|nine|ten) )?(?<o>newest|latest|most recent|oldest|largest|biggest|smallest|first|last)(?: (?<b>\d{1,3}|one|two|three|four|five|six|seven|eight|nine|ten))?(?= (?!week|month|year|night|monday|tuesday|wednesday|thursday|friday|saturday|sunday|few|couple|\d))",x=>{
            if(order!="")return x.Value;
            order=x.Groups["o"].Value switch{"latest" or "most recent"=>"newest","biggest"=>"largest",var o=>o};
            string n=x.Groups["a"].Success?x.Groups["a"].Value:x.Groups["b"].Value;
            take=n==""?0:Number(n);
            return "";});
        int exactly=0;
        if(order=="")r=Regex.Replace(r,@"^ (?:(?:all|the|my|all the|all my) )?(?<n>[2-9]|\d{2,3}|two|three|four|five|six|seven|eight|nine|ten) (?=[^ ].*s )",x=>{exactly=Number(x.Groups["n"].Value);return " ";});
        bool taken=Regex.IsMatch(r," (?:taken|shot)(?: (?:in|on|from|during|since|before|after|between|last|this|yesterday|today) )");
        if(taken)r=Regex.Replace(r," (?:(?:that|which) )?(?:(?:i|we|were|was|are|is|have been|have|has been) )*(?:taken|shot)(?= )","");
        int year=0;
        if(from==null && to==null){
            // Without a verb such as "changed", dates mean the last change.
            r=Regex.Replace(r,@" (?:(?:that|which) )?(?:(?:i|were|was|are|is|have been|got) )*(?:changed|modified|edited|saved|downloaded|created|made|added|updated|dated)(?= )","");
            var time=FileRequest.Time(ref r,now);
            (from,to)=(time.From,time.To);
            // "From 2025" is a whole year. "Taxes 2025" is a name.
            if(from==null && to==null)r=Regex.Replace(r,@" (?:in|from|of|during) (?:the year )?(?<y>(?:19|20)\d\d)(?= )",x=>{year=int.Parse(x.Groups["y"].Value,CultureInfo.InvariantCulture);from=new(year,1,1);to=new(year+1,1,1);return "";});
        }
        else if(to==DateTime.MaxValue)to=null;
        if(Regex.IsMatch(r," (?:before|after|between|since|older|newer|larger|smaller|bigger) "))return null;
        bool all=Regex.IsMatch(r," (?:all|every|each|both|any) ") || Regex.IsMatch(r," (?:everything|anything|stuff) ");
        string kind="";bool known=Regex.IsMatch(r," (?:everything|anything|stuff|items?|things?|files?) "),plural=known && !Regex.IsMatch(r," (?:item|thing|file) ");
        if(Regex.Match(r," (?:sub)?folders?(?= )") is {Success:true} folder){kind="folder";known=true;plural=folder.Value.EndsWith('s');r=r.Remove(folder.Index,folder.Length);}
        else{
            var best=FileRequest.Kinds.Where(k=>k.Kind!="file").Select(k=>(k.Kind,Match:Regex.Match(r," (?:"+k.Words+")(?= )"))).Where(k=>k.Match.Success).OrderBy(k=>k.Match.Index).ThenByDescending(k=>k.Match.Length).FirstOrDefault();
            if(best.Kind!=null){kind=best.Kind;known=true;plural=best.Match.Value.EndsWith('s');r=r.Remove(best.Match.Index,best.Match.Length);}
            else if(Regex.Match(r," screen ?shots?(?= )") is {Success:true} shot){kind="picture";known=true;plural=shot.Value.EndsWith('s');terms.Add("screenshot");r=r.Remove(shot.Index,shot.Length);}
        }
        if(!known)return null;
        r=Regex.Replace(r," (?:everything|anything|stuff|items?|things?|files?)(?= )","");
        terms.AddRange(r.Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>!Regex.IsMatch(w,"^(?:the|a|an|my|all|every|each|both|any|of|and|that|which|are|is|was|were|from|in|on|here|there|this|these|those|i|for|about|with|one|ones|have|has|just|other|named|called|only)$")));
        // "The photos and the PDFs to Papers and the rest": a second kind or a second place, not a part of a name.
        if(terms.Any(t=>t is "to" or "into" or "rest" || FileRequest.Kinds.Any(k=>k.Kind!="file" && Regex.IsMatch(t,"^(?:"+k.Words+")$") && t.EndsWith('s'))))return null;
        if(terms.Count>4 || Regex.IsMatch(s,@"\b(?:called|named)\b") && terms.Count==0)return null;
        if(take==0 && order!="")take=plural && order is not ("first" or "last")?0:1;
        // "The newest files" has no number, so it can't be carried out as said.
        if(order!="" && take==0)return null;
        return new("all"){Kind=kind,Terms=terms.Distinct().ToArray(),Prefix=prefix,From=from,To=to,Taken=taken,Year=year,Over=over,Under=under,Order=order,Take=take,Exactly=exactly,One=!plural && !all && take==0,Except=except,Place=where};
    }

    /// <summary>Why a name can't be used, or null. A name comes from speech, so it is checked like any other input.</summary>
    internal static string? BadName(string name)
    {
        if(name.Length is 0 or >120 || name!=name.Trim() || name.EndsWith('.') || name.IndexOfAny(['\\','/',':','*','?','"','<','>','|'])>=0 || name.Any(char.IsControl) ||
            name.Any(c=>CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.Format) || Regex.IsMatch(name,@"\.\{[^{}]*\}$") || Regex.IsMatch(name,@"^(?:con|prn|aux|nul|com\d|lpt\d)(?:\.|$)",Options))
            return "Windows can’t use that as a name. Names can’t contain \\ / : * ? \" < > or |.";
        return null;
    }
}
