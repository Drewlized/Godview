using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Reads requests about what was downloaded last. Pure code: it looks at no file.</summary>
internal static class DownloadRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);
    static readonly string kinds=string.Join("|",FileRequest.Kinds.Where(k=>k.Kind!="file").Select(k=>k.Words))+"|programs?|apps?|applications?|installers?|setup(?: file)?|games?";
    const string Newest="(?:very )?(?:last|latest|newest|most recent)";
    const string Just=@"(?:(?:just|last|recently|most recently|only just|finally) )";
    const string Ago=@"(?: (?:just now|right now|a (?:second|sec|moment|minute|little while) ago|a (?:few|couple of|couple) (?:seconds|minutes|moments) ago|last|earlier just now))";
    const string Who=@"(?:i|we|you|chrome|edge|firefox|the browser|my browser)(?:['’]?ve| have|['’]?d| had)?";
    const string Got=@"(?:downloaded|download|got|saved|grabbed)(?: (?:from|off) (?:the (?:internet|web|site|website)|online|chrome|edge|my email|an email|the email))?";
    // Up to three words of its name or subject, and what kind of thing it is.
    static readonly string thing=@"(?<words>(?:(?!(?:"+kinds+@"|files?|things?|ones?|stuff|items?|downloads?|downloaded|i|we|you|that|which|not|or|and|to|on|in|of|from|for|with|link|links|tab|page|window|button|folder|version)\b)[\p{L}\p{N}.'’-]+ ){0,3})(?:(?<kind>"+kinds+@")|files?|things?|ones?|stuff|items?|downloads?)";
    static readonly string subject=@"(?<subject>"+
        // "the PDF I just downloaded", "that thing I downloaded a minute ago"
        @"(?:the |that |this |my )?(?:(?:very )?(?:last|latest|newest|new) )?"+thing+@"(?: that| which)? "+Who+" (?:(?<just>"+Just+Got+@")(?:"+Ago+@")?|"+Got+@"(?<just>"+Ago+@"))"+
        // "what I just downloaded"
        @"|what(?:ever)?(?: file| thing)? "+Who+" (?:(?<just>"+Just+")"+Got+@"(?:"+Ago+@")?|(?<just>downloaded)(?:"+Ago+@")?)"+
        // "the last file I downloaded", "the file I downloaded": no other word says which one
        @"|(?:the |my |that )?"+Newest+" "+thing+@"(?: that)? "+Who+" "+Got+
        @"|(?:the|that|my) (?:files?|things?|ones?|stuff)(?: that)? "+Who+" downloaded"+
        // "the file that just finished downloading"
        @"|(?:the |that |my )?"+thing+@"(?: that| which)?(?: (?:has|was))? (?<just>just|only just|recently)(?: been)? (?:finished downloading|(?:finished )?downloaded|came in|came down)"+
        // "my last download", "the newest downloaded PDF", "the newest thing in my downloads"
        @"|(?:the |my |that |this )?"+Newest+@" (?:(?<kind>"+kinds+@") )?download"+
        @"|(?:the |my |that |this )?(?:"+Newest+@" )?downloaded "+thing+
        @"|(?:the |my |that |this )?"+Newest+" (?:"+thing+@")?(?: that(?:['’]s| is))? ?(?:in|from|inside) (?:my |the )?downloads?(?: folder)?"+
        // "that download", "the zoom download"
        @"|(?:the|my|that|this) (?:(?<kind>"+kinds+@") )?download)";
    const string It=@"(?<it>it|that|this|that one|this one|(?:the|that|this) (?:file|thing|one|download)|(?:the|that|this) (?<itkind>zip(?: ?file| folder)?|archive|pdf|video|picture|photo|song|document|installer|program))";
    static readonly string any="(?:"+subject+"|"+It+")";
    static readonly string which="(?:"+subject+@"|(?<any>(?:my |the |a |any )?(?:downloads?|download running)))";
    // The rest of the sentence would be another task, or a later time.
    static readonly Regex other=new(@"\b(?:if|unless|until|when|whenever|while|after|before|once|as soon as|tomorrow|tonight|later|don['’]?t|do not|didn['’]?t|never|instead|yesterday|last (?:week|month|year|night)|every)\b",Options);
    static readonly Regex bin=new(@"\b(?:trash(?: ?can)?|(?:re-?cycl\w*|garbage|rubbish|waste|dust) ?(?:bin|basket|can)?|(?:the|my) bin|bin)$",Options);
    static readonly Regex split=new(@"(?:,? and then|,? then|,? and|,) (?=(?:open|show|put|move|copy|unzip|extract|unpack|drag|send|play|tell me where)\b)",Options);
    const string Lead=@"^(?:(?:hey|ok|okay|so|um+|uh+|well|please|just|now|alright|godview|(?:can|could|would|will) you|can we|go ahead and|let['’]?s|i (?:want|need|would like|['’]?d like) (?:you )?to|help me|quickly|kindly)[, ]+)*";
    const string Tail=@"(?:,? (?:please|for me|thanks|thank you|now|right now|real quick|quickly|if you can|would you|will you|again|man|bro))+$";

    /// <summary>The jobs, or null when the words are about something else. Talked: the last answer was about a download.</summary>
    internal static FileJob[]? Read(string cmd,bool talked,FrontApp front)
    {
        string q=Regex.Replace(cmd.Trim(),@"\s+"," ").TrimEnd('.','!','?',',',' ');
        if(q.Length is <5 or >200 || q.IndexOfAny(['"','“','”','\n'])>=0)return null;
        q=Regex.Replace(Regex.Replace(q,Tail,"",Options),Lead,"",Options);
        var parts=split.Split(q);
        if(parts.Length>3)return null;
        var jobs=new List<FileJob>();
        foreach(string part in parts){
            // After the first part, "it" is what that part was about.
            if(One(part.Trim(),talked || jobs.Count>0,jobs.Count>0?FrontApp.Other:front) is not {} job)return null;
            jobs.Add(job);
        }
        return jobs.ToArray();
    }
    static FileJob? One(string q,bool talked,FrontApp front)
    {
        FileJob Job(string by,Match m,string dest="")
        {
            bool it=m.Groups["it"].Success;
            string kind=KindOf(it?m.Groups["itkind"].Value:m.Groups["kind"].Value);
            string[] words=FileRequest.Fold(m.Groups["words"].Value).Split(' ',StringSplitOptions.RemoveEmptyEntries).Where(w=>!Regex.IsMatch(w,"^(?:the|a|an|my|our|this|that|new|big|little|other|last|latest|newest|recent)$")).ToArray();
            return new(FileVerb.Download){By=by,Sure=true,Dest=dest,SureDest=true,Items=new(it?"it":m.Groups["any"].Success?"any":"newest"){Kind=kind,Terms=words,Just=m.Groups["just"].Success}};
        }
        // "This" is the thing in front or under the mouse, unless the talk is of a download.
        static bool Here(Match m)=>m.Groups["it"].Value.StartsWith("this",StringComparison.OrdinalIgnoreCase);
        // Without a download in the last answer, "open it" and "where is it" mean something else on the screen.
        FileJob? Known(string by,Match m,bool alone=false)=>!m.Success || m.Groups["it"].Success && !talked && (!alone || Here(m))?null:Job(by,m);
        if(other.IsMatch(Regex.Replace(q,@"(?:called|named|folder) .+$","",Options)))return null;

        // --- Unzip
        var m=M(q,@"^(?:unzip|extract|unpack|uncompress|decompress|un-zip)(?: up)? "+any+@"(?: (?:here|there|for me))?(?: (?:to|in|into|onto|on) (?<dest>.+))?$");
        if(m.Success){
            bool unzip=M(q,"^un").Success;
            // "Extract this" can be about text or a picture. "The zip" can't.
            if(m.Groups["it"].Success && !talked && !unzip && !m.Groups["itkind"].Value.StartsWith("zip",StringComparison.OrdinalIgnoreCase) && !m.Groups["itkind"].Value.StartsWith("archive",StringComparison.OrdinalIgnoreCase))return null;
            if(!m.Groups["dest"].Success)return Job("unzip",m);
            return ExplorerRequest.Destination(m.Groups["dest"].Value) is {Place:""} to?Job("unzip",m,to.Name):null;
        }
        // --- Is it finished?
        const string state=@"(?:done|finished|complete|completed|ready|through|there|still (?:going|running|downloading|loading)|downloading|downloaded|in yet)",yet=@"(?: (?:downloading|downloaded|loading))?(?: (?:yet|already|now|or not|or what))*";
        m=M(q,"^(?:is|are|has|have) (?:"+which+"|"+It+") (?:(?:all|completely|fully|finally|actually|been) )*"+state+yet+"$");
        if(!m.Success)m=M(q,"^(?:did|does|has|have|is) (?:"+which+"|"+It+") (?:(?:already|finally|ever|actually) )*(?:finish(?:ed)?|complete|go through|work|come through|download)"+yet+"$");
        if(!m.Success)m=M(q,"^(?:how(?:['’]?s| is| are)) (?:"+which+"|"+It+") (?:going|doing|coming(?: along)?|looking)$|^how (?:far(?: along)?|close) (?:is|are) (?:"+which+"|"+It+")$|^(?:what(?:['’]?s| is) the (?:status|progress) (?:of|on)|check(?: on)?) "+which+"$|^how much (?:is )?(?:left|longer)(?: (?:of|on|for|in)) "+which+"$");
        if(!m.Success && M(q,@"^(?:is|are) (?<any>(?:anything|something|any files?|my files?|a file|a download))(?: still)? (?:downloading|running)$|^(?:am i|are we)(?<any>)(?: still)? downloading (?:anything|something)$") is {Success:true} some)m=some;
        if(m.Success){
            // "Is it done" and "did it work" can be about anything. "Is it downloaded" can't.
            if(m.Groups["it"].Success && !talked && !M(q,@"\b(?:downloading|downloaded|download)\b").Success && !M(q,"^(?:is|has|did) (?:it|that) (?:all )?(?:done|finish(?:ed)?)(?: yet)?$").Success)return null;
            return Job("done",m);
        }
        // --- Where is it?
        const string went=@"(?: (?:go(?: to)?|went|end up|ended up|land|get (?:saved|put|stored|downloaded)(?: to)?|got (?:saved|put)|save(?: to)?|saved(?: to)?|stored|download(?:ed)? to|now|located|at))?";
        m=M(q,"^where(?:['’]?s|['’]?d| is| are| did| has| was| were| does)? "+any+went+"$");
        if(!m.Success)m=M(q,"^where (?:did|has|does) (?:it|you|chrome|edge|firefox|the browser|my browser|the computer|windows) (?:put|save|saved|store|download|place) "+any+"(?: to)?$");
        if(!m.Success)m=M(q,"^where (?<any>my|the)? ?(?:do|did|are) (?:my )?downloads? (?:go|end up|land|saved)$");
        if(!m.Success)m=M(q,"^(?:show|tell)(?: me)? where "+any+went+"$|^(?:show|tell)(?: me)? where (?:you|chrome|edge|the browser) (?:put|saved) "+any+"$");
        if(m.Success){
            // "Where did it go" is answered only when something was downloaded a moment ago.
            bool gone=M(q,"^where (?:did|['’]?d) (?:it|that|the file|that file) (?:go|end up|get saved|save|download)|^(?:show|tell)(?: me)? where (?:it|that|the file|that file) (?:went|ended up|got saved|landed)$").Success || M(q,@"\b(?:save|saved|download(?:ed)?|put)\b").Success;
            return Known(M(q,"^show").Success?"show":"where",m,gone);
        }
        // --- Show it in its folder
        m=M(q,"^(?:show|reveal|find|locate|bring up|pull up)(?: me)? "+any+"(?: in (?:the |its |that )?(?:folder|file explorer|explorer|downloads(?: folder)?))$|^(?:open|show(?: me)?|go to|take me to) (?:the |its |that )?(?:folder|place|location) (?:(?:where |that |with |of |for )?"+any+"(?:['’]?s| is| went| landed)?(?: in)?)$|^take me to "+any+"$|^(?:find|locate|look for|show(?: me)?|reveal|get me) "+any+"$");
        if(m.Success)return Known("show",m);
        // --- Put it somewhere. In File Explorer, "it" is what is selected there.
        m=M(q,"^(?<verb>put|move|copy|drag|drop|send|throw|place|stick|toss|transfer|save|shove) "+any+@"(?: over)? (?<dest>(?:on|onto|in|into|to|inside) .+)$");
        if(m.Success){
            if(m.Groups["it"].Success && !talked && (front==FrontApp.Explorer || Here(m)))return null;
            // In Word, Excel and PowerPoint "save it" is the document that is open there.
            if(m.Groups["it"].Success && front is FrontApp.Word or FrontApp.Excel or FrontApp.PowerPoint && M(m.Groups["verb"].Value,"^save$").Success)return null;
            string to=Regex.Replace(m.Groups["dest"].Value,"^(?:onto|on|into|inside|in|to) ","",Options);
            // That is deleting. A folder with such a name would only hide the file.
            if(bin.IsMatch(to) || ExplorerRequest.Destination(to) is not {} dest)return null;
            // "Put it in Notes" is a folder only when a folder is meant, or when a download was named.
            if(!dest.Sure && m.Groups["it"].Success && !talked)return null;
            return Job(m.Groups["verb"].Value.Equals("copy",StringComparison.OrdinalIgnoreCase)?"copy":"move",m,dest.Name) with{SureDest=dest.Sure,Place=dest.Place};
        }
        // --- Open it
        m=M(q,"^(?:open(?: up)?|launch|run|start|play|view|watch|read|use|install|execute|pull up|bring up|look at|let me see|see) "+any+"(?: up)?$");
        return Known("open",m);
    }
    /// <summary>A kind from FileRequest, "program", or "".</summary>
    static string KindOf(string said)
    {
        if(said=="")return "";
        if(M(said,"^(?:program|app|application|installer|setup|game)").Success)return "program";
        if(M(said,"^zip|^archive").Success)return "zip file";
        return FileRequest.Kinds.Where(k=>k.Kind!="file" && M(said,"^(?:"+k.Words+")$").Success).Select(k=>k.Kind).FirstOrDefault("");
    }
}
