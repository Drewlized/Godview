using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>One window as it is now. App is a plain name such as "Word", never the title of a page or document.</summary>
    internal sealed record WindowFact(nint Handle,uint Process,string Class,string Program,string App,bool Browser,bool Min,bool Max,int Screen,int Screens,System.Drawing.Rectangle Area=default);
    internal static WindowFact? ReadWindow(nint h)
    {
        try{
            if(h==0 || !Candidate(h))return null;
            GetWindowThreadProcessId(h,out uint pid);
            string program=StoreApp(ProcessName(pid),Name(h));
            var screens=Monitors();
            // Windows remembers the screen of a minimized window.
            string device=System.Windows.Forms.Screen.FromHandle(h).DeviceName;
            return new(h,pid,AutomationClass(h),program,program=="explorer"?"File Explorer":AppLabel(program,Name(h)),Browser(h),IsIconic(h),IsZoomed(h),
                screens.FirstOrDefault(m=>m.Device==device)?.Number??0,screens.Length,Bounds(h));
        }catch(Exception e)when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return null;}
    }
    // Settings and Calculator are shown by one host program of Windows. Without this they looked like an unknown app, and
    // "close it" asked first.
    internal static string StoreApp(string program,string title)=>program!="applicationframehost"?program:
        title.Equals("Settings",StringComparison.OrdinalIgnoreCase)?"systemsettings":title.Equals("Calculator",StringComparison.OrdinalIgnoreCase)?"calculatorapp":program;
    /// <summary>Plain names of the apps that have a window now.</summary>
    internal static string[] OpenAppNames()=>Windows().Select(h=>ReadWindow(h)?.App).OfType<string>().Where(n=>n.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    internal static bool NamesScreen(string words)=>RequestedMonitor(words)!=null;
    internal static int ScreenCount()=>Monitors().Length;
    internal static string? TabDirection(string q)
    {
        try{return RelativeTab(q) switch{PreviousTab=>"previous",NextTab=>"next",OtherTab=>"other",_=>null};}
        catch(InvalidOperationException){return null;}
    }
    // The exact window an earlier request was about, even when the app has several.
    static FoundWindow? Exactly(NamedWindow request)
    {
        if(request.Window==0 || ReadWindow(request.Window) is not {} f)return null;
        return new(f.Handle,f.Process,f.Class,f.App,1,f.Browser);
    }
}
public partial class Popup
{
    // The last two minutes, and the names of the last hour, in memory only. See Conversation.
    readonly Conversation conversation=new();
    readonly Dictionary<nint,Desktop.WindowFact> beforeTurn=[]; // The windows this turn may change, as they were.
    nint touched;            // The window a route worked on. 0 means the one in front.
    Intent? understood;      // What the AI model made of this turn, if it was asked.
    int volumeBefore;
    string? maySearch;       // The last "Search Google for dogs?".
    (string Where,string Term) mayFind;
    /// <summary>A question about the last answer on the screen belongs to the screen reader.</summary>
    partial void ScreenOwns(string q,ref bool owns);

    static Conversation.Pc LookAround(nint target)
    {
        string? Site(string x)=>Intent.Sites.Keys.FirstOrDefault(s=>s.Replace(" ","").Equals(x.Replace(" ",""),StringComparison.OrdinalIgnoreCase));
        string? App(string x)=>x.Length is <2 or >40?null:Apps.CanonicalName(x) ?? (AppWindows.Programs.ContainsKey(x)?System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(x):null);
        Desktop.WindowFact? Find(string name)=>Desktop.FindNamed(new("show",name.ToLowerInvariant()))?.Window is {} w?Desktop.ReadWindow(w.Handle):null;
        return new(Now,Desktop.ReadWindow(target),Desktop.ReadWindow,Find,App,Site,Desktop.NamesScreen,Desktop.ScreenCount(),h=>Desktop.Name(h));
    }
    // Runs before any other route and before any AI model. While a question is open, the words belong to that question.
    async Task<Conversation.Follow?> FollowTurn(string q,nint target,WindowsOpen asked,CancellationToken token,int turn=0)
    {
        // "Take a picture of this window and save it on the desktop": "it" is that picture.
        if(SystemJob.Read(q) is {Kind:SystemJob.Do.Shot})return null;
        bool screen=false;ScreenOwns(q,ref screen);
        // Other sound only means that a "yes" needs a click. The words still belong to the conversation.
        // "What's 15 percent of that" is about a number, not about a window or a file.
        if(ThatNumber.Asks(Actions.CommandText(q)))return null;
        // My own "Search Google for dogs?" may be left open. Anything but a yes or no is a request like any other.
        if(asked.Each?.Question is {} mine && mine==maySearch && WindowsControl.YesNo(ReplyTo(asked,Actions.CommandText(q)))==null)asked=nothingOpen;
        if(screen || AnswersWindowPick(q) || asked with{Click=false}!=nothingOpen || WindowsQuestionOpen || heardOpen!=null || numberBoard!=null)return null;
        if(await PointTurn(q,target,turn,token) is {} pointed)return pointed;
        if(!conversation.Worth(q) && !conversation.Asks(q))return null;
        // "The first one" can be a link that was just offered.
        if((pendingChoice is {Expired:false} || restoredLinks!=null) && Regex.IsMatch(q,@"(?i)\bones?\b"))return null;
        bool answer=FloatsNow || Recent!=null;
        var follow=await Task.Run(()=>conversation.Resolve(q,LookAround(target) with{Answer=answer}),token).WaitAsync(TimeSpan.FromSeconds(4),token);
        if(follow?.Find is {} offer){maySearch=follow.Reply;mayFind=offer;}
        if(follow?.Find is {} find)Ask(new(null,0,null,false,Each:new(follow.Reply!,async ct=>{
            await TaskCheckpoint(ct);RequireReadyToDispatch();
            return new Intent(find.Where=="YouTube"?"youtube":"search",find.Term).Launch();
        },Harmless:true)),45);
        return follow;
    }
    // "Not Notepad, the second monitor" may be all that a correction says. It is clear when the last request is known.
    partial void Remembered(string words,ref bool known)
    {
        if(WindowsQuestionOpen || PickOpen || heardOpen!=null || numberBoard!=null || !conversation.Worth(words))return;
        try{known=conversation.Resolve(words,LookAround(Desktop.Target(previous)),true)!=null;}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
    }
    // Words such as "back" and "again" point at something from before. When the conversation knows it, they keep their words.
    async Task<bool> PointsBack(string q,nint target,CancellationToken token)
    {
        if(!Regex.IsMatch(q,@"(?i)\b(?:back|again)\b") || WindowsQuestionOpen || PickOpen || heardOpen!=null || numberBoard!=null || !conversation.Worth(q) ||
            (pendingChoice is {Expired:false} || restoredLinks!=null) && Regex.IsMatch(q,@"(?i)\bones?\b"))return false;
        return await Task.Run(()=>conversation.Resolve(q,LookAround(target),true)!=null,token).WaitAsync(TimeSpan.FromSeconds(4),token);
    }
    async Task<string> FollowWindows(string q,Desktop.NamedWindow[] windows,CancellationToken token,bool click)
    {
        var replies=new List<string>();
        foreach(var w in windows)
            replies.Add(await NamedWindowStep(windows.Length==1?q:w.Kind+" "+w.App,w,0,token,click)??w.App+" isn’t open.");
        return string.Join(" ",replies);
    }

    void BeginTurnRecord(string q,nint target)
    {
        beforeTurn.Clear();touched=0;understood=null;
        Notice(target);touched=0;
        volumeBefore=VolumeRequest.Read(q)!=null || SoundRequest.Resolve(q)!=null?Actions.Volume.Current():0;
    }
    void Notice(nint window){touched=window;if(Desktop.ReadWindow(window) is {} f)beforeTurn[window]=f;}

    static bool Wonders(string q)=>Regex.IsMatch(q,@"(?i)^\W*(?:(?:okay|ok|so|and|hey|now|well)\W+)*(?:what|why|how|who|when|where|which)\b");
    // For "google that". The words of a private question are not kept.
    void KeepQuestion(string q,long now)=>conversation.Answer(PrivateText.Private(q)?Conversation.Kept:q.Length<=120?Regex.Replace(q.Trim().TrimEnd('?','.','!'),@"(?i)^(?:(?:okay|ok|so|and|hey|now|well|um|uh|oh)[,\s]+)+",""):"",now);
    // Reads what was done from the finished request and the windows themselves, never from a guess that it worked.
    void RememberTurn(string q,Conversation.Follow? follow,WindowsOpen asked,nint target,string answer)
    {
        long now=Now;nint after=Desktop.Target(previous);
        if(follow?.Reply!=null)return;
        var waiting=windowsOpen;bool waits=WindowsQuestionOpen;
        asked=asked with{Click=false};
        if(asked!=nothingOpen && !(waits && waiting!=asked)){
            if(waits)return; // The same question again.
            bool? said=WindowsControl.YesNo(ReplyTo(asked,Actions.CommandText(q)));
            // My own "Search Google for dogs?" counts as a search only after a yes. Words from the room are not kept.
            if(said!=null && asked.Each?.Question is {} mine && mine==maySearch){
                if(said==true && !Failed(answer))conversation.Add(new("search",mine,now,new(){Name=mayFind.Where,Site=mayFind.Where,Browser=true},Term:mayFind.Term,Where:mayFind.Where,Brief:HiddenPage(target)),target,after);
                _=FadeConversation();return;
            }
            if(said!=null){conversation.Answered(said==true && !Failed(answer),now,target,after);_=FadeConversation();return;}
        }
        if(!waits && touched==0 && Failed(answer) && NamedIn(q) is {Length:>0} absent){conversation.Missed(absent,now);_=FadeConversation();return;}
        var step=ReadStep(q,follow,target,answer,waits?waiting:nothingOpen,now);
        // After a long answer to a question, "make it bigger" is about that answer.
        replyTold=step==null && !replyActed && answer.Length>=80 && !Failed(answer) && Regex.IsMatch(q,@"(?i)^\W*(?:(?:okay|ok|so|and|hey|now|well)\W+)*(?:what|why|how|who|when|where|which|is|are|does|do|did|explain|tell me|describe|summari[sz]e|read)\b");
        // Opening an app is a step too, also when the word "Acting" was never shown.
        // Scrolling, clicking or typing in a window makes it the one the person works in, so "it" is that window next.
        if(!waits && !Failed(answer) && target!=0 && target==after && (step==null?replyActed && !Wonders(q):step.All(s=>s.Kind is "scroll" or "zoom" or "tab" or "key" or "type" or "back")) && Desktop.ReadWindow(target) is {} worked)conversation.Worked(worked,now);
        if(step!=null){replyActed=true;foreach(var s in step)conversation.Add(s,target,after);}
        else if(Wonders(q) && (understood?.Kind is not ("system" or "navigation") || !replyActed)){KeepQuestion(q,now);return;}
        else if(understood?.Kind is "chat" or "see" || understood==null && (Intent.IsDiscussion(q) || Regex.IsMatch(answer,@"^(?:It’s|Today is) "))){conversation.Answer();return;}
        else conversation.Lost(now);
        _=FadeConversation();
    }
    // The app or window that a request was about by its name. When that failed, "it" is still that one and never the window in front.
    static string NamedIn(string q)
    {
        string cmd=Actions.CommandText(q).Trim().TrimEnd('.','?','!');
        string name=Desktop.NamedWindowGoal(q)?.App??(ScreenJob.Read(q) is {What:{Length:>0} what}?what:Regex.Match(cmd,@"(?i)^(?:please )?(?:open|launch|start|show(?: me)?|switch to|go (?:back )?to|bring up|close|quit|minimi[sz]e|maximi[sz]e) (?<x>[\p{L}\p{N}+ .&-]{2,40})$").Groups["x"].Value.Trim());
        return Regex.IsMatch(name,@"(?i)^(?:it|this|that|them|these|those|everything|all|back|(?:the |this |that |my )?(?:other |current )?(?:window|app|program|one|tab|page))\b|\|")?"":Apps.CanonicalName(name)??name;
    }
    // What was searched in a private window is not repeated an hour later.
    static bool HiddenPage(nint h)=>Desktop.Browser(h) && Desktop.ReplyPrivate(h);
    static bool Failed(string answer)=>Regex.IsMatch(answer,@"(?i)couldn[’']t|could not|declined|isn[’']t open|not installed|\bwhich\b.*\?$|^(?:the .+ )?changed|may be waiting for you");
    async Task FadeConversation()
    {
        await Task.Delay(Conversation.Lasts+1000);
        conversation.Fade(Now);
        await Task.Delay(Conversation.Keeps-Conversation.Lasts);
        conversation.Fade(Now);
    }
    // Null when this app can't tell what was done.
    Conversation.Step[]? ReadStep(string q,Conversation.Follow? follow,nint target,string answer,WindowsOpen waits,long now)
    {
        bool done=waits==nothingOpen;
        Conversation.Step[] One(string kind,string way="",Conversation.Thing? thing=null,int? level=null,int from=0,string term="",string where="")=>
            [new(kind,q,now,thing,way,done,from,Level:level,Term:term,Where:where)];
        // A window that did not change was not changed by this request, so "undo that" must leave it alone.
        Conversation.Step[]? Changed(string kind,nint window,string? app,bool spot=false)
        {
            var was=beforeTurn.GetValueOrDefault(window);var f=Desktop.ReadWindow(window);
            if((f??was) is not {} known)return null;
            var thing=conversation.Known(known,app);
            bool changed=kind switch{"close"=>f==null,"minimize"=>f!=null && f.Min && was?.Min!=true,"maximize"=>f!=null && f.Max && !f.Min && !(was is {Max:true,Min:false}),
                "restore"=>f!=null && was!=null && (was.Min && !f.Min || was.Max && !f.Max),"move"=>f!=null && was!=null && (f.Screen!=was.Screen || spot && f.Area!=was.Area),_=>f!=null};
            return changed?[new(kind,q,now,thing,"",true,was?.Screen??0,f?.Screen??0,was?.Min==true,was?.Max==true,Was:spot && was is {Max:false,Min:false}?was.Area:default)]:[new(kind,q,now,thing,"",false,known.Screen,known.Screen)];
        }
        if(waits.Named is {} ask && Desktop.ReadWindow(ask.Window.Handle) is {} open)return [new(ask.Request.Kind,q,now,conversation.Known(open,ask.Window.Name),Done:false,
            From:open.Screen,To:ask.Request.At is {} spot?Desktop.ScreenAt(spot):0,Was:ask.Request.At!=null && !open.Max && !open.Min?open.Area:default)];
        if(follow?.Windows is {} aimed)return aimed.Select(w=>w.Window!=0?Changed(w.Kind,w.Window,w.App,w.At!=null):touched!=0?Changed(w.Kind,touched,null):null).OfType<Conversation.Step[]>().SelectMany(s=>s).ToArray() is {Length:>0} all?all:null;
        string cmd=Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant();
        nint window=touched!=0?touched:target;
        if(ScreenJob.Read(q) is {} job && touched!=0 && job.Kind switch{ScreenJob.Do.Move or ScreenJob.Do.Snap=>"move",ScreenJob.Do.OneMinimize=>"minimize",ScreenJob.Do.OneClose=>"close",ScreenJob.Do.OneMaximize or ScreenJob.Do.Fill=>"maximize",
            ScreenJob.Do.OneRestore=>"restore",ScreenJob.Do.Full or ScreenJob.Do.OneFull=>"show",_=>""} is {Length:>0} change)return Changed(change,touched,null,job.Kind==ScreenJob.Do.Snap);
        if(Desktop.NamedWindowGoal(q) is {} named && touched!=0)return Changed(named.Kind,touched,null);
        if(Desktop.WindowGoal(q) is {Kind:not "reopen"} goal)return Changed(goal.Kind,window,null);
        if(Desktop.DisplayMove(cmd)!=null)return Changed("move",window,null);
        if(Desktop.CloseGoal(cmd)!=null)return Regex.IsMatch(answer,@"(?i)\btab\b")?One("closetab",where:conversation.OpenSite(target)):Changed("close",window,null);

        var parts=Regex.Match(answer,@"^(?:Opening (?<x>.+?)(?:\.|$)|(?<x>Paint) is open on |Opened \w+ in (?<x>Paint) on )");
        if(parts.Success){
            string x=parts.Groups["x"].Value.Trim();
            string? site=Intent.Sites.Keys.FirstOrDefault(s=>s.Equals(x,StringComparison.OrdinalIgnoreCase));
            // A page of Settings is not a thing to come back to by name, but "it" is that window from now on.
            if(x.EndsWith(" in Settings",StringComparison.Ordinal) || x.EndsWith("Settings",StringComparison.Ordinal) && WindowsSettings.Parse(cmd,false)!=null)return [new("open",q,now,new(){Name="Settings"})];
            if(site!=null)return [new("site","go to "+site,now,new(){Name=site,Site=site,Browser=true},Where:site)];
            return Apps.CanonicalName(x)!=null || Intent.CanonicalApp(x)!=null?[new("open","open "+x,now,new(){Name=x})]:null;
        }
        if(ReadSearch(Actions.CommandText(q).TrimEnd('.','?','!'),answer) is var (engine,words) && words!=""){
            if(PrivateText.Private(q))return null;
            // A search in a folder is shown in File Explorer, often in a window that wasn't there before. It is no page of a browser.
            if(answer.StartsWith("Searched “",StringComparison.Ordinal) && Desktop.ReadWindow(Desktop.Target(previous)) is {Browser:false} results)
                return [new("find",q,now,conversation.Known(results),Term:words)];
            // The search box of the page itself. YouTube is known by its name in the title.
            if(engine=="" && Desktop.VideoWindow(target))engine="YouTube";
            var page=new Conversation.Thing{Name=engine==""?"the page":engine,Site=engine==""?"page":engine,Browser=true};
            return [new(engine==""?"find":"search",q,now,page,Term:words,Where:engine,Brief:HiddenPage(target))];
        }
        if(Desktop.NewTabGoal(q))return One("newtab",thing:Desktop.ReadWindow(target) is {} b?conversation.Known(b,site:"the new tab"):null);

        string said=understood?.Kind is "system" or "navigation"?understood.Value:q;
        if(VolumeRequest.Read(said) is {} volume)return Failed(answer)?null:One("volume",volume.Change>0 || volume.Share>100?"up":volume.Change<0 || volume.Share>0?"down":"",null,volume.Level,volumeBefore);
        if(SoundRequest.Resolve(said) is string sound){
            if(Failed(answer))return null;
            var level=Regex.Match(sound,@"(\d+)%");
            return sound.Contains("mute")?One("mute",sound.StartsWith("un")?"on":"off"):level.Success?One("volume","",null,int.Parse(level.Groups[1].Value),volumeBefore):One("volume",sound.Contains("up")?"up":"down");
        }
        if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {Kind:not "media",Action:not "read"} c){
            if(Failed(answer))return null;
            return c.Kind=="brightness"?One("brightness",c.Action=="set"?"":(c.Action=="share"?c.Amount>100:c.Amount>0)?"up":"down",null,c.Action=="set"?c.Amount:null):One(c.Kind,c.Action);
        }
        if(Desktop.ScrollRequest(said) is string scroll)return scroll.Split(' ')[1] is var way && way!="repeat"?One("scroll",way):conversation.Same(now);
        if(Desktop.ZoomGoal(said) is string zoom)return zoom.EndsWith("reset")?null:One("zoom",zoom[5..]);
        if(cmd.Contains("tab") && Desktop.TabDirection(said) is string tab)return One("tab",tab);
        if(Desktop.NavigationGoal(said,"")=="back")return One("back","back");
        // "A bit more" and "back up a little" go on from the place it jumped to.
        if(answer!=null && Regex.IsMatch(answer,"^(?:Here is “|At the |About halfway|Back where)") && PlaceWish.Read(said) is {} place)return One("scroll",place.To is "top" or "previous" || place.Way<0?"up":"down");
        if(KeyRequest.Read(q) is {Key:not null})return One("key");
        if(TypeRequest.Read(q)!=null || Desktop.Dictated(q)!=null)return [new("type","",now)]; // Never the words themselves.
        return null;
    }
    // Where it was searched and for what. "" is the search box of the page itself.
    static (string Engine,string Words)? ReadSearch(string cmd,string answer)
    {
        if(Failed(answer))return null;
        var told=Regex.Match(answer,@"^Searching (?<at>YouTube|Google)(?: for (?<x>.+))?\.$");
        // A search in a folder: "on Google" afterwards is about the same words.
        if(Regex.Match(answer,"^Searched “.+?” for “(?<x>.+?)”") is {Success:true} folder)return ("",folder.Groups["x"].Value);
        var m=Regex.Match(cmd,@"(?i)^(?:search (?:the web|google|(?<yt>you ?tube)|(?:this|the) (?:site|page|website)) for|search for|search|google|look up) (?<x>.+?)(?: on (?:google|(?<yt>you ?tube)))?$");
        if(told.Groups["x"].Success)return (told.Groups["at"].Value,told.Groups["x"].Value);
        if(!m.Success)return null;
        return (m.Groups["yt"].Success?"YouTube":told.Success || Regex.IsMatch(cmd,@"(?i)\bgoogle\b|^search the web")?"Google":"",CarryOn.WithoutPage(m.Groups["x"].Value));
    }
}
