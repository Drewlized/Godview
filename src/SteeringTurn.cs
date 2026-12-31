using System.Threading.Tasks;

namespace DrewOrbit;

// Steer a running task. Typing adds to it or changes it, and the microphone can be
// switched off and on without ending it. Stop, Esc and the mouse still stop it.
public partial class Popup{
    // Returns false when the text should start a request of its own.
    bool SteerTyped(string text){
        if(session==null || mode is not (2 or 4))return false;
        var hold=Desktop.Typing;
        string words=AssistantAddress.Body(text);
        if(words.Length==0)return false;
        if(StopWords(words) || Steering.EndsTask(words)){Cancel(this,new());return true;}
        bool stopped=false;StopsRoutine(words,ref stopped);if(stopped)return true;
        // "Stop that and open Notepad": stop first, then the text runs on its own.
        if(Steering.EndsTaskFirst(words)){ResetTurns();EndTurn();return false;}
        // The mouse or another window already stopped this task. A new request
        // replaces it. "Continue" has to wait until it has finished stopping.
        if(hold.Holding && !hold.Open && !hold.Requested){
            if(Steering.Read(words,false,false)!=Steering.Say.Ignore)return false;
            Caption("Still stopping. Please send that again in a moment.");return true;
        }
        int id=-(++typedId);
        switch(Steering.Read(words,mode==4,pausedTask!=null)){
            case Steering.Say.UseButton:Caption("Typing doesn’t approve a step. Use the "+Approve.Content+" button.");break;
            case Steering.Say.Skip:ClearQueuedSpeech();EndTurn();ContinueLiveListening();Caption("Skipped");break;
            case Steering.Say.Back:TakeBackSpeech();ContinueLiveListening();Caption("Stopped. What should I do instead?");break;
            case Steering.Say.Pause:
                pausedTask??=new(TaskCreationOptions.RunContinuationsAsynchronously);
                if(mode==2)State(2,"Paused");
                Caption("Paused · type or say resume");break;
            case Steering.Say.Resume:moment.Renew();pausedTask?.TrySetResult();pausedTask=null;Caption("Resuming");break;
            case Steering.Say.Ignore:Caption("Still working");break;
            default:
                Flow(id,"typed follow-up");
                if(priorSpeech.Length==0)priorSpeech=workingText;
                SubmitSpeech(words,null,id);break;
        }
        _=FinishTyping();
        return true;
    }
    // The microphone button in the full window. The mini bar has one button for
    // both, so there it stops everything on the first press, as before.
    bool MicSwitch(bool box=false)=>(!mini || box) && (Live?MuteMic():UnmuteMic());
    void ContinueLiveListening(){if(Live)State(1,"Listening");}

    // Switches the microphone off. Returns false when there is no task to keep,
    // or when the last words may be a stop. The caller then stops as before.
    bool MuteMic(bool spoken=false){
        if(!Live || standby || session==null || mode is not (2 or 3 or 4))return false;
        if(possibleStop!=null || muteCheck && !spoken)return false;
        if(!spoken && Unheard()){_=MuteAfterCheck();return true;}
        TurnMicOff("");
        return true;
    }
    // Words that were said but not fully checked. One of them may be "stop".
    long partialAt=-1;
    const int UnheardMs=4000,MuteLimitMs=2600;
    void Hearing(string words,bool final)=>partialAt=final?-1:string.IsNullOrWhiteSpace(words)?partialAt:Now;
    bool muteCheck;
    bool Unheard()=>speakerPending>0 || !muteCheck && checkingEndpoint is {IsCompleted:false} || heard!="" || partialAt>=0 && Now-partialAt<UnheardMs;
    // The task holds still while the last words are checked. A "stop" among them
    // ends it as always. Pressing the button again stops everything at once.
    async Task MuteAfterCheck(){
        var owner=session;var mic=live;
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        muteCheck=true;checkingEndpoint=done.Task;
        Caption("Checking your last words, then the mic goes off. Press again to stop.");
        try{
            for(long limit=Now+MuteLimitMs;session==owner && live==mic && Unheard() && Now<limit;)await Task.Delay(40);
            if(session!=owner || live!=mic || owner==null || mic==null)return;
            if(possibleStop!=null){Cancel(this,new());return;}
            if(!Unheard()){TurnMicOff("");return;}
            // Never go on past words that nobody understood. A waiting step waits anyway.
            if(mode!=4){
                pausedTask??=new(TaskCreationOptions.RunContinuationsAsynchronously);
                if(mode==2)State(2,"Paused");
            }
            TurnMicOff("Mic off · I couldn’t check your last words"+(mode==4?"":", so the task is paused · type resume or stop"));
        }finally{
            muteCheck=false;
            if(checkingEndpoint==done.Task)checkingEndpoint=null;
            done.TrySetResult();
        }
    }
    void TurnMicOff(string note){
        var prior=live;live=null;micMuted=true;partialAt=-1;
        ForgetHearing();
        prior?.Cancel();
        liveControls=null;liveCapture.Invalidate();moments.Clear();frameTarget=0;CaptureLabel.Text="";
        // A spoken approval is no longer possible. The button remains.
        reviewCode=0;CodeHint.Text=mode==4 && clickOnly?ClickHint:"";
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        Typing(null,null);RefreshPill();SyncEdges();
        Flow(phrase,"microphone muted");
        Caption(note!=""?note:pausedTask!=null?"Mic off · task paused · type resume":"Mic off · the task goes on · Esc stops");
    }
    // Switches it back on during a task. Returns false when there is no task to keep.
    bool UnmuteMic(){
        if(Live || session==null || mode is not (2 or 3 or 4) || Follow.IsChecked!=true || hold.Active || MissingSpeech())return false;
        BeginLive(true);
        return true;
    }
    // Speech in progress ends here. Requests that were already accepted stay queued.
    void ForgetHearing(){
        speechEpoch++;phrase++;
        heard=earlyDone=lastLive="";spokenPoint=null;
        DropDraft();predictions.Reset();
    }
    void KeepTaskWithMic(){
        ForgetHearing();
        if(mode==4 && consent!=null){
            expires=Now+45000;
            // A step that needs a click still needs it after the microphone comes back.
            if(!clickOnly){reviewCode=++nextReview;CodeHint.Text="Say “approve this step”";}
        }
        Typing(null,null);RefreshPill();
        Caption("Mic on · the task goes on · Esc stops");
    }
}
