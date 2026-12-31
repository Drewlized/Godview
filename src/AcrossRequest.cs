using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum AcrossKind{Bring,Pdf,OpenFolder,OpenFile,Rename,Own}
/// <summary>One step of a request that goes from one program to another. Own is an ordinary step of one program in between.</summary>
internal sealed record AcrossJob(AcrossKind Kind):OfficeJob
{
    internal override FrontApp App=>FrontApp.Other;
    internal override string Name=>Kind==AcrossKind.Own?Office?.Name??"":Text;
    /// <summary>Where it ends up, and for a PDF where it comes from.</summary>
    internal FrontApp To{get;init;}
    /// <summary>The words of this step, so that a yes is compared with the step that was asked about.</summary>
    internal string Said{get;init;}="";
    internal bool New{get;init;}
    /// <summary>The cells to bring. Null together with Chart false is "this", whatever is chosen in Excel. For names, null means that the sheet decides.</summary>
    internal Cells? From{get;init;}
    internal bool Chart{get;init;}
    internal string Called{get;init;}="";    // the name of a chart
    internal string Text{get;init;}="";      // the title of a slide, or the name of a PDF
    internal WordPlace? Place{get;init;}
    internal SlideSpot? On{get;init;}             // a slide that is there. Without it, a new slide is added
    internal string Where{get;init;}="";     // start, end, before or after, for a new slide
    internal SlideSpot? By{get;init;}
    internal string Folder{get;init;}="";    // desktop, documents and so on
    internal FileSet? Files{get;init;}
    internal FileJob? File{get;init;}
    internal SheetJob? Sheet{get;init;}
    internal OfficeJob? Office{get;init;}
}

/// <summary>
/// Reads sentences that need more than one program, such as "put this Excel table in my Word document" and "save it as a PDF
/// on my desktop and open the folder". Pure code. Every part has to be clear, or the whole sentence is left to other routes.
/// </summary>
internal static class AcrossRequest
{
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static Match M(string s,string pattern)=>Regex.Match(s,pattern,Options);
    static bool Is(string s,string pattern)=>Regex.IsMatch(s,pattern,Options);
    static readonly Regex Joint=new(@"(?:,? and then|,? then|,? and|,|\.) (?=(?:then |also )?(?:put|copy|paste|insert|add|place|bring|make|create|build|turn|save|export|convert|open|show|rename|name|give|sort|filter|clear|go to|start|new|set|change|replace)\b)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    // Every one of these sentences names a PDF, a sheet or a place in a document. Most requests name none, so they cost nothing here.
    static readonly Regex Names=new(@"\b(?:pdf|slides?|slide ?show|deck|presentation|power ?point|impress|word|doc|document|letter|report|writer|here|cursor|sheet|spread ?sheet|worksheet|excel|workbook|column|cells|selection|selected|highlighted|marked)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    internal static AcrossJob[]? Read(string cmd,FrontApp front,DateTime now)
    {
        if(!Names.IsMatch(cmd))return null;
        string q=Regex.Replace(cmd.Trim(),@"\s+"," ").TrimEnd('.','!','?',',');
        if(q.Length is 0 or >400 || q.IndexOfAny(['\n','\r'])>=0)return null;
        q=Lead(q);
        if(Steps([q],front,now) is {} one)return one;
        var parts=Joint.Split(q).Select(p=>p.Trim()).ToArray();
        // A comma or "and" between quotation marks belongs to a name.
        return parts.Length is >1 and <=5 && q.IndexOfAny(['"','“','”'])<0?Steps(parts,front,now):null;
    }
    static string Lead(string s)
    {
        s=Regex.Replace(s,@"^(?:(?:please|just|now|okay|ok|hey|godview|also|then|go ahead and|(?:can|could|would|will) you|i (?:want|need) (?:you )?to|i['’]?d like you to|let['’]?s),? )+","",Options);
        return Regex.Replace(s,@"(?:,? (?:please|for me|now|thanks|thank you))+$","",Options);
    }
    static AcrossJob[]? Steps(string[] parts,FrontApp front,DateTime now)
    {
        var all=new List<AcrossJob>();bool brought=false;
        foreach(string part in parts){
            string q=Lead(part);
            var job=Bring(q,front)??Pdf(q,front,parts.Length==1)??(all.Any(j=>j.Kind==AcrossKind.Pdf)?Open(q):null)??Rename(q,front,now)??Own(q,front,now,brought);
            // The person's own text could hold what follows, so nothing may come after it.
            if(job==null || all.Count>0 && all[^1].Office?.EndsInText==true)return null;
            all.Add(job with{Said=part});
            if(job.Kind==AcrossKind.Bring){front=job.To;brought=true;}
            else if(job.Kind==AcrossKind.Own)front=job.Office?.App??(job.Sheet!=null?FrontApp.Excel:job.File!=null?FrontApp.Explorer:front);
        }
        // What one program can do alone stays on its own way.
        return all.Any(j=>j.Kind!=AcrossKind.Own)?all.ToArray():null;
    }
    /// <summary>The words outside the names must not be for later, conditional, or say what not to do.</summary>
    static bool Plain(string q,params string[] names)
    {
        foreach(string name in names.Where(n=>n!=""))q=q.Replace(name,"",StringComparison.OrdinalIgnoreCase);
        return !Is(q,@"\b(?:if|unless|until|when|whenever|once|while|tomorrow|tonight|later|don['’]?t|do not|never|not|without|except|instead|every (?:time|day|week|hour|morning)|email|e-mail|send|share)\b|\bin (?:an?|\d+|\w+) (?:seconds?|minutes?|hours?|days?)\b");
    }
    /// <summary>"My plan and open it" holds another step, so it isn't a name. In quotation marks it is one.</summary>
    static bool HoldsMore(string name)=>!name.TrimStart().StartsWith('"') && !name.TrimStart().StartsWith('“') && Is(name,@"(?:,| and| then|\.) (?:(?:and|then|also|please|after that) )*(?:put|copy|paste|insert|add|place|bring|make|create|build|turn|save|export|convert|open|show|rename|name|give|sort|filter|clear|go|start|new|set|change|replace|close|delete|remove|send|email|mail|share|print|play|pause|stop|call|read|tell|move|search|find|scroll|click|press|type|write|undo|quit|minimi[sz]e|maximi[sz]e|switch|mute|remind|look|check|upload|download)\b");
    static string Clean(string s)=>s.Trim().Trim('"','“','”').Trim();

    static AcrossJob? Own(string q,FrontApp front,DateTime now,bool brought)
    {
        // After a table went into a document, "it" could be the table or the document. Only saving means the same for both.
        bool points=brought && Is(q,@"\b(?:it|its|this|that|them|these|those)\b");
        if(!points && ExplorerRequest.Read(q,front,now) is {} file)return new(AcrossKind.Own){File=file};
        if(!points && ExcelRequest.Read(q,front) is {} sheet)return new(AcrossKind.Own){Sheet=sheet};
        return DrewOrbit.Office.Read(q,front) is {} office && (!points || office is WordJob{Verb:WordVerb.Save or WordVerb.Pdf} or SlideJob{Verb:SlideVerb.Save or SlideVerb.Pdf})?new(AcrossKind.Own){Office=office}:null;
    }

    // ---- From Excel into a document or on a slide
    const string The=@"(?:(?:the|this|that|these|those|my|our|a) )?",Sheets=@"(?:(?:microsoft )?excel|spread ?sheet|worksheet|workbook|sheet)(?: (?:file|sheet|workbook|table|document))?";
    const string Source=@"(?:(?<sheet>"+Sheets+@") )?(?:(?<chart>"+The+@"(?:selected )?(?:(?<sheet>"+Sheets+@") )?(?:chart|graph|diagram)(?: (?:called|named|titled|about|of) (?<called>[""“][^""“”]+[""”]|(?:(?! (?:in|into|to|on|onto|from|at)\b).){1,60}))?)|(?<cells>"+The+@"(?<picked>selected |highlighted |marked )?(?:(?<sheet>"+Sheets+@") )?(?:(?<what>table|data|list|numbers)|(?<some>cells?|range|rows|columns|selection|numbers))(?: (?<range>[a-z]{1,2} ?\d+ ?(?:to|through|:|-) ?[a-z]{1,2} ?\d+))?)|(?<range>[a-z]{1,2} ?\d+ ?(?:to|through|:|-) ?[a-z]{1,2} ?\d+)|(?<this>this|that|these|it)|(?<whole>(?:this|the|my) (?<sheet>(?:excel )?(?:spread ?sheet|sheet|worksheet))))(?: (?:from|in|of|on) "+The+@"(?:open )?(?<sheet>"+Sheets+"))?";
    const string Words=@"(?:(?:microsoft )?word(?: document| doc| file)?|document|doc|letter|report|(?:libre ?office )?writer(?: document)?)";
    const string Decks=@"(?:(?:microsoft )?(?:power ?point|power point)(?: presentation| deck| slides?| file| slide ?show)?|presentation|slide deck|deck|slides|slide ?show|(?:libre ?office )?impress(?: presentation)?)";
    const string Verb=@"^(?:put|copy|paste|insert|add|place|bring|drop|include|get)(?: in)? ";
    const string Title=@"(?:(?:called|named|titled|with the title) (?<title>[""“][^""“”]+[""”]|.{1,120}?))",SlidePlace=@"(?:at the (?<edge>beginning|start|front|end)(?: of "+The+Decks+@")?|(?<side>before|after) (?<by>(?:the |this )?(?:\w+ )?slide(?: (?:number )?\w+)?))";
    static AcrossJob? Bring(string q,FrontApp front)
    {
        // Into a document.
        var m=M(q,Verb+Source+@" (?:in|into|to|in to|inside|on|onto) (?:(?<new>(?:a |an )?(?:new|blank|empty)) |"+The+@")(?:(?:open|word) )?(?<doc>"+Words+@")(?: (?<place>.+))?$");
        if(!m.Success)m=M(q,Verb+Source+@" (?<place>(?:at the (?:end|start|top|bottom|beginning)|under|below) .+? of )(?<doc>"+The+Words+")$");
        if(m.Success && From(m,front) is {} intoWord){
            string place=m.Groups["place"].Value.Trim();
            if(place.EndsWith(" of",StringComparison.OrdinalIgnoreCase))place=place[..^3];
            var at=place==""?null:Is(place,"^(?:here|(?:right )?(?:at|where) (?:the|my) cursor(?: is)?)$")?new WordPlace("cursor"):WordRequest.PlaceIn(place);
            if(place!="" && at==null || !Plain(q,intoWord.Called,at?.Heading??""))return null;
            return intoWord with{To=FrontApp.Word,New=m.Groups["new"].Success,Place=at};
        }
        // On a slide that is there, or on a new one.
        m=M(q,Verb+Source+@" (?:in|into|to|on|onto) (?<slide>(?:the |this )?(?:(?:current|first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth|last|next|previous) )?slide(?: (?:number )?\w+)?)(?: (?:in|of) "+The+Decks+")?$");
        if(m.Success && From(m,front) is {} onSlide && SlideRequest.At(m.Groups["slide"].Value) is {} spot)return Plain(q,onSlide.Called)?onSlide with{To=FrontApp.PowerPoint,On=spot}:null;
        m=M(q,Verb+Source+@" (?:in|into|to|on|onto) (?:(?:(?:a|another) (?:new )?|the next new |a separate )slide(?: (?:in|of) (?:(?<new>a new) |"+The+")"+Decks+")?|(?:(?<new>(?:a )?new) |"+The+@")"+Decks+")(?: "+Title+")?(?: "+SlidePlace+")?$");
        if(!m.Success)m=M(q,@"^(?:make|create|add|build|insert|give me|do)(?: me)? (?:a |an |another |one )?(?:new )?(?:power ?point )?slide(?: "+Title+")?(?: (?:from|with|out of|of|for|using|showing|that shows)) "+Source+"(?: in "+The+Decks+")?(?: "+Title.Replace("title>","title2>")+")?(?: "+SlidePlace+")?$");
        if(!m.Success)m=M(q,@"^(?:turn|make|convert) "+Source+@" (?:into|to) (?:a |another )?(?:new )?(?:power ?point )?slide(?: "+Title+")?(?: "+SlidePlace+")?$");
        if(m.Success && From(m,front) is {} newSlide){
            if(HoldsMore(m.Groups["title"].Value) || HoldsMore(m.Groups["title2"].Value) || HoldsMore(m.Groups["called"].Value))return null;
            string title=Clean(m.Groups["title"].Success?m.Groups["title"].Value:m.Groups["title2"].Value);
            // "This chart called Sales": the chart is the one that is chosen, so the name is for the slide.
            if(title=="" && newSlide.Called!="" && Is(m.Groups["chart"].Value,"^(?:this|that) ")){title=newSlide.Called;newSlide=newSlide with{Called=""};}
            SlideSpot? by=m.Groups["by"].Success?SlideRequest.At(m.Groups["by"].Value):null;
            if(m.Groups["by"].Success && by==null || !Plain(q,newSlide.Called,title))return null;
            return newSlide with{To=FrontApp.PowerPoint,New=m.Groups["new"].Success,Text=title,By=by,Where=by!=null?m.Groups["side"].Value.ToLowerInvariant():m.Groups["edge"].Success?m.Groups["edge"].Value.Equals("end",StringComparison.OrdinalIgnoreCase)?"end":"start":""};
        }
        // "Insert the table from Excel here", in the program that gets it.
        if(front is not (FrontApp.Word or FrontApp.PowerPoint))return null;
        m=M(q,Verb+Source+"(?: here| at the cursor)?$");
        return m.Success && m.Groups["sheet"].Success && From(m,front) is {} here && Plain(q,here.Called)?front==FrontApp.Word?here with{To=front,Place=new("cursor")}:here with{To=front,On=new("this")}:null;
    }
    /// <summary>What is brought. Without Excel in front, the words have to name Excel or a sheet, because a document has tables of its own.</summary>
    static AcrossJob? From(Match m,FrontApp front)
    {
        if(front!=FrontApp.Excel && !m.Groups["sheet"].Success)return null;
        var job=new AcrossJob(AcrossKind.Bring);
        if(m.Groups["chart"].Success)return job with{Chart=true,Called=Clean(m.Groups["called"].Value)};
        if(m.Groups["this"].Success)return job;
        if(m.Groups["range"].Success)return ExcelRequest.At(m.Groups["range"].Value) is {Kind:"cells"} cells?job with{From=cells}:null;
        if(m.Groups["whole"].Success)return job with{From=new("table")};
        return job with{From=new(m.Groups["picked"].Success || m.Groups["some"].Success?"selection":"table")};
    }

    // ---- PDF, and showing where it went
    const string Known=@"(?<folder>desktop|downloads|documents|pictures|one ?drive)";
    static AcrossJob? Pdf(string q,FrontApp front,bool alone)
    {
        const string sheet="(?:"+Sheets+")",it=@"(?:(?<it>it|this|that|(?:the |this |my )?file)|(?:the |this |my )?(?:whole )?(?:(?<word>"+Words+")|(?<deck>"+Decks+")|(?<sheet>"+sheet+")))",pdf=@"(?:a |an )?pdf(?: file)?";
        var m=M(q,"^(?:save|export|convert|turn|make|print|store)(?: "+it+")? (?:as|to|into) "+pdf+"(?<rest> .+)?$");
        if(!m.Success)m=M(q,"^(?:save|export|put|store) "+it+"(?<rest> (?:on|in|to|into|onto) (?:my |the )?"+Known+"(?: folder)?) as "+pdf+"(?<rest2> .+)?$");
        if(!m.Success)m=M(q,"^(?:make|create|save|export|put) "+pdf+" (?:of|from|out of) "+it+"(?<rest> .+)?$");
        if(!m.Success)return null;
        var app=m.Groups["word"].Success?FrontApp.Word:m.Groups["deck"].Success?FrontApp.PowerPoint:m.Groups["sheet"].Success?FrontApp.Excel:front;
        // A file in a folder has to be opened first, and a page in a browser is printed.
        if(app is not (FrontApp.Word or FrontApp.PowerPoint or FrontApp.Excel) || front==FrontApp.Browser)return null;
        string rest=(m.Groups["rest"].Value+m.Groups["rest2"].Value).Trim(),folder="",name="";
        const string place=@"(?:on|in|to|into|onto) (?:my |the )?"+Known+"(?: folder)?",called=@"(?:(?:and )?(?:as|called|named|with the name|under the name|name it|call it) (?<name>[""“][^""“”]+[""”]|.{1,100}?))";
        if(rest!=""){
            var r=M(rest,"^(?:"+place+"(?: "+called+")?|"+called+"(?: "+place+")?)$");
            if(!r.Success)return null;
            if(HoldsMore(r.Groups["name"].Value))return null;
            folder=r.Groups["folder"].Value.ToLowerInvariant().Replace(" ","");name=Clean(r.Groups["name"].Value);
            // "Called Trip in the Holiday folder": that folder isn't known here, and it is no part of the name.
            if(name!="" && !r.Groups["name"].Value.StartsWith('"') && Is(name,@" (?:in|on|to|into) (?:the |my |a |this ).+$"))return null;
        }
        // Beside the document is what Word and PowerPoint do themselves.
        if(alone && rest=="" && app!=FrontApp.Excel && (app==front || DrewOrbit.Office.Read(q,front)!=null) || !Plain(q,name))return null;
        return new(AcrossKind.Pdf){To=app,Folder=folder,Text=name};
    }
    static AcrossJob? Open(string q)=>
        Is(q,@"^(?:open|show(?: me)?|go to)(?: up)? (?:the |that |its |my )?(?:(?:desktop|downloads|documents|pictures) )?folder(?: (?:it['’]?s in|it is in|where it is|with it|with the pdf|there|for me))?$|^show(?: me)? where it is$")?new(AcrossKind.OpenFolder):
        Is(q,@"^(?:open|show(?: me)?)(?: up)? (?:it|that|the (?:new )?(?:pdf|file)(?: file)?)$")?new(AcrossKind.OpenFile):null;

    // ---- File names from a sheet
    static AcrossJob? Rename(string q,FrontApp front,DateTime now)
    {
        const string column=@"(?:(?:the )?column (?<col>[a-z]{1,2})|(?:the |a )?(?<head>(?!same\b|right\b)[\w ]{1,40}?) column)",sheet=@"(?:the |this |my |that |an? )?(?:open )?(?<sheet>"+Sheets+")";
        const string cells=@"(?<sel>(?:the |these |those |my )?(?:selected|highlighted|marked) (?:cells|names|column|list)|(?:the )?selection)";
        const string names=@"(?:(?:the |these |those |its |their )?(?:new |file |right |proper )*(?:names?|titles?|list|values?|cells)(?: of (?:the )?files)? (?:in|from|on|of) (?:"+column+"(?: (?:in|of|on|from) "+sheet+")?|"+cells+"(?: (?:in|of|on|from) "+sheet+")?|"+sheet+")|"+column+"(?: (?:in|of|on|from) "+sheet+")?|"+cells+"(?: (?:in|of|on|from) "+sheet+")?|"+sheet+")";
        var m=M(q,@"^(?:rename|name|call) (?:all (?:of )?)?(?<files>.+?) (?<way>from|using|with|after|to|by|based on|according to|as in|like(?: in)?|to match) "+names+"$");
        if(!m.Success)m=M(q,@"^give (?:all (?:of )?)?(?<files>.+?) (?=(?:the|their|its|these|those|new|file) )"+names+"$");
        // Without a sheet, "the name column" and "the selection" could be in File Explorer.
        if(!m.Success || !m.Groups["sheet"].Success && !m.Groups["col"].Success && front!=FrontApp.Excel)return null;
        // "Rename the file to Sheet" gives the name itself.
        if(m.Groups["way"].Value.ToLowerInvariant() is "to" or "after" && !m.Groups["col"].Success && !m.Groups["head"].Success && !m.Groups["sel"].Success && !Is(q,@"\b(?:names?|titles?|list|values?|cells) (?:of (?:the )?files )?(?:in|from|on|of)\b"))return null;
        string said=m.Groups["files"].Value;
        var files=Is(said,"^(?:the |these |those |my |this |that )?files?(?: (?:in|from) (?:the|this|that|my) (?:open )?folder)?$|^(?:these|them|those)$")?new FileSet("selected"):ExplorerRequest.Set(said,now);
        if(files==null || files.Kind=="folder" || !Plain(q))return null;
        Cells? from=m.Groups["col"].Success?ExcelRequest.At("column "+m.Groups["col"].Value):m.Groups["sel"].Success?new("selection"):m.Groups["head"].Success?new("header",Clean(m.Groups["head"].Value)):null;
        return new(AcrossKind.Rename){Files=files with{One=false},From=from};
    }
}
