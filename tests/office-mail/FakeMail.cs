namespace DrewOrbit;

/// <summary>A small Outlook in memory: folders with messages, open drafts, contacts, a calendar and an Outbox.</summary>
sealed class FakeMail:IMail
{
    internal MailState Now=MailState.Ready;internal int Sends,Starts;internal string Signature="\nRegards, me";
    internal string? Fail;internal string SendFault="";internal bool Hangs;internal string? Lost;
    internal readonly MailFolder Inbox=new("f1","s","Inbox","Inbox"),Trash=new("f3","s","Deleted Items","Deleted Items");
    internal readonly List<MailFolder> All=[];
    internal readonly List<MailNote> Notes=[];internal readonly Dictionary<string,string> Texts=[];
    internal readonly List<MailDraft> Drafts_=[],Sent=[];internal readonly List<MailEvent> Days=[];
    internal readonly Dictionary<string,MailPerson> Book=new(StringComparer.OrdinalIgnoreCase);internal readonly List<MailPerson> Contacts=[];
    internal MailSeen Front=new(Count:0);internal Func<MailDraft,MailDraft> Odd=d=>d;int next=100;
    internal FakeMail(){All.AddRange([Inbox,Trash,new("f4","s","Done","Done"),new("f5","s","Client Work","Inbox / Client Work"),new("f6","s","Taxes","Inbox / Taxes"),new("f7","s","Taxes","Old / Taxes")]);}
    internal MailNote Got(string from,string address,string subject,string text="Hello",bool unread=true,DateTime? when=null,bool select=false)
    {
        var n=new MailNote("m"+next++,"s",from,address,subject,when??DateTime.Now.AddMinutes(-Notes.Count-1),unread,false,"f1","Inbox");
        Notes.Add(n);Texts[n.Id]=text;if(select)Front=new(Note:n);return n;
    }
    void Check(string what){if(Fail==what){Fail=null;throw new InvalidOperationException("Outlook is busy.");}if(Lost==what){Lost=null;throw new ChangedAnyway("It changed, but the check failed.");}}
    public MailState State(nint front)=>Now;
    public void Start(){Starts++;Now=MailState.Ready;}
    public T Within<T>(Func<T> look)=>Hangs?throw new InvalidOperationException("Outlook hasn’t answered."):look();
    public MailSeen Seen(nint front)=>Front.Note is {} n?Front with{Note=Get(n.Id,n.Store)}:Front;
    public MailNote? Get(string id,string store)=>Notes.Find(n=>n.Id==id);
    public string Text(MailNote n)=>Texts[n.Id];
    IEnumerable<MailNote> Fits(MailQuery q)=>Notes.Where(n=>n.FolderId=="f1" && (!q.Unread || n.Unread) && (q.From=="" || (n.From+" "+n.Address).Contains(q.From,StringComparison.OrdinalIgnoreCase)) && (q.About=="" || n.Subject.Contains(q.About,StringComparison.OrdinalIgnoreCase)) && q.Holds(n.When)).OrderByDescending(n=>n.When);
    public MailNote[] Find(MailQuery q,int most)=>Fits(q).Take(most).ToArray();
    public int Count(MailQuery q)=>Fits(q).Count();
    internal string Opened="";
    public void Open(MailNote n)=>Opened=n.Id;
    void Put(MailNote n,MailNote now)=>Notes[Notes.FindIndex(x=>x.Id==n.Id)]=now;
    internal void Edit(MailNote n,Func<MailNote,MailNote> how)=>Put(n,how(Get(n.Id,"s")!));
    public void MarkRead(MailNote n,bool read){Check("mark");Put(n,Get(n.Id,"s")! with{Unread=!read});}
    public void Flag(MailNote n,bool on){Check("flag");Put(n,Get(n.Id,"s")! with{Flagged=on});}
    public MailFolder[] Folders(string store)=>All.ToArray();
    public MailFolder? Bin(string store)=>All.Find(f=>f.Id=="f3");
    public string Move(string id,string store,MailFolder to)
    {
        Check("move");string now="m"+next++;
        if(Days.FindIndex(e=>e.Id==id) is >=0 and var i){Days[i]=Days[i] with{Id=now,FolderId=to.Id,Deleted=to.Id=="f3"};return now;}
        int at=Notes.FindIndex(n=>n.Id==id);if(at<0)throw new InvalidOperationException("It isn’t there any more.");
        Texts[now]=Texts[id];Notes[at]=Notes[at] with{Id=now,FolderId=to.Id,Folder=to.Name,Deleted=to.Id=="f3"};return now;
    }
    public MailPerson? Resolve(string w)=>Book.TryGetValue(w,out var p)?p:System.Text.RegularExpressions.Regex.IsMatch(w,"^[^@]+@[^@]+$")?new(w,w):null;
    public MailPerson[] Known(string w)=>Contacts.Where(p=>FileRequest.Names(p.Name,w.ToLowerInvariant())).ToArray();
    MailDraft Keep(MailDraft d){Check("write");d=Odd(d);Drafts_.Add(d);Front=new(Draft:d);return d;}
    public MailDraft Write(MailPerson[] to,string subject,string text)=>Keep(new(to,subject,text+Signature,[],[]));
    public MailDraft Answer(MailNote n,string how,MailPerson[] to,string text)=>Keep(new(how=="forward"?to:how=="all"?[new(n.From,n.Address),new("Bob","bob@example.com"),new("Eve","eve@example.com","Cc")]:[new(n.From,n.Address)],(how=="forward"?"FW: ":"RE: ")+n.Subject,text+Signature+"\nFrom: "+n.From+"\n"+Texts[n.Id],how=="forward"?["plan.pdf"]:[],[]));
    public int Drafts(string print){Check("look");return Drafts_.Count(d=>d.Print==print);}
    public void Send(string print)
    {
        Sends++;var d=Drafts_.Single(x=>x.Print==print);
        if(SendFault=="refused")throw new MailUnsent("Outlook is busy, so nothing was sent.");
        if(SendFault=="unclear")throw new ChangedAnyway("?");
        if(SendFault=="stays")return;
        Drafts_.Remove(d);Sent.Add(d);if(SendFault=="blind")Fail="look";
    }
    public string? Discard(string print){int i=Drafts_.FindIndex(d=>d.Print==print);if(i<0)return "it was changed, sent or closed since";Drafts_.RemoveAt(i);return null;}
    public MailEvent[] Events(DateTime from,DateTime until,int most)=>Days.Where(e=>!e.Deleted && e.Start<until && e.End>from).OrderBy(e=>e.Start).Take(most).ToArray();
    public MailEvent? Event(string id,string store)=>Days.Find(e=>e.Id==id);
    public MailEvent Make(string title,DateTime start,int minutes){Check("make");var e=new MailEvent("e"+next++,"s",title,start,start.AddMinutes(minutes),FolderId:"f9");Days.Add(e);return e;}
}
