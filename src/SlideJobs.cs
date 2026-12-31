using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>Id stays with a slide when it moves. Number is what PowerPoint shows beside it, which may start at another number than 1.</summary>
internal sealed record SlideInfo(int Id,int Number,string Title,bool Hidden=false);
/// <summary>
/// One open presentation as it is now. Path is empty when it was never saved. Current and Showing are slide ids, or 0
/// when there is none. Show is the window of a running slide show, or 0.
/// </summary>
internal sealed record DeckView(nint Window,string Name,string Path,SlideInfo[] Slides,int Current,int[] Selected,nint Show=0,int Showing=0,bool ReadOnly=false,bool Final=false)
{
    internal string Key=>Path==""?Name:Path;
}
/// <summary>One text on a slide. Kind is title, body or other. Key finds it again, also inside a group or a table.</summary>
internal sealed record SlidePiece(string Key,string Kind,string Text);
/// <summary>Part of a text that becomes something else. Start counts from 0. Without Old it goes at the end.</summary>
internal readonly record struct Swap(int Start,string Old,string Now);

/// <summary>
/// Everything the PowerPoint jobs need from PowerPoint. Tests replace it. Errors are InvalidOperationException in plain words.
/// Deck is a DeckView.Key. "notes" as a piece is the speaker notes.
/// </summary>
internal interface ISlide
{
    /// <summary>The name that people know the program by.</summary>
    string Program=>"PowerPoint";
    bool Installed{get;}
    /// <summary>Why there is nothing to work with, or null: not installed, or not open.</summary>
    string? Missing();
    /// <summary>The window belongs to PowerPoint.</summary>
    bool Ours(nint window);
    /// <summary>Windows in Protected View.</summary>
    nint[] Protected();
    DeckView[] Open();
    DeckView? Find(string deck);
    /// <summary>The texts that a person can change. Opaque is true when the slide also has a chart or SmartArt.</summary>
    (SlidePiece[] Pieces,bool Opaque) Look(string deck,int slide);
    /// <summary>Null when it is gone, or when the slide has no place for notes.</summary>
    string? Text(string deck,int slide,string piece);
    /// <summary>Everything on the slide that a person could have changed, as one text to compare.</summary>
    string Mark(string deck,int slide);
    /// <summary>The layouts that go with a slide. Kinds are PowerPoint's numbers for the places on them.</summary>
    (string Name,int[] Kinds)[] Layouts(string deck,int near);
    int Add(string deck,int index,int near,int layout);
    int Duplicate(string deck,int slide);
    void Delete(string deck,int slide);
    void Move(string deck,int slide,int index);
    void Hide(string deck,int slide,bool hidden);
    void SetText(string deck,int slide,string piece,string text);
    void Change(string deck,int slide,string piece,Swap swap);
    /// <summary>Adds an empty text box and returns its key.</summary>
    string AddBox(string deck,int slide);
    void DeleteBox(string deck,int slide,string piece);
    /// <summary>Adds a table below the title and returns its key, which DeleteBox takes too. Titled means that the first row names the columns.</summary>
    string AddTable(string deck,int slide,string[][] cells,bool titled)=>throw new InvalidOperationException("I can’t add a table here.");
    /// <summary>Adds a picture below the title, as large as fits, and returns its key.</summary>
    string AddPicture(string deck,int slide,string path,string alt)=>throw new InvalidOperationException("I can’t add a picture here.");
    /// <summary>The look of some letters of one text.</summary>
    TextLook Letters(string deck,int slide,string piece,int start,int length);
    /// <summary>Sets only what the look names.</summary>
    void Dress(string deck,int slide,string piece,int start,int length,TextLook look);
    /// <summary>The slide shows its number. Null when its layout has no place for one.</summary>
    bool? Numbered(string deck,int slide);
    void Number(string deck,int slide,bool on);
    void Go(DeckView deck,int slide);
    void StartShow(string deck,int slide);
    void StepShow(string deck,bool forward);
    void EndShow(string deck);
    void Save(string deck);
    /// <summary>What tells one version of a file from another, or null when there is no such file.</summary>
    string? FileMark(string path);
    void Pdf(string deck,string path,bool replace);
    string New();
}

/// <summary>
/// Plans and carries out jobs in PowerPoint. A slide is always found again by its id, because numbers change when
/// slides move. It asks before it deletes slides or notes and before it writes over a file.
/// </summary>
internal sealed class SlideJobs(ISlide app,nint front):IOfficeJobs
{
    // The slide of the step before, for "duplicate slide 3 and move it to the end".
    (string Deck,int Slide) last;
    static string Quote(string s,int most=60)=>ExcelJobs.Quote(s,most);
    static string Named(SlideInfo s,int most=60)=>$"slide {s.Number}, "+(s.Title==""?"which has no title":Quote(s.Title,most));
    static string Count(int n,string what="slide")=>n==1?"1 "+what:$"{n} {what}s";
    static DirectStep Say(string text)=>DirectStep.Say(text);

    public (string Why,bool New)? Missing()=>app.Missing() is {} why?(why,app.Installed && !why.Contains("doesn’t let me in")):null;
    public nint WindowOf(string name)=>app.Open().FirstOrDefault(d=>d.Name==name)?.Window??0;
    public DirectStep Prepare(OfficeJob asked)
    {
        if(asked is not SlideJob job)return DirectStep.Other;
        if(job.Verb==SlideVerb.New)return app.Installed?new(){Summary="Start a new presentation?",Button="Create",Run=gate=>One("make a new presentation",gate,"presentation",keep=>{
            string name=app.New();
            keep(Office.Change(name,"",new("made a presentation",Why:"close it without saving if you don’t want it")));
            return $"{Quote(name)} is open. It isn’t saved yet.";})}:Say(app.Missing()??$"{app.Program} isn’t installed on this PC.");
        if(app.Missing() is {} why)return Say(why);
        const string shut="That presentation is in Protected View, so I can only leave it as it is. Choose Enable Editing first, if you trust the file.";
        var barred=app.Protected();
        if(barred.Contains(front))return Say(shut);
        var decks=app.Open();
        if(decks.FirstOrDefault(d=>d.Window==front || d.Show==front && front!=0) is {} here)return On(job,here);
        // The presenter's own view is another window than the show.
        if(app.Ours(front) && decks.Where(d=>d.Show!=0).ToArray() is [var showing])return On(job,showing);
        if(decks.Length==1)return On(job,decks[0]);
        if(decks.Length==0)return Say(barred.Length>0?shut:$"I can’t reach an open presentation in {app.Program}. Open one first, then ask again.");
        var some=decks.Take(6).ToArray();
        return new(){Question="Which presentation do you mean: "+string.Join(", ",some.Select((d,i)=>$"{i+1}. {Quote(d.Name)}"))+"?",Choices=some.Select(d=>(d.Name,(Func<DirectStep>)(()=>On(job,d)))).ToArray()};
    }
    DirectStep On(SlideJob job,DeckView d)
    {
        if(d.Final && job.Verb is SlideVerb.Add or SlideVerb.Title or SlideVerb.Bullet or SlideVerb.NotesSet or SlideVerb.NotesAdd or SlideVerb.Box or SlideVerb.Replace or SlideVerb.Duplicate or SlideVerb.Move or SlideVerb.Hide or SlideVerb.Unhide or SlideVerb.Delete or SlideVerb.Look or SlideVerb.Numbers or SlideVerb.Place)
            return Say($"{Quote(d.Name)} is marked as final, so I left it alone. Choose Edit Anyway in {app.Program} first.");
        switch(job.Verb){
            case SlideVerb.Add:return Add(job,d);
            case SlideVerb.Count:{
                int hidden=d.Slides.Count(s=>s.Hidden);
                return DirectStep.Answer($"{Quote(d.Name)} has {(d.Slides.Length==0?"no slides":Count(d.Slides.Length))}{(hidden>0?$". {hidden} of them {(hidden==1?"is":"are")} hidden":"")}.");
            }
            case SlideVerb.Titles:return DirectStep.Answer(d.Slides.Length==0?"This presentation has no slides.":string.Join("\n",d.Slides.Take(30).Select(s=>$"{s.Number}. {(s.Title==""?"(no title)":Quote(s.Title))}"))+(d.Slides.Length>30?$"\nThere are {d.Slides.Length-30} more.":""));
            case SlideVerb.Find:return Find(job,d);
            case SlideVerb.Replace:return job.At==null?Replace(job,d,d.Slides):Where(job.At,d,s=>Replace(job,d,[s]));
            case SlideVerb.Hide or SlideVerb.Unhide:return Several(job.At!,d,s=>Hide(d,s,job.Verb==SlideVerb.Hide));
            case SlideVerb.Delete:return Several(job.At!,d,s=>Delete(d,s));
            case SlideVerb.ShowEnd:return d.Show==0?DirectStep.Answer("No slide show is running."):new(){Summary="End the slide show?",Button="End",Run=gate=>One("end the slide show",gate,"slide show",_=>{app.EndShow(d.Key);return "The slide show has ended.";})};
            case SlideVerb.ShowStart:
                if(d.Slides.Length==0)return Say("This presentation has no slides to show.");
                return job.At is {} from?Where(from,d,s=>Start(d,s)):Start(d,null);
            case SlideVerb.Go when job.At!.Kind is "next" or "previous" && InShow(d):return Step(d,job.At!.Kind=="next");
            case SlideVerb.Look:return job.At==null?Dress(job,d,d.Slides):Where(job.At,d,s=>Dress(job,d,[s]));
            case SlideVerb.Numbers:return Numbers(job,d);
            case SlideVerb.Save:return Save(d);
            case SlideVerb.Pdf:return Pdf(job,d);
            case SlideVerb.Place:return Where(job.At!,d,s=>Place(job,d,s));
            default:return Where(job.At??new("this"),d,s=>job.Verb switch{
                SlideVerb.Title=>Title(job,d,s),SlideVerb.Bullet=>Bullet(job,d,s),SlideVerb.Box=>Box(job,d,s),
                SlideVerb.NotesRead=>app.Text(d.Key,s.Id,"notes") is {} n && n.Trim()!=""?DirectStep.Answer($"The notes of slide {s.Number} say {Quote(n,600)}."):DirectStep.Answer($"Slide {s.Number} has no speaker notes."),
                SlideVerb.NotesSet or SlideVerb.NotesAdd=>Notes(job,d,s),SlideVerb.Go=>Go(d,s),SlideVerb.Read=>Read(d,s),SlideVerb.Duplicate=>Duplicate(d,s),SlideVerb.Move=>Move(job,d,s),
                _=>DirectStep.Answer($"This is slide {s.Number} of {d.Slides.Length}, {(s.Title==""?"and it has no title":Quote(s.Title))}.")});
        }
    }
    /// <summary>With the editing window in front, "slide 5" is about that window, also while a show runs on another screen.</summary>
    bool InShow(DeckView d)=>d.Show!=0 && front!=d.Window;
    int Here(DeckView d)=>InShow(d)?d.Showing:d.Current;

    DirectStep Where(SlideSpot at,DeckView d,Func<SlideInfo,DirectStep> then)
    {
        if(d.Slides.Length==0)return Say("This presentation has no slides yet.");
        DirectStep Use(SlideInfo s){last=(d.Key,s.Id);return then(s);}
        int now=Array.FindIndex(d.Slides,s=>s.Id==Here(d));
        switch(at.Kind){
            case "it":return last.Deck==d.Key && Array.Find(d.Slides,s=>s.Id==last.Slide) is {} it?Use(it):DirectStep.Other;
            case "first":return Use(d.Slides[0]);
            case "last":return Use(d.Slides[^1]);
            case "number":return Array.Find(d.Slides,s=>s.Number==at.N) is {} n?Use(n):Say($"There is no slide {at.N}. {Range(d)}");
            case "about":return About(at.Text,d,Use);
        }
        if(now<0)return Say(InShow(d)?"The slide show is at its end, so no slide is showing.":$"I can’t tell which slide you mean. Click one in {app.Program}, or say its number.");
        if(at.Kind=="next")return now+1<d.Slides.Length?Use(d.Slides[now+1]):Say("This is the last slide.");
        if(at.Kind=="previous")return now>0?Use(d.Slides[now-1]):Say("This is the first slide.");
        return Use(d.Slides[now]);
    }
    static string Range(DeckView d)=>d.Slides.Length==1?$"There is only slide {d.Slides[0].Number}.":$"The slides are {d.Slides[0].Number} to {d.Slides[^1].Number}.";
    DirectStep About(string text,DeckView d,Func<SlideInfo,DirectStep> then)
    {
        string want=FileRequest.Fold(text);string[] words=want.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(words.Length==0)return Say("Say which slide you mean.");
        var found=d.Slides.Where(s=>FileRequest.Fold(s.Title)==want).ToArray();
        if(found.Length==0)found=d.Slides.Where(s=>s.Title!="" && words.All(w=>FileRequest.Has(s.Title,w))).ToArray();
        if(found.Length==0)found=d.Slides.Where(s=>app.Look(d.Key,s.Id).Pieces.Any(p=>words.All(w=>FileRequest.Has(p.Text,w)))).ToArray();
        if(found.Length==0)return Say($"I found no slide about {Quote(text)}.");
        if(found.Length==1)return then(found[0]);
        if(found.Length>6)return Say($"{found.Length} slides fit {Quote(text)}. Say the number of the slide.");
        return new(){Question="Which one: "+string.Join(", ",found.Select((s,i)=>$"{i+1}. {Named(s,40)}"))+"?",Choices=found.Select(s=>($"Slide {s.Number} {s.Title}".Trim(),(Func<DirectStep>)(()=>then(s)))).ToArray()};
    }
    DirectStep Several(SlideSpot at,DeckView d,Func<SlideInfo[],DirectStep> then)
    {
        if(at.Kind=="selected"){
            var chosen=d.Slides.Where(s=>d.Selected.Contains(s.Id)).ToArray();
            return chosen.Length>0?then(chosen):Say($"No slides are selected. Click them in {app.Program} first, or say their numbers.");
        }
        if(at.Kind!="numbers")return Where(at,d,s=>then([s]));
        int[] none=at.Numbers.Where(n=>d.Slides.All(s=>s.Number!=n)).ToArray();
        return none.Length>0?Say($"There is no slide {none[0]}. {(d.Slides.Length==0?"This presentation has no slides.":Range(d))}"):then(d.Slides.Where(s=>at.Numbers.Contains(s.Number)).ToArray());
    }

    /// <summary>One item. The act hands over its undo as soon as something has changed, so a later failure still keeps it.</summary>
    (JobReport,Exception?) One(string asked,Action gate,string name,Func<Action<JobChange>,string> act)
    {
        var run=new JobRun(asked,gate);string said="";JobChange? change=null;
        if(run.Next(name))
            try{said=act(c=>change=c);run.Done(name,change);}
            catch(ChangedAnyway e){run.Failed(name,e.Message,change??Office.Change(name,"",new("changed "+name,Why:$"use Undo in {app.Program}")));}
            catch(InvalidOperationException e){run.Failed(name,e.Message,change);}
        return (run.Report(r=>r.Stopped?"Stopped. Nothing was changed.":r.Failed>0?r.Items[0].Why:said),run.Reason);
    }
    static string Note(DeckView d)=>d.ReadOnly?$" {Quote(d.Name)} is open as read-only, so this can only be saved as a new file.":"";
    JobChange Change(DeckView d,string to,string did,Func<DeckView,string?> back)=>Office.Change(d.Key,to,new($"{did} in {Quote(d.Name)}",()=>{
        if(app.Find(d.Key) is not {} now)return "the presentation isn’t open under that name any more";
        return now.Final?"the presentation is marked as final":back(now);
    }));
    static string? Gone(DeckView now,int slide)=>now.Slides.Any(s=>s.Id==slide)?null:"that slide is gone";
    static bool Same(string? a,string? b)=>a!=null && b!=null && Even(a)==Even(b);
    // PowerPoint keeps line ends in its own way.
    static string Even(string s)=>s.Replace("\r\n","\r").Replace('\n','\r');

    // ---- Texts
    /// <summary>Replaces one whole text, reads it back, and keeps the old one.</summary>
    string Put(DeckView d,SlideInfo s,string piece,string text,string did,Action<JobChange> keep)
    {
        if(app.Text(d.Key,s.Id,piece) is not {} before)throw new InvalidOperationException($"That part of slide {s.Number} is gone, so I changed nothing.");
        app.SetText(d.Key,s.Id,piece,text);
        void Keep(string left)=>keep(Change(d,"slide "+s.Number,did,now=>{
            if(Gone(now,s.Id) is {} gone)return gone;
            if(!Same(app.Text(d.Key,s.Id,piece),left))return "that text was changed since";
            app.SetText(d.Key,s.Id,piece,before);
            return Same(app.Text(d.Key,s.Id,piece),before)?null:$"{app.Program} didn’t put it back";
        }));
        Keep(text);
        string? after=app.Text(d.Key,s.Id,piece);
        if(!Same(after,text)){if(after!=null)Keep(after);throw new InvalidOperationException($"{app.Program} changed slide {s.Number}, but not to what you said. Please check it.");}
        return after!;
    }
    /// <summary>
    /// Changes parts of texts from the back to the front, so the places further on stay right and the other words keep
    /// their look. Nothing is searched again, so a new text that contains the old one can't go round forever.
    /// </summary>
    void Swaps(DeckView d,SlideInfo s,(string Piece,string Text,Swap[] Parts)[] work,string did,Action<JobChange> keep)
    {
        var made=new List<(string Piece,string After,Swap[] Back)>();
        void Keep()
        {
            var left=made.ToArray();
            keep(Change(d,"slide "+s.Number,did,now=>{
                if(Gone(now,s.Id) is {} gone)return gone;
                // All of them are looked at before the first one goes back.
                if(left.Any(m=>!Same(app.Text(d.Key,s.Id,m.Piece),m.After)))return "that text was changed since";
                foreach(var m in left)for(int i=m.Back.Length-1;i>=0;i--)app.Change(d.Key,s.Id,m.Piece,m.Back[i]);
                return null;
            }));
        }
        foreach(var (piece,text,parts) in work){
            string now=text;var done=new List<Swap>();
            if(!Same(app.Text(d.Key,s.Id,piece),text))throw new InvalidOperationException("the text changed after I looked");
            for(int i=parts.Length-1;i>=0;i--){
                app.Change(d.Key,s.Id,piece,parts[i]);
                now=now[..parts[i].Start]+parts[i].Now+now[(parts[i].Start+parts[i].Old.Length)..];
                done.Insert(0,parts[i]);
                // Where each new part ended up, once those before it have changed too.
                int moved=0;var back=done.Select(p=>{var b=new Swap(p.Start+moved,p.Now,p.Old);moved+=p.Now.Length-p.Old.Length;return b;}).ToArray();
                if(done.Count>1)made.RemoveAt(made.Count-1);
                made.Add((piece,now,back));
                Keep();
            }
            if(!Same(app.Text(d.Key,s.Id,piece),now))throw new InvalidOperationException("it did change, but the result isn’t what I expected. Please check it");
        }
    }
    DirectStep Title(SlideJob job,DeckView d,SlideInfo s)
    {
        var titles=app.Look(d.Key,s.Id).Pieces.Where(p=>p.Kind=="title").ToArray();
        if(titles.Length==0)return Say($"Slide {s.Number} has no place for a title.");
        if(Same(titles[0].Text,job.Text))return DirectStep.Answer($"The title of slide {s.Number} is already {Quote(job.Text)}.");
        return new(){Summary=$"Change the title of slide {s.Number} to {Quote(job.Text)}?",Button="Change",Run=gate=>One("change the title of slide "+s.Number,gate,"slide "+s.Number,keep=>
            $"The title of slide {s.Number} is now {Quote(Put(d,s,titles[0].Key,job.Text,"changed the title of slide "+s.Number,keep))}."+Note(d))};
    }
    DirectStep Bullet(SlideJob job,DeckView d,SlideInfo s)
    {
        var places=app.Look(d.Key,s.Id).Pieces.Where(p=>p.Kind=="body").ToArray();
        if(places.Length==0)return Say($"Slide {s.Number} has no place for bullet points. I can add a text box to it instead.");
        string what=job.Points.Length==1?$"the point {Quote(job.Points[0])}":Count(job.Points.Length,"point");
        DirectStep In(SlidePiece place)=>new(){Summary=$"Add {what} to slide {s.Number}?",Button="Add",Run=gate=>One("add points to slide "+s.Number,gate,"slide "+s.Number,keep=>{
            string text=app.Text(d.Key,s.Id,place.Key)??throw new InvalidOperationException($"That part of slide {s.Number} is gone, so I changed nothing.");
            string more=(text=="" || text.EndsWith('\r')?"":"\r")+string.Join("\r",job.Points);
            Swaps(d,s,[(place.Key,text,[new(text.Length,"",more)])],$"added {Count(job.Points.Length,"point")} to slide {s.Number}",keep);
            return $"Added {what} to slide {s.Number}."+Note(d);
        })};
        if(places.Length==1)return In(places[0]);
        // Two columns: the one that is in use, or the first when both are empty.
        var used=places.Where(p=>p.Text.Trim()!="").ToArray();
        if(used.Length<2)return In(used.Length==1?used[0]:places[0]);
        return new(){Question=$"Slide {s.Number} has {used.Length} lists. Which one: "+string.Join(", ",used.Take(6).Select((p,i)=>$"{i+1}. {Quote(p.Text,40)}"))+"?",Choices=used.Take(6).Select(p=>(p.Text,(Func<DirectStep>)(()=>In(p)))).ToArray()};
    }
    DirectStep Notes(SlideJob job,DeckView d,SlideInfo s)
    {
        if(app.Text(d.Key,s.Id,"notes") is not {} old)return Say($"Slide {s.Number} has no place for speaker notes.");
        string where="the notes of slide "+s.Number;
        if(job.Verb==SlideVerb.NotesAdd && old.Trim()!="")return new(){Summary=$"Add {Quote(job.Text)} to {where}?",Button="Add",Run=gate=>One("add to "+where,gate,"slide "+s.Number,keep=>{
            string text=app.Text(d.Key,s.Id,"notes")??"";
            Swaps(d,s,[("notes",text,[new(text.Length,"",(text=="" || text.EndsWith('\r')?"":"\r")+job.Text)])],"added to "+where,keep);
            return $"Added {Quote(job.Text)} to {where}."+Note(d);
        })};
        if(job.Text=="" && old.Trim()=="")return DirectStep.Answer($"Slide {s.Number} has no speaker notes.");
        string ask=old.Trim()==""?$"Write {Quote(job.Text)} in {where}?":job.Text==""?$"Delete {where}? They say {Quote(old,120)}.":$"Replace {where}? They say {Quote(old,120)} now.";
        return new(){Question=old.Trim()==""?null:ask,Summary=ask,Button=old.Trim()==""?"Write":job.Text==""?"Delete":"Replace",Run=gate=>One("change "+where,gate,"slide "+s.Number,keep=>{
            if(!Same(app.Text(d.Key,s.Id,"notes"),old))throw new InvalidOperationException("The notes changed after I looked, so I left them alone.");
            string now=Put(d,s,"notes",job.Text,"changed "+where,keep);
            return (now==""?$"Slide {s.Number} has no speaker notes now.":$"The notes of slide {s.Number} now say {Quote(now,120)}.")+Note(d);
        })};
    }
    DirectStep Box(SlideJob job,DeckView d,SlideInfo s)=>new(){Summary=$"Add a text box with {Quote(job.Text)} to slide {s.Number}?",Button="Add",Run=gate=>One("add a text box to slide "+s.Number,gate,"slide "+s.Number,keep=>{
        string box=app.AddBox(d.Key,s.Id),left="";
        keep(Change(d,"slide "+s.Number,"added a text box to slide "+s.Number,now=>{
            if(Gone(now,s.Id) is {} gone)return gone;
            if(app.Text(d.Key,s.Id,box) is not {} text)return "that text box is gone";
            if(!Same(text,left))return "that text box was changed since";
            app.DeleteBox(d.Key,s.Id,box);
            return null;
        }));
        try{app.SetText(d.Key,s.Id,box,job.Text);left=job.Text;}
        catch(InvalidOperationException e){throw new InvalidOperationException($"The text box is on slide {s.Number}, but it is empty. {e.Message}");}
        if(!Same(app.Text(d.Key,s.Id,box),job.Text))throw new InvalidOperationException($"The text box is on slide {s.Number}, but its text isn’t what you said. Please check it.");
        return $"Slide {s.Number} has a new text box with {Quote(job.Text)}. Drag it to where you want it."+Note(d);
    })};

    /// <summary>Puts a table or a picture on a slide and gives its key.</summary>
    string Lay(SlideJob job,DeckView d,int id)=>job.Cells is {} cells?app.AddTable(d.Key,id,cells.Cells,cells.Titled):job.Image!.Use(file=>app.AddPicture(d.Key,id,file,job.Image.Alt));
    static string What(SlideJob job)=>job.Cells?.What??job.Image?.What??"";
    /// <summary>What came on the slide is really there: every cell, or one more thing.</summary>
    void Sure(SlideJob job,DeckView d,int id,string key)
    {
        if(job.Cells is not {} cells)return;
        var now=app.Look(d.Key,id).Pieces.Where(p=>p.Key.StartsWith(key+":")).Select(p=>p.Text).ToArray();
        if(!now.SequenceEqual(cells.Cells.SelectMany(r=>r)))throw new InvalidOperationException("The table is there, but not everything is in it. Please check it.");
    }
    DirectStep Place(SlideJob job,DeckView d,SlideInfo s)=>new(){Summary=$"Put {What(job)} on slide {s.Number}?",Button="Add",Run=gate=>One($"put {What(job)} on slide {s.Number}",gate,"slide "+s.Number,keep=>{
        string? key=null,mark=null;
        void Keep()=>keep(Change(d,"slide "+s.Number,$"put {What(job)} on slide {s.Number}",now=>{
            if(Gone(now,s.Id) is {} gone)return gone;
            if(mark==null || app.Mark(d.Key,s.Id)!=mark)return "that slide was changed since";
            app.DeleteBox(d.Key,s.Id,key!);
            return null;
        }));
        key=Lay(job,d,s.Id);Keep();
        mark=app.Mark(d.Key,s.Id);Keep();
        Sure(job,d,s.Id,key);Look(d,s.Id);
        return $"{char.ToUpperInvariant(What(job)[0])}{What(job)[1..]} is on slide {s.Number}. Drag it to where you want it."+Note(d);
    })};

    static Regex Finder(string x,bool whole)
    {
        string words=string.Join(@"[ \u00A0]+",x.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(w=>Regex.Replace(Regex.Escape(w),"['’]","['’]")));
        return new((whole && char.IsLetterOrDigit(x[0])?@"(?<![\p{L}\p{M}\p{N}])":"")+words+(whole && char.IsLetterOrDigit(x[^1])?@"(?![\p{L}\p{M}\p{N}])":""),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    /// <summary>"Cats" at the start of a sentence becomes "Dogs" when the person said "cats" and "dogs".</summary>
    static string Fit(string hit,string said,string now)
    {
        if(said.Any(char.IsUpper) || now.Any(char.IsUpper) || !char.IsUpper(hit[0]))return now;
        return hit.Count(char.IsLetter)>1 && hit.All(c=>!char.IsLower(c))?now.ToUpperInvariant():char.ToUpperInvariant(now[0])+now[1..];
    }
    DirectStep Find(SlideJob job,DeckView d)
    {
        var whole=Finder(job.Text,false);bool opaque=false;var found=new List<string>();int slides=0;
        foreach(var s in d.Slides){
            var (pieces,dark)=app.Look(d.Key,s.Id);opaque|=dark;
            if(pieces.FirstOrDefault(p=>whole.IsMatch(p.Text)) is not {} hit)continue;
            slides++;
            if(found.Count==10)continue;
            int at=whole.Match(hit.Text).Index,start=Math.Max(0,at-25);
            found.Add($"slide {s.Number}: {Quote((start>0?"…":"")+hit.Text[start..],60)}");
        }
        string blind=opaque?" I can’t look inside charts and SmartArt.":"";
        return slides==0?Say($"I found no {Quote(job.Text)} on the slides.{blind}"):DirectStep.Answer($"{Quote(job.Text)} is on {Count(slides)}:\n{string.Join("\n",found)}{(slides>found.Count?$"\nThere are {slides-found.Count} more.":"")}{(blind==""?"":"\n"+blind.Trim())}");
    }
    DirectStep Replace(SlideJob job,DeckView d,SlideInfo[] slides)
    {
        Regex whole=Finder(job.Text,true),loose=Finder(job.Text,false);
        (string Piece,string Text,Swap[] Parts)[] Hits(SlideInfo s)=>app.Look(d.Key,s.Id).Pieces.Select(p=>(p.Key,p.Text,whole.Matches(p.Text).Where(m=>Fit(m.Value,job.Text,job.With)!=m.Value).Select(m=>new Swap(m.Index,m.Value,Fit(m.Value,job.Text,job.With))).ToArray())).Where(p=>p.Item3.Length>0).ToArray();
        int total=0,inside=0;bool opaque=false,noted=false;var on=new List<SlideInfo>();
        foreach(var s in slides){
            var (pieces,dark)=app.Look(d.Key,s.Id);opaque|=dark;
            noted|=app.Text(d.Key,s.Id,"notes") is {} notes && whole.IsMatch(notes);
            inside+=pieces.Sum(p=>loose.Count(p.Text)-whole.Count(p.Text));
            int n=Hits(s).Sum(h=>h.Parts.Length);total+=n;
            if(n>0)on.Add(s);
        }
        string rest=(inside>0?$" It is also part of longer words in {Count(inside,"place")}, and I left those.":"")+(noted?" It is in the speaker notes too, and I left those alone.":"")+(opaque?" I can’t look inside charts and SmartArt.":"");
        if(total==0)return Say($"I found no {Quote(job.Text)} to replace on {(slides.Length==1 && job.At!=null?"slide "+slides[0].Number:"the slides")}.{rest}");
        return new(){Summary=$"Replace {Quote(job.Text)} with {Quote(job.With)} in {Count(total,"place")} on {Count(on.Count)}?",Button="Replace",Run=gate=>{
            var run=new JobRun($"replace {Quote(job.Text)} with {Quote(job.With)}",gate);int n=0;
            foreach(var s in on){
                string name="slide "+s.Number;JobChange? change=null;
                if(!run.Next(name))continue;
                try{
                    var hits=Hits(s);
                    if(hits.Length==0){run.Skipped(name,"the text changed after I looked");continue;}
                    Swaps(d,s,hits,$"replaced {Quote(job.Text)} on slide {s.Number}",c=>change=c);
                    n+=hits.Sum(h=>h.Parts.Length);run.Done(name,change);
                }catch(InvalidOperationException e){run.Failed(name,(change!=null?"only part of it was changed. ":"")+e.Message.TrimEnd('.'),change);}
            }
            return (run.Report(r=>Tell(r,$"Replaced {Quote(job.Text)} with {Quote(job.With)} in {Count(n,"place")} on {Count(r.Done)}.{rest}"+Note(d))),run.Reason);
        }};
    }
    static string Tell(JobReport r,string done)
    {
        string text=(r.Stopped?"Stopped. ":"")+(r.Done>0?done+" ":r.Changes.Length==0?"Nothing was changed. ":"");
        foreach(var group in r.Items.Where(i=>i.State!=JobState.Done).GroupBy(i=>i.Why)){
            string names=string.Join(", ",group.Take(5).Select(i=>i.Name))+(group.Count()>5?$" and {group.Count()-5} more":"");
            text+=$"{char.ToUpperInvariant(names[0])+names[1..]}: {group.Key}. ";
        }
        return text.Trim();
    }

    // ---- Looks
    DirectStep Dress(SlideJob job,DeckView d,SlideInfo[] slides)
    {
        var ask=job.Look!;var change=Looks.Change(ask);int calls=0;bool many=job.At==null;
        if(slides.Length==0)return Say("This presentation has no slides yet.");
        if(slides.Length>300)return Say($"This presentation has {slides.Length} slides. I change the titles of up to 300 at a time.");
        string on=many?"":" of slide "+slides[0].Number,name=job.Kind switch{"title"=>"the title"+on,"titles"=>"the titles","body"=>"the points"+on,"text"=>Quote(job.Text)+" on slide "+slides[0].Number,_=>"the text"+on};
        bool several=job.Kind is "titles" or "body";
        var work=new List<(SlideInfo Slide,string Piece,string Text,(int Start,int End,TextLook Look,TextLook New)[] Parts)>();
        foreach(var s in slides)
            foreach(var p in app.Look(d.Key,s.Id).Pieces.Where(p=>p.Text.Trim()!="" && (job.Kind is "all" or "text" || p.Kind==(job.Kind=="titles"?"title":job.Kind)))){
                (int,int)[] ranges=job.Kind=="text"?Finder(job.Text,true).Matches(p.Text).Select(m=>(m.Index,m.Index+m.Length)).ToArray():[(0,p.Text.Length)];
                if(ranges.Length==0)continue;
                if(Looks.Parts(p.Text,ranges,change,(from,to)=>app.Letters(d.Key,s.Id,p.Key,from,to-from),ref calls) is not {} parts)
                    return Say($"I couldn’t read how {name} {(several?"look":"looks")} now, so I changed nothing.");
                work.Add((s,p.Key,p.Text,parts.Select(r=>(r.Start,r.End,r.Look,Looks.New(ask,r.Look))).ToArray()));
            }
        string start=char.ToUpperInvariant(name[0])+name[1..],now=several?"are now":"is now";
        if(work.Count==0)return Say(job.Kind=="text"?$"I found no {Quote(job.Text)} on slide {slides[0].Number}.":job.Kind=="titles"?"The slides have no titles.":$"Slide {slides[0].Number} has no {job.Kind switch{"title"=>"title","body"=>"points",_=>"text"}}.");
        if(work.All(w=>w.Parts.All(p=>p.Look.Same(p.New))))return DirectStep.Answer($"{start} {(several?"are":"is")} already {ask.Said}.");
        string told=Looks.Told(ask,work.SelectMany(w=>w.Parts).Select(p=>p.New));
        return new(){Summary=$"Make {name} {ask.Said}?",Button="Change",Run=gate=>{
            var run=new JobRun($"make {name} {ask.Said}",gate);
            foreach(var group in work.GroupBy(w=>w.Slide.Id)){
                var s=group.First().Slide;string place="slide "+s.Number;JobChange? made=null;
                if(!run.Next(place))continue;
                var left=new List<(string Piece,string Text,(int Start,int End,TextLook Look,TextLook New) Part)>();
                TextLook Seen(string piece,(int Start,int End,TextLook Look,TextLook New) p)=>app.Letters(d.Key,s.Id,piece,p.Start,p.End-p.Start).Of(change);
                try{
                    foreach(var (_,piece,text,parts) in group){
                        if(!Same(app.Text(d.Key,s.Id,piece),text))throw new InvalidOperationException("the text changed after I looked");
                        foreach(var part in parts){
                            app.Dress(d.Key,s.Id,piece,part.Start,part.End-part.Start,part.New);
                            left.Add((piece,text,part));
                            if(made==null)made=Change(d,place,$"made {(many?"the title of slide "+s.Number:name)} {ask.Said}",at=>{
                                if(Gone(at,s.Id) is {} gone)return gone;
                                if(left.Any(l=>!Same(app.Text(d.Key,s.Id,l.Piece),l.Text)))return "that text was changed since";
                                if(left.Any(l=>!Seen(l.Piece,l.Part).Same(l.Part.New)))return "its look was changed since";
                                foreach(var l in left)app.Dress(d.Key,s.Id,l.Piece,l.Part.Start,l.Part.End-l.Part.Start,l.Part.Look);
                                return left.All(l=>Seen(l.Piece,l.Part).Same(l.Part.Look))?null:"I put the old look back, but it isn’t quite as it was. Please check it";
                            });
                        }
                    }
                    if(left.Any(l=>!Seen(l.Piece,l.Part).Same(l.Part.New)))throw new InvalidOperationException("it changed, but it doesn’t look as you said. Please check it");
                    run.Done(place,made);
                }catch(InvalidOperationException e){run.Failed(place,(made!=null && !e.Message.StartsWith("it ")?"only part of it was changed. ":"")+e.Message.TrimEnd('.'),made);}
            }
            return (run.Report(r=>Tell(r,$"{(many && r.Done<slides.Length?Count(r.Done,"title"):start)} {(many && r.Done==1?"is now":now)} {told}."+Note(d))),run.Reason);
        }};
    }
    DirectStep Numbers(SlideJob job,DeckView d)
    {
        if(d.Slides.Length==0)return Say("This presentation has no slides yet.");
        var state=d.Slides.Select(s=>(Slide:s,Has:app.Numbered(d.Key,s.Id))).ToArray();
        var todo=state.Where(s=>s.Has==!job.On).Select(s=>s.Slide).ToArray();int without=state.Count(s=>s.Has==null);
        string bare=without>0 && job.On?$" {Count(without)} {(without==1?"has":"have")} no place for a number in {(without==1?"its":"their")} layout.":"";
        if(todo.Length==0)return job.On && without==state.Length?Say("The layouts of these slides have no place for a slide number."):DirectStep.Answer((job.On?"The slides already show their numbers.":"The slides show no numbers.")+bare);
        return new(){Summary=job.On?$"Show slide numbers on {Count(todo.Length)}?":$"Hide the slide numbers on {Count(todo.Length)}?",Button=job.On?"Add":"Hide",Run=gate=>{
            var run=new JobRun(job.On?"add slide numbers":"hide slide numbers",gate);
            foreach(var s in todo){
                string place="slide "+s.Number;JobChange? made=null;
                if(!run.Next(place))continue;
                try{
                    app.Number(d.Key,s.Id,job.On);
                    made=Change(d,place,(job.On?"added the number to ":"hid the number of ")+place,now=>{
                        if(Gone(now,s.Id) is {} gone)return gone;
                        if(app.Numbered(d.Key,s.Id)!=job.On)return "that was changed since";
                        app.Number(d.Key,s.Id,!job.On);
                        return app.Numbered(d.Key,s.Id)==!job.On?null:$"{app.Program} didn’t put it back";
                    });
                    if(app.Numbered(d.Key,s.Id)!=job.On)throw new InvalidOperationException($"{app.Program} didn’t take it");
                    run.Done(place,made);
                }catch(InvalidOperationException e){run.Failed(place,e.Message.TrimEnd('.'),made);}
            }
            return (run.Report(r=>Tell(r,$"{Count(r.Done)} {(r.Done==1?"shows its number":"show their numbers")}{(job.On?" now":" no longer")}.{bare}"+Note(d))),run.Reason);
        }};
    }

    // ---- Slides
    /// <summary>The layout for a kind of slide. The names are English only in an English PowerPoint, so the places on it count too.</summary>
    internal static int? Layout(string kind,(string Name,int[] Kinds)[] all)
    {
        string[] names=kind switch{"blank"=>["blank"],"titleonly"=>["title only"],"section"=>["section header"],"title"=>["title slide"],_=>["title and content","title and text"]};
        foreach(string name in names)if(Array.FindIndex(all,l=>l.Name.Trim().Equals(name,StringComparison.OrdinalIgnoreCase) && Fits(l.Kinds)) is >=0 and var i)return i;
        // A section header has the same places as a title with text, so only the name can tell.
        if(kind=="section")return Array.FindIndex(all,l=>FileRequest.Fold(l.Name).Split(' ').Contains("section") && Fits(l.Kinds)) is >=0 and var s?s:null;
        return Array.FindIndex(all,l=>Fits(l.Kinds) && !FileRequest.Fold(l.Name).Split(' ').Contains("section")) is >=0 and var f?f:null;
        bool Fits(int[] kinds)
        {
            int titles=kinds.Count(k=>k is 1 or 3 or 5),texts=kinds.Count(k=>k is 2 or 6 or 7 or 17),others=kinds.Length-titles-texts;
            return kind switch{"blank"=>kinds.Length==0,"titleonly"=>titles==1 && texts+others==0,"title"=>kinds.Contains(3),"section"=>titles==1,_=>titles==1 && texts==1 && others==0 && !kinds.Contains(3)};
        }
    }
    int[] Order(DeckView d)=>d.Slides.Select(s=>s.Id).ToArray();
    DeckView Again(DeckView d)
    {
        if(app.Find(d.Key) is not {} now)throw new InvalidOperationException($"{Quote(d.Name)} isn’t open any more, so I changed nothing.");
        return Order(now).SequenceEqual(Order(d))?now:throw new InvalidOperationException("The slides changed after I looked, so I left them alone.");
    }
    /// <summary>A new or copied slide goes away again only while it is still exactly as it was left.</summary>
    void KeepNew(DeckView d,int id,string did,Action<JobChange> keep)
    {
        string? mark=null;
        try{mark=app.Mark(d.Key,id);}catch(InvalidOperationException){}
        keep(Change(d,"a new slide",did,now=>{
            if(Gone(now,id) is {} gone)return gone;
            if(mark==null || app.Mark(d.Key,id)!=mark)return "that slide was changed since";
            app.Delete(d.Key,id);
            return app.Find(d.Key)?.Slides.Any(s=>s.Id==id)==true?$"{app.Program} didn’t remove it":null;
        }));
    }
    void Look(DeckView d,int id){if(d.Window!=0 && !InShow(d))try{app.Go(d,id);}catch(InvalidOperationException){/* It is there, only not in view. */}}
    SlideInfo Now(DeckView d,int id)=>app.Find(d.Key)?.Slides.FirstOrDefault(s=>s.Id==id)??throw new InvalidOperationException($"{app.Program} added a slide, but I can’t find it. Please check the presentation.");

    DirectStep Add(SlideJob job,DeckView d)
    {
        if(job.Asks)return new(){Question=job.Text==""?"What are the points? Say them with a short pause or “and” between them.":$"What are the points for {Quote(job.Text)}?",Named=said=>
            SlideRequest.Points(said) is {Length:>0} points?On(job with{Asks=false,Points=points},app.Find(d.Key)??d):Say("I couldn’t tell the points apart, so I added nothing. Say: add a slide with the points eggs, milk and bread.")};
        if(job.Place=="end" || d.Slides.Length==0)return AddAt(job,d,d.Slides.Length,d.Slides.LastOrDefault());
        if(job.Place=="start")return AddAt(job,d,0,d.Slides[0]);
        // Without a slide in view, the end is where nobody has to look for it.
        if(job.By==null && d.Slides.All(s=>s.Id!=Here(d)))return AddAt(job,d,d.Slides.Length,d.Slides[^1]);
        return Where(job.By??new("this"),d,s=>AddAt(job,d,Array.IndexOf(d.Slides,s)+(job.Place=="before"?0:1),s));
    }
    DirectStep AddAt(SlideJob job,DeckView d,int at,SlideInfo? near)
    {
        if(Layout(job.Kind,app.Layouts(d.Key,near?.Id??0)) is not int layout)return Say($"This presentation has no layout for {job.Kind switch{"blank"=>"a blank slide","titleonly"=>"a slide with only a title","section"=>"a section header","title"=>"a title slide",_=>"a slide with a title and content$"}}}}. Choose one under New Slide in {app.Program}.");
        string kind=job.Kind switch{"blank"=>"a blank slide","section"=>"a section slide","title"=>"a title slide",_=>"a slide"};
        string with=(job.Text==""?"":" called "+Quote(job.Text))+(job.Points.Length>0?" with "+Count(job.Points.Length,"point"):What(job)!=""?" with "+What(job):"");
        string where=near==null?"":at==d.Slides.Length?" at the end":$" before slide {d.Slides[at].Number}";
        return new(){Summary=$"Add {kind}{with}{where}?",Button="Add",Run=gate=>One("add a slide",gate,"new slide",keep=>{
            Again(d);
            int id=app.Add(d.Key,at,near?.Id??0,layout);
            last=(d.Key,id);
            KeepNew(d,id,"added a slide",keep);
            var made=Now(d,id);
            try{
                var pieces=job.Text=="" && job.Points.Length==0?[]:app.Look(d.Key,id).Pieces;
                if(job.Text!="")Fill("title",job.Text);
                if(job.Points.Length>0)Fill("body",string.Join("\r",job.Points));
                if(What(job)!="")Sure(job,d,id,Lay(job,d,id));
                void Fill(string part,string text)
                {
                    if(pieces.FirstOrDefault(p=>p.Kind==part) is not {} place)throw new InvalidOperationException($"It has no place for {(part=="title"?"a title":"points")}.");
                    app.SetText(d.Key,id,place.Key,text);
                    if(!Same(app.Text(d.Key,id,place.Key),text))throw new InvalidOperationException("Its text isn’t what you said. Please check it.");
                }
            }catch(InvalidOperationException e){KeepNew(d,id,$"added slide {made.Number}",keep);throw new InvalidOperationException($"Slide {made.Number} is there, but not finished. {e.Message}");}
            Look(d,id);
            KeepNew(d,id,$"added slide {made.Number}",keep);
            return $"Added {(kind=="a slide"?"slide "+made.Number:kind+" as slide "+made.Number)}{with}."+Note(d);
        })};
    }
    DirectStep Duplicate(DeckView d,SlideInfo s)=>new(){Summary=$"Duplicate {Named(s)}?",Button="Duplicate",Run=gate=>One("duplicate slide "+s.Number,gate,"slide "+s.Number,keep=>{
        int id=app.Duplicate(d.Key,s.Id);
        last=(d.Key,id);
        KeepNew(d,id,"duplicated slide "+s.Number,keep);
        var made=Now(d,id);
        Look(d,id);
        return $"The copy is slide {made.Number}."+Note(d);
    })};
    DirectStep Move(SlideJob job,DeckView d,SlideInfo s)
    {
        int from=Array.IndexOf(d.Slides,s),end=d.Slides.Length-1;
        DirectStep To(int to)
        {
            if(to==from)return DirectStep.Answer($"Slide {s.Number} is already there.");
            string where=to==0?"to the beginning":to==end?"to the end":$"to position {d.Slides[to].Number}";
            return new(){Summary=$"Move {Named(s)} {where}?",Button="Move",Run=gate=>One("move slide "+s.Number,gate,"slide "+s.Number,keep=>{
                Again(d);
                app.Move(d.Key,s.Id,to);
                int[] want=Order(d).Where(i=>i!=s.Id).ToArray();want=[..want[..to],s.Id,..want[to..]];
                keep(Change(d,"slide "+d.Slides[to].Number,"moved slide "+s.Number,now=>{
                    if(!Order(now).SequenceEqual(want))return "the slides were changed since";
                    app.Move(d.Key,s.Id,from);
                    return app.Find(d.Key) is {} back && Order(back).SequenceEqual(Order(d))?null:$"{app.Program} didn’t put it back";
                }));
                if(app.Find(d.Key) is not {} after || !Order(after).SequenceEqual(want))throw new InvalidOperationException($"{app.Program} moved something, but not as you asked. Please check the order.");
                return $"{(s.Title==""?"The slide":Quote(s.Title))} is now slide {d.Slides[to].Number}, moved from {s.Number}."+Note(d);
            })};
        }
        switch(job.Place){
            case "start":return To(0);
            case "end":return To(end);
            case "up":return from==0?Say("It is already the first slide."):To(from-1);
            case "down":return from==end?Say("It is already the last slide."):To(from+1);
            case "at":return Array.FindIndex(d.Slides,o=>o.Number==job.By!.N) is >=0 and var p?To(p):Say($"There is no position {job.By!.N}. {Range(d)}");
        }
        return Where(job.By!,d,other=>{
            // The slide that moves is what "it" means afterwards, not the one it goes to.
            last=(d.Key,s.Id);
            int k=Array.IndexOf(d.Slides,other);
            if(k==from)return Say("That is the same slide.");
            return To(job.Place=="before"?from<k?k-1:k:from<k?k:k+1);
        });
    }
    DirectStep Hide(DeckView d,SlideInfo[] slides,bool hide)
    {
        var some=slides.Where(s=>s.Hidden!=hide).ToArray();string did=hide?"hidden":"shown again";
        if(some.Length==0)return DirectStep.Answer(slides.Length==1?$"Slide {slides[0].Number} is {(hide?"already":"not")} hidden.":$"Those slides are {(hide?"already":"not")} hidden.");
        return new(){Summary=$"{(hide?"Hide":"Show")} {(some.Length==1?Named(some[0]):Count(some.Length))}{(hide?"":" again")}?",Button=hide?"Hide":"Show",Run=gate=>{
            var run=new JobRun((hide?"hide ":"show ")+Count(some.Length),gate);
            foreach(var s in some){
                string name="slide "+s.Number;JobChange? change=null;
                if(!run.Next(name))continue;
                try{
                    app.Hide(d.Key,s.Id,hide);
                    change=Change(d,name,(hide?"hid ":"unhid ")+name,now=>{
                        if(Gone(now,s.Id) is {} gone)return gone;
                        if(now.Slides.First(o=>o.Id==s.Id).Hidden!=hide)return "that was changed since";
                        app.Hide(d.Key,s.Id,!hide);
                        return null;
                    });
                    if(app.Find(d.Key)?.Slides.FirstOrDefault(o=>o.Id==s.Id)?.Hidden!=hide)throw new InvalidOperationException($"{app.Program} didn’t take it");
                    run.Done(name,change);
                }catch(InvalidOperationException e){run.Failed(name,e.Message.TrimEnd('.'),change);}
            }
            return (run.Report(r=>{
                var done=r.Items.Where(i=>i.State==JobState.Done).Select(i=>i.Name).ToArray();
                return Tell(r,(done.Length==1?$"Slide {done[0][6..]} is {(hide?"hidden in the show":"in the show again")}":$"{Count(done.Length)} are {(hide?"hidden in the show":"in the show again")}")+"."+Note(d));
            }),run.Reason);
        }};
    }
    DirectStep Delete(DeckView d,SlideInfo[] slides)
    {
        // The yes is for these slides as they are now.
        var marks=slides.ToDictionary(s=>s.Id,s=>app.Mark(d.Key,s.Id));
        string list=slides.Length==1?Named(slides[0]):$"{slides.Length} slides: "+string.Join("; ",slides.Take(12).Select(s=>$"{s.Number}, {(s.Title==""?"no title":Quote(s.Title,40))}"))+(slides.Length>12?$"; and {slides.Length-12} more, up to slide {slides[^1].Number}":"");
        string ask=$"Delete {list}{(slides.Length==d.Slides.Length && slides.Length>1?". That is every slide":"")}?";
        return new(){Question=ask,Summary=ask,Button="Delete",Run=gate=>{
            var run=new JobRun("delete "+Count(slides.Length),gate);
            foreach(var s in slides){
                string name="slide "+s.Number;
                if(!run.Next(name))continue;
                var change=Office.Change(d.Key,name,new($"deleted {name} in {Quote(d.Name)}",Why:$"use Undo in {app.Program}"));bool sent=false;
                try{
                    if(app.Find(d.Key) is not {} now){run.Skipped(name,"the presentation isn’t open any more");continue;}
                    if(now.Final || now.Slides.All(o=>o.Id!=s.Id) || app.Mark(d.Key,s.Id)!=marks[s.Id]){run.Skipped(name,"it changed after I asked");continue;}
                    app.Delete(d.Key,s.Id);sent=true;
                    if(app.Find(d.Key)?.Slides.Any(o=>o.Id==s.Id)==true){sent=false;throw new InvalidOperationException($"{app.Program} kept it");}
                    run.Done(name,change);
                }catch(InvalidOperationException e){run.Failed(name,(sent?"it was deleted, but I couldn’t check it. ":"")+e.Message.TrimEnd('.'),sent?change:null);}
            }
            return (run.Report(r=>{
                var done=r.Items.Where(i=>i.State==JobState.Done).Select(i=>i.Name[6..]).ToArray();
                return Tell(r,(done.Length==1?"Deleted slide "+done[0]:$"Deleted {done.Length} slides: "+string.Join(", ",done.Take(20))+(done.Length>20?" and more":""))+". To get "+(done.Length==1?"it":"them")+$" back, use Undo in {app.Program}."+Note(d));
            }),run.Reason);
        }};
    }

    // ---- Looking and showing
    DirectStep Read(DeckView d,SlideInfo s)
    {
        var (pieces,opaque)=app.Look(d.Key,s.Id);
        var texts=pieces.Where(p=>p.Kind!="title").SelectMany(p=>p.Text.Split('\r','\n','\v')).Where(t=>t.Trim()!="").ToArray();
        // Only pictures: a look at the screen says more.
        if(texts.Length==0 && s.Title=="")return s.Id==Here(d)?DirectStep.Other:DirectStep.Answer($"Slide {s.Number} has no text.");
        return DirectStep.Answer($"Slide {s.Number}{(s.Title==""?" has no title":" is called "+Quote(s.Title,120))}."+(texts.Length==0?" It has no other text.":" It says: "+string.Join(", ",texts.Take(15).Select(t=>Quote(t,200)))+"."+(texts.Length>15?$" There are {texts.Length-15} more lines.":""))+(opaque?" There is also a chart or SmartArt that I can’t read.":""));
    }
    DirectStep Go(DeckView d,SlideInfo s)=>new(){Summary=$"Go to {Named(s)}?",Button="Go",Run=gate=>One("go to slide "+s.Number,gate,"slide "+s.Number,_=>{
        if(InShow(d) || d.Window==0)app.StartShow(d.Key,s.Id);else app.Go(d,s.Id);
        if(app.Find(d.Key) is {} now && (InShow(d)?now.Showing:now.Current) is not 0 and var at && at!=s.Id && now.Window==d.Window)throw new InvalidOperationException($"{app.Program} didn’t go to slide {s.Number}.");
        return $"This is {Named(s)}.";
    })};
    DirectStep Step(DeckView d,bool forward)=>new(){Summary=forward?"Show the next slide?":"Show the previous slide?",Button="Go",Run=gate=>One(forward?"next slide":"previous slide",gate,"slide show",_=>{
        app.StepShow(d.Key,forward);
        var now=app.Find(d.Key);
        if(now==null || now.Show==0)return "The slide show has ended.";
        if(now.Slides.FirstOrDefault(s=>s.Id==now.Showing) is not {} s)return "That was the last slide.";
        // Animations come one at a time, as with the arrow keys.
        return s.Id!=d.Showing?$"Slide {s.Number}.":forward?$"The next step of slide {s.Number}.":$"Still on slide {s.Number}.";
    })};
    DirectStep Start(DeckView d,SlideInfo? s)
    {
        var first=s??d.Slides[0];
        return new(){Summary=$"Start the slide show{(s==null?"":" from slide "+s.Number)}?",Button="Start",Run=gate=>One("start the slide show",gate,"slide show",_=>{
            // Without a slide the show begins as the person set it up, which may leave slides out.
            app.StartShow(d.Key,s==null && d.Show==0?0:first.Id);
            if(app.Find(d.Key) is not {Show:not 0})throw new InvalidOperationException($"{app.Program} didn’t start the slide show.");
            return d.Show!=0?$"The slide show was already running. It is at slide {first.Number} now.":$"The slide show is running{(s==null?"":" from slide "+s.Number)}. Say “end the slide show” to stop.";
        })};
    }

    // ---- Files
    static bool Web(string path)=>path.Contains("://");
    DirectStep Save(DeckView d)
    {
        if(d.Path=="")return Say($"{Quote(d.Name)} has never been saved, so it needs a name and a place. Press Ctrl+S in {app.Program} to choose them.");
        if(d.ReadOnly || d.Final)return Say($"{Quote(d.Name)} is {(d.Final?"marked as final":"open as read-only")}, so I can’t save over it. Use Save As in {app.Program}.");
        return new(){Summary=$"Save {Quote(d.Name)}?",Button="Save",Run=gate=>One("save "+Quote(d.Name),gate,Quote(d.Name),_=>{app.Save(d.Key);return $"Saved {Quote(d.Name)}.";})};
    }
    DirectStep Pdf(SlideJob job,DeckView d)
    {
        if((job.Folder!="" || job.Text!="" && d.Path!="" && !Web(d.Path)) && d.Slides.Length>0)
            return Office.PdfTo(job.Folder!=""?job.Folder:d.Path[..d.Path.LastIndexOfAny(['\\','/'])],job.Text!=""?job.Text:d.Name,d.Key,app.Program,app.FileMark,(path,replace)=>app.Pdf(d.Key,path,replace));
        if(d.Path=="")return Say($"{Quote(d.Name)} has never been saved, so I don’t know where the PDF should go. Save it first, or say where, such as “on my desktop”.");
        if(Web(d.Path))return Say($"{Quote(d.Name)} is saved online, so there is no folder on this PC to put the PDF in. Use Export in {app.Program}.");
        if(d.Slides.Length==0)return Say("This presentation has no slides, so there is nothing to put in a PDF.");
        int slash=d.Path.LastIndexOfAny(['\\','/']),dot=d.Path.LastIndexOf('.');
        string path=(dot>slash?d.Path[..dot]:d.Path)+".pdf",name=path[(slash+1)..];
        string? old=app.FileMark(path);
        return new(){Question=old==null?null:$"{Quote(name)} is already in that folder. Replace it with a new PDF? The old one can’t be brought back.",Summary=$"Save a PDF called {Quote(name)} beside the presentation?",Button=old==null?"Save":"Replace",Run=gate=>One("save a PDF",gate,Quote(name),keep=>{
            if(app.FileMark(path)!=old)throw new InvalidOperationException($"{Quote(name)} changed after I looked, so I left it alone.");
            app.Pdf(d.Key,path,old!=null);
            keep(Office.Written(d.Key,path,old!=null));
            if(app.FileMark(path) is null)throw new InvalidOperationException($"{app.Program} finished, but the PDF isn’t there.");
            return $"Saved {Quote(name)} beside the presentation.";
        })};
    }
}
