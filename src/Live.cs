using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace DrewOrbit;
public partial class Popup
{
    static readonly Lazy<Task<TurnSense?>> turnSense=new(()=>Task.Run<TurnSense?>(()=>{try{return new TurnSense();}catch{return null;}}));
    static readonly SemaphoreSlim scoring=new(1);
    static async Task<float> Completion(float[] samples){
        if(!scoring.Wait(0))return 1;
        try{
            var model=await turnSense.Value.ConfigureAwait(false);
            return model==null?1:await Task.Run(()=>model.Score(samples)).ConfigureAwait(false);
        }catch{return 1;}
        finally{scoring.Release();}
    }
    // Only the dispatcher starts a load. A failed load is replaced on the next
    // request, and a caller that stops waiting never cancels the shared one.
    Task<Streaming>? recognizer;
    static Task<Streaming> StartRecognizer(ref Task<Streaming>? load,Func<Streaming> create){
        if(load==null || load.IsFaulted || load.IsCanceled)load=Task.Run(create);
        return load;
    }
    Task<Streaming> StartRecognizer()=>StartRecognizer(ref recognizer,static ()=>new Streaming{Completion=Completion,OneApp=Apps.OneName});
    // Set by Main, unless Godview starts hidden together with Windows.
    static bool hearSoon;
    static bool RoomToHear(){try{return EngineRest.FreeMemoryMiB() is >=4096 && !Edition.MicrophoneTaken;}catch(Exception){return false;}}
    // The reader that hears the first words takes longest to load, so it loads beside the window
    // and not after it. Missing files or an error show up at the microphone button, as before.
    void LoadReader(){if(RoomToHear())_=StartRecognizer();}
    // Loads the other speech model shortly after the window is there, so the first press of the
    // microphone can hear at once. Nothing listens yet. They stay loaded after the first use
    // anyway, so this only brings that memory forward, and only when plenty is free.
    async void GetReadyToHear(){
        try{
            await Task.Delay(1500);
            if(Dispatcher.HasShutdownStarted || speechSetupNeeded || !RoomToHear())return;
            await StartRecognizer();
            if(RoomToHear())await Task.Run(voice.LoadCommandModel);
            if(!OnBattery && RoomToHear())await brain.CheckAhead();
        }catch(Exception){} // The microphone button reports a real problem.
    }
    readonly SemaphoreSlim streamLock=new(1);
    long captureAttempt;
    // A reconnect reuses the same microphone session. Check its attempt at delivery,
    // before a late ready or gap report can overwrite the replacement's speech.
    Task PostCaptureUpdate(long attemptId,CancellationTokenSource mic,Action update)=>
        Dispatcher.InvokeAsync(()=>{
            if(live==mic && !mic.IsCancellationRequested && Volatile.Read(ref captureAttempt)==attemptId)update();
        }).Task;
    readonly SemaphoreSlim decodeLock=new(1);
    CancellationTokenSource? live;
    bool Live=>live!=null;
    // "request → answer". Use LastFor(request) to explain a request, because the answer can hold a page's words.
    string LastFor(string request)=>LastExchange.For(request,recent,recentPlain);
    bool recentPlain;
    string recent="",heard="",echo="",earlyDone="",lastLive="";
    long echoEnd,quietUntil,seenAt,issuedAt;
    int phrase;
    readonly LiveCapture liveCapture=new();
    readonly LiveCapture.WindowStats windowStats=new();
    IntPtr frameTarget;
    long soundAt;
    readonly VoiceOnset onset=new();
    readonly VisualMemory moments=new();
    Desktop.Pointing? spokenPoint;
    Point dragOrigin;
    bool moving,pressed;
    static long Now=>Environment.TickCount64;
    void TaskAction(string action)
    {
        if(action=="--quit"){Close();return;}
        if(modal)return;
        EndOpening();
        if(action=="--talk"){
            if(standby){Park(false);return;}
            if(!Live){CloseOptions();SetMini(true);if(!IsVisible){Show();MenuArrives(OpeningScore.MenuMoment.Show,true);}BeginLive();}
            return;
        }
        if(action is "--hide" or "--stop"){StopWatches();StopWatchFor();}
        if(action=="--hide"){Dismiss(this,new());return;}
        if(action=="--stop"){StopSaid("stop");return;}
        if(action=="--open"){Reveal(false);return;}
        if(action=="--settings")ShowPanel();
    }
    void CreateTasks()
    {
        var menu=Pill.ContextMenu=new System.Windows.Controls.ContextMenu();
        var list=new JumpList{ShowRecentCategory=false,ShowFrequentCategory=false};
        foreach(var (cmd,title) in new[]{("--talk","Talk to Godview"),("--open","Open menu"),("--hide","Stop and hide Godview"),("--stop","Stop Godview"),("--settings","Settings…"),("--quit","Quit Godview")})
        {
            var item=new System.Windows.Controls.MenuItem{Header=title};
            item.Click+=(_,_)=>TaskAction(cmd);
            menu.Items.Add(item);
            list.JumpItems.Add(new JumpTask{Title=title,Arguments=cmd,ApplicationPath=Environment.ProcessPath,IconResourcePath=Environment.ProcessPath,IconResourceIndex=0});
            var message=new EventWaitHandle(false,EventResetMode.AutoReset,Unique+"."+cmd);
            messages.Add(message);
            ThreadPool.RegisterWaitForSingleObject(message,(_,_)=>Dispatcher.BeginInvoke(()=>TaskAction(cmd)),null,-1,false);
        }
        try{JumpList.SetJumpList(Application.Current,list);list.Apply();}catch{/* Tray controls remain available. */}
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Cancel(this,new());};
    }
    // Streaming and confidence models remain lazy until the user explicitly starts live capture.
    // Ordinary dialogue ("I tried it", "is that right?") does not justify
    // acquiring a screen image or running the vision model. Explicit Read
    // requests, visual intents and grounded questions take their own paths.
    internal static bool ChatNeedsWindow(string q)=>
        VisualMemory.AskAboutPoint(q) ||
        Regex.IsMatch(q,@"(?i)\b(?:screen|display|monitor|window|webpage|cursor|highlighted|checkbox|dialog|button|icon|toolbar|screenshot|taskbar|sidebar|popup)\b") ||
        Regex.IsMatch(q,@"(?i)\b(?:(?:this|that|the|current|active|my|visible|selected) (?:page|tab|menu|image|picture|error|warning|selection|option|text|logo|symbol|field|link|file|notification|chart)|(?:look at|read|describe|inspect|see|summari[sz]e|identify) (?:it|this|that|these|those)|(?:what|which|where).{0,50} (?:shown|visible|showing|selected|looking at))\b");
    async Task<string> Understand(string q,IntPtr target,int request,SpeechTurn spoken,CancellationToken token,Desktop.Pointing? point,int traceId=0,Intent? resolved=null)
    {
        bool auto=Navigate.IsChecked==true;
        // Every fixed route has passed by now. Before the model sorts the request as one thing, a few plain steps may do all of it.
        if(!check && request==0 && resolved==null && !(DraftEvidence.IsDraft(q) || DrewOrbit.Art.Prompt(q)!=null) && await PlanTurn(q,target,token,traceId) is string plainly)return plainly;
        bool visual=Regex.IsMatch(q,@"(?i)\b(what (?:do|can) you see|what(?: is|[’']s) (?:this|that|on (?:my |the )?(?:screen|display|monitor))|can you (?:see|read) (?:it|this|that|my screen))\b") && !Regex.IsMatch(q,@"(?i)\b(click|press|open|type|switch|scroll)\b");
        Intent? known=request==1 || visual || (Live && VisualMemory.AskAboutPoint(q) && !Intent.IsDiscussion(q)) || Desktop.DisplayQuestion(q)?new Intent("see"):
            !Intent.IsDiscussion(q) && Regex.IsMatch(Actions.CommandText(q),@"(?i)^(type|insert|dictate)\s")?new Intent("control"):resolved==null && LongerJobs.On && !check && request==0 && WholeJob.Is(q)?new Intent("control"):HonestTalk.WantsText(q)?new Intent("chat"):resolved;
        // What the window in front shows comes before directions, small talk and a search.
        if(known==null && !check && request==0 && point==null && await HereTurn(q,HereFirst.Read(q),false,target,token,traceId) is string here)return here;
        if(known==null && !check && request==0 && point==null && await PageButtonTurn(q,target,token,traceId) is string pressed)return pressed;
        // An everyday request fills in a form first. The general sorting knows no lists, alarms, calendar or places.
        if(known==null && !check && request==0 && point==null && await MeantTurn(q,target,spoken,token,traceId) is string meant){
            Flow(traceId,"everyday form / "+brain.ActiveModel);return meant;
        }
        var intent=known??await Sorting(q,()=>RouteSpoken(q,target,token));
        // The model that sorts requests answers for one thing. More than one goes to the planner as a whole.
        if(LongerJobs.On && !check && request==0 && resolved==null && intent.Kind!="control" && WholeJob.Is(q,intent.Kind))intent=new("control");
        token.ThrowIfCancellationRequested();
        Flow(traceId,"intent "+intent.Kind+" / "+brain.ActiveModel);understood=intent;
        // The model took a thing by name for a program with another name. The window in front is looked at instead.
        if(intent.Kind is "app" or "site" && !check && request==0 && HereFirst.Stranger(q,intent.Value) && Desktop.Viewable(target)){
            Flow(traceId,"no program of that name");
            intent=new Intent("control");
        }
        if(await SecondLook(q,intent,token,traceId) is {} objection)return objection;
        // Nothing of GODVIEW's own fits. A name further down the page in front, which nobody sees yet, comes before talk and a search.
        if(known==null && !check && request==0 && point==null && intent.Kind is "chat" or "search" && await HereTurn(q,HereFirst.Read(q),false,target,token,traceId,far:true) is string below)return below;
        if(!check && !Intent.IsDiscussion(q)){
            bool youtube=VideoContext(target);
            if(intent.Kind=="youtube" || intent.Kind=="search" && youtube &&
                Regex.IsMatch(q,@"(?i)\b(play|watch|video|youtube|song|clip|that one)\b") && !Regex.IsMatch(q,@"(?i)\b(google|web|bing)\b")){
                if(!youtube && !Regex.IsMatch(q,@"(?i)\byou ?tube\b"))return "Which app should I use for that video?";
                bool play=Regex.IsMatch(q,@"(?i)\b(play|put on|watch|listen|hear|start|queue)\b");
                return await Playback(new VideoGoal(play?"play":"search",intent.Value),q,target,point,token);
            }
            if(intent.Kind=="search" && youtube && !Regex.IsMatch(q,@"(?i)\b(google|web|internet|bing|online)\b"))
                return await Playback(new VideoGoal("search",intent.Value),q,target,point,token);
            if(intent.Kind=="site" && intent.Value=="YouTube")
                return await Playback(new VideoGoal("home"),q,target,point,token);
            if(youtube && intent.Kind=="view" && intent.Value is "play" or "pause" or "next track" or "previous track")
                return await Playback(new VideoGoal(intent.Value switch{"pause"=>"pause","next track"=>"next","previous track"=>"previous",_=>"resume"}),q,target,point,token);
        }
        switch(intent.Kind)
        {
            case "app":
            case "site":
            case "system":
            case "youtube":
            case "search":
                if(auto && intent.Kind=="app" && intent.Value=="G-Helper" && Apps.HelperRunning()){
                    Apps.ShowRunningHelper();return "Showing G-Helper.";
                }
                if(!auto || intent.Kind=="app" && !Intent.DirectApp(intent.Value) && Apps.NeedsReview(intent.Value) && !Apps.NamedLaunch(intent.Value,q) || (intent.Kind is "search" or "youtube") && Sensitive(q))
                    await Review(q,intent.Value=="G-Helper"?"Open G-Helper? It can apply saved hardware settings.":$"Proceed with {intent.Kind} · {intent.Value}?","Continue",token);
                token.ThrowIfCancellationRequested();
                await TaskCheckpoint(token);
                Flow(traceId,"launch dispatch");
                var beforeLaunch=intent.Kind is "search" or "site" or "youtube"?await Task.Run(Desktop.BrowserFrames,token):null;
                await TaskCheckpoint(token);
                var launchMessage=intent.Launch(q);
                Flow(traceId,"launch returned");
                if(intent.Kind is "site" or "app" or "search" or "youtube")
                    launchMessage+=await Desktop.PositionLaunch(intent.Kind switch{"search"=>"Google","youtube"=>"YouTube",_=>intent.Value},q,token,RequireReadyToDispatch,beforeLaunch,stage=>Flow(traceId,stage));
                return launchMessage;
            case "windows":
                return await WindowsChoice(intent.Value,q,target,token,traceId);
            case "art":
                return await MakeImage(q,intent.Value,token);
            case "navigation":
                if(!auto)await Review(q,intent.Value+" in "+Desktop.Name(target)+"?","Continue",token);
                State(2,"Navigating");
                return await Task.Run(()=>Desktop.NavigateSeen(target,intent.Value,token),token);
            case "view":
                Attach(2);
                return await Operate(q,target,token,traceId,intent.Value);
            case "control":
                if(!Live && !auto)await Review(q,"Inspect the active window locally and plan the next step?","Use Control",token);
                Attach(2);
                return LongerJobs.On && !check && WholeJob.Several(q)?await WholeTurn(q,target,token,traceId):await Operate(q,target,token,traceId);
        }
        if(intent.Kind=="chat" && request==0 && Suggest(q,target,null) is string near)return near;
        string? picture=null;Task<bool>? before=null;
        if(intent.Kind=="see" || Live && intent.Kind=="chat" && ChatNeedsWindow(q) && Desktop.Viewable(target))
        {
            if(!Live && request!=1 && Navigate.IsChecked!=true)await Review(q,"Use a local snapshot of “"+Desktop.Name(target)+"”?","Read window",token);
            if(intent.Kind=="see")Thread(q,"Reading the window…");
            var anchor=Live && point!=null && VisualMemory.AskAboutPoint(q) && brain.Online==null ? point : null;
            long observedAt=Now;
            if(anchor!=null){
                long generation=liveCapture.Generation;
                var frame=moments.PointFrame(anchor,observedAt,false,false);
                if(anchor.Window!=target || frame==null || !Desktop.Current(frame))
                    return "I missed the view at your pointer. Please point again and ask.";
                picture=await Task.Run(()=>Desktop.MarkReference(frame,anchor),token);
                q+="\n"+Desktop.PointerHint(anchor);
                using var labelBudget=CancellationTokenSource.CreateLinkedTokenSource(token);
                labelBudget.CancelAfter(TimeSpan.FromSeconds(2));
                var labelToken=labelBudget.Token;
                try{
                    q+=await Task.Run(()=>Symbols.Describe(anchor.Cursor,target,frame,labelToken),labelToken).WaitAsync(labelToken);
                }catch(OperationCanceledException)when(!token.IsCancellationRequested){Flow(phrase,"pointer label timed out");}
                token.ThrowIfCancellationRequested();
                if(!Live || standby || generation!=liveCapture.Generation || brain.Online!=null ||
                    !VisualMemory.PointCurrent(anchor,Now) || !Desktop.Current(frame))
                    return "The view or provider changed. Please point again.";
            }
            // An earlier picture can show a sign-in page that is gone by now. What may go to the online AI is taken fresh.
            else if(Live && !brain.OnlineVision && moments.Near(target,observedAt,observedAt) is {} snapshot && Desktop.Current(snapshot)){
                picture=snapshot.Image;
            }
            if(picture==null){
                before=brain.Before(target,token);if(before!=null)await before;
                try{picture=await Task.Run(()=>Operator.Capture(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
                catch(Exception)when(intent.Kind=="chat" && !token.IsCancellationRequested){}
            }
        }
        var looked=picture==null?null:brain.Judge(target,false,token,before);
        Task<string> Asked(CancellationToken stop)=>brain.Ask(q,picture,s=>{if(!token.IsCancellationRequested){LookBegan();Answer.Text=s;Caption(s);spoken.Push(s);}},stop,looked);
        string told=await Looking(q,true,Asked,s=>s,token,screen:picture!=null);
        return picture==null && request==0?await OrLookUp(q,told,token):told;
    }
    // Begin speaking a stable first sentence while the rest of the reply
    // is still streaming. Keep one playback device and one audio buffer.
    sealed class SpeechTurn(Popup popup,CancellationToken token)
    {
        readonly System.Threading.Channels.Channel<string> chunks=System.Threading.Channels.Channel.CreateUnbounded<string>();
        Task? playback;
        SpokenReply? reply;
        int sent;
        public bool Active=>playback!=null;
        internal static int Boundary(string text)
        {
            var m=Voice.SentenceBreaks.Match(text);
            int stop=m.Success?m.Index+m.Length:0;
            if(stop is >0 and <=140)return stop;
            if(text.Length>=68){
                var pause=Regex.Match(text,@"^.{28,90}?(?:[,;:]\s+|[，；：、،])");
                if(pause.Success)return pause.Length;
            }
            // A long reply without punctuation need not wait for its last word.
            if(text.Length>=140){
                int space=text.LastIndexOf(' ',129,70);
                if(space>=0)return space+1;
                for(int i=128;i>=60;i--)
                    if(text[i] is >= '\u4e00' and <= '\u9fff' or >= '\u3040' and <= '\u30ff' &&
                       char.GetUnicodeCategory(text[i+1]) is not (System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark))
                        return i+1;
            }
            return stop;
        }
        public void Push(string text)
        {
            if(reply!=null && !token.IsCancellationRequested)reply.Text=text;
            if(token.IsCancellationRequested || popup.Speak.IsChecked!=true || popup.Quiet || text.Length<=sent || text.Contains('`'))return;
            var next=text[sent..];
            int n=Boundary(next);
            if(n==0)return;
            string part=next[..n].Trim();
            if(part.Length==0)return;
            popup.echo=text;popup.echoEnd=Now+1450;
            sent+=n;
            if(playback==null)
            {
                popup.State(3,"Speaking");popup.FollowWords(part);
                reply=popup.StartReply(text,false);
                playback=Play(part,reply);
            }
            else chunks.Writer.TryWrite(part);
        }
        public async Task Finish(string text)
        {
            if(playback==null)return;
            popup.echo=text;reply!.Text=text;reply.Whole=true;
            if(sent<text.Length)chunks.Writer.TryWrite(text[sent..].Trim());
            chunks.Writer.TryComplete();
            try{await playback;}finally{if(popup.echo==text)popup.echoEnd=popup.Quiet?0:Now+1200;}
        }
        // Also notes the end when the answer is cut off before Finish.
        async Task Play(string part,SpokenReply told)
        {
            bool done=false;
            try{done=await popup.SayAloud(part,v=>{if(!token.IsCancellationRequested)popup.Orb.Input=popup.SmallOrb.Input=v;},token,chunks.Reader,true,told);}
            finally{told.Over(done,Now);}
        }
    }
    static bool Sensitive(string q)=>Regex.IsMatch(q,@"(?i)@|\b(password|secret|token|credit card|social security|bank|pin code|address|phone number|private|medical)\b|\d{6,}");
    void RefreshPill()
    {
        if(PillTitle==null)return;
        QuickClock();
        // Everything is worked out first and set once, so a refresh that changes nothing draws nothing.
        string title=mode switch{1=>"Listening",2=>Status.Text,3=>"Speaking",4=>"Review",_=>Live?"Listening":"Godview"};
        PillMic.Content=Live||mode!=0?"\uE71A":"\uE720";
        PillMic.Background=Brush(Live?"#E9FAFC":PillColor);
        PillMic.ToolTip=Live?"Stop live voice · Esc":mode!=0?"Stop":"Talk · "+combo;
        if(brain.Online!=null && mode is 0 or 1)title+=" · "+(brain.CloudNotice??brain.Online.Provider);
        string dot=Live?"#5FF5CF":mode==2?"#FFBD7A":"#77DFFA";
        if(standby){title="Standby";Status.Text="Mic on · screen paused";dot="#F9BB71";}
        else if(Live){
            Status.Text=pausedTask!=null?"Mic on · Paused":mode switch{2=>Orb.Acting?"Mic on · Acting":"Mic on · Thinking",3=>"Mic on · Speaking",4=>"Mic on · Review",_=>"Listening · "+voice.Language.ToUpperInvariant()};
            var engine=recognizer is {IsCompletedSuccessfully:true} loaded?loaded.Result:null;
            var health=engine?.Health;
            string state=engine==null?"Getting ready":health?.State(Now)??"Starting mic";
            string detail=health?.Details(engine!.Dropped)??"Waiting for the first microphone packet";
            if(mode is 0 or 1 && state!="Listening" && pausedTask==null){
                Status.Text=state;
                title=state+(brain.Online!=null?" · "+(brain.CloudNotice??brain.Online.Provider):"");
                dot="#FFBD7A";
            }
            Status.ToolTip=detail+"\n"+CaptureLabel.Text;
            PillMic.ToolTip="Stop listening · Esc";
            Dot.Fill=Brush("#65FAD1");
        }else if(mode==0)Status.Text="Mic off";
        if(!Live)Status.ToolTip="Tap the microphone to talk. Reading and acting do not turn it on.";
        bool caption=mini && (!Live || floatingWords==null || mode==4) && floating?.Visible!=true && (heard!="" || mode!=0 || Now<quietUntil);
        SyncCard();
        TellBar(title,dot,caption && !CardOpen);
    }
    void Caption(string text)
    {
        FollowWords(text);
        PillText.Text=text.Length>98?"…"+text[(text.IndexOf(' ',text.Length-96)+1)..]:text;
        PillText.ToolTip=text;
        quietUntil=Now+5300;
        RefreshPill();
    }
    void OrbDown(object s,MouseButtonEventArgs e){dragOrigin=e.GetPosition(this);pressed=true;moving=false;((UIElement)s).CaptureMouse();}
    void OrbMove(object s,MouseEventArgs e)
    {
        if(!pressed || e.LeftButton!=MouseButtonState.Pressed || (e.GetPosition(this)-dragOrigin).Length<5)return;
        moving=true;pressed=false;
        ((UIElement)s).ReleaseMouseCapture();
        try{DragMove();}catch(InvalidOperationException){}
    }
    void OrbUp(object s,MouseButtonEventArgs e)
    {
        ((UIElement)s).ReleaseMouseCapture();
        if(pressed && !moving)CoreClick(s,e);
        pressed=false;
    }
    void EndLive()
    {
        DropThinking();ResetTurns();Desktop.DropPanels();HideGuide();ClearDrawings();CutReply();DropReplyAsk();floatingWords?.Dispose();floatingWords=null;
        var prior=live;live=null;prior?.Cancel();ClearVideo();liveControls=null;standby=false;ClearNumbers();
        CaptureLabel.Text="";See.ToolTip="Read the active window on your next question";
        heard=earlyDone=lastLive="";phrase++;
        liveCapture.Invalidate();windowStats.Reset();moments.Clear();spokenPoint=null;ForgetScreen();frameTarget=0;echo="";echoEnd=0;quietUntil=0;micMuted=false;
    }
    const string MicOn="The microphone is on · Esc turns it off";
    async void BeginLive(bool keepTask=false)
    {
        if(Live)return;
        if(Edition.MicrophoneTaken){Home("Microphone in use",Edition.MicrophoneHelp);NotHeard(HearReason.InstalledCopyOpen);NoteCard(Edition.MicrophoneHelp);return;}
        _=Prepare();TellAboutAi();
        keepTask&=session!=null;
        if(!keepTask){int selection=attach;StopSession();Attach(selection);}
        using var mic=new CancellationTokenSource();
        live=mic;micMuted=false;HearSoon();
        var token=mic.Token;
        long pressed=Now;
        cancelKey=cancelKey||RegisterHotKey(handle,2,0x4000,27);
        if(keepTask)KeepTaskWithMic();
        else{
        Home("Getting ready…","You can start talking · Esc stops");
        State(1,"Live mic");
        Caption("Getting ready  ·  you can start talking");
        }
        Flow(phrase,"live voice started");
        try
        {
            _=brain.WakeIfResting();
            var engineLoad=StartRecognizer();
            // The careful reader loads next. Loaded only at the end of the first sentence, it kept that request waiting.
            if(!check)_=engineLoad.ContinueWith(_=>Voice.LoadReader(),TaskScheduler.Default);
            Streaming.Feed.Watched=(voiced,quiet)=>onset.Hear(voiced,quiet,Now,mode==2 && session!=null,voice.RecentOutput);
            Streaming.Feed.Ignored=reason=>Dispatcher.InvokeAsync(()=>Flow(phrase+1,reason));
            if(!check)_=FollowPointer(engineLoad,token);
            if(!check){_=ObserveWindow(token);_=FollowMouse(token);if(LiveScreen.On){LiveScreen.Finished=(ms,parts)=>Dispatcher.InvokeAsync(()=>Flow(phrase,$"live screen read {parts} parts in {ms:0} ms"));LiveScreen.Start(()=>!standby && mode!=4 && jobWatch?.State!="Not looking" && live?.Token==token && brain.Profile!="Gaming" && !OnBattery,token);}}
            RefreshPill();CheckNumbers();
            _=Task.Run(voice.LoadCommandModel);
            Streaming.SetLow=()=>MicrophoneNow().Level<LowLevel;
            if(check)CaptureLive();
            void Ready(long attemptId){
                if(engineLoad.IsCompletedSuccessfully){
                    engineLoad.Result.Hushed=Hushed;
                    // These run on the reading thread.
                    engineLoad.Result.TooLoud=()=>_=PostCaptureUpdate(attemptId,mic,()=>{Flow(phrase,"microphone too loud");MicrophoneTooLoud();});
                    engineLoad.Result.TooSoft=device=>_=PostCaptureUpdate(attemptId,mic,()=>MicrophoneTooSoft(device));
                    engineLoad.Result.QuickOn=()=>glide!=null && voice.Language=="en";
                    engineLoad.Result.QuickSaid=words=>{
                        var stamp=StampDelivery();
                        _=Dispatcher.InvokeAsync(()=>{if(live==mic && glide!=null && AcceptDelivery(stamp,token))GlideHears(words,false,true);});
                    };
                    engineLoad.Result.Lag=(waiting,gone)=>_=PostCaptureUpdate(attemptId,mic,()=>Lagging(waiting,gone));
                    ExactWords.Wanted=()=>!token.IsCancellationRequested && Volatile.Read(ref captureAttempt)==attemptId &&
                        ExactOn && session==null && !standby;
                    // While a task runs, an answer is spoken or a step waits for approval.
                    StopEar.Wanted=()=>!standby && session!=null && mode is 2 or 3 or 4;
                    // A stop counts also when the microphone was connected again in the meantime. It ends only what runs now.
                    void PostStop(bool beside)=>_=Dispatcher.InvokeAsync(()=>{if(live==mic && !mic.IsCancellationRequested)StopOverRoom(beside);});
                    StopEar.Said=()=>PostStop(true);
                    if(voice.Language=="en"){
                        engineLoad.Result.OverRoom??=Voice.MakeRoomStop();
                        RoomStop.Wanted=()=>!standby && session!=null && mode is 2 or 3;
                        RoomStop.Said=()=>PostStop(false);
                        RoomStop.Log=what=>_=Dispatcher.InvokeAsync(()=>Flow(phrase+1,what));
                    }else{engineLoad.Result.OverRoom?.Dispose();engineLoad.Result.OverRoom=null;}
                    engineLoad.Result.Exact.Shown=words=>_=PostCaptureUpdate(attemptId,mic,()=>ShowExact(words));
                    engineLoad.Result.Lost=(why,words)=>_=PostCaptureUpdate(attemptId,mic,()=>{
                        if(!Dictating && !standby && session==null && heard=="" && !OtherSound.Within(3000))NotHeard(why,words);
                    });
                }
                Flow(phrase,$"can hear after {Now-pressed}ms");
                RefreshPill();
                if(heard=="" && session==null && mode==1){
                    Home("Listening…",MicOn);State(1,"Live mic");
                    Caption(micNews?"The microphone is on. Say “what can you do?”, or “stop listening” to turn it off.":MicOn);micNews=false;
                }
            }
            await streamLock.WaitAsync(token);
            try
            {
                bool worked=false;
                for(int attempt=0;!token.IsCancellationRequested;attempt++){
                long listening=Now;
                try{
                long attemptId=Interlocked.Increment(ref captureAttempt);
                bool CurrentAttempt()=>!token.IsCancellationRequested && Volatile.Read(ref captureAttempt)==attemptId;
                await Task.Run(async ()=>{
                    try{
                        await Streaming.Listen(engineLoad,voice,(words,final,samples)=>{
                            if(final)SoundCame(samples,Streaming.SoundEnd);
                            var stamp=StampDelivery();int waited=Streaming.Late;bool half=Streaming.Half,stopped=Streaming.Stopped;long began=Streaming.Began;
                            if(CurrentAttempt())_=Dispatcher.InvokeAsync(()=>{if(!CurrentAttempt())return;if(stopped)roomStopped=Now;DeliverWords(stamp,words,final,samples,token,waited,half,began);});
                        },v=>{
                            worked=true;
                            if(v>=LivePictures.Audible)Interlocked.Exchange(ref soundAt,Now);
                            if(CurrentAttempt() && mode!=3)hearMeter.Offer(Orb.Input=SmallOrb.Input=v);
                        },token,samples=>{
                            var stamp=StampDelivery();
                            if(CurrentAttempt())_=Dispatcher.InvokeAsync(()=>{if(CurrentAttempt() && AcceptDelivery(stamp,token))EarlyDecode(samples,token);});
                        },()=>_=PostCaptureUpdate(attemptId,mic,()=>Ready(attemptId))).ConfigureAwait(false);
                    }finally{Interlocked.CompareExchange(ref captureAttempt,attemptId+1,attemptId);}
                },token);
                break;
                }catch(Exception ex)when(!token.IsCancellationRequested && !engineLoad.IsFaulted && (worked && MicMayReturn(ex) || (attempt<MicRetries.Length || Now-listening>30000) && ex is IOException or NAudio.MmException)){
                    // Count only failures close together. Hours apart they are separate events.
                    if(Now-listening>30000)attempt=0;
                    DropDraft();heard="";earlyDone="";phrase++;
                    Flow(phrase,"microphone reconnecting "+ex.GetType().Name);
                    Caption(attempt<MicRetries.Length?"Reconnecting microphone…":MicLine);
                    // The microphone may be fine, and what reads it broken.
                    if(ex is not (IOException or TimeoutException or NAudio.MmException))engineLoad=Task.FromResult(await FreshRecognizer(await engineLoad));
                    if(await MicPause(MicWait(attempt),token))attempt=-1;
                }
                }
            }
            finally{streamLock.Release();}
        }
        catch(Exception)when(token.IsCancellationRequested){}
        catch(Exception ex)
        {
            if(live!=mic)return;
            Flow(phrase,"live voice failed "+ex.GetType().Name);
            if(keepTask && MuteMic(true)){Caption("Voice unavailable. The task goes on. "+MicrophoneWords(ex));return;}
            StopSession();
            Thread("Voice unavailable",MicrophoneWords(ex)+" Check the microphone in Settings → Audio devices.");
            Notice("Voice unavailable",MicrophoneWords(ex),"Audio settings",()=>ShowAudio(false));
            MicrophoneTrouble(ex);
        }
        finally{if(live==mic)StopSession();}
    }
    async Task ObserveWindow(CancellationToken token){
        try{while(!token.IsCancellationRequested && live?.Token==token){
            long start=Now;
            if(!standby)CaptureLive();
            else windowStats.Reset();
            await Task.Delay(LiveCapture.DelayMs(PictureRate,Now-start),token);
        }}catch(OperationCanceledException)when(token.IsCancellationRequested){}
    }
    nint sawFront; // For "it": which window is in front, told on once for each change.
    IntPtr ObserveCaptureTarget(){
        var target=Desktop.TargetOrSeen(previous);
        if(liveCapture.ObserveTarget(target)){
            moments.Clear();liveControls=null;frameTarget=0;
            CaptureLabel.Text=target==0?"No window":"Refreshing view";
        }
        return target;
    }
    async void CaptureLive()
    {
        if(live==null || mode==4 || standby || numberBoard!=null){windowStats.Reset();return;}
        bool occupied=liveCapture.Busy;
        if(windowStats.Tick(Now,occupied) is {} report)Flow(phrase,report);
        var h=ObserveCaptureTarget();
        if(occupied){if(liveCapture.Restart(Now)){Flow(phrase,"screen pictures restarted");Caption(ScreenLine);}return;}
        var source=live;

        moments.Prune(Now);
        if(liveControls!=null && Now-liveControls.At>4000)liveControls=null;
        if(h==0){frameTarget=0;CaptureLabel.Text="No window";return;}
        if(h!=sawFront){sawFront=h;_=Task.Run(()=>conversation.Saw(h,Desktop.ReadWindow));}
        previous=h;
        if(!LivePictures.Due(NeedsFirstPicture(h),heard.Length>0 && Now-seenAt<4000,Now,Interlocked.Read(ref soundAt))){windowStats.Reset();return;}
        long generation=liveCapture.Generation;
        bool CurrentCapture()=>live==source && generation==liveCapture.Generation && !standby &&
            mode!=4 && numberBoard==null && ObserveCaptureTarget()==h;
        try
        {
            var frame=await liveCapture.Read(()=>Desktop.CaptureMoment(h),TimeSpan.FromSeconds(3),source.Token);
            if(frame!=null && CurrentCapture()){
                if(!Desktop.CurrentLiveFrame(frame,h)){
                    moments.Clear();frameTarget=0;CaptureLabel.Text="Refreshing view";
                    return;
                }
                moments.Push(frame);frameTarget=h;windowStats.Published(Now-frame.At);CaptureLabel.Text="All · "+Desktop.DisplayLabel(h);See.ToolTip="Read the next window without acting · "+CaptureLabel.Text;
            }
        }catch(OperationCanceledException)when(source.IsCancellationRequested){}
        catch{
            if(CurrentCapture()){
                moments.Clear();frameTarget=h;CaptureLabel.Text="No image";
            }
        }
    }
    SpeechDraft? draft;
    void DropDraft()=>SpeechDraft.Take(ref draft)?.Dispose();
    // The careful reading of this pause goes on when late live words drop the draft, because it also tells whether a request is whole.
    CancellationTokenSource? pauseRead;
    void EndPauseRead(){var read=pauseRead;pauseRead=null;if(read!=null){read.Cancel();read.Dispose();}}
    // Is the request whole at this pause? Soft leftovers of a video make words of their own: "Lo move the window", "send this
    // phone at once". Without them the beginning is read once more, when the first reading is no request that GODVIEW knows.
    async Task ReadPause(float[] samples,Task<string> reading,CancellationToken token)
    {
        try
        {
            string first=await reading;if(first.Length==0)return;
            Streaming.Careful=new(samples,first);
            if(token.IsCancellationRequested || StillOpen.Wait(first)>0 || Plainly(first) || !NearVoice.StoodOut(samples) || NearVoice.Closer(samples) is not {} closer)return;
            string again=await Refine(closer,token);
            if(!token.IsCancellationRequested && StillOpen.Wait(again)>0)Streaming.Careful=new(samples,again);
        }
        catch(Exception){} // The usual pause is enough then.
    }
    void EarlyDecode(float[]? samples,CancellationToken token)
    {
        EndPauseRead();
        if(Dictating)return;
        if(token.IsCancellationRequested)return;
        DropDraft();
        if(voice.Language!="en" || SpeakerFilter.Enabled || standby || mode==4 || samples==null || heard=="" || earlyDone!="" || (session!=null && mode!=2) || IsEcho(heard))return;
        // A pause after "yes" cannot stand in for the complete answer.
        if(heardOpen!=null || WindowsQuestionOpen || NeedsCompleteSpeech(heard))return;
        var source=CancellationTokenSource.CreateLinkedTokenSource(token);
        draft=new SpeechDraft(LivePlanner.Key(heard),Refine(samples,(pauseRead=CancellationTokenSource.CreateLinkedTokenSource(token)).Token),source){FromPause=true};
        _=ReadPause(samples,draft.Text,pauseRead.Token);
        if(session==null){_=PreviewTranscript(draft,phrase,source.Token);_=EndsWithList(draft,samples,source.Token);}
    }
    volatile bool decodeFailed;
    TimeSpan ReaderLimit=>TimeSpan.FromSeconds(voice.Language=="en"?45:150);
    string NoSpeech=>readerPart.Resting?"My speech reader stopped working and is restarting. I’ll hear you again "+Soon(readerPart.Until-DateTimeOffset.UtcNow)+".":decodeFailed?"The speech model didn’t work. Check it in Settings → Models.":"I couldn’t make out any words.";
    async Task<string> Refine(float[] samples,CancellationToken token)
    {
        try{
            await decodeLock.WaitAsync(token);
            try {
                if(readerPart.Resting){decodeFailed=true;return "";}
                // A reader that never answers must not hold every later sentence.
                var text=await Task.Run(()=>voice.Decode(samples,token),token).WaitAsync(ReaderLimit,token);
                decodeFailed=false;readerPart.Worked();return text;
            }
            finally{decodeLock.Release();}
        }catch(OperationCanceledException)when(token.IsCancellationRequested){return "";}
        catch(Exception ex){decodeFailed=true;Flow(phrase,"local decode failed "+ex.GetType().Name);ReaderFailed(ex);return "";}
    }
    internal static async Task<string> ConfirmTranscript(Task<string>? preview,Func<Task<string>> full,CancellationToken token,Func<string,bool>? covers=null)
    {
        token.ThrowIfCancellationRequested();
        if(preview!=null){
            string text=await preview.WaitAsync(token);
            if(!string.IsNullOrWhiteSpace(text) && covers?.Invoke(text)!=false)return text;
        }
        token.ThrowIfCancellationRequested();
        return await full().WaitAsync(token);
    }
    // A waking PC or a Bluetooth headset can take several seconds to offer its microphone again.
    // A busy PC reads slowly. Say so quietly, and say again that it listens once it has caught up.
    const string CatchingUp="Catching up";
    void Lagging(int waiting,int gone){
        if(gone>0){
            Flow(phrase,$"speech behind, left out {gone}ms, {waiting}ms waiting");
            // The end of this sentence will never come.
            if(session==null){heard="";DropDraft();partialAt=-1;}
        }else Flow(phrase,waiting>1000?$"speech behind {waiting}ms":$"speech caught up {waiting}ms");
        if(standby || session!=null || mode!=1)return;
        if(gone>0 || waiting>1000)Caption(CatchingUp);
        else if(PillText.Text==CatchingUp)Caption(MicOn);
    }
    static readonly int[] MicRetries=[360,360,700,1300,2500,4000,6000];
    bool IsEcho(string words)
    {
        if(echo.Length==0 || Now>echoEnd && mode!=3 && !voice.RecentOutput)return false;
        static string Plain(string s)=>" "+Regex.Replace(s.ToLowerInvariant(),@"[^\p{L}\p{M}\p{N}']+"," ").Trim()+" ";
        string said=Plain(echo),got=Plain(words);
        // The recognizers drop or move punctuation, so compare the words alone.
        if(got.Trim().Contains(' ') && said.Contains(got,StringComparison.Ordinal))return true;
        if(Regex.IsMatch(got,@"[\u3040-\u30ff\u4e00-\u9fff]")){
            // No spaces between words. Count shared character pairs instead.
            string a=got.Replace(" ",""),b=said.Replace(" ","");
            if(a.Length>1)return Enumerable.Range(0,a.Length-1).Count(i=>b.Contains(a.Substring(i,2),StringComparison.Ordinal))>(a.Length-1)*.72;
        }
        string[] tokens=Regex.Split(words.ToLowerInvariant(),@"\W+").Where(x=>x.Length>1 || x.Length==1 && char.IsDigit(x[0])).ToArray();
        if(tokens.Length==0)return true;
        var spoken=Regex.Split(echo.ToLowerInvariant(),@"\W+").ToHashSet();
        if(spoken.Contains("cancelled") || spoken.Contains("canceled")){
            spoken.Add("cancelled");spoken.Add("canceled");
        }
        if(Regex.IsMatch(words,@"(?i)\b(click|scroll|open|switch|type|go back|show me|launch|press)\b") && !echo.Contains(words,StringComparison.OrdinalIgnoreCase))return false;
        if(tokens.Length==1 && tokens[0] is "pause" or "resume" or "play" or "next" or "back")return false;
        return tokens.Count(t=>spoken.Contains(t))>tokens.Length*.72;
    }
    static bool StopWords(string text)=>StopRequest.Is(text) || Regex.IsMatch(Actions.CommandText(text),@"(?i)^(?:stop(?: it| listening| talking| now| that)?|stob|stopper|cancel(?: that)?|never mind|nevermind|end (?:conversation|voice|session)|go to sleep|quiet|be quiet)$");
    // Any request can close Settings. While another app plays sound, only a short one or one with GODVIEW's name.
    static bool AsksForSomething(string text,bool otherSound)=>!Intent.IsDiscussion(text) &&
        AssistantAddress.Asks(Actions.CommandText(text)) && (!otherSound || AssistantAddress.Named(text) || Actions.CommandText(text).Split(' ').Length<=4);
    static bool KnownAction(string text)
    {
        string cmd=Actions.CommandText(text);
        return !Intent.IsDiscussion(text) && (Regex.IsMatch(cmd,@"(?i)^(?:open|start|launch|go to|visit|show) (?:my |the )?(?:google chrome|chrome|notepad|note pad|note bad|calculator|settings|paint|downloads|documents|file explorer|you ?tube|edge|google|github|gmail)$") || Regex.IsMatch(cmd,@"(?i)^(?:(?:lower|raise|increase|decrease) (?:the )?volume|volume (?:up|down)|scroll (?:up|down))$"));
    }
    int matching;
    long lastInterruption;
    async Task HearOverSpeech(string text,float[] audio,CancellationToken ct){
        var previousTurn=session;
        if(audio.Length<14400 || previousTurn==null || Now-lastInterruption<400 || IsEcho(text))return;
        lastInterruption=Now;
        bool accepted=await Task.Run(()=>SpeakerFilter.Allow(audio));
        if(!ct.IsCancellationRequested && accepted && mode==3 && session==previousTurn && !IsEcho(text)){
            EndTurn();State(1,"Listening");Caption("Listening…"); // The written answer stays until a request is accepted.
        }
    }
    TaskCompletionSource? pausedTask;
    const int StopDeadlineMs=4000; long holdStarted;
    string stopPrefix="";
    CancellationTokenSource? holdOwner;
    TaskCompletionSource? possibleStop;
    bool StrongHold=>possibleStop!=null && stopPrefix.Length!=0;
    void ReleaseStopHold(){
        var prior=possibleStop;
        possibleStop=null;holdOwner=null;stopPrefix="";
        prior?.TrySetResult();
    }
    void AbortUnresolved(TaskCompletionSource hold,string reason){
        if(possibleStop!=hold || !StrongHold)return;
        if(session!=null && session!=holdOwner){ReleaseStopHold();return;}
        Flow(phrase,"unresolved interrupt "+reason);
        StopSession();
        Home("Task stopped","I couldn't verify the last phrase. Start listening again to continue.");
    }
    async Task ExpireStopHold(TaskCompletionSource hold){
        await Task.Delay(1800);
        if(possibleStop!=hold)return;
        if(!StrongHold){ReleaseStopHold();return;}
        if(session==holdOwner && mode==2){
            Caption("Checking for Stop · waiting for the final phrase");
            State(2,"Waiting");
        }
        await Task.Delay(StopDeadlineMs-1800);
        AbortUnresolved(hold,"deadline");
    }
    volatile Task? checkingEndpoint;
    void RequireReadyToDispatch(){
        // A cough or the sound of the video itself is being checked for words. That takes a moment. A stop or a pause still ends it below.
        if(!Dispatcher.CheckAccess() && checkingEndpoint is { IsCompleted:false } listening)
            try{listening.Wait(1500);}catch(AggregateException){}
        if(checkingEndpoint is { IsCompleted:false } || Volatile.Read(ref possibleStop)!=null || Volatile.Read(ref pausedTask)!=null)
            throw new InvalidOperationException("I stopped before sending input while checking your interruption.");
        moment.Require();
        Desktop.Typing.RequireReady();
        moment.Step();
    }
    async Task TaskCheckpoint(CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        while(Desktop.Typing.Holding || pausedTask!=null || possibleStop!=null || checkingEndpoint is { IsCompleted:false }){
            if(Desktop.Typing.Holding){OpenTyping();await Desktop.Typing.Wait(ct);continue;}
            if(checkingEndpoint is { IsCompleted:false } pending){
                await pending.WaitAsync(TimeSpan.FromSeconds(3),ct);
                ct.ThrowIfCancellationRequested();
                continue;
            }
            if(possibleStop!=null && holdOwner!=session){ReleaseStopHold();continue;}
            var gate=pausedTask??possibleStop!;
            await gate.Task.WaitAsync(ct);
            if(gate==pausedTask && gate.Task.IsCompleted)pausedTask=null;
        }
        if(live!=null && !micMuted && onset.Wait(Now)>0){
            // Short looks, because the words usually arrive sooner. They may ask to stop, so check again.
            while(onset.Wait(Now) is >0 and var left)await Task.Delay(Math.Min(left,30),ct);
            await TaskCheckpoint(ct);
        }
        ct.ThrowIfCancellationRequested();
        moment.Require();
    }
    int speechEpoch,typedId;
    readonly Queue<string> turnLog=new();
    internal void Flow(int id,string stage){
        lock(turnLog){while(turnLog.Count>=256)turnLog.Dequeue();turnLog.Enqueue($"{Environment.TickCount64}ms {id} {stage}");}
        if(!check && !fieldMode)(steps??=new(Path.Combine(Folder,"voice-steps.log"))).Add(id,stage);
    }
    StepLog? steps;
    
    void ResetTurns(){
        DropDictation();ReleaseStopHold();speechEpoch++;DropParts();ClearQueuedSpeech();DropWindowsQuestion();priorSpeech="";replacementExpected=false;
        heard="";spokenPoint=null;DropDraft();predictions.Reset();
    }
    async Task OtherLanguage(Task prior,float[] samples,CancellationToken token,int epoch,
        CancellationTokenSource? owner,string language,bool verify,Desktop.Pointing? point,
        Func<float[],CancellationToken,Task<string>> decode){
        // OnWords re-enters with text only. Keep the question from before either queue wait.
        var questionAtArrival=heardOpen;
        long start=Now;
        bool sleeping=standby;
        bool Valid()=>StillOwned(owner,epoch,token) && voice.Language==language && standby==sleeping;
        try{
            await prior;
            if(!Valid())return;
            if(verify && !await Task.Run(()=>SpeakerFilter.Allow(samples),token)){
                if(Valid())Caption(SpeakerFilter.Waiting);
                return;
            }
            if(!Valid())return;
            bool sound=OtherSoundDuring(samples);
            var text=await decode(samples,token);
            if(!Valid())return;
            Flow(phrase,$"local decode {language} {Now-start}ms");
            if(string.IsNullOrWhiteSpace(text)){Caption(NoSpeech);return;}
            if(IsEcho(text))return;
            string normalized=TaskLanguage.Normalize(text,language);
            if(StaleApproval(questionAtArrival,normalized)){Flow(phrase,"stale multilingual confirmation");return;}
            // "Stop" may be read only after the task it was meant for has begun. It still stops that task.
            var previousPoint=spokenPoint;
            spokenPoint=point;earlierSound=sound;
            try{OnWords(normalized,true,Array.Empty<float>(),token);}
            finally{earlierSound=false;if(spokenPoint==point)spokenPoint=previousPoint;}
        }catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex){
            Flow(phrase,"language check "+ex.GetType().Name);
            if(Valid())NotHeard(HearReason.CheckFailed);
        }finally{speakerPending--;}
    }
    long roomStopped=long.MinValue/2;int stoppedAt; // The number of the last sentence before that stop.
    // Music or a TV can keep that sentence open for many seconds, so its end counts too. A new task or question can always be stopped.
    bool JustStopped=>session==null && !AnswerExpected && Now-roomStopped<2500;
    // A stop that was heard over a TV or another voice. It ends the task or the spoken answer and the requests
    // that wait behind it. Listening, timers and reminders go on, in case it was the TV after all.
    // beside: heard beside this PC's own sound, which was compared with it already. It also takes back a step that waits for approval.
    void StopOverRoom(bool beside=false)
    {
        if(standby || session==null || !(mode is 2 or 3 || beside && mode==4) || !beside && IsEcho("stop"))return;
        roomStopped=Now;DropThinking();Flow(phrase,"stopped over another voice");
        CutReply();DropReplyAsk();ReleaseStopHold();ResetTurns();DropDraft();heard="";stoppedAt=++phrase;EndTurn();
        State(1,"Listening");Caption("Stopped · still listening");
    }
    void OnWords(string words,bool final,float[] samples,CancellationToken token)
    {
        HearCalm(final,samples);
        if(token.IsCancellationRequested)return;
        // The usual listener can hear the same stop a little later. Then it is not a second one.
        if(final && JustStopped && (string.IsNullOrWhiteSpace(words) || StopRequest.Is(words))){
            // Another sentence came after that stop and is still being read. Then this is a new stop, and it is for that one.
            if(phrase!=stoppedAt && !string.IsNullOrWhiteSpace(words)){ResetTurns();stoppedAt=++phrase;roomStopped=Now;Caption("Stopped · still listening");}
            DropDraft();return;
        }
        if(!CurrentStream(token) || (final && ReplayedFinal(samples,token)))return; moment.Hear(phrase+1,!final && heard.Length==0); if(final || words.Length!=0)onset.Known(); Flow(phrase+1,final?"endpoint samples="+samples.Length+" "+StepLog.Level(samples):"interim characters="+words.Length);
        StopsThinking(words); // Also in the quick reading, before the sentence has ended.
        if(DictationWords(words,final,samples,token))return;
        Hearing(words,final);WordDuringOpening(words);if(!ExactOn)BarHears(Tidy(words));else if(!final && words.Length!=0)BarReady(phrase);
        if(SlowScrollOn && voice.Language=="en" && GlideHears(words,final))return;
        if(liveModeRuns && EndsLiveMode(words)){
            // Nothing is pressed while such a sentence is still being said. It may turn into another one.
            if(!final)liveHeldAt=Now;else{Flow(phrase,"ends live mode");heard="";Cancel(this,new());return;}
        }
        // Words that the quick reader adds late don't end an early reading from a real pause. FinalizeWords compares the two.
        if(draft!=null && (heardOpen!=null || !(draft.FromPause && words.Length>0) && !(draft.WholeList && !NeedsCompleteSpeech(words)) && !draft.Matches(LivePlanner.Key(words)))){
            DropDraft();
            Flow(phrase,heardOpen!=null?"confirmation discarded provisional decode":"revised transcript discarded provisional decode");
        }
        if(!check && voice.Language!="en" && (!final || samples.Length>0)){
            if(final && samples.Length>0){
                if(speakerPending>=MostReading){Caption("I’m behind on what you said, so I left out the last part.");return;}
                if(session==null)Caption("Transcribing · "+voice.Language);
                speakerPending++;
                speakerTail=OtherLanguage(speakerTail,samples,token,speechEpoch,mode==2?session:null,voice.Language,SpeakerFilter.Enabled,standby?null:Desktop.PointNow(),Refine);
            }
            return;
        }
        // Revisions cannot restart the deadline or weaken an exact stop before a final.
        if(possibleStop!=null && session!=holdOwner)ReleaseStopHold();
        if(StrongHold && Now-holdStarted>=StopDeadlineMs){AbortUnresolved(possibleStop!,"late callback");return;} if(!final && StrongHold){
            // A second stop while an older final is decoding must not inherit its permission to resume.
            if(StopWords(words))holdRevision++;
            return;
        }
        if(!final && mode==2 && session!=null && StopWords(words)){
            string prefix=Actions.CommandText(words).ToLowerInvariant();
            if(prefix is not ("stop" or "cancel"))prefix="";
            if(possibleStop!=null && prefix=="")return;
            ReleaseStopHold();
            holdOwner=session;stopPrefix=prefix;holdStarted=Now;
            _=ExpireStopHold(possibleStop=new(TaskCreationOptions.RunContinuationsAsynchronously));
            return;
        }
        // Pending input waits while a correction is still being spoken or decoded.
        bool repairing=mode==2 && session!=null && (SpokenRepair.Interrupts(words) || HeardRequest.Refuses(words));
        if(!StrongHold && !repairing && !string.IsNullOrWhiteSpace(words))ReleaseStopHold();
        if(repairing && possibleStop==null){
            holdOwner=session;stopPrefix="";holdStarted=Now;
            _=ExpireStopHold(possibleStop=new(TaskCreationOptions.RunContinuationsAsynchronously));
        }
        if(StrongHold && final && string.IsNullOrWhiteSpace(words))return;
        bool verifySpeaker=SpeakerFilter.Enabled;
        // Anyone may refuse. Whatever else was said is still checked against the profile.
        if(final && mode==4 && verifySpeaker && Refuses(words)){Refused();if(OnlyRefuses(words))return;}
        // Keep refinements ordered even without a voice profile during an active task.
        if(!check && voice.Language=="en" && !StopWords(words) &&
           (verifySpeaker || final && (speakerPending!=0 || mode==2 && session!=null))){
            if(!final){
                if(mode==3 && words.Split(' ').Length>=2)_=HearOverSpeech(words,samples,token);
                if(standby || mode==4 || session!=null)return;
                if(heard.Length==0)spokenPoint=SpokenPoint();
                heard=words;if(!BarShowsWords)Caption("Checking voice…");return;
            }
            QueueSpeakerFinal(words,samples,token,verifySpeaker,repairing);
            return;
        }
        if(final)matching++;
        HandleWords(words,final,samples,token);
    }
    // A whole sentence that names what to stop, and it is not the task. "Stop" alone, "stop it"
    // and anything about the task or work still end everything.
    static bool StopsSound(string key)=>Regex.IsMatch(key,@"^(?:please )?(?:stop|cancel) (?:(?:the|my|this|that) )?(?:music|song|track|playlist|podcast|playback|radio|timer|alarm|stopwatch)(?: please)?$");
    void QueueSpeakerFinal(string words,float[] samples,CancellationToken token,bool verifySpeaker,bool repairing){
        // Own the draft and pointing context at arrival, before any asynchronous check.
        if(speakerPending>=MostReading){
            DropDraft();spokenPoint=null;heard="";
            // The words left out may have been the "no" to a waiting question. A later "yes" can't be the answer to it.
            if(AnswerExpected){if(heardOpen!=null)ClearCard();DropWindowsQuestion();}
            if(StrongHold){AbortUnresolved(possibleStop!,"overflow");return;}
            if(repairing){
                TakeBackSpeech();
                if(Live)State(1,"Listening");
                Caption("Task stopped. I was too far behind to read the correction.");return;
            }
            ReleaseStopHold();NotHeard(HearReason.ComputerBusy,words);return;
        }
        // A partial arriving during verification belongs to the next endpoint.
        heard="";
        var prepared=SpeechDraft.Take(ref draft);
        var point=spokenPoint??SpokenPoint();spokenPoint=null;
        var held=StrongHold?possibleStop:null;
        speakerPending++;
        var currentTask=mode==2?session:null;
        speakerTail=CheckSpeaker(speakerTail,words,samples,token,speechEpoch,prepared,point,++matching,verifySpeaker,currentTask,held,holdRevision);
        // The next partial and the 1.8 s preview timer may release possibleStop.
        // A final correction still owns the dispatch barrier until its ordered check retires.
        if(currentTask!=null && currentTask==session && !standby &&
           (repairing || string.IsNullOrWhiteSpace(words) && samples.Length is >=4800 and <=64000))
            checkingEndpoint=speakerTail;
    }
    static bool CanResumeAfterPrefix(string key,string prefix){
        if(key=="resume")return true;
        // Agreement alone does not distinguish a task command from a description.
        // Accept only simple noun subjects with a descriptive predicate.
        if(!key.StartsWith(prefix+" ",StringComparison.Ordinal))return false;
        if(Regex.IsMatch(key.Substring(prefix.Length),@"\b(?:task|job|work|action|operation|request|now|then|please|open|click|run|launch|canceling|stop|cancel)\b"))return false;
        return Regex.IsMatch(key,@"^(?:stop|cancel) (?!the |my |your |this |that |it )(?:[a-z]+ ){1,3}(?:is|are|was|were|means?|looks?|sounds?) [a-z]+(?: [a-z]+){0,7}$");
    }
    Task speakerTail=Task.CompletedTask;
    int speakerPending;
    const int MostReading=12; // Sentences whose careful reading waits. A busy PC only delays them.
    async Task CheckSpeaker(Task prior,string words,float[] samples,CancellationToken token,int epoch,
        SpeechDraft? prepared,Desktop.Pointing? point,int ticket,bool verifySpeaker,CancellationTokenSource? owner,TaskCompletionSource? held,long revision){
        var questionAtArrival=heardOpen;
        try{
            await prior; // A canceled follower must not report the queue drained ahead of its predecessor.
            if(!StillOwned(owner,epoch,token) && !Outlived(ref owner,epoch,token,words,ticket))return;
            bool ok=!verifySpeaker || await Task.Run(()=>SpeakerFilter.Allow(samples),token);
            if(!StillOwned(owner,epoch,token) && !Outlived(ref owner,epoch,token,words,ticket))return;
            Flow(ticket,ok?"speaker accepted":"speaker rejected");
            if(!ok){if(!standby && session==null && ticket==matching && heard.Length==0)Caption(SpeakerFilter.Waiting);return;}
            if(held!=null){
                if(revision!=holdRevision || possibleStop!=held || session!=owner || owner==null || owner.IsCancellationRequested)return;
                if(IsEcho(words) || samples.Length<4800)return;
                string result=await (prepared?.Text??Refine(samples,token)).WaitAsync(token);
                if(token.IsCancellationRequested || epoch!=speechEpoch || session!=owner ||
                   owner.IsCancellationRequested || possibleStop!=held || revision!=holdRevision)return;
                if(Now-holdStarted>=StopDeadlineMs || string.IsNullOrWhiteSpace(result) || IsEcho(result))return;
                if(StopWords(result) || RepairKind(result)==stopPrefix){
                    Cancel(this,new());return;
                }
                string key=LivePlanner.Key(result);
                if(key!=LivePlanner.Key(words))return;
                bool sound=StopsSound(key);
                if(!sound && !CanResumeAfterPrefix(key,stopPrefix))return;
                // A confirmed benign correction is evidence to resume, not another queued task.
                ReleaseStopHold();
                if(mode==2){State(2,"Acting");Caption("Continuing");}
                if(!sound)return;
                // Both recognizers heard a request about music or a timer, so it waits its turn like any other.
                held=null;
            }
             // A short spoken interruption can be absent from the streaming transcript.
            // Only accept a complete local stop/cancel, never infer a new action here.
            if(owner!=null && mode==2 && !standby && string.IsNullOrWhiteSpace(words)){
                if(samples.Length is <4800 or >64000 || possibleStop!=null)return;
                var recovered=await (prepared?.Text??Refine(samples,token)).WaitAsync(TimeSpan.FromSeconds(8),token); // A busy PC reads slowly, and a late stop still helps.
                if(StillOwned(owner,epoch,token) && mode==2 && session==owner && possibleStop==null &&
                   !IsEcho(recovered) && StopRequest.Is(recovered))Cancel(this,new());
                else if(StillOwned(owner,epoch,token) && mode==2 && session==owner && possibleStop==null && !IsMine(recovered,samples) &&
                   recovered.Contains(' ') && !SmallTalk(recovered)){
                    if(!await ReadOnceCounts(recovered,samples,token) || !StillOwned(owner,epoch,token) || session!=owner || possibleStop!=null)return;
                    // Its own number, so a spoken yes over another app's sound still needs a click.
                    int once=++phrase;StampTurn(once,samples);if(ForMe(recovered,samples)){Flow(once,"read once");SubmitOnce(recovered,point,once);}else Flow(once,"not meant for me");
                }
                return;
            }
            if(!standby && mode==3 && session!=null && !IsEcho(words))EndTurn();
            if(StaleApproval(questionAtArrival,words)){Flow(ticket,"stale queued confirmation");return;}
            Task completion=Task.CompletedTask;
            var nextPartial=new SpeechPartial(heard,draft);var nextPoint=spokenPoint;
            draft=SpeechDraft.Take(ref prepared);spokenPoint=point;
            try{
                HandleWords(words,true,samples,token,t=>completion=t,owner);
            }finally{
                bool sameSession=!token.IsCancellationRequested && epoch==speechEpoch;
                nextPartial.Restore(ref heard,ref draft,sameSession);
                if(sameSession)spokenPoint=nextPoint;
            }
            await completion;
        }catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex){
            Flow(ticket,"speaker pipeline "+ex.GetType().Name);
            if(StillOwned(owner,epoch,token))NotHeard(HearReason.CheckFailed,words);
        }finally{
            if(held!=null && possibleStop==held && revision==holdRevision)AbortUnresolved(held,"unverified final");
            speakerPending--;
            prepared?.Dispose();
        }
    }
    void HandleWords(string words,bool final,float[] samples,CancellationToken token,Action<Task>? track=null,CancellationTokenSource? owner=null)
    {
        if(token.IsCancellationRequested)return;
        if(final)BindCalm(samples);
        // A prefix can still become a noun or discussion. Only mute speech on barge-in.
        if(!final && StopWords(words) && mode!=3)return;
        if(standby){
            if(!final)return;
            var sleeping=Actions.CommandText(words).ToLowerInvariant();
            if(StopWords(sleeping)){StopSaid(sleeping);return;}
            if(Wake(sleeping))Park(false);
            else if(samples.Length>4800 && session==null)_=CheckWake(Refine(samples,token),++phrase,token);
            return;
        }
        if(final && AnswersSecondLook(words,samples,token))return;
        if(mode==4 && final && reviewCode!=0 && samples.Length>=4800 &&
           Regex.IsMatch(words,@"(?i)^(?:please )?(?:confirm|approve)\b")){
            if(!TrustsVoice(samples,SpeakerFilter.Enabled)){CodeHint.Text=ClickHint;return;}
            _=CheckReview(words,Refine(samples,token),reviewCode,token);return;
        }
        if(ReviewWords(words,final))return;
        if(final && SleepMic(Actions.CommandText(words).ToLowerInvariant())){Park(true);return;}
        if(final && Steering.MicrophoneOff(Actions.CommandText(words))){if(!MuteMic(true))Cancel(this,new());return;}
        if(final && string.IsNullOrWhiteSpace(words)){
            // Live words of an earlier sound that turned out to be nobody's request may still be up.
            if(samples.Length>0)heard="";
            if(samples.Length>0 && mode!=3 && session==null)_=RecoverMissed(Refine(samples,token),++phrase,token,samples,spokenPoint??SpokenPoint());
            return;
        }
        string cmd=Actions.CommandText(words).ToLowerInvariant();
        // "Yeah" while the question is still read aloud is its answer.
        if(session!=null && !(AnswerExpected && WindowsControl.YesNo(cmd)==true) && Regex.IsMatch(cmd,@"^(?:yeah|okay|ok|mhm|mm hmm|uh huh|thanks|thank you|all right|got it|keep going then)$")){
            if(final){heard="";DropDraft();}return;
        }
        if(mode==2 && session!=null && cmd is ("pause task" or "pause the task" or "hold the task" or "pause work")){
            if(final){pausedTask??=new(TaskCreationOptions.RunContinuationsAsynchronously);Caption("Paused · say resume");State(2,"Paused");heard="";DropDraft();}return;
        }
        if(pausedTask!=null && cmd is ("resume" or "resume task" or "continue" or "keep going")){
            if(final){moment.Renew();pausedTask.TrySetResult();pausedTask=null;Caption("Resuming");heard="";DropDraft();}return;
        }
        bool pauseRequest=Regex.IsMatch(cmd,@"^(?:(?:no|actually)[, ]+)?(?:wait|hold on|stop talking|quiet|be quiet|pause|that's wrong|wrong one)$");
        // "Wrong one" right after a press says what was wrong. It isn't only a pause.
        bool fixesPress=false;if(pauseRequest && final && mode!=2)FixesPress(words,ref fixesPress);
        if(pauseRequest && !fixesPress && (cmd!="pause" || mode==3 && !Desktop.Name(previous).Contains("YouTube",StringComparison.OrdinalIgnoreCase)) && final){
            TakeBackSpeech();State(1,"Listening");earlyDone="";phrase++;Caption("Listening…");return;
        }
        if((final?IsMine(words,samples):IsEcho(words)) && !Intent.MicCheck(words) && !StopWords(words) && !Regex.IsMatch(words,@"(?i)^(?:hey )?(?:drew )?orbit\b")){if(final){Flow(phrase,"echo skipped");EchoNote(words,phrase);heard="";phrase++;predictions.Reset();DropDraft();}return;}
        if(!final && mode==3 && Regex.IsMatch(cmd,@"^(?:stop|quiet|wait|hold on)$")){
            CutReply();DropReplyAsk();EndTurn();State(1,"Listening");Caption("Listening…");return;
        }
        if(final && StopWords(cmd)){
            // Already stopped by the first sound of the same word.
            if(JustStopped)return;
            if(session==null && pendingTurns.Count==0 && speakerPending==0 && CancelsBox(cmd)){heard="";int own=++phrase;StampTurn(own,samples);NotePhrase(own,samples);SubmitSpeech("click cancel",null,own);return;}
            StopSaid(cmd);return;
        }
        if(mode==4){
            if(Regex.IsMatch(cmd,@"^(?:yes|allow|continue|confirm|approve|ok|okay|go ahead|do it)$")){
                if(final && CodeHint.Text.Length>0)Caption(CodeHint.Text); // Heard, but it isn't enough here. The card says what is.
                return;
            }
            if(!final)return;
            if(OnlyRefuses(words)){Refused();return;}
            // Other talk must not close a question that only a click can answer. A refusal does.
            if(!TrustsVoice(samples,SpeakerFilter.Enabled)){if(Refuses(words))Refused();return;}
            EndTurn();State(1,"Listening");
        }
        if(heard.Length==0 && !final && Now-issuedAt<700 && lastLive==words)return;
        if(!final && mode==3 && session!=null && (words.Split(' ').Length>=2 || cmd is "no" or "actually" or "wrong") && !IsEcho(words))
        {
            EndTurn();
            Home("Listening…",MicOn);
            State(1,"Live mic");
        }
        if(!check && track==null && (heard.Length==0 || !VisualMemory.Reference(heard) && VisualMemory.Reference(words)))
            spokenPoint=SpokenPoint();
        // A TV or a video must not wake the AI model all day. With Godview's name in it, a sentence is for Godview.
        if(!final && (AssistantAddress.SaysName(words) || !OtherSound.Within(1500) && !FarVoice(samples)))ExpectRequest();
        if(!check && heard.Length==0 && !final)ObserveControls(Desktop.TargetOrSeen(previous));
        if(!check && !final && !JobListening){KeepEarlyAnswer(words);ObserveScreen(words);}
        heard=words;seenAt=Now;
        var screen=ScreenWords(AppKnowledge.SpeechName(words),final);
        if(session==null && screen!=null && !ScreenHides(words))
        {
            if(!BarShowsWords)Caption(screen);
            if(!mini)
            {
                if(ThreadPane.Visibility!=Visibility.Visible)Thread("Listening live",screen);
                else {Question.Text="Listening live"; Answer.Text=screen;Answer.ScrollToEnd();}
            }
        }
        if(!final)
        {
            if(JobListening)return; // Not a request, so nothing is opened or prepared from it.
            ThinkLive(words,samples,token);
            ConsiderEarly(words,token);
            if(numberBoard!=null || NumberRequest(cmd) || !check && VideoGoal.Read(words,Desktop.Name(previous).Contains("YouTube",StringComparison.OrdinalIgnoreCase))!=null)return;
            Predict(words,token);
            return;
        }
        heard="";int id=++phrase;StampTurn(id,samples);NotePhrase(id,samples);
        var reference=spokenPoint;spokenPoint=null;
        var completion=FinalizeWords(words,samples,id,token,reference,speechEpoch,owner);track?.Invoke(completion);
    }
    // The live reader missed this sound completely. The careful reader has the whole sentence, so its words count.
    async Task RecoverMissed(Task<string> decode,int id,CancellationToken token,float[]? samples=null,Desktop.Pointing? point=null)
    {
        int epoch=speechEpoch;var questionAtDecode=heardOpen;
        string text=await decode;
        if(!StillOwned(null,epoch,token) || id!=phrase || heard!="" || session!=null || IsMine(text,samples))return;
        if(StopWords(text) || StillOpen.Stopped(text)){if(!JustStopped)StopSaid(text);return;}
        if(Intent.MicCheck(text)){Run(text,conversationOnly:true,fromMic:true);return;}
        if(samples==null)return;
        if(string.IsNullOrWhiteSpace(text)){
            // A cough or a door has no words. Say so only for something as long as speech.
            string unsure=Voiced(samples)>=9600?await FirstReading(samples,token):"";
            if(StillOwned(null,epoch,token) && id==phrase && heard=="" && session==null && !SmallTalk(unsure))HalfHeard(HearReason.NoWords,unsure,samples);
            return;
        }
        StampTurn(id,samples);
        if(StaleApproval(questionAtDecode,text)){Flow(id,"stale decoded confirmation");return;}
        // A question waits for an answer. "No" always counts, a yes only from the person's own place in the room.
        if(AnswerExpected)text=SpokenYes.Answer(text);
        if(AnswerExpected && WindowsControl.YesNo(text) is {} answer && (!answer || KnowsVoice && !FarVoice(samples) && !OtherSoundDuring(samples))){SubmitOnce(text,point,id);return;}
        if(HarmlessOpen && OneReaderYes(text,samples,point,id))return;
        if(SmallTalk(text)){if(OneReaderYes(text,samples,point,id))return;Flow(id,"noise ignored");return;}
        if(!await ReadOnceCounts(text,samples,token)){
            // A risky question needs two readers. The yes is not lost: the card says that it was half heard.
            if(StillOwned(null,epoch,token) && id==phrase && session==null && OneReaderYes(text,samples,point,id))return;
            if(StillOwned(null,epoch,token) && id==phrase && heard=="" && session==null)HalfHeard(HearReason.NoWords,text,samples);
            return;
        }
        if(!StillOwned(null,epoch,token) || id!=phrase || heard!="" || session!=null)return;
        Flow(id,"read once");
        if(!ForMe(text,samples)){Flow(id,"not meant for me");return;}
        SubmitOnce(text,point,id);
        LearnLevel(text,samples);
    }
    internal static bool StraySpeech(string live,string decoded){
        string a=VideoGoal.Clean(live),b=VideoGoal.Clean(decoded);
        if(Regex.IsMatch(b,@"^(?:uh|um|erm|hmm|mm|ah|oh|the|a|and|i|you|to|it|ro|so|with|of|like|yeah yeah yeah)$"))return true;
        if(a==b || StopWords(decoded) || Intent.MicCheck(decoded))return false;
        if(b.Length==0)return true;
        var terms=a.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var other=b.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(terms.Length>2 || other.Length>2 || terms.Intersect(other).Any())return false;
        return !SameSound(string.Concat(terms),string.Concat(other));
    }
    // Words that only one reader caught count when they are a short request in the person's usual loudness and no
    // other app plays sound. Everything else needs the small Whisper reader to agree. A TV is most often half heard.
    async Task<bool> ReadOnceCounts(string text,float[] samples,CancellationToken token){
        string said=VideoGoal.Clean(text);bool request=ShortRequest(said);
        // One or two words that ask for nothing are most often a voice from somewhere else.
        if(!request && said.Split(' ').Length<=2 && !AnswerExpected)return false;
        if(SaidAgain(text,samples))return true;
        // From far away, only a sentence that names GODVIEW gets a second look. Never an answer, and never into a running task.
        if(FarVoice(samples) && (session!=null || AnswerExpected || !AssistantAddress.SaysName(text)))return false;
        return request && KnowsVoice && !FarVoice(samples) && (!OtherSoundDuring(samples) || NearVoice.StoodOut(samples)) || await Witness(samples,text,token);
    }
    // The live reader often misspells a short request ("Mewe" for "Mute"), and changes its mind with every small
    // shift in timing. A clear request in the full reading then counts, in the person's usual loudness.
    async Task<bool> StrayCounts(string live,string full,float[] samples,CancellationToken token){
        if(FarVoice(samples))return false;
        // No request that it knows, such as "sign me in". Two of three readers that agree are enough, as they are for any other words.
        if(!ShortRequest(VideoGoal.Clean(full)))return (full.Trim().Contains(' ') || Regex.IsMatch(full,@"(?i)^\W*(?:hello|hey)\W*$")) && !SmallTalk(full) && !NeedsCompleteSpeech(full) && await Witness(samples,full,token);
        if(KnowsVoice && (!OtherSoundDuring(samples) || NearVoice.StoodOut(samples)))return true;
        return !NeedsCompleteSpeech(full) && await Witness(samples,full,token);
    }
    static bool ShortRequest(string text)=>Regex.IsMatch(text,@"^(?:(?:un)?mute|(?:un)?pause|resume|continue|play|stop|cancel|back|next|previous|forward|skip|undo|redo|copy|paste|cut|save|refresh|reload|screenshot|scroll|enter|escape|(?:open|launch|start|close|quit|minimi[sz]e|maximi[sz]e|restore|scroll|click|press|type|search|find|show|hide|play|pause|resume|skip|switch|next|previous|zoom|volume|select|copy|paste|save|read|delete|remove|snap|lock|undo|redo|refresh|reload|mute|unmute|exit) [a-z0-9]{2,}|(?:go|move|turn|scroll) (?:back|home|forward|up|down|left|right|on|off)|new (?:tab|window|folder|note|file|document)|take (?:a )?screenshot)$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    // "You tube" live and "Open YouTube" afterwards are one request. Spaces and a lost first word don't matter.
    // "Minimise crown" and "Minimize Chrome" are one request too: most letters agree.
    static bool SameSound(string live,string decoded){
        int shorter=Math.Min(live.Length,decoded.Length),longer=Math.Max(live.Length,decoded.Length);
        if(shorter>=4 && (decoded.Contains(live,StringComparison.Ordinal) || live.Contains(decoded,StringComparison.Ordinal)))return true;
        if(shorter<6 || live[0]!=decoded[0])return false;
        var row=new int[decoded.Length+1];
        for(int j=0;j<row.Length;j++)row[j]=j;
        for(int i=1;i<=live.Length;i++){
            int corner=row[0];row[0]=i;
            for(int j=1;j<row.Length;j++){
                int next=Math.Min(Math.Min(row[j],row[j-1])+1,corner+(live[i-1]==decoded[j-1]?0:1));
                corner=row[j];row[j]=next;
            }
        }
        return row[^1]*5<=longer*2;
    }
    // Compare complete utterances. Never strip prefixes, objects, negation or clause boundaries.
    static string RepairKind(string text)=>text.Trim().TrimEnd('.', '!', ',').TrimEnd().ToLowerInvariant() switch {
        "the stop"=>"stop",
        "cancelled" or "canceled"=>"cancel",
        _=>""
    };
    // A pause preview can predate the word that changes the user's intent.
    // For close/delete actions compare the two complete endpoint readings.
    static bool NeedsCompleteSpeech(string text)=>PhraseGuard.Lasting(text) || Regex.IsMatch(text,
        @"\b(?:close|delete|remove|erase|discard|uninstall)\b|\bempty\s+(?:the\s+)?(?:trash|recycle bin)\b",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    // True when a close or delete request was not read the same way twice.
    internal static bool UnconfirmedAction(string words,string streaming,string decoded)=>
        NeedsCompleteSpeech(words) && !StopWords(decoded) && !HeardRequest.Same(streaming,decoded) && !HeardRequest.SameButHesitation(streaming,decoded) && !HeardRequest.SameButOneLetter(streaming,decoded) && !HeardRequest.SameClose(words,streaming,decoded);
    static bool ConflictingPolarity(string first,string final){
        const string negative=@"(?i)\b(?:never|not|don(?:['’]|\s+)?t|do\s+n['’]?t|without|avoid)\b";
        const string action=@"(?i)\b(?:"+GuardedAction+@"|volume|louder|quieter)\b";
        return Regex.IsMatch(first,negative) && !Regex.IsMatch(final,negative) && Regex.IsMatch(final,action);
    }
    // A generic, earlier "open this" cannot erase a later title, qualification
    // or correction. Keep the streaming fallback only for a near-identical
    // spelling correction, never an unrelated object or a missing clause.
    internal static string ChooseSpeech(string first,string final){
        if(Intent.IsDiscussion(final) || StopWords(final))return final;
        if(Intent.IsDiscussion(first))return first;
        if(!Desktop.AtPointer(first) && !KnownAction(first))return final;
        if(Desktop.AtPointer(final) || KnownAction(final) ||
           Regex.IsMatch(final,@"(?i)\b(don[’']?t|never|cancel|stop|actually|wrong|sorry|and|then|except|instead|wait|no|not|without|avoid|unless|but|hold|skip)\b"))
            return final;
        string[] a=LivePlanner.Key(Actions.CommandText(first)).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        string[] b=LivePlanner.Key(Actions.CommandText(final)).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(a.Length<2 || a.Length!=b.Length || a[0]!=b[0])return final;
        int differences=0;
        for(int i=1;i<a.Length;i++){
            if(a[i]==b[i])continue;
            if(++differences>1 || Math.Min(a[i].Length,b[i].Length)<3 ||
               !a[i].All(char.IsLetter) || !b[i].All(char.IsLetter))return final;
            var x=a[i];var y=b[i];
            if(x.Length>y.Length)(x,y)=(y,x);
            int j=0;
            while(j<x.Length && x[j]==y[j])j++;
            if(y.Length-x.Length>1 || !x.AsSpan(j+(x.Length==y.Length?1:0)).SequenceEqual(y.AsSpan(j+1)))return final;
        }
        return differences==1?first:final;
    }
    // Only compare independently parsed selectors, not the literal spellings of
    // numbers. In particular, 1.4M and "one point four million" must agree.
    internal static string? SelectionConflict(string streaming,string decoded){
        if(LivePlanner.Key(streaming)==LivePlanner.Key(decoded) || StopWords(decoded))return null;
        if(Regex.IsMatch(streaming,@"(?i)\b(?:mute|unmute|silence|turn|volume|audio|sound|music|song|speakers?|headphones?|video|movie|playback|louder|louden|quiet|soft|quieter|softer|loud|crank|keep)\b") &&
           Intent.AudioDirection(streaming) is {} initialAudio &&
           Intent.AudioDirection(decoded) is {} finalAudio && initialAudio!=finalAudio)
            return "I heard different audio adjustments. Which one did you mean?";
        if(SoundRequest.Disagree(streaming,decoded))
            return "I heard two volume levels. Which one did you mean?";
        if(Desktop.ScrollRequest(streaming) is {} direction && Desktop.ScrollRequest(decoded) is {} otherDirection &&
           direction!=otherDirection)return "I heard two directions. Should I scroll up or down?";
        if(Regex.IsMatch(decoded,@"(?i):|\b(?:minute|second)s?\b")){
            int earlier=Desktop.RequestedLength(streaming);
            int later=Desktop.RequestedLength(decoded);
            if(earlier>0 && later>0 && earlier!=later)
                return "I heard two video lengths. Which duration did you mean?";
        }
        if(!Regex.IsMatch(decoded,@"(?i)\b(video|clip|one|thumbnail|link|article|result)s?\b"))return null;
        var first=Desktop.PageIntent(streaming);
        var second=Desktop.PageIntent(decoded);
        if(first==null || second==null || first.Operation!=second.Operation || first.Kind!=second.Kind)return null;
        if(first.Detail?.Channel is {Length:>0} channel && second.Detail?.Channel is {Length:>0} otherChannel && channel!=otherChannel)
            return "I heard two channel names. Which one did you mean?";
        if(first.Detail?.Views is {} a && second.Detail?.Views is {} b && a!=b)
            return "I heard two view counts. Which one did you mean?";
        if(first.Detail?.Age is {Length:>0} age && second.Detail?.Age is {Length:>0} nextAge && age!=nextAge)
            return "I heard two upload dates. How long ago was it posted?";
        if(first.Index!=0 && second.Index!=0 && first.Index!=second.Index)
            return "I heard two positions. Which one did you mean?";
        return null;
    }
    // ReplayedFinal already rejects a repeated delivery of the same audio.
    // A distinct endpoint can intentionally repeat a scroll. Require both
    // recognizers to agree, and never infer repeats from partial text or echo.
    internal static bool SuppressRepeat(string prior,string current,long elapsed,string streaming,string decoded,
        bool distinctAudio,bool outputActive){
        if(elapsed>=2200 || LivePlanner.Key(prior)!=LivePlanner.Key(current))return false;
        if(elapsed<350 || !distinctAudio || outputActive)return true;
        var scroll=Desktop.ScrollRequest(current);
        return scroll==null || Desktop.ScrollRequest(streaming)!=scroll || Desktop.ScrollRequest(decoded)!=scroll;
    }
    static bool Plainly(string text)=>KnownAction(text) || ShortRequest(VideoGoal.Clean(text));
    async Task FinalizeWords(string words,float[] samples,int id,CancellationToken token,Desktop.Pointing? reference,int epoch,CancellationTokenSource? owner=null,Func<Task<string>>? readFull=null)
    {
        try
        {
            var questionAtDecode=heardOpen;
            string streaming=words,decoded="";
            bool ownRequest=false,misheardAsk=false;
            if(samples.Length>=4800)
            {
                if(NeedsCompleteSpeech(streaming))DropDraft();
                var precomputed=SpeechDraft.Take(ref draft);
                if(precomputed==null)EndPauseRead(); // Nobody uses it any more, and the whole sentence must not wait for it.
                string refined;
                try{refined=await ConfirmTranscript(precomputed?.Text,readFull??(()=>Refine(samples,token)),token,
                    precomputed==null || precomputed.Matches(LivePlanner.Key(streaming))?null:early=>!NeedsCompleteSpeech(early) && SpeechDraft.Covers(early,streaming));}
                finally{precomputed?.Release();}
                if(!StillOwned(owner,epoch,token) && !Outlived(ref owner,epoch,token,refined,id))return;
                if(voice.Language=="en"){
                    refined=HeardRequest.Chrome(refined);
                    if(owner==null && readFull==null && NearVoice.StoodOut(samples)){refined=HeardRequest.AfterName(refined);streaming=words=HeardRequest.AfterName(streaming);}
                }
                // A video behind the person leaves sounds too soft to be words in front of the first one. The reader may still make
                // some: "really open Chrome". Without them it reads again, when this is no request that GODVIEW knows.
                if(owner==null && readFull==null && voice.Language=="en" && !AnswerExpected && NearVoice.StoodOut(samples) && !Plainly(refined) && NearVoice.Closer(samples) is {} closer){
                    string again=HeardRequest.AfterName(await Refine(closer,token));
                    if(!StillOwned(owner,epoch,token))return;
                    if((Plainly(again) && !Regex.IsMatch(again,@"[.?!]\s+\p{L}") || HeardRequest.OnlyInFront(refined,again) || HeardRequest.OnlyBehind(refined,again) && StillOpen.Wait(again)==0) && !HeardRequest.LosesNo(refined+" "+streaming,again+" "+again) && !HeardRequest.LosesSense(refined,streaming,again)){Flow(id,"read again without what was in front");refined=again;streaming=words=HeardRequest.WithoutFront(streaming,again);}
                    // Neither is a request that it knows, but the live words are, and they sound nearly the same: "new talent" for "new tab".
                    else if(Plainly(streaming) && !NeedsCompleteSpeech(streaming) && Math.Max(CloseName.Alike(streaming,refined),CloseName.Alike(streaming,again))>=.6 &&
                        !HeardRequest.LosesNo(refined,streaming) && !HeardRequest.LosesSense(refined,streaming,streaming)){Flow(id,"live words kept, both readings are no request");refined=streaming;}
                }
                // Somebody else talked on right after the request, much softer. The request alone is read again.
                if(owner==null && readFull==null && voice.Language=="en" && !AnswerExpected && Beside.Louder(samples) is {} part){
                    var front=samples[part.From..part.To];string alone=await Refine(front,token);
                    if(!StillOwned(owner,epoch,token))return;
                    if(Beside.Own(streaming,refined,alone,part.Far) is {} live){Flow(id,"softer voice left out");NearVoice.Follow(samples,front);samples=front;refined=alone;streaming=words=live;}
                }
                // Both readings get the same help with names, so a near miss in one doesn't look like a disagreement.
                var names=Apps.SpokenNames();
                string named=CloseName.Fix(streaming,names);
                refined=CloseName.Broken(refined,streaming,named,names)?named:CloseName.Command(CloseName.Fix(refined,names),streaming);streaming=words=named;
                refined=HeardRequest.VolumeUp(HeardRequest.WithLostNo(streaming,refined),streaming);
                // Both readings must point the same way before a garbled beginning is taken for "open" and an app.
                var here=Apps.HereNames();string meant=CloseName.Meant(refined,named,here,Apps.OpensFreely);
                if(meant!=refined){Flow(id,"name by its sound");refined=streaming=words=meant;}
                else if(refined.Length==0)streaming=words=CloseName.Guess(named,here,Apps.OpensFreely);
                // The whole request by its sound: "minimites chrome", "close window settings". What closes something is asked first.
                if(owner==null && voice.Language=="en" && !AnswerExpected && !StopWords(streaming) && !StopWords(refined) && Mishearing.Possible(refined,streaming)){
                    string full=refined,live=streaming;
                    var near=await Task.Run(()=>Mishearing.Read(full,live,Desktop.OpenAppNames(),here.Where(Apps.OpensFreely).ToArray(),Intent.Sites.Keys,names),token);
                    if(!StillOwned(owner,epoch,token))return;
                    if(near!=null){Flow(id,"request by its sound");refined=streaming=words=near.Request;misheardAsk=near.Risky && !near.Exact;}
                }
                decoded=refined;
                if(!AnswerExpected && !StopWords(streaming) && HeardRequest.OnlyAPart(streaming,refined)){
                    predictions.Reset();Flow(id,"part of a sentence held");NotHeard(HearReason.ReadingsDiffer,refined);return;
                }
                if(string.IsNullOrWhiteSpace(refined) && (owner==null || !EndsWork(streaming) && !NeedsCompleteSpeech(streaming))){
                    if(LostNo(streaming,"yes",id))return; // Only a no in the live reading.
                    if(owner==null && !decodeFailed && HarmlessOpen && OneReaderYes(streaming,samples,reference,id))return;
                    if(owner!=null && SpokenRepair.Interrupts(streaming)){
                        TakeBackSpeech();if(Live)State(1,"Listening");
                        Flow(id,"half-heard correction");Caption("Stopped");return;
                    }
                    Flow(id,"full transcript empty");predictions.Reset();
                    if(decodeFailed){if(id==phrase && heard=="")Caption(NoSpeech);return;}
                    // "Mute" and "close this" are read a third time, and any doubt there empties the result.
                    // The live reading is a second witness. Two that agree are enough.
                    string first=CloseName.Guess(CloseName.Fix(await FirstReading(samples,token),names),here,Apps.OpensFreely);
                    if(!StillOwned(owner,epoch,token))return;
                    bool alike=ShortRequest(VideoGoal.Clean(first)) && !NeedsCompleteSpeech(first) && CloseName.Alike(streaming,first)>=.5;
                    if(!alike && !HeardRequest.Same(streaming,first) && !(Plainly(first) && !NeedsCompleteSpeech(first) && !FarVoice(samples) && await Witness(samples,first,token))){
                        if(owner==null && StillOwned(owner,epoch,token) && OneReaderYes(streaming,samples,reference,id))return;
                        if(id==phrase && heard=="" && !SmallTalk(streaming))NotHeard(HearReason.ReadingsDiffer,first.Length>0?first:streaming);
                        return;
                    }
                    decoded=refined=first;
                }
                if(!string.IsNullOrWhiteSpace(refined) && IsMine(refined,samples) && !Intent.MicCheck(refined)){Flow(id,"offline echo rejected");EchoNote(refined,id);return;}
                if(refined.Length>0 && LostNo(streaming,refined,id))return; // A no in either reading.
                if(heardOpen is {} pending && !StopWords(refined) && !StopWords(streaming)){
                    if(StaleApproval(questionAtDecode,streaming) || StaleApproval(questionAtDecode,refined)){
                        Flow(id,"stale decoded confirmation");return;
                    }
                    // The quick reading was another request. The question stays, and is shown again. Any other
                    // difference is only a word that the quick reader missed, and the careful reading decides.
                    if(Approves(pending,refined) && !Approves(pending,streaming) && (KnownAction(streaming) || Regex.IsMatch(streaming,@"(?i)\b(?:no+|nope|nah|not|never|don['’]?t|do n['’]?t|wait|hold on|cancel)\b"))){
                        predictions.Reset();Caption(HeardRequest.Question(pending.Words));
                        Flow(id,"confirmation disagreement");return;
                    }
                    // Only the quick reading was a yes. The careful one is a request of its own, which closes the question.
                    // One or two unrelated words are most often the yes itself, misheard. Then the question stays for the next yes.
                    if(Approves(pending,streaming) && !Approves(pending,refined) && !StraySpeech(streaming,refined)){heardOpen=null;ClearCard();ownRequest=true;}
                }
                if(owner==null && StraySpeech(streaming,refined) && !SameYes(streaming,refined) && !await StrayCounts(streaming,refined,samples,token)){
                    if(!StillOwned(owner,epoch,token))return;
                    if(!KnownAction(refined) && OneReaderYes(streaming,samples,reference,id) || !KnownAction(streaming) && OneReaderYes(refined,samples,reference,id))return;
                    Flow(id,"unconfirmed speech skipped");predictions.Reset();
                    // Say what was heard, so nobody has to wonder whether it listened.
                    if(id==phrase && heard=="" && session==null && VideoGoal.Clean(refined).Length>3)HalfHeard(HearReason.ReadingsDiffer,refined,samples);
                    return;
                }
                if(!StillOwned(owner,epoch,token))return;
                if(!string.IsNullOrWhiteSpace(refined) && !IsMine(refined,samples)){
                    if(TakenBack(words,streaming,refined,id))return;
                    if(ConflictingPolarity(words,refined)){
                        HoldNegatedSpeech(streaming,true);
                        Flow(id,"negation disagreement");AskHeard(refined,reference,id);return;
                    }
                    // The live reading is a rough draft. A number, name or direction in the full one is used as it is.
                    if(SelectionConflict(streaming,decoded)!=null){predictions.Reset();Flow(id,"target from full transcript");}
                    words=ownRequest?decoded:ChooseSpeech(streaming,decoded);
                    Flow(id,words==decoded?"full transcript selected":"streaming transcript retained");
                }
            }
            else DropDraft();
            Flow(id,"refined characters="+words.Length);
            if(!StillOwned(owner,epoch,token) || (IsMine(words,samples) && !Intent.MicCheck(words)))return;
            var repair=RepairKind(decoded);
            if(owner!=null && repair=="" && !StopWords(words) &&
               await RetryInterruption(streaming,decoded,samples,owner,epoch,token))return;
            if(!StillOwned(owner,epoch,token))return;
            if(owner!=null && repair!="" && !IsEcho(decoded)){
                // No reinterpretation against a replacement task, even if its mic token is shared.
                if(session!=owner || owner.IsCancellationRequested || mode!=2)return;
                if(RepairKind(streaming)==repair){
                    Flow(id,"verified isolated interruption");Cancel(this,new());return;
                }
                // A short disagreement is not authority to discard the current task.
                if(!string.IsNullOrWhiteSpace(streaming) && Regex.IsMatch(streaming,@"(?i)^\s*[a-z]+(?: +[a-z]+)?[.!]?\s*$")
                   && !Regex.IsMatch(streaming,@"(?i)\b(no|not|never|avoid|keep|continue|resume)\b")){
                    pausedTask??=new(TaskCreationOptions.RunContinuationsAsynchronously);
                    var hold=pausedTask;
                    Caption("Paused · say stop or resume");State(2,"Paused");
                    // Use only a distinct local pass, on short audio with the default English decoder.
                    if(voice.WhisperModel=="default" && voice.Language=="en" && samples.Length<=48000){
                        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token,owner.Token);
                        limit.CancelAfter(1500);
                        try{
                            var confirmation=await voice.Whisper(samples,limit.Token).WaitAsync(limit.Token);
                            if(!limit.IsCancellationRequested && epoch==speechEpoch && session==owner &&
                               pausedTask==hold && mode==2 && !IsEcho(confirmation) &&
                               confirmation.Trim().TrimEnd('.', '!').Equals(repair,StringComparison.OrdinalIgnoreCase)){
                                Flow(id,"local decoder confirmed interruption");Cancel(this,new());
                            }
                        }catch(Exception ex){Flow(id,"interruption still paused "+ex.GetType().Name);}
                    }
                    return;
                }
                // A longer utterance reduced to an ambiguous fragment cannot justify a command.
                NotHeard(HearReason.ReadingsDiffer,decoded);return;
            }
            if(StopWords(words) || StillOpen.Stopped(words)){
                if(JustStopped)return;
                // Another request that is still being read or waits in line has to end first. This sentence itself counts as one.
                if(session==null && pendingTurns.Count==0 && speakerPending<=1 && CancelsBox(words))SubmitSpeech("click cancel",reference,id);else StopSaid(words);
                return;
            }
            if(AnswerExpected)words=SpokenYes.Answer(words);
            if(TakenBack(words,streaming,decoded,id) || SettleYes(ref words,id) || AnswerHeard(words,id))return;
            if(settledYes!=id && !ForMe(words,samples)){
                // A risky question over sound: the words were heard, and the button is what counts.
                if(clickTurns.Contains(id) && AnswersOpen(words)){KeepAsking();AskOnCard(ClickYes);}
                predictions.Reset();Flow(id,"not meant for me");return;}
            if(HeardRequest.Refuses(words) || NeedsCompleteSpeech(words) && HeardRequest.Negative(words)){
                HoldNegatedSpeech(words,true,streaming);
                predictions.Reset();Flow(id,"negative instruction held");Caption("Okay, I did nothing.");return;
            }
            if(misheardAsk || UnconfirmedAction(words,streaming,decoded)){AskHeard(words,reference,id);return;}
            if(SleepMic(Actions.CommandText(words).ToLowerInvariant())){Park(true);return;}
            if(Steering.MicrophoneOff(Actions.CommandText(words))){if(!MuteMic(true))Cancel(this,new());return;}
            if(!Waited(samples) && SuppressRepeat(lastLive,words,Now-issuedAt,streaming,decoded,
                token.CanBeCanceled && samples.Length>=4800 && !check,voice.RecentOutput || mode==3)){
                Flow(id,"repeat suppressed");return;
            }
            words=AppKnowledge.SpeechName(words);
            SubmitSpeech(words,reference,id);
            LearnLevel(words,samples);
            if(!StrongHold)ReleaseStopHold();
        }catch(Exception)when(token.IsCancellationRequested){}
        catch{if(id==phrase && StillOwned(owner,epoch,token)){predictions.Reset();NotHeard(HearReason.NoWords,words);}}
    }
}




