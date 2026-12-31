using System;
using System.Collections.Generic;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// In a call Godview answers in text. Windows is asked every 2.5 seconds while Godview could
// make a sound, and once more right before it does. Voice requests and stopping don't change.
public partial class Popup
{
    const string CallLine="You’re in a call, so I’ll answer in text.";
    readonly CallWatch calls=new();
    readonly object callGate=new();
    volatile bool quietCalls=true;
    bool aloud;
    Timer? callTimer;
    Task? callLook;
    CancellationTokenSource? speaking;
    (string Question,string Answer,bool Spoken)? shown;

    /// <summary>A spoken reply is held back now.</summary>
    bool Quiet=>CallQuiet || ScreenQuiet || voicePart.Resting && !check && !fieldMode;
    bool CallQuiet=>quietCalls && !aloud && !check && !fieldMode && calls.In(Now);

    // Set by the watch for full-screen games and films, and by the setting.
    volatile bool fullFront,quietScreens;
    QuietTime.State Occasion=>new(fullFront && !check && !fieldMode,CallQuiet,quietScreens,true,aloud);
    bool ScreenQuiet=>QuietTime.Written(Occasion with{Call=false});

    void WatchCalls(){
        QuietCalls.Click+=(_,_)=>quietCalls=QuietCalls.IsChecked==true;
        callTimer=new(_=>{
            if(!quietCalls || standby || live==null && mode is not (1 or 2 or 3) || !Monitor.TryEnter(callGate))return;
            try{ReadCalls();}finally{Monitor.Exit(callGate);}
        },null,2500,2500);
        Closed+=(_,_)=>callTimer.Dispose();
    }
    void RestoreCalls(Pref p)=>QuietCalls.IsChecked=quietCalls=p.QuietCalls;
    void ReadCalls(){
        bool? call=null;
        // On a timer thread any escaped exception would close the app.
        try{call=CallRule.InCall(OtherSound.Programs(1),()=>OtherSound.Programs(0));}catch(Exception){}
        if(calls.Add(call,Now))_=Dispatcher.BeginInvoke(CallBegan);
    }
    // A slow answer from Windows never holds a reply back for long.
    async Task<bool> InCallNow(){
        if(!quietCalls || check || fieldMode)return false;
        if(callLook is not {IsCompleted:false})callLook=Task.Run(()=>{lock(callGate)ReadCalls();});
        try{await callLook.WaitAsync(TimeSpan.FromMilliseconds(250));}catch(TimeoutException){}
        return quietCalls && calls.In(Now);
    }
    void BeginCallTurn(string q){aloud=CallRule.Aloud(q);_=InCallNow();}

    void CallBegan(){
        if(!Quiet || speaking is not {} sound)return;
        sound.Cancel();ShowUnspoken();
    }
    // The words were put on screen for somebody who would also hear them. Now they must be readable.
    void ShowUnspoken(){
        // A reply that is still being written is shown when it is complete.
        if(shown is {Spoken:true} last && !SmallBar.Progress(last.Answer))Thread(last.Question,WithCallLine(last.Answer));
    }
    string WithCallLine(string text)=>SmallBar.Progress(text) || !CallQuiet || !calls.Tell()?text:text.TrimEnd()+"\n"+CallLine;
    /// <summary>The reply as shown. Says once in each call why it isn't spoken.</summary>
    string ForCall(string text,bool read)=>read && Speak.IsChecked==true && Quiet?WithCallLine(text):text;

    async Task<bool> MaySpeak(CancellationToken token){
        if(!aloud)await InCallNow();
        token.ThrowIfCancellationRequested();
        if(!Quiet)return heard=="" && pendingTurns.Count==0;
        ShowUnspoken();return false;
    }
    /// <summary>Speaks until the end or until a call begins. False when words were left out.</summary>
    async Task<bool> SayAloud(string text,Action<float> level,CancellationToken token,System.Threading.Channels.ChannelReader<string>? more=null,bool look=false,SpokenReply? told=null){
        if(look && !aloud)await InCallNow();
        token.ThrowIfCancellationRequested();
        using var sound=CancellationTokenSource.CreateLinkedTokenSource(token);
        speaking=sound;
        try{
            if(!Quiet){await voice.SpeakAsync(text,level,sound.Token,more,told);voicePart.Worked();return true;}
            ShowUnspoken();
        }
        catch(OperationCanceledException) when(sound.IsCancellationRequested && !token.IsCancellationRequested){}
        catch(Exception e) when(e is not OperationCanceledException && !token.IsCancellationRequested){VoiceFailed();ShowUnspoken();throw;}
        finally{if(speaking==sound)speaking=null;}
        // Nothing is spoken now, so new words don't have to interrupt anything.
        if(!token.IsCancellationRequested && mode==3)State(2,"Answering in text");
        return false;
    }

    async Task PlayCue(CancellationToken token){if(!await InCallNow() && !ScreenQuiet)await ListeningCue.Play(voice,token);}
    async void Chime(SystemSound sound){if(!await InCallNow())sound.Play();}
    // A Windows notification makes a sound too. In a call the words stay beside the bar instead,
    // unless Windows' notification is the only place where they would be seen.
    async void Announce(string message,bool onScreen){
        if(onScreen && await InCallNow()){
            if(IsVisible && mini && mode!=4){cardAction=null;cardNote=true;FillCard("",message,SmallBar.Lifetime(message,false));SyncCard();}
            return;
        }
        if(!Dispatcher.HasShutdownStarted)tray?.ShowBalloonTip(6000,"Godview",message.Length>240?message[..240]+"…":message,Forms.ToolTipIcon.Info);
    }

    string? CallTurn(string q){
        if(QuietTime.Change(q) is not {} wish)return null;
        if(wish.Calls)QuietCalls.IsChecked=quietCalls=wish.Quiet;
        if(wish.Full)quietScreens=wish.Quiet;
        MarkPreferenceRecoveryAuthorized();
        return QuietTime.Says(wish)+(Save()?"":" I couldn’t save it, so it lasts until Godview closes.");
    }
}
