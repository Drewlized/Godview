using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum MailState{Ready,Missing,Closed,NewOutlook}
/// <summary>Someone a message goes to. Kind is To, Cc or Bcc. Address is empty when Outlook doesn't tell the real one.</summary>
internal sealed record MailPerson(string Name,string Address,string Kind="To",bool Group=false,int Members=0,bool Known=true);
/// <summary>One message. All its words come from someone else. Draft means it was never sent.</summary>
internal sealed record MailNote(string Id,string Store,string From,string Address,string Subject,DateTime When,bool Unread,bool Flagged,string FolderId,string Folder,bool Draft=false,bool Deleted=false);
/// <summary>A message that is still being written. Pictures counts what is shown inside the text.</summary>
internal sealed record MailDraft(MailPerson[] To,string Subject,string Text,string[] Files,string[] Pictures,string Sender="",string Sizes="",bool Inline=false)
{
    /// <summary>Everything that a question about sending is about. It also finds the draft again, so a changed one is never found.</summary>
    internal string Print=>string.Join('\u001f',To.Select(p=>$"{p.Kind}\u001e{p.Name}\u001e{p.Address}\u001e{p.Group}\u001e{p.Members}\u001e{p.Known}").Concat([Subject,Text,Sender,Sizes]).Concat(Files).Append("\u001e").Concat(Pictures));
}
internal sealed record MailEvent(string Id,string Store,string Title,DateTime Start,DateTime End,bool AllDay=false,string Place="",bool Series=false,bool Meeting=false,string FolderId="",bool Deleted=false);
internal sealed record MailFolder(string Id,string Store,string Name,string Path);
/// <summary>What is open or selected. Other is what it is when it is neither a message nor an appointment.</summary>
internal sealed record MailSeen(MailNote? Note=null,MailDraft? Draft=null,MailEvent? Event=null,int Count=1,string Other="");

/// <summary>Everything the Outlook jobs need from Outlook. Tests replace it. Errors are InvalidOperationException in plain words.</summary>
internal interface IMail
{
    MailState State(nint front);
    /// <summary>Opens Outlook. Only for a new draft.</summary>
    void Start();
    /// <summary>Runs a look that gives up by itself, because a security box can hold up a call until someone answers it.</summary>
    T Within<T>(Func<T> look);
    MailSeen Seen(nint front);
    MailNote? Get(string id,string store);
    string Text(MailNote note);
    /// <summary>The newest ones first, only real messages.</summary>
    MailNote[] Find(MailQuery query,int most);
    int Count(MailQuery query);
    void Open(MailNote note);
    void MarkRead(MailNote note,bool read);
    void Flag(MailNote note,bool on);
    MailFolder[] Folders(string store);
    /// <summary>Deleted Items of this store, or null.</summary>
    MailFolder? Bin(string store);
    /// <summary>Moves one message or appointment and gives its new id.</summary>
    string Move(string id,string store,MailFolder to);

    /// <summary>The one person that Outlook itself finds for these words, or null for none or several.</summary>
    MailPerson? Resolve(string words);
    /// <summary>People in Contacts whose name has these words.</summary>
    MailPerson[] Known(string words);
    /// <summary>Opens a new message in its own window and gives back what is really in it. It never sends.</summary>
    MailDraft Write(MailPerson[] to,string subject,string text);
    /// <summary>The same for "reply", "all" and "forward". The quoted message and the signature stay.</summary>
    MailDraft Answer(MailNote note,string how,MailPerson[] to,string text);
    /// <summary>How many open messages are exactly this one.</summary>
    int Drafts(string print);
    /// <summary>
    /// Compares once more and sends, one single time. InvalidOperationException means that it surely was not sent,
    /// ChangedAnyway that nobody can tell.
    /// </summary>
    void Send(string print);
    /// <summary>Closes that draft without keeping it. A reason when it can't.</summary>
    string? Discard(string print);

    MailEvent[] Events(DateTime from,DateTime until,int most);
    MailEvent? Event(string id,string store);
    MailEvent Make(string title,DateTime start,int minutes);
}

/// <summary>
/// Plans and carries out jobs in Outlook. A draft is only ever shown. Sending is a step of its own with its own question,
/// and it goes ahead only for exactly the message that the question was about.
/// </summary>
internal sealed class MailJobs(IMail app,nint front):IOfficeJobs
{
    internal const int Most=20,Many=5,Shown=5;
    /// <summary>The messages of the last list, for "open the second one".</summary>
    internal static (DateTime At,MailNote[] List)? Listed;
    static string Q(string s,int most=60)=>ExcelJobs.Quote(s,most);
    static string Bare(string s,int most=60)=>Q(s,most)[1..^1];
    static string Title(string subject)=>subject.Trim()==""?"the message without a subject":Q(subject);
    static string Big(string s)=>s==""?s:char.ToUpperInvariant(s[0])+s[1..];
    static string Clock(DateTime t)=>t.ToString("h:mm tt",CultureInfo.InvariantCulture);
    static string Date(DateTime t)=>(t.Date-DateTime.Today).Days switch{0=>"today",1=>"tomorrow",-1=>"yesterday",_=>t.ToString(t.Year==DateTime.Today.Year?"dddd, MMMM d":"dddd, MMMM d, yyyy",CultureInfo.InvariantCulture)};
    static string At(DateTime t)=>Date(t)+" at "+Clock(t);
    /// <summary>The address always shows. A name that looks like an address of its own is left out, because anyone can choose a name.</summary>
    internal static string Who(string name,string address)
    {
        string a=Bare(address,100),n=Regex.Replace(Bare(name,50),@"^([\p{L}\p{M}'’ .-]+), ([\p{L}\p{M}'’ .-]+)$","$2 $1");
        return a==""?Q(name,50)+" (Outlook doesn’t show the address)":n=="" || n.Equals(a,StringComparison.OrdinalIgnoreCase) || n.IndexOfAny(['@','(',')','<','>',','])>=0?a:$"{n} ({a})";
    }
    static string Who(MailPerson p)=>p.Group?$"the group {Q(p.Name,50)}{(p.Address==""?"":" ("+Bare(p.Address,100)+")")}{(p.Members>0?$", which has {p.Members} members":", which can have many members")}":Who(p.Name,p.Address)+(Public(p.Address)?", which looks like a mailing list":"");
    /// <summary>Addresses that often reach many people. It only adds a warning.</summary>
    internal static bool Public(string address)=>Regex.IsMatch(address,@"^(?:all|everyone|everybody|staff|team|list|lists|group|announce(?:ments)?|members|subscribers|community|discuss)(?:[-+._].*)?@|[-._](?:all|list|group|team|announce|discuss|users|members|l)@|@(?:.+\.)?(?:googlegroups\.com|groups\.io|groups\.google\.com|yahoogroups\.com|freelists\.org)$|@(?:lists?|listserv|groups)\.",RegexOptions.IgnoreCase);
    static string Join(IEnumerable<string> all){var a=all.ToArray();return a.Length<2?string.Concat(a):string.Join(", ",a[..^1])+" and "+a[^1];}
    static string About(MailNote n)=>$"{Title(n.Subject)} from {Who(n.From,n.Address)}";

    public DirectStep Prepare(OfficeJob job)
    {
        if(job is not MailJob mail)return DirectStep.Other;
        if(mail.Verb==MailVerb.Invite)return DirectStep.Say("Inviting people sends them a message, and I don’t send invitations. I can add an appointment without other people.");
        switch(app.State(front)){
            case MailState.NewOutlook:return DirectStep.Say("This is the new Outlook. Only the classic Outlook for Windows can be controlled this way.");
            case MailState.Missing:return DirectStep.Say("The classic Outlook for Windows isn’t installed on this PC. That is the only Outlook that I can control this way.");
            // A name can only be looked up once Outlook is open, so this one looks and writes in one go.
            case MailState.Closed when mail.Verb==MailVerb.Write:return new(){Summary="Open Outlook and write the draft?",Button="Open Outlook",Run=gate=>Cold(mail,gate,out late),After=r=>Later(r)};
            case MailState.Closed:return DirectStep.Say("Outlook isn’t open. Open it first, then ask again.");
        }
        return Look(()=>Plan(mail));
    }
    /// <summary>A look, and every later look that its answer leads to. What went wrong is said in Outlook's place.</summary>
    DirectStep Look(Func<DirectStep> plan)
    {
        DirectStep step;
        try{step=app.Within(plan);}catch(InvalidOperationException e){return DirectStep.Say(e.Message);}
        return step with{Reply=step.Reply is {} reply?Big(reply):null,Yes=step.Yes is {} yes?()=>Look(yes):null,Named=step.Named is {} named?s=>Look(()=>named(s)):null,Choices=step.Choices?.Select(c=>(c.Label,(Func<DirectStep>)(()=>Look(c.Next)))).ToArray()};
    }
    MailDraft? late;
    DirectStep Plan(MailJob job)=>job.Verb switch{
        MailVerb.Write=>Write(job),MailVerb.Reply or MailVerb.Forward=>Current(n=>Answer(job,n),"answer or forward"),MailVerb.Send=>Send(),
        MailVerb.Find=>Find(job),MailVerb.Count=>Count(job),MailVerb.Open=>Chosen(job,n=>Open(n)),MailVerb.Read=>Chosen(job,Read),
        MailVerb.MarkRead or MailVerb.MarkUnread=>Current(n=>Mark(n,job.Verb==MailVerb.MarkRead)),MailVerb.Flag or MailVerb.Unflag=>Current(n=>Flag(n,job.Verb==MailVerb.Flag)),
        MailVerb.Move or MailVerb.Archive=>Current(n=>Move(job,n)),MailVerb.Delete=>Delete(),
        MailVerb.Agenda=>Agenda(job),MailVerb.Next=>Next(),MailVerb.Make=>Make(job),MailVerb.Drop=>Drop(job),_=>DirectStep.Other};

    /// <summary>One item. Both the change and a failure that comes after it end up in the report.</summary>
    static (JobReport,Exception?) One(string asked,Action gate,string name,Func<(string Said,JobChange? Change)> act,string nothing="Nothing was changed.")
    {
        var run=new JobRun(asked,gate);string said="";
        if(run.Next(name))
            try{var (text,change)=act();said=Big(text);run.Done(name,change);}
            catch(ChangedAnyway e){run.Failed(name,e.Message,Office.Change("Outlook",name,new("changed "+name+" in Outlook",Why:"look at it in Outlook")));}
            catch(InvalidOperationException e){run.Failed(name,e.Message);}
        return (run.Report(r=>r.Stopped?"Stopped. "+nothing:r.Failed>0?r.Items[0].Why:said),run.Reason);
    }

    // ---- What is open or selected
    DirectStep Current(Func<MailNote,DirectStep> then,string use="change")
    {
        var seen=app.Seen(front);
        if(seen.Draft!=null || seen.Note is {Draft:true})return DirectStep.Say($"That message is a draft that isn’t sent yet. I only {use} messages that you received or sent.");
        if(seen.Note is {} note)return then(note);
        return DirectStep.Say(seen.Event!=null?"An appointment is selected, not a message.":seen.Count>1?$"{seen.Count} messages are selected. Select one, then ask again.":
            seen.Other!=""?$"That is {seen.Other}, not a message, so I left it alone.":"No message is open or selected in Outlook. Select one first.");
    }
    /// <summary>The same message, still where it was when the person was told about it.</summary>
    MailNote Same(MailNote n)=>app.Get(n.Id,n.Store) is {} now && now.FolderId==n.FolderId && now.Subject==n.Subject && now.Address==n.Address?now:throw new InvalidOperationException("That message was moved, changed or deleted after I looked, so I left it alone.");
    DirectStep Chosen(MailJob job,Func<MailNote,DirectStep> then)
    {
        if(job.Query is {} query)return app.Find(query,1) is [var newest]?then(newest):None(query);
        if(job.At==0)return Current(then,"open or read");
        if(Listed is not {} last || DateTime.Now-last.At>TimeSpan.FromMinutes(10))return DirectStep.Other;// "The second one" of something else.
        if(job.At>last.List.Length)return DirectStep.Say($"The list has only {last.List.Length}.");
        return app.Get(last.List[job.At-1].Id,last.List[job.At-1].Store) is {} note?then(note):DirectStep.Say("That message isn’t there any more.");
    }

    // ---- Finding and reading
    static string Describe(MailQuery q,int n)=>(q.Unread?"unread ":"")+(n==1?"message":"messages")+(q.From!=""?" from "+Q(q.From,40):"")+(q.About!=""?" with "+Q(q.About,40)+" in the subject":"")+(q.Files?" with attachments":"")+(q.Day==""?"":" "+(q.Day=="this week"?"this week":"that came "+q.Day));
    static DirectStep None(MailQuery q)=>DirectStep.Say($"I found no {Describe(q,2)} in the Inbox.");
    static string Line(MailNote n)=>$"{Bare(n.From==""?n.Address:n.From,40)}, {Title(n.Subject)}, {At(n.When)}";
    DirectStep Find(MailJob job)
    {
        var found=app.Find(job.Query!,job.At<0?1:Shown+1);
        if(found.Length==0)return DirectStep.Answer(None(job.Query!).Reply!);
        var list=found.Take(Shown).ToArray();Listed=(DateTime.Now,list);
        if(found.Length==1)return new(){Question=$"{(job.At<0?"The newest one is":"I found one")}: {Line(found[0])}. Should I open it?",Button="Open it",Yes=()=>Open(found[0])};
        return new(){Question=$"{(found.Length>Shown?$"These are the newest {Shown}":$"I found {found.Length}")} {Describe(job.Query!,2)}:\n{string.Join("\n",list.Select((n,i)=>$"{i+1}. {Line(n)}"))}\nWhich one should I open?",
            Choices=list.Select(n=>($"{Bare(n.From==""?n.Address:n.From,40)}: {Bare(n.Subject)}",(Func<DirectStep>)(()=>Open(n)))).ToArray()};
    }
    DirectStep Count(MailJob job)
    {
        int n=app.Count(job.Query!);
        return DirectStep.Answer(n==0?$"There are no {Describe(job.Query!,2)} in the Inbox.":$"There {(n==1?"is":"are")} {n:N0} {Describe(job.Query!,n)} in the Inbox.");
    }
    DirectStep Read(MailNote n)
    {
        string text=app.Text(n);
        return DirectStep.Answer($"{About(n)}, {At(n.When)}. {(text.Trim()==""?"It has no text.":"It says: "+Q(text,700))}");
    }
    DirectStep Open(MailNote n)=>new(){Summary=$"Open {Title(n.Subject)}?",Button="Open",Run=gate=>One("open a message",gate,"the message",()=>{app.Open(n);return ($"{Title(n.Subject)} is open.",null);})};

    // ---- Marks, folders and Deleted Items
    DirectStep Mark(MailNote n,bool read)
    {
        string word=read?"read":"unread";
        if(n.Unread!=read)return DirectStep.Answer($"{Title(n.Subject)} is already marked as {word}.");
        return new(){Summary=$"Mark {Title(n.Subject)} as {word}?",Button="Mark",Run=gate=>One("mark as "+word,gate,"the message",()=>{
            app.MarkRead(Same(n),read);
            if(app.Get(n.Id,n.Store) is not {} now || now.Unread==read)throw new ChangedAnyway("Outlook didn’t keep that mark.");
            return ($"{Title(n.Subject)} is marked as {word}.",Office.Change("Outlook",Title(n.Subject),new($"marked {Title(n.Subject)} as {word}",()=>{
                if(app.Get(n.Id,n.Store) is not {} then)return "the message isn’t there any more";
                if(then.Unread==read)return "it was marked differently since";
                app.MarkRead(then,!read);return null;
            })));
        })};
    }
    DirectStep Flag(MailNote n,bool on)
    {
        if(n.Flagged==on)return DirectStep.Answer($"{Title(n.Subject)} {(on?"already has a flag":"has no flag")}.");
        return new(){Summary=$"{(on?"Flag":"Remove the flag from")} {Title(n.Subject)}?",Button=on?"Flag":"Remove the flag",Run=gate=>One(on?"flag a message":"remove a flag",gate,"the message",()=>{
            app.Flag(Same(n),on);
            if(app.Get(n.Id,n.Store) is not {} now || now.Flagged!=on)throw new ChangedAnyway("Outlook didn’t keep that flag. Some accounts don’t have flags.");
            string did=on?$"flagged {Title(n.Subject)}":$"removed the flag from {Title(n.Subject)}";
            // The date and reminder of the old flag are gone, so a new flag would not be the same.
            return ($"{(on?"Flagged":"Removed the flag from")} {Title(n.Subject)}.",Office.Change("Outlook",Title(n.Subject),!on?new(did,Why:"flag it again in Outlook"):new(did,()=>{
                if(app.Get(n.Id,n.Store) is not {} then)return "the message isn’t there any more";
                if(!then.Flagged)return "the flag was removed since";
                app.Flag(then,false);return null;
            })));
        })};
    }
    DirectStep Move(MailJob job,MailNote n)
    {
        bool archive=job.Verb==MailVerb.Archive;
        var bin=app.Bin(n.Store);
        var all=app.Folders(n.Store).Where(f=>f.Id!=bin?.Id).ToArray();
        string want=FileRequest.Fold(job.Text);
        string[] names=archive?["archive","archief","archiv","archivo","archives","archivio","arquivo"]:[want];
        var fits=all.Where(f=>names.Contains(FileRequest.Fold(f.Name))).ToArray();
        if(fits.Length==0 && !archive)fits=all.Where(f=>want.Split(' ',StringSplitOptions.RemoveEmptyEntries) is {Length:>0} w && w.All(x=>FileRequest.Names(f.Name,x))).ToArray();
        if(fits.Length==0)return DirectStep.Say(archive?"This account has no folder called Archive. Say which folder to use, such as “move this message to the Done folder”.":$"I found no mail folder called {Q(job.Text)} in this account.");
        if(fits.Length==1)return Move(n,fits[0]);
        var some=fits.Take(6).ToArray();
        return new(){Question="Which folder: "+string.Join(", ",some.Select((f,i)=>$"{i+1}. {Q(f.Path,80)}"))+"?",Choices=some.Select(f=>(f.Path,(Func<DirectStep>)(()=>Move(n,f)))).ToArray()};
    }
    DirectStep Move(MailNote n,MailFolder to)
    {
        if(n.FolderId==to.Id)return DirectStep.Answer($"{Title(n.Subject)} is already in {Q(to.Name)}.");
        return new(){Summary=$"Move {Title(n.Subject)} to {Q(to.Name)}?",Button="Move",Run=gate=>One("move a message",gate,"the message",()=>{
            Same(n);
            return ($"Moved {About(n)} to {Q(to.Name)}.",Office.Change("Outlook",Q(to.Name),new($"moved {Title(n.Subject)} to {Q(to.Name)}",Back(app.Move(n.Id,n.Store,to),n,to))));
        })};
    }
    Func<string?> Back(string id,MailNote n,MailFolder now)
    {
        if(app.Get(id,n.Store) is not {} there || there.FolderId!=now.Id)throw new ChangedAnyway($"Outlook moved the message, but I couldn’t see it in {Q(now.Name)}. Look for it there.");
        return ()=>{
            if(app.Get(id,n.Store) is not {} then || then.FolderId!=now.Id)return "the message was moved or deleted since";
            app.Move(id,n.Store,new(n.FolderId,n.Store,n.Folder,n.Folder));return null;
        };
    }
    DirectStep Delete()
    {
        // "Delete this" can also be about the selected appointment.
        var seen=app.Seen(front);
        if(seen.Event is {} e)return Drop(e);
        return Current(n=>{
            if(n.Deleted)return DirectStep.Say($"{Title(n.Subject)} is already in Deleted Items. I never delete a message for good.");
            if(app.Bin(n.Store) is not {} bin)return DirectStep.Say("This account has no Deleted Items folder that I can find, so I left the message alone.");
            return new(){Question=$"Move {About(n)} to Deleted Items?",Summary=$"Move {About(n)} to Deleted Items?",Button="Delete",Run=gate=>One("delete a message",gate,"the message",()=>{
                Same(n);
                return ($"{Title(n.Subject)} is in Deleted Items now.",Office.Change("Outlook","Deleted Items",new($"deleted {Title(n.Subject)}",Back(app.Move(n.Id,n.Store,bin),n,bin))));
            })};
        },"delete");
    }

    // ---- Drafts
    /// <summary>Turns names into people, one at a time, and asks about each that isn't clear.</summary>
    DirectStep People((string Words,string Kind)[] all,Func<MailPerson[],DirectStep> then,MailPerson[]? done=null)
    {
        done??=[];
        if(done.Length==all.Length)return then(done.DistinctBy(p=>p.Address==""?p.Name:p.Address.ToLowerInvariant()).ToArray());
        var (words,kind)=all[done.Length];
        DirectStep With(MailPerson p)=>People(all,then,[..done,p with{Kind=kind}]);
        if(app.Resolve(words) is {} one)return With(one);
        if(words.Contains('@'))return DirectStep.Say($"Outlook doesn’t accept the address {Q(words,100)}. I wrote nothing.");
        var known=app.Known(words).DistinctBy(p=>p.Address.ToLowerInvariant()).ToArray();
        if(known.Length==0)return DirectStep.Say($"Outlook can’t tell who {Q(words)} is. It knows nobody by that name, or several people. Say the whole name or the address. I wrote nothing.");
        if(known.Length==1)return new(){Question=$"Outlook isn’t sure who {Q(words)} is. Do you mean {Who(known[0])}?",Yes=()=>With(known[0])};
        var some=known.Take(6).ToArray();
        return new(){Question=$"Who do you mean by {Q(words)}: "+string.Join(", ",some.Select((p,i)=>$"{i+1}. {Who(p)}"))+"?",Choices=some.Select(p=>(Who(p),(Func<DirectStep>)(()=>With(p)))).ToArray()};
    }
    static (string,string)[] Asked(MailJob job)=>[..job.To.Select(p=>(p,"To")),..job.Cc.Select(p=>(p,"Cc")),..job.Bcc.Select(p=>(p,"Bcc"))];
    DirectStep Write(MailJob job)=>People(Asked(job),to=>Draft(job,to.Length==0?"Write a new message?":$"Write a draft to {Join(to.Select(Who))}?","the draft",()=>app.Write(to,job.Subject,job.Text)));
    DirectStep Answer(MailJob job,MailNote n)
    {
        if(job.Verb==MailVerb.Forward)return People(Asked(job),to=>Draft(job,$"Write a draft that forwards {About(n)} to {Join(to.Select(Who))}?","the draft",()=>app.Answer(Same(n),"forward",to,job.Text)));
        // "Reply to Dana" is about a message from Dana. Another one that happens to be selected is not it.
        if(job.To is [var who] && !FileRequest.Fold(who).Split(' ').All(w=>FileRequest.Names(n.From,w)) && !who.Equals(n.Address,StringComparison.OrdinalIgnoreCase))
            return DirectStep.Say($"The message here is from {Who(n.From,n.Address)}, not from {Q(who)}. Select the right one first.");
        return Draft(job,$"Write a reply to {(job.All?"everyone on ":"")}{About(n)}?","the reply",()=>app.Answer(Same(n),job.All?"all":"reply",[],job.Text));
    }
    DirectStep Draft(MailJob job,string summary,string name,Func<MailDraft> write)
    {
        MailDraft? made=null;
        return new(){Summary=summary,Button="Write",Run=gate=>One("write a draft",gate,name,()=>{
            made=null;var draft=write();
            var (said,change,good)=Made(job,draft);if(good)made=draft;
            return (said,change);
        },"Nothing was written."),After=r=>r.Complete && made is {} d && !job.Keep?Ask(d,job.All):null};
    }
    /// <summary>What is true of the new draft. Good means that a question about sending makes sense.</summary>
    (string Said,JobChange Change,bool Good) Made(MailJob job,MailDraft d)
    {
        string kind=job.Verb switch{MailVerb.Reply=>job.All?"reply to everyone":"reply",MailVerb.Forward=>"forwarded message",_=>"draft"};
        var change=Office.Change("Outlook",Title(d.Subject),new($"wrote a {kind} in Outlook",()=>app.Discard(d.Print)));
        string said=$"The {kind}{(job.Verb==MailVerb.Write && d.To.Length>0?" to "+Join(d.To.Take(3).Select(p=>Bare(p.Name==""?p.Address:p.Name,40)))+(d.To.Length>3?$" and {d.To.Length-3} more":""):"")} is open in Outlook. It isn’t sent.";
        if(!Flat(d.Text).StartsWith(Flat(job.Text),StringComparison.Ordinal))return ($"{said} Its text isn’t exactly what you said, so check it.",change,false);
        if(job.Keep)return (said,change,false);
        // Nothing to send yet. The person goes on in the window.
        if(d.To.Length==0)return (said+" It has no address yet.",change,false);
        if(job.Text=="" && job.Verb!=MailVerb.Forward)return (said+" It has no text yet.",change,false);
        return Unfit(d) is {} why?($"{said} {why}",change,false):(said,change,true);
    }
    static string Flat(string s)=>Regex.Replace(s,@"[\s\u00a0]+"," ").Trim();
    /// <summary>Why a message is not one to ask about.</summary>
    static string? Unfit(MailDraft d)=>d.To.Length==0?"It has no address yet, so there is nothing to send.":
        d.To.FirstOrDefault(p=>!p.Known) is {} odd?$"Outlook doesn’t know the address {Q(odd.Name)}. Correct it first.":
        d.To.FirstOrDefault(p=>p.Address=="" && !p.Group) is {} hidden?$"Outlook doesn’t show me the real address of {Q(hidden.Name)}, so send this one yourself.":
        d.To.Length>Most?$"It goes to {d.To.Length} addresses. I send to {Most} at most, so send this one yourself.":null;
    DirectStep Ask(MailDraft d,bool all=false)
    {
        string Group(string kind)=>Join(d.To.Where(p=>p.Kind==kind).Select(Who));
        string to=string.Join(", ",new[]{("To",""),("Cc","with a copy to "),("Bcc","with a hidden copy to ")}.Where(k=>d.To.Any(p=>p.Kind==k.Item1)).Select(k=>k.Item2+Group(k.Item1)));
        string text=all?"This is a reply to everyone. ":"";
        if(d.To.Length>Many || all && d.To.Length>1)text+=$"It goes to {d.To.Length} addresses. ";
        text+=Flat(d.Text)==""?"It has no text. ":$"The text begins {Q(d.Text,120)}. ";
        if(d.Files.Length>0)text+=$"Attached: {string.Join(", ",d.Files.Select(f=>Q(f)))}. ";
        if(d.Pictures.Length>0)text+=d.Pictures.Length==1?"There is a picture in the text. ":$"There are {d.Pictures.Length} pictures in the text. ";
        string question=$"{text}Shall I send {Title(d.Subject)} to {to}?";
        return new(){Question=question,Summary=question,Button="Send",Sends=true,Run=gate=>Go(d,gate)};
    }
    DirectStep Send()
    {
        var seen=app.Seen(front);
        if(seen.Draft is not {} d)return DirectStep.Say("The message to send has to be open in its own window in Outlook. I don’t see one in front.");
        if(d.Inline)return DirectStep.Say("This message is still inside the main Outlook window. Choose Pop Out above it, then say “send it” again.");
        return Unfit(d) is {} why?DirectStep.Say(why):Ask(d);
    }
    (JobReport,Exception?) Go(MailDraft d,Action gate)
    {
        const string unclear="It isn’t clear whether the message went out. Look in the Outbox and in Sent Items before you send it again.";
        var run=new JobRun("send a message",gate);string said="";
        void Doubt()=>run.Failed("the message",unclear,Office.Change("Outlook",Title(d.Subject),new($"tried to send {Title(d.Subject)}",Why:"look in the Outbox and in Sent Items")));
        if(run.Next("the message")){
            bool tried=false;
            try{
                int same=app.Drafts(d.Print);
                if(same==0)run.Failed("the message","The message was changed or closed after I asked, so I sent nothing. Say “send it” when it is in front to check it again.");
                else if(same>1)run.Failed("the message","Two open messages are exactly the same, so I sent nothing. Close one of them first.");
                else{
                    // From here nothing is ever tried a second time.
                    tried=true;app.Send(d.Print);
                    if(app.Drafts(d.Print)>0)Doubt();
                    else{
                        said=$"{Big(Title(d.Subject))} was handed to Outlook to send. It can wait in the Outbox for a while.";
                        run.Done("the message",Office.Change("Outlook",Title(d.Subject),new($"sent {Title(d.Subject)}",Why:"a sent message can’t be taken back")));
                    }
                }
            }
            catch(ChangedAnyway){Doubt();}
            // After the send itself, a failed look says nothing about the send.
            catch(InvalidOperationException e){if(tried && e is not MailUnsent)Doubt();else run.Failed("the message",e.Message);}
        }
        return (run.Report(r=>r.Stopped?"Stopped. Nothing was sent.":r.Failed>0?r.Items[0].Why:said),run.Reason);
    }
    /// <summary>Outlook was closed. It opens, looks up the names and writes, and says so when a name isn't clear.</summary>
    (JobReport,Exception?) Cold(MailJob job,Action gate,out MailDraft? made)
    {
        MailDraft? good=null;
        var result=One("write a draft",gate,"the draft",()=>{
            const string opened="Outlook wasn’t open, so I opened it. ";
            app.Start();
            MailPerson[]? to=null;
            var step=People(Asked(job),p=>{to=p;return DirectStep.Other;});
            if(to==null)throw new InvalidOperationException(opened+(step.Reply??$"It isn’t sure who you mean. {step.Question} Ask again with the whole name or the address. I wrote nothing."));
            var d=app.Write(to,job.Subject,job.Text);var (said,change,fine)=Made(job,d);
            if(fine)good=d;
            return (opened+said,change);
        },"Nothing was written.");
        made=good;return result;
    }
    DirectStep? Later(JobReport r)=>r.Complete && late is {} d?Ask(d):null;

    // ---- Calendar
    static string Slot(MailEvent e)=>$"{(e.AllDay?"all day":$"{Clock(e.Start)} to {(e.End.Date==e.Start.Date || e.End==e.Start.Date.AddDays(1)?"":Date(e.End)+" at ")}{Clock(e.End)}")}, {(e.Title.Trim()==""?"no title":Q(e.Title))}{(e.Place.Trim()==""?"":" at "+Q(e.Place,40))}";
    DirectStep Agenda(MailJob job)
    {
        var all=app.Events(job.From,job.Until,11);
        string day=Date(job.From);
        if(all.Length==0)return DirectStep.Answer($"Your calendar has nothing for {day}.");
        return DirectStep.Answer($"For {day} there {(all.Length==1?"is 1 entry":all.Length>10?"are more than 10 entries, starting with these":$"are {all.Length} entries")}:\n"+string.Join("\n",all.Take(10).Select(Slot)));
    }
    DirectStep Next()
    {
        var now=DateTime.Now;
        var next=app.Events(now,now.AddDays(60),30).FirstOrDefault(e=>e.Start>=now);
        return DirectStep.Answer(next==null?"Your calendar has nothing in the next 60 days.":$"Next is {Date(next.Start)}, {Slot(next)}.");
    }
    DirectStep Make(MailJob job)
    {
        if(job.Text=="")return new(){Question="What should I call the appointment?",Named=name=>Make(job with{Text=name})};
        if(job.When.Start is not {} start)return new(){Question=job.When.Unclear!=""?$"I’m not sure which day {Q(job.When.Unclear)} is. Say the date, such as “March 5”.":
            $"When is {Q(job.Text)}? Say the {(job.When.Day!=null?"time, such as “at 3 pm”":job.When.At!=null?"day, such as “tomorrow”":"day and the time, such as “tomorrow at 3 pm”")}.",
            Named=words=>{var more=MailTime.Take(ref words,DateTime.Now);return more.Day==null && more.At==null && more.Unclear==""?DirectStep.Say("I didn’t understand that as a day or a time, so I added nothing."):Make(job with{When=job.When.With(more)});}};
        if(start<DateTime.Now)return DirectStep.Say($"{At(start)} has already passed, so I added nothing.");
        int minutes=job.When.Minutes>0?job.When.Minutes:30;
        if(minutes>24*60)return DirectStep.Say("That is longer than a day, so I added nothing.");
        return new(){Summary=$"Add {Q(job.Text)} to your calendar {At(start)}?",Button="Add",Run=gate=>One("add an appointment",gate,"the appointment",()=>{
            var clash=app.Events(start,start.AddMinutes(minutes),10).FirstOrDefault(e=>!e.AllDay);
            var made=app.Make(job.Text,start,minutes);
            if(made.Start!=start || made.Title!=job.Text)throw new ChangedAnyway("Outlook added the appointment, but not exactly as you said. Check it in your calendar.");
            string said=$"Added {Q(job.Text)} to your calendar, {At(start)}, for {Span(minutes)}.";
            if(Regex.IsMatch(job.Text,@"\bwith \S",RegexOptions.IgnoreCase))said+=" Nobody was invited.";
            if(clash!=null)said+=$" It overlaps with {Q(clash.Title)}.";
            return (said,Office.Change("Outlook","Calendar",new($"added {Q(job.Text)} to the calendar",()=>{
                if(app.Event(made.Id,made.Store) is not {} now || now.Deleted)return "the appointment isn’t there any more";
                if(now!=made)return "the appointment was changed since";
                if(app.Bin(made.Store) is not {} bin)return "I found no Deleted Items folder";
                app.Move(made.Id,made.Store,bin);return null;
            })));
        },"Nothing was added.")};
    }
    static string Span(int m)=>m%60==0?m==60?"1 hour":$"{m/60} hours":m<60?$"{m} minutes":$"{m/60} hour{(m/60==1?"":"s")} and {m%60} minutes";
    DirectStep Drop(MailJob job)
    {
        if(job.Text=="" && job.When.Day==null)return app.Seen(front).Event is {} seen?Drop(seen):DirectStep.Say("No appointment is open or selected in Outlook. Select one, or say its name.");
        var from=job.When.Day??DateTime.Now;var until=job.When.Day?.AddDays(1)??from.AddDays(60);
        string[] words=FileRequest.Fold(job.Text).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var fits=app.Events(from,until,200).Where(e=>words.All(w=>FileRequest.Names(e.Title,w)) && (job.When.At is not {} at || e.Start.TimeOfDay==at)).ToArray();
        if(fits.Length==0)return DirectStep.Say($"I found no appointment{(job.Text==""?"":" called "+Q(job.Text))} {(job.When.Day==null?"in the next 60 days":"for "+Date(from))}.");
        if(fits.Length==1)return Drop(fits[0]);
        // One series fills the list with the same name, and it is refused anyway.
        if(fits.All(e=>e.Series && e.Id==fits[0].Id))return Drop(fits[0]);
        var some=fits.Take(6).ToArray();
        return new(){Question="Which appointment: "+string.Join(", ",some.Select((e,i)=>$"{i+1}. {Q(e.Title)}, {At(e.Start)}"))+"?",Choices=some.Select(e=>($"{Bare(e.Title)} {At(e.Start)}",(Func<DirectStep>)(()=>Drop(e)))).ToArray()};
    }
    DirectStep Drop(MailEvent e)
    {
        if(e.Meeting)return DirectStep.Say($"{Q(e.Title)} is a meeting with other people. Deleting it can send them a message, so do that yourself in Outlook.");
        if(e.Series)return DirectStep.Say($"{Q(e.Title)} repeats. Delete it yourself in Outlook, so you can choose one day or all of them.");
        if(e.Deleted)return DirectStep.Say($"{Q(e.Title)} is already in Deleted Items. I never delete an appointment for good.");
        if(app.Bin(e.Store) is not {} bin)return DirectStep.Say("I found no Deleted Items folder for this calendar, so I left the appointment alone.");
        string question=$"Move the appointment {Q(e.Title)}, {At(e.Start)}, to Deleted Items?";
        return new(){Question=question,Summary=question,Button="Delete",Run=gate=>One("delete an appointment",gate,"the appointment",()=>{
            if(app.Event(e.Id,e.Store)!=e)throw new InvalidOperationException("The appointment was changed or deleted after I asked, so I left it alone.");
            string id=app.Move(e.Id,e.Store,bin);
            if(app.Event(id,e.Store) is not {Deleted:true})throw new ChangedAnyway("Outlook moved the appointment, but I couldn’t see it in Deleted Items. Look for it there.");
            return ($"{Q(e.Title)} is in Deleted Items now.",Office.Change("Outlook","Calendar",new($"deleted the appointment {Q(e.Title)}",()=>{
                if(app.Event(id,e.Store) is not {Deleted:true})return "the appointment was moved or deleted since";
                app.Move(id,e.Store,new(e.FolderId,e.Store,"Calendar","Calendar"));return null;
            })));
        })};
    }
}
/// <summary>The message surely was not sent.</summary>
internal sealed class MailUnsent(string message):InvalidOperationException(message);
