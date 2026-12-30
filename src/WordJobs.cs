using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>One Word window. Path is empty while the document was never saved. Closed says why it can't be reached, such as Protected View.</summary>
internal sealed record WordView(nint Window,string Name,string Path,bool ReadOnly=false,bool Limited=false,bool Final=false,bool Tracking=false,string Closed="")
{
    internal string Key=>Path==""?Name:Path;
}
/// <summary>
/// The body of a document. Every character stands at its own position in Word: paragraphs end in \r, table cells and
/// rows in \a, and whatever has a position but no text of its own is a Blank. Elsewhere is the text of footnotes, headers and text boxes.
/// </summary>
internal sealed record WordText(string Text,WordHead[] Heads,(int Start,int End)[] Tables,string Elsewhere="")
{
    internal const char Blank='\uFFFC';
}
internal readonly record struct WordHead(int Start,int End,int Level);
/// <summary>The style and the direct formatting of one paragraph. Null values were mixed, so they can't be written back.</summary>
internal sealed record WordShape(string Style,bool List,double?[] Paragraph,string? Font,double?[] Letters)
{
    internal bool Whole=>!List && Font!=null && Paragraph.Concat(Letters).All(v=>v!=null);
    internal bool Same(WordShape o)=>Style==o.Style && List==o.List && Font==o.Font && Paragraph.SequenceEqual(o.Paragraph) && Letters.SequenceEqual(o.Letters);
}
/// <summary>One comment, without the replies to it. Index is its place in Word's own list.</summary>
internal sealed record WordNote(int Index,string Author,string Text,string On,int Start,bool Done,int Replies=0);

/// <summary>Everything the Word jobs need from Word. Tests replace it. Errors are InvalidOperationException in plain words.</summary>
internal interface IWord
{
    /// <summary>The name that people know the program by.</summary>
    string Program=>"Word";
    /// <summary>Why there is nothing to work with, or null: not installed, or not open.</summary>
    string? Missing();
    WordView[] Open();
    WordText Look(WordView view);
    /// <summary>Where the cursor is, or -1 outside the body, such as in a footnote.</summary>
    int Cursor(WordView view);
    WordShape Shape(WordView view,int start,int end);
    void Style(WordView view,int start,int end,int style);
    /// <summary>Writes a style and formatting back. Only for a shape that is Whole.</summary>
    void Reshape(WordView view,int start,int end,WordShape shape);
    /// <summary>True when the text has one look and no bookmark, so writing it again gives the same.</summary>
    bool Even(WordView view,int start,int end);
    /// <summary>Replaces text after a look that the old text is still there.</summary>
    void Put(WordView view,int start,int end,string old,string text);
    void Insert(WordView view,int at,string text);
    /// <summary>Gives new paragraphs a style without the formatting of their neighbour, and makes them a list: "", "bullets" or "numbers".</summary>
    void Fresh(WordView view,int start,int end,int style,string list);
    void Table(WordView view,int at,int rows,int cols);
    /// <summary>Fills the new table that begins at this place. Titled means that its first row names the columns.</summary>
    void Fill(WordView view,int at,string[][] cells,bool titled)=>throw new InvalidOperationException("I can’t fill a table here.");
    /// <summary>Puts a picture in the line at this place, no wider than the page.</summary>
    void Picture(WordView view,int at,string path,string alt)=>throw new InvalidOperationException("I can’t put a picture in here.");
    void Break(WordView view,int at);
    void Remove(WordView view,int start,int end);
    /// <summary>The first paragraph with Word's Title style.</summary>
    (int Start,int End)? Title(WordView view);
    TextLook Letters(WordView view,int start,int end);
    /// <summary>Sets only what the look names.</summary>
    void Dress(WordView view,int start,int end,TextLook look);
    /// <summary>A header or footer already has a page number.</summary>
    bool Numbered(WordView view);
    void Number(WordView view,bool top,int align);
    /// <summary>Takes away the page numbers of a document that had none before.</summary>
    void Unnumber(WordView view);
    void Go(WordView view,int start,int end);
    void GoPage(WordView view,int page);
    int Page(WordView view);
    (int Words,int Pages) Size(WordView view);
    WordNote[] Notes(WordView view);
    void AddNote(WordView view,int start,int end,string text);
    void DropNote(WordView view,WordNote note);
    void DropNotes(WordView view);
    void Resolve(WordView view,WordNote note,bool done);
    void Track(WordView view,bool on);
    int Changes(WordView view);
    void Settle(WordView view,bool accept);
    void Save(WordView view);
    /// <summary>When the file was last written and its size, or null when there is none.</summary>
    string? Stamp(string path);
    void Pdf(WordView view,string path);
    string New();
    /// <summary>With a name: what follows is one step for Ctrl+Z in Word. With null: that step ends. It never fails.</summary>
    void Group(WordView view,string? name);
}

/// <summary>
/// Plans and carries out jobs in Word. It works on the document's text by position, so nothing that is spoken is
/// read as a search code, and it compares the whole text before and after every change.
/// </summary>
internal sealed class WordJobs(IWord app,nint front):IOfficeJobs
{
    internal const int Most=2000;
    string CtrlZ=>"use Undo in "+app.Program;
    const string Moved="The document changed after I looked, so I changed nothing.";
    static string Quote(string s,int most=60)=>ExcelJobs.Quote(s.Replace(WordText.Blank,' '),most);
    static string Count(int n,string one,string? many=null)=>n==1?"1 "+one:n.ToString("N0",System.Globalization.CultureInfo.InvariantCulture)+" "+(many??one+"s");

    public (string Why,bool New)? Missing()=>app.Missing() is {} why?(why,!why.Contains("installed")):null;
    public nint WindowOf(string name)=>app.Open().FirstOrDefault(v=>v.Name==name)?.Window??0;
    public DirectStep Prepare(OfficeJob any)
    {
        if(any is not WordJob job)return DirectStep.Other;
        string? missing=app.Missing();
        if(job.Verb==WordVerb.New){
            if(missing!=null && missing.Contains("installed"))return DirectStep.Say(missing);
            return new(){Summary=$"Start a new {app.Program} document?",Button="Create",Run=gate=>Office.Simple("make a new document",gate,"document",()=>{
                string name=app.New();
                return ($"{Quote(name)} is open and empty. It isn’t saved yet.",Office.Change(name,"",new($"made a new {app.Program} document",Why:"close it without saving if you don’t want it")));})};
        }
        if(missing!=null)return DirectStep.Say(missing);
        var views=app.Open();
        if(views.FirstOrDefault(v=>v.Window==front) is {} here)return On(job,here);
        if(views.Length==0)return DirectStep.Say($"I can’t reach a document in {app.Program}. Open it first, then ask again.");
        if(views.Length==1)return On(job,views[0]);
        // Two windows on one document are still one document.
        var usable=views.Where(v=>v.Closed=="").DistinctBy(v=>v.Key,StringComparer.OrdinalIgnoreCase).ToArray();
        if(usable.Length==0)return DirectStep.Say(views[0].Closed);
        if(usable.Length==1 && views.All(v=>v.Closed==""))return On(job,usable[0]);
        return Pick("Which document do you mean",usable,v=>v.Name,v=>On(job,v));
    }
    static DirectStep Pick<T>(string question,T[] all,Func<T,string> label,Func<T,DirectStep> next)=>new(){
        Question=question+": "+string.Join(", ",all.Take(6).Select((v,i)=>$"{i+1}. {Quote(label(v))}"))+"?"+(all.Length>6?$" There are {all.Length-6} more, so you can also ask again with more of the words.":""),
        Choices=all.Take(6).Select(v=>(label(v),(Func<DirectStep>)(()=>next(v)))).ToArray()};
    DirectStep On(WordJob job,WordView view)
    {
        if(view.Closed!="")return DirectStep.Say(view.Closed);
        if(job.Verb is not (WordVerb.Find or WordVerb.Go or WordVerb.GoPage or WordVerb.Size or WordVerb.Headings or WordVerb.Notes or WordVerb.Changes or WordVerb.Save or WordVerb.Pdf) && Locked(view) is {} why)return DirectStep.Say(why);
        return job.Verb switch{
            WordVerb.Replace=>Replace(job,view),WordVerb.Find=>Find(job,view),WordVerb.Style=>Style(job,view),WordVerb.Go=>Go(job,view),WordVerb.GoPage=>GoPage(job,view),
            WordVerb.Paragraph or WordVerb.Heading or WordVerb.Bullets or WordVerb.Numbers or WordVerb.Table or WordVerb.Picture or WordVerb.Break=>Insert(job,view),
            WordVerb.Size=>Size(view),WordVerb.Headings=>Headings(view),WordVerb.Notes=>Notes(view),WordVerb.AddNote=>AddNote(job,view),WordVerb.DropNotes=>DropNotes(job,view),WordVerb.Resolve=>Resolve(job,view),
            WordVerb.Track=>Track(job,view),WordVerb.Changes=>Changes(view),WordVerb.Accept or WordVerb.Reject=>Settle(job,view),
            WordVerb.Save=>Save(view),WordVerb.Pdf=>Pdf(job,view),WordVerb.DropSection or WordVerb.DropParagraph=>Drop(job,view),WordVerb.Look=>Look(job,view),WordVerb.PageNumbers=>PageNumbers(job,view),_=>DirectStep.Other};
    }
    string? Locked(WordView view)=>view.Limited?$"{Quote(view.Name)} is protected with editing restrictions, so I left it alone.":view.Final?$"{Quote(view.Name)} is marked as final. Choose Edit Anyway in {app.Program} first.":
        view.ReadOnly?$"{Quote(view.Name)} is open as read-only, so I left it alone. Save a copy first, then ask again.":null;

    // ---- Looking again
    /// <summary>The same document in its window now. It must still allow changes.</summary>
    WordView Again(WordView view,bool change=true)
    {
        var now=app.Open().FirstOrDefault(v=>v.Window==view.Window && v.Closed=="" && v.Key.Equals(view.Key,StringComparison.OrdinalIgnoreCase))??throw new InvalidOperationException("That document is no longer open in the same window, so I changed nothing.");
        return change && Locked(now) is {} why?throw new InvalidOperationException(why):now;
    }
    WordView Again(WordView view,WordText seen){var now=Again(view);return app.Look(now).Text==seen.Text && now.Tracking==view.Tracking?now:throw new InvalidOperationException(Moved);}
    /// <summary>For what follows a change: a failure must not sound as if nothing happened.</summary>
    static T After<T>(string done,Func<T> work){try{return work();}catch(ChangedAnyway){throw;}catch(InvalidOperationException e){throw new ChangedAnyway(done+" "+e.Message);}}
    static void After(string done,Action work)=>After(done,()=>{work();return 0;});
    /// <summary>With Track Changes on, removed text stays in the document as a Blank.</summary>
    static bool Alike(string now,string want,bool tracking)=>now==want || tracking && now.Replace(WordText.Blank.ToString(),"")==want.Replace(WordText.Blank.ToString(),"");
    const string Tracked=" Track Changes is on, so it is marked as a tracked change.";
    T Together<T>(WordView view,string name,Func<T> work){app.Group(view,"Godview: "+name);try{return work();}finally{app.Group(view,null);}}

    // ---- Undo
    /// <summary>
    /// Finds ranges again after the person typed in one part of the document. Null when they touched a range, or
    /// changed the document in several places around one.
    /// </summary>
    internal static (int Start,int End)[]? Relocate(string then,string now,(int Start,int End)[] ranges)
    {
        int most=Math.Min(then.Length,now.Length),head=0,tail=0;
        while(head<most && then[head]==now[head])head++;
        while(tail<most-head && then[^(tail+1)]==now[^(tail+1)])tail++;
        int by=now.Length-then.Length;
        var found=ranges.Select(r=>r.End<=head?r:r.Start>=then.Length-tail?(r.Start+by,r.End+by):(-1,-1)).ToArray();
        return found.Any(r=>r.Item1<0)?null:found;
    }
    WordView? Known(string key)=>app.Open().FirstOrDefault(v=>v.Closed=="" && v.Key.Equals(key,StringComparison.OrdinalIgnoreCase));
    const string Gone="that document isn’t open any more",Edited="that part of the document was changed since";
    /// <summary>Opens the way back: finds the document and the ranges, and lets the act put things back.</summary>
    Func<string?> Back(string key,string then,(int Start,int End)[] ranges,string name,Func<WordView,(int Start,int End)[],string,string?> act,bool beside=false)=>()=>{
        if(Known(key) is not {} view)return Gone;
        if(Locked(view)!=null)return "the document can’t be changed now";
        if(view.Tracking)return $"Track Changes was turned on since, so use Undo in {app.Program}";
        string now=app.Look(view).Text;
        // Words typed right beside something new may belong to it, such as text in the first cell of a table.
        int more=beside?1:0;
        var wide=ranges.Select(r=>(Math.Max(0,r.Start-more),Math.Min(then.Length,r.End+more))).ToArray();
        return Relocate(then,now,wide)?.Select((r,i)=>(Start:r.Start+ranges[i].Start-wide[i].Item1,End:r.End-(wide[i].Item2-ranges[i].End))).ToArray() is not {} found?Edited:Together(view,"undo "+name,()=>act(view,found,now));
    };

    // ---- Finding text
    /// <summary>Curly and straight quotes, and special spaces and hyphens, count as the same. Field codes are never text.</summary>
    internal static string Plain(string text)
    {
        var plain=new StringBuilder(text.Length);var codes=new Stack<bool>();
        foreach(char c in text){
            if(c=='\x13')codes.Push(true);
            else if(c=='\x14' && codes.Count>0){codes.Pop();codes.Push(false);}
            else if(c=='\x15' && codes.Count>0)codes.Pop();
            plain.Append(codes.Contains(true)?WordText.Blank:c switch{'‘' or '’'=>'\'','“' or '”'=>'"','\u00A0' or '\u202F'=>' ','\x1E' or '\u2011'=>'-',_=>c});
        }
        return plain.ToString();
    }
    static bool Part(char c)=>char.IsLetterOrDigit(c) || c=='_' || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.NonSpacingMark;
    /// <summary>Whole words when the text begins and ends with a letter or digit.</summary>
    internal static (int Start,int End)[] Hits(string text,string find,bool exact)
    {
        text=Plain(text);find=Plain(find);
        var hits=new List<(int,int)>();
        if(find=="")return [];
        for(int i=0;(i=text.IndexOf(find,i,exact?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase))>=0;){
            int end=i+find.Length;
            if(Part(find[0]) && i>0 && Part(text[i-1]) || Part(find[^1]) && end<text.Length && Part(text[end]))i++;
            else{hits.Add((i,end));i=end;}
        }
        return hits.ToArray();
    }
    /// <summary>"Color" for "Colour" at the start of a sentence, as Word itself does it.</summary>
    internal static string Fit(string old,string find,string text,bool exact)
    {
        if(exact || find.Any(char.IsUpper) || text.Any(char.IsUpper) || !char.IsUpper(old[0]))return text;
        return old.Count(char.IsLetter)>1 && !old.Any(char.IsLower)?text.ToUpperInvariant():char.ToUpperInvariant(text[0])+text[1..];
    }
    static (int Start,int End)[] Paragraphs(string text)
    {
        var all=new List<(int,int)>();
        for(int at=0;at<text.Length;){int end=text.IndexOfAny(['\r','\a'],at);end=end<0?text.Length:end+1;all.Add((at,end));at=end;}
        return all.ToArray();
    }
    static string Words(string text,(int Start,int End) p)=>Regex.Replace(Regex.Replace(Plain(text[p.Start..p.End]),"[\x01\x02\x05\uFFFC]+",""),"[\\x00-\\x20]+"," ").Trim();
    /// <summary>What a found place looks like in a question.</summary>
    static string Around(string text,(int Start,int End) hit)
    {
        int from=Math.Max(text.LastIndexOfAny(['\r','\a'],Math.Max(0,hit.Start-1))+1,hit.Start-20),to=text.IndexOfAny(['\r','\a'],hit.End);
        return Words(text,(Math.Min(from,hit.Start),Math.Min(to<0?text.Length:to,hit.End+30)));
    }
    static DirectStep NotFound(string text)=>DirectStep.Say($"I didn’t find {Quote(text)} in the document.");

    DirectStep Heading(string name,WordText seen,Func<WordHead,DirectStep> then)
    {
        string want=FileRequest.Fold(name);string[] parts=want.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        string Title(WordHead h)=>Words(seen.Text,(h.Start,h.End));
        var heads=seen.Heads.Where(h=>Title(h)!="").ToArray();
        var fit=heads.Where(h=>want!="" && FileRequest.Fold(Title(h))==want).ToArray();
        if(fit.Length==0 && parts.Length>0)fit=heads.Where(h=>parts.All(p=>FileRequest.Names(Title(h),p))).ToArray();
        if(fit.Length==1)return then(fit[0]);
        if(fit.Length>1)return Pick("Which heading do you mean",fit,Title,then);
        return DirectStep.Say(heads.Length==0?"This document has no headings. I look for paragraphs with a Heading style.":$"I found no heading called {Quote(name)}. The headings are {string.Join(", ",heads.Take(8).Select(h=>Quote(Title(h),40)))}{(heads.Length>8?$" and {heads.Length-8} more":"")}.");
    }
    /// <summary>A paragraph by its whole text or its first words.</summary>
    DirectStep Paragraph(WordSpot at,WordText seen,Func<(int Start,int End),DirectStep> then)
    {
        string want=FileRequest.Fold(at.Text);
        if(want=="")return DirectStep.Say("Say the first words of the paragraph.");
        var all=Paragraphs(seen.Text).Select(p=>(P:p,Text:FileRequest.Fold(Words(seen.Text,p)))).ToArray();
        var fit=all.Where(p=>p.Text==want).ToArray();
        // A whole line is what a heading was made from. Beyond that, the first words will do.
        if(at.Kind=="starts" || fit.Length==0)fit=all.Where(p=>p.Text==want || p.Text.StartsWith(want+" ",StringComparison.Ordinal)).ToArray();
        if(fit.Length==1)return then(fit[0].P);
        if(fit.Length>1)return Pick("Which paragraph do you mean",fit.Select(f=>f.P).ToArray(),p=>{string t=Words(seen.Text,p);return t.Length>60?t[..60]:t;},then);
        return Hits(seen.Text,at.Text,false).Length>0?DirectStep.Say($"{Quote(at.Text)} is inside a longer paragraph, and I can only do that for a whole one. Say how the paragraph starts."):DirectStep.Say($"I found no paragraph that starts with {Quote(at.Text)}.");
    }

    DirectStep Find(WordJob job,WordView view)
    {
        var seen=app.Look(view);string find=job.At!.Text;
        var hits=Hits(seen.Text,find,job.Case);
        string also=Also(seen,job);
        if(hits.Length==0)return also==""?NotFound(find):DirectStep.Say($"I didn’t find {Quote(find)} in the main text.{also}");
        return new(){Summary=$"Go to {Quote(find)}?",Run=gate=>Office.Simple("find "+Quote(find),gate,Quote(find),()=>{
            var now=Again(view,false);
            if(app.Look(now).Text!=seen.Text)throw new InvalidOperationException("The document changed while I was looking. Ask again.");
            app.Go(now,hits[0].Start,hits[0].End);
            return ($"I found {Quote(find)} {(hits.Length==1?"once. It":Count(hits.Length,"time")+". The first one")} is selected.{also}",null);
        })};
    }
    static string Also(WordText seen,WordJob job)=>Hits(seen.Elsewhere,job.At!.Text,job.Case).Length>0?" It is also in a header, footer, note or text box, which I leave alone.":"";

    DirectStep Replace(WordJob job,WordView view)
    {
        var seen=app.Look(view);string find=job.At!.Text,with=job.Text;
        var hits=Hits(seen.Text,find,job.Case).Select(h=>(h.Start,h.End,Old:seen.Text[h.Start..h.End],New:Fit(seen.Text[h.Start..h.End],find,with,job.Case))).ToArray();
        string also=Also(seen,job);
        if(hits.Length==0)return also==""?NotFound(find):DirectStep.Say($"I didn’t find {Quote(find)} in the main text.{also}");
        hits=hits.Where(h=>h.Old!=h.New).ToArray();
        if(hits.Length==0)return DirectStep.Answer("That is what it already says everywhere.");
        if(hits.Length>Most)return DirectStep.Say($"{Quote(find)} is there {hits.Length:N0} times. I replace up to {Most:N0} at a time.");
        return new(){Summary=$"Replace {Quote(find)} with {Quote(with)} in {Count(hits.Length,"place")}?",Button="Replace",Run=gate=>{
            var run=new JobRun($"replace {Quote(find)} with {Quote(with)}",gate);string name=Quote(find),done="";
            int from=hits.Length;bool even=true;string? why=null;
            if(!run.Next(name))return (run.Report(_=>"Stopped. Nothing was changed."),run.Reason);
            WordView now;
            try{now=Again(view,seen);}catch(InvalidOperationException e){run.Failed(name,e.Message);return (run.Report(_=>e.Message),null);}
            Together(now,"replace all",()=>{
                // From the last one back, so the earlier ones keep their positions.
                for(int i=hits.Length-1;i>=0;i--){
                    if(i<hits.Length-1 && !run.Next(name))break;
                    try{
                        var h=hits[i];
                        bool same=app.Even(now,h.Start,h.End);
                        app.Put(now,h.Start,h.End,h.Old,h.New);from=i;even&=same;
                    }catch(InvalidOperationException e){why=e.Message;break;}
                }
                return 0;
            });
            var made=hits[from..];
            if(made.Length==0){if(why!=null)run.Failed(name,why);return (run.Report(_=>run.Stopped?"Stopped. Nothing was changed.":why!),run.Reason);}
            var want=new StringBuilder();var ranges=new List<(int Start,int End)>();int at=0;
            foreach(var h in made){want.Append(seen.Text,at,h.Start-at);ranges.Add((want.Length,want.Length+h.New.Length));want.Append(h.New);at=h.End;}
            want.Append(seen.Text,at,seen.Text.Length-at);string expect=want.ToString();
            string did=$"replaced {Quote(find)} with {Quote(with)} in {Count(made.Length,"place")}";
            OfficeUndo undo;
            try{
                bool right=Alike(app.Look(now).Text,expect,now.Tracking);
                if(!right)why??="Some of the text isn’t what I expected, so please check it.";
                undo=now.Tracking?new(did,Why:"reject the tracked changes, or "+CtrlZ):!right?new(did,Why:CtrlZ):!even?new(did,Why:"some of it had more than one look or a bookmark, so "+CtrlZ):
                    new(did,Back(now.Key,expect,ranges.ToArray(),"replace all",(v,r,text)=>PutBack(v,r,text,made.Select(h=>h.Old).ToArray())));
            }catch(InvalidOperationException e){why??="I couldn’t check the result. "+e.Message;undo=new(did,Why:CtrlZ);}
            var change=Office.Change(now.Key,"",undo);
            done=$"{(made.Length==hits.Length?"Replaced":$"Replaced {made.Length:N0} of {hits.Length:N0}:")} {Quote(find)} with {Quote(with)}{(made.Length==hits.Length?" in "+Count(made.Length,"place"):"")}.{(now.Tracking?" Track Changes is on, so they are marked as tracked changes.":"")}";
            if(why!=null)run.Failed(name,why,change);else run.Done(name,change);
            return (run.Report(_=>(run.Stopped?"Stopped. ":"")+done+(why!=null?" "+why:run.Stopped?"":also)),run.Reason);
        }};
    }
    string? PutBack(WordView view,(int Start,int End)[] ranges,string now,string[] old)
    {
        var want=new StringBuilder();int at=0,left=ranges.Length;
        for(int i=0;i<ranges.Length;i++){want.Append(now,at,ranges[i].Start-at).Append(old[i]);at=ranges[i].End;}
        want.Append(now,at,now.Length-at);
        try{for(int i=ranges.Length-1;i>=0;i--){app.Put(view,ranges[i].Start,ranges[i].End,now[ranges[i].Start..ranges[i].End],old[i]);left--;}}
        catch(InvalidOperationException e){return left==ranges.Length?e.Message.TrimEnd('.'):$"I put back {ranges.Length-left:N0} of {ranges.Length:N0}, and then {app.Program} stopped me. {e.Message.TrimEnd('.')}";}
        return app.Look(view).Text==want.ToString()?null:"I put the old text back, but the document isn’t quite as it was. Please check it";
    }

    // ---- Looks
    DirectStep Look(WordJob job,WordView view)
    {
        var seen=app.Look(view);var ask=job.Look!;
        DirectStep At((int Start,int End)[] ranges,string name,string now)
        {
            ranges=ranges.Where(r=>r.End>r.Start).ToArray();
            if(ranges.Length==0)return DirectStep.Say("There is no text there yet.");
            if(ranges.Length>Most)return DirectStep.Say($"That is in {ranges.Length:N0} places. I change up to {Most:N0} at a time.");
            var change=Looks.Change(ask);
            int calls=0;var before=Looks.Parts(seen.Text,ranges,change,(from,to)=>app.Letters(view,from,to),ref calls);
            if(before==null && ask.Grow!=0)return DirectStep.Say($"{name} has too many different sizes for me to change them one by one. Say one size, such as “size 14”.");
            var work=(before??ranges.Select(r=>(r.Start,r.End,Look:new TextLook())).ToArray()).Select(r=>(r.Start,r.End,r.Look,New:Looks.New(ask,r.Look))).ToArray();
            if(before!=null && work.All(w=>w.Look.Same(w.New)))return DirectStep.Answer($"{name} {now.Replace("now","already")} {ask.Said}.");
            string told=Looks.Told(ask,work.Select(w=>w.New));
            return new(){Summary=$"Make {Lower(name)} {ask.Said}?",Button="Change",Run=gate=>Office.Simple($"make {Lower(name)} {ask.Said}",gate,Lower(name),()=>{
                var live=Again(view,seen);int done=0;
                Together(live,ask.Said,()=>{
                    foreach(var w in work){
                        if(done>0)After("Part of it changed.",()=>app.Dress(live,w.Start,w.End,w.New));else app.Dress(live,w.Start,w.End,w.New);
                        done++;
                    }
                    return 0;
                });
                string did=$"made {Lower(name)} {ask.Said}";
                bool right=After("It changed, but I couldn’t check it.",()=>work.Take(40).All(w=>app.Letters(live,w.Start,w.End).Of(w.New).Same(w.New)));
                var undo=live.Tracking?new(did,Why:"reject the tracked change, or "+CtrlZ):before==null || !right?new(did,Why:CtrlZ):new OfficeUndo(did,Back(live.Key,seen.Text,work.Select(w=>(w.Start,w.End)).ToArray(),"the look",(v,r,_)=>{
                    for(int i=0;i<r.Length;i++)if(!app.Letters(v,r[i].Start,r[i].End).Of(work[i].New).Same(work[i].New))return "its look was changed since";
                    for(int i=r.Length-1;i>=0;i--)app.Dress(v,r[i].Start,r[i].End,work[i].Look);
                    for(int i=0;i<Math.Min(40,r.Length);i++)if(!app.Letters(v,r[i].Start,r[i].End).Of(work[i].New).Same(work[i].Look))return "I put the old look back, but it isn’t quite as it was. Please check it";
                    return null;
                }));
                var made=Office.Change(live.Key,Lower(name),undo);
                return ($"{name} {now} {told}.{(right?"":" It doesn’t look quite as you said, so please check it.")}{(live.Tracking?Tracked:"")}",made);
            })};
        }
        static string Lower(string s)=>s[0]=='T' || s[0]=='A'?char.ToLowerInvariant(s[0])+s[1..]:s;
        switch(job.At!.Kind){
            case "title":{
                if(app.Title(view) is {} title)return At([title],$"The title {Quote(Words(seen.Text,title))}","is now");
                var first=Paragraphs(seen.Text).Take(30).FirstOrDefault(p=>Words(seen.Text,p)!="");
                string line=first.End==0?"":Words(seen.Text,first);
                // Without a Title style, a short first line is what a person calls the title.
                return line=="" || line.Length>120 || line[^1] is '.' or ',' or ':' && line.Contains(' ') || Inside(seen,first.Start)?DirectStep.Say("I can’t tell which line is the title. Say its words, for example: make the heading Budget bold."):At([first],$"The first line {Quote(line)}","is now");
            }
            case "headings":{
                var heads=seen.Heads.Where(h=>(job.At.Number==0 || h.Level==job.At.Number) && Words(seen.Text,(h.Start,h.End))!="").ToArray();
                return heads.Length==0?DirectStep.Say(job.At.Number==0?"This document has no headings. I look for paragraphs with a Heading style.":$"This document has no headings of level {job.At.Number}."):
                    At(heads.Select(h=>(h.Start,h.End)).ToArray(),heads.Length==1?"The only heading":$"All {heads.Length} headings",heads.Length==1?"is now":"are now");
            }
            case "all":return At([(0,seen.Text.Length)],"The whole text","is now");
            case "heading":return Heading(job.At.Text,seen,h=>At([(h.Start,h.End)],$"The heading {Quote(Words(seen.Text,(h.Start,h.End)))}","is now"));
            case "starts":return Paragraph(job.At,seen,p=>At([p],$"The paragraph {Quote(Words(seen.Text,p))}","is now"));
            default:{
                var hits=Hits(seen.Text,job.At.Text,false);
                return hits.Length==0?NotFound(job.At.Text):At(hits,Quote(job.At.Text),hits.Length==1?"is now":$"in {hits.Length:N0} places is now");
            }
        }
    }
    DirectStep PageNumbers(WordJob job,WordView view)
    {
        if(app.Numbered(view))return DirectStep.Answer($"{Quote(view.Name)} already has page numbers.");
        string where=(job.On?"at the top":"at the bottom")+job.Level switch{0=>", on the left",2=>", on the right",_=>", in the middle"};
        return new(){Summary=$"Add page numbers {where}?",Button="Add",Run=gate=>Office.Simple("add page numbers",gate,"page numbers",()=>{
            var now=Again(view);
            if(app.Numbered(now))throw new InvalidOperationException("The document has page numbers now, so I changed nothing.");
            Together(now,"page numbers",()=>{app.Number(now,job.On,job.Level);return 0;});
            const string did="added page numbers";
            if(!After("Page numbers were added, but I couldn’t check them.",()=>app.Numbered(now)))throw new InvalidOperationException($"{app.Program} didn’t add the page numbers.");
            return ($"{Quote(now.Name)} has page numbers {where}.",Office.Change(now.Key,"page numbers",new(did,()=>{
                if(Known(now.Key) is not {} open)return Gone;
                if(Locked(open)!=null)return "the document can’t be changed now";
                if(!app.Numbered(open))return "they are gone already";
                Together(open,"undo page numbers",()=>{app.Unnumber(open);return 0;});
                return app.Numbered(open)?$"{app.Program} didn’t take them all away":null;
            })));
        })};
    }

    DirectStep Style(WordJob job,WordView view)
    {
        var seen=app.Look(view);
        return Paragraph(job.At!,seen,p=>{
            string title=Quote(Words(seen.Text,p));
            var before=app.Shape(view,p.Start,p.End);
            return new(){Summary=$"Give {title} the style {job.StyleName}?",Button="Apply",Run=gate=>Office.Simple($"give {title} the style {job.StyleName}",gate,title,()=>{
                var now=Again(view,seen);
                if(!app.Shape(now,p.Start,p.End).Same(before))throw new InvalidOperationException(Moved);
                Together(now,job.StyleName,()=>{app.Style(now,p.Start,p.End,job.Style);return 0;});
                var after=After($"I changed the style, but couldn’t check it.",()=>app.Shape(now,p.Start,p.End));
                if(after.Same(before))return ($"{title} already had the style {job.StyleName}.",null);
                string did=$"gave {title} the style {job.StyleName}";
                var undo=now.Tracking?new(did,Why:"reject the tracked change, or "+CtrlZ):!before.Whole?new(did,Why:"it had its own formatting or was in a list, so "+CtrlZ):new OfficeUndo(did,Back(now.Key,seen.Text,[p],job.StyleName,(v,r,_)=>{
                    if(!app.Shape(v,r[0].Start,r[0].End).Same(after))return "its formatting was changed since";
                    app.Reshape(v,r[0].Start,r[0].End,before);
                    return app.Shape(v,r[0].Start,r[0].End).Same(before)?null:"I put the old style back, but the formatting isn’t quite as it was. Please check it";
                }));
                return ($"{title} now has the style {job.StyleName}."+(now.Tracking?Tracked:""),Office.Change(now.Key,title,undo));
            })};
        });
    }

    DirectStep Go(WordJob job,WordView view)
    {
        var seen=app.Look(view);
        DirectStep To(int at,string said)=>new(){Summary=$"Go to {said}?",Run=gate=>Office.Simple("go to "+said,gate,said,()=>{
            var now=Again(view,false);
            if(app.Look(now).Text!=seen.Text)throw new InvalidOperationException("The document changed while I was looking. Ask again.");
            app.Go(now,at,at);return ($"The cursor is at {said}.",null);})};
        if(job.Place is {} end)return end.Kind=="start"?To(0,"the start"):To(Math.Max(0,seen.Text.Length-1),"the end");
        return Heading(job.At!.Text,seen,h=>To(h.Start,"the heading "+Quote(Words(seen.Text,(h.Start,h.End)))));
    }
    DirectStep GoPage(WordJob job,WordView view)
    {
        int pages=app.Size(view).Pages;
        if(job.Rows>pages)return DirectStep.Say($"The document has only {Count(pages,"page")}.");
        return new(){Summary=$"Go to page {job.Rows}?",Run=gate=>Office.Simple($"go to page {job.Rows}",gate,$"page {job.Rows}",()=>{
            var now=Again(view,false);app.GoPage(now,job.Rows);int at=app.Page(now);
            return at==job.Rows?($"The cursor is on page {job.Rows}.",null):throw new InvalidOperationException($"{app.Program} went to page {at} instead.");})};
    }

    // ---- Adding
    /// <summary>
    /// A place for new paragraphs. Tail: At is just before the mark that ends the paragraph above, so a new mark goes in first.
    /// Otherwise At is where the next paragraph begins.
    /// </summary>
    readonly record struct Gap(int At,bool Tail,string Said,int Level=0);
    static bool Inside(WordText seen,int at)=>seen.Tables.Any(t=>at>=t.Start && at<t.End);
    /// <summary>Text put in front of a table would land in its first cell, so there it goes behind the paragraph above.</summary>
    static Gap Below(WordText seen,int end,string said,int level=0)=>end>=seen.Text.Length || Inside(seen,end)?new(end-1,true,said,level):new(end,false,said,level);
    DirectStep Spot(WordPlace place,WordView view,WordText seen,Func<Gap,DirectStep> then)
    {
        switch(place.Kind){
            case "start":return Inside(seen,0)?DirectStep.Say("The document begins with a table, so I can’t put anything above it."):then(new(0,false,"at the start"));
            case "end":return then(new(seen.Text.Length-1,true,"at the end"));
            case "cursor":{
                int at=app.Cursor(view);
                if(at<0 || at>=seen.Text.Length)return DirectStep.Say("The cursor isn’t in the main text. Click where it should go, or say “at the end”.");
                if(Inside(seen,at))return DirectStep.Say("The cursor is in a table. Click below the table first, or say “at the end”.");
                return then(Below(seen,Paragraphs(seen.Text).First(p=>at<p.End).End,"below the paragraph with the cursor"));
            }
            default:return Heading(place.Heading,seen,h=>{
                string name=Quote(Words(seen.Text,(h.Start,h.End)));
                if(Inside(seen,h.Start))return DirectStep.Say($"The heading {name} is in a table, so I left it alone.");
                int end=place.Kind=="under"?h.End:EndOf(seen,h);
                return then(place.Kind=="under"?Below(seen,end,"right under "+name,h.Level):end>=seen.Text.Length?new(end-1,true,$"at the end of {name}",h.Level):new(end,false,$"at the end of {name}",h.Level));
            });
        }
    }
    static int EndOf(WordText seen,WordHead h)=>seen.Heads.Where(o=>o.Start>h.Start && o.Level<=h.Level && !Inside(seen,o.Start)).Select(o=>o.Start).DefaultIfEmpty(seen.Text.Length).Min();

    DirectStep Insert(WordJob job,WordView view)
    {
        var seen=app.Look(view);
        if(seen.Text.Length==0)return DirectStep.Say("I couldn’t read this document, so I left it alone.");
        if(job.Verb==WordVerb.Table && (job.Rows>500 || job.Cols>63))return DirectStep.Say("I make tables of up to 500 rows and 63 columns.");
        if(job.Verb==WordVerb.Break){
            int at=job.Place!.Kind=="end"?seen.Text.Length-1:app.Cursor(view);
            if(at<0 || at>=seen.Text.Length)return DirectStep.Say("The cursor isn’t in the main text. Click where the new page should start, or say “at the end”.");
            if(Inside(seen,at))return DirectStep.Say("The cursor is in a table. Click below the table first, or say “at the end”.");
            return Break(view,seen,at,job.Place.Kind=="end"?"at the end":"at the cursor");
        }
        return Spot(job.Place!,view,seen,gap=>Lay(job,view,seen,gap));
    }
    DirectStep Break(WordView view,WordText seen,int at,string said)=>new(){Summary=$"Put a page break {said}?",Button="Insert",Run=gate=>Office.Simple("insert a page break",gate,"page break",()=>{
        var now=Again(view,seen);
        if(said!="at the end" && app.Cursor(now)!=at)throw new InvalidOperationException("The cursor moved after I looked, so I changed nothing.");
        Together(now,"page break",()=>{app.Break(now,at);return 0;});
        string text=After("I put the page break in, but couldn’t check it.",()=>app.Look(now).Text);
        // Some documents get a paragraph mark along with the break.
        int n=text.Length-seen.Text.Length;
        if(n is <1 or >2 || text[at..(at+n)].Trim('\r')!="\f" || text.Remove(at,n)!=seen.Text)throw new ChangedAnyway("I put a page break in, but the document isn’t quite what I expected. Please check it.");
        return ($"There is a page break {said} now."+(now.Tracking?Tracked:""),Office.Change(now.Key,said,Undo("put in a page break",now,text,(at,at+n),null)));
    })};
    /// <summary>The paragraph above something new: how its mark looks, and how all of it looks.</summary>
    sealed record Above(int Start,WordShape Mark,WordShape All);
    /// <summary>The way back for something new. The paragraph above gets its own look back, because Word gives it the look of what is removed below it.</summary>
    OfficeUndo Undo(string did,WordView view,string then,(int Start,int End) added,Above? above)=>
        view.Tracking?new(did,Why:"reject the tracked change, or "+CtrlZ):above is {Mark.Whole:false}?new(did,Why:"the paragraph above it has its own formatting, so "+CtrlZ):
        new(did,Back(view.Key,then,[above is {} a?(a.Start,added.End):added],did,(v,r,now)=>{
            // The range begins at the paragraph above when that one has to be set right too.
            int start=r[0].Start+(above is {} b?added.Start-b.Start:0),end=r[0].End;
            app.Remove(v,start,end);
            if(app.Look(v).Text!=now.Remove(start,end-start))return "I took it out, but the document isn’t quite as it was. Please check it";
            if(above is not {} old)return null;
            int mark=now.Remove(start,end-start).IndexOfAny(['\r','\a'],start)+1;
            if(!app.Shape(v,mark-1,mark).Same(old.Mark))app.Reshape(v,mark-1,mark,old.Mark);
            return app.Shape(v,mark-1,mark).Same(old.Mark) && app.Shape(v,r[0].Start,mark).Same(old.All)?null:"I took it out, but the paragraph above may look different. Please check it";
        },true));
    DirectStep Lay(WordJob job,WordView view,WordText seen,Gap gap)
    {
        bool table=job.Verb==WordVerb.Table,picture=job.Verb==WordVerb.Picture;
        int level=job.Level>0?job.Level:Math.Min(gap.Level+1,9);
        string[] lines=table || picture?[""]:job.Items.Length>0?job.Items:[job.Text];
        string what=job.Cells?.What??job.Image?.What??job.Verb switch{WordVerb.Heading=>$"the heading {Quote(job.Text)}",WordVerb.Table=>$"a table of {Count(job.Rows,"row")} and {Count(job.Cols,"column")}",WordVerb.Bullets=>$"a bullet list of {Count(lines.Length,"item")}",WordVerb.Numbers=>$"a numbered list of {Count(lines.Length,"item")}",_=>$"the paragraph {Quote(job.Text)}"};
        int style=job.Verb==WordVerb.Heading?-1-level:-1;string list=job.Verb switch{WordVerb.Bullets=>"bullets",WordVerb.Numbers=>"numbers",_=>""};
        // An empty last paragraph is used as it is.
        int above=0;bool empty=false;Above? keep=null;
        if(gap.Tail){
            above=gap.At==0?0:seen.Text.LastIndexOfAny(['\r','\a'],gap.At-1)+1;
            empty=above==gap.At;
            keep=new(above,app.Shape(view,gap.At,gap.At+1),app.Shape(view,above,gap.At+1));
        }
        return new(){Summary=$"Add {what} {gap.Said}?",Button="Add",Run=gate=>Office.Simple($"add {what}",gate,what,()=>{
            var now=Again(view,seen);
            if(job.Place!.Kind=="cursor" && (app.Cursor(now) is not (>=0 and var at) || at>=seen.Text.Length || !Below(seen,Paragraphs(seen.Text).First(p=>at<p.End).End,gap.Said).Equals(gap)))throw new InvalidOperationException("The cursor moved after I looked, so I changed nothing.");
            string joined=string.Join('\r',lines),added=gap.Tail?(empty?"":"\r")+joined:joined+"\r";
            int first=gap.At+(gap.Tail && !empty?1:0),end=first+joined.Length+1;
            string half=$"I put {what} in, but couldn’t finish it.";
            string text=Together(now,"add",()=>{
                if(added!="")app.Insert(now,gap.At,added);
                After(half,()=>app.Fresh(now,first,end,style,list));
                if(table){
                    After($"I made room for the table, but {app.Program} didn’t add it.",()=>app.Table(now,first,job.Rows,job.Cols));
                    string cells=new('\a',job.Rows*(job.Cols+1));
                    if(job.Cells is {} with){
                        After($"I put an empty table in, but {app.Program} didn’t take what goes in it.",()=>app.Fill(now,first,with.Cells,with.Titled));
                        cells=string.Concat(with.Cells.Select(r=>string.Concat(r.Select(c=>c+"\a"))+"\a"));
                    }
                    added=gap.Tail?added+cells:cells+added;
                }
                if(picture)After($"I made room for {what}, but {app.Program} didn’t take the picture.",()=>job.Image!.Use(file=>{app.Picture(now,first,file,job.Image.Alt);return 0;}));
                string seenNow=After($"I put {what} in, but couldn’t check it.",()=>app.Look(now).Text);
                // The programs have a sign of their own for a picture in the line.
                if(picture && first<seenNow.Length)added=added.Insert(first-gap.At,seenNow[first].ToString());
                return seenNow;
            });
            if(!Alike(text,seen.Text.Insert(gap.At,added),now.Tracking))throw new ChangedAnyway($"I put {what} in, but the document isn’t quite what I expected. Please check it.");
            string did="added "+what;
            return ($"{char.ToUpperInvariant(what[0])}{what[1..]} is {(job.Cells!=null || picture?"in "+Quote(now.Name)+" ":"")}{gap.Said}."+(now.Tracking?Tracked:""),Office.Change(now.Key,gap.Said,Undo(did,now,text,(gap.At,gap.At+added.Length),keep)));
        })};
    }

    // ---- Answers
    DirectStep Size(WordView view){var (words,pages)=app.Size(view);return DirectStep.Answer($"{Quote(view.Name)} has {Count(words,"word")} on {Count(pages,"page")}.");}
    DirectStep Headings(WordView view)
    {
        var seen=app.Look(view);
        var heads=seen.Heads.Select(h=>(h.Level,Text:Words(seen.Text,(h.Start,h.End)))).Where(h=>h.Text!="").ToArray();
        return DirectStep.Answer(heads.Length==0?"This document has no headings.":$"There {(heads.Length==1?"is 1 heading":$"are {heads.Length:N0} headings")}: {string.Join(", ",heads.Take(20).Select(h=>Quote(h.Text)+(h.Level>1?$" (level {h.Level})":"")))}{(heads.Length>20?$" and {heads.Length-20} more":"")}.");
    }
    DirectStep Changes(WordView view)
    {
        int n=app.Changes(view);
        return DirectStep.Answer((n==0?"There are no tracked changes.":$"There {(n==1?"is 1 tracked change":$"are {n:N0} tracked changes")}.")+$" Track Changes is {(view.Tracking?"on":"off")}.");
    }

    // ---- Comments
    static string Say(WordNote n)=>$"{(n.Author==""?"someone":Quote(n.Author,30))}{(n.On.Trim()==""?"":" on "+Quote(n.On,40))}: {Quote(n.Text,120)}{(n.Replies>0?$" with {Count(n.Replies,"reply","replies")}":"")}{(n.Done?" (resolved)":"")}";
    DirectStep Notes(WordView view)
    {
        var all=app.Notes(view);
        return DirectStep.Answer(all.Length==0?"There are no comments.":$"There {(all.Length==1?"is 1 comment":$"are {all.Length} comments")}.\n"+string.Join("\n",all.Take(8).Select((n,i)=>$"{i+1}. {Say(n)}"))+(all.Length>8?$"\nAnd {all.Length-8} more.":""));
    }
    DirectStep Note(WordSpot at,WordNote[] all,Func<WordNote,DirectStep> then)
    {
        if(all.Length==0)return DirectStep.Say("There are no comments.");
        if(at.Kind=="number")return at.Number<=all.Length?then(all[at.Number-1]):DirectStep.Say($"There {(all.Length==1?"is only 1 comment":$"are only {all.Length} comments")}.");
        var fit=all.Where(n=>Hits(n.On,at.Text,false).Length>0 || Hits(n.Text,at.Text,false).Length>0).ToArray();
        return fit.Length==0?DirectStep.Say($"I found no comment about {Quote(at.Text)}."):fit.Length==1?then(fit[0]):Pick("Which comment do you mean",fit,n=>n.Text.Length>60?n.Text[..60]:n.Text,then);
    }
    static bool Alike(WordNote[] a,WordNote[] b)=>a.SequenceEqual(b);
    static readonly string NotesMoved="The comments changed after I looked, so I changed nothing.";
    DirectStep AddNote(WordJob job,WordView view)
    {
        var seen=app.Look(view);string text=job.Text;
        DirectStep At((int Start,int End) p)
        {
            // The mark at the end of a paragraph is not part of the words.
            while(p.End>p.Start && seen.Text[p.End-1] is '\r' or '\a')p.End--;
            if(p.End<=p.Start)return DirectStep.Say("That paragraph is empty.");
            string on=Quote(Words(seen.Text,p));
            return new(){Summary=$"Add the comment {Quote(text)} on {on}?",Button="Add",Run=gate=>Office.Simple("add a comment",gate,on,()=>{
                var now=Again(view,seen);var before=app.Notes(now);
                Together(now,"comment",()=>{app.AddNote(now,p.Start,p.End,text);return 0;});
                var after=After("I added the comment, but couldn’t check it.",()=>app.Notes(now));
                if(after.Length!=before.Length+1 || after.Where(n=>n.Text==text && n.Start==p.Start).ToArray() is not {Length:>0} made)throw new ChangedAnyway("I added the comment, but couldn’t find it again. Please check it.");
                var ours=made[^1];
                return ($"The comment {Quote(text)} is on {on}.",Office.Change(now.Key,on,new("added a comment on "+on,()=>{
                    if(Known(now.Key) is not {} v)return Gone;
                    var same=app.Notes(v).Where(n=>n.Text==text && n.On==ours.On && n.Author==ours.Author).ToArray();
                    if(same.Length!=1)return same.Length==0?"that comment was changed or removed since":"there are several comments like it now";
                    if(same[0].Replies>0)return "someone replied to it";
                    int n=app.Notes(v).Length;
                    app.DropNote(v,same[0]);
                    return app.Notes(v).Length==n-1?null:$"{app.Program} didn’t remove the comment";
                })));
            })};
        }
        if(job.At!.Kind=="starts")return Paragraph(job.At,seen,At);
        if(job.At.Kind=="heading")return Heading(job.At.Text,seen,h=>At((h.Start,h.End)));
        var hits=Hits(seen.Text,job.At.Text,false);
        return hits.Length==0?NotFound(job.At.Text):hits.Length==1?At(hits[0]):Pick($"{Quote(job.At.Text)} is there {hits.Length:N0} times. Which one do you mean",hits,h=>Around(seen.Text,h),At);
    }
    DirectStep DropNotes(WordJob job,WordView view)
    {
        var all=app.Notes(view);
        if(all.Length==0)return DirectStep.Answer("There are no comments.");
        if(job.At!.Kind=="all")return new(){Question=$"Delete {(all.Length==1?"the only comment":$"all {all.Length} comments")} in {Quote(view.Name)}, with the replies?",Summary="Delete all comments?",Button="Delete",Run=gate=>Office.Simple("delete all comments",gate,"comments",()=>{
            var now=Again(view);
            if(!Alike(app.Notes(now),all))throw new InvalidOperationException(NotesMoved);
            Together(now,"delete comments",()=>{app.DropNotes(now);return 0;});
            if(After("I deleted comments, but couldn’t check it.",()=>app.Notes(now)).Length>0)throw new ChangedAnyway($"{app.Program} deleted some comments, but not all of them.");
            return ($"Deleted {Count(all.Length,"comment")}.",Office.Change(now.Key,"comments",new($"deleted {Count(all.Length,"comment")}",Why:CtrlZ)));
        })};
        return Note(job.At,all,note=>new(){Question=$"Delete the comment by {Say(note)}?",Summary="Delete this comment?",Button="Delete",Run=gate=>Office.Simple("delete a comment",gate,"comment",()=>{
            var now=Again(view);
            if(!Alike(app.Notes(now),all))throw new InvalidOperationException(NotesMoved);
            Together(now,"delete comment",()=>{app.DropNote(now,note);return 0;});
            if(After("I deleted the comment, but couldn’t check it.",()=>app.Notes(now)).Length!=all.Length-1)throw new ChangedAnyway($"{app.Program} didn’t remove exactly one comment. Please check them.");
            return ($"Deleted the comment {Quote(note.Text)}.",Office.Change(now.Key,"comment",new("deleted a comment",Why:CtrlZ)));
        })});
    }
    DirectStep Resolve(WordJob job,WordView view)
    {
        var all=app.Notes(view);string did=job.On?"resolved":"reopened";
        if(job.At!.Kind!="all")return Note(job.At,all,n=>Mark([n]));
        if(all.Length==0)return DirectStep.Answer("There are no comments.");
        return Mark(all);
        DirectStep Mark(WordNote[] some)
        {
            var todo=some.Where(n=>n.Done!=job.On).ToArray();
            if(todo.Length==0)return DirectStep.Answer(some.Length==1?$"That comment is already {(job.On?"resolved":"open")}.":$"All comments are already {(job.On?"resolved":"open")}.");
            return new(){Summary=$"{(job.On?"Resolve":"Reopen")} {Count(todo.Length,"comment")}?",Button=job.On?"Resolve":"Reopen",Run=gate=>{
                var run=new JobRun((job.On?"resolve ":"reopen ")+Count(todo.Length,"comment"),gate);WordView? now=null;
                foreach(var note in todo){
                    string name=Quote(note.Text);
                    if(!run.Next(name))continue;
                    try{
                        if(now==null){var here=Again(view);if(!Alike(app.Notes(here),all))throw new InvalidOperationException(NotesMoved);now=here;}
                        app.Resolve(now,note,job.On);string key=now.Key;
                        run.Done(name,Office.Change(key,name,new(did+" the comment "+name,()=>{
                            if(Known(key) is not {} v)return Gone;
                            var same=app.Notes(v).Where(n=>n.Text==note.Text && n.On==note.On && n.Author==note.Author).ToArray();
                            if(same.Length!=1)return same.Length==0?"that comment was changed or removed since":"there are several comments like it now";
                            if(same[0].Done!=job.On)return "it was changed since";
                            app.Resolve(v,same[0],!job.On);
                            return null;
                        })));
                    }catch(InvalidOperationException e){run.Failed(name,e.Message);if(now==null)break;}
                }
                return (Told(run,job.On),run.Reason);
            }};
        }
    }
    static JobReport Told(JobRun run,bool on)=>run.Report(r=>((r.Stopped?"Stopped. ":"")+(r.Done>0?$"{(on?"Resolved":"Reopened")} {Count(r.Done,"comment")}. ":r.Failed>0?"":"Nothing was changed. ")+(r.Failed>0?r.Items.First(i=>i.State==JobState.Failed).Why:"")).Trim());

    // ---- Tracked changes
    DirectStep Track(WordJob job,WordView view)
    {
        string on=job.On?"on":"off";
        if(view.Tracking==job.On)return DirectStep.Answer($"Track Changes is already {on}.");
        return new(){Summary=$"Turn Track Changes {on}?",Button="Turn "+on,Run=gate=>Office.Simple("turn Track Changes "+on,gate,"Track Changes",()=>{
            var now=Again(view);app.Track(now,job.On);string key=now.Key;
            if(After("I changed it, but couldn’t check it.",()=>Again(view)).Tracking!=job.On)throw new InvalidOperationException($"{app.Program} didn’t turn Track Changes {on}.");
            return ($"Track Changes is {on}.",Office.Change(key,"Track Changes",new("turned Track Changes "+on,()=>{
                if(Known(key) is not {} v)return Gone;
                if(v.Tracking!=job.On)return "it was changed since";
                app.Track(v,!job.On);
                return Known(key)?.Tracking==!job.On?null:$"{app.Program} didn’t change it";
            })));
        })};
    }
    DirectStep Settle(WordJob job,WordView view)
    {
        bool accept=job.Verb==WordVerb.Accept;string verb=accept?"Accept":"Reject",did=accept?"accepted":"rejected";
        int n=app.Changes(view);
        if(n==0)return DirectStep.Answer("There are no tracked changes.");
        var seen=app.Look(view);
        return new(){Question=$"{verb} {(n==1?"the only tracked change":$"all {n:N0} tracked changes")} in {Quote(view.Name)}? {(accept?"Text that was marked as deleted will be gone.":"Text that was added will be gone, and deleted text will come back.")}",Summary=$"{verb} all tracked changes?",Button=verb,
            Run=gate=>Office.Simple($"{verb.ToLowerInvariant()} all tracked changes",gate,"tracked changes",()=>{
                var now=Again(view,seen);
                if(app.Changes(now)!=n)throw new InvalidOperationException(Moved);
                Together(now,verb+" all changes",()=>{app.Settle(now,accept);return 0;});
                int left=After($"{app.Program} {did} the changes, but I couldn’t check it.",()=>app.Changes(now));
                if(left>0)throw new ChangedAnyway($"{app.Program} {did} changes, but {Count(left,"is","are")} left.");
                return ($"{verb}ed {Count(n,"tracked change")}.",Office.Change(now.Key,"tracked changes",new($"{did} {Count(n,"tracked change")}",Why:CtrlZ)));
            })};
    }

    // ---- Files
    DirectStep Save(WordView view)
    {
        if(view.Path=="")return DirectStep.Say($"{Quote(view.Name)} has never been saved. Press Ctrl+S in {app.Program} and choose where to keep it.");
        if(view.ReadOnly)return DirectStep.Say($"{Quote(view.Name)} is open as read-only, so it can’t be saved under its own name.");
        return new(){Summary=$"Save {Quote(view.Name)}?",Button="Save",Run=gate=>Office.Simple("save "+Quote(view.Name),gate,Quote(view.Name),()=>{app.Save(Again(view,false));return ($"Saved {Quote(view.Name)}.",null);})};
    }
    DirectStep Pdf(WordJob job,WordView view)
    {
        if(job.Folder!="")return Office.PdfTo(job.Folder,job.Text!=""?job.Text:view.Name,view.Key,app.Program,app.Stamp,(path,_)=>app.Pdf(Again(view,false),path));
        if(view.Path=="")return DirectStep.Say($"{Quote(view.Name)} has never been saved, so it has no folder yet. Save it first, or say where the PDF should go, such as “on my desktop”.");
        if(view.Path.Contains("://"))return DirectStep.Say($"This document is stored online, so I can’t put a PDF beside it. Use Export in {app.Program}’s File menu and choose a folder.");
        int dot=view.Path.LastIndexOf('.'),cut=view.Path.LastIndexOfAny(['\\','/']);
        if(job.Text!="")return Office.PdfTo(view.Path[..cut],job.Text,view.Key,app.Program,app.Stamp,(path,_)=>app.Pdf(Again(view,false),path));
        string path=(dot>cut?view.Path[..dot]:view.Path)+".pdf",name=path[(cut+1)..];
        string? there=app.Stamp(path);
        return new(){Question=there==null?null:$"There is already a file called {Quote(name)} beside the document. Replace it with a new PDF? The old one can’t be brought back.",Summary=$"Save a PDF called {Quote(name)} beside the document?",Button=there==null?"Save":"Replace",
            Run=gate=>Office.Simple("save a PDF",gate,Quote(name),()=>{
                var now=Again(view,false);
                if(app.Stamp(path)!=there)throw new InvalidOperationException($"The file {Quote(name)} changed after I looked, so I left it alone.");
                app.Pdf(now,path);
                string? made=After("I couldn’t check the PDF.",()=>app.Stamp(path));
                if(made==null || made==there)throw new InvalidOperationException($"{app.Program} didn’t write the PDF. If the old one is open in another program, close it first.");
                return ($"Saved {Quote(name)} beside the document.",Office.Written(now.Key,path,there!=null));
            })};
    }

    // ---- Removing
    DirectStep Drop(WordJob job,WordView view)
    {
        var seen=app.Look(view);
        if(job.Verb==WordVerb.DropParagraph)return Paragraph(job.At!,seen,p=>{
            if(Inside(seen,p.Start))return DirectStep.Say("That text is in a table, so I left it alone.");
            return Gone(p,$"Delete the paragraph {Quote(Words(seen.Text,p),120)}?","the paragraph "+Quote(Words(seen.Text,p)));
        });
        return Heading(job.At!.Text,seen,h=>{
            string name=Quote(Words(seen.Text,(h.Start,h.End)));
            if(Inside(seen,h.Start))return DirectStep.Say($"The heading {name} is in a table, so I left it alone.");
            int end=EndOf(seen,h),start=job.On?h.Start:h.End;
            var body=Paragraphs(seen.Text[..end]).Where(p=>p.Start>=h.End && Words(seen.Text,p)!="").ToArray();
            var tables=seen.Tables.Count(t=>t.Start>=start && t.End<=end);
            if(!job.On && (start>=end || body.Length==0 && tables==0 && seen.Text[start..end].Trim('\r')==""))return DirectStep.Answer($"There is nothing under {name}.");
            int words=body.Sum(p=>Words(seen.Text,p).Split(' ',StringSplitOptions.RemoveEmptyEntries).Length),subs=seen.Heads.Count(o=>o.Start>h.Start && o.Start<end);
            string size=$"{Count(words,"word")}{(subs>0?", "+Count(subs,"smaller heading"):"")}{(tables>0?", "+Count(tables,"table"):"")}";
            string last=body.Length>0?$" The last part is {Quote(Words(seen.Text,body[^1]),40)}.":"";
            return Gone((start,end),job.On?$"Delete the heading {name} and everything under it ({size})?{last}":$"Delete everything under the heading {name} ({size})? The heading stays.{last}",job.On?"the section "+name:"everything under "+name);
        });
        DirectStep Gone((int Start,int End) p,string question,string what)
        {
            // The last mark of a document can't be deleted.
            if(p.End>=seen.Text.Length)p.End=seen.Text.Length-1;
            if(p.End<=p.Start)return DirectStep.Say("There is nothing there to delete.");
            if(seen.Tables.Any(t=>t.Start<p.End && t.End>p.Start && (t.Start<p.Start || t.End>p.End)))return DirectStep.Say("A table reaches into that part, so I left it alone.");
            return new(){Question=question,Summary=question,Button="Delete",Run=gate=>Office.Simple("delete "+what,gate,what,()=>{
                var now=Again(view,seen);
                Together(now,"delete",()=>{app.Remove(now,p.Start,p.End);return 0;});
                string text=After($"I deleted {what}, but couldn’t check it.",()=>app.Look(now).Text),want=seen.Text.Remove(p.Start,p.End-p.Start);
                if(!Alike(text,want,now.Tracking))throw new ChangedAnyway($"I deleted {what}, but the document isn’t quite what I expected. Please check it, or press Ctrl+Z in {app.Program}.");
                return ($"Deleted {what}. Ctrl+Z in {app.Program} brings it back."+(now.Tracking?Tracked:""),Office.Change(now.Key,what,new("deleted "+what,Why:CtrlZ)));
            })};
        }
    }
}
