using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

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
        var window=AskedWindow(words,Desktop.Target(previous),spokenPoint);
        if(window==0 || readingScreen is {IsCompleted:false} || readingWindow==window && Now-readingAt<900)return;
        _=StartReading(window,live?.Token??default);
    }
    static bool LocalReading(string q)=>System.Text.RegularExpressions.Regex.IsMatch(q.Trim(),
        @"(?i)^(?:(?:can|could|would) you )?(?:please )?read (?:me )?(?:(?:this|that|the|my|current|visible|open|private|selected|latest|newest) )*(?:e-?mail|mail|message|chat|conversation|account page|page|window|screen|settings|photo|this)(?: (?:out loud|aloud))?[.!?]*$");
    static async Task<string> ReadRequestedWindow(IntPtr window,CancellationToken token){
        if(window==0)return "Bring the window into view first.";
        var local=await ScreenReader.Read(window,null,token,requested:true).WaitAsync(TimeSpan.FromSeconds(5),token);
        token.ThrowIfCancellationRequested();
        if(!local.Shows(window) || Desktop.Target(window)!=window)return "The window changed. Ask again about the current view.";
        var lines=new System.Collections.Generic.List<string>();
        foreach(var part in local.Notes.Pieces){
            if(part.Kind is "Edit" or "ComboBox" or "PasswordBox" || part.Text.Length==0 || CredentialText.Contains(part.Text))continue;
            lines.Add(part.Text);
        }
        var words=string.Join(" ",lines);
        if(words.Length==0 || CredentialText.Contains(words))return "No readable text in the current view.";
        return words[..Math.Min(words.Length,3000)];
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
    async Task<ScreenReading?> Reading(IntPtr window,CancellationToken token,bool requested){
        // Direct reads are single-use. No shared background cache can see
        // private-window data or a failed speculative read.
        if(requested){
            try{return await ScreenReader.Read(window,null,token,requested:true).WaitAsync(TimeSpan.FromSeconds(4),token);}
            catch(Exception)when(!token.IsCancellationRequested){return null;}
        }
        if(readingScreen is {} running && readingWindow==window)await running.WaitAsync(token);
        if(screenReading is {} seen && Now-seen.View.At<ReadingLife && seen.Shows(window))return seen;
        return await StartReading(window,token).WaitAsync(token);
    }
    void ForgetScreen(){DropEarlyAnswer();screenReading=null;screenTopic=null;readingScreen=null;readingWindow=0;}

    // An answer that has begun before the question is final. Nothing of it is shown until the final words match.
    sealed class EarlyAnswer(string key,IntPtr window,CancellationTokenSource cancel){
        internal string Key=>key;internal IntPtr Window=>window;
        internal CancellationTokenSource Cancel=>cancel;
        internal Task<ScreenResult?> Work=null!;
        (string Text,Rectangle Area,string Label,Desktop.Snapshot View)? soFar;
        Action<string,Rectangle,string,Desktop.Snapshot>? show;
        internal void Write(string text,Rectangle area,string label,Desktop.Snapshot view){soFar=(text,area,label,view);show?.Invoke(text,area,label,view);}
        internal void Release(Action<string,Rectangle,string,Desktop.Snapshot> to){show=to;if(soFar is var (text,area,label,view))to(text,area,label,view);}
    }
    sealed record ScreenResult(string Text,Rectangle Area,string Label,bool Unseen,bool Other,IntPtr Window,Desktop.Snapshot? View=null);
    EarlyAnswer? earlyAnswer;
    void DropEarlyAnswer(){var old=earlyAnswer;earlyAnswer=null;if(old!=null){old.Cancel.Cancel();old.Cancel.Dispose();}}
    // Words that go on after a pause make the early answer worthless.
    void KeepEarlyAnswer(string words){if(earlyAnswer is {} e && e.Key!=LivePlanner.Key(AssistantAddress.Body(words)))DropEarlyAnswer();}

    // At a pause, in place of the early sorting of the request. True when this question is taken care of.
    bool AnswerEarly(string words,CancellationToken token){
        string q=AssistantAddress.Body(words);
        if(check || !Live || standby || session!=null || mode==4 || attach!=0 || !brain.Ready || brain.Profile=="Gaming" || !AsksAboutScreen(q))return false;
        var window=AskedWindow(q,Desktop.Target(previous),spokenPoint);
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
        if(ScreenFollowUp(q))return true;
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
        bool changed=false;
        // A pointed question can address a window behind the foreground app.
        // Once the original view is lost, a later switch back cannot revive it.
        bool Current(Desktop.Snapshot? view){
            if(changed)return false;
            changed=view==null || view.Window!=window || !Desktop.Current(view) ||
                window==target && Desktop.Target(previous)!=target;
            return !changed;
        }
        void Show(string text,Rectangle area,string label,Desktop.Snapshot view){
            if(token.IsCancellationRequested || !Current(view))return;
            if(pointed==null)PointAnswer((pointed=area).Value,window,label);
            Answer.Text=text;Caption(text);spoken.Push(text);
        }
        ScreenResult? result=null;
        if(earlyAnswer is {} early && early.Key==LivePlanner.Key(q) && early.Window==window){
            earlyAnswer=null;
            using(early.Cancel)
            using(token.Register(early.Cancel.Cancel)){
                early.Release(Show);
                result=await early.Work.WaitAsync(token);
            }
            Flow(traceId,result==null?"early screen answer failed":"early screen answer used");
        }else DropEarlyAnswer();
        token.ThrowIfCancellationRequested();
        if((result==null || result.Other && result.View==null) && !changed){
            if(pointed==null)Thread(q,"Reading the window…");
            result=await AnswerFrom(q,window,point,Show,token,requested:true);
        }
        token.ThrowIfCancellationRequested();
        if(changed || result is {Other:false} && !Current(result.View)){
            screenTopic=null;
            if(pointed!=null){CutReply();PointAnswer(default,window,"");}
            return "The window changed. Ask me again about the current view.";
        }
        if(result==null || result.Other)return null;
        if(pointed==null)PointAnswer(result.Area,window,result.Label);
        screenTopic=new(q,result.Text,window,Now,result.Area,result.Label);
        brain.RememberScreen(q,result.Text);
        return result.Text;
    }
    async Task<ScreenResult?> AnswerFrom(string q,IntPtr window,Desktop.Pointing? point,Action<string,Rectangle,string,Desktop.Snapshot> show,CancellationToken token,bool requested=false){
        var before=ScreenFollowUp(q)?new ScreenQuestion.Before(screenTopic!.Question,screenTopic.Answer):null;
        var reading=await Reading(window,token,requested);
        if(reading==null)return new("",default,"",false,true,window);
        // Keep just the identity for publication checks. An early reply must
        // never extend the lifetime of the captured image.
        var view=reading.View with{Image=""};
        var notes=reading.Notes;
        var mouse=point is {} p && p.Window==window?p.Cursor:Desktop.PointNow() is {} now && now.Window==window?now.Cursor:(Point?)null;
        var step=ScreenQuestion.First(notes,q,mouse,before);
        while(true){
            token.ThrowIfCancellationRequested();
            if(step is ScreenQuestion.Say say){show(say.Text,say.About,say.Label,view);return new(say.Text,say.About,say.Label,false,false,window,view);}
            var ask=(ScreenQuestion.Ask)step;bool picture=ask.Crop!=null;
            string? image=ask.Crop is {} part?await Task.Run(()=>reading.Picture(part),token):null;
            Rectangle area=default;string label="";bool placed=false;
            var raw=await brain.Screen(ask.System,ask.Prompt,image,ask.Grammar,text=>{
                // Hold the first words until one is whole and it is known where they belong.
                if(token.IsCancellationRequested || ScreenQuestion.Read(text,picture) is not {End:ScreenQuestion.End.Answer} part || part.Text.IndexOf(' ')<1)return;
                if(!part.Unseen && !placed){
                    if(!ask.About.IsEmpty)(area,label)=(ask.About,ask.Label);
                    else if(picture){}
                    // Wait for a few words. They tell which part of the row is meant.
                    else if(notes.Place(part.Text) is {Sure:true} place)(area,label)=(place.Box,place.Label);
                    else if(part.Text.Length<24)return;
                }
                // A picture has no text of its own to check, so what it can't show may still be in the rows.
                if(part.Unseen && !picture && ScreenQuestion.Second(notes,q,part)!=null || ScreenQuestion.Leaves(q,part,before!=null))return;
                placed=true;show(part.Text,area,label,view);
            },token);
            var reply=ScreenQuestion.Read(raw,picture);
            if(reply==null || reply.End==ScreenQuestion.End.Other)return new("",default,"",false,true,window);
            if(!picture && ScreenQuestion.Second(notes,q,reply,before) is {} look){step=look;continue;}
            if(ScreenQuestion.Leaves(q,reply,before!=null))return new("",default,"",false,true,window);
            if(!placed && !reply.Unseen){
                if(!ask.About.IsEmpty)(area,label)=(ask.About,ask.Label);else if(!picture && notes.Place(reply.Text) is {} place)(area,label)=(place.Box,place.Label);
            }
            if(reply.Unseen){area=default;label="";}
            return new(reply.Text.Trim(),area,label,reply.Unseen,false,window,view);
        }
    }
    // Shows what the answer is about. Empty when it is about nothing in particular or can't be seen.
    void PointAnswer(Rectangle area,IntPtr window,string label){
        HideGuide();ringWatch=null;replyPoint=null;replyAbout=null;
        if(area.IsEmpty || check)return;
        area.Inflate(4,4);
        // The writing goes beside it, with a ring around it that leaves when the page moves.
        if(Desktop.PointAt(window,new Point(area.Left+area.Width/2,area.Top+area.Height/2)) is {} place){replyAbout=area;replyPoint=place;}
    }
}
