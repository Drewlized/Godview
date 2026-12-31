using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DrewOrbit;

// The small bar always says what is happening: a sound level that follows the voice, the
// words as they are heard, "Doing it", "Done", or one plain reason. It never asks for a repeat.
public partial class Popup
{
    // The bar's colors for each state live only here.
    static readonly Dictionary<BarKind,string> barColors=new(){
        [BarKind.Listening]="#5FF5CF",[BarKind.Working]="#FFBD7A",[BarKind.Done]="#7CF29B",[BarKind.Said]="#77DFFA",[BarKind.Problem]="#FF8A7A",[BarKind.Setup]="#77DFFA"
    };
    const double BarText=155,BarWords=270,DockWords=232,DockLevel=28;
    readonly BarStory story=new();
    readonly HearMeter hearMeter=new();
    DispatcherTimer? meterTimer;
    ScaleTransform[]? meterBars;
    SetupTally? setupTally;
    string? setupTitle,setupLine,setupShown;
    bool setupHidden,waitsForAi,toldAboutAi;

    /// <summary>The words as they are heard. Its own voice never shows as yours.</summary>
    void BarHears(string words,bool careful=false,bool whole=false){
        if(mode is 3 or 4 || standby)return;
        if(string.IsNullOrWhiteSpace(words)){
            // The careful reader says there was nothing. Nothing wrong stays on screen.
            if(careful){lastHeard="";story.Hear("",Now,true);RefreshPill();}
            return;
        }
        if(IsEcho(words))return;
        story.Understood(Now);
        (lastHeard,lastCareful,lastWhole)=(words,careful,whole);
        // Where the keyboard is decides first. That takes a moment, and never on this thread.
        if(Now-secretAt>=300)LookForSecretField();
        if(SecretKnown)ShowHeard(words,careful,whole);
    }
    /// <summary>Somebody began to talk. Asked now, the answer about the keyboard is there before the first exact words are.</summary>
    void BarReady(int sentence){
        if(readyFor==sentence || mode is 3 or 4 || standby)return;
        readyFor=sentence;lastHeard="";
        if(Now-secretAt>=300)LookForSecretField();
    }
    int readyFor=-1;
    void ShowHeard(string words,bool careful,bool whole){
        if(BarHides(words))story.HearPrivate();else story.Hear(AppKnowledge.SpeechName(words),Now,careful,whole);
        RefreshPill();
    }
    // Private words, or the keyboard in a password field.
    string lastHeard="";bool lastCareful,lastWhole;int barEdit;
    bool secretField,lookingForSecret,doingHidden;
    long secretAt;
    bool BarHides(string words)=>Sensitive(words) || BarStory.Private(words) || secretField && Now-secretAt<5000;
    // The keyboard can move to a password field at any time, so an answer counts only for a moment.
    bool SecretKnown=>secretAt>0 && Now-secretAt<800;
    /// <summary>For the words outside the bar. Without a fresh answer they stay hidden, and the next words ask again.</summary>
    bool ScreenHides(string words){
        if(check)return BarHides(words);
        if(Now-secretAt>=300)LookForSecretField();
        return !SecretKnown || BarHides(words);
    }
    async void LookForSecretField(){
        if(lookingForSecret)return;
        lookingForSecret=true;
        var look=System.Threading.Tasks.Task.Run(Desktop.KeyboardInSecret);
        try{secretField=await look.WaitAsync(TimeSpan.FromMilliseconds(400));}
        catch(Exception){secretField=true;} // An app that doesn't answer could hold a password.
        secretAt=Now;
        if(lastHeard!="" && mode is not (3 or 4) && !standby)ShowHeard(lastHeard,lastCareful,lastWhole);
        if(waitingRequest is {} request){waitingRequest=null;if(story.Working)ShowDoing(request);}
        else if(secretField && story.Working && !doingHidden){doingHidden=true;story.HideDoing();RefreshPill();}
        try{await look;}catch(Exception){}
        lookingForSecret=false;
    }
    bool BarShowsWords=>mini && IsVisible;
    string? waitingRequest,oldCaption;
    void BarBegins(string request){
        TalksNow();CloseNews();waitsForAi=false;lastHeard="";waitingRequest=null;
        oldCaption=PillText.Text;quietUntil=0; // What stood under the bar belongs to an earlier request.
        if(check || !lookingForSecret && SecretKnown){ShowDoing(request);return;}
        // "Doing it" shows at once, and the words follow when they may.
        waitingRequest=request;doingHidden=true;story.Begin(request,true);RefreshPill();LookForSecretField();
    }
    void ShowDoing(string request){doingHidden=BarHides(request);story.Begin(request,doingHidden);RefreshPill();}
    void BarAnswers(string answer,bool proven=false){waitsForAi=false;story.Answer(answer,Now,proven,doingHidden);RefreshPill();}
    /// <summary>True only when the end of the task was seen. The part that proves results fills this in.</summary>
    partial void BarProof(string answer,ref bool seen);
    void BarEnds(){waitsForAi=false;if(story.Working){story.End();RefreshPill();}}

    /// <summary>
    /// Says why nothing happened. Call it from the interface thread, at the moment the words are dropped.
    /// Pass the words when there were any, so the person sees what was heard.
    /// </summary>
    void NotHeard(HearReason reason,string? words=null){
        if(PillTitle==null)return;
        Flow(phrase,"nothing done · "+reason);
        if(mode is 3 or 4)return; // Never cover a reply or a question that waits.
        lastHeard="";
        story.Why(reason,words==null || ScreenHides(words)?null:AppKnowledge.SpeechName(words),Now);
        if(mode!=2 && reason!=HearReason.AlreadyDoing && story.Heard is {} line)Caption(line);
        else{
            // An older "I heard" must not stand under a new reason. An answer stays as long as it should.
            if(mode!=2 && PillText.Text.StartsWith("I heard “",StringComparison.Ordinal))quietUntil=0;
            RefreshPill();
        }
        // The full window covers the bar, so the reason also goes to the caption.
        if(!mini && mode!=2){Headline.Text=BarStory.Text(reason);Hint.Text=story.Heard??"";Caption(BarStory.Text(reason)+(story.Heard is {} said?". "+said:""));}
    }
    /// <summary>Call it from the interface thread when the sound keeps hitting its maximum. The request itself still runs.</summary>
    void MicrophoneTooLoud(){
        if(story.Loud(Now)){Flow(phrase,"microphone too loud");RefreshPill();}
    }
    void MicrophoneTrouble(Exception error){
        for(Exception? at=error;at!=null;at=at.InnerException)
            if(BarStory.Microphone(at.HResult,at.Message) is {} reason){NotHeard(reason);return;}
    }
    void NoteCard(string text){
        if(mode==4 || !mini)return;
        cardReview=false;cardAction=null;cardNote=true;
        FillCard("",text,SmallBar.Lifetime(text,false));SyncCard();
    }

    // The last step of RefreshPill.
    void TellBar(){
        bool loud=story.ShowsLoud(Now);
        // A request that was taken shows at once. The mode follows when its first step begins.
        var view=story.Show(new(Now,mode is 0 or 1 && session!=null && story.Working?2:mode,Live,standby,Live?MicState():"",waitsForAi && brain is {Online:null,Ready:false,Failed:false}),setupTitle);
        if(!loud && story.ShowsLoud(Now))_=Dispatcher.InvokeAsync(()=>{if(mode is 0 or 1 && story.ShowsLoud(Now))Caption("Lower its volume in Windows Sound settings");});
        bool wide=view!=null && view.Value is not {Kind:BarKind.Listening,Tail:false};
        double room=wide?miniStyle==2?DockWords-(view!.Value.Level?DockLevel:0):BarWords:BarText;
        PillTitle.MaxWidth=room;
        // The words need the room. Both come back as soon as the bar is quiet.
        GlowMini.Visibility=VisibleIf(!wide);
        if(wide)CaptureLabel.Visibility=Visibility.Collapsed;
        if(view is {} show){
            string title=show.Tail?BarStory.Tail(show.Title,room-4,WordsWidth):show.Title;
            if(brain.Online!=null && show is {Kind:BarKind.Listening,Tail:false})title+=" · "+(brain.CloudNotice??brain.Online.Provider);
            if(PillTitle.Text!=title)PillTitle.Text=title;
            // Corrected words come in softly instead of jumping.
            if(show.Edit!=barEdit){
                barEdit=show.Edit;
                if(show.Tail && !ReducedMotion)PillTitle.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(160)){FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
            }
            PillTitle.ToolTip=setupLine;
            PillDot.Fill=Brush(barColors[show.Kind]);
            if(Now>=quietUntil && (show.Kind==BarKind.Listening || show.Kind==BarKind.Working && PillText.Text==oldCaption))CaptionPill.Visibility=Visibility.Collapsed;
            if(show.Tail)CaptionPill.Visibility=Visibility.Collapsed; // The bar has them already.
        }else PillTitle.ToolTip=setupLine;
        bool idle=mode==0 && Now>=quietUntil && heard=="";
        if(setupLine!=null && mini && idle && !CardOpen && !setupHidden && view?.Tail!=true){
            PillText.Text=setupShown=setupLine;PillText.ToolTip="Click to hide";CaptionPill.Visibility=Visibility.Visible;
        }else if(setupShown!=null && PillText.Text==setupShown)CaptionPill.Visibility=Visibility.Collapsed;
        ShowSlow(view?.Tail==true);
        // The mouse stays where it was after a click, and its hint would cover the words.
        bool hints=CaptionPill.Visibility!=Visibility.Visible && !CardOpen;
        if(System.Windows.Controls.ToolTipService.GetIsEnabled(PillMic)!=hints){System.Windows.Controls.ToolTipService.SetIsEnabled(PillMic,hints);System.Windows.Controls.ToolTipService.SetIsEnabled(PillGear,hints);}
        ShowMeter(mini && IsVisible && view?.Level==true);
    }
    string? slowShown;
    // Only where nothing else stands: words that are being said, an answer and a card go first.
    void ShowSlow(bool words){
        bool ours=slowShown!=null && PillText.Text==slowShown;
        string? line=null;
        if(mode==2 && mini && !words && !CardOpen && heard=="" && floating?.Visible!=true && (ours || Now>=quietUntil)){
            string? next=pendingTurns.TryPeek(out var first)?asSaid.Waiting(first.id,first.words):null;
            if(next!=null && BarHides(next))next="one more thing";
            line=story.Slow(Now,next,pendingTurns.Count-1,Live);
        }
        else if(aside is {Done:false} && mini && !words && !CardOpen && heard=="" && session==null && floating?.Visible!=true && (ours || Now>=quietUntil))
            line=(aside.Screen?"Still looking at your screen":"Still thinking about your question")+(Live?". Say “stop” to end it":"");
        if(line!=null){if(PillText.Text!=line)PillText.Text=line;PillText.ToolTip=line;slowShown=line;CaptionPill.Visibility=Visibility.Visible;}
        else if(ours){CaptionPill.Visibility=Visibility.Collapsed;if(mode!=2)slowShown=null;}
    }
    string MicState()=>recognizer is {IsCompletedSuccessfully:true} loaded?loaded.Result.Health?.State(Now)??"Starting mic":"Starting mic";
    double WordsWidth(string text)=>new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
        new Typeface(PillTitle.FontFamily,PillTitle.FontStyle,PillTitle.FontWeight,PillTitle.FontStretch),PillTitle.FontSize,Brushes.White,
        VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;

    // The timer exists only while the level is on screen. With the microphone off, nothing runs.
    void ShowMeter(bool on){
        if(on==(HearLevel.Visibility==Visibility.Visible))return;
        HearLevel.Visibility=VisibleIf(on);
        if(!on){meterTimer?.Stop();hearMeter.Reset();return;}
        meterBars??=HearLevel.Children.OfType<Rectangle>().Select(bar=>{var scale=new ScaleTransform(1,HearMeter.Rest);bar.RenderTransform=scale;return scale;}).ToArray();
        if(meterTimer==null){
            meterTimer=new(DispatcherPriority.Render);
            meterTimer.Tick+=(_,_)=>{
                if(hearMeter.Step(Now))DrawMeter();
                // In silence it only looks for a sound, six times a second.
                var pace=TimeSpan.FromMilliseconds(hearMeter.Resting(Now)?160:ReducedMotion?120:50);
                if(meterTimer.Interval!=pace)meterTimer.Interval=pace;
            };
            Closed+=(_,_)=>meterTimer.Stop();
        }
        DrawMeter();
        meterTimer.Interval=TimeSpan.FromMilliseconds(ReducedMotion?120:50);
        meterTimer.Start();
    }
    void DrawMeter(){for(int i=0;i<meterBars!.Length;i++)meterBars[i].ScaleY=hearMeter.Bars[i];}

    // The local AI model. Simple commands need none, so they keep working without it.
    bool AiMissing=>!check && brain is {Online:null,Missing:true};
    long AiBytes(){try{return new LocalModelSetup(brain.Profile,brain.Model,LocalModelSetup.Scope.Profile).Bytes;}catch(ArgumentException){return 0;}}
    void AskForAi(){
        if(!AiMissing || mode==4)return;
        if(aiModelInstall!=null){setupHidden=false;NoteCard("My AI model is still downloading. Simple commands work now, such as “open Chrome”.\n"+setupLine);return;}
        toldAboutAi=true;
        long bytes=AiBytes();
        Notice("","Simple commands still work, such as “open Chrome”. Questions and reading the screen need the AI model"+(bytes>0?$" ({bytes/1e9:F1} GB).":"."),"Set it up",SetUpAi);
        story.Say(BarKind.Problem,"My AI model isn’t set up yet",Now,45000);RefreshPill();
    }
    // Once per start, when listening begins. After that, only when a request needed the model.
    async void TellAboutAi(){
        if(toldAboutAi || check || fieldMode)return;
        var owner=live;
        try{for(int i=0;i<20 && live==owner && owner!=null && !brain.Ready && !brain.Failed;i++)await System.Threading.Tasks.Task.Delay(250);}
        catch(Exception){return;}
        if(live==owner && owner!=null && session==null && !toldAboutAi)AskForAi();
    }
    void SetUpAi(){
        if(aiModelInstall==null)InstallLocalAssetsClick(SetUpLocal,new());
        setupHidden=false;story.Clear();RefreshPill();
    }
    void SetupBegins(LocalModelSetup plan){setupTally=new(plan.Sizes);setupHidden=false;ShowTally();}
    void SetupSays(string message){
        if(setupTally==null)return;
        setupTally.Read(message,Now);ShowTally();
    }
    /// <summary>For a downloader that knows its own numbers. A speed of 0 is worked out here.</summary>
    void ShowSetup(string item,long done,long total,double bytesPerSecond,string stage){
        if(setupTally==null || setupTally.Total!=total)setupTally=new([total]);
        setupTally.Note(done,Now);
        bool checking=stage.StartsWith("Verifying",StringComparison.Ordinal);
        setupTitle="Setting up my AI: "+SetupTally.Percent(done,total)+"%";
        setupLine=SetupTally.Describe(done,total,bytesPerSecond>0?bytesPerSecond:setupTally.Speed,checking);
        RefreshPill();
    }
    void ShowTally(){
        string title=setupTally!.Title,line=setupTally.Line;
        if(title==setupTitle && line==setupLine)return;
        setupTitle=title;setupLine=line;RefreshPill();
    }
    void SetupEnds(bool installed,bool canceled,string status,(string Profile,string Model) used,bool other){
        setupTally=null;setupTitle=setupLine=null;
        if(installed)story.Say(BarKind.Done,"My AI is ready",Now,4000);
        else if(!canceled){
            Notice("",status+" What is already here is kept.","Continue",()=>{
                if(other)FetchAi(used.Profile,used.Model);
                // Another one was chosen since: that one has its own size, so it gets its own card.
                else if((brain.Profile,brain.Model)!=used){startSaid.Remove(StartNeed.Files);CheckStart(true);}
                else SetUpAi();});
            story.Say(BarKind.Problem,"The AI setup stopped",Now,45000);
        }
        RefreshPill();
    }
    bool HideSetupLine(){
        if(setupLine==null || PillText.Text!=setupLine)return false;
        setupHidden=true;CaptionPill.Visibility=Visibility.Collapsed;return true;
    }
}
