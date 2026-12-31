using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DrewOrbit;

/// <summary>A slow question to the AI steps aside for a simple request, such as "open Notepad", and is answered afterwards.
/// A picture of the screen was taken before, so the request can't change what the answer is about.</summary>
internal static class StepAside
{
    const string Verbs="open|start|launch|close|minimi[sz]e|maximi[sz]e|restore|go to|visit|show|hide|switch to|mute|unmute|pause|play|resume|next|previous|skip|volume|louder|quieter|turn|lower|raise|increase|decrease|"+
        "set|scroll|type|write|search|google|take|start|remind|what time|what day|what['’]?s the (?:time|date)|zoom|make";
    /// <summary>Asks for knowledge only: not about the screen, and not a job in the form of a question.</summary>
    internal static bool Question(string words){
        string cmd=Actions.CommandText(words).Trim();
        return Regex.IsMatch(cmd,@"(?i)^(?:what|who|whose|when|where|why|which|how|is|are|was|were|does|do|did|explain|tell me (?:about|why|how|what|who))\b") &&
            ScreenQuestion.About(cmd)!=ScreenQuestion.Sort.Yes && !Regex.IsMatch(cmd,@"(?i)\b(?:it|this|that|these|those|there|here|them|my|screen|window|page|tab)\b");
    }
    /// <summary>Short, and nothing in it waits for the answer: "read it" or "click that one" does.</summary>
    internal static bool Simple(string words){
        string cmd=Actions.CommandText(words).Trim().TrimEnd('.','!','?');
        if(cmd.Length==0 || cmd.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length>9 || Intent.IsDiscussion(words))return false;
        if(!Regex.IsMatch(cmd,"(?i)^(?:"+Verbs+@")\b") || ScreenQuestion.About(cmd)!=ScreenQuestion.Sort.No)return false;
        // The window that is in front needs no answer. Everything else that points back might.
        return Regex.IsMatch(cmd,@"(?i)^(?:close|minimi[sz]e|maximi[sz]e|restore|pause|play|resume|mute|unmute) (?:it|this|that)$") ||
            Regex.IsMatch(cmd,@"(?i)^(?:what time|what day|(?:type|write|search|google) (?!(?:it|this|that|them)\b))") ||
            !Regex.IsMatch(cmd,@"(?i)\b(?:it|this|that|these|those|there|here|them|one|answer|you (?:said|see|saw))\b");
    }
}

// Dispatcher-owned.
public partial class Popup
{
    sealed class SlowLook(string question,bool screen,int id,CancellationTokenSource stop){
        internal string Question=>question;internal bool Screen=>screen;internal int Id=>id;internal CancellationTokenSource Stop=>stop;
        internal readonly TaskCompletionSource Leave=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool Left,Seen,Began,Done;
    }
    int askedId=-1; // The request that runs now, as in the waiting line: below 0 it was typed. A question that is asked again keeps it, and with it the checks for speech.
    SlowLook? look,aside; // The one that runs now, and the one that stepped aside. Never more than one of each.

    /// <summary>Runs a question to the model. later turns its result into the answer when it comes after another request, or null to ask again.</summary>
    async Task<T> Looking<T>(string q,bool seen,Func<CancellationToken,Task<T>> ask,Func<T,string?> later,CancellationToken token,bool screen=true){
        if(check || fieldMode || brain.Online!=null)return await ask(token);
        var stop=new CancellationTokenSource();
        var mine=look=new(q,screen,askedId,stop){Seen=seen};
        using var ends=token.Register(()=>{if(!mine.Left)stop.Cancel();});
        try{
            var work=ask(stop.Token);
            if(seen)LookSeen();
            if(await Task.WhenAny(work,mine.Leave.Task)==work && !mine.Left){
                // A simple request already waits and would cover the answer at once. It goes first, then the answer comes.
                if(!work.IsCompletedSuccessfully || aside!=null || session==null || mode!=2 || token.IsCancellationRequested || pausedTask!=null || possibleStop!=null || pendingTurns.Count!=1 ||
                    !pendingTurns.TryPeek(out var next) || !StepAside.Simple(next.words))return await work;
                mine.Left=true;look=null;aside=mine;Flow(phrase,"answer kept until after a short request");
                EndTurn();
                _=Dispatcher.BeginInvoke(ContinueSpeech);
            }
            _=AnswerLater(mine,work,later);
            throw new OperationCanceledException(token);
        }finally{if(look==mine)look=null;}
    }
    string? sorting; // A plain question while the AI still works out what kind of request it is. Nothing was done for it yet.
    async Task<Intent> Sorting(string q,Func<Task<Intent>> route){
        bool plain=!check && !fieldMode && brain.Online==null && StepAside.Question(q);
        if(plain){sorting=q;LetFirstGo();}
        try{return await route();}finally{if(plain && sorting==q)sorting=null;}
    }
    /// <summary>The picture is taken. From now on nothing on the screen matters for the answer.</summary>
    void LookSeen(){
        if(look==null)return;
        look.Seen=true;
        LetFirstGo();
    }
    // It was said just before.
    void LetFirstGo(){
        if(pendingTurns.TryPeek(out var first) && StepAside.Simple(first.words))
            Dispatcher.BeginInvoke(()=>{if(pendingTurns.TryPeek(out var still) && StepsAside(still.words))ContinueSpeech();});
    }
    void LookBegan(){if(look!=null)look.Began=true;}
    /// <summary>Makes room for a simple request. False when the task that runs can't step aside.</summary>
    bool StepsAside(string words){
        if(sorting is {} asked && look==null && aside==null && session!=null && mode==2 && pausedTask==null && possibleStop==null && pendingTurns.Count<=1 && StepAside.Simple(words)){
            int id=askedId;sorting=null;Flow(phrase,"question asked again after a short request");
            EndTurn();
            // It gets in line behind the simple request, which starts right after this.
            Dispatcher.BeginInvoke(()=>{if(session!=null)QueueSpeech(asked,null,id);else Run(asked,fromMic:id>=0,turn:id);});
            return true;
        }
        if(look is not {Seen:true,Began:false,Left:false} now || aside!=null || session==null || mode!=2 || pausedTask!=null || possibleStop!=null || !StepAside.Simple(words))return false;
        now.Left=true;look=null;aside=now;
        Flow(phrase,"question stepped aside");
        now.Leave.TrySetResult();EndTurn();
        return true;
    }
    partial void GoesFirst(string words,ref bool first)=>first=StepsAside(words);
    void DropAside(){var old=aside;aside=null;old?.Stop.Cancel();}
    async Task AnswerLater<T>(SlowLook mine,Task<T> work,Func<T,string?> later){
        string? answer;
        try{answer=later(await work);}
        catch(Exception e){
            if(aside!=mine)return;
            aside=null;Flow(0,"question that stepped aside failed · "+e.GetType().Name);
            Caption(mine.Screen?"I couldn’t finish looking at your screen.":"I couldn’t finish the answer to “"+(mine.Question.Length>60?mine.Question[..59]+"…":mine.Question)+"”.");return;
        }
        Flow(0,"question that stepped aside is ready");mine.Done=true;
        // Not into a sentence, another task or a question, and not over what the last request just answered.
        while(aside==mine && !(NothingOpen && !standby && mode is 0 or 1 && !Unheard() && Now>=quietUntil && pendingTurns.Count==0)){
            if(Dispatcher.HasShutdownStarted)return;
            await Task.Delay(250);
        }
        if(aside!=mine)return;
        aside=null;
        if(answer==null){Run(mine.Question,fromMic:mine.Id>=0,turn:mine.Id);return;} // It wasn't about the window after all.
        using var current=new CancellationTokenSource();
        session=current;var token=current.Token;
        try{
            Thread(mine.Question,answer);BarAnswers(answer);
            if(Speak.IsChecked==true && await MaySpeak(token))await ReadAloud(answer,token);
        }catch(Voice.Hushed){}
        catch(Exception e){if(!token.IsCancellationRequested)Flow(0,"question answered late · "+e.GetType().Name);}
        finally{if(session==current)await FinishWithSpeech(current);if(session==null)BarEnds();}
    }
}
