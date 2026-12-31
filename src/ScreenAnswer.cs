using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ScreenResult=DrewOrbit.WindowAnswer.Result;

namespace DrewOrbit;

// Questions about the window in front. Reading starts with the first words of the question and
// the answer starts at the pause after it, so that most of the work is done when the question ends.
public partial class Popup
{
    // What the last answer was about, for "and the other one?". In memory only.
    internal sealed record ScreenTopic(string Question,string Answer,IntPtr Window,long At,Rectangle Area,string Label);
    ScreenTopic? screenTopic;
    ScreenReading? screenReading;
    Task<ScreenReading?>? readingScreen;IntPtr readingWindow;long readingAt;
    const int ReadingLife=2500,TopicLife=120000;

    partial void ScreenOwns(string q,ref bool owns)=>owns=ScreenFollowUp(q);
    internal bool ScreenFollowUp(string q)=>screenTopic is {} t && Now-t.At<TopicLife && ScreenQuestion.FollowUp(q) && Desktop.Viewable(t.Window) && Desktop.Target(previous)==t.Window;
    // Which window a question means. "This" is where the mouse was when it was said.
    IntPtr AskedWindow(string q,IntPtr target,Desktop.Pointing? point)=>ScreenQuestion.Points(q)?point!=null && Desktop.Viewable(point.Window)?point.Window:Desktop.AtCursor(target):target;

    // Text and controls only, and only on the processor.
    void ObserveScreen(string words){
        if(!Live || check || standby || mode==4 || session!=null || brain.Online!=null)return;
        if(ScreenQuestion.About(words)==ScreenQuestion.Sort.No && !ScreenFollowUp(words))return;
        var window=AskedWindow(words,Desktop.TargetOrSeen(previous),spokenPoint);
        if(window==0 || readingScreen is {IsCompleted:false} || readingWindow==window && Now-readingAt<900)return;
        _=StartReading(window,live?.Token??default);
    }
    Task<ScreenReading?> StartReading(IntPtr window,CancellationToken token){
        readingWindow=window;readingAt=Now;
        var prior=screenReading;
        return readingScreen=Read();
        async Task<ScreenReading?> Read(){
            try{
                var fresh=await ScreenReader.Read(window,prior,token).WaitAsync(TimeSpan.FromSeconds(4),token);
                screenReading=fresh;_=Drop(fresh);
                return fresh;
            }catch(Exception){return null;}
        }
        // The words and the picture stay only as long as they are current.
        async Task Drop(ScreenReading old){
            await Task.Delay(ReadingLife);
            if(ReferenceEquals(screenReading,old))screenReading=null;
            if(readingScreen is {IsCompletedSuccessfully:true} done && ReferenceEquals(done.Result,old))readingScreen=null;
        }
    }
    async Task<ScreenReading?> Reading(IntPtr window,CancellationToken token){
        if(readingScreen is {} running && readingWindow==window)await running.WaitAsync(token);
        if(screenReading is {} seen && Now-seen.View.At<ReadingLife && seen.Shows(window))return seen;
        return await StartReading(window,token).WaitAsync(token);
    }
    void ForgetScreen(){DropEarlyAnswer();screenReading=null;screenTopic=null;readingScreen=null;readingWindow=0;looks.Clear();}

    // How a window looked when a question about it was answered, for "what changed?". In memory only, for ten minutes,
    // a few windows at most, and never because of anything but a question.
    readonly List<(IntPtr Window,ScreenNotes Notes,long At)> looks=[];
    const int LookLife=600000,MostLooks=8;
    bool lockWatched;
    void RememberLook(ScreenReading seen){
        looks.RemoveAll(l=>Now-l.At>LookLife || !Desktop.Viewable(l.Window));
        // The same question again, with a few more words, is still the same look.
        if(looks.Any(l=>l.Window==seen.View.Window && seen.View.At-l.At<5000))return;
        looks.Add((seen.View.Window,seen.Notes,seen.View.At));
        // Whoever comes back to a locked PC may be somebody else.
        if(!lockWatched){
            lockWatched=true;
            Microsoft.Win32.SessionSwitchEventHandler locked=(_,e)=>{if(e.Reason is Microsoft.Win32.SessionSwitchReason.SessionLock or Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect or Microsoft.Win32.SessionSwitchReason.RemoteDisconnect)Dispatcher.BeginInvoke(ForgetScreen);};
            Microsoft.Win32.SystemEvents.SessionSwitch+=locked;Closed+=(_,_)=>Microsoft.Win32.SystemEvents.SessionSwitch-=locked;
        }
        while(looks.Count>MostLooks)looks.RemoveAt(0);
        if(looks.Count==1)_=Fade();
        async Task Fade(){while(looks.Count>0){await Task.Delay(60000);looks.RemoveAll(l=>Now-l.At>LookLife);}}
    }
    ScreenDirect.Seen? EarlierLook(IntPtr window,string q)=>ScreenDirect.Before(looks.Where(l=>l.Window==window && Now-l.At is >5000 and <LookLife).Select(l=>new ScreenDirect.Seen(l.Notes,TimeSpan.FromMilliseconds(Now-l.At))),q);

    // An answer that has begun before the question is final. Nothing of it is shown until the final words match.
    sealed class EarlyAnswer(string key,IntPtr window,CancellationTokenSource cancel){
        internal string Key=>key;internal IntPtr Window=>window;
        internal CancellationTokenSource Cancel=>cancel;
        internal Task<ScreenResult?> Work=null!;
        (string Text,Rectangle Area,string Label)? soFar;
        Action<string,Rectangle,string>? show;
        internal void Write(string text,Rectangle area,string label){soFar=(text,area,label);show?.Invoke(text,area,label);}
        internal void Release(Action<string,Rectangle,string> to){show=to;if(soFar is var (text,area,label))to(text,area,label);}
    }
    EarlyAnswer? earlyAnswer;
    void DropEarlyAnswer(){var old=earlyAnswer;earlyAnswer=null;if(old!=null){old.Cancel.Cancel();old.Cancel.Dispose();}}
    // Words that go on after a pause make the early answer worthless.
    void KeepEarlyAnswer(string words){if(earlyAnswer is {} e && e.Key!=LivePlanner.Key(AssistantAddress.Body(words)))DropEarlyAnswer();}

    // At a pause, in place of the early sorting of the request. True when this question is taken care of.
    bool AnswerEarly(string words,CancellationToken token){
        string q=AssistantAddress.Body(words);
        if(check || !Live || standby || session!=null || mode==4 || attach!=0 || !brain.Ready || brain.Profile=="Gaming" || !AsksAboutScreen(q))return false;
        // The whole page is read for these, and that begins when the sentence is complete.
        if(ReadRequest.On && ReadRequest.Read(q) is {Sure:true})return false;
        var window=AskedWindow(q,Desktop.TargetOrSeen(previous),spokenPoint);
        if(window==0)return false;
        string key=LivePlanner.Key(q);
        if(earlyAnswer is {} same && same.Key==key && same.Window==window && !same.Cancel.IsCancellationRequested)return true;
        DropEarlyAnswer();predictions.Reset();
        var cancel=CancellationTokenSource.CreateLinkedTokenSource(live?.Token??token);
        var early=earlyAnswer=new EarlyAnswer(key,window,cancel);
        early.Work=Work(cancel.Token);
        return true;
        async Task<ScreenResult?> Work(CancellationToken stop){
            try{return await AnswerFrom(q,window,spokenPoint,early.Write,stop);}
            catch(Exception){return null;}
        }
    }
    // False when the early answer turned out not to be about the window, so that sorting can still begin early.
    async Task<bool> EarlyAnswerHolds()=>earlyAnswer is {} early && (await early.Work is {Other:false} || !ReferenceEquals(early,earlyAnswer));
    bool AsksAboutScreen(string q){
        if(brain.Online!=null || Navigate==null)return false;
        if(ScreenFollowUp(q) || PartIs(PartKind.Ask))return true;
        if(ScreenQuestion.About(q)==ScreenQuestion.Sort.No || Intent.MicCheck(q) || AssistantAddress.Discussion(q))return false;
        string cmd=Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant();
        // These have their own exact answers.
        return !Desktop.DisplayQuestion(q) && !Desktop.AllViews(q) && !Desktop.AskingDisplay(q) && !TextRequest(cmd) && ScreenLookup.Parse(cmd)==null && AppKnowledge.Explain(q)==null &&
            PublicLibrary.Parse(q)?.Explicit!=true && cmd is not ("help" or "what can you do") &&
            (Desktop.GuideLabel(cmd)==null || cmd.StartsWith("where do i ") || cmd.StartsWith("where can i ") || cmd.StartsWith("where should i "));
    }
    // Null leaves the question to the rest of Godview.
    async Task<string?> ScreenAnswer(string q,IntPtr target,Desktop.Pointing? point,SpeechTurn spoken,CancellationToken token,int traceId){
        if(!AsksAboutScreen(q)){DropEarlyAnswer();return null;}
        var window=AskedWindow(q,target,point);
        if(!Desktop.Viewable(window)){DropEarlyAnswer();return null;}
        Rectangle? pointed=null;
        void Show(string text,Rectangle area,string label){
            if(token.IsCancellationRequested)return;
            LookBegan();
            if(pointed==null)PointAnswer((pointed=area).Value,window,label,q);
            Answer.Text=text;Caption(text);spoken.Push(text);
        }
        // After another request it goes without the ring: the window may have moved.
        string? Late(ScreenResult? got){
            if(got==null || got.Other)return null;
            string kept=PictureClaims.Own(got.Text);
            screenTopic=new(q,kept,window,Now,default,"");brain.RememberScreen(q,kept);
            return got.Text;
        }
        ScreenResult? result=null;
        if(earlyAnswer is {} early && early.Key==LivePlanner.Key(q) && early.Window==window){
            earlyAnswer=null;
            result=await Looking(q,true,async stop=>{
                using(stop.Register(early.Cancel.Cancel)){
                    early.Release(Show);
                    try{return await early.Work.WaitAsync(stop);}finally{early.Cancel.Dispose();}
                }
            },Late,token);
            Flow(traceId,result==null?"early screen answer failed":"early screen answer used");
        }else DropEarlyAnswer();
        token.ThrowIfCancellationRequested();
        if(result==null){
            if(pointed==null)Thread(q,"Reading the window…");
            result=await Looking(q,false,stop=>AnswerFrom(q,window,point,Show,stop,LookSeen),Late,token);
        }
        token.ThrowIfCancellationRequested();
        if(result==null || result.Other)return null;
        if(pointed==null)PointAnswer(result.Area,window,result.Label,q);
        string own=PictureClaims.Own(result.Text);
        screenTopic=new(q,own,window,Now,result.Area,result.Label);
        brain.RememberScreen(q,own);
        return result.Text;
    }
    async Task<ScreenResult?> AnswerFrom(string q,IntPtr window,Desktop.Pointing? point,Action<string,Rectangle,string> show,CancellationToken token,Action? seen=null){
        var before=ScreenFollowUp(q)?new ScreenQuestion.Before(screenTopic!.Question,screenTopic.Answer):null;
        var reading=await Reading(window,token);
        if(reading==null)return new("",default,"",false,true,window);
        var notes=reading.Notes;
        seen?.Invoke();
        var mouse=point is {} p && p.Window==window?p.Cursor:Desktop.PointNow() is {} now && now.Window==window?now.Cursor:(Point?)null;
        var earlier=EarlierLook(window,q);RememberLook(reading);
        return await WindowAnswer.From(brain,q,notes,reading.Picture,window,mouse,before,show,token,earlier);
    }
    // Shows what the answer is about. Empty when it is about nothing in particular or can't be seen.
    void PointAnswer(Rectangle area,IntPtr window,string label,string q){
        HideGuide();ringWatch=null;replyPoint=null;replyAbout=null;
        if(area.IsEmpty || check)return;
        area.Inflate(4,4);
        // The writing goes beside it, with a ring around it that leaves when the page moves.
        if(Desktop.PointAt(window,new Point(area.Left+area.Width/2,area.Top+area.Height/2)) is {} place){replyAbout=area;replyPoint=place;replyWhere=ReplyTrip.ArrowAlone(q);}
    }
}
