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
        return string.Join(" ",results)+(cut?" I left out the rest, as you said.":"");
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
    async Task<string?> SplitRequest(string q,bool fromMic,int turn,bool click,CancellationToken token,IntPtr window=default)
    {
        if(!SeveralThings.Maybe(q) || Sensitive(q))return null;
        SentencePart[]? found;
        // From here on "stop" and other words must meet a task that is under way.
        State(2,"Thinking");
        try{found=await Task.Run(()=>SeveralThings.Read(q,PartApp),token).WaitAsync(TimeSpan.FromSeconds(3),token);}
        catch(TimeoutException){return null;}
        token.ThrowIfCancellationRequested();
        if(found==null){
            found=await CutRequest(q,token);
            // Only presses in this window: they stay together, because a later button may only be there after an earlier one.
            if(found!=null && found.All(p=>p.Kind is PartKind.Other or PartKind.Browse) && KnownWords.Joined(found.Select(p=>p.Text).ToArray()) is {} list && await KnownPresses(list,window,token)){
                cutPresses=list;return null;
            }
        }
        if(found==null)return null;
        parts=new(found,fromMic,turn,click);
        StartPart(parts);
        return found[0].Text;
    }
    // The presses that are left of a rambling sentence, in the person's own words.
    string? cutPresses;
    // The rules know only some requests. For a rambling sentence with others in it, the model on this PC says where to cut.
    // It is asked only when it's running already, and it gets little time: without an answer the sentence goes on whole.
    async Task<SentencePart[]?> CutRequest(string q,CancellationToken token)
    {
        if(brain.Online!=null || !brain.Ready || Navigate.IsChecked!=true || !CutThings.May(q))return null;
        using var hurry=CancellationTokenSource.CreateLinkedTokenSource(token);
        hurry.CancelAfter(1500);
        try{
            string answer=await brain.Short("Sentence: "+q,null,CutThings.Grammar,CutThings.Tokens,hurry.Token,CutThings.Rules).WaitAsync(hurry.Token);
            return await Task.Run(()=>CutThings.Read(q,answer,PartApp),token);
        }
        catch(Exception e)when(!token.IsCancellationRequested && e is OperationCanceledException or System.IO.IOException or InvalidOperationException or System.Net.Http.HttpRequestException){return null;}
    }
    static string? PartApp(string cmd)=>Apps.AppRequest(cmd) is {} name && name!="G-Helper" && (!Apps.NeedsReview(name) || Apps.NamedLaunch(name,cmd) || name=="Adobe Photoshop")?name:null;
    void StartPart(PartList list)
    {
        workingText=list.Now.Text;
        if(priorSpeech.Length>0 && !SpokenRepair.Dangling(priorSpeech)){priorSpeech=list.Now.Text;priorAt=Now;}
        Caption(list.Start());
        if(list.Now.Opens)list.Before=Desktop.FrontTitle();
    }
    /// <summary>Waits until the window that an earlier part opened is really in front. Typing or scrolling must never reach another one.</summary>
    async Task OpenedInFront(PartList list,CancellationToken token)
    {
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
    // The person may have gone to another window since the last look.
    static void SameWindow(PartList list,nint front)
    {
        if(list.Now.NeedsFront && list.Window!=0 && front!=list.Window)throw new InvalidOperationException($"Another window came to the front, so I didn’t do “{list.Now.Text}”.");
    }
    /// <summary>Called once with the answer of a part. It returns the words to show.</summary>
    string PartAnswered(string answer,bool stopped,ref bool read)
    {
        if(parts is not {} list)return answer;
        bool question=PickOpen || WindowsQuestionOpen && (windowsOpen.Ask!=null || windowsOpen.Named!=null || windowsOpen.Files!=null || windowsOpen.Each!=null);
        // Another kind of question, such as "which link?", has no simple yes. The rest would only be a guess.
        bool other=!question && (WindowsQuestionOpen || pendingChoice!=null);
        list.Private|=windowsPrivate;windowsPrivate=list.Private;
        var part=list.Now;
        string text=list.After(answer,question,stopped || other,out bool say);
        if(list.Waiting)list.Asked=PickOpen?pick:windowsOpen with{Click=false};
        if(list.Ready && part.Opens)list.Opener=part;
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
        if(!list.Rest.Any() || list.FromMic && (standby || !Live && !micMuted)){parts=null;return;}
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
    internal static (nint Window,string Title) FrontTitle(){var h=GetForegroundWindow();return (h,h==0?"":Name(h));}
    /// <summary>This window belongs to what the earlier part opened.</summary>
    internal static bool ShowsOpened(nint h,SentencePart opened,(nint Window,string Title) before)
    {
        if(h==0 || !Candidate(h) || !Viewable(h))return false;
        try{
            uint pid=Check(h);string process=ProcessName(pid),type=AutomationClass(h),title=Name(h);
            return opened.Kind switch{
                PartKind.App=>AppWindows.NamesWindow(opened.Name.ToLowerInvariant(),process,title,type,Browser(h)) || Apps.MatchesProcess(opened.Name,(int)pid),
                PartKind.Site=>Intent.Sites.TryGetValue(opened.Name,out var expected) && Browser(h) && BrowserShows(h,expected),
                PartKind.Folder=>process=="explorer" && type=="CabinetWClass" && title.StartsWith(opened.Name,StringComparison.OrdinalIgnoreCase),
                PartKind.Settings=>IsSettings(process,title),
                PartKind.File=>(h,title)!=before,
                _=>false};
        }catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or Win32Exception or COMException or System.Windows.Automation.ElementNotAvailableException){return false;}
    }
}
