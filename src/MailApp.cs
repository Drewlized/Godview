using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CSharp.RuntimeBinder;

namespace DrewOrbit;

/// <summary>
/// The classic Outlook that is open on this PC, through its own object model. Every method must run on an STA thread.
/// Only Start opens Outlook, and only Send sends. Items are found by their id again for every step.
/// </summary>
internal sealed class MailApp:IMail
{
    const string Program="Outlook.Application",Tag="http://schemas.microsoft.com/mapi/proptag/";
    static readonly OfficeCom com=new("Outlook","Outlook is busy, or a box is open in it. Answer that box yourself, then ask again.");
    static T Do<T>(Func<T> work)=>com.Do(()=>{
        try{return work();}
        catch(COMException e)when((uint)e.HResult==0x80004004){throw new InvalidOperationException("Outlook stopped that. If it showed a security box, that box needs your own answer. Then ask again.");}
    });
    static void Do(Action work)=>Do(()=>{work();return 0;});
    static T Then<T>(string done,Func<T> work){try{return Do(work);}catch(InvalidOperationException e){throw new ChangedAnyway(done+" "+e.Message);}}
    static bool Refused(COMException e)=>(uint)e.HResult is 0x80010001 or 0x8001010A;
    static bool Gone(COMException e)=>(uint)e.HResult is 0x800706BA or 0x800706BE or 0x80010108;
    /// <summary>For things that an account or an item may not have.</summary>
    static T? Try<T>(Func<T?> work){try{return work();}catch(COMException e)when(!Refused(e) && !Gone(e) && (uint)e.HResult!=0x80004004){return default;}catch(Exception e)when(e is RuntimeBinderException or InvalidCastException){return default;}}

    public MailState State(nint front)
    {
        bool newer=Desktop.WindowsOf("olk").Length>0;
        if(front!=0 && Desktop.AppOf(front)=="olk")return MailState.NewOutlook;
        if(!OfficeCom.Installed(Program))return newer?MailState.NewOutlook:MailState.Missing;
        // It can also run without a window.
        if(Desktop.WindowsOf("outlook").Length>0 || OfficeCom.Running(Program)!=null)return MailState.Ready;
        return newer?MailState.NewOutlook:MailState.Closed;
    }
    static dynamic/*Application*/ App()
    {
        if(OfficeCom.Running(Program) is {} found)return (dynamic/*Application*/)found;
        // It isn't listed until its window lost the focus once. It only ever runs once, so this gives the open one.
        if(Desktop.WindowsOf("outlook").Length==0)throw new InvalidOperationException("Outlook was closed.");
        try{return (dynamic/*Application*/)Activator.CreateInstance(Type.GetTypeFromProgID(Program,true)!)!;}
        catch(COMException e)when(!Refused(e)){throw new InvalidOperationException("Outlook is open but doesn’t let me in. It may be starting, or running as administrator.");}
    }
    static dynamic/*NameSpace*/ Session()=>App().Session;
    public void Start()
    {
        object app=Do(()=>Activator.CreateInstance(Type.GetTypeFromProgID(Program,true)!)!);
        // Looking at the Inbox signs in with the usual profile. Its window keeps Outlook open.
        object inbox=Do(()=>(object)((dynamic/*Application*/)app).GetNamespace("MAPI").GetDefaultFolder((dynamic/*OlDefaultFolders*/)6));// olFolderInbox
        Do(()=>{((dynamic/*Folder*/)inbox).Display();});
    }
    public T Within<T>(Func<T> look)
    {
        T result=default!;Exception? failed=null;
        var thread=new Thread(()=>{try{result=look();}catch(Exception e){failed=e;}}){IsBackground=true,Name="Outlook look"};
        if(OperatingSystem.IsWindows())thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if(!thread.Join(12000))throw new InvalidOperationException("Outlook hasn’t answered. If it shows a security box, answer that box yourself, then ask again. I changed nothing.");
        if(failed!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
        return result;
    }

    // ---- What is there
    static int Kind(object? item)=>item==null?0:(int)((dynamic)item).Class;// Every object in Outlook has a class.
    const int Message=43,Appointment=26,Explorer=34,Inspector=35;
    static string Caption(object window)=>Kind(window)==Inspector?(string)((dynamic/*Inspector*/)window).Caption:(string)((dynamic/*Explorer*/)window).Caption;
    /// <summary>The Outlook window with the title of the window in front, otherwise the one Outlook itself calls active.</summary>
    static object? Front(dynamic/*Application*/ app,nint front)
    {
        object? active=(object?)app.ActiveWindow();
        if(front==0 || Desktop.AppOf(front)!="outlook")return active;
        string title=Plain(Desktop.Name(front));
        bool Fits(object w)=>Plain(Caption(w)) is var c && (c==title || title.EndsWith('…') && c.StartsWith(title[..^1],StringComparison.Ordinal));
        if(active!=null && Fits(active))return active;
        var fits=new List<object>();
        foreach(dynamic/*Inspector*/ w in app.Inspectors)if(Fits((object)w))fits.Add((object)w);
        foreach(dynamic/*Explorer*/ w in app.Explorers)if(Fits((object)w))fits.Add((object)w);
        return fits.Count==1?fits[0]:active;
    }
    static string Plain(string s)=>Regex.Replace(s,@"[\p{C}\s]+"," ").Trim();
    public MailSeen Seen(nint front)=>Do(()=>{
        object? window=Front(App(),front),item=null;
        if(window==null)return new MailSeen(Count:0);
        if(Kind(window)==Inspector){
            item=(object?)((dynamic/*Inspector*/)window).CurrentItem;
            if(Kind(item)==Message && !(bool)((dynamic/*MailItem*/)item!).Sent)return new(Draft:Draft((dynamic/*MailItem*/)item!));
        }
        else{
            dynamic/*Explorer*/ view=(dynamic/*Explorer*/)window;
            // A reply that is written inside the main window. Older versions don't have it.
            if(Try<object>(()=>(object?)view.ActiveInlineResponse) is {} inside && Kind(inside)==Message)return new(Draft:new([],"","",[],[],Inline:true));
            dynamic/*Selection*/ chosen=view.Selection;int count=chosen.Count;
            if(count!=1)return new(Count:count);
            foreach(object one in chosen)item=one;
        }
        return Kind(item) switch{
            Message=>new(Note:Note(item!,true)),Appointment=>new(Event:Event(item!)),
            >=53 and <=57 or 181=>new(Other:"a meeting request or an answer to one"),46=>new(Other:"a delivery report"),48 or 49 or 50 or 51 or 52=>new(Other:"a task"),40=>new(Other:"a contact"),0=>new(Count:0),_=>new(Other:"another kind of item")};
    });
    static object? Item(string id,string store)
    {
        try{return (object?)Session().GetItemFromID(id,store);}
        catch(COMException e)when(!Refused(e) && !Gone(e)){return null;}
    }
    static MailNote Note(object item,bool where)
    {
        dynamic/*MailItem*/ mail=(dynamic/*MailItem*/)item;dynamic/*Folder*/ folder=(dynamic/*Folder*/)mail.Parent;
        bool sent=mail.Sent;
        return new((string)mail.EntryID,(string)folder.StoreID,(string?)mail.SenderName??"",Sender(mail),(string?)mail.Subject??"",(DateTime)mail.ReceivedTime,(bool)mail.UnRead,(bool)mail.IsMarkedAsTask || (int)mail.FlagStatus==2,// olFlagMarked
            (string)folder.EntryID,(string)folder.Name,!sent,where && Binned(folder));
    }
    static string Sender(dynamic/*MailItem*/ mail)
    {
        if((string?)mail.SenderEmailType!="EX")return (string?)mail.SenderEmailAddress??"";
        // Inside a company the address is an internal code. The real one is asked for.
        string found=Try<string>(()=>mail.Sender is {} who?Smtp(who):"")??"";
        return found!=""?found:Try<string>(()=>(string?)mail.PropertyAccessor.GetProperty(Tag+"0x5D01001F"))??"";
    }
    static string Smtp(dynamic/*AddressEntry*/ entry)
    {
        string address=(string?)entry.Address??"";
        if((string?)entry.Type!="EX")return address.StartsWith('/')?"":address;
        string found=Try<string>(()=>entry.GetExchangeUser() is {} user?(string?)user.PrimarySmtpAddress:null)??"";
        if(found=="")found=Try<string>(()=>entry.GetExchangeDistributionList() is {} list?(string?)list.PrimarySmtpAddress:null)??"";
        if(found=="")found=Try<string>(()=>(string?)entry.PropertyAccessor.GetProperty(Tag+"0x39FE001F"))??"";
        return found.Contains('@')?found:"";
    }
    static bool Binned(dynamic/*Folder*/ folder)
    {
        object? bin=Try<object>(()=>(object?)folder.Store.GetDefaultFolder((dynamic/*OlDefaultFolders*/)3));// olFolderDeletedItems
        if(bin==null)return false;
        string id=((dynamic/*Folder*/)bin).EntryID;dynamic/*NameSpace*/ session=folder.Session;object? at=(object)folder;
        for(int i=0;i<20 && Kind(at)==2;i++){// olFolder
            dynamic/*Folder*/ one=(dynamic/*Folder*/)at!;
            if((bool)session.CompareEntryIDs((string)one.EntryID,id))return true;
            at=(object?)one.Parent;
        }
        return false;
    }
    public MailNote? Get(string id,string store)=>Do(()=>Item(id,store) is {} item && Kind(item)==Message?Note(item,true):null);
    static dynamic/*MailItem*/ Mail(MailNote note)=>Item(note.Id,note.Store) is {} item && Kind(item)==Message?(dynamic/*MailItem*/)item:throw new InvalidOperationException("That message isn’t there any more.");
    public string Text(MailNote note)=>Do(()=>(string?)Mail(note).Body??"");

    /// <summary>The Inbox of every own account. Shared mailboxes, public folders and archives without an Inbox stay out.</summary>
    static List<object> Inboxes()
    {
        var all=new List<object>();
        foreach(dynamic/*Store*/ store in Session().Stores)
            if((int)store.ExchangeStoreType is not (1 or 2) && Try<object>(()=>(object?)store.GetDefaultFolder((dynamic/*OlDefaultFolders*/)6)) is {} inbox)all.Add(inbox);
        return all;
    }
    static IEnumerable<object> Matches(object inbox,MailQuery query)
    {
        dynamic/*Items*/ items=((dynamic/*Folder*/)inbox).Items;
        string filter=query.Filter();
        if(filter!="")items=items.Restrict(filter);
        items.Sort("[ReceivedTime]",true);
        // An Inbox also has meeting requests and reports.
        for(object? item=(object?)items.GetFirst();item!=null;item=(object?)items.GetNext()){
            if(Kind(item)!=Message)continue;
            dynamic/*MailItem*/ mail=(dynamic/*MailItem*/)item;
            if(!query.Holds((DateTime)mail.ReceivedTime))continue;
            // The internal address of a company sender can hold the words by chance.
            if(query.From!="" && !((string?)mail.SenderName??"").Contains(query.From,StringComparison.OrdinalIgnoreCase) && !Sender(mail).Contains(query.From,StringComparison.OrdinalIgnoreCase))continue;
            yield return item;
        }
    }
    public MailNote[] Find(MailQuery query,int most)=>Do(()=>Inboxes().SelectMany(i=>Matches(i,query).Take(most).Select(m=>Note(m,false))).OrderByDescending(n=>n.When).Take(most).ToArray());
    public int Count(MailQuery query)=>Do(()=>{
        if(query==new MailQuery(Unread:true))return Inboxes().Sum(i=>(int)((dynamic/*Folder*/)i).UnReadItemCount);
        int n=Inboxes().SelectMany(i=>Matches(i,query)).Take(501).Count();
        return n<=500?n:throw new InvalidOperationException("There are more than 500, so I stopped counting. Say from whom or from which day.");
    });
    public void Open(MailNote note)=>Do(()=>{Mail(note).Display(false);});

    // ---- Changes to a message
    public void MarkRead(MailNote note,bool read)
    {
        object mail=Do(()=>(object)Mail(note));
        Do(()=>{((dynamic/*MailItem*/)mail).UnRead=!read;});
        Then("The mark is set, but Outlook didn’t save it.",()=>{((dynamic/*MailItem*/)mail).Save();return 0;});
    }
    public void Flag(MailNote note,bool on)
    {
        object mail=Do(()=>(object)Mail(note));
        Do(()=>{if(on)((dynamic/*MailItem*/)mail).MarkAsTask((dynamic/*OlMarkInterval*/)4);else ((dynamic/*MailItem*/)mail).ClearTaskFlag();});// olMarkNoDate
        Then("The flag changed, but Outlook didn’t save it.",()=>{((dynamic/*MailItem*/)mail).Save();return 0;});
    }
    public MailFolder[] Folders(string store)=>Do(()=>{
        dynamic/*Store*/ of=Session().GetStoreFromID(store);
        var all=new List<MailFolder>();
        // A message that is put in the Outbox or Drafts could be mistaken for one of the person's own.
        var skip=new[]{4,16}.Select(k=>Try<string>(()=>(string?)of.GetDefaultFolder((dynamic/*OlDefaultFolders*/)k).EntryID)).ToArray();
        void Walk(dynamic/*Folder*/ at,int deep)
        {
            foreach(dynamic/*Folder*/ f in at.Folders){
                if(all.Count>=1000)return;
                string id=f.EntryID;
                if((int)f.DefaultItemType==0 && !skip.Contains(id))all.Add(new(id,store,(string)f.Name,Regex.Replace((string)f.FolderPath,@"^\\\\[^\\]*\\","").Replace("\\"," / ")));// olMailItem
                if(deep<8)Walk(f,deep+1);
            }
        }
        Walk((dynamic/*Folder*/)of.GetRootFolder(),0);
        return all.ToArray();
    });
    public MailFolder? Bin(string store)=>Do(()=>Try<object>(()=>(object?)Session().GetStoreFromID(store).GetDefaultFolder((dynamic/*OlDefaultFolders*/)3)) is {} bin?
        new MailFolder((string)((dynamic/*Folder*/)bin).EntryID,store,(string)((dynamic/*Folder*/)bin).Name,(string)((dynamic/*Folder*/)bin).Name):null);
    public string Move(string id,string store,MailFolder to)
    {
        object moved=Do(()=>{
            object item=Item(id,store)??throw new InvalidOperationException("It isn’t there any more.");
            dynamic/*Folder*/ folder=(dynamic/*Folder*/)Session().GetFolderFromID(to.Id,to.Store);
            return Kind(item)==Appointment?(object)((dynamic/*AppointmentItem*/)item).Move(folder):(object)((dynamic/*MailItem*/)item).Move(folder);
        });
        return Then("Outlook moved it, but I couldn’t check that.",()=>Kind(moved)==Appointment?(string)((dynamic/*AppointmentItem*/)moved).EntryID:(string)((dynamic/*MailItem*/)moved).EntryID);
    }

    // ---- People
    static MailPerson Person(string name,dynamic/*AddressEntry*/ entry,string kind="To")
    {
        // olExchangeDistributionListAddressEntry and olOutlookDistributionListAddressEntry
        bool group=(int)entry.AddressEntryUserType is 1 or 11;
        int members=group?Try<int>(()=>entry.Members is {} m?(int)m.Count:0):0;
        return new(name,Smtp(entry),kind,group,members);
    }
    public MailPerson? Resolve(string words)=>Do(()=>{
        dynamic/*Recipient*/ one=Session().CreateRecipient(words);
        return (bool)one.Resolve() && one.AddressEntry is {} entry?Person((string)one.Name,entry):null;
    });
    public MailPerson[] Known(string words)=>Do(()=>{
        string safe=Regex.Replace(words,"[%_\"\\p{C}]"," ").Trim().Replace("'","''");
        dynamic/*Folder*/ contacts=(dynamic/*Folder*/)Session().GetDefaultFolder((dynamic/*OlDefaultFolders*/)10);// olFolderContacts
        dynamic/*Items*/ found=contacts.Items.Restrict($"@SQL=\"urn:schemas:contacts:cn\" LIKE '%{safe}%'");
        var all=new List<MailPerson>();int seen=0;
        for(object? item=(object?)found.GetFirst();item!=null && seen<50 && all.Count<12;item=(object?)found.GetNext(),seen++){
            if(Kind(item)!=40)continue;// olContact
            dynamic/*ContactItem*/ c=(dynamic/*ContactItem*/)item;string name=(string?)c.FullName??"";
            if(!FileRequest.Fold(words).Split(' ').All(w=>FileRequest.Names(name,w)))continue;
            foreach(string? address in new[]{(string?)c.Email1Address,(string?)c.Email2Address,(string?)c.Email3Address})
                if(address!=null && address.Contains('@'))all.Add(new(name,address));
        }
        return all.ToArray();
    });

    // ---- Drafts
    static void Add(dynamic/*MailItem*/ mail,MailPerson[] to)
    {
        foreach(var p in to){
            dynamic/*Recipient*/ one=mail.Recipients.Add(p.Address==""?p.Name:p.Address);
            one.Type=p.Kind=="Cc"?2:p.Kind=="Bcc"?3:1;
            if(!(bool)one.Resolve())throw new InvalidOperationException($"Outlook doesn’t accept the address {ExcelJobs.Quote(p.Address==""?p.Name:p.Address,100)}. I wrote nothing.");
        }
    }
    public MailDraft Write(MailPerson[] to,string subject,string text)=>Show(Do(()=>{
        // Nobody sees this message before Display, and nothing keeps it when this fails.
        dynamic/*MailItem*/ mail=(dynamic/*MailItem*/)App().CreateItem((dynamic/*OlItemType*/)0);// olMailItem
        mail.Subject=subject;Add(mail,to);
        return (object)mail;
    }),text);
    public MailDraft Answer(MailNote note,string how,MailPerson[] to,string text)=>Show(Do(()=>{
        dynamic/*MailItem*/ from=Mail(note);
        dynamic/*MailItem*/ mail=(dynamic/*MailItem*/)(how=="all"?from.ReplyAll():how=="forward"?from.Forward():from.Reply());
        Add(mail,to);
        return (object)mail;
    }),text);
    static MailDraft Show(object made,string text)
    {
        // Outlook adds the signature when the window opens.
        Do(()=>{((dynamic/*MailItem*/)made).Display(false);});
        if(text!="")Then("The draft is open, but your text isn’t in it.",()=>{
            dynamic/*Document*/ page=Page((dynamic/*Inspector*/)((dynamic/*MailItem*/)made).GetInspector)??throw new InvalidOperationException("Outlook didn’t let me write in it.");
            // Before the signature and the quoted message. Setting the body would flatten or remove them.
            bool blank=(string?)page.Range(0,1).Text=="\r";
            page.Range(0,0).InsertBefore(Regex.Replace(text,@"\r\n?|\n","\r")+(blank?"":"\r"));
            return 0;
        });
        return Then("The draft is open, but I couldn’t check it, so look at it yourself.",()=>{
            Try<object>(()=>{((dynamic/*Inspector*/)((dynamic/*MailItem*/)made).GetInspector).Activate();return null;});
            return Draft((dynamic/*MailItem*/)made);
        });
    }
    static dynamic/*Document*/? Page(dynamic/*Inspector*/ window)=>(bool)window.IsWordMail()?(dynamic/*Document*/?)window.WordEditor:null;
    static MailDraft Draft(dynamic/*MailItem*/ mail)
    {
        var to=new List<MailPerson>();var files=new List<string>();var pictures=new List<string>();string sizes="";
        foreach(dynamic/*Recipient*/ one in mail.Recipients){
            string kind=(int)one.Type switch{2=>"Cc",3=>"Bcc",_=>"To"},name=(string?)one.Name??"";
            to.Add((bool)one.Resolved && one.AddressEntry is {} entry?(MailPerson)Person(name,entry,kind):new MailPerson(name,"",kind,Known:false));
        }
        string html=(string?)mail.HTMLBody??"";
        foreach(dynamic/*Attachment*/ file in mail.Attachments){
            string name=Try<string>(()=>(string?)file.FileName)??(string?)file.DisplayName??"a file";
            string id=Try<string>(()=>file.PropertyAccessor.GetProperty(Tag+"0x3712001F") as string)??"";
            // Only what the text really shows. Anything else is named as an attachment.
            bool inside=(int)file.Type==6 || id!="" && html.Contains("cid:"+id,StringComparison.OrdinalIgnoreCase);// olOLE
            (inside?pictures:files).Add(name);sizes+=(int)file.Size+" ";
        }
        // The page is what the person sees. The Body of an open message can be older than that.
        string text=Page((dynamic/*Inspector*/)mail.GetInspector) is {} page?(string?)page.Content.Text??"":(string?)mail.Body??"";
        text=Regex.Replace(text.Replace('\r','\n').Replace('\v','\n'),@"[\u0001\a]","");
        string account=Try<string>(()=>(string?)mail.SendUsingAccount?.SmtpAddress)??"";
        return new(to.ToArray(),(string?)mail.Subject??"",text,files.ToArray(),pictures.ToArray(),account+"|"+((string?)mail.SentOnBehalfOfName??""),sizes);
    }
    static List<object> Exactly(string print)
    {
        var all=new List<object>();
        foreach(dynamic/*Inspector*/ window in App().Inspectors){
            object? item=(object?)window.CurrentItem;
            if(Kind(item)!=Message)continue;
            dynamic/*MailItem*/ mail=(dynamic/*MailItem*/)item!;
            if(!(bool)mail.Sent && Draft(mail).Print==print)all.Add(item!);
        }
        return all;
    }
    /// <summary>
    /// Outlook takes over what is typed in To or Subject only when the cursor leaves that field. Without this, a new
    /// address could be sent to although the check still saw the old ones. It moves the cursor to the text.
    /// </summary>
    static void Settle()
    {
        bool moved=false;
        foreach(dynamic/*Inspector*/ window in App().Inspectors){
            object? item=(object?)window.CurrentItem;
            if(Kind(item)!=Message || (bool)((dynamic/*MailItem*/)item!).Sent || Page(window) is not {} page)continue;
            page.ActiveWindow.SetFocus();moved=true;
        }
        if(moved)Thread.Sleep(300);
    }
    public int Drafts(string print){Do(Settle);return Do(()=>Exactly(print).Count);}
    public void Send(string print)
    {
        try{Do(Settle);}catch(InvalidOperationException e){throw new MailUnsent("I couldn’t check the message once more, so nothing was sent. "+e.Message);}
        object mail;
        try{mail=Do(()=>Exactly(print) is [var one]?one:throw new InvalidOperationException("The message was changed or closed after I asked, so I sent nothing."));}
        catch(InvalidOperationException e){throw new MailUnsent(e.Message);}
        const string doubt="Outlook didn’t say whether it was sent.";
        // Not through Do, because that tries again.
        try{((dynamic/*MailItem*/)mail).Send();}
        catch(COMException e){
            if(Refused(e))throw new MailUnsent("Outlook is busy, or a box is open in it, so nothing was sent. The draft is still open.");
            if((uint)e.HResult==0x80004004 && Left(print)==1)throw new MailUnsent("Outlook stopped it, so nothing was sent. The draft is still open. If Outlook showed a security box, that box needs your own answer.");
            throw new ChangedAnyway(doubt);
        }
        catch(Exception e)when(e is not ChangedAnyway){throw new ChangedAnyway(doubt);}
        // The window needs a moment to close.
        for(int i=0;i<10 && Left(print)!=0;i++)Thread.Sleep(200);
    }
    static int Left(string print){try{return Do(()=>Exactly(print).Count);}catch(InvalidOperationException){return -1;}}
    public string? Discard(string print)=>Do(()=>{
        var all=Exactly(print);
        if(all.Count!=1)return all.Count==0?"it was changed, sent or closed since":"two open messages are exactly the same";
        dynamic/*MailItem*/ mail=(dynamic/*MailItem*/)all[0];
        if(((string?)mail.EntryID??"")!="")return "Outlook has saved it in Drafts by now, so close and delete it there";
        ((dynamic/*Inspector*/)mail.GetInspector).Close((dynamic/*OlInspectorClose*/)1);// olDiscard
        return (string?)null;
    });

    // ---- Calendar
    static MailEvent Event(object item)
    {
        dynamic/*AppointmentItem*/ a=(dynamic/*AppointmentItem*/)item;dynamic/*Folder*/? folder=a.Parent as dynamic/*Folder*/;
        // An occurrence can have its series as parent.
        bool series=(bool)a.IsRecurring || (int)a.RecurrenceState!=0;
        bool placed=!series && folder!=null;
        return new((string)a.EntryID,placed?(string)folder!.StoreID:"",(string?)a.Subject??"",(DateTime)a.Start,(DateTime)a.End,(bool)a.AllDayEvent,(string?)a.Location??"",series,(int)a.MeetingStatus!=0,placed?(string)folder!.EntryID:"",placed && Binned(folder!));
    }
    public MailEvent[] Events(DateTime from,DateTime until,int most)=>Do(()=>{
        dynamic/*Items*/ items=((dynamic/*Folder*/)Session().GetDefaultFolder((dynamic/*OlDefaultFolders*/)9)).Items;// olFolderCalendar
        // In this order, or repeating appointments are missing. Count means nothing then.
        items.Sort("[Start]",false);items.IncludeRecurrences=true;
        // Outlook reads these in the format of this PC, and without seconds.
        string Said(DateTime t)=>t.ToString("g",CultureInfo.CurrentCulture);
        items=items.Restrict($"[Start] < '{Said(until.AddMinutes(1))}' AND [End] > '{Said(from.AddMinutes(-1))}'");
        var all=new List<MailEvent>();int seen=0;
        for(object? item=(object?)items.GetFirst();item!=null && all.Count<most && seen<1000;item=(object?)items.GetNext(),seen++)
            if(Kind(item)==Appointment && Event(item) is var e && e.Start<until && (e.End>from || e.Start==e.End && e.Start>=from))all.Add(e);
        return all.ToArray();
    });
    MailEvent? IMail.Event(string id,string store)=>Do(()=>Item(id,store) is {} item && Kind(item)==Appointment?Event(item):null);
    public MailEvent Make(string title,DateTime start,int minutes)
    {
        object made=Do(()=>{
            dynamic/*AppointmentItem*/ a=(dynamic/*AppointmentItem*/)App().CreateItem((dynamic/*OlItemType*/)1);// olAppointmentItem
            a.Subject=title;a.Start=start;a.Duration=minutes;
            return (object)a;
        });
        Do(()=>{((dynamic/*AppointmentItem*/)made).Save();});
        return Then("The appointment is in your calendar, but I couldn’t check it.",()=>Event(made));
    }
}
