using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum WordVerb{Replace,Find,Style,Go,GoPage,Paragraph,Heading,Bullets,Numbers,Table,Break,Size,Headings,Notes,AddNote,DropNotes,Resolve,Track,Changes,Accept,Reject,Save,Pdf,New,DropSection,DropParagraph,Look,PageNumbers,Picture}
/// <summary>
/// Which text is meant. Kind is text (these exact words), starts (the paragraph that begins so), heading (its title),
/// line (a whole paragraph), title, headings, all, or number.
/// </summary>
internal sealed record WordSpot(string Kind,string Text="",int Number=0);
/// <summary>Where something new goes: start, end, cursor, under (right below a heading) or section (at the end of its section).</summary>
internal sealed record WordPlace(string Kind,string Heading="");
internal sealed record WordJob(WordVerb Verb):OfficeJob
{
    internal override FrontApp App=>FrontApp.Word;
    internal override bool OnlyReads=>Verb is WordVerb.Find or WordVerb.Size or WordVerb.Headings or WordVerb.Notes or WordVerb.Changes;
    internal override bool EndsInText=>Open;
    internal override string Name=>Named;
    internal WordSpot? At{get;init;}
    internal WordPlace? Place{get;init;}
    internal string Text{get;init;}="";       // the person's own text: the replacement, paragraph, heading or comment
    internal string[] Items{get;init;}=[];    // the lines of a list
    internal int Level{get;init;}             // of a heading, 0 when it was not said
    internal int Style{get;init;}             // Word's number for a built-in style
    internal string StyleName{get;init;}="";
    internal int Rows{get;init;}
    internal int Cols{get;init;}              // for Go to a page, Rows is the page
    internal bool Case{get;init;}
    internal bool On{get;init;}               // turn on, resolve, or: the heading goes too
    internal LookRequest? Look{get;init;}
    /// <summary>The sentence ends in the person's own text.</summary>
    internal bool Open{get;init;}
    /// <summary>Text that could hide a later time, such as "dog tomorrow".</summary>
    internal string Named{get;init;}="";
    /// <summary>What a new table holds, or the picture to put in.</summary>
    internal Sheetful? Cells{get;init;}
    internal Drawing? Image{get;init;}
    /// <summary>The folder for a PDF. Empty is beside the document. Text is then its name, when one was said.</summary>
    internal string Folder{get;init;}="";
}

/// <summary>
/// Reads requests about the whole Word document. Pure code: it looks at nothing and changes nothing. Whatever is
/// about the selection, the cursor or "this sentence" belongs to the part that edits text, so it gives null here.
/// </summary>
internal static class WordRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);
    static bool Is(string s,string pattern)=>Regex.IsMatch(s,pattern,Options);
    const string Quoted="[\"“”][^\"“”]+[\"“”]";
    const string Num=@"(?:\d{1,4}|(?:one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred)(?:[ -](?:one|two|three|four|five|six|seven|eight|nine|hundred))*)";
    const string Doc=@"(?:the|this|my) (?:(?:whole|entire) )?(?:word )?(?:document|doc)";
    const string Whole=@"(?:everywhere(?: in "+Doc+@")?|(?:in|throughout|across) "+Doc+")";
    const string Says=@"(?:,? ?(?:saying|that says|which says|that reads|which reads|reading|with the (?:text|words))[:,]?|:)";

    const string Order="(?:last|first|previous|next|second|third|fourth|fifth|other|whole|entire|same|following)";
    const string Thing="(?:words?|sentences?|paragraphs?|lines?|text|headings?|titles?|sections?|chapters?|parts?|items?|bullets?|lists?|tables?|comments?|documents?|page|cursor|clipboard|one)";
    /// <summary>Words that point at the selection, the cursor or a place that only the text editor knows. "Next steps" is a name.</summary>
    static bool Points(string s)=>Is(s,@"^(?:this|that|it|these|those|here|there|them|everything|all|something|anything|me|you|one|what|which|who|how)\b|^(?:the|my|an?)$|^(?:(?:the|my|an?) )?(?:(?:selection|selected|highlighted|marked|current)\b|"+Order+@"$|(?:"+Order+@" (?:\w+ )?)?"+Thing+"$)");
    static (string Text,bool Quoted) Clean(string s)
    {
        s=s.Trim();
        return Is(s,"^"+Quoted+@"[.,]?$")?(s.TrimEnd('.',',')[1..^1].Trim(),true):(s,false);
    }
    /// <summary>A name in the document. Null when it only points at something, unless it is in quotes.</summary>
    static string? Name(string s,int most=120)
    {
        var (text,quoted)=Clean(s);
        return text.Length==0 || text.Length>most || !quoted && (Points(text) || text.IndexOfAny(['"','“','”'])>=0)?null:text;
    }

    internal static WordJob? Read(string cmd,FrontApp front)
    {
        string raw=Regex.Replace(cmd.Trim(),@"[ \t\u00a0]+"," ");
        if(raw.Length is 0 or >4000 || raw.Any(char.IsControl))return null;
        raw=Regex.Replace(raw,@"^(?:(?:please|just|go ahead and|now|okay|ok|hey|godview|(?:can|could|would|will) you|i (?:want|need) you to|i['’]?d like you to|let['’]?s),? )+","",Options);
        string q=raw.TrimEnd('!','?').Trim();
        q=Regex.Replace(q,@"(?:,? (?:please|for me|thanks|thank you))+\.?$","",Options);
        if(!q.EndsWith("..."))q=q.TrimEnd('.');
        const string lead=@"^(?:in|on|using) (?:my |the |this )?(?:microsoft )?word(?: document| doc| file)?,? ",tail=@",? (?:in|to|of|from|on) (?:(?:my|the|this|a) )?(?:microsoft )?word(?: document| doc| file)?\.?$";
        string body=Regex.Replace(q,lead,"",Options),loose=Regex.Replace(raw,lead,"",Options);
        bool named=body!=q;
        // While another program is in front, the last words can only name the program.
        string bare=Regex.Replace(body,tail,"",Options);
        if(!named && bare!=body && Is(q,@"\bword(?: document| doc| file)?$") && !Is(q,@"\b(?:the|this|a) word$")){named=true;if(front!=FrontApp.Word)loose=Regex.Replace(loose.TrimEnd('!','?','.'),tail,"",Options);}
        named|=Is(q,@"\b(?:(?:microsoft|new|blank|empty|open|my|the|this) word (?:document|doc|file)|microsoft word)\b");
        if(front!=FrontApp.Word && !named)return null;
        // The person's own long text keeps its end as it was said. Everything else is read without "please".
        var job=Look(bare)??Look(body)??Insert(bare,loose)??Comment(bare,loose);
        if(job==null)return null;
        // "Don't wait for me" keeps its end in the loose form.
        string outside=job.Open?loose:body;
        foreach(string part in job.Items.Append(job.Text).Append(job.At?.Text??"").Append(job.Place?.Heading??"").Where(t=>t.Length>0).OrderByDescending(t=>t.Length))outside=outside.Replace(part.TrimEnd('.','!','?'),"",StringComparison.OrdinalIgnoreCase);
        if(job.Look!=null)outside=LookRequest.Without(outside);
        return Is(outside,@"\b(?:if|when|unless|until|whenever|tomorrow|tonight|later|don['’]?t|do not|never|not|without|except|instead|every (?:time|day|week|hour|morning)|after that|and then)\b|\bin (?:an?|"+Num+@"|a few) (?:seconds?|minutes?|hours?|days?)\b")?null:job;
    }
    static WordJob? Look(string q)=>Files(q)??Ask(q)??Tracked(q)??Notes(q)??Go(q)??Drop(q)??Replace(q)??Restyle(q)??Numbers(q)??Looks(q)??Search(q);

    static WordJob? Files(string q)
    {
        if(Is(q,@"^(?:make|create|open|start|give me)(?: me)? (?:a |an )?(?:(?:new|blank|empty) ){1,2}(?:microsoft )?(?:word )?(?:document|doc|word file)$"))return new(WordVerb.New);
        const string what=@"(?:it|this|(?:(?:the|this|my) )?(?:current )?(?:word )?(?:document|doc|file|word file))";
        if(Is(q,"^(?:save|export|convert|turn) "+what+@" (?:as|to|into) (?:a |an )?pdf(?: file)?$|^(?:make|create) (?:a |an )?pdf (?:of|from|out of) "+what+"$|^save as (?:a )?pdf$"))return new(WordVerb.Pdf);
        return Is(q,@"^save (?:(?:it|this|my changes|the changes|changes)|(?:(?:the|this|my) )?(?:word )?(?:document|doc|file|word file))$")?new(WordVerb.Save):null;
    }
    static WordJob? Ask(string q)
    {
        const string there=@"(?: (?:are there|are in (?:here|it)|does (?:it|this|"+Doc+@") have|do i have|have i written|is (?:it|this|"+Doc+@")|(?:are |is )?in (?:here|it|"+Doc+@")))?";
        if(Is(q,"^how many (?:words|pages)(?: and (?:words|pages))?"+there+@"$|^how long is "+Doc+@"$|^(?:(?:what(?: is|['’]s)|tell me|show me|give me) )?(?:the )?(?:word|page) count(?: (?:of|for|in) "+Doc+")?$"))return new(WordVerb.Size);
        if(Is(q,"^(?:what|which|how many) headings"+there+@"$|^(?:list|show me|read(?: me)?|tell me|give me|what are) (?:all )?(?:of )?(?:the )?headings(?: (?:in|of) "+Doc+")?$"))return new(WordVerb.Headings);
        if(Is(q,"^(?:what|which|how many) comments"+there+@"$|^are there (?:any )?comments"+there+@"$|^(?:list|show me|read(?: me)?|tell me|give me|what are) (?:all )?(?:of )?(?:the )?comments(?: (?:in|on|of) "+Doc+")?$"))return new(WordVerb.Notes);
        return Is(q,"^how many (?:tracked )?(?:changes|edits)"+there+@"$|^are there (?:any )?tracked changes"+there+"$|^how many tracked changes"+there+"$")?new(WordVerb.Changes):null;
    }
    static WordJob? Tracked(string q)
    {
        const string it=@"(?:the )?(?:track(?:ed)? changes|change tracking|tracking(?: of)?(?: changes)?)";
        var m=M(q,@"^(?:turn|switch) (?<on>on|off) "+it+"$|^(?:turn|switch) "+it+" (?<on>on|off)$|^"+it+" (?<on>on|off)$");
        if(m.Success)return new(WordVerb.Track){On=m.Groups["on"].Value.Equals("on",StringComparison.OrdinalIgnoreCase)};
        if(Is(q,@"^(?:start tracking (?:my |the )?changes|enable "+it+"|track (?:my |the |all )?changes)$"))return new(WordVerb.Track){On=true};
        if(Is(q,@"^(?:stop tracking (?:my |the )?changes|disable "+it+")$"))return new(WordVerb.Track);
        m=M(q,@"^(?<v>accept|reject) (?:(?:all|every one)(?: of)?(?: the| my| these| those)?(?: tracked)? changes|every (?:tracked )?change)(?: in "+Doc+")?$");
        return m.Success?new(m.Groups["v"].Value.StartsWith('a') || m.Groups["v"].Value.StartsWith('A')?WordVerb.Accept:WordVerb.Reject):null;
    }
    static WordSpot? Which(string s)
    {
        s=s.Trim();
        if(Is(s,"^(?:all|every one)(?: of)?(?: the| my| these)? comments$|^every comment$"))return new("all");
        var m=M(s,@"^(?:the )?comment (?:number )?(?<n>"+Num+")$");
        if(m.Success && ExcelRequest.Number(m.Groups["n"].Value) is int n and >0)return new("number",Number:n);
        m=M(s,@"^(?:the |my )?comment (?:on|about|that says|saying|with) (?:the (?:word|words|text|phrase) )?(?<t>.+)$");
        return m.Success && Name(m.Groups["t"].Value) is {} t?new("text",t):null;
    }
    static WordJob? Notes(string q)
    {
        var m=M(q,@"^(?:delete|remove|clear) (?<what>.*\bcomments?\b.*?)(?: (?:in|from) "+Doc+")?$");
        if(m.Success)return Which(m.Groups["what"].Value) is {} at?new(WordVerb.DropNotes){At=at}:null;
        m=M(q,@"^(?:(?<v>resolve|reopen|unresolve) (?<what>.*\bcomments?\b.*?)|mark (?<what>.*\bcomments?\b.*?) as (?:resolved|done))$");
        return m.Success && Which(m.Groups["what"].Value) is {} spot?new(WordVerb.Resolve){At=spot,On=!Is(m.Groups["v"].Value,"^(?:reopen|unresolve)$")}:null;
    }
    static WordJob? Go(string q)
    {
        const string go=@"^(?:go|jump|scroll|skip|move)(?: down| up| back)? to ";
        var m=M(q,go+@"page (?:number )?(?<n>"+Num+")(?: (?:in|of) "+Doc+")?$");
        if(m.Success)return ExcelRequest.Number(m.Groups["n"].Value) is int page and >0?new(WordVerb.GoPage){Rows=page}:null;
        // "Scroll to the top" moves the page and not the cursor.
        m=M(q,go.Replace("|scroll","")+@"(?:the )?(?:very )?(?<w>start|beginning|top|end|bottom)(?: of "+Doc+")?$");
        if(m.Success)return new(WordVerb.Go){Place=new(Ends(m.Groups["w"].Value))};
        m=M(q,go+@"(?:the )?(?:heading|section|chapter) (?:called |named |titled |about )?(?<h>.+)$");
        if(!m.Success)m=M(q,go+@"(?:the )?(?<h>.+) (?:heading|section|chapter)$");
        return m.Success && Name(m.Groups["h"].Value) is {} h && !Is(h,@"\b(?:browser|tab|website|excel|powerpoint|settings|folder)\b")?new(WordVerb.Go){At=new("heading",h)}:null;
    }
    static string Ends(string word)=>word.ToLowerInvariant() is "end" or "bottom"?"end":"start";
    static WordJob? Drop(string q)
    {
        var m=M(q,@"^(?:delete|remove) (?:the |a )?(?:whole |entire )?paragraph (?:that |which )?(?:starts|starting|begins|beginning) with (?:the words? )?(?<t>.+)$");
        if(m.Success)return Name(m.Groups["t"].Value) is {} t?new(WordVerb.DropParagraph){At=new("starts",t),Open=true}:null;
        m=M(q,@"^(?:delete|remove) (?:everything|all(?: the)? text|the text) (?:under|below|beneath) (?:the )?(?:heading |section )?(?:called |named )?(?<h>.+?)(?: heading| section)?$");
        if(m.Success)return Name(m.Groups["h"].Value) is {} h?new(WordVerb.DropSection){At=new("heading",h)}:null;
        m=M(q,@"^(?:delete|remove) (?:the )?(?:whole |entire )?(?:section (?:called |named |titled |about |under )?(?:the heading )?(?<h>.+)|(?<h>.+?) section)$");
        return m.Success && Name(m.Groups["h"].Value) is {} section && !Is(section,@"\b(?:comments?|row|column|slide|break)\b")?new(WordVerb.DropSection){At=new("heading",section),On=true}:null;
    }

    static readonly Regex Kinds=new(@"^(?:the |my )?(?:(?:double |extra |blank |empty |bold |italic |red |blue )*(?:headings?|headers?|footers?|titles?|images?|pictures?|photos?|fonts?|bullets?|lists?|tables?|spaces?|tabs?|commas?|periods?|full stops?|dots?|dashes|hyphens?|quotes|quotation marks|apostrophes|semicolons?|colons?|numbers?|dates?|names?|links?|comments?|lines?|line breaks?|page breaks?|pages?|paragraphs?|sentences?|words?|text|styles?|colou?rs|letters?|bold|italics?|underlin(?:e|ed|ing)|capitals?|files?|cells?|formulas?|slides?))(?: (?:in|on|of|from|with|that)\b.*)?$",Options);
    static WordJob? Replace(string q)
    {
        bool sure=false,exact=false;
        var c=M(q,@"^(?<q>.+?),? (?:(?:and |but )?match(?:ing)? (?:the )?case|case[- ]sensitive(?:ly)?|with (?:the )?(?:same|exact) case)$");
        if(c.Success){exact=true;q=c.Groups["q"].Value;}
        var m=M(q,"^(?:"+Whole+@"),? (?<q>(?:replace|change|swap)\b.+)$");
        if(m.Success){sure=true;q=m.Groups["q"].Value;}
        // "In the document" inside a quote or halfway is part of the words.
        m=M(q,"^(?<q>.+?),? "+Whole+"$");
        if(m.Success){sure=true;q=m.Groups["q"].Value;}
        m=M(q,@"^(?<v>replace|change|swap)(?: out)? (?<all>(?:all|every|each)(?: of)?(?: the)? )?(?<thing>(?:the )?(?:instances?|occurrences?|mentions?|uses?) of )?(?<word>(?:the )?(?:words?|phrases?|names?|text) )?(?<x>"+Quoted+@"|.+?) (?<by>with|by|to|for|into) (?:the (?:word|phrase|text|name) )?(?<y>"+Quoted+"|.+)$");
        if(!m.Success || !sure && !m.Groups["all"].Success)return null;
        var (x,xq)=Clean(m.Groups["x"].Value);var (y,yq)=Clean(m.Groups["y"].Value);
        bool clear=xq || m.Groups["thing"].Success || m.Groups["word"].Success;
        // "Change all headings to blue" is about formatting, and "for" and "to" are common words.
        if(!clear && (!Is(m.Groups["v"].Value,"^replace$") || !Is(m.Groups["by"].Value,"^(?:with|by)$")))return null;
        if(x=="" || y=="" || x.Length>400 || y.Length>2000)return null;
        if(!xq && (Points(x) || !m.Groups["word"].Success && Kinds.IsMatch(x) || x.IndexOfAny(['"','“','”'])>=0 || Is(x,@"\b(?:with|and replace)\b")))return null;
        if(!yq && (y.IndexOfAny(['"','“','”'])>=0 || Is(y,@"^(?:it|this|that|these|those|them|nothing|something\b.*|anything|blanks?|(?:a |an |the )?(?:empty |blank |single |double )*(?:spaces?|text|line|comma|period|full stop|dash|hyphen|semicolon|colon|tab|synonyms?|selection|clipboard|image|picture|better\b.*|other\b.*|shorter\b.*|bold|italics?)|what\b.*|whatever\b.*)$|\b(?:with)\b|\b(?:in|on|from) (?:this|that|the|my|all|every|these|page|excel|powerpoint|outlook|chrome)\b")))return null;
        return new(WordVerb.Replace){At=new("text",x),Text=y,Case=exact,Open=!sure && !exact && !yq,Named=yq?"":y};
    }
    static WordJob? Search(string q)
    {
        bool exact=false;
        var c=M(q,@"^(?<q>.+?),? (?:(?:and |but )?match(?:ing)? (?:the )?case|case[- ]sensitive)$");
        if(c.Success){exact=true;q=c.Groups["q"].Value;}
        var m=M(q,@"^(?:find|look for|search for|locate) (?:(?:all|every|each)(?: of)?(?: the)? )?(?:(?:instances?|occurrences?|mentions?) of )?(?:the (?:word|words|phrase|text|name) )?(?<x>.+?) in "+Doc+"$");
        if(!m.Success)m=M(q,@"^search "+Doc+@" for (?:the (?:word|words|phrase|text|name) )?(?<x>.+)$");
        if(!m.Success)m=M(q,@"^(?:find|look for|search for) (?:(?:the (?:word|phrase)|(?:all|every)(?: the)? (?:instances?|occurrences?|mentions?) of(?: the word)?) (?<x>.+)|(?<x>"+Quoted+"))$");
        if(!m.Success)m=M(q,@"^how (?:many times|often) (?:does|is|do) (?:the (?:word|words|phrase|name) )?(?<x>.+?) (?:appear|occur|used|mentioned|come up|there)(?: in (?:here|"+Doc+"))?$");
        if(!m.Success || Name(m.Groups["x"].Value,400) is not {} x)return null;
        bool quoted=Clean(m.Groups["x"].Value).Quoted;
        // "Find mistakes in the document" asks for judgment, not for that word.
        if(!quoted && Is(x,@"^(?:for|that|which|meaning|to|about|when|where)\b|^(?:(?:the|my|any|all|a|an|some|every) )?(?:\w+ )?(?:mistakes?|errors?|typos?|problems?|issues?|headings?|comments?|changes|differences|words?|sentences?|paragraphs?|pictures?|images?|tables?|parts?|places?|information|info|ways?|answers?|summary)\b"))return null;
        return new(WordVerb.Find){At=new("text",x),Case=exact};
    }

    static WordJob? Numbers(string q)
    {
        var m=M(q,@"^(?:add|insert|put|show|turn on|give (?:it|"+Doc+@")|number)(?: in)? (?:the )?(?:page numbers?|numbers (?:on|to) (?:the |every |each |all(?: the)? )?pages?|(?:the |all(?: the)? )?pages)(?<rest>.*)$");
        if(!m.Success)return null;
        string rest=Regex.Replace(m.Groups["rest"].Value," (?:to|in|on) (?:"+Doc+"|(?:every|each|all(?: the)?|the) pages?)","",Options).Trim();
        if(Is(rest,@"^(?:(?:at|in|on|to) (?:the )?)?(?:(?:top|bottom|header|footer|left|right|middle|center|centre|corner|side)(?: of the page)?(?:,? (?:and )?(?:(?:at|in|on|to|of) )?(?:the )?|$))*$"))
            return new(WordVerb.PageNumbers){On=Is(rest,"top|header"),Level=Is(rest,"left")?0:Is(rest,"right|corner|side")?2:1};
        return null;
    }
    static WordJob? Looks(string q)
    {
        if(LookRequest.Read(q) is not {} look)return null;
        string x=look.What;
        WordJob? With(WordSpot at)=>at.Kind=="text" && look.Look.Align!=null?null:new(WordVerb.Look){At=at,Look=look};
        if(Is(x,"^(?:the |my |this )?(?:(?:document|report|page)(?:['’]s)? )?title(?: (?:of|in) "+Doc+")?$"))return With(new("title"));
        var m=M(x,"^(?:all(?: of)?(?: the| my)?|every|each|the) (?:level (?<n>[1-6]|one|two|three|four|five|six) )?headings?(?: (?:in|of) "+Doc+")?$");
        if(m.Success && Is(x,"^(?:all|every|each)|headings"))return With(new("headings",Number:m.Groups["n"].Success?ExcelRequest.Number(m.Groups["n"].Value)??0:0));
        if(Is(x,"^(?:everything|all(?: of)?(?: the| my)? text|the (?:whole|entire) (?:text|thing)|the text|"+Doc+")$"))return With(new("all"));
        m=M(x,@"^(?:the )?paragraph (?:that |which )?(?:starts|starting|begins|beginning) with (?:the words? )?(?<t>.+)$");
        if(m.Success)return Name(m.Groups["t"].Value) is {} t?With(new("starts",t)):null;
        m=M(x,"^(?:the )?heading (?:called |named )?(?<t>.+)$|^(?:the )?(?<t>.+) heading$");
        if(m.Success)return Name(m.Groups["t"].Value) is {} h && !Is(h,"^(?:first|last|second|third|next|previous|current|main)$")?With(new("heading",h)):null;
        m=M(x,"^(?:(?:every|each|all)(?: of)?(?: the)? )?(?:(?:instances?|occurrences?|mentions?) of )?(?:the )?(?:words?|phrase|name) (?<t>.+)$|^(?:every|each|all) (?:(?:instances?|occurrences?|mentions?) of )?(?<t>.+)$|^(?<t>"+Quoted+")(?: everywhere)?$");
        // "Every table" and "all bullets" are kinds of things, not words in the text.
        if(!m.Success || Name(Regex.Replace(m.Groups["t"].Value," (?:everywhere|"+Whole+")$","",Options)) is not {} words)return null;
        return !Clean(m.Groups["t"].Value).Quoted && !Is(x,@"\b(?:words?|phrase|name)\b") && Kinds.IsMatch(words)?null:With(new("text",words));
    }

    const string StyleWords=@"(?:(?:an? |the )?(?:heading|header)(?: level)? (?<n>[1-9]|one|two|three|four|five|six)|(?:an? |the )?level (?<n>[1-9]|one|two|three|four|five|six) heading|(?:an? |the )?(?<n1>heading)|(?:an? |the )?(?<s>title|subtitle|quote|normal)(?<style> style| text)?|(?:an? |the )?(?<s>normal) paragraph)";
    static (int Id,string Name,bool Sure)? Style(Match m)
    {
        if(m.Groups["n1"].Success)return (-2,"Heading 1",false);
        if(m.Groups["n"].Success)return ExcelRequest.Number(m.Groups["n"].Value) is int n?(-1-n,"Heading "+n,true):null;
        return m.Groups["s"].Value.ToLowerInvariant() switch{"title"=>(-63,"Title",m.Groups["style"].Success),"subtitle"=>(-75,"Subtitle",m.Groups["style"].Success),"quote"=>(-181,"Quote",m.Groups["style"].Success),"normal"=>(-1,"Normal",m.Groups["style"].Success),_=>null};
    }
    static WordJob? Restyle(string q)
    {
        var m=M(q,@"^(?:make|turn|set|change|format|style|mark) (?<x>.+?) (?:into |as |to be |to |in )?"+StyleWords+"$");
        if(!m.Success)m=M(q,@"^(?:apply|give|use) (?:the )?"+StyleWords+@"(?: style)? (?:to|for|on) (?<x>.+)$");
        if(!m.Success || Style(m) is not {} style)return null;
        string x=m.Groups["x"].Value;
        var p=M(x,@"^(?:the )?paragraph (?:that |which )?(?:starts|starting|begins|beginning) with (?:the words? )?(?<t>.+)$");
        if(p.Success)return Name(p.Groups["t"].Value) is {} begin?new(WordVerb.Style){At=new("starts",begin),Style=style.Id,StyleName=style.Name}:null;
        bool words=false;
        p=M(x,@"^(?:the )?(?:text|line|words?|phrase|paragraph|heading) (?<t>.+)$");
        if(p.Success && !Points(p.Groups["t"].Value)){x=p.Groups["t"].Value;words=true;}
        // "Make John the title" and "make dinner a heading" are not surely about a line, so they need quotes or a level.
        if(!Clean(x).Quoted && !words && !style.Sure || Name(x) is not {} t || !Clean(x).Quoted && Is(t,@"\b(?:headings?|paragraphs?|sentences?|sections?|selection|cell|row|slide|font)\b"))return null;
        return new(WordVerb.Style){At=new("line",t),Style=style.Id,StyleName=style.Name};
    }

    const string Where=@"(?:(?:at|to) (?:the )?(?:very )?(?<w>start|beginning|top|end|bottom)(?: of "+Doc+@")?(?! of\b)|(?:at|to) the (?:end|bottom) of the (?:section (?:called |named |about )?(?<sec>"+Quoted+@"|.{1,80}?)|(?<sec>"+Quoted+@"|.{1,80}?) section)|(?:right |directly |just )?(?:under|below|beneath|underneath) (?:the )?(?:heading |section )?(?:called |named )?(?<u>"+Quoted+@"|.{1,80}?)(?: heading| section)?)";
    internal static WordPlace? PlaceIn(string s)=>M(s,"^"+Where+"$") is {Success:true} m?Place(m):null;
    static WordPlace? Place(Match m)
    {
        if(m.Groups["w"].Success)return new(Ends(m.Groups["w"].Value));
        bool section=m.Groups["sec"].Success;
        return Name(m.Groups[section?"sec":"u"].Value,80) is {} h?new(section?"section":"under",h):null;
    }
    const string Add=@"^(?:add|insert|put|write|create|make|place|include)(?: in)? ";
    /// <summary>Takes the person's text as it was said. "Something nice" and "how it works" ask for writing instead.</summary>
    static string? Own(string s,int most=3000)
    {
        var (text,quoted)=Clean(s);
        return text.Length==0 || text.Length>most || !quoted && Is(text,@"^(?:something|anything|whatever|what|how|why|that (?:you|we|i)\b.* (?:about|for) |a (?:short |brief |quick )?(?:summary|introduction|conclusion|description|text|paragraph)\b|an (?:introduction|overview|example)\b|the (?:selection|clipboard|following)\b|(?:this|that|it|these|those)$)")?null:text;
    }
    static WordJob? Insert(string q,string loose)
    {
        if(Is(q,Add+@"(?:a |another )?(?:new )?page break(?: (?:here|at the cursor))?$"))return new(WordVerb.Break){Place=new("cursor")};
        if(Is(q,Add+@"(?:a |another )?(?:new )?page break at the (?:very )?(?:end|bottom)(?: of "+Doc+")?$"))return new(WordVerb.Break){Place=new("end")};
        if(Table(q) is {} table)return table;

        const string heading=@"(?:a |an |another |the )?(?:new )?(?:(?:heading|header)(?: level)?(?: (?<n>[1-9]|one|two|three|four|five|six))?|level (?<n>[1-9]|one|two|three|four|five|six) heading)";
        const string called=@"(?: (?:called|named|titled)|"+Says+")";
        var m=M(q,Add+heading+" "+Where+called+" ?(?<t>.+)$");bool open=m.Success;
        if(!m.Success)m=M(q,Add+heading+called+" ?(?<t>"+Quoted+"|.+?) "+Where+"$");
        if(!m.Success)m=M(q,Add+heading+" (?<t>"+Quoted+") "+Where+"$");
        if(m.Success)
            return Place(m) is {} at && Own(m.Groups["t"].Value,200) is {} title?new(WordVerb.Heading){Place=at,Text=title,Level=m.Groups["n"].Success?ExcelRequest.Number(m.Groups["n"].Value)??0:0,Open=open && !Clean(m.Groups["t"].Value).Quoted,Named=Clean(m.Groups["t"].Value).Quoted?"":title}:null;

        const string list=@"(?:a |an |another )?(?:new )?(?:(?<k>bullet(?:ed|ed point)?|bullet point|number(?:ed)?) list|(?<k>bullet)(?: point)?)",with=@"(?:"+Says+@"|,? (?:with|of|containing)(?: the (?:items|points))?[:,]?)";
        m=M(q,Add+list+" "+Where+with+" ?(?<t>.+)$");open=m.Success;
        if(!m.Success)m=M(q,Add+list+with+" ?(?<t>.+?) "+Where+"$");
        if(m.Success){
            string text=m.Groups["t"].Value;bool one=!Is(m.Value,"^.{0,60}? list\\b");
            if(Place(m) is not {} at || !Clean(text).Quoted && Is(text,@"^(?:the|all|some|my|your|a few|several|key|main|"+Num+@") .*\b(?:points?|items?|ideas?|things|reasons?|steps|examples?|names|topics|tips|facts|headings?|options)\b") || Own(text) is not {} own)return null;
            string[] items=one?[own]:List(text);
            return items.Length==0 || items.Length>100 || !one && items.Length==1 && !Clean(text).Quoted && !Is(m.Value,Says)?null:new(m.Groups["k"].Value.StartsWith("num",StringComparison.OrdinalIgnoreCase)?WordVerb.Numbers:WordVerb.Bullets){Place=at,Items=items,Open=open,Named=Clean(text).Quoted?"":items[^1]};
        }

        const string paragraph=@"(?:a |an |another )?(?:new )?(?:paragraph|line)";
        m=M(loose,Add+paragraph+" "+Where+"(?:"+Says+" ?(?<t>.+)| (?:with )?(?<t>"+Quoted+@")[.!?]?)$");open=true;
        if(!m.Success){m=M(q,Add+paragraph+"(?:"+Says+" ?(?<t>"+Quoted+"|.+)| (?:with )?(?<t>"+Quoted+")) "+Where+"$");open=false;}
        if(!m.Success){m=M(loose,"^"+Where+",? (?:add|insert|put|write|create) "+paragraph+Says+" ?(?<t>.+)$");open=true;}
        if(!m.Success || Place(m) is not {} spot || Own(m.Groups["t"].Value) is not {} words)return null;
        return new(WordVerb.Paragraph){Place=spot,Text=words,Open=open};
    }
    static WordJob? Table(string q)
    {
        const string head=Add+@"(?:a |an |another )?(?:new )?(?:empty |blank )?";
        var m=M(q,head+@"(?:(?<r>"+Num+@") ?(?:by|x|×) ?(?<c>"+Num+@") table|table (?:of |with |that is )?(?<r>"+Num+@") ?(?:by|x|×) ?(?<c>"+Num+@")|table (?:of|with) (?<r>"+Num+@") rows? (?:and|by) (?<c>"+Num+@") columns?|table (?:of|with) (?<c>"+Num+@") columns? (?:and|by) (?<r>"+Num+@") rows?)(?: (?:here|at the cursor)| (?<place>"+Where+"))?$");
        if(!m.Success)m=M(q,head+"table (?<place>"+Where+") (?:of|with) (?:(?<r>"+Num+") rows? and (?<c>"+Num+") columns?|(?<c>"+Num+") columns? and (?<r>"+Num+") rows?|(?<r>"+Num+") ?(?:by|x|×) ?(?<c>"+Num+"))$");
        if(!m.Success || ExcelRequest.Number(m.Groups["r"].Value) is not int rows || ExcelRequest.Number(m.Groups["c"].Value) is not int cols || rows<1 || cols<1)return null;
        var at=m.Groups["place"].Success?Place(m):new("cursor");
        return at==null?null:new(WordVerb.Table){Place=at,Rows=rows,Cols=cols};
    }
    /// <summary>"Milk, eggs and bread". A comma inside a number is not a separator.</summary>
    static string[] List(string s)
    {
        var parts=Regex.Matches(s,Quoted).Count>1?Regex.Matches(s,Quoted).Select(m=>m.Value[1..^1]).ToArray():Regex.Split(Clean(s).Text,@"\s*,(?!\d{3}(?!\d))\s*(?:and\s+)?|\s+and\s+",Options);
        return parts.Select(p=>p.Trim()).Where(p=>p.Length>0).ToArray();
    }
    static WordJob? Comment(string q,string loose)
    {
        const string on=@" (?:on|to|at|about|for) (?:the (?:word|words|phrase|text|name) |(?<p>(?:the )?paragraph (?:that |which )?(?:starts|starting|begins|beginning) with )|(?<h>(?:the )?heading ))?";
        var m=M(loose,@"^(?:add|leave|put|insert|make|write|place) (?:a |another )?(?:new )?comment"+on+"(?<x>"+Quoted+"|.+?)"+Says+" ?(?<t>.+)$");bool open=true;
        if(!m.Success)m=M(loose,"^comment"+on.Replace("|to|at|about|for","")+"(?<x>"+Quoted+"|.+?)"+Says+" ?(?<t>.+)$");
        if(!m.Success){m=M(q,@"^(?:add|leave|put|insert|write|place) (?:a |the |another )?(?:new )?comment(?:"+Says+")? ?(?<t>"+Quoted+")"+on+"(?<x>"+Quoted+"|.+)$");open=false;}
        if(!m.Success || Name(m.Groups["x"].Value,400) is not {} x || Own(m.Groups["t"].Value) is not {} t || Is(x,@"\b(?:post|video|page|slide|cell)$"))return null;
        return new(WordVerb.AddNote){At=new(m.Groups["p"].Success?"starts":m.Groups["h"].Success?"heading":"text",x),Text=t,Open=open};
    }
}
