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
    // Only the owning dispatcher starts or retires a load. A caller cancelling
    // its wait must neither cancel the shared native load nor poison the next try.
    Task<Streaming>? recognizer;
    readonly SemaphoreSlim streamLock=new(1);
    static Task<Streaming> StartRecognizer(ref Task<Streaming>? load,Func<Streaming> create){
        if(load==null || load.IsFaulted || load.IsCanceled)load=Task.Run(create);
        return load;
    }
    void RetireRecognizer(){
        var load=recognizer;
        recognizer=null;
        if(load==null)return;
        _=Task.Run(async ()=>{
            try{
                var engine=await load.ConfigureAwait(false);
                await streamLock.WaitAsync().ConfigureAwait(false);
                try{engine.Dispose();}finally{streamLock.Release();}
            }catch(Exception ex){Flow(0,"recognizer shutdown "+ex.GetType().Name);}
        });
    }
    long captureAttempt;
    readonly SemaphoreSlim decodeLock=new(1);
    CancellationTokenSource? live;
    bool Live=>live!=null;
    string recent="",heard="",echo="",earlyDone="",lastLive="";
    long echoEnd,quietUntil,seenAt,issuedAt,frameAt;
    int phrase;
    bool snapping;
    IntPtr frameTarget;
    readonly VisualMemory moments=new();
    Desktop.Pointing? spokenPoint;
    Point dragOrigin;
    bool moving,pressed;
    static long Now=>Environment.TickCount64;
    void TaskAction(string action)
    {
        if(action=="--quit"){Close();return;}
        if(modal)return;
        if(action=="--talk"){
            if(standby){Park(false);return;}
            if(!Live){if(!IsVisible)Show();CloseOptions();BeginLive();}
            return;
        }
        if(action=="--hide"){Dismiss(this,new());return;}
        if(action=="--stop"){Cancel(this,new());return;}
        if(action=="--settings")
        {
            Reveal(false);
            if(!Options.IsVisible)Settings(this,new());
        }
    }
    void CreateTasks()
    {
        var menu=Pill.ContextMenu=new System.Windows.Controls.ContextMenu();
        var list=new JumpList{ShowRecentCategory=false,ShowFrequentCategory=false};
        foreach(var (cmd,title) in new[]{("--talk","Talk to Godview"),("--hide","Stop and hide Godview"),("--stop","Stop Godview"),("--settings","Settings…"),("--quit","Quit Godview")})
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
    // Keep implicit references local and answer-only. An explicit action still
    // follows the normal intent, confirmation and target checks.
    static bool QuestionAboutHere(string q)=>Regex.IsMatch(q,
        @"(?ix)\b(?:
            (?:what|where|which|how|why)\b.{0,72}\b(?:here|on\s+this\s+one|in\s+front\s+of\s+me|i(?:'m|\s+am)\s+seeing) |
            (?:explain|help\s+me\s+with|walk\s+me\s+through|make\s+sense\s+of)\s+(?:what\s+i(?:'m|\s+am)\s+seeing|this\s+part|what(?:'s|\s+is)\s+happening\s+here)
        )\b");
    async Task<string> Understand(string q,IntPtr target,int request,SpeechTurn spoken,CancellationToken token,Desktop.Pointing? point,int traceId=0,Intent? resolved=null)
    {
        bool auto=Navigate.IsChecked==true;
        bool visual=Regex.IsMatch(q,@"(?i)\b(what (?:do|can) you see|what(?: is|[’']s) (?:this|that|on (?:my |the )?(?:screen|display|monitor))|can you (?:see|read) (?:it|this|that|my screen))\b") && !Regex.IsMatch(q,@"(?i)\b(click|press|open|type|switch|scroll)\b");
        bool here=Live && !standby && brain.Online==null && QuestionAboutHere(q);
        if(request==0 && resolved==null && !visual && !here && AnswerDirectly(q)){
            predictions.Reset();
            token.ThrowIfCancellationRequested();
            Flow(traceId,"direct conversation");
            return await brain.Ask(q,null,s=>{if(!token.IsCancellationRequested){Answer.Text=s;Caption(s);spoken.Push(s);}},token);
        }
        var intent=request==1 || visual || (here && AnswerDirectly(q)) || (Live && VisualMemory.AskAboutPoint(q) && !Intent.IsDiscussion(q)) || Desktop.DisplayQuestion(q)?new Intent("see"):
            !Intent.IsDiscussion(q) && Regex.IsMatch(Actions.CommandText(q),@"(?i)^(type|insert|dictate)\s")?new Intent("control"):resolved??await RouteSpoken(q,target,token);
        token.ThrowIfCancellationRequested();
        Flow(traceId,"intent "+intent.Kind+" / "+brain.ActiveModel);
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
                    launchMessage+=await Desktop.PositionLaunch(intent.Kind switch{"search"=>"Google","youtube"=>"YouTube",_=>intent.Value},q,token,RequireReadyToDispatch,beforeLaunch);
                return launchMessage;
            case "art":
                return await MakeImage(q,intent.Value,token);
            case "navigation":
                if(!auto)await Review(q,intent.Value+" in "+Desktop.Name(target)+"?","Continue",token);
                State(2,"Navigating");
                await Task.Run(()=>Desktop.Navigate(target,intent.Value,token),token);
                return "Done.";
            case "view":
                Attach(2);
                return await Operate(q,target,token,intent.Value);
            case "control":
                if(!Live && !auto)await Review(q,"Inspect the active window locally and plan the next step?","Use Control",token);
                Attach(2);
                return await Operate(q,target,token);
        }
        string? picture=null;
        if(intent.Kind=="see" || Live && intent.Kind=="chat" && (ChatNeedsWindow(q) || here && brain.Online==null) && (brain.Online==null || brain.OnlineVision) && Desktop.Viewable(target))
        {
            if(!Live && request!=1 && Navigate.IsChecked!=true)await Review(q,"Use a local snapshot of “"+Desktop.Name(target)+"”?","Read window",token);
            if(intent.Kind=="see")Thread(q,"Reading the window…");
            if(Live && point!=null && VisualMemory.AskAboutPoint(q) && !Desktop.DisplayQuestion(q) && !Desktop.AllViews(q))
                return await AskAtPoint(q,target,point,spoken,token,true);
            var snapshot=Live?moments.Near(target,Now,Now):null;
            if(snapshot!=null && Desktop.Current(snapshot)){
                picture=snapshot.Image;
                // Never wait for a slow accessibility provider on the speech path.
                if(brain.Online==null && liveControls is {} scene && scene.Labels.IsCompletedSuccessfully &&
                    scene.Frame.SameWindow(snapshot) && ReferenceEquals(scene.Frame.Image,picture) &&
                    CurrentControls(scene,target) && scene.Labels.Result is {Length:>0} labels){
                    token.ThrowIfCancellationRequested();
                    return await brain.AskWithControls(q,labels,picture,
                        s=>{if(!token.IsCancellationRequested){Answer.Text=s;Caption(s);spoken.Push(s);}},token);
                }
            }
            if(picture==null){
                try{picture=await Task.Run(()=>Operator.Capture(target),token).WaitAsync(TimeSpan.FromSeconds(4),token);}
                catch(Exception)when(intent.Kind=="chat" && !token.IsCancellationRequested){}
            }
        }
        if(here && picture!=null)return await brain.AskLocalWindow(q,picture,
            s=>{if(!token.IsCancellationRequested){Answer.Text=s;Caption(s);spoken.Push(s);}},token);
        return await brain.Ask(q,picture,s=>{if(!token.IsCancellationRequested){Answer.Text=s;Caption(s);spoken.Push(s);}},token);
    }
    async Task<string> AskAtPoint(string q,IntPtr target,Desktop.Pointing? point,SpeechTurn spoken,CancellationToken token,bool describe=false){
        const string missed="I missed the view at your pointer. Please point again and ask.";
        var provider=brain.Online;
        if(provider!=null && !brain.OnlineVision)return "Window sharing is off for this provider.";
        if(!Live || standby || point==null || point.Window!=target)return missed;
        var frame=moments.PointFrame(point,Now,provider!=null,brain.OnlineVision);
        if(frame==null || !Desktop.Current(frame))return missed;
        var marked=await Task.Run(()=>Desktop.PointerView(frame,point,provider==null),token)
            .ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.ForceYielding);
        token.ThrowIfCancellationRequested();
        string details="";
        if(describe && provider==null && Now-frame.At<=350 && moments.Retains(frame,point,Now) && Desktop.Current(frame))
            details=await Task.Run(()=>Symbols.Describe(point.Cursor,target),token).WaitAsync(TimeSpan.FromSeconds(2),token);
        token.ThrowIfCancellationRequested();
        if(!Live || standby || !ReferenceEquals(provider,brain.Online) || provider!=null && !brain.OnlineVision ||
            !moments.Retains(frame,point,Now) || !Desktop.Current(frame))return missed;
        Thread(q,provider==null?"Reading the marked window locally…":"Sharing the marked window with "+provider.Model+"…");
        return await brain.AskPointer(q,marked.Hint+details,marked.Image,
            s=>{if(!token.IsCancellationRequested){Answer.Text=s;Caption(s);spoken.Push(s);}},token,provider==null);
    }
    // Begin speaking a stable first sentence while the rest of the reply
    // is still streaming. Keep one playback device and one audio buffer.
    sealed class SpeechTurn(Popup popup,CancellationToken token)
    {
        readonly System.Threading.Channels.Channel<string> chunks=System.Threading.Channels.Channel.CreateUnbounded<string>();
        Task? playback;
        int sent;
        public bool Active=>playback!=null;
        internal static int Boundary(string text)
        {
            var m=Voice.SentenceBreaks.Match(text);
            int stop=m.Success?m.Index+m.Length:0;
            if(stop is >0 and <=140)return stop;
            if(text.Length>=68){
                var pause=Regex.Match(text,@"^.{28,90}?(?:[,;:]\s+|[，；、،])");
                if(pause.Success)return pause.Length;
            }
            if(text.Length>=140){
                int space=text.LastIndexOf(' ',129,70);
                if(space>=0)return space+1;
                // Long unpunctuated CJK answers need not wait for the entire reply.
                for(int i=128;i>=60;i--){
                    if(text[i] is >= '\u4e00' and <= '\u9fff' or >= '\u3040' and <= '\u30ff' &&
                       char.GetUnicodeCategory(text[i+1]) is not (System.Globalization.UnicodeCategory.NonSpacingMark or System.Globalization.UnicodeCategory.SpacingCombiningMark))
                        return i+1;
                }
            }
            return stop;
        }
        public void Push(string text)
        {
            if(token.IsCancellationRequested || popup.Speak.IsChecked!=true || text.Length<=sent || text.Contains('\u0060'))return;
            while(sent<text.Length){
                var next=text[sent..];
                int n=Boundary(next);
                if(n==0)return;
                string part=next[..n].Trim();
                sent+=n;
                if(part.Length==0)continue;
                popup.echo=text;popup.echoEnd=Now+1450;
                if(playback==null)
                {
                    popup.State(3,"Speaking");popup.FollowWords(part);
                    playback=popup.voice.SpeakAsync(part,v=>{if(!token.IsCancellationRequested)popup.Orb.Input=popup.SmallOrb.Input=v;},token,chunks.Reader);
                }
                else chunks.Writer.TryWrite(part);
            }
        }
        public async Task Finish(string text)
        {
            if(playback==null)return;
            Push(text);
            popup.echo=text;
            if(!token.IsCancellationRequested && popup.Speak.IsChecked==true && sent<text.Length)
                chunks.Writer.TryWrite(text[sent..].Trim());
            chunks.Writer.TryComplete();
            try{await playback;}finally{if(popup.echo==text)popup.echoEnd=Now+1200;}
        }
    }
    static bool Sensitive(string q)=>Regex.IsMatch(q,@"(?i)@|\b(password|secret|token|credit card|social security|bank|pin code|address|phone number|private|medical)\b|\d{6,}");
    void RefreshPill()
    {
        if(PillTitle==null)return;
        CaptureLabel.Visibility=VisibleIf(Live);
        PillTitle.Text=mode switch{1=>"Listening",2=>Status.Text,3=>"Speaking",4=>"Review",_=>Live?"Listening":"Godview"};
        PillMic.Content=Live||mode!=0?"\uE71A":"\uE720";
        PillMic.Background=Brush(Live?"#E9FAFC":"#77E6F6");
        PillMic.ToolTip=Live?"Stop live voice · Esc":mode!=0?"Stop":"Talk · "+combo;
        if(brain.Online!=null && mode is 0 or 1)PillTitle.Text+=" · "+(brain.CloudNotice??brain.Online.Provider);
        PillDot.Fill=Brush(Live?"#5FF5CF":mode==2?"#FFBD7A":"#77DFFA");
        if(standby){PillTitle.Text="Standby";Status.Text="Mic on · screen paused";PillDot.Fill=Brush("#F9BB71");}
        else if(Live){
            Status.Text=pausedTask!=null?"Mic on · Paused":mode switch{2=>Orb.Acting?"Mic on · Acting":"Mic on · Thinking",3=>"Mic on · Speaking",4=>"Mic on · Review",_=>"Listening · "+voice.Language.ToUpperInvariant()};
            var engine=recognizer is {IsCompletedSuccessfully:true} ready?ready.Result:null;
            var health=engine?.Health;
            string state=health?.State(Now)??"Starting mic";
            string detail=health?.Details(engine!.Dropped)??"Waiting for the first microphone packet";
            if(mode is 0 or 1 && state!="Listening" && pausedTask==null){
                Status.Text=state;
                PillTitle.Text=state+(brain.Online!=null?" · "+(brain.CloudNotice??brain.Online.Provider):"");
                PillDot.Fill=Brush("#FFBD7A");
            }
            Status.ToolTip=detail+"\n"+CaptureLabel.Text+" · "+Desktop.FrameStatus+"\n"+ObservationStatus();
            PillMic.ToolTip="End live voice · Esc\n"+detail;
            Dot.Fill=Brush("#65FAD1");
        }else if(mode==0)Status.Text="Mic off";
        if(!Live)Status.ToolTip="Tap the microphone to talk. Reading and acting do not turn it on.";
        CaptionPill.Visibility=VisibleIf(mini && (!Live || floatingWords==null || mode==4) && (heard!="" || mode!=0 || Now<quietUntil));
    }
    void Caption(string text)
    {
        FollowWords(text);
        PillText.Text=text.Length>98?"…"+text[^96..]:text;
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
    void ExpandClick(object s,MouseButtonEventArgs e){SetMini(false);Input.Focus();}
    void EndLive()
    {
        ResetTurns();Desktop.DropPanels();HideGuide();floatingWords?.Dispose();floatingWords=null;
        var prior=live;live=null;prior?.Cancel();ClearVideo();liveControls=null;standby=false;ClearNumbers();
        predictions.Reset();DropDraft();
        CaptureLabel.Text="";See.ToolTip="Read the active window on your next question";
        heard=earlyDone=lastLive="";phrase++;
        InvalidateView(0);spokenPoint=null;echo="";echoEnd=0;quietUntil=0;
    }
    async void BeginLive()
    {
        if(Live)return;
        _=Prepare();
        int selection=attach;
        StopSession(keepPlayback:true);Attach(selection);
        using var mic=new CancellationTokenSource();
        live=mic;
        var token=mic.Token;
        cancelKey=RegisterHotKey(handle,2,0x4000,27);
        Home("Listening…","Live mic and all displays · Esc stops");
        State(1,"Live mic");
        Caption("Live mic and all displays  ·  Esc stops");
        try
        {
            var load=StartRecognizer(ref recognizer,static ()=>new Streaming{Completion=Completion});
            var engine=await load.WaitAsync(token);
            token.ThrowIfCancellationRequested();
            CaptureLive();
            if(!check)_=ObservePanels(token);
            await streamLock.WaitAsync(token);
            try
            {
                for(int attempt=0;!token.IsCancellationRequested;attempt++){
                    using var connection=CancellationTokenSource.CreateLinkedTokenSource(token);
                    var input=captureInput=connection.Token;
                    long attemptId=Interlocked.Increment(ref captureAttempt);
                    bool CurrentAttempt()=>!input.IsCancellationRequested && Volatile.Read(ref captureAttempt)==attemptId;
                    try{
                        await Task.Run(async ()=>{
                            try{
                                await engine.Listen(voice,(words,final,samples)=>{
                                    var stamp=StampDelivery();
                                    if(CurrentAttempt())_=Dispatcher.InvokeAsync(()=>{if(CurrentAttempt())DeliverWords(stamp,words,final,samples,input);});
                                },v=>{
                                    if(CurrentAttempt() && mode!=3)Orb.Input=SmallOrb.Input=v;
                                },input,samples=>{
                                    var stamp=StampDelivery();
                                    if(CurrentAttempt())_=Dispatcher.InvokeAsync(()=>{if(CurrentAttempt() && AcceptDelivery(stamp,input))EarlyDecode(samples,input);});
                                }).ConfigureAwait(false);
                            }finally{
                                Interlocked.CompareExchange(ref captureAttempt,attemptId+1,attemptId);
                                // Revoke work already dispatched to speaker, review and recognition
                                // checks before their continuations can enter a replacement stream.
                                await connection.CancelAsync().ConfigureAwait(false);
                            }
                        },token);
                        break;
                    }catch(Exception ex)when(!token.IsCancellationRequested && attempt<2 && ex is IOException or NAudio.MmException){
                        if(!PrepareReconnect())return;
                        await Task.Delay(360,token);
                    }finally{if(captureInput==input)captureInput=default;}
                }
            }
            finally{streamLock.Release();}
        }
        catch(Exception)when(token.IsCancellationRequested){}
        catch(Exception ex)
        {
            if(live!=mic)return;
            StopSession();SetMini(false);Thread("Voice unavailable",ex.Message+" Check the microphone in Settings → Audio devices.");
        }
        finally{if(live==mic)StopSession();}
    }
    bool PrepareReconnect(){
        if(StrongHold && session==holdOwner){
            AbortUnresolved(possibleStop!,"microphone disconnected");
            return false;
        }
        ResetTurns();predictions.Reset();DropDraft();
        heard=earlyDone="";spokenPoint=null;phrase++;
        Caption("Reconnecting microphone…");
        return true;
    }
    async Task ObservePanels(CancellationToken token){
        try{while(!token.IsCancellationRequested){
            if(!standby && live?.Token==token)Desktop.SamplePanels(token);
            await Task.Delay(1000/Math.Clamp(Desktop.FrameRate,5,10),token);
        }}catch(OperationCanceledException){}
    }
    async void CaptureLive()
    {
        RefreshPill();
        CheckNumbers();
        var prior=latestView;
        await RefreshFrame(Desktop.Target,(h,ct)=>Task.Run(()=>Desktop.CaptureMoment(h,previous:prior,live:true),ct),TimeSpan.FromSeconds(3));
    }
    int viewRevision;
    void InvalidateView(IntPtr target){
        // Returning to the same HWND cannot restore the prior speech context.
        predictions.Reset();
        routeView?.Cancel();
        viewRevision++;ClearObservation();moments.Clear();frameTarget=target;frameAt=0;
    }
    async Task RefreshFrame(Func<IntPtr,IntPtr> target,Func<IntPtr,CancellationToken,Task<Desktop.Snapshot>> capture,TimeSpan timeout)
    {
        if(live==null || standby)return;
        if(mode==4 || numberBoard!=null){
            if(frameTarget!=0)InvalidateView(0);
            return;
        }
        var source=live;
        moments.Prune(Now);
        void ShowCapture(string status){
            CaptureLabel.Text=status;
            See.ToolTip="Read the next window without acting · "+status;
        }
        if(latestView is {} oldFrame && Now-oldFrame.At>=2000){
            ClearObservation();
            ShowCapture("Reading…");
        }
        var h=target(previous);
        if(h!=frameTarget){
            InvalidateView(h);
            ShowCapture(h==0?"No window":"Reading…");
        }
        if(h==0){ShowCapture("No window");return;}
        previous=h;
        if(snapping || Now-frameAt<170)return;
        int revision=viewRevision;
        bool CurrentView()=>live==source && !source.IsCancellationRequested && !standby && mode!=4 &&
            numberBoard==null && revision==viewRevision && target(previous)==h;
        snapping=true;
        Task<Desktop.Snapshot>? worker=null;
        try{
            worker=capture(h,source.Token);
            var frame=await worker.WaitAsync(timeout,source.Token);
            if(!CurrentView())return;
            if(frame.Window!=h || Now-frame.At is <0 or >=2000){
                ClearObservation();moments.Clear();ShowCapture("No image");return;
            }
            var observed=moments.Push(frame);frameAt=observed.At;ObserveView(observed);
            ShowCapture("All · "+Desktop.DisplayLabel(h));
        }catch{
            if(CurrentView()){ClearObservation();moments.Clear();frameAt=Now;ShowCapture("No image");}
        }finally{
            // A timed-out wait does not terminate native capture. Keep the slot until it exits.
            if(worker!=null)await ((Task)worker).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
            snapping=false;
        }
    }
    CancellationTokenSource? draftCancel;
    Task<string>? draft;
    string? draftHypothesis;
    void DropDraft(){
        var c=draftCancel;draftCancel=null;draft=null;draftHypothesis=null;
        if(c!=null){c.Cancel();c.Dispose();}
    }
    void EarlyDecode(float[]? samples,CancellationToken token)
    {
        if(token.IsCancellationRequested)return;
        DropDraft();
        if(voice.Language!="en" || SpeakerFilter.Enabled || standby || mode==4 || samples==null || heard=="" || earlyDone!="" || (session!=null && mode!=2) || IsEcho(heard))return;
        // A short preview can end before a negation or an audio target.
        if(Intent.MuteRequest(heard)!=null)return;
        draftCancel=CancellationTokenSource.CreateLinkedTokenSource(token);
        draftHypothesis=LivePlanner.Key(heard);
        draft=Refine(samples,draftCancel.Token,rejectBareAudio:true);
        if(session==null)_=PreviewTranscript(draft,phrase,draftCancel.Token);
    }
    async Task<string> Refine(float[] samples,CancellationToken token,Action? audioCandidate=null,bool rejectBareAudio=false)
    {
        try{
            await decodeLock.WaitAsync(token);
            try {return await Task.Run(()=>voice.Decode(samples,token,audioCandidate,rejectBareAudio),token);}
            finally{decodeLock.Release();}
        }catch(OperationCanceledException)when(token.IsCancellationRequested){return "";}
        catch(Exception ex){Flow(phrase,"local decode failed "+ex.GetType().Name);return "";}
    }
    internal static async Task<string> ConfirmTranscript(Task<string>? preview,Func<Task<string>> full,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(preview!=null){
            string text=await preview.WaitAsync(token);
            if(!string.IsNullOrWhiteSpace(text) && Intent.MuteRequest(text)==null)return text;
        }
        token.ThrowIfCancellationRequested();
        return await full().WaitAsync(token);
    }
    bool IsEcho(string words)
    {
        if(echo.Length==0 || Now>echoEnd && mode!=3 && !voice.RecentOutput)return false;
        string[] tokens=Regex.Split(words.ToLowerInvariant(),@"\W+").Where(x=>x.Length>1).ToArray();
        if(tokens.Length==0)return true;
        // Shared words spread across an answer are not evidence that the
        // speaker played this interruption. Keep single-word echo suppression.
        if(mode==3 && tokens.Length>1 && PlaybackHush(Actions.CommandText(words).ToLowerInvariant())){
            static string Phrase(string s)=>" "+Regex.Replace(s.ToLowerInvariant(),@"\W+"," ").Trim()+" ";
            return Phrase(echo).Contains(Phrase(words),StringComparison.Ordinal);
        }
        var spoken=Regex.Split(echo.ToLowerInvariant(),@"\W+").ToHashSet();
        if(spoken.Contains("cancelled") || spoken.Contains("canceled")){
            spoken.Add("cancelled");spoken.Add("canceled");
        }
        if(Regex.IsMatch(words,@"(?i)\b(click|scroll|open|switch|type|go back|show me|launch|press)\b") && !echo.Contains(words,StringComparison.OrdinalIgnoreCase))return false;
        if(tokens.Length==1 && tokens[0] is "pause" or "resume" or "play" or "next" or "back")return false;
        return tokens.Count(t=>spoken.Contains(t))>tokens.Length*.72;
    }
    // A streaming stop can arrive twice, as a partial and then as its endpoint.
    // Only silence the speaking turn. Explicit session-ending words stay separate.
    long hushDeadline;
    static bool PlaybackHush(string cmd){
        if(cmd.EndsWith(" please",StringComparison.Ordinal))cmd=cmd[..^7].TrimEnd(' ',',');
        return cmd is "stop" or "stop it" or "stop talking" or "stop speaking"
        or "quiet" or "be quiet" or "wait" or "wait a second" or "wait a moment" or "wait a minute"
        or "hold on" or "hold up" or "hold on a second" or "hold on a moment" or "hang on" or "pause speaking" or "pause talking";
    }
    bool HushPlayback(string words,bool final){
        bool pending=hushDeadline!=0 && Now<=hushDeadline && session==null && mode==1;
        if(final || !pending)hushDeadline=0;
        if(!Live || standby || (!pending && (mode!=3 || session==null)))return false;
        string cmd=Actions.CommandText(words).ToLowerInvariant();
        if(!PlaybackHush(cmd))return false;
        if(pending)return true;
        if(IsEcho(words))return true;
        ResetTurns();predictions.Reset();EndTurn();State(1,"Listening");
        heard=earlyDone="";spokenPoint=null;phrase++;DropDraft();Caption("Listening…");
        if(!final)hushDeadline=Now+4000;
        return true;
    }

    static bool StopWords(string text)=>Regex.IsMatch(Actions.CommandText(text),@"(?i)^(?:stop(?: it| listening| talking| now| that)?|stob|stopper|cancel(?: that)?|never mind|nevermind|end (?:conversation|voice|session)|go to sleep|quiet|be quiet)$");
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
            if(HushPlayback(text,false))return;
            EndTurn();State(1,"Listening");Caption("Listening…");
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
    volatile Task? checkingBlank;
    void RequireReadyToDispatch(){
        if(checkingBlank is { IsCompleted:false } || Volatile.Read(ref possibleStop)!=null || Volatile.Read(ref pausedTask)!=null)
            throw new InvalidOperationException("I stopped before sending input while checking your interruption.");
    }
    async Task TaskCheckpoint(CancellationToken ct){
        ct.ThrowIfCancellationRequested();
        while(pausedTask!=null || possibleStop!=null || checkingBlank is { IsCompleted:false }){
            if(checkingBlank is { IsCompleted:false } pending){
                await pending.WaitAsync(TimeSpan.FromSeconds(3),ct);
                ct.ThrowIfCancellationRequested();
                continue;
            }
            if(possibleStop!=null && holdOwner!=session){ReleaseStopHold();continue;}
            var gate=pausedTask??possibleStop!;
            await gate.Task.WaitAsync(ct);
            if(gate==pausedTask && gate.Task.IsCompleted)pausedTask=null;
        }
        ct.ThrowIfCancellationRequested();
    }
    int speechEpoch,typedId;
    readonly Queue<string> turnLog=new();
    internal void Flow(int id,string stage){
        lock(turnLog){while(turnLog.Count>=256)turnLog.Dequeue();turnLog.Enqueue($"{Environment.TickCount64}ms {id} {stage}");}
    }
    
    void ResetTurns(){hushDeadline=0;ReleaseStopHold();speechEpoch++;pendingTurns.Clear();}
    readonly Queue<(string words,Desktop.Pointing? point,long at,int id,Desktop.Snapshot? target)> pendingTurns=new();
    static bool WindowAction(string words)=>Desktop.AtPointer(words) || Desktop.ScrollRequest(words)!=null ||
        Desktop.ToolbarIntent(words)!=null ||
        Regex.IsMatch(words,@"(?i)\b(?:click|tap|press|paste|select|drag|scroll|type|close|reload|refresh|this tab|this window)\b");
    static bool WindowFollowUp(string words)=>WindowAction(words) ||
        (!Desktop.DisplayQuestion(words) && (ChatNeedsWindow(words) ||
        ChangeQuestion(Actions.CommandText(words).ToLowerInvariant())));
    static bool SameFollowUpTarget(Desktop.Snapshot? saved,Desktop.Snapshot? active)=>
        saved!=null && active!=null && saved.SameWindow(active) && active.At-saved.At is >=0 and <=15000;
    async Task FinishWithSpeech(CancellationTokenSource owner){
        if(session!=owner)return;
        // Preserve ownership only for finals already being verified. Partial speech
        // never holds completion. Explicit cancellation still revokes ownership.
        long deadline=Now+(voice.Language=="en"?3000:8000);
        while(session==owner && !owner.IsCancellationRequested && mode==2 && !speakerTail.IsCompleted){
            var tail=speakerTail;
            try{await tail.WaitAsync(TimeSpan.FromMilliseconds(Math.Max(1,deadline-Now)),owner.Token);}
            catch(OperationCanceledException){break;}
            catch(TimeoutException){if(session==owner){pendingTurns.Clear();Caption("Voice check timed out. Please repeat.");}break;}
            catch(Exception ex){Flow(phrase,"voice completion "+ex.GetType().Name);break;}
            if(tail==speakerTail)break;
        }
        if(session!=owner)return;
        EndTurn();ContinueSpeech();
    }
    void ContinueSpeech(){
        if(StrongHold && session==null){AbortUnresolved(possibleStop!,"task ended");return;}
        if(!Live || standby || session!=null || !pendingTurns.TryDequeue(out var next))return;
        if(Now-next.at>15000){pendingTurns.Clear();Caption("That request expired. Please repeat.");return;}
        if(ChangedChoice(next.words,next.target)){
            pendingTurns.Clear();predictions.Reset();
            Caption("The numbers changed. Please repeat the choice.");return;
        }
        bool bound=WindowFollowUp(next.words) || NumberedChoice(next.words);
        if(bound && !SameFollowUpTarget(next.target,Desktop.ForegroundIdentity())){
            pendingTurns.Clear();predictions.Reset();
            Caption("The active window changed. Please repeat the request in the intended window.");
            return;
        }
        Run(next.words,fromMic:true,point:next.point,turn:next.id,queuedTarget:bound?next.target:null);
    }
    async Task OtherLanguage(Task prior,float[] samples,CancellationToken token,int epoch,
        CancellationTokenSource? owner,string language,bool verify,Desktop.Pointing? point){
        long start=Now;
        var arrivalTarget=Desktop.ForegroundIdentity();
        bool sleeping=standby;
        bool Valid()=>StillOwned(owner,epoch,token) && voice.Language==language && standby==sleeping;
        try{
            await prior;
            if(!Valid())return;
            if(verify && !await Task.Run(()=>SpeakerFilter.Allow(samples),token)){
                if(Valid())Caption("Listening for your voice");
                return;
            }
            if(!Valid())return;
            var text=await Refine(samples,token);
            if(!Valid())return;
            Flow(phrase,$"local decode {language} {Now-start}ms");
            if(string.IsNullOrWhiteSpace(text)){Caption("No clear speech detected. Please repeat.");return;}
            if(IsEcho(text))return;
            string normalized=TaskLanguage.Normalize(text,language);
            if(owner==null && session!=null && mode==2 && (StopWords(normalized) || normalized is "pause task" or "resume task")){
                Caption("A new task started. Please repeat the interruption.");return;
            }
            var previousPoint=spokenPoint;
            spokenPoint=point;
            try{OnWords(normalized,true,Array.Empty<float>(),token,arrivalTarget);}
            finally{if(spokenPoint==point)spokenPoint=previousPoint;}
        }catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex){
            Flow(phrase,"language check "+ex.GetType().Name);
            if(Valid())Caption("I could not check that phrase. Please repeat.");
        }finally{speakerPending--;}
    }
    void OnWords(string words,bool final,float[] samples,CancellationToken token,Desktop.Snapshot? translatedTarget=null)
    {
        if(token.IsCancellationRequested)return;
        if(!CurrentStream(token) || (final && ReplayedFinal(samples,token)))return; Flow(phrase+1,final?"endpoint samples="+samples.Length:"interim characters="+words.Length);
        // Ignore isolated near matches while conversing. Keep fail-closed stops for work and approvals.
        if(!standby && mode is (1 or 3) && Actions.CommandText(words).ToLowerInvariant() is ("stob" or "stopper")){
            if(final){heard="";spokenPoint=null;hushDeadline=0;DropDraft();predictions.Reset();}
            return;
        }
        if(draft!=null && draftHypothesis!=null && draftHypothesis!=LivePlanner.Key(words)){
            DropDraft();
            Flow(phrase,"revised transcript discarded provisional decode");
        }
        if(!check && voice.Language!="en" && (!final || samples.Length>0)){
            if(final && samples.Length>0){
                if(speakerPending>=3){Caption("Speech is ahead of decoding. Please pause.");return;}
                if(session==null)Caption("Transcribing · "+voice.Language);
                speakerPending++;
                speakerTail=OtherLanguage(speakerTail,samples,token,speechEpoch,mode==2?session:null,voice.Language,SpeakerFilter.Enabled,standby?null:moments.RememberPoint(Desktop.PointNow()));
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
        if(!StrongHold && !string.IsNullOrWhiteSpace(words))ReleaseStopHold();
        if(StrongHold && final && string.IsNullOrWhiteSpace(words))return;
        bool verifySpeaker=SpeakerFilter.Enabled;
        // Keep refinements ordered even without a voice profile during an active task.
        if(!check && voice.Language=="en" && !StopWords(words) &&
           (verifySpeaker || final && (speakerPending!=0 || mode==2 && session!=null))){
            if(!final){
                if(mode==3 && words.Split(' ').Length>=2)_=HearOverSpeech(words,samples,token);
                if(standby || mode==4 || session!=null)return;
                if(heard.Length==0)spokenPoint=moments.RememberPoint(Desktop.PointNow());
                heard=words;Caption("Checking voice…");return;
            }
            // Own the draft and pointing context at arrival, before any asynchronous check.
            if(speakerPending>=4){
                DropDraft();spokenPoint=null;heard="";
                if(StrongHold){AbortUnresolved(possibleStop!,"overflow");return;} ReleaseStopHold();Caption("Voice queue full. Please repeat that request.");return;
            }
            var prepared=draft;var source=draftCancel;
            draft=null;draftCancel=null;
            var point=spokenPoint??moments.RememberPoint(Desktop.PointNow());spokenPoint=null;
            var held=StrongHold?possibleStop:null;
            speakerPending++;
            var currentTask=mode==2?session:null;
            speakerTail=CheckSpeaker(speakerTail,words,samples,token,speechEpoch,prepared,source,point,++matching,verifySpeaker,currentTask,held,holdRevision);
            if(currentTask!=null && currentTask==session && !standby && string.IsNullOrWhiteSpace(words) && samples.Length is >=4800 and <=64000)
                checkingBlank=speakerTail;
            return;
        }
        if(final)matching++;
        if(!HushPlayback(words,final)){
            // Translation already awaited recognition. A missing original target
            // must remain missing even if another window has since gained focus.
            var target=final && voice.Language=="en" && !check ? Desktop.ForegroundIdentity() : translatedTarget;
            HandleWords(words,final,samples,token,arrivalTarget:target);
        }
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
    async Task CheckSpeaker(Task prior,string words,float[] samples,CancellationToken token,int epoch,
        Task<string>? prepared,CancellationTokenSource? source,Desktop.Pointing? point,int ticket,bool verifySpeaker,CancellationTokenSource? owner,TaskCompletionSource? held,long revision){
        var arrival=session;
        var arrivalTarget=check?null:Desktop.ForegroundIdentity();
        try{
            await prior; // A canceled follower must not report the queue drained ahead of its predecessor.
            if(!StillOwned(owner,epoch,token))return;
            bool ok=!verifySpeaker || await Task.Run(()=>SpeakerFilter.Allow(samples),token);
            if(!StillOwned(owner,epoch,token))return;
            Flow(ticket,ok?"speaker accepted":"speaker rejected");
            if(ticket==matching)heard="";
            if(!ok){if(!standby && session==null && ticket==matching)Caption("Listening for your voice");return;}
            if(held!=null){
                if(revision!=holdRevision || possibleStop!=held || session!=owner || owner==null || owner.IsCancellationRequested)return;
                if(IsEcho(words) || samples.Length<4800)return;
                string result=await (prepared??Refine(samples,token)).WaitAsync(token);
                if(token.IsCancellationRequested || epoch!=speechEpoch || session!=owner ||
                   owner.IsCancellationRequested || possibleStop!=held || revision!=holdRevision)return;
                if(Now-holdStarted>=StopDeadlineMs || string.IsNullOrWhiteSpace(result) || IsEcho(result))return;
                if(StopWords(result) || RepairKind(result)==stopPrefix){
                    Cancel(this,new());return;
                }
                string key=LivePlanner.Key(result);
                if(key!=LivePlanner.Key(words) || !CanResumeAfterPrefix(key,stopPrefix))return;
                // A confirmed benign correction is evidence to resume, not another queued task.
                ReleaseStopHold();
                if(mode==2){State(2,"Acting");Caption("Continuing");}
                return;
            }
             // A short spoken interruption can be absent from the streaming transcript.
            // Only accept a complete local stop/cancel, never infer a new action here.
            if(owner!=null && mode==2 && !standby && string.IsNullOrWhiteSpace(words)){
                if(samples.Length is <4800 or >64000 || possibleStop!=null)return;
                var recovered=await (prepared??Refine(samples,token)).WaitAsync(TimeSpan.FromSeconds(2),token);
                if(StillOwned(owner,epoch,token) && mode==2 && session==owner && possibleStop==null &&
                   !IsEcho(recovered) && LivePlanner.Key(recovered) is "stop" or "cancel")Cancel(this,new());
                return;
            }
            // A verified endpoint must still see the speaking owner before generic interruption clears it.
            if(arrival!=session && PlaybackHush(Actions.CommandText(words).ToLowerInvariant()))return;
            if(HushPlayback(words,true))return;
            if(!standby && mode==3 && session!=null && !IsEcho(words))EndTurn();
            Task completion=Task.CompletedTask;
            var nextDraft=draft;var nextSource=draftCancel;var nextPoint=spokenPoint;
            draft=prepared;draftCancel=source;source=null;spokenPoint=point;
            try{
                HandleWords(words,true,samples,token,t=>completion=t,owner,arrivalTarget);
            }finally{
                DropDraft();
                if(token.IsCancellationRequested || epoch!=speechEpoch){
                    nextSource?.Cancel();nextSource?.Dispose();
                }else{draft=nextDraft;draftCancel=nextSource;spokenPoint=nextPoint;}
            }
            await completion;
        }catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex){
            Flow(ticket,"speaker pipeline "+ex.GetType().Name);
            if(StillOwned(owner,epoch,token))Caption("Voice check failed. Please repeat.");
        }finally{
            if(held!=null && possibleStop==held && revision==holdRevision)AbortUnresolved(held,"unverified final");
            speakerPending--;
            source?.Cancel();source?.Dispose();
        }
    }
    void HandleWords(string words,bool final,float[] samples,CancellationToken token,Action<Task>? track=null,CancellationTokenSource? owner=null,Desktop.Snapshot? arrivalTarget=null)
    {
        if(token.IsCancellationRequested)return;
        // A prefix can still become a noun or discussion. Only mute speech on barge-in.
        if(!final && StopWords(words) && mode!=3)return;
        if(standby){
            if(!final)return;
            var sleeping=Actions.CommandText(words).ToLowerInvariant();
            if(StopWords(sleeping)){Cancel(this,new());return;}
            if(Wake(sleeping))Park(false);
            else if(samples.Length>4800 && session==null)_=CheckWake(samples,++phrase,token);
            return;
        }
        if(mode==4 && final && reviewCode!=0 && samples.Length>=4800 &&
           Regex.IsMatch(words,@"(?i)^(?:please )?(?:confirm|approve)\b")){
            _=CheckReview(words,samples,reviewCode,token);return;
        }
        if(ReviewWords(words,final))return;
        if(final && SleepMic(Actions.CommandText(words).ToLowerInvariant())){Park(true);return;}
        if(final && string.IsNullOrWhiteSpace(words)){
            if(samples.Length>0 && mode!=3 && session==null && heard=="")_=RecoverMissed(samples,++phrase,token);
            return;
        }
        string cmd=Actions.CommandText(words).ToLowerInvariant();
        if(session!=null && Regex.IsMatch(cmd,@"^(?:yeah|okay|ok|mhm|mm hmm|uh huh|thanks|thank you|all right|got it|keep going then)$")){
            if(final){heard="";DropDraft();}return;
        }
        if(mode==2 && session!=null && cmd is ("pause task" or "pause the task" or "hold the task" or "pause work")){
            if(final){pausedTask??=new(TaskCreationOptions.RunContinuationsAsynchronously);Caption("Paused · say resume");State(2,"Paused");heard="";DropDraft();}return;
        }
        if(pausedTask!=null && cmd is ("resume" or "resume task" or "continue" or "keep going")){
            if(final){pausedTask.TrySetResult();pausedTask=null;Caption("Resuming");heard="";DropDraft();}return;
        }
        bool pauseRequest=Regex.IsMatch(cmd,@"^(?:(?:no|actually)[, ]+)?(?:wait|hold on|stop talking|quiet|be quiet|pause|that's wrong|wrong one)$");
        if(pauseRequest && (cmd!="pause" || mode==3 && !Desktop.Name(previous).Contains("YouTube",StringComparison.OrdinalIgnoreCase)) && final){
            ResetTurns();predictions.Reset();EndTurn();State(1,"Listening");heard="";earlyDone="";phrase++;DropDraft();Caption("Listening…");return;
        }
        if(IsEcho(words) && !Intent.MicCheck(words) && !StopWords(words) && !Regex.IsMatch(words,@"(?i)^(?:hey )?(?:drew )?orbit\b")){if(final){Flow(phrase,"echo skipped");heard="";phrase++;predictions.Reset();DropDraft();}return;}
        if(!final && mode==3 && Regex.IsMatch(cmd,@"^(?:stop|quiet|wait|hold on)$")){
            EndTurn();State(1,"Listening");Caption("Listening…");return;
        }
        if(final && StopWords(cmd)){Cancel(this,new());return;}
        if(mode==4){
            if(Regex.IsMatch(cmd,@"^(?:yes|allow|continue|confirm|approve|ok|okay|go ahead|do it)$"))return;
            if(final && Regex.IsMatch(cmd,@"^(?:no|hold on|wait|skip)$")){EndTurn();State(1,"Listening");Caption("Skipped");return;}
            if(!final)return;
            EndTurn();State(1,"Listening");
        }
        if(heard.Length==0 && !final && Now-issuedAt<700 && lastLive==words)return;
        if(!final && mode==3 && session!=null && (words.Split(' ').Length>=2 || cmd is "no" or "actually" or "wrong") && !IsEcho(words))
        {
            EndTurn();
            Home("Listening…","Live mic and all displays · Esc stops");
            State(1,"Live mic");
        }
        if(!check && track==null && !(final && voice.Language!="en" && samples.Length==0) &&
           (heard.Length==0 || !VisualMemory.Reference(heard) && VisualMemory.Reference(words)))
            spokenPoint=moments.RememberPoint(Desktop.PointNow());
        if(!check && heard.Length==0 && !final)ObserveControls(Desktop.Target(previous));
        heard=words;seenAt=Now;
        if(session==null)
        {
            Caption(AppKnowledge.SpeechName(words));
            if(!mini)
            {
                if(ThreadPane.Visibility!=Visibility.Visible)Thread("Listening live",AppKnowledge.SpeechName(words));
                else {Question.Text="Listening live"; Answer.Text=AppKnowledge.SpeechName(words);Answer.ScrollToEnd();}
            }
        }
        if(!final)
        {
            if(numberBoard!=null || NumberRequest(cmd) || !check && VideoGoal.Read(words,Desktop.Name(previous).Contains("YouTube",StringComparison.OrdinalIgnoreCase))!=null)return;
            Predict(words,token);
            return;
        }
        heard="";int id=++phrase;
        var reference=spokenPoint;spokenPoint=null;
        var completion=FinalizeWords(words,samples,id,token,reference,speechEpoch,owner,arrivalTarget);track?.Invoke(completion);
    }
    async Task RecoverMissed(float[] samples,int id,CancellationToken token)
    {
        string text=await Refine(samples,token);
        if(token.IsCancellationRequested || id!=phrase || heard!="" || session!=null || IsEcho(text))return;
        if(StopWords(text)){Cancel(this,new());return;}
        if(Intent.MicCheck(text)){Run(text,conversationOnly:true,fromMic:true);return;}
        Flow(id,"uncorroborated recovery ignored");
    }
    internal static bool StraySpeech(string live,string decoded){
        string a=VideoGoal.Clean(live),b=VideoGoal.Clean(decoded);
        if(Regex.IsMatch(b,@"^(?:uh|um|erm|hmm|mm|ah|oh|the|a|and|i|you|to|it|ro|so|with|of|like|yeah yeah yeah)$"))return true;
        if(a==b || StopWords(decoded) || Intent.MicCheck(decoded))return false;
        if(b.Length==0)return true;
        var terms=a.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var other=b.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return terms.Length<=2 && other.Length<=2 && !terms.Intersect(other).Any();
    }
    // Compare complete utterances. Never strip prefixes, objects, negation or clause boundaries.
    static string RepairKind(string text)=>text.Trim().TrimEnd('.', '!', ',').TrimEnd().ToLowerInvariant() switch {
        "the stop"=>"stop",
        "cancelled" or "canceled"=>"cancel",
        _=>""
    };
    static bool ConflictingPolarity(string first,string final){
        const string negative=@"(?i)\b(?:never|not|don['’ ]?t|do n['’]?t|without|avoid)\b";
        const string action=@"(?i)\b(?:open|launch|go|click|type|search|play|close|save|stop|cancel|send|post|delete|buy|press|move|run|install|download|share|select|change|turn|switch|copy|paste|rename)\b";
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
        if(CardDurationEvidence.HasDuration(streaming) || CardDurationEvidence.HasDuration(decoded)){
            int initial=Desktop.RequestedLength(streaming),final=Desktop.RequestedLength(decoded);
            if(initial!=final)return "I couldn’t confirm the video length. Please repeat the exact duration.";
        }
        if(SoundRequest.Disagree(streaming,decoded))
            return "I couldn’t confirm the volume change. Please repeat the direction or exact percentage.";
        if(ChoiceIndex(streaming) is int heardIndex && ChoiceIndex(decoded) is int decodedIndex && heardIndex!=decodedIndex)
            return "I heard two different numbers. Please repeat the number you want.";
        if(Desktop.ScrollRequest(streaming) is {} direction && Desktop.ScrollRequest(decoded) is {} otherDirection &&
           direction!=otherDirection)return "I heard two directions. Should I scroll up or down?";
        if(!Regex.IsMatch(decoded,@"(?i)\b(video|clip|one|thumbnail|link|article|result)s?\b"))return null;
        var first=Desktop.PageIntent(streaming);
        var second=Desktop.PageIntent(decoded);
        if(first==null || second==null || first.Operation!=second.Operation || first.Kind!=second.Kind)return null;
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
    internal static bool AudioConflict(string streaming,string decoded){
        if(StopWords(decoded))return false;
        string? first=Intent.MuteRequest(streaming),last=Intent.MuteRequest(decoded);
        return first!=last;
    }
    void HoldAudio(int id){
        predictions.Reset();
        Flow(id,"audio request not confirmed");
        if(id==phrase && heard=="")Caption("Audio unchanged. Say “please turn the sound off” or “please turn the sound back on”.");
    }
    async Task FinalizeWords(string words,float[] samples,int id,CancellationToken token,Desktop.Pointing? reference,int epoch,CancellationTokenSource? owner=null,Desktop.Snapshot? arrivalTarget=null)
    {
        try
        {
            string streaming=words,decoded="";
            if(samples.Length>=4800)
            {
                var source=draftCancel;
                var precomputed=draft;
                draftCancel=null;draft=null;
                string refined;
                bool audioCandidate=false;
                try{
                    refined=await ConfirmTranscript(precomputed,
                        ()=>Refine(samples,token,()=>audioCandidate=true,rejectBareAudio:Intent.MuteRequest(streaming)==null),token);
                }
                finally{source?.Dispose();}
                if(!StillOwned(owner,epoch,token))return;
                decoded=refined;
                if((audioCandidate && string.IsNullOrWhiteSpace(decoded)) || AudioConflict(streaming,decoded)){
                    HoldAudio(id);return;
                }
                if(string.IsNullOrWhiteSpace(refined) && owner==null){
                    Flow(id,"full transcript empty");predictions.Reset();
                    if(id==phrase && heard=="" && KnownAction(words))
                        Caption("I couldn’t verify the speech. Try again or type the request.");
                    return;
                }
                if(!string.IsNullOrWhiteSpace(refined) && IsEcho(refined) && !Intent.MicCheck(refined)){Flow(id,"offline echo rejected");return;}
                if(owner==null && StraySpeech(streaming,refined)){Flow(id,"unconfirmed speech skipped");predictions.Reset();return;}
                if(!string.IsNullOrWhiteSpace(refined) && !IsEcho(refined)){
                    if(ConflictingPolarity(words,refined)){
                        Caption("I heard conflicting instructions. Please repeat the request.");
                        Flow(id,"negation disagreement");return;
                    }
                    if(SelectionConflict(streaming,decoded) is {} issue){
                        predictions.Reset();Caption(issue);
                        Flow(id,"target disagreement");return;
                    }
                    words=ChooseSpeech(streaming,decoded);
                    Flow(id,words==decoded?"full transcript selected":"streaming transcript retained");
                }
            }
            else{
                DropDraft();
                if(!check && voice.Language=="en" && Intent.MuteRequest(words)!=null){HoldAudio(id);return;}
            }
            Flow(id,"refined characters="+words.Length);
            if(!StillOwned(owner,epoch,token) || (IsEcho(words) && !Intent.MicCheck(words)))return;
            var repair=RepairKind(decoded);
            if(owner!=null && repair=="" && !StopWords(words) &&
               await RetryInterruption(streaming,decoded,samples,owner,epoch,token))return;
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
                Caption("I missed that. Please repeat.");return;
            }
            if(StopWords(words)){Cancel(this,new());return;}
            if(SleepMic(Actions.CommandText(words).ToLowerInvariant())){Park(true);return;}
            if(SuppressRepeat(lastLive,words,Now-issuedAt,streaming,decoded,
                token.CanBeCanceled && samples.Length>=4800 && !check,voice.RecentOutput || mode==3)){
                Flow(id,"repeat suppressed");return;
            }
            words=AppKnowledge.SpeechName(words);
            if(ChangedChoice(words,arrivalTarget)){
                predictions.Reset();Caption("The numbers changed. Please repeat the choice.");return;
            }
            bool bound=WindowFollowUp(words) || NumberedChoice(words);
            if(bound && !SameFollowUpTarget(arrivalTarget,Desktop.ForegroundIdentity())){
                predictions.Reset();
                Caption("The active window changed. Please repeat the request in the intended window.");
                return;
            }
            issuedAt=Now;lastLive=words;
            if(Regex.IsMatch(words,@"(?i)^(?:actually|no[, ]+i meant|correction|scratch that|instead)\b")){
                ResetTurns();EndTurn();
                words=Regex.Replace(words,@"(?i)^(?:actually|no[, ]+i meant|correction|scratch that|instead)[ ,:]+","");
            }
            if(session!=null && mode==2){
                if(pendingTurns.Count>=3){Caption("Three tasks queued. Please pause.");return;}
                pendingTurns.Enqueue((words,reference,Now,id,arrivalTarget));Caption("Next · "+words);return;
            }
            Run(words,fromMic:true,point:reference,turn:id,queuedTarget:bound?arrivalTarget:null);
        }catch(Exception)when(token.IsCancellationRequested){}
        catch{if(id==phrase && !token.IsCancellationRequested){predictions.Reset();Caption("I missed that. Please say it again.");}}
    }
}




