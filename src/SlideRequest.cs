using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Which slide: this, it, number, next, previous, first, last, about, numbers or selected.</summary>
internal sealed record SlideSpot(string Kind,int N=0,string Text=""){internal int[] Numbers{get;init;}=[];}
internal enum SlideVerb{Add,Title,Bullet,NotesSet,NotesAdd,NotesRead,Box,Go,Which,Count,Titles,Find,Read,Replace,Duplicate,Move,Hide,Unhide,Delete,ShowStart,ShowEnd,Save,Pdf,New,Look,Numbers,Place}
internal sealed record SlideJob(SlideVerb Verb):OfficeJob
{
    internal SlideSpot? At{get;init;}
    internal string Text{get;init;}="";
    internal string With{get;init;}="";      // what replaces Text
    internal string[] Points{get;init;}=[];
    internal string Kind{get;init;}="";      // for a new slide: content, titleonly, blank, section or title
    internal string Place{get;init;}="";     // start, end, before, after, at, up or down
    internal SlideSpot? By{get;init;}             // the slide that Place is about
    internal LookRequest? Look{get;init;}
    internal bool On{get;init;}=true;
    internal bool Asks{get;init;}            // points were promised, but not said
    /// <summary>What goes on the slide as a table, or a picture.</summary>
    internal Sheetful? Cells{get;init;}
    internal Drawing? Image{get;init;}
    /// <summary>The folder for a PDF. Empty is beside the presentation. Text is then its name, when one was said.</summary>
    internal string Folder{get;init;}="";
    internal override FrontApp App=>FrontApp.PowerPoint;
    internal override bool OnlyReads=>Verb is SlideVerb.Which or SlideVerb.Count or SlideVerb.Titles or SlideVerb.Find or SlideVerb.Read or SlideVerb.NotesRead;
    internal override bool EndsInText=>Verb is SlideVerb.Add or SlideVerb.Title or SlideVerb.Bullet or SlideVerb.NotesSet or SlideVerb.NotesAdd or SlideVerb.Box && (Text!="" || Points.Length>0);
    internal override string Name=>Verb is SlideVerb.Add or SlideVerb.Title?Text:"";
}

/// <summary>Reads requests about PowerPoint. Pure code: it looks at nothing and changes nothing.</summary>
internal static class SlideRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);
    static bool Is(string s,string pattern)=>Regex.IsMatch(s,pattern,Options);
    const string One="one|two|three|four|five|six|seven|eight|nine",Teen="ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen";
    const string N=@"(?:\d{1,4}|(?:(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?:[ -](?:"+One+"))?|"+Teen+"|"+One+@"))(?![\w-]|\.\d| (?:percent|times|hours?|minutes?|seconds?|days?|weeks?|months?|years?)\b)";
    static readonly string[] Ordinals="first second third fourth fifth sixth seventh eighth ninth tenth".Split(' ');
    const string Ordinal="first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|final|next|previous";
    const string Exact=@"(?:(?:this|the current|the) (?:powerpoint )?slide|(?:the )?slide (?:number |no\.? )?"+N+"|the (?:"+Ordinal+") slide)";
    const string Any=@"(?:"+Exact+@"|it|the slide (?:about|on|called|titled|named|with the title) .{1,80}?)";
    const string Deck=@"(?:(?:the|this|my|these|all|all the|all my|all of the|all of my|all these|the whole|this whole|the entire) )?(?:powerpoint )?(?:slides|presentation|deck|slide ?show|slide deck)";
    const string Say=@"(?:saying|that says|which says|that reads|with the text|with the words|containing|called|:)";

    internal static SlideSpot? At(string s)
    {
        s=s.Trim();
        if(Is(s,"^it$"))return new("it");
        if(Is(s,"^(?:this|the current|the) (?:powerpoint )?slide$"))return new("this");
        var m=M(s,"^(?:the )?slide (?:number |no\\.? )?(?<n>"+N+")$");
        if(m.Success)return ExcelRequest.Number(m.Groups["n"].Value) is int n?new("number",n):null;
        m=M(s,"^(?:the )?(?<o>"+Ordinal+") slide$");
        if(m.Success){
            string o=m.Groups["o"].Value.ToLowerInvariant();
            return o is "first" or "last" or "next" or "previous"?new(o):o=="final"?new("last"):new("number",Array.IndexOf(Ordinals,o)+1);
        }
        m=M(s,"^the slide (?:about|on|called|titled|named|with the title) (?<t>.{1,80})$");
        return m.Success && Clean(m.Groups["t"].Value) is {Length:>0} text?new("about",0,text):null;
    }
    /// <summary>One slide or several: "slides 3 to 5", "slides 2, 4 and 7", "the selected slides".</summary>
    static SlideSpot? Many(string s)
    {
        if(Is(s,"^(?:the |these )?(?:selected|highlighted|marked) slides?$|^these slides$"))return new("selected");
        if(At(s) is {} one)return one;
        var m=M(s,"^(?:the )?slides? (?:numbers? )?(?<n>.+)$");
        if(!m.Success)return null;
        var numbers=new List<int>();
        foreach(string part in Regex.Split(m.Groups["n"].Value,@"\s*,\s*(?:and )?|\s+and\s+",Options)){
            var r=M(part,"^(?:slide )?(?<a>"+N+")(?: ?(?:to|through|thru|until|-|–) ?(?:slide )?(?<b>"+N+"))?$");
            if(!r.Success || ExcelRequest.Number(r.Groups["a"].Value) is not int a)return null;
            int b=r.Groups["b"].Success?ExcelRequest.Number(r.Groups["b"].Value)??0:a;
            if(b<a || b-a>500)return null;
            numbers.AddRange(Enumerable.Range(a,b-a+1));
        }
        return new("numbers"){Numbers=numbers.Distinct().Order().ToArray()};
    }
    static string Clean(string s)=>Regex.Replace(s.Trim().Trim('"','“','”').Trim(),@"\s+"," ");
    static bool Quoted(string s)=>Is(s.Trim(),"^[\"“][^\"“”]+[\"”]$");

    // A second request, a place or a look behind the text would end up on the slide as words.
    const string Verbs=@"(?:,|;| and| then| but)+ (?:then |also |please )?(?:put|add|make|insert|delete|remove|move|change|set|write|save|go|start|give|center|centre|align|turn|bold|underline|use|include|apply|replace|duplicate|hide|show|open|create|export|send|format|color|colour|resize)",
        Command=Verbs+@" (?:a|an|the|it|its|this|that|them|these|slides?|another|some|everything|my|to|as|two|three|four|five)\b|(?:,| and| then)+ (?:a|an|one|another) (?:slide )?(?:called|titled|named|saying|with)\b";
    static readonly Regex Goes=new(Command+"|"+Verbs+"$",Options),GoesOn=new(Command,Options);
    static readonly Regex Looks=new(@" in (?:bold|italics?|red|blue|green|white|black|yellow|orange|purple|(?:big|large|small|bigger|larger|smaller|capital) (?:letters|text|font|type)|(?:all )?(?:caps|capitals|uppercase|lowercase)|(?:arial|calibri|helvetica|times new roman))(?: (?:letters|text|font|color|colour))?$| with (?:a|an|the|some|two|three|\d+) (?:.{0,30} )?(?:pictures?|images?|photos?|charts?|tables?|graphs?|videos?|icons?|summary|background|border|bullets?|bullet points?|animation|transition|link|subtitle)\b",Options);
    /// <summary>The person's own words, or null when they describe a text instead of giving it.</summary>
    static string? Own(string s,int most=500)
    {
        s=s.Trim();bool quoted=Quoted(s);string text=Clean(s);
        if(text.Length==0 || text.Length>most)return null;
        if(quoted)return text;
        if(s.IndexOfAny(['"','“','”'])==0 || Goes.IsMatch(s) || Looks.IsMatch(s))return null;
        return Is(text,@"^(?:it|this|that|these|those|them|mine|match (?:the|this|slide)\b.*|(?:the|my|our|your|today['’]?s) (?:\w+ )?(?:names?|date|address)|here|there|(?:something|anything|whatever)\b.*|nothing|(?:what|whatever) (?:i|you|he|she|they|we)\b.*|(?:the|my|this|that) (?:selected|copied|highlighted|clipboard|same)\b.*|be \w+(?: \w+)?|about .*|(?:a|an|the|some|my) (?:\w+ )?(?:summary|description|overview|list|quote|better|shorter|catchier|longer|new|different)\b.*|better|shorter|longer|catchier|bigger|smaller|larger|bold|italics?|underlined|red|blue|green|white|black|yellow|orange|purple|centered|(?:all )?(?:caps|capitals|uppercase|lowercase)|title case|\d+ ?(?:points?|pt|pixels?)|(?:size|font) .*|(?:the )?(?:left|right|top|bottom|center|centre|middle)|(?:french|spanish|german|italian|english|dutch|chinese|japanese|portuguese))$")?null:text;
    }
    /// <summary>"Eggs, salt and pepper, and milk" has three, "eggs, milk and bread" too.</summary>
    static string[]? List(string s)
    {
        if(Is(s,@"^(?:about|on|for|from|of|that|which|describing|explaining|to|in|points?|bullets?)\b"))return null;
        var parts=Regex.Split(s.Trim(),@"\s*[;,](?!\d{3}(?!\d))\s*").Where(p=>p!="").ToList();
        if(parts.Count==0)return null;
        string last=parts[^1];
        if(parts.Count>1 && Is(last,"^and "))parts[^1]=last[4..];
        else if(last.LastIndexOf(" and ",StringComparison.OrdinalIgnoreCase) is >0 and var cut){parts[^1]=last[..cut];parts.Add(last[(cut+5)..]);}
        string?[] own=parts.Select(p=>Own(p)).ToArray();
        return own.Length>30 || own.Any(p=>p==null) || GoesOn.IsMatch(s)?null:own.OfType<string>().ToArray();
    }

    /// <summary>The answer to "What are the points?".</summary>
    internal static string[]? Points(string said)=>List(Regex.Replace(said.Trim(),@"^(?:(?:okay|ok|well|um+|uh+),? )*(?:(?:the|my) (?:(?:first|"+One+@") )?(?:points|bullets) (?:are|is)|they are|they['’]re)[,:]? ","",Options).TrimEnd('.'));
    internal static SlideJob? Read(string cmd,FrontApp front)
    {
        string q=Regex.Replace(cmd.Trim(),@"[ \t\u00A0]+"," ").TrimEnd('!','?').Trim();
        q=Regex.Replace(q,@"^(?:please|just|now|okay|ok|go ahead and|i (?:want|need) (?:you )?to|let['’]?s|can (?:you|we)|could you|would you) |(?<!\b(?:to|called|titled|named|saying|says|title|and|with|:)),? (?:please|for me|thanks|thank you)$","",Options);
        if(q.Length is 0 or >900 || q.IndexOfAny(['\n','\r'])>=0)return null;
        if(!q.EndsWith("..."))q=q.TrimEnd('.');
        const string program=@"(?:my |the |this )?(?:microsoft )?(?:powerpoint|power point)(?: presentation| file| slides?| slide ?show| deck)?";
        string body=Regex.Replace(q,"^(?:in|on|using) "+program+",? ","",Options);
        string bare=Regex.Replace(body,",? (?:in|on|to|from|of) "+program+"$","",Options);
        if(front!=FrontApp.PowerPoint && body==q && bare==q && !Is(q,@"\bpower ?point (?:presentation|slides?|slide ?show|deck|file)\b"))return null;
        // With PowerPoint in front its name may be part of the text. From elsewhere it says where to work.
        return (front==FrontApp.PowerPoint?Parse(body):null)??Parse(bare);
    }
    static SlideJob? Parse(string q)
    {
        q=Regex.Replace(q,@"\bpower point\b","PowerPoint",Options);
        var job=New(q)??Save(q)??Show(q)??Go(q)??Ask(q)??Add(q)??Notes(q)??Bullet(q)??Box(q)??Title(q)??Replace(q)??Order(q)??Numbers(q)??Looked(q);
        if(job==null)return null;
        // One's own words may hold anything. Everything else must not be conditional or for later.
        string outside=q;
        foreach(string part in job.Points.Append(job.Text).Append(job.With).Append(job.At?.Text??"").Append(job.By?.Text??"").Where(t=>t.Length>0))outside=outside.Replace(part,"",StringComparison.OrdinalIgnoreCase);
        if(job.Look!=null)outside=LookRequest.Without(outside);
        return Is(outside,@"\b(?:if|unless|until|when|whenever|once|tomorrow|tonight|later|don['’]?t|do not|never|not|instead|except|without|every (?:time|day|week|hour|minute|morning))\b|\bin (?:an?|\d+|"+One+"|"+Teen+@") (?:seconds?|minutes?|hours?|days?)\b|\band then\b")?null:job;
    }

    static SlideJob? New(string q)=>Is(q,@"^(?:make|create|open|start|give me)(?: me)? (?:a |an )?(?:new|blank|empty)(?: blank| empty)? (?:microsoft )?(?:(?:powerpoint )?(?:presentation|slide deck|deck|slide ?show)|powerpoint(?: file)?)$|^new (?:powerpoint )?presentation$")?new(SlideVerb.New):null;
    static SlideJob? Save(string q)
    {
        const string it=@"(?:(?:the |this |my |these )?(?:whole )?(?:powerpoint )?(?:presentation|slides|slide deck|deck|slide ?show|powerpoint|file)|it|this)";
        if(Is(q,"^save (?:"+it+"|(?:the |my |all )?(?:my )?changes)$"))return new(SlideVerb.Save);
        return Is(q,"^(?:save|export|convert|turn|make)(?: "+it+")? (?:as|to|into) (?:a |an )?pdf(?: file)?$|^(?:make|create|save|export) (?:a |an )pdf(?: file)? (?:of|from|out of) "+it+"$")?new(SlideVerb.Pdf):null;
    }
    static SlideJob? Show(string q)
    {
        var m=M(q,@"^(?:(?:start|begin|run|play|launch) (?:the |my |this |a )?(?:powerpoint )?(?:slide ?show|presentation)|start presenting|present)(?<from> from (?:the )?(?:(?<top>beginning|start|top)|(?<here>here|current slide|this slide)|(?<at>.+)))?$");
        if(m.Success){
            if(Is(q,"^present$"))return null;
            if(!m.Groups["from"].Success || m.Groups["top"].Success)return new(SlideVerb.ShowStart);
            if(m.Groups["here"].Success)return new(SlideVerb.ShowStart){At=new("this")};
            return At(Regex.Replace(m.Groups["at"].Value,"^(?=(?:"+Ordinal+") slide$)","the ",Options)) is {Kind:not "it"} at?new(SlideVerb.ShowStart){At=at}:null;
        }
        return Is(q,@"^(?:end|stop|exit|finish|leave|quit|close) (?:the |my |this )?(?:powerpoint )?slide ?show$|^(?:end|stop|exit|finish) (?:the |my |this )?presentation$|^stop presenting$")?new(SlideVerb.ShowEnd):null;
    }
    static SlideJob? Go(string q)
    {
        SlideJob To(string kind)=>new(SlideVerb.Go){At=new(kind)};
        if(Is(q,@"^(?:(?:go|move|skip|jump) (?:to )?(?:the )?|show (?:me )?(?:the )?)?next slide$|^(?:go |move |skip )?(?:forward|ahead) (?:a|one) slide$"))return To("next");
        if(Is(q,@"^(?:(?:go|move|jump) (?:back )?(?:to )?(?:the )?|show (?:me )?(?:the )?)?(?:previous|prior) slide$|^(?:go |move )?back (?:a|one) slide$"))return To("previous");
        if(Is(q,@"^(?:go|jump|skip|scroll) (?:back )?to the (?:beginning|start) of "+Deck+"$"))return To("first");
        if(Is(q,@"^(?:go|jump|skip|scroll) to the end of "+Deck+"$"))return To("last");
        var m=M(q,@"^(?:(?:go|jump|move|skip|switch|scroll|turn|navigate|take me|get me|bring me)(?: back| forward| ahead| over)? to|show(?: me)?|open|display|find|bring up) (?<at>"+Any+")$");
        if(!m.Success)m=M(q,"^(?<at>slide (?:number )?"+N+"|(?:the )?(?:first|last) slide)$");
        return m.Success && At(m.Groups["at"].Value) is {Kind:not ("it" or "this")} at?new(SlideVerb.Go){At=at}:null;
    }
    static SlideJob? Ask(string q)
    {
        if(Is(q,@"^(?:which|what) slide (?:is this|is it|am i on|are we on|am i (?:at|looking at)|is (?:open|showing|this one|in front)|number is (?:this|it))$|^what(?: is|['’]s) (?:the|this) (?:current )?slide(?:['’]s)? number$|^what number is this slide$"))return new(SlideVerb.Which);
        if(Is(q,@"^how many (?:powerpoint )?slides(?: (?:are there|are (?:in )?(?:here|this)|do (?:i|we) have|does (?:it|this|this presentation|the presentation|my presentation|this deck) have|are in "+Deck+"|are there in "+Deck+"|in "+Deck+"|have i got))?$|^(?:count|what is the number of|tell me the number of) (?:the |my )?slides$"))return new(SlideVerb.Count);
        if(Is(q,@"^(?:(?:list|read|show|tell|give)(?: me)?(?: out)?|what are) (?:all )?(?:of )?(?:the |my )?(?:(?:slide )?titles|titles of (?:(?:all|the|my) )*slides)(?: (?:in|of|from) "+Deck+")?$|^list (?:me )?(?:(?:all|the|my) )*slides$|^what slides (?:are there|do i have|are in "+Deck+")$"))return new(SlideVerb.Titles);
        var m=M(q,@"^(?:read(?: me)?(?: out)?|what does) (?<at>"+Any+")(?: (?:say|out|aloud|out loud|to me))?$");
        if(!m.Success)m=M(q,@"^what(?: is|['’]s) on (?<at>slide (?:number )?"+N+"|the (?:"+Ordinal+") slide)$");
        if(m.Success)return At(m.Groups["at"].Value) is {Kind:not "it"} read?new(SlideVerb.Read){At=read}:null;
        m=M(q,@"^(?:find|look for|search for) (?<t>.+) in "+Deck+"$");
        if(!m.Success)m=M(q,"^search "+Deck+" for (?<t>.+)$");
        if(!m.Success)m=M(q,@"^(?:which|what) slides? (?:mentions?|has|have|contains?|talks? about|(?:is|are) about|says?) (?<t>.+)$");
        if(!m.Success)m=M(q,@"^where (?:do|did) (?:i|we) (?:mention|talk about|say) (?<t>.+) in "+Deck+"$");
        if(!m.Success)return null;
        // Only words can be found, not a picture of something.
        string text=Clean(Regex.Replace(m.Groups["t"].Value,"^the (?:words?|text|name|phrase) ","",Options));
        return text.Length is >0 and <=100 && (Quoted(m.Groups["t"].Value) || !Is(text,@"^(?:it|this|that|these|those|more|most|the most|the least|less|fewer|too|no|any|errors?|typos?|mistakes?|spelling mistakes?|(?:the|a|an|my|some|any|all|all the)? ?(?:\w+ )?(?:pictures?|images?|photos?|charts?|graphs?|tables?|videos?|logos?|notes?|animations?|transitions?|mistakes?|errors?|typos?))\b"))?new(SlideVerb.Find){Text=text}:null;
    }

    static (string Place,SlideSpot? By)? Spotted(string s)
    {
        s=s.Trim();
        if(s=="")return ("",null);
        if(Is(s,@"^(?:at |to |as )?(?:the )?(?:very )?(?:end|back|bottom|last slide)(?: of "+Deck+")?$"))return ("end",null);
        if(Is(s,@"^(?:at |to |as )?(?:the )?(?:very )?(?:beginning|start|front|top|first slide)(?: of "+Deck+")?$"))return ("start",null);
        if(Is(s,"^here$"))return ("after",new("this"));
        var m=M(s,"^(?:right |directly )?(?<w>before|after|in front of|behind|below|above|under) (?<at>"+Any+"|this one|"+N+")$");
        if(m.Success){
            string at=m.Groups["at"].Value;
            var by=Is(at,"^this one$")?new("this"):ExcelRequest.Number(at) is int n?new("number",n):At(at);
            return by is {Kind:not "it"}?(Is(m.Groups["w"].Value,"^(?:before|in front of|above)$")?"before":"after",by):null;
        }
        m=M(s,"^(?:at|to|as|in)? ?(?:position |number |place |spot |slide (?:number )?)?(?<n>"+N+")$");
        return m.Success && ExcelRequest.Number(m.Groups["n"].Value) is int p?("at",new("number",p)):null;
    }
    static SlideJob? Add(string q)
    {
        const string where=@"(?:at the (?:very )?(?:end|beginning|start)(?: of "+Deck+@")?|here|(?:right |directly )?(?:before|after) (?:this one|"+Exact+"))";
        const string points=@"(?:(?:the |these |this )?(?:(?:"+One+@"|\d+) )?(?:following )?)?(?:bullet points|bullets|bullet point|bullet|points)(?: saying| that say|:)?";
        var m=M(q,@"^(?:add|insert|create|make|give me)(?: me)? (?:a |an |another |one more |(?:a )?new )+(?:(?:new|powerpoint) )?(?:(?<kind>blank|empty|title[ -]?only|title and content|title|section(?: header)?|content|bullet(?: point)?) )?slide(?<rest>.*)$");
        if(!m.Success)m=M(q,"^new (?:(?<kind>blank|empty|section) )?slide(?<rest>)$");
        if(!m.Success)return null;
        string kind=m.Groups["kind"].Value.ToLowerInvariant().Replace('-',' ') switch{""=>"","blank" or "empty"=>"blank","title only" or "titleonly"=>"titleonly","title"=>"title","section" or "section header"=>"section",_=>"content"};
        string rest=m.Groups["rest"].Value.Trim();string place="";string? title=null,list=null;
        if(M(rest,"^(?<w>"+where+")(?: |,|$)") is {Success:true} lead){place=lead.Groups["w"].Value;rest=rest[lead.Length..].Trim();}
        // "With these three points": the points are still to come.
        var open=M(rest,"^(?:(?:called|titled|named) (?<t>[\"“][^\"“”]+[\"”]|.+?) )?with (?:(?:the|these|this) )?(?:"+One+@"|\d+|some|following|a few)?(?: following)? ?(?:bullet points|bullets|points)(?<w> "+where+")?:?$");
        if(open.Success && (place=="" || !open.Groups["w"].Success) && kind is "" or "content"){
            if(open.Groups["w"].Success)place=open.Groups["w"].Value.Trim();
            string? called=open.Groups["t"].Success?Own(open.Groups["t"].Value,200):"";
            return called==null || Spotted(place) is not {} there?null:new(SlideVerb.Add){Text=called,Kind="content",Place=there.Place==""?"after":there.Place,By=there.By,Asks=true};
        }
        if(rest!=""){
            var t=M(rest,@"^(?:called|titled|named|entitled|(?:with|and) (?:the |a )?title(?: of|:)?|saying|that says) (?<t>[""“][^""“”]+[""”]|.+?)(?:,? (?:with|and) "+points+@" (?<b>.+?))?(?:,? (?<w>"+where+"))?$");
            if(!t.Success)t=M(rest,"^with "+points+" (?<b>.+?)(?:,? (?<w>"+where+"))?$");
            if(!t.Success || t.Groups["w"].Success && place!="")return null;
            if(t.Groups["w"].Success)place=t.Groups["w"].Value;
            if(t.Groups["t"].Success)title=t.Groups["t"].Value;
            if(t.Groups["b"].Success)list=t.Groups["b"].Value;
        }
        if(Spotted(place) is not {} spot)return null;
        string? named=title==null?"":Own(title,200);string[]? items=list==null?[]:List(list);
        if(named==null || items==null || title!=null && !Quoted(title) && Is(named,@"\bbullet(?:s| points?)$"))return null;
        if(items.Length>0 && kind is not ("" or "content"))return null;
        if(kind=="blank" && named!="")kind="titleonly";
        return new(SlideVerb.Add){Text=named,Points=items,Kind=kind==""?"content":kind,Place=spot.Place==""?"after":spot.Place,By=spot.By};
    }
    static SlideJob? Title(string q)
    {
        var m=M(q,@"^(?:change|set|make|rename|update|edit) (?:the )?(?:slide )?title (?:of|on|for|in) (?<at>"+Exact+@"|the slide about .{1,60}?) (?:to say|to be|to|as|=) (?<t>.+)$");
        if(!m.Success)m=M(q,@"^(?:change|set|make|rename|update|edit) (?<at>"+Exact+@")['’]?s? title (?:to say|to be|to|as|=) (?<t>.+)$");
        if(!m.Success)m=M(q,@"^(?:change|set|make|rename|update|edit) (?:the|this) (?:slide )?title (?:to say|to be|to|as|=) (?<t>.+)$");
        if(!m.Success)m=M(q,@"^(?:call|name|title|rename|retitle) (?<at>"+Exact+@") (?:to |as )?(?<t>.+)$");
        if(!m.Success)m=M(q,@"^give (?<at>"+Exact+@") the title (?:of )?(?<t>.+)$");
        return m.Success && Own(m.Groups["t"].Value,200) is {} text && Where(m) is {} at?new(SlideVerb.Title){At=at,Text=text}:null;
    }
    static SlideSpot? Where(Match m)=>m.Groups["at"].Success?At(m.Groups["at"].Value):new("this");
    static SlideJob? Bullet(string q)
    {
        const string to="(?: (?:to|on|in) (?<at>"+Exact+"))?";
        SlideJob? With(Match m,string[]? items)=>items is {Length:>0} && Where(m) is {} at?new(SlideVerb.Bullet){At=at,Points=items}:null;
        var m=M(q,"^(?:add|insert|put|write) (?:the |these |some |"+One+"|\\d+)? ?(?:new )?(?:bullet points|bullets)"+to+"(?: saying| that say|:)? (?<t>.+?)"+to+"$");
        if(m.Success)return With(m,List(m.Groups["t"].Value));
        m=M(q,"^(?:add|insert|put|write) (?:a |another |one more |the )?(?:new )?(?:bullet point|bullet(?! points?\\b)|point(?= .*(?:saying|that says|:)))"+to+",?(?: "+Say+"|:)? (?<t>.+?)"+to+"$");
        if(!m.Success)m=M(q,"^(?:add|insert|put|write) (?<t>.+?) as (?:a |another |the (?:last|next) )?(?:new )?bullet(?: point)?"+to+"$");
        if(!m.Success)return null;
        string said=m.Groups["t"].Value;
        return !Quoted(said) && Is(said,@"^(?:to|on|in|for|under|below|above|about|after|before|at|here|from|describing|explaining|style|list|with)\b")?null:With(m,Own(said) is {} one?[one]:null);
    }
    static SlideJob? Notes(string q)
    {
        const string notes=@"(?:the |my |some )?(?:(?:speaker|presenter|presentation|slide) )?notes",of="(?: (?:of|on|for|from|in|to) (?<at>"+Exact+"))?";
        if(M(q,"^(?:read(?: me)?(?: out)?|what(?: are|['’]s in|['’]re| is in| do)|show me|tell me) "+notes+of+"(?: say)?$") is {Success:true} r && Where(r) is {} read)return new(SlideVerb.NotesRead){At=read};
        if(M(q,"^(?:clear|empty|delete|remove|erase) "+notes+of+"$") is {Success:true} c && Where(c) is {} clear)return new(SlideVerb.NotesSet){At=clear};
        var m=M(q,"^(?:set|change|replace|make|update) "+notes+of+" (?:to say|to be|to|with|as) (?<t>.+)$");
        if(!m.Success)m=M(q,"^(?:set|change|replace|make|update) (?<at>"+Exact+@")['’]?s? (?:(?:speaker|presenter) )?notes (?:to say|to be|to|with|as) (?<t>.+)$");
        bool set=m.Success;
        if(!m.Success)m=M(q,"^(?:add|write|put|insert) (?:to )?"+notes+of+",?(?: "+Say+"|:) (?<t>.+)$");
        if(!m.Success)m=M(q,"^(?:add|write|put|insert) (?:a |another )(?:speaker|presenter) note"+of+",?(?: "+Say+"|:)? (?<t>.+)$");
        if(!m.Success)m=M(q,"^(?:add|write|put|insert) (?<t>.+?) (?:to|in|into) (?:the |my )?(?:(?:speaker|presenter|slide) )?notes"+of+"$");
        return m.Success && Own(m.Groups["t"].Value,800) is {} text && Where(m) is {} at && (Quoted(m.Groups["t"].Value) || !Is(text,@"^(?:to|on|for|about|from)\b"))?new(set?SlideVerb.NotesSet:SlideVerb.NotesAdd){At=at,Text=text}:null;
    }
    static SlideJob? Box(string q)
    {
        const string to="(?: (?:to|on|in) (?<at>"+Exact+"))?";
        var m=M(q,"^(?:add|insert|put|make|create) (?:a |another )?(?:new )?text ?box"+to+",?(?: "+Say+"| with|:) (?<t>.+?)"+to+"$");
        // A place on the slide is more than this can do.
        return m.Success && Own(m.Groups["t"].Value) is {} text && (Quoted(m.Groups["t"].Value) || !Is(text,@"\b(?:in|at|on|to|near|under|below|above|next to) (?:the |a )(?:\w+ )?(?:top|bottom|upper|lower|left|right|middle|center|centre|corner|title|picture|image)\b")) && Where(m) is {} at?
            new(SlideVerb.Box){At=at,Text=text}:null;
    }
    static SlideJob? Replace(string q)
    {
        const string every=@"(?<every>(?:every|all|each|all the|all of the|any)(?: (?:instances?|occurrences?|mentions?)(?: of)?)? )",word=@"(?:the (?:words?|name|phrase) )?";
        var m=M(q,"^(?<do>replace|change|swap) "+every+"?"+word+@"(?<x>[""“][^""“”]+[""”]|.+?) (?:with|to|for|by|into) "+word+@"(?<y>[""“][^""“”]+[""”]|.+?)(?<scope> (?:(?:in|on|across|throughout|through) (?:(?:all|every|each|the|my|this|these|of|whole|entire) )*(?:powerpoint )?(?:slides?|presentation|deck|slide ?show)|everywhere|(?:in|on) (?<at>slide (?:number )?"+N+")))?$");
        if(!m.Success || !m.Groups["every"].Success && !m.Groups["scope"].Success)return null;
        string x=m.Groups["x"].Value,y=m.Groups["y"].Value;
        if(Own(x,100) is not {} old || Own(y,200) is not {} now || old==now)return null;
        const string thing=@"^(?:(?:the|this|that|my|a|an|these|those|all) )?(?:\w+ )?(?:titles?|text|pictures?|images?|photos?|fonts?|colou?rs?|backgrounds?|themes?|layouts?|bullets?|bullet points?|charts?|tables?|logos?|slides?|notes?|shapes?|designs?|templates?|videos?|icons?|sizes?|transitions?|animations?|dates?|numbers?|names?|words?|commas?|periods?|spaces|semicolons?|everything|mistakes?|typos?)$";
        if(!Quoted(x) && Is(old,thing) || !Quoted(y) && Is(now,thing) || !Quoted(x) && Is(old,@"^(?:of|the|to)\b.*\b(?:title|text|font|color|size)\b"))return null;
        string scope=m.Groups["scope"].Value.Trim();
        var at=m.Groups["at"].Success?At(m.Groups["at"].Value):Is(scope,"^(?:in|on) (?:this|the) (?:powerpoint )?slide$")?new("this"):null;
        return m.Groups["at"].Success && at==null?null:new(SlideVerb.Replace){At=at,Text=old,With=now};
    }
    static SlideJob? Numbers(string q)
    {
        const string all="(?: (?:to|on|in) (?:(?:all|every|each|the|my|of|these) )*(?:slides?|presentation|deck|slide ?show))?";
        if(Is(q,"^(?:add|insert|put|show|turn on|give me) (?:the )?(?:slide|page) numbers?"+all+"$|^number (?:all )?(?:the |my |these )?slides$|^(?:add|put|show) numbers (?:to|on) (?:(?:all|every|each|the|my|of|these) )*slides?$"))return new(SlideVerb.Numbers);
        return Is(q,"^(?:remove|hide|turn off|take off|take away) (?:the )?(?:slide|page) numbers?"+all.Replace("to|on|in","from|on|in")+"$")?new(SlideVerb.Numbers){On=false}:null;
    }
    /// <summary>Where on a slide: title, body, all, titles (of every slide) or text (these words).</summary>
    static SlideJob? Looked(string q)
    {
        SlideSpot? at=new("this");bool every=false;
        // "Make the title bold on slide 3" and "on every slide". The place can also stand beside the title.
        var end=M(q,"^(?<q>.+) (?:on|in) (?:(?<at>"+Exact+")|(?<all>(?:all|every|each)(?: (?:the|my|of|these))* slides?))$");
        var look=end.Success?LookRequest.Read(end.Groups["q"].Value):null;
        if(look!=null){every=end.Groups["all"].Success;at=every?null:At(end.Groups["at"].Value);if(!every && at==null)return null;}
        else if((look=LookRequest.Read(q))==null)return null;
        string x=look.What;bool said=end.Success && (every || at!.Kind!="this");
        var m=M(x,"^(?<x>.+?) (?:of|on|in|from) (?<at>"+Exact+")$");
        if(!m.Success)m=M(x,"^(?<at>slide (?:number )?"+N+"|the (?:"+Ordinal+") slide|this slide)['’]s (?<x>.+)$");
        if(m.Success){at=At(m.Groups["at"].Value);x=m.Groups["x"].Value;if(at==null || said)return null;}
        // Of everything on all slides, only the titles are one thing.
        if(every)return Is(x,"^(?:(?:the|my|its) )?(?:slide )?titles?$")?new(SlideVerb.Look){Kind="titles",Look=look}:null;
        SlideJob With(string kind,string text="")=>new(SlideVerb.Look){At=kind=="titles"?null:at,Kind=kind,Text=text,Look=look};
        if(Is(x,"^(?:(?:the|my|this|its) )?(?:slide )?title$"))return With("title");
        if(Is(x,"^(?:all(?: of)?(?: the| my)?|every|each|the) (?:slide )?titles?(?: (?:of|on|in) (?:(?:all|every|each|the|my|of|these) )*(?:slides?|presentation|deck))?$") && !m.Success)return With("titles");
        if(Is(x,"^(?:all(?: of)? )?(?:the |my |these )?(?:bullet points|bullets|points|list|body|body text)$"))return With("body");
        if(Is(x,"^(?:everything|all(?: of)?(?: the)? text|the (?:whole |entire )?text)$") || !m.Success && Is(x,"^(?:the )?(?:text|everything) (?:here|on (?:this|the) slide)$"))return With("all");
        m=M(x,"^(?:the )?(?:words?|phrase|name) (?<t>.+)$|^(?<t>[\"“][^\"“”]+[\"”])$");
        return m.Success && Own(m.Groups["t"].Value,100) is {} words?With("text",words):null;
    }
    static SlideJob? Order(string q)
    {
        var m=M(q,"^(?:delete|remove|get rid of|erase|trash) (?<at>.+)$");
        if(m.Success)return Many(m.Groups["at"].Value) is {} gone?new(SlideVerb.Delete){At=gone}:null;
        m=M(q,"^(?<v>hide|unhide|unskip|show) (?<at>.+?)(?<back> again)?$");
        if(m.Success && Many(m.Groups["at"].Value) is {} at)return Is(m.Groups["v"].Value,"^hide$")?m.Groups["back"].Success?null:new(SlideVerb.Hide){At=at}:Is(m.Groups["v"].Value,"^show$")?null:new(SlideVerb.Unhide){At=at};
        m=M(q,"^(?:duplicate|make a (?:copy|duplicate) of|create a (?:copy|duplicate) of) (?<at>"+Any+")$");
        if(m.Success)return At(m.Groups["at"].Value) is {} twin?new(SlideVerb.Duplicate){At=twin}:null;
        m=M(q,"^make (?<at>"+Exact+"|it) the (?<w>first|last)(?: one| slide)?$");
        if(m.Success)return At(m.Groups["at"].Value) is {} edge?new(SlideVerb.Move){At=edge,Place=m.Groups["w"].Value.ToLowerInvariant()=="first"?"start":"end"}:null;
        m=M(q,"^(?:move|put|drag) (?<at>the slide (?:about|on|called|titled|named|with the title) .{1,80}) (?<w>(?:to|at|before|after|up|down)\\b.*)$");
        if(!m.Success)m=M(q,"^(?:move|put|drag) (?<at>"+Exact+"|it) (?<w>.+)$");
        if(!m.Success || At(m.Groups["at"].Value) is not {} what)return null;
        string to=m.Groups["w"].Value;
        if(Is(to,"^(?:up|back|earlier)(?: (?:a|one)(?: (?:slide|place|spot|position))?)?$"))return new(SlideVerb.Move){At=what,Place="up"};
        if(Is(to,"^(?:down|forward|later)(?: (?:a|one)(?: (?:slide|place|spot|position))?)?$"))return new(SlideVerb.Move){At=what,Place="down"};
        return !Is(to,"^here$") && Spotted(Regex.Replace(to,"^to (?=before|after|right|directly)","",Options)) is {Place:not ""} spot?new(SlideVerb.Move){At=what,Place=spot.Place,By=spot.By}:null;
    }
}
