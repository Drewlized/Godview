using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>The parts of one sentence, in order. It holds words only. Every part asks for its own approval when it runs.</summary>
internal sealed class PartList(SentencePart[] parts,bool fromMic,int turn,bool click)
{
    readonly SentencePart[] parts=parts;
    readonly List<string> results=[];
    internal bool FromMic=>fromMic;
    internal int Turn=>turn;
    /// <summary>The sentence arrived while another app played sound. That stays true for all of its parts.</summary>
    internal bool Click=>click;
    internal int At{get;private set;}
    internal int Count=>parts.Length;
    internal SentencePart Now=>parts[At];
    internal IEnumerable<string> Rest=>parts.Skip(At+1).Take(end-At-1).Select(p=>p.Text);
    /// <summary>Ready: the last part is done and the next one may start. Starting: that start is under way. Waiting: the part asked something.</summary>
    internal bool Ready,Starting,Waiting,Declined,Private;
    /// <summary>What the last opening part should have brought to the front, and what was there before.</summary>
    internal SentencePart? Opener;
    internal (nint Window,string Title) Before;
    /// <summary>The window that the last part used. The next one that types or scrolls must find it in front.</summary>
    internal nint Window;
    /// <summary>The question that this part asked. Only its answer lets the later parts go on.</summary>
    internal object? Asked;
    internal JobReport? Tried=DirectTurns.Log.Last;
    /// <summary>When the part that just ended was asked for. The next one is no newer than that.</summary>
    internal long? Since;
    /// <summary>The last part may still be changing what is in front: "page" for one that opens by itself, "step" for a press.</summary>
    internal string Changing="";
    /// <summary>The part that changed it, and the window and program it began in.</summary>
    internal SentencePart? Changed;
    internal (nint Window,string Program) Began;
    /// <summary>The windows and their titles when this part started.</summary>
    internal HashSet<(nint Window,string Title)> Stood=[];
    /// <summary>What the person wants to keep undone: "stop before paying".</summary>
    internal string Left="";
    int end=parts.Length;
    bool cut;

    internal string Start()=>$"{At+1} of {Count} · {Now.Text}";
    internal void Advance(){Ready=false;At++;Starting=true;Declined=false;}
    /// <summary>The person took back a part that has not started. It and everything after it are dropped.</summary>
    internal bool Refuse(Func<string,bool> named)
    {
        int at=Array.FindIndex(parts,At+1,end-At-1,p=>named(p.Text));
        if(at<0)return false;
        end=at;cut=true;return true;
    }
    /// <summary>The words to show after a part. The list is over unless Ready or Waiting is set.</summary>
    internal string After(string answer,bool question,bool stopped,out bool say)
    {
        answer=answer.Trim();say=true;Waiting=false;
        bool more=At+1<end;
        if(question){
            Waiting=true;
            return Done()+answer+(more?" After that comes "+SeveralThings.List(Rest)+".":"");
        }
        if(Declined || stopped || SeveralThings.Failed(Now,answer))return Broken(answer);
        results.Add(Now.Kind is PartKind.App or PartKind.Site or PartKind.Folder or PartKind.File?First(answer):answer);
        if(more){Ready=true;say=false;return answer;}
        // A question at the end wants its answer, not a list of what was opened on the way.
        if(Now.Kind==PartKind.Ask)return answer;
        return string.Join(" ",results)+(cut?" I left out the rest, as you said.":"")+Kept();
        string Kept()=>Left==""?"":Regex.IsMatch(Left,@"^(?:\w+ing\b|the )")?" I stopped before "+Left+", as you said.":" I didn’t "+Left+", as you said.";
        string Done()=>results.Count==0?"":string.Join(" ",results)+" ";
    }
    internal string Broken(string answer)
    {
        Ready=Waiting=false;
        string text=answer.Trim();
        if(text.Length>0 && !".!?…".Contains(text[^1]))text+=".";
        return text+Far(At,At+1);
    }
    internal string Stopped()=>"Stopped."+SoFar();
    /// <summary>A finished part counts as done. One that waits for its answer does not.</summary>
    internal string SoFar()=>Far(Ready?At+1:At,Waiting || Declined?At:At+1);
    /// <summary>The part that was stopped in the middle. Nobody knows how much of it was done.</summary>
    internal string UnderWay=>Ready || Waiting || Declined?"":" “"+Now.Text+"” was under way.";
    string Far(int done,int left)
    {
        var rest=parts.Take(end).Skip(left).Select(p=>p.Text).ToArray();
        return (done>0?" I did "+SeveralThings.List(parts.Take(done).Select(p=>p.Text))+".":"")+(rest.Length>0?" I didn’t do "+SeveralThings.List(rest)+".":"");
    }
    // "Opening Word. Verified on display 1." The first sentence is enough in a longer answer. A file name may have dots.
    static string First(string answer)=>Regex.Match(answer,@"^(?:“[^”]*”|[^“])*?[.!](?=\s|$)") is {Success:true} m?m.Value:answer;
}

// Dispatcher-owned. A sentence with several known requests runs as separate turns, one after the other, so every
// part keeps the route, the questions and the checks that it has when it is said alone.
public partial class Popup
{
    PartList? parts;

    /// <summary>True when this turn starts the next part, or answers the question that a part asked. Any other request ends the list.</summary>
    bool ContinuesParts(string text,WindowsOpen open)
    {
        if(parts is not {} list)return false;
        if(list.Starting){list.Starting=false;return true;}
        // "Read only" and "next task" take the words another way, so they are no answer.
        if(attach!=0){parts=null;return false;}
        if(list.Waiting && StopWords(text)){list.Waiting=false;list.Declined=true;return true;}
        // An expired question may have made room for another one, such as from the waiting list. Its yes means nothing here.
        open=open with{Click=false};
        // "The Save in the toolbar?" A no names the next one. When none is left, the rest isn't done either.
        if(list.Waiting && PickOpen && pick is {} guess && ReferenceEquals(guess,list.Asked)){
            var (reply,named)=ReadPick(guess,text);
            if(reply!=BestChoice.Reply.None || named!=null){
                list.Waiting=false;
                list.Declined=reply==BestChoice.Reply.No || reply==BestChoice.Reply.Other && guess.Order.Length-guess.At!=2;
                return true;
            }
        }
        if(list.Waiting && open.Equals(list.Asked)){
            string cmd=ReplyTo(open,Actions.CommandText(text));
            bool? yes=WindowsControl.YesNo(cmd);
            bool enough=StopRequest.Enough(cmd);
            var file=open.Files?.Choose(cmd).Kind ?? FileList.Reply.None;
            if(yes!=null || enough || WindowsControl.Unclear(cmd) || file>FileList.Reply.None){
                // A no to one file goes on with the next one, and the rest keeps waiting.
                list.Waiting=false;list.Declined=enough || (file==FileList.Reply.None?yes==false:file==FileList.Reply.No);
                return true;
            }
        }
        parts=null;
        return false;
    }
    /// <summary>The first part, when every part of the sentence is known. Null leaves the sentence as it is.</summary>
    async Task<string?> SplitRequest(string q,bool fromMic,int turn,bool click,CancellationToken token)
    {
        if(!SeveralThings.Maybe(q) || Sensitive(q))return null;
        if(ShotRequest.Read(Actions.CommandText(q))!=null)return null; // "Take a picture of this and attach it" is one job.
        if(CarryOn.InFull(q)!=null && Desktop.Browser(previous))return null; // "Play the video and make it full screen" is one job.
        SentencePart[]? found;
        // From here on "stop" and other words must meet a task that is under way.
        State(2,"Thinking");
        try{found=await Task.Run(()=>SeveralThings.Read(q,PartApp),token).WaitAsync(TimeSpan.FromSeconds(3),token);}
        catch(TimeoutException){return null;}
        token.ThrowIfCancellationRequested();
        string left="";
        if(found!=null && JobStepsOn && Navigate.IsChecked==true && JobParts.Swallows(found)){
            JobParts.Plan? more=null;
            try{more=await Task.Run(()=>JobParts.Read(q,words=>SeveralThings.Know(words,PartApp),DateTime.Now),token).WaitAsync(TimeSpan.FromSeconds(3),token);}
            catch(TimeoutException){}
            token.ThrowIfCancellationRequested();
            if(more?.Parts.Length>found.Length){found=more.Parts;left=more.Left;}
        }
        if(found==null){
            // One part that nobody knows by itself is a step for the window that is in front by then.
            if(!JobStepsOn || Navigate.IsChecked!=true)return null;
            JobParts.Plan? plan;
            try{plan=await Task.Run(()=>JobParts.Read(q,words=>SeveralThings.Know(words,PartApp),DateTime.Now),token).WaitAsync(TimeSpan.FromSeconds(3),token);}
            catch(TimeoutException){return null;}
            token.ThrowIfCancellationRequested();
            if(plan==null)return null;
            found=plan.Parts;left=plan.Left;
        }
        parts=new([..found.Select(JobParts.Direct)],fromMic,turn,click){Left=left};
        StartPart(parts);
        return found[0].Text;
    }
    (string First,string More)? afterYes;
    // As a part of a longer sentence, the list already has its own next part.
    partial void KeepForAfter(string first,string more,ref bool kept){if(parts!=null)return;afterYes=(first,more);kept=true;}
    /// <summary>"Yes, and close Chrome", when the second request could not run at once. The two become parts of one sentence.</summary>
    bool AfterYes(bool fromMic,int turn,bool click)
    {
        if(afterYes is not var (first,more))return false;
        afterYes=null;
        if(parts!=null)return false;
        parts=new([new(first,PartKind.Control),new(more,PartKind.Control)],fromMic,turn,click);
        return true;
    }
    static readonly bool JobStepsOn=Environment.GetEnvironmentVariable("ORBIT_JOB_STEPS")!="0";
    /// <summary>What this turn is for, when it is a step or a question of a job that was taken apart.</summary>
    bool PartIs(PartKind kind)=>parts is {Ready:false,Waiting:false} list && list.Now.Kind==kind;
    /// <summary>One step in the window that is in front. What the words alone can settle is not left to the model.</summary>
    async Task<string> JobStep(string step,nint target,CancellationToken token,int traceId)
    {
        if(StepWords.Place(step) is {Length:>0} place && await Task.Run(()=>Desktop.ScrollToWords(target,place,token),token))return $"I scrolled to “{place}”.";
        if(StepWords.Switches(step) && await Task.Run(()=>Desktop.Switches(target),token) is {} all)
            switch(StepWords.Switch(step,all)){
                case "":return "That was already done.";
                case {} name:return await Operate("click "+name,target,token,traceId);
            }
        if(StepWords.Search(step) is {} search && await Task.Run(()=>Desktop.SearchBoxPress(target),token) is {} box)return await Operate(search,target,token,traceId,done:[],first:box);
        return await Operate(step,target,token,traceId);
    }
    static string? PartApp(string cmd)=>Apps.AppRequest(cmd) is {} name && name!="G-Helper" && (!Apps.NeedsReview(name) || Apps.NamedLaunch(name,cmd) || name=="Adobe Photoshop")?name:null;
    void StartPart(PartList list)
    {
        workingText=list.Now.Text;
        if(priorSpeech.Length>0 && !SpokenRepair.Dangling(priorSpeech)){priorSpeech=list.Now.Text;priorAt=Now;}
        Caption(list.Start());
        if(list.Now.Opens || Pages(list.Now))list.Before=Desktop.FrontTitle();
        list.Stood=list.Count>1?Desktop.Titles():[];
    }
    /// <summary>Waits until the window that an earlier part opened is really in front. Typing or scrolling must never reach another one.</summary>
    async Task OpenedInFront(PartList list,CancellationToken token)
    {
        if(list.Now.NeedsFront && list.Opener==null && list.Changing!=""){await Settled(list,token);return;}
        if(!list.Now.NeedsFront || list.Opener is not {} opener)return;
        State(2,"Waiting for the window");
        long until=Now+8000,since=0;nint seen=0;
        while(true){
            await TaskCheckpoint(token);
            var front=Desktop.Front();
            bool right=await Task.Run(()=>Desktop.ShowsOpened(front,opener,list.Before),token).WaitAsync(TimeSpan.FromSeconds(4),token);
            if(!right)seen=0;
            else if(front!=seen){seen=front;since=Now;}
            // It has to stay for a moment. A start picture or a message box often comes first.
            // A window that was already there may only be the old one, with the new one still on its way.
            else if(Now-since>=(Desktop.FrontTitle()==list.Before?2000:450))break;
            if(Now>until)throw new InvalidOperationException($"The window from “{opener.Text}” didn’t come to the front, so I didn’t do “{list.Now.Text}”.");
            await Task.Delay(120,token);
        }
        list.Opener=null;list.Window=previous=seen;
    }
    // These open a page or a window by themselves, and only its title tells when it is there.
    static bool Pages(SentencePart part)=>part.Kind is PartKind.Search or PartKind.Start || part is {Kind:PartKind.Video,Name:"title"} or {Kind:PartKind.Quick,Name:"page" or "title"};
    /// <summary>After a search or a press the window in front is still changing. The next part waits until its title stays, and never acts on the old page or in another program.</summary>
    async Task Settled(PartList list,CancellationToken token)
    {
        bool page=list.Changing=="page";list.Changing="";
        State(2,"Waiting for the page");
        long began=Now,since=Now;var seen=Desktop.FrontTitle();
        var last=list.Changed;bool? right=null;var stood=list.Stood;
        while(true){
            await TaskCheckpoint(token);
            await Task.Delay(120,token);
            var front=Desktop.FrontTitle();
            if(front!=seen){seen=front;since=Now;right=null;}
            // The person may have gone to another program, or a message popped up. The next part never works there.
            right??=seen.Window!=0 && last!=null && (!page && seen.Window==list.Began.Window || await Task.Run(()=>JobParts.SamePlace(last,Desktop.Browser(seen.Window),Desktop.JobApp(seen.Window),list.Began.Program,seen.Title,seen.Window!=list.Began.Window && (!page || seen.Window!=list.Before.Window) && stood.Contains(seen)),token));
            bool changed=!page || seen!=list.Before;
            if(changed && right==true && Now-since>=(page?900:450))break;
            if(Now-began>(page?9000:3000)){
                // The same search again leaves the same title. Another program in front is not the page that was asked for.
                if(right!=true)throw new InvalidOperationException(page?$"The page for “{list.Now.Text}” didn’t come to the front, so I didn’t do that.":$"Another window came to the front, so I didn’t do “{list.Now.Text}”.");
                break;
            }
        }
        list.Window=previous=seen.Window;
    }
    // The person may have gone to another window since the last look.
    static void SameWindow(PartList list,nint front)
    {
        if(list.Now.NeedsFront && list.Window!=0 && front!=list.Window)throw new InvalidOperationException($"Another window came to the front, so I didn’t do “{list.Now.Text}”.");
    }
    /// <summary>Called once with the answer of a part. It returns the words to show.</summary>
    string PartAnswered(string answer,bool stopped,ref bool read)
    {
        if(parts is not {} list)return answer;
        bool question=PickOpen || WindowsQuestionOpen && (windowsOpen.Ask!=null || windowsOpen.Named!=null || windowsOpen.Files!=null || windowsOpen.Each!=null || windowsOpen.Direct is {YesNo:true});
        // Another kind of question, such as "which link?", has no simple yes. The rest would only be a guess.
        bool other=!question && (WindowsQuestionOpen || pendingChoice!=null);
        list.Private|=windowsPrivate;windowsPrivate=list.Private;
        // A job with files or cells that only partly worked. Its answer names the rest in the middle.
        bool partly=DirectTurns.Log.Last is {Complete:false} tried && !ReferenceEquals(tried,list.Tried);
        list.Tried=DirectTurns.Log.Last;
        var part=list.Now;
        string text=list.After(answer,question,stopped || other || partly,out bool say);
        if(list.Waiting)list.Asked=PickOpen?pick:windowsOpen with{Click=false};
        if(list.Ready && part.Opens)list.Opener=part;
        else if(list.Ready && (Pages(part) || part.Kind==PartKind.Step)){list.Opener=null;list.Changing=Pages(part)?"page":"step";list.Changed=part;}
        // These leave the same window in front. After any other part it can rightly be another one.
        if(part.Kind is not (PartKind.Scroll or PartKind.Browse or PartKind.Video or PartKind.Copy or PartKind.Type or PartKind.Sound or PartKind.Control or PartKind.Pointer or PartKind.Picture or PartKind.Wait))list.Window=0;
        if(!list.Ready && !list.Waiting)parts=null;
        read=say && (read || list.At>0);
        return text;
    }
    string PartFailed(string message){string text=parts?.Broken(message)??message;parts=null;return text;}
    // A turn that ended in any other way must not leave parts behind.
    void PartsEnded(PartList? list)
    {
        if(list!=null)list.Since=moment.At(true,false);
        if(list==null || !ReferenceEquals(parts,list) || list.Ready || list.Waiting || list.Starting)return;
        parts=null;
        if(list.Rest.Any())Caption("I didn’t do "+SeveralThings.List(list.Rest)+".");
    }
    /// <summary>What to say when the person ends the sentence, or null when none is under way.</summary>
    string? PartsStopped()=>parts is {} list && (session!=null || PickOpen || WindowsQuestionOpen)?list.Stopped()+list.UnderWay:null;
    partial void PartsDeclined(ref string message){if(parts is {Waiting:true} list)message="Okay. I won’t do that."+list.SoFar();}
    // The next part can't start any more.
    partial void PartsCutOff(ref string message){if(parts is {Ready:true} list){parts=null;message+=list.SoFar();}}
    partial void DropParts()=>parts=null;
    // The question is closed, so a part that waited for its answer can't go on.
    partial void DropWaitingParts(){if(parts?.Waiting==true)parts=null;}
    /// <summary>Starts the next part, before anything that was said later.</summary>
    partial void StartNextPart(ref bool started)
    {
        if(parts is not {Ready:true} list || session!=null)return;
        // The next part may have been taken back after this one was done. Typed requests also work in standby.
        if(!list.Rest.Any()){parts=null;return;}
        if(list.FromMic && (standby || !Live && !micMuted)){
            parts=null;Caption("I didn’t do "+SeveralThings.List(list.Rest)+", because I stopped listening.");return;
        }
        list.Advance();StartPart(list);started=true;
        Run(list.Now.Text,fromMic:list.FromMic,turn:list.Turn);
    }
    /// <summary>"Don't close Word" while an earlier part runs. That part and what follows it are taken off. The earlier part goes on.</summary>
    partial void TakePartBack(string said,int id,ref bool removed)
    {
        if(parts is not {} list)return;
        // "Open Chrome, mute the sound and close Chrome": "don't close Chrome" means the last part, not the first.
        bool now=HeardRequest.RefusesNamed(said,list.Now.Text);
        if(now && (list.Waiting || NeedsCompleteSpeech(list.Now.Text)))return;
        if(!list.Refuse(part=>NeedsCompleteSpeech(part) && HeardRequest.RefusesNamed(said,part)) && (now || !list.Refuse(part=>HeardRequest.RefusesNamed(said,part))))return;
        removed=true;
        ReleaseStopHold();predictions.Reset();
        Flow(id,"negative instruction removed a later part");
        Caption("Okay. I won’t do that.");
    }
}

public static partial class Desktop
{
    /// <summary>The windows that can be in front, each with its title. For telling whether one of them changed.</summary>
    internal static HashSet<(nint Window,string Title)> Titles(){var all=new HashSet<(nint,string)>();EnumWindows((h,_)=>{if(Candidate(h))all.Add((h,Name(h)));return true;},0);return all;}
    internal static (nint Window,string Title) FrontTitle(){var h=GetForegroundWindow();return (h,h==0?"":Name(h));}
    /// <summary>This window belongs to what the earlier part opened.</summary>
    internal static bool ShowsOpened(nint h,SentencePart opened,(nint Window,string Title) before)
    {
        if(h==0 || !Candidate(h) || !Viewable(h))return false;
        try{
            uint pid=Check(h);string process=ProcessName(pid),type=AutomationClass(h),title=Name(h);
            return opened.Kind switch{
                PartKind.App=>AppWindows.NamesWindow(opened.Name.ToLowerInvariant(),process,title,type,Browser(h)) || Apps.MatchesProcess(opened.Name,(int)pid),
                PartKind.Site=>Intent.Site(opened.Name,out var expected) && Browser(h) && BrowserShows(h,expected),
                PartKind.Folder=>process=="explorer" && type=="CabinetWClass" && title.StartsWith(opened.Name,StringComparison.OrdinalIgnoreCase),
                PartKind.Settings=>IsSettings(process,title),
                PartKind.File=>(h,title)!=before,
                _=>false};
        }catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or Win32Exception or COMException or System.Windows.Automation.ElementNotAvailableException){return false;}
    }
}
