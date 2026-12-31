namespace DrewOrbit;

// Answers GODVIEW's questions through the app's own turn-taking code. Fixed texts
// stand in for the two recognizers. No window, microphone, model or input.
partial class Popup{
    bool inSpanish=false;
    // Several pages of Settings follow each other in PagesTurn.cs. Here the first one is enough.
    void PageShown(){}
    Task<bool> PageSeen(string next,CancellationToken token)=>Task.FromResult(true);
    Task<string> ShowPages(string q,WindowsSettings.Page[] pages,CancellationToken token){windows.OpenPage(pages[0].Uri);return Task.FromResult(WindowsSettings.Opening(new(pages[0],false,true)));}
    internal sealed class Ears{internal string Language="en",WhisperModel="default";internal bool RecentOutput;internal string Third="";internal Task<string> Whisper(float[] pcm,CancellationToken t)=>Task.FromResult(Third);internal string First="";internal Task<string> FirstReading(float[] pcm,CancellationToken t)=>Task.FromResult(First);internal readonly Output OutputReference=new();}
    internal sealed class Output{internal long LastSound=long.MinValue/2;}
    static class Voice{internal static bool OtherReaderCanWitness(string text)=>true;} // Which reader wrote the words has its own test.
    internal sealed class Engine{internal AutoLevel? Level;}
    static readonly Engine Heard=new();readonly Task<Engine>? recognizer=Task.FromResult(Heard);readonly SemaphoreSlim decodeLock=new(1,1);
    void HearCalm(bool final,float[] samples){} void BindCalm(float[] samples){} // "Don't save" has its own test.
    static class PhraseGuard{internal static bool Lasting(string s)=>false;} // Has its own test.
    internal sealed class Plans{internal void Reset(){}}
    internal bool Keeps;internal string? Kept;partial void KeepForAfter(string first,string more,ref bool kept){if(Keeps){Kept=more;kept=true;}}
    readonly Ears voice=new();readonly Plans predictions=new();
    void KeepEarlyAnswer(string words){} void ObserveScreen(string words){} // Reading ahead for questions about the screen.
    static readonly bool check=false;
    static long Now=>Clock.Now;
    CancellationTokenSource? session,live,holdOwner;
    bool standby,decodeFailed;
    static class readerPart{internal const bool Resting=false;internal static readonly DateTimeOffset Until=default;}
    static string Soon(TimeSpan wait)=>"";
    const int MostReading=12;
    // The second check has its own test.
    readonly bool secondLook=false;bool AnswersSecondLook(string words,float[] samples,CancellationToken t)=>false;
    int mode,phrase,matching,speakerPending,speechEpoch,reviewCode;
    string heard="",echo="",earlyDone="",lastLive="",stopPrefix="",caption="",decoded="",workingText="";
    long echoEnd,issuedAt,holdStarted;
    Desktop.Pointing? spokenPoint;SpeechDraft? draft;CancellationTokenSource? pauseRead;
    TaskCompletionSource? pausedTask,possibleStop;Task? checkingEndpoint;long negativeUntil;bool negativeNeedsVerb;CancellationTokenSource? negativeSession;Task speakerTail=Task.CompletedTask;
    bool Live=>live!=null;
    readonly List<string> ran=new();
    internal int endsAt;async Task<string> Refine(float[] s,CancellationToken t){string said=decoded;if(endsAt==1)TaskDone();await Task.Delay(reading,t);if(endsAt==2)TaskDone();return said;}
    void TaskDone(){session=null;mode=1;ContinueSpeech();}
    int reading=5; // How long the careful reader takes.
    void Flow(int id,string stage){}static bool EndsLiveMode(string words)=>false;
    void CutReply(){}void DropReplyAsk(){}
    void Caption(string t)=>caption=t;
    void NotHeard(HearReason why,string? words=null)=>caption=BarStory.Text(why);
    bool BarShowsWords=>false;static bool BarHides(string words)=>false;static bool ScreenHides(string words)=>false;void BarReady(int sentence){} void BarHears(string words,bool careful=false,bool whole=false){}
    static string Tidy(string quick)=>quick;
    static bool ExactOn=>false;static bool LiveModeOn=>false;static bool GlideHears(string words,bool final)=>false;
    void Home(string? a=null,string? b=null)=>caption=a??"";
    void State(int next,string? label=null)=>mode=next;
    void EndTurn(){var ending=session;session=null;ending?.Cancel();pausedTask=null;mode=0;}
    void StopSession(){ResetTurns();live?.Cancel();live=null;EndTurn();}
    long roomStopped=long.MinValue/2;int stoppedAt;
    // No question about a best guess is open in these checks.
    sealed record OpenPick(long Asked){internal Candidate[] Things=[];internal int[] Order=[];internal int At;internal ChoiceClues Clues=null!;internal long Until;}OpenPick? pick=null;bool PickOpen=>pick!=null;partial void DropPick(long at){pick=null;}static (BestChoice.Reply,int?) ReadPick(OpenPick open,string words)=>(BestChoice.Reply.None,null);
    void Cancel(object s,EventArgs e)=>StopSession();
    void Run(string text,bool conversationOnly=false,bool fromMic=false,Desktop.Pointing? point=null,int turn=0){
        pointedAt=point?.Cursor.X;
        var asked=TakeReply(fromMic,turn);EndTurn();var current=session=new();mode=2;ran.Add(text);
        last=Finish();
        async Task Finish(){
            try{answer=await WindowsTurn(text,0,asked,current.Token)??"";}catch(OperationCanceledException){}
            if(session==current)EndTurn();
        }
    }
    Task last=Task.CompletedTask;string answer="";
    // Questions from everyday requests, in place of the windows and files they would touch.
    // One open question about a routine.
    sealed record JobOpen(string Question);
    bool jobTurn=>true;bool JobListening=>false;
    Task<string?> JobAnswer(string q,JobOpen? open,CancellationToken token){
        if(open==null || WindowsControl.YesNo(Actions.CommandText(q)) is not bool yes)return Task.FromResult<string?>(null);
        if(yes)Did("job step");return Task.FromResult<string?>(yes?"Done.":"Stopped.");
    }
    sealed record NamedAsk(string Question,string Program="winword"){internal bool Loses=>!CloseRequest.LosesNothing(Program);}
    Task<string> RunNamedWindow(NamedAsk ask,CancellationToken token){Did("closed");return Task.FromResult("Closed.");}
    // The files stand-in records what would open.
    sealed class Shelf(Popup owner){internal string? Open(FoundFile file){owner.Did("open "+file.FileName);return null;}}
    Shelf files=>new(this);
    void Did(string what){lock(Done)Done.Add(what);}
    // Word is open and closes without a question of its own.
    Task<string?> ScrollPlaceTurn(string q,IntPtr target,CancellationToken token)=>Task.FromResult<string?>(null);
    Task<string?> WindowsWordsTurn(string q,IntPtr target,CancellationToken token)=>Task.FromResult<string?>(null);
    async Task<string?> NamedWindowTurn(string q,IntPtr target,CancellationToken token,bool click=false){
        if(q!="close word")return null;
        if(click)await Review(q,"Close Word?","Close",token,true);
        Did("closed");return "Closed.";
    }
    static Task<string?> CloseTurn(string q,IntPtr target,CancellationToken token)=>Task.FromResult<string?>(null);
    // The answer to "undo my last job?". The real one also needs the undo log.
    Task<string?> UndoReply(string q,string cmd,WindowsOpen open,CancellationToken token){
        if(open.Window!=-1 || WindowsControl.YesNo(cmd)!=true)return Task.FromResult<string?>(null);
        Did("undone");return Task.FromResult<string?>("Undone.");
    }
    static WindowsOpen undoQuestion=>nothingOpen with{Window=-1};
    // The question before a file is attached. The real one is in AttachTurn.cs.
    Task<string?> PapersTurn(string q,IntPtr target,CancellationToken token)=>Task.FromResult<string?>(null);
    Task<string?> PaperTurn(string q,string cmd,bool click,CancellationToken token)=>Task.FromResult<string?>(null);sealed record ShotAsk(string Question){internal ShotRequest Request{get;init;}=new("","","",0,false);}void ShowShot(ShotAsk ask){}Task<string?> ShotTurn(string q,string cmd,nint target,WindowsOpen open,CancellationToken token)=>Task.FromResult<string?>(null);
    Task<string?> PlanTurn(string q,IntPtr target,CancellationToken token,int traceId)=>Task.FromResult<string?>(null);
    sealed record AttachAsk(string Question){internal AttachRequest Request{get;init;}=new(null,"",false);}Task<string?> AttachTurn(string q,string cmd,nint target,WindowsOpen open,CancellationToken token)=>Task.FromResult<string?>(null);
    object? interruptedTask;
    // A question about files or cells. The real ones are tried in tests/direct-apps.
    sealed record DirectAsk(string Question,bool YesNo=true,string Button="Move to Recycle Bin",bool Sends=false,string Asked="");
    static (string What,string Button)? DirectClick(DirectAsk ask,string cmd)=>WindowsControl.YesNo(cmd)==true?(ask.Question,"Continue"):null;
    Task<string?> DirectTurn(string q,string cmd,IntPtr target,WindowsOpen open,CancellationToken token){
        if(q.StartsWith("delete these files") || q.StartsWith("delete everything except") || q.StartsWith("make a folder called")){Ask(new(null,0,null,false,Direct:new("Move “close word” to the Recycle Bin?",Asked:q)),45);return Task.FromResult<string?>("Move “close word” to the Recycle Bin?");}
        // A second question, as after a name that is already there.
        if(open.Direct is {Button:"Twice"} && WindowsControl.YesNo(cmd)==true){Ask(new(null,0,null,false,Direct:new("Keep both?",Button:"Keep both",Asked:open.Direct.Asked)),45);return Task.FromResult<string?>("Keep both?");}
        if(open.Direct is {Button:"Fails"} && WindowsControl.YesNo(cmd)==true){DirectTurns.Log.Add(new(q,[new("a.pdf",JobState.Failed)],[]));return Task.FromResult<string?>("I couldn’t move it.");}
        if(open.Direct==null || WindowsControl.YesNo(cmd)!=true)return Task.FromResult<string?>(null);
        Did("recycled");return Task.FromResult<string?>("Moved.");
    }
    internal static Action? Closing;
    static Task<string?> EverydayTurn(string q,IntPtr target,CancellationToken token)=>Task.FromResult<string?>(null);
    static Task<string> FilesTurn(string q,FileRequest wanted,CancellationToken token)=>throw new NotSupportedException();
    static Task<bool?> NamesSomethingElse(string q,string cmd,CancellationToken token)=>Task.FromResult<bool?>(false);
    static Task<string> Playback(VideoGoal goal,string q,IntPtr target,Desktop.Pointing? point,CancellationToken token)=>throw new NotSupportedException();
    static Task<string> Operate(string q,IntPtr target,CancellationToken token,int trace)=>throw new NotSupportedException();
    static void Attach(int kind){}
    static bool MuteMic(bool spoken=false)=>false;
    static void Hearing(string words,bool final){}
    static void WordDuringOpening(string words){}
    static void Typing(object? s,EventArgs? e){}
    static void RefreshPill(){}
    static string OfferFiles(FileList list)=>"Which one should I open?";
    void StopSaid(string words)=>Cancel(this,EventArgs.Empty);
    internal bool BoxWaits;bool CancelsBox(string words)=>BoxWaits && words.Trim('.').Equals("cancel",StringComparison.OrdinalIgnoreCase);
    // The small card and its Yes button.
    Action? cardYes;Action? cardAction=>cardYes;bool cardNote=>cardYes!=null;readonly Part CardText=new();
    sealed class CardTimer{internal void Stop(){}internal void Start(){}}readonly CardTimer cardTimer=new();
    void Notice(string text,string more,string button,Action yes){cardYes=yes;CardText.Text=more;}
    void ClearCard()=>cardYes=null;
    readonly VoiceOnset onset=new();
    static void ConsiderEarly(string words,CancellationToken token){}
    // The place the last request points at, and the Settings page around the code from Run.
    int? pointedAt;
    sealed class Page{internal bool IsVisible;internal string Password="";}
    readonly Page Options=new(),CloudKey=new();object? network;readonly bool fieldMode=false;bool saves=true;
    void CloseOptions(){CloudKey.Password="";if(saves)Options.IsVisible=false;}
    static void SetMini(bool small){}
    // One sentence that waited for the speech model.
    async Task SayLate(string words,int waited){decoded=words;DeliverWords(StampDelivery(),words,true,new float[16000],live!.Token,waited);await Settle();}
    // The review card.
    sealed class Part{internal string Text="";internal object? Content;internal Visibility Visibility=Visibility.Collapsed;internal bool? IsChecked;internal void Hide(){}}
    readonly Part CodeHint=new(),Approve=new(),ConfirmRow=new(),Navigate=new(){IsChecked=true};readonly Part? floatingWords=null;
    TaskCompletionSource? consent;int nextReview;long expires;
    event EventHandler? Closed;
    static bool Sensitive(string q)=>false;static void ClearTarget(){}
    Task TaskCheckpoint(CancellationToken t){t.ThrowIfCancellationRequested();return Task.CompletedTask;}void RequireReadyToDispatch(){}
    static bool VideoContext(IntPtr window)=>false;
    // Parts of the app these checks don't reach, or that only matter for other requests.
    readonly IntPtr previous=0;readonly bool mini=true;long seenAt;object? numberBoard;
    readonly dynamic ThreadPane=null!,Question=null!,Answer=null!;
    internal enum Visibility{Visible,Collapsed}
    // Off for most checks, like the repeat rule. On, the app's own rule for a reading that only one reader caught.
    static bool StraySpeech(string live,string decoded)=>Strays && RealStray(live,decoded);
    static bool Strays;
    static bool DictationWords(string words,bool final,float[] samples,CancellationToken t)=>false;static void DropDictation(){}static bool Dictating=>false;
    static string? ScreenWords(string quick,bool final)=>quick;
    sealed class Remote{internal string? Secret;}sealed class Models{internal object? Online;}readonly Models brain=new();
    static string? SelectionConflict(string live,string decoded)=>null;
    static bool SuppressRepeat(string a,string b,long c,string d,string e,bool f,bool g)=>Repeats && RealRepeat(a,b,c,d,e,f,g);
    static bool Repeats;
    static bool NumberRequest(string q)=>false;
    static bool Wake(string q)=>false;
    static bool SleepMic(string q)=>false;
    static void Thread(string a,string b){}
    static void Predict(string words,CancellationToken token){}
    static void ObserveControls(IntPtr window){}
    static void ExpectRequest(){}
    readonly RequestMoment moment=new(()=>0);
    static void Park(bool sleep)=>throw new NotSupportedException();
    static Task HearOverSpeech(string words,float[] pcm,CancellationToken t)=>throw new NotSupportedException();
    static Task CheckWake(Task<string> decode,int id,CancellationToken t)=>throw new NotSupportedException();

    static int passed,failed;
    static void Is(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAILED: "+name);}}
    static readonly bool[] Both={false,true};
    // What the sound meter reports: another app silent, another app playing, or no answer.
    enum Room{Quiet,Playing,Unknown}
    static void Hear(Room room){OtherSound.Rest();Clock.Skip(8000);if(room!=Room.Unknown)Meter(room==Room.Playing);}
    static void Meter(bool playing)=>OtherSound.Check(()=>playing);
    static Popup Open(){var p=new Popup();p.live=new();p.mode=1;return p;}
    // One spoken sentence, delivered the way the recognizer delivers it.
    async Task Say(string words,int samples=16000,int settle=12){decoded=words;OnWords(words,true,new float[samples],live!.Token);await Settle(settle);}
    async Task Settle(int steps=12){for(int i=0;i<steps;i++)await Task.Delay(10);}
    // The steps of Run around ListenAsync, with the timer's readings.
    async Task PushToTalk(string words,Room room,int decoding){
        void Tick(){Clock.Skip(200);if(room!=Room.Unknown || mode!=1)ReadOtherSound(()=>room==Room.Playing);}
        EndTurn();var asked=TakeWindowsTurn();var current=session=new();mode=1;OpenSpokenTurn();
        for(int i=0;i<8;i++)Tick();
        EndSpokenTurn();mode=2;
        for(int i=0;i<decoding;i+=200)Tick();
        asked=asked with{Click=SpokenTurnNeedsClick};
        try{answer=await WindowsTurn(words,0,asked,current.Token)??"";}catch(OperationCanceledException){}
        if(session==current)EndTurn();
    }
    List<string> Done=>((WindowsHardware)windows).Done;
    bool Card=>mode==4 && consent is {Task.IsCompleted:false};
    void Click(){reviewCode=0;consent!.TrySetResult();}

    // Words that were on their way while a task ended or began.
    static async Task WordsDuringAChange(){
        foreach(var (words,begins,runs,stops) in new[]{
            ("open notepad",false,true,false),("scroll down",true,true,false),("stop",true,false,true),("come on, stop",true,false,true),
            ("don't open notepad",false,false,false),("don't open notepad",true,false,false),("yes",false,false,false),("yes, close it",true,false,false),
            ("no",true,false,false),("the second one",false,false,false),("actually open notepad",false,false,false)}){
            Hear(Room.Quiet);
            var p=new Popup{live=new()};
            if(!begins){p.session=new();p.mode=2;}
            var stamp=p.StampDelivery();
            if(begins){p.session=new();p.mode=2;}else p.EndTurn();
            var task=p.session;var token=p.live!.Token;p.decoded=words;
            p.DeliverWords(stamp,words,true,new float[16000],token);
            await p.Settle(20);
            bool kept=p.ran.Count>0 || p.pendingTurns.Count>0;
            Is(kept==runs && (task==null || task.IsCancellationRequested==stops),$"late “{words}” begins={begins}: kept={kept}, stopped={task?.IsCancellationRequested}");
        }
        // Sound was left out on a busy PC, and maybe a "don't" with it. The rest is no request, no answer and no change to
        // a task. Only a whole "stop" counts, and a whole "no" to a question. decoded is what the careful reader says.
        foreach(var (words,decoded,mode,stops) in new[]{
            ("close this tab","Close this tab.",1,false),("close this tab","Close this tab.",2,false),("","Close this tab.",1,false),("open notepad","Open Notepad.",1,false),
            ("yes","Yes.",4,false),("no","No.",4,true),("close this tab","Close this tab.",4,false),
            ("stop","Stop.",2,true),("","Stop.",2,true),("top","Stop.",2,true),("don't","Don't.",4,true),("stop the music","Stop the music.",2,false)}){
            Hear(Room.Quiet);
            var p=new Popup{live=new(),mode=mode};if(mode!=1)p.session=new();if(mode==4)p.consent=new(TaskCreationOptions.RunContinuationsAsynchronously);
            var task=p.session;var asked=p.consent;var token=p.live!.Token;p.decoded=decoded;
            foreach(bool final in Both)p.DeliverWords(p.StampDelivery(),words,final,final?new float[16000]:Array.Empty<float>(),token,2500,true);
            await p.Settle(20);
            bool ended=task?.IsCancellationRequested==true || asked is {Task.IsCanceled:true};
            Is(p.ran.Count==0 && p.pendingTurns.Count==0 && p.heard=="" && asked is not {Task.IsCompletedSuccessfully:true} && ended==stops,
                $"half a sentence “{words}”/“{decoded}” mode={mode}: ran={p.ran.Count}, waiting={p.pendingTurns.Count}, shown=“{p.heard}”, ended={ended}");
        }
        // One letter misheard in "tab" or "window" is no second meaning. Everything else still needs two equal readings.
        foreach(var (live,full,asks) in new[]{("close this tub","Close this tab.",false),("close the tap","Close the tab.",false),("closed this window","Close this window.",true),("close this winder","Close this window.",true),
            ("close this windaw","Close this window.",false),("close these tabs","Close this tab.",true),("close this tab","Close these tabs.",true),("close this","Close this tab.",true),("close this app","Close this tab.",true),
            ("close that tab","Close this tab.",true),("don't close this tub","Close this tab.",true),("close this tab","Close all tabs.",true),("delete this nose","Delete this note.",true),("","Close this tab.",true)})
            Is(UnconfirmedAction(full,live,full)==asks,$"“{live}” / “{full}” asks={asks}");
        // After a stop, nothing older counts. A question is never answered by older words.
        foreach(bool question in new[]{false,true}){
            Hear(Room.Quiet);
            var p=new Popup{live=new()};var stamp=p.StampDelivery();
            if(question){p.session=new();p.mode=4;}else p.ResetTurns();
            p.decoded="open notepad";
            p.DeliverWords(stamp,"open notepad",true,new float[16000],p.live!.Token);await p.Settle(20);
            Is(p.ran.Count==0 && p.pendingTurns.Count==0,"older words are dropped, question="+question);
        }
    }
    // The task ends by itself just while the next sentence is read.
    static async Task TaskEndsMeanwhile(){
        foreach(int when in new[]{1,2})foreach(var (said,then) in new[]{("Open Paint.","open paint"),("No, open Notepad.","open notepad"),("Don't click that, click Save.","click save"),("Don't click send.",""),("Don't close it.",""),("Yes.",""),("The second one.",""),("Thanks.","")}){
            Hear(Room.Quiet);var p=Open();p.session=new();p.mode=2;p.priorSpeech=p.workingText="send the mail to Anna";p.priorAt=Now;p.endsAt=when;
            p.decoded=said;p.OnWords(said.TrimEnd('.').ToLowerInvariant(),true,new float[16000],p.live!.Token);await p.Settle();
            string got=string.Join('|',p.ran.Concat(p.pendingTurns.Select(t=>t.words))).Trim('.');
            Is(got.Equals(then,StringComparison.OrdinalIgnoreCase) && p.caption.Contains("already ended")==said.StartsWith("Don't cl") && !p.caption.Contains("repeat")|| said.StartsWith("Don't click that") && got=="click Save",$"“{said}” while the task ends ({when}): “{got}”, says “{p.caption}”");
        }
        {   // A stop in between: nothing older counts.
            Hear(Room.Quiet);var p=Open();p.session=new();p.mode=2;p.priorSpeech=p.workingText="send the mail to Anna";p.priorAt=Now;p.decoded="Open Paint.";
            p.OnWords("open paint",true,new float[16000],p.live!.Token);p.TakeBackSpeech();await p.Settle();
            Is(p.ran.Count==0 && p.pendingTurns.Count==0,"a request from before a stop starts nothing");
        }
    }
    // One request that is said twice runs once. "Next, next" and the like reach the rules in Run as they were said.
    static async Task SaidTwice(){
        foreach(var (said,once) in new[]{("Open the second tab. Open the second tab.","open the second tab"),("Open open the second tab.","open the second tab"),("Open Notepad. Open Notepad.","open notepad"),
            ("Open Paint. Open Paint. Open Paint.","open paint"),("Set the volume to, to twenty five.","set the volume to twenty five"),("Next, next.","next, next"),("Next. Next.","next. next"),
            ("Press Tab, press Tab.","press tab, press tab"),("Zoom in. Zoom in.","zoom in. zoom in"),("Down, down.","down, down"),("Skip, skip, skip.","skip, skip, skip"),
            ("Open the second tab. Open the third tab.","open the second tab. open the third tab")})foreach(bool busy in new[]{false,true}){
            Hear(Room.Quiet);var p=Open();if(busy){p.session=new();p.mode=2;p.priorSpeech=p.workingText="scroll down";p.priorAt=Now;}
            p.decoded=said;p.OnWords(said.TrimEnd('.').ToLowerInvariant(),true,new float[16000],p.live!.Token);await p.Settle();
            // A busy test PC can need longer than Settle waits. What counts is that it comes, and only once.
            for(int i=0;i<200 && p.ran.Count+p.pendingTurns.Count==0;i++)await Task.Delay(10);
            string got=string.Join('|',p.ran.Concat(p.pendingTurns.Select(t=>t.words))).TrimEnd('.');
            Is(got.Equals(once,StringComparison.OrdinalIgnoreCase),$"“{said}”{(busy?" while something runs":"")} is one request: “{got}”");
        }
    }
    static async Task DontDoThat(){
        // "Don't send it", with both readings the same or as the two readers wrote it. first: what is under way, or nothing.
        // then: what starts or waits. A request that starts with "don't" is held by the rules in Run.
        foreach(var (first,live,full,then,ends) in new[]{
            ("send the mail to Anna","No, don't send it.","","",true),("send the mail to Anna","Don't send it.","","",true),("send the mail to Anna","Don't send that.","","",true),
            ("send the mail to Anna","Wait, don't send it yet.","","",true),("send the mail to Anna","No, don't press that.","","",true),("send the mail to Anna","Don't close it.","","",true),
            ("send the mail to Anna","No, don't open it.","","",true),("send the mail to Anna","Don't type that.","","",true),
            ("send the mail to Anna","Don't click that, click Save.","","click Save",true),("press the blue one","Don't press the blue one, press the red one.","","press the red one",true),
            ("click the first one","No, don't click the first one, click the second one.","","click the second one",true),("send the mail to Anna","Don't send it, save it as a draft.","","save it as a draft",true),
            ("send the mail to Anna","Don't send it to Anna, send it to Maria.","","send it to Maria",true),("press play","Don't press play, press pause.","","press pause",true),
            ("click it","Actually don't click it, scroll down.","","scroll down",true),("press Enter","Wait, don't press Enter, press Escape.","","press Escape",true),
            ("click Save","don't click","","",true),("click Save","never click that","","",true),("click Save","no, don't click that","","",true),("click Save","don't click Save","","",true),
            ("send the mail to Anna","Don't click send.","","",true),("open paint","don't click Save","","",false),("open Notepad","don't click Bob","","",false),("click send","don't click send","","",true),("click send","never press","","",true),("click send","don't send","","",true),("open paint","don't mute it, turn it down","","turn it down/turn the volume down",false),
            ("open paint","never send anything without asking me","","",false),
            // A reason, a second "don't" or a small word around it changes nothing.
            ("click send","don't click that it's wrong","Don't click that, it's wrong.","",true),("click send","Don't send it, I need to check it first.","","",true),("click send","Don't press that. That's the wrong button.","","",true),
            ("click send","Don't click, don't click.","","",true),("click send","Hey, don't click that.","","",true),("click send","Never mind, don't click it.","","",true),("click send","Don't press the button.","","",true),
            ("click send","Don't send it, delete it.","","",true),("click send","Don't send it, I want you to save it.","","",true),("click send","Don't send it until I say so.","","",false),
            ("open paint","don't click save it's wrong","Don't click Save, it's wrong.","",false),
            // Only one reader heard the refusal.
            ("send the mail to Anna","SEND IT","Don't send it.","",true),("send the mail to Anna","DON'T SEND IT","Send it.","",true),("open paint","DO NOT CLICK SEND","Click send.","",false),
            ("","SEND","Do not click send.","",false),("","DO NOT CLICK SEND","Click send.","",false),("","MUTE","Do not unmute.","",false),("","DON'T UNMUTE","Unmute.","",false),
            ("","Don't click that, click Save.","","click Save",false),("","Don't press the blue one, press the red one.","","press the red one",false),
            ("","Don't send it to Anna, send it to Maria.","","send it to Maria",false),("","CLICK SAVE","Don't click that, click Save.","click Save",false),("","don't click send","","",false),
            // Nobody has to say these again.
            ("","mute","Unmute.","Unmute",false),("","unmute","Mute.","Mute/mute the computer",false),("","volume up","lower volume","lower volume/turn the volume down",false),("","mute","Mute.","mute/mute the computer",false),
            ("","prison as a corn","And ever delete that file.","",false),("","UNDU ONE WOULD","He asked unnecessary one with the","",false),("open paint","UNDU ONE WOULD","He asked unnecessary one with the","",false),
            // Half a sentence waits for the rest, or does nothing.
            ("","open the folder","Open the folder with the","",false),("open paint","open the folder","Open the folder with the","",false),("","OPEN THE FOLDER","The folder with the","",false),
            ("","open the folder","Open the folder with the arrow.","Open the folder with the arrow",false),("","what's the weather","What's the weather in the","What's the weather in the",false)}){
            SpeakerFilter.Enabled=false;Hear(Room.Quiet);var p=Open();CancellationTokenSource? task=null;
            if(first!=""){task=p.session=new();p.mode=2;p.workingText=p.priorSpeech=first;p.priorAt=Now;}
            p.decoded=full==""?live:full;p.OnWords(live,true,new float[16000],p.live!.Token);await p.Settle();
            string got=string.Join('|',p.ran.Concat(p.pendingTurns.Select(t=>t.words)).Where(t=>!new Popup().HoldNegatedSpeech(t,true))).Trim('.');
            Is(then.Split('/').Contains(got,StringComparer.OrdinalIgnoreCase) && (task==null || task.IsCancellationRequested==ends) && p.heardOpen==null && !p.caption.Contains("repeat") && !p.caption.EndsWith("?"),
                $"“{live}” / “{full}” during “{first}”: “{got}”, task {(task?.IsCancellationRequested==true?"stopped":"goes on")}, says “{p.caption}”");
        }
        {
            Hear(Room.Quiet);var p=Open();p.workingText=p.priorSpeech="click the red button";p.priorAt=Now;
            p.decoded="Know the blue button.";p.OnWords("KNOW THE BLUE BUTT",true,new float[16000],p.live!.Token);await p.Settle();
            Is(p.ran.Count==1 && p.ran[0].Contains("blue button") && p.ran[0].Contains("click"),"“know the blue button” corrects “click the red button”: "+string.Join('|',p.ran));
            p=Open();p.decoded="Open the folder with the";p.OnWords("open the folder",true,new float[16000],p.live!.Token);await p.Settle();bool waits=p.ran.Count==0 && p.caption.EndsWith("go on");
            await p.Say("blue arrow");Is(waits && p.ran.Count==1 && p.ran[0]=="Open the folder with the blue arrow","half a sentence is finished by the next words: "+string.Join('|',p.ran));
            // After a refusal and a pause, its target belongs to it.
            p=Open();var task=p.session=new();p.mode=2;p.workingText=p.priorSpeech="click Send";p.priorAt=Now;await p.Say("don't click");
            Is(task.IsCancellationRequested && p.HoldNegatedSpeech("the send button",true),"“the send button” after “don't click” starts nothing");
            // A click that still waits is taken off the list, with what follows it.
            p=Open();task=p.session=new();p.mode=2;p.workingText=p.priorSpeech="open paint";p.QueueSpeech("play music",null,5);p.QueueSpeech("click Save",null,6);p.priorSpeech="click Save";
            await p.Say("don't click Save");Is(!task.IsCancellationRequested && string.Join('|',p.pendingTurns.Select(t=>t.words))=="play music","“don't click Save” takes only that click off the list: "+string.Join('|',p.pendingTurns.Select(t=>t.words)));
        }
    }
    static async Task Main(){
        await EndedSooner();if(Environment.GetEnvironmentVariable("ONLY")=="sooner"){Console.WriteLine($"{passed} passed, {failed} failed");return;}
        await SaidTwice();await DontDoThat();await TaskEndsMeanwhile();
        await WordsDuringAChange();
        // The question asked before Wi-Fi goes off.
        foreach(var room in Enum.GetValues<Room>())foreach(bool trained in Both){
            string at=room+(trained?", trained voice":", no profile");bool blocked=room!=Room.Quiet && !trained;
            SpeakerFilter.Enabled=trained;
            Hear(room);var p=Open();await p.Say("turn off wi-fi");
            Is(p.windowsOpen.Ask!=null && p.Done.Count==0,"asks first: "+at);
            Hear(room);await p.Say("yes");
            Is(p.Done.Contains("wifi off")!=blocked,"spoken yes: "+at);
            Is(p.Card==blocked,"card: "+at);
            if(blocked){
                Is(p.CodeHint.Text==ClickHint,"hint: "+at);
                Hear(room);await p.Say("approve this step");await p.Say("yes");
                Is(p.Done.Count==0 && p.Card,"card ignores speech: "+at);
                await p.Say("some words from the video");
                Is(p.Done.Count==0 && p.Card,"card survives other talk: "+at);
                p.Click();await p.Settle();
                Is(p.Done.Contains("wifi off"),"click works: "+at);
            }
            Hear(room);p=Open();await p.Say("turn off wi-fi");Hear(room);await p.Say("no");
            Is(p.Done.Count==0 && !p.Card && p.answer.StartsWith("Okay"),"spoken no: "+at);
            foreach(var stop in new[]{"stop","cancel"}){
                Hear(room);p=Open();await p.Say("turn off wi-fi");Hear(room);await p.Say(stop);
                Is(p.live==null && p.windowsOpen==nothingOpen && p.Done.Count==0,stop+" drops the question: "+at);
            }
            // A card is showing.
            foreach(var end in new[]{"stop","cancel","no"}){
                Hear(room);p=Open();var card=p.Ask(false);await p.Say(end);
                Is(!p.Card && !card.IsCompletedSuccessfully,end+" ends the card: "+at);
                p=Open();card=p.Ask(true);await p.Say(end);
                Is(!p.Card && !card.IsCompletedSuccessfully,end+" ends the click card: "+at);
            }
            Hear(room);p=Open();var step=p.Ask(false);await p.Say("approve this step");
            Is(step.IsCompletedSuccessfully!=blocked,"approve this step: "+at);
            if(blocked){Is(p.CodeHint.Text==ClickHint,"approve hint: "+at);p.Click();await p.Settle();Is(step.IsCompletedSuccessfully,"approve by click: "+at);}
            // Every other question that a yes can answer.
            foreach(var (what,say,ask) in new (string,string,Func<Popup,WindowsOpen>)[]{
                ("a question about a routine","yes",_=>new(null,0,null,false,Job:new("Send?"))),
                ("closing an app","yes",_=>new(null,0,null,false,new NamedAsk("Close Word?"))),
                ("ending a recording","yes",_=>new(null,0,null,false,new NamedAsk("Close OBS Studio?","obs64"))),
                ("an everyday step","yes",x=>new(null,0,null,false,Each:new("Press Enter?",_=>{x.Did("pressed");return Task.FromResult("Pressed.");}))),
                ("opening a found file","the first one",_=>new(null,0,null,false,Files:TwoFiles())),
                ("moving files to the Recycle Bin","yes",_=>new(null,0,null,false,Direct:new("Move 2 files to the Recycle Bin?"))),
                ("naming the app to close","word",_=>new(null,0,null,false,CloseWhat:true)),
                ("closing this window","this window",_=>new(null,0,null,false,CloseWhat:true))}){
                Hear(room);p=Open();var owner=p;Closing=()=>owner.Did("closed");p.Ask(ask(p),45);await p.Say(say);
                // Nothing is lost by closing a window or opening a file: over another app's sound the question stays and a second yes
                // counts. Everything else needs the click, as before.
                bool light=blocked && (what.StartsWith("closing") || what.StartsWith("opening") || what.StartsWith("naming"));
                if(light){
                    Is(p.Done.Count==0 && !p.Card && p.OpenQuestion!=null,what+" asks once more: "+at);
                    Hear(room);await p.Say("no");Is(p.Done.Count==0 && p.OpenQuestion==null,what+" after half a yes, no: "+at);
                    Hear(room);p=Open();owner=p;p.Ask(ask(p),45);await p.Say(say);Hear(room);await p.Say(say);
                    Is(p.Done.Count>0 && !p.Card,what+" said twice: "+at);
                }
                else if(blocked && what.StartsWith("ending")){ // Yeses that could come from the video itself never do it. The card's button does.
                    foreach(int _ in new[]{1,2}){Hear(room);await p.Say(say);}
                    Is(p.Done.Count==0 && p.OpenQuestion!=null && p.CardText.Text==ClickYes && p.cardYes!=null,what+" said three times: "+at);
                    p.cardYes!();await p.Settle();Is(p.Done.Count>0,what+" by click: "+at);
                }
                else Is((p.Done.Count>0)!=blocked && p.Card==blocked,what+": "+at);
                if(blocked && !light && !what.StartsWith("ending")){p.Click();await p.Settle();Is(p.Done.Count>0,what+" by click: "+at);}
                Hear(room);p=Open();p.Ask(ask(p),45);await p.Say("no");
                Is(p.Done.Count==0 && !p.Card,what+" refused: "+at);
            }
            // "Press “Tweet”?" is asked once. A short "okay" counts only when nothing else plays, and no answer brings the question back.
            foreach(var (say,right) in new[]{("yes",true),("okay",true),("do it",true),("hmm",false),("no",false)}){
                Hear(room);p=Open();var one=p;p.Ask(new(null,0,null,false,Each:new("Press “Tweet”?",_=>{one.Did("pressed");return Task.FromResult("Pressed.");},Once:true)),45);await p.Say(say);
                Is(p.Done.Count==(right && !blocked?1:0) && !p.WindowsQuestionOpen,"asked once, "+say+": "+at);
                if(p.Card){Is(blocked && right,"asked once, only a yes gets a card, "+say+": "+at);p.Click();await p.Settle();Is(p.Done.Count==1,"asked once, "+say+" by click: "+at);}
                Is(blocked || !p.Card,"asked once, no card in quiet, "+say+": "+at);
            }
            // The words of the question are an answer as well. "Leave it" is a no, whatever the button is called.
            foreach(var (name,say,right) in new[]{("Send","press it",true),("Send","yes, press it",true),("Send","send it",true),("Delete","yes, delete it",true),("Leave meeting","leave it",false),("Send","send it later",false),("Send","don't send it",false),("Send","keep it",false),("Send","not yet",false),("Send","don't",false)}){
                Hear(room);p=Open();var one=p;p.Ask(new(null,0,null,false,Each:new("Press “"+name+"”?",_=>{one.Did("pressed");return Task.FromResult("Pressed.");},Once:true,Name:name)),45);await p.Say(say);
                Is(p.Done.Contains("pressed")==(right && !blocked) && !p.WindowsQuestionOpen,"“"+name+"”, "+say+": "+at);
                if(p.Card){Is(blocked && right,"“"+name+"”, only a yes gets a card, "+say+": "+at);p.Click();await p.Settle();}
            }
            // Saying the request back is a yes, with the same need for a click.
            Hear(room);p=Open();await p.Say("turn off wi-fi");Hear(room);await p.Say("yeah, turn it off");
            Is(p.Done.Contains("wifi off")!=blocked && p.Card==blocked,"request said back: "+at);
            if(blocked){p.Click();await p.Settle();Is(p.Done.Contains("wifi off"),"request said back, by click: "+at);}
            Hear(room);p=Open();await p.Say("delete these files");Hear(room);await p.Say("yes, delete them");
            Is(p.Done.Contains("recycled")!=blocked && p.Card==blocked,"yes, delete them: "+at);
            if(blocked){p.Click();await p.Settle();Is(p.Done.Contains("recycled"),"yes, delete them, by click: "+at);}
            // A reply that names something, or another step, is no yes to the whole question.
            foreach(var (request,reply) in new[]{("delete everything except report.pdf","yes, delete report.pdf"),("delete these files","delete it"),("delete these files","delete them"),("make a folder called Taxes tomorrow","yes, make it tomorrow"),
                ("delete these files","yes, move them"),("delete these files","yes, but not the first one"),("delete these files","sure, what time is it"),("make a folder called delete","yes, delete it")}){
                Hear(room);p=Open();await p.Say(request);Hear(room);await p.Say(reply);
                Is(!p.Done.Contains("recycled"),$"{reply} after {request}: {at}");
            }
            // More than one word of yes needs no second question.
            foreach(string reply in new[]{"yeah, go ahead","yeah, do it","yeah sure","sure, go ahead","yes, all of them","yes, both","yes please","yes, delete those"}){
                Hear(room);p=Open();await p.Say("delete these files");Hear(room);await p.Say(reply);
                Is(p.Done.Contains("recycled")!=blocked && p.Card==blocked,reply+": "+at);
            }
            foreach(string reply in new[]{"yeah, no","yes, but don't delete them","no no","yes, all of them"}){
                Hear(room);p=Open();await p.Say(reply=="yes, all of them"?"delete everything except report.pdf":"delete these files");Hear(room);await p.Say(reply);
                Is(!p.Done.Contains("recycled"),"no yes: "+reply+": "+at);
            }
            // Only the step that is being asked about.
            foreach(var (about,reply) in new[]{("delete them","yes, copy them"),("delete these files","yes, open it")}){
                Hear(room);p=Open();p.Ask(new(null,0,null,false,Direct:new("Move?",Asked:about)),45);await p.Say(reply);
                Is(!p.Done.Contains("recycled"),reply+" while asking about "+about+": "+at);
            }
            Hear(room);p=Open();await p.Say("delete these files");Hear(room);await p.Say("yes, and close word");
            Is(p.Done.Contains("recycled")!=blocked && p.Done.Contains("closed")!=blocked && p.Card==blocked,"yes, and another request: "+at+" "+string.Join(",",p.Done));
            // The rest never runs after a new question or a job that didn't work, and is never dropped without a word.
            foreach(string button in new[]{"Twice","Fails"}){
                Hear(room);p=Open();p.Ask(new(null,0,null,false,Direct:new("Move?",Button:button,Asked:"delete these files")),45);
                string? told=await p.WindowsTurn("yes, and turn on bluetooth",1,p.TakeWindowsTurn(),default);
                Is(!p.Done.Contains("bluetooth on") && told!.Contains("“turn on bluetooth”"),"the rest is named and waits: "+button+", "+at+": "+told);
                Is(!told.Contains("ask me again") && !told.Contains("say that"),"nobody has to say it again: "+button);
                Hear(room);p=Open();p.Keeps=true;p.Ask(new(null,0,null,false,Direct:new("Move?",Button:button,Asked:"delete these files")),45);
                told=await p.WindowsTurn("yes, and turn on bluetooth",1,p.TakeWindowsTurn(),default);
                Is(button=="Twice"?p.Kept=="turn on bluetooth" && !told!.Contains("bluetooth"):p.Kept==null && told!.Contains("I left “turn on bluetooth” alone"),"kept for after the open question, not after a job that failed: "+button+", "+at+": "+told);
            }
            Hear(room);p=Open();await p.Say("delete these files");Hear(room);await p.Say("yes, and close that one too");
            Is(p.Done.Count==0,"yes, and something about the question itself: "+at);
            // A message. "Send it" is the answer, and nothing else may slip in.
            foreach(var (reply,sent) in new[]{("send it",true),("yes, send it",true),("yes",true),("send it to Bob too",false),("yes, and close Word",false),("delete it",false),("yes, but add Bob",false)}){
                Hear(room);p=Open();p.Ask(new(null,0,null,false,Direct:new("Send?",Button:"Send",Sends:true,Asked:"email Dana saying hi")),45);await p.Say(reply);
                Is(p.Done.Contains("recycled")==(sent && !blocked) && p.Card==(sent && blocked),"sending, "+reply+": "+at);
            }
            foreach(string reply in new[]{"yes, keep both","yes, delete them"}){
                Hear(room);p=Open();await p.Say("delete these files");p.Ask(new(null,0,null,false,Direct:new("Move?",Button:"Twice",Asked:"delete these files")),45);
                Hear(Room.Quiet);await p.Say("yes");Hear(room);await p.Say(reply);
                Is(p.Done.Contains("recycled")!=blocked && p.Card==blocked,"after a second question, "+reply+": "+at);
            }
            foreach(var (reply,yes) in new[]{("yes",true),("yeah, undo it",true),("undo it",true),("yes please",true),("no",false),("yeah, no",false),("yes, delete a.pdf",false),("close word",false),("okay",false)}){
                Hear(room);p=Open();p.Ask(new(null,-1,null,false),45);await p.Say(reply);
                Is(p.Done.Contains("undone")==(yes && !blocked) && p.Card==(yes && blocked),"undo, "+reply+": "+at);
                if(p.Card){p.Click();await p.Settle();Is(p.Done.Contains("undone"),"undo, "+reply+", by click: "+at);}
            }
            // The words of a file name are no answer.
            Hear(room);p=Open();await p.Say("delete these files");Hear(room);await p.Say("close word");
            Is(!p.Done.Contains("recycled"),"a file name can't be said back as a yes: "+at);
            // A suggestion only repeats words, so it needs no card.
            Hear(room);p=Open();p.Ask(new(null,0,null,false,Each:new("The closest thing is “mute”.",_=>Task.FromResult("I only suggested it."),OnlyWords:true)),45);await p.Say("yes");
            Is(!p.Card && p.answer.StartsWith("I only"),"a suggestion has no card: "+at);
            // A step in a Windows checklist that asks first.
            Hear(room);p=Open();await p.Say("i have no sound");
            Is(p.windowsFix is {Asking:true},"checklist asks: "+at);
            Hear(room);await p.Say("yes");
            Is((p.Done.Count>0)!=blocked && p.Card==blocked,"checklist yes: "+at);
            if(blocked){p.Click();await p.Settle();Is(p.Done.Count>0,"checklist click: "+at);}
            Hear(room);p=Open();await p.Say("i have no sound");Hear(room);await p.Say("next");
            Is(!p.Card,"next needs no approval: "+at);
            // The function that early opening will call.
            Hear(room);Is(p.TrustsVoice(new float[8000],SpeakerFilter.Matches(new float[8000]))!=blocked,"early opening: "+at);
        }
        SpeakerFilter.Enabled=false;
        // A new kind of question fails here until its answer is tried above.
        // A question about a setting, such as "Turn on longer jobs?".
        foreach(bool only in new[]{false,true})foreach(bool click in new[]{false,true}){
            var own=new OwnQuestion("Turn it on?","Turn on",only,()=>"");string at=$"own setting, only a click {only}, unsure voice {click}";
            foreach(string yes in new[]{"yes","yes please","go ahead"})Is(own.Read(yes,"turn on longer jobs",click)==(only || click?OwnQuestion.Reply.Click:OwnQuestion.Reply.Yes),yes+": "+at);
            Is(own.Read("sure","turn on longer jobs",click)==OwnQuestion.Reply.Again,"sure can be a question: "+at);
            foreach(string no in new[]{"no","stop","cancel"})Is(own.Read(no,"turn on longer jobs",click)==OwnQuestion.Reply.No,no+": "+at);
            foreach(string more in new[]{"open chrome","yes, but not the glow","what does it do","delete these files"})Is(own.Read(more,"turn on longer jobs",click) is not (OwnQuestion.Reply.Yes or OwnQuestion.Reply.Click),more+": "+at);
        }
        foreach(string yes in new[]{"yes","yes please","go ahead","attach it"})Is(ClickFirst(nothingOpen with{Click=true,Attach=new("Attach “plan.pdf” to “Letter”?")},yes) is (_,"Attach"),yes+" from an unsure voice needs a click before a file is attached");
        Is(ClickFirst(nothingOpen with{Click=true,Attach=new("Attach “plan.pdf” to “Letter”?")},"no")==null,"attaching can be refused by voice");
        foreach(string yes in new[]{"yes","yes please","go ahead","attach it","put it in"})Is(ClickFirst(nothingOpen with{Click=true,Shot=new("Attach this picture?")},yes) is (_,"Attach"),yes+" from an unsure voice needs a click before a picture is attached");
        foreach(string no in new[]{"no","sure","again","the whole window"})Is(ClickFirst(nothingOpen with{Click=true,Shot=new("Attach this picture?")},no)==null,no+" attaches no picture, so it needs no click");
        string[] tried=["Own","Ask","Window","Pages","Fix","Named","Files","Each","CloseWhat","Click","Direct","Attach","Shot","Job"];
        var kinds=typeof(WindowsOpen).GetProperties().Select(p=>p.Name).Where(n=>n!="EqualityContract").ToArray();
        foreach(var kind in kinds.Except(tried))Is(false,"a new kind of question, "+kind+", needs a line in the click checks");
        // Until then it needs a click for any answer but no. IntPtr 7 stands for a question no rule knows.
        foreach(var reply in new[]{"yes","yeah","the second one","word"})Is(ClickFirst(new(null,7,null,false,Click:true),reply)!=null,"an unknown question needs a click for "+reply);
        Is(ClickFirst(new(null,7,null,false,Click:true),"no")==null,"an unknown question can be refused");
        Is(ClickFirst(nothingOpen with{Click=true},"yes")==null,"no question, no card");
        // Automatic actions switched off after the question: a yes over sound still can't press anything.
        Hear(Room.Playing);var off=Open();off.Ask(new(null,0,null,false,Each:new("Press Enter?",_=>{off.Did("pressed");return Task.FromResult("Pressed.");})),45);
        off.Navigate.IsChecked=false;await off.Say("yes");Is(off.Done.Count==0 && off.Card,"a yes over sound with automatic actions off");
        SpeakerFilter.Enabled=true;SpeakerFilter.Same=false;Hear(Room.Playing);
        Is(!Open().TrustsVoice(new float[8000],SpeakerFilter.Matches(new float[8000])),"early opening: trained, other voice");
        // Anyone may stop, whatever the profile says.
        var box=Open();box.BoxWaits=true;await box.Say("cancel");Is(box.live!=null && box.ran.Contains("click cancel"),"cancel presses the waiting box and the microphone stays on");
        // "Open Chrome", then "cancel" while that still waits: it ends the request, and the box is left alone.
        foreach(bool line in Both){var busy=Open();busy.BoxWaits=true;if(line)busy.pendingTurns.Enqueue(("open chrome",null,0,0));else busy.speakerPending=1;await busy.Say("cancel");Is(!busy.ran.Contains("click cancel"),"cancel ends "+(line?"a request in line":"a sentence that is still being read")+" and presses nothing");}
        var other=Open();other.mode=2;other.session=new();await other.Say("stop");Is(other.live==null,"stop by another voice");
        SpeakerFilter.Same=true;SpeakerFilter.Enabled=false;

        // A close heard two ways asks "Close Chrome?". A yes over another sound can't answer it.
        foreach(var room in Enum.GetValues<Room>())foreach(bool trained in Both){
            string at=room+(trained?", trained voice":", no profile");bool blocked=room!=Room.Quiet && !trained;
            async Task<Popup> Heard(){
                SpeakerFilter.Enabled=trained;Hear(room);var p=Open();p.decoded="close chrome tab";
                p.OnWords("close chrome",true,new float[16000],p.live!.Token);await p.Settle();
                Is(p.heardOpen!=null && p.ran.Count==0,"unsure close asks: "+at);Hear(room);return p;
            }
            var h=await Heard();await h.Say("yes");
            Is(h.ran.Contains("close chrome tab")!=blocked && (h.heardOpen!=null)==blocked,"yes to an unsure close: "+at);
            if(blocked){Is(h.caption==ClickYes && h.cardYes!=null,"unsure close hint: "+at);h.cardYes!();await h.Settle();Is(h.ran.Contains("close chrome tab"),"unsure close by click: "+at);}
            if(blocked){h=await Heard();await h.Say("yes");Hear(room);await h.Say("yes");Is(!h.ran.Contains("close chrome tab"),"a tab by name still needs the click, also after two yeses: "+at);}
            h=await Heard();await h.Say("no");Is(h.ran.Count==0 && h.heardOpen==null,"no to an unsure close: "+at);
            // "The “Save” in the toolbar?" is a question too. A no in either reading never becomes a yes to it.
            foreach(var (live,full,taken) in new[]{("no","Yes.",false),("nope","Yeah.",false),("no","Mm.",false),("yes","Yes.",true),("the one in notes","The one in notes.",true)}){
                SpeakerFilter.Enabled=trained;Hear(room);var g=Open();g.pick=new(Now);g.decoded=full;
                g.OnWords(live,true,new float[16000],g.live!.Token);await g.Settle();
                Is(taken?g.caption!="Okay. Nothing was changed.":g.ran.Count==0 && g.pick==null && g.caption=="Okay. Nothing was changed.",$"best guess heard as “{live}” and “{full}”: {at}, ran={string.Join(",",g.ran)}, “{g.caption}”");
            }
        }
        SpeakerFilter.Enabled=false;
        // Two displays heard for one scroll: the full reading counts, and nothing is asked.
        async Task<Popup> TwoDisplays(string first,string final){
            Hear(Room.Quiet);var p=Open();p.decoded=final;p.OnWords(first,true,new float[16000],p.live!.Token);await p.Settle();Hear(Room.Quiet);return p;
        }
        var pair=await TwoDisplays("scroll down on display two","scroll down on display three");
        Is(pair.ran.Count==1 && pair.ran.Contains("scroll down on display three") && pair.heardOpen==null,"the display of the full reading: "+string.Join("|",pair.ran)+" "+pair.caption);

        // A clear yes that the careful reader took for one other word. Nothing runs on one reading, and the question
        // stays, so the next yes still answers it. Nobody has to say the whole request again.
        Strays=true;
        foreach(string misheard in new[]{"Guess.","Jess.","S."}){
            Hear(Room.Quiet);var p=Open();p.decoded="close chrome tab";
            p.OnWords("close chrome",true,new float[16000],p.live!.Token);await p.Settle();
            p.decoded=misheard;p.OnWords("yes",true,new float[16000],p.live!.Token);await p.Settle();
            Is(p.ran.Count==0 && p.heardOpen!=null,$"a yes misheard as “{misheard}” keeps the question, ran={string.Join(",",p.ran)}");
            await p.Say("yes");Is(p.ran.Contains("close chrome tab"),$"the next yes after “{misheard}” answers it, ran={string.Join(",",p.ran)}");
        }
        // A request of its own in the careful reading still closes the question and goes on. It never counts as the yes.
        {
            Hear(Room.Quiet);var p=Open();p.decoded="close chrome tab";
            p.OnWords("close chrome",true,new float[16000],p.live!.Token);await p.Settle();
            p.decoded="Yes, and open Paint.";p.OnWords("yes",true,new float[16000],p.live!.Token);await p.Settle();
            Is(p.heardOpen==null && p.ran.Count==1 && p.ran[0]=="Yes, and open Paint.","a request of its own closes the question and goes on, ran="+string.Join(",",p.ran));
        }
        Strays=false;

        // A refused close or delete that still waits behind another task. Only it and what follows it go.
        foreach(var (working,waiting,said,left,runs) in new[]{
            ("open paint","delete the note|play music","don't delete the note","",true),("open paint","play music|delete the note","no, don't delete the note","play music",true),
            ("open paint","delete the note","don't delete the note","",true),("open paint","delete the note|play music","don't delete it","",false),
            ("close notepad","close notepad|play music","don't close notepad","",false),("open paint","play music|open word","don't delete the note","play music|open word",true)}){
            SpeakerFilter.Enabled=false;Hear(Room.Quiet);var p=Open();var task=p.session=new();p.mode=2;p.workingText=working;p.priorSpeech=working;
            int n=5;foreach(var next in waiting.Split('|')){p.QueueSpeech(next,null,n++);p.priorSpeech=next;}
            await p.Say(said);
            string rest=string.Join('|',p.pendingTurns.Select(t=>t.words));
            Is(rest==left && task.IsCancellationRequested!=runs && p.ran.Count==0,$"“{said}” during “{working}” with “{waiting}” waiting: left “{rest}”, task {(task.IsCancellationRequested?"stopped":"goes on")}");
        }

        // Push to talk. Readings stop while the words are decoded.
        foreach(var room in Enum.GetValues<Room>())foreach(bool trained in Both)foreach(int decoding in new[]{0,50,250,600,3000}){
            string at=$"{room}{(trained?", trained voice":", no profile")}, {decoding} ms";bool blocked=room!=Room.Quiet && !trained;
            SpeakerFilter.Enabled=trained;Hear(Room.Quiet);var p=new Popup();
            _=p.PushToTalk("turn off wi-fi",Room.Quiet,0);await p.Settle();
            Is(p.windowsOpen.Ask!=null,"push to talk asks: "+at);
            _=p.PushToTalk("yes",room,decoding);await p.Settle();
            Is(p.Done.Contains("wifi off")!=blocked && p.Card==blocked,"push to talk yes: "+at);
            if(blocked){p.Click();await p.Settle();Is(p.Done.Contains("wifi off"),"push to talk click: "+at);}
        }
        // Every way of saying no closes a question, in any room and from any voice.
        string[] refusals=["call it off","call that off","kill it","end it","scrap that","that's enough","enough","no","No.","nope","nah","no thanks","no, don't","no way","don't","Don't do it","don’t do that","please don't","do not do it","do not approve this step","don't approve it","never","not now","not yet",
            "forget it","forget about it","never mind","nevermind","leave it","leave it alone","skip","skip it","abort","reject it","decline","deny","dismiss","I don't want that","I don't want to","I'd rather not","I changed my mind",
            "absolutely not","of course not","better not","no no no","uh, no","okay, forget it","actually don't do it","no wait","close it","go back","drop it","cancel","cancel it","cancel that","stop","stop it","I said no","no thank you","please no","sorry, no","I do not agree"];
        foreach(var room in Enum.GetValues<Room>())foreach(int who in new[]{0,1,2})foreach(bool click in Both)foreach(var no in refusals){
            SpeakerFilter.Enabled=who>0;SpeakerFilter.Same=who<2;Hear(room);
            var p=Open();var card=p.Ask(click);await p.Say(no,settle:3);
            Is(!p.Card && !card.IsCompletedSuccessfully && p.ran.Count==0,$"“{no}”: {room}, {(who==0?"no profile":who==1?"trained voice":"another voice")}, click {click}");
        }
        SpeakerFilter.Enabled=false;SpeakerFilter.Same=true;Hear(Room.Playing);
        foreach(var no in new[]{"no, open the calculator","water them every morning and wait about ten days for the leaves don't do it","I really don't think so"}){
            var p=Open();_=p.Ask(true);await p.Say(no);Is(!p.Card && p.ran.Count==0,"a refusal with other words: "+no);
        }
        foreach(var talk in new[]{"some words from the video","today we are planting tomatoes and beans in a sunny corner","this is not a big garden but there is room for a few more plants","yes","approve this step","go ahead and approve it","sure do it","I know that note"}){
            var p=Open();_=p.Ask(true);await p.Say(talk);Is(p.Card && p.ran.Count==0,"not a refusal: "+talk);
        }

        // A stop beside the PC's sound, then the next request, and the person takes that back at once. The usual reader hears
        // that second stop while the request is still being read.
        foreach(int between in new[]{600,1500,2400}){
            Hear(Room.Quiet);var again=Open();again.session=new();again.mode=2;again.StopOverRoom(true);
            Is(again.session==null && again.Live,"a stop beside the PC's sound ends the task and not listening");
            again.reading=120;again.decoded="open notepad";again.OnWords("open notepad",true,new float[16000],again.live!.Token);
            Clock.Skip(between);again.OnWords("stop",true,new float[8000],again.live!.Token);await again.Settle(25);
            Is(again.ran.Count==0 && again.Live,"a second stop after "+between+" ms takes back the request that was still being read");
        }
        // The usual reader hears the first stop late. That is one stop, and the next request still counts.
        foreach(string twice in new[]{"stop",""}){
            Hear(Room.Quiet);var one=Open();one.session=new();one.mode=2;one.StopOverRoom(true);
            Clock.Skip(700);one.OnWords(twice,true,new float[8000],one.live!.Token);await one.Settle(3);Is(one.Live,"one stop that is heard twice doesn't end listening: "+twice);
            Clock.Skip(300);await one.Say("open notepad");Is(one.ran.Contains("open notepad",StringComparer.OrdinalIgnoreCase),"the next request after one stop: "+twice);
        }
        // The sound ends before the words are decoded.
        Hear(Room.Playing);var slow=Open();await slow.Say("turn off wi-fi");
        Hear(Room.Playing);slow.decoded="yes";slow.OnWords("yes",true,new float[16000],slow.live!.Token);
        Clock.Skip(9000);OtherSound.Rest();Meter(false);await slow.Settle();
        Is(slow.Done.Count==0 && slow.Card,"slow decoding keeps the earlier answer");
        // The same in another language, where the words arrive again without their audio.
        Hear(Room.Playing);slow=Open();await slow.Say("turn off wi-fi");
        Hear(Room.Playing);slow.voice.Language="es";slow.decoded="yes";slow.OnWords("",true,new float[16000],slow.live!.Token);
        Clock.Skip(9000);OtherSound.Rest();Meter(false);await slow.Settle();
        Is(slow.ran.Contains("yes") && slow.Done.Count==0 && slow.Card,"another language keeps the earlier answer");
        // And when an earlier sentence is still being checked.
        Hear(Room.Playing);slow=Open();await slow.Say("turn off wi-fi");slow.speakerTail=Task.Delay(40);
        Hear(Room.Playing);slow.voice.Language="es";slow.decoded="yes";slow.OnWords("",true,new float[16000],slow.live!.Token);
        Clock.Skip(9000);OtherSound.Rest();Meter(false);await slow.Settle();
        Is(slow.ran.Contains("yes") && slow.Done.Count==0 && slow.Card,"waiting keeps the earlier answer");
        Hear(Room.Quiet);slow=Open();await slow.Say("turn off wi-fi");slow.voice.Language="es";await slow.Say("yes");
        Is(slow.Done.Contains("wifi off"),"another language in a quiet room");
        // How long a sound counts.
        Hear(Room.Playing);Clock.Skip(1400);Meter(false);Clock.Skip(1400);Meter(false);
        Is(OtherSound.Within(3000) && !OtherSound.Within(2500),"a sound is remembered for its age");
        Clock.Skip(1600);Is(OtherSound.Within(1),"missing readings count as sound");
        Meter(false);Is(OtherSound.Within(1),"a gap counts as sound");
        OtherSound.Rest();Clock.Skip(60000);Meter(false);Is(!OtherSound.Within(3000),"a closed microphone leaves no gap");
        OtherSound.Check(()=>throw new InvalidOperationException());Is(OtherSound.Within(1),"a failed reading counts as sound");
        // Switching the microphone back on during a task keeps the click.
        Hear(Room.Playing);var back=Open();_=back.Ask(true);back.KeepTaskWithMic();Is(back.reviewCode==0 && back.CodeHint.Text==ClickHint,"the microphone does not turn a click card into a spoken one");
        // An unsure "close chrome" after a delete question. "No" and then "yes" must not reach the delete.
        foreach(var room in Enum.GetValues<Room>())foreach(string first in new[]{"no","what time is it","yes"}){
            Hear(Room.Quiet);var two=Open();await two.Say("delete these files");Is(two.windowsOpen.Direct!=null,"a delete asks first");
            two.AskHeard("close chrome tab",null,900);Hear(room);await two.Say(first);await two.Say("yes");if(two.Card){two.cardYes?.Invoke();await two.Settle();}
            Is(two.windowsOpen.Direct==null && !two.Done.Contains("recycled"),"a yes after another question deletes nothing: "+first+", "+room);
        }
        Hear(Room.Quiet);
        // The button first clears the hint, as TurnMicOff does.
        back.live=null;back.reviewCode=0;back.CodeHint.Text="";back.live=new();back.KeepTaskWithMic();Is(back.reviewCode==0,"off and on again does not either");
        Hear(Room.Quiet);back=Open();_=back.Ask(false);back.KeepTaskWithMic();Is(back.reviewCode!=0,"an ordinary card can be approved by voice again");
        // The click card goes away by itself.
        Hear(Room.Quiet);var late=Open();_=late.Ask(true);Is(late.reviewCode==0 && late.expires>Now,"click card has a time limit");
        // Ordinary requests still run while a video plays.
        Hear(Room.Playing);var plain=Open();await plain.Say("turn on wi-fi");Is(plain.Done.Contains("wifi on"),"an ordinary request still runs");
        await WhileLoading();
        await OneReader();
        Is(HeardRequest.AfterName("And then God View, then open notepad.")=="Godview open notepad." && HeardRequest.AfterName("AND GOD'S VIEW OPEN NOTE PAD")=="Godview OPEN NOTE PAD" && HeardRequest.AfterName("AND GOD VIEW OPEN NOTE PAD")=="Godview OPEN NOTE PAD","the request begins after the name");
        foreach(string s in new[]{"Don't, God View, open notepad.","If you ask God View to open notepad.","Godview, open notepad.","And then we open God View."})Is(HeardRequest.AfterName(s)==s,"stays: "+s);
        Is(HeardRequest.Chrome("Minimize crow.")=="Minimize Chrome." && HeardRequest.Chrome("Search for crow.")=="Search for crow." && HeardRequest.Chrome("Close crow.")=="Close crow." && HeardRequest.Chrome("Open crow pictures.")=="Open crow pictures.","crow is Chrome");
        // A second reading without what a video left around the words.
        Is(HeardRequest.OnlyInFront("You can open Google Chrome.","Open Google Chrome.") && !HeardRequest.OnlyInFront("I will never ever just open Chrome.","Open Chrome.") && !HeardRequest.OnlyInFront("Godview, open Chrome.","Open Chrome."),"a few words in front");
        Is(HeardRequest.OnlyBehind("Scroll down. Yes.","Scroll down.") && !HeardRequest.OnlyBehind("Scroll up.","Scroll down."),"a few words behind");
        foreach(string more in new[]{"No, ","Don't ","Never ","Wait, "})Is(HeardRequest.LosesNo(more+"open Chrome. OPEN CHROME","Open Chrome. Open Chrome."),"never lost: "+more);
        Is(HeardRequest.LosesNo("Open Chrome. Stop. OPEN CHROME","Open Chrome. Open Chrome.") && !HeardRequest.LosesNo("Really stop it. STOP IT","Stop it. Stop it."),"a stop behind it counts, and one that both have is fine");
        // What was said softly is cut away with the video. It still counts.
        foreach(var (first,again) in new[]{("Did you delete the file?","Delete the file."),("How do I delete the file?","Delete the file."),("Close Chrome in an hour.","Close Chrome."),("Delete the file tomorrow.","Delete the file."),("If it rains, close the window.","Close the window."),("Open Chrome, forget it.","Open Chrome."),("You can't open Chrome.","Open Chrome."),("He said you should open Chrome.","Open Chrome."),("Open Chrome or Edge.","Open Chrome."),("Put a meeting for tomorrow at ten AM.","Put a meeting for tomorrow."),("The next video is about how to scroll down.","Scroll down."),("We are going to talk about the weather.","Mute."),("Open the file on my desktop.","Open the file."),("Close all but Chrome.","Close all.")})
            Is(HeardRequest.LosesSense(first,first.ToUpperInvariant().TrimEnd('.','?'),again),"nothing said is lost: "+first);
        Is(HeardRequest.LosesSense("Close Chrome in an hour.","CLOSE CHROME","Close Chrome.") && HeardRequest.LosesSense("Close Chrome.","CLOSE CHROME IN AN HOUR","Close Chrome."),"one reader is enough for a time");
        foreach(var (first,live,again) in new[]{("Lo open Google Chrome.","OPEN GOOGLE CHROME","Open Google Chrome."),("You can open Google Chrome.","YOU CAN OPEN GOOGLE CHROME","Open Google Chrome."),("And pause the video.","AND PAUSE THE VIDEO","Pause the video."),("Really open Chrome.","OPEN CHROME","Open Chrome."),("Scroll down. Yes.","SCROLL DOWN","Scroll down."),("New talent.","NEW TAB","New tab."),("Can you open the calculator, please?","CAN YOU OPEN THE CALCULATOR PLEASE","Can you open the calculator please?")})
            Is(!HeardRequest.LosesSense(first,live,again),"a leftover may go: "+first);
        Is(HeardRequest.WithoutFront("YOU CAN OPEN CHROME","Open Chrome.")=="OPEN CHROME" && HeardRequest.WithoutFront("OPEN CHROME","Open Chrome.")=="OPEN CHROME","the live words begin there too");
        Is(HeardRequest.SameEnd("Lo move the window.","MOVE THE WINDOW") && !HeardRequest.SameEnd("Remind me to call my mother.","REMIND ME TO CALL MY"),"the live words got as far");
        Is(HeardRequest.VolumeUp("Turn the volume on.","TURN THE VOLUME")=="Turn the volume up." && HeardRequest.VolumeUp("Turn the volume on.","TURN THE VOLUME ON")=="Turn the volume on." && HeardRequest.VolumeUp("Turn the sound on.","TURN THE")=="Turn the sound on.","volume up");
        // Somebody softer after a request is left out. What can be the person's own soft words never is.
        string? Alone(string own,string rest,bool far=false,string? live=null)=>Beside.Own(live??(own+" "+rest).ToUpperInvariant().Replace(".","").Replace("?",""),own+" "+rest,own,far);
        foreach(string rest in new[]{"Did you feed the dog yet?","Dinner is almost ready.","It's really cold in here.","What time do we eat?"})Is(Alone("Open YouTube.",rest)=="OPEN YOUTUBE","left out: "+rest);
        foreach(string rest in new[]{"Stop.","No.","Nah.","Don't.","Please don't.","Hang on.","Leave it.","That's wrong.","Oops, wrong one.","Undo that.","Go back.","Halt.","Be quiet.","The other one.","The other one with music.","Later.","Music, I meant.","Rather Netflix.","Tomorrow at five in the morning."})
            foreach(bool far in new[]{false,true})Is(Alone("Open YouTube.",rest,far)==null,$"kept, far={far}: {rest}");
        Is(Alone("Open YouTube.","Stuff it is now.",true,"OPEN YOUTUBE STOP IT NOW")==null,"a stop that only the quick reader has is kept");
        foreach(string own in new[]{"Delete the file.","Close the window.","Type hello Anna.","Send it to Anna."})Is(Alone(own,"How are you doing today?",true)==null,"every word of it counts: "+own);
        Console.WriteLine($"{passed} passed, {failed} failed");
        Environment.Exit(failed==0?0:1);
    }
    // Words that the live reader missed and only the full reading caught.
    static async Task OneReader(){
        // What it learns is written to a file, which must not be the one of the GODVIEW on this PC.
        AppPaths.UseIsolatedLocalDataRoot(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"godview-voice-trust"));
        async Task Once(Popup p,string words,string third="",float loud=0){p.decoded=words;p.voice.Third=third;p.OnWords("",true,Enumerable.Repeat(loud,16000).ToArray(),p.live!.Token);await p.Settle();}
        foreach(var yes in new[]{"yes please","go ahead","yes, turn it off","sure, go ahead"})foreach(var room in Enum.GetValues<Room>()){
            Hear(room);var p=Open();await p.Say("turn off wi-fi");Hear(room);await Once(p,yes,yes);
            Is(p.Done.Contains("wifi off")==(room==Room.Quiet),$"a yes that one reader caught needs a click over other sound: {yes}, {room}");
        }
        foreach(var known in new[]{"pause","mute","new tab","minimize chrome"}){
            Hear(Room.Quiet);Heard.Level=new(.001f);var p=Open();await Once(p,known,"",.001f);Is(p.ran.Count==1,"runs in a quiet room in the known voice: "+known);
            Heard.Level=new(.01f);p=Open();await Once(p,known,"",.001f);Is(p.ran.Count==0,"a much softer voice than the known one does nothing: "+known);
            Hear(Room.Playing);Heard.Level=new(.001f);p=Open();await Once(p,known,"",.001f);Is(p.ran.Count==0,"the known voice over other sound needs a second reader: "+known);Hear(Room.Quiet);
            Heard.Level=null;p=Open();await Once(p,known);Is(p.ran.Count==0,"a voice it doesn't know yet needs a second reader: "+known);
            Hear(Room.Playing);p=Open();await Once(p,known);Is(p.ran.Count==0,"over other sound it needs a second reader: "+known);
            Hear(Room.Playing);p=Open();await Once(p,known,known);Is(p.ran.Count==1,"and runs when that one agrees: "+known);
        }
        // Very soft or from across the room: once is a quiet TV, twice is a person.
        foreach(var known in new[]{"pause","minimize chrome","set a timer for ten minutes"}){
            async Task<int> Twice(string second,long wait,Room room=Room.Quiet,Action<Popup>? between=null){
                Hear(room);Heard.Level=new(.01f);var p=Open();await Once(p,known,known,.001f);if(p.ran.Count!=0)return -1;
                between?.Invoke(p);Clock.Skip(wait);Hear(room);await Once(p,second,second,.001f);return p.ran.Count;
            }
            Is(await Twice(known,4000)==1,"very soft, said again: "+known);
            Is(await Twice("open notepad",4000)==0,"another sentence isn't said again: "+known);
            Is(await Twice(known,40000)==0,"nor is one from long ago: "+known);
            Is(await Twice(known,4000,Room.Playing)==0,"nor one while another app plays: "+known);
            Is(await Twice(known,4000,Room.Quiet,p=>{p.session=new();p.mode=2;})==0,"nothing goes into a running task that way: "+known);
        }
        {
            // A TV that repeats itself all evening must not become the person's loudness.
            Hear(Room.Quiet);Heard.Level=new(.01f);var p=Open();
            foreach(var line in new[]{"pause","open notepad","skip song","play music","minimize chrome","new window"})for(int i=0;i<2;i++){await Once(p,line,"",.001f);Clock.Skip(4000);Hear(Room.Quiet);}
            Is(p.ran.Count==6 && Heard.Level.Usual==.01f,"requests said twice teach no new loudness");
            await Once(p,"new tab","",.001f);Is(p.ran.Count==6,"so one soft line still does nothing");
        }
        foreach(var yes in new[]{"yes","yes please","go ahead","godview, yes"}){
            Hear(Room.Quiet);Heard.Level=new(.01f);var p=Open();var card=p.Ask(false);
            for(int i=0;i<3;i++){p.voice.First=yes;await Once(p,yes,yes,.001f);Clock.Skip(4000);Hear(Room.Quiet);}
            Is(!card.IsCompletedSuccessfully,"a very soft yes approves nothing, however often: "+yes);
        }
        {
            Hear(Room.Quiet);Heard.Level=new(.01f);var p=Open();p.voice.First="Godview, open notepad";await Once(p,"Godview, open notepad","",.001f);Is(p.ran.Count==1,"with its name, once is enough");
            p=Open();p.voice.First="Godview, open the pad";await Once(p,"Godview, open notepad","",.001f);Is(p.ran.Count==0,"but only when both careful readers agree");
            Heard.Level=null;
        }
        foreach(var talk in new[]{"he went to the store","and then we went to paris","turn off wi-fi"})foreach(var room in new[]{Room.Quiet,Room.Playing}){
            Hear(room);var p=Open();await Once(p,talk);Is(p.ran.Count==0,$"half heard talk starts nothing: {talk}, {room}");
            p=Open();await Once(p,talk,talk);Is(p.ran.Count==(room==Room.Quiet || talk.StartsWith("turn")?1:0),$"two readers caught it, and over a video only a request runs: {talk}, {room}");
        }
        foreach(var risky in new[]{"close it","delete the file","quit word","exit chrome"}){Hear(Room.Quiet);var p=Open();await Once(p,risky,risky);Is(p.ran.Count==0 && p.caption.EndsWith('?'),"asks first: "+risky);}
    }
    // What was said while the speech model was still loading.
    // A whole request may end before the live reader has written its last word. The careful reading is carried out as it is.
    static async Task EndedSooner(){
        Strays=true;
        foreach(var whole in new[]{"Scroll down.","Scroll down a little bit.","Scroll up a little.","Go back.","Mute the sound.","Turn the volume up.","Turn the volume up a bit.","Minimize this window.","Go to the next tab.","Next tab.","Open a new tab.","Pause the video.","Skip this song.","What time is it?","Open Spotify.","Open YouTube.","Open Paint.","Open settings.","Open my downloads.","Open File Explorer.","Refresh the page."}){
            string all=whole.TrimEnd('.','?').ToUpperInvariant();
            async Task<string> Ran(string live){
                var p=Open();p.voice.Third=whole;p.decoded=whole;p.OnWords(live,true,new float[16000],p.live!.Token);
                for(int i=0;i<40 && p.ran.Count==0;i++)await p.Settle(1);
                return string.Join(" | ",p.ran);
            }
            string usual=await Ran(all);
            Is(usual!="","runs: "+whole);
            foreach(int n in Enumerable.Range(2,all.Length-2).Where(n=>all[n]==' ' || n%3==0)){
                string live=all[..n].Trim(),got=await Ran(live);
                Is(got.TrimEnd('.')==usual.TrimEnd('.'),$"live \"{live}\", careful \"{whole}\": \"{got}\"");
            }
        }
        Strays=false;
    }
    static async Task WhileLoading(){
        // "Click this" means the place where the pointer was when it was said.
        static void Point(int x)=>Desktop.Pointer=new((IntPtr)7,new(x,50),new(0,0,4000,900),0,9,"Page");
        Hear(Room.Quiet);var p=Open();var load=new TaskCompletionSource();
        Point(100);var follow=p.FollowPointer(load.Task,p.live!.Token);
        await Task.Delay(700);Point(900);await Task.Delay(700);Point(2000);await Task.Delay(700);load.SetResult();await follow;
        Point(3500);
        await p.SayLate("click this",1750);Is(p.pointedAt==100,"pointer from 1.75 s ago: "+p.pointedAt);
        await p.SayLate("click that one",1200);Is(p.pointedAt==900,"pointer from 1.2 s ago: "+p.pointedAt);
        await p.SayLate("click here",60000);Is(p.pointedAt==900 && p.caption.Contains("too late"),"a minute late is skipped: "+p.pointedAt);
        await p.SayLate("click this now",0);Is(p.pointedAt==3500,"live words use the pointer of now: "+p.pointedAt);
        Desktop.Pointer=null;
        // The same words twice are two requests when they waited, and one double reading when they did not.
        Repeats=true;
        Hear(Room.Quiet);p=Open();await p.SayLate("next song",1500);await p.SayLate("next song",1100);
        Is(p.ran.Count==2,"said twice while waiting: "+p.ran.Count);
        Hear(Room.Quiet);p=Open();await p.SayLate("next song",0);await p.SayLate("next song",0);
        Is(p.ran.Count==1,"a double reading of live words runs once: "+p.ran.Count);
        Repeats=false;
        // Another app's sound counts for as long as the words waited: the yes was said over it.
        foreach(var (waited,blocked) in new[]{(0,false),(4000,true)}){
            Hear(Room.Quiet);p=Open();await p.Say("turn off wi-fi");
            Clock.Skip(1000);Meter(true);for(int i=0;i<5;i++){Clock.Skip(1000);Meter(false);}
            await p.SayLate("yes",waited);
            Is(p.Done.Contains("wifi off")!=blocked && p.Card==blocked,$"a yes that waited {waited} ms, over a sound that ended 5 s ago");
        }
        // A stop that waited still stops.
        Hear(Room.Playing);p=Open();var busy=p.session=new();p.mode=2;await p.SayLate("stop",3000);Is(busy.IsCancellationRequested,"a stop that waited ends the task");
        // Settings.
        bool Past(string? words,bool mic,string key="",bool testing=false,bool saved=true){
            p=Open();p.Options.IsVisible=true;p.CloudKey.Password=key;p.network=testing?new():null;p.saves=saved;
            bool past=p.PastSettings(words,mic,1);
            Is(past!=p.Options.IsVisible,"Settings close exactly when the request goes on: "+words);
            Is(past || p.CloudKey.Password==key,"the key stays: "+words);
            Is(past || !saved || p.caption!="","it says why: "+words);
            return past;
        }
        foreach(var known in new[]{"open YouTube","open Chrome","volume up","scroll down","show me more"}){
            Is(Past(known,true),"closes Settings: "+known);
            Is(!Past(known,true,"sk-half-typed") && !Past(known,true,testing:true) && !Past(null,false,"sk-half-typed"),"never while a key is there: "+known);
        }
        foreach(var talk in new[]{"and now the weather","he said open the door","buy it now","yes","don't open YouTube"})Is(!Past(talk,true),"leaves Settings open: "+talk);
        Is(Past(null,false) && Past("what time is it",false),"the microphone button and typing close Settings");
        Is(!Past("open YouTube",true,saved:false),"stays open when the settings could not be saved");
        // The live words and the full reading.
        foreach(var (live,full) in new[]{("you tube","Open YouTube."),("minimise crown","Minimize Chrome.")})Is(!RealStray(live,full),"one request: "+live);
        foreach(var (live,full) in new[]{("hello","Delete.")})Is(RealStray(live,full),"stray speech: "+live+" / "+full);
        // The step log.
        foreach(var step in new[]{"dispatch {X=10,Y=20} host=mybank.example","verified mybank.example","Secret letter.docx","mybank.example opened"})
            Is(StepLog.Kept(step) is {} kept && !kept.Contains("bank") && !kept.Contains("Secret") && !kept.Contains("X="),"the step log leaves out: "+step);
        Is(StepLog.Kept("window sample 3")==null && StepLog.Kept("endpoint samples=16000")=="endpoint samples=16000","ordinary steps stay");
        foreach(var step in new[]{"not meant for me","several requests","own setting","part of a sentence held","input takeover","answer · stopped","control not in the list"})
            Is(StepLog.Kept(step)==step,"the step log names: "+step);
        foreach(var (step,only) in new[]{("site observed mybank.example","site observed"),("skill pick 2 Secret","skill pick"),("another way Secret","another way")})
            Is(StepLog.Kept(step)==only,"the step log cuts off what follows: "+only);
        try{StepLog.Reason(null!);}catch(Exception e){Is(StepLog.Kept(StepLog.Reason(e)) is {} place && place.StartsWith("reason StepLog",StringComparison.Ordinal),"a failure names its place in the code: "+StepLog.Reason(e));}
        try{throw new InvalidOperationException("Secret letter.docx changed.");}catch(Exception e){Is(!StepLog.Reason(e).Contains("Secret"),"never the message");}
    }
    static FileList TwoFiles()=>new(FileRequest.Read("find the pdf I downloaded today",false,DateTime.Now)!,new([new(@"C:\Users\a\Downloads\one.pdf",DateTime.Now,DateTime.Now),new(@"C:\Users\a\Downloads\two.pdf",DateTime.Now,DateTime.Now)],"",true),0,false);
    async Task Ask(bool click){
        session=new();Navigate.IsChecked=false;
        await Review("q","text","Continue",session.Token,click);
    }
}

// Accepts everything without a profile, like the real one. With one, "Same" says whether the voice matches.
sealed class InputTakeoverException(string reason):Exception(reason);
static class SpeakerFilter{internal static bool Enabled,Same=true;internal const string Waiting="";internal static bool Allow(float[] pcm)=>!Enabled || Same;internal static bool Matches(float[] pcm)=>Enabled && Same;}
static class Clock{static long skip;internal static long Now=>Environment.TickCount64+Interlocked.Read(ref skip);internal static void Skip(long ms)=>Interlocked.Add(ref skip,ms);}
// The real jobs are tried in tests/direct-apps.
static class DirectTurns{internal static readonly JobLog Log=new();internal static Func<string,string?>? StampOf=null;}
static class TaskHistoryRules{internal static string? Command(string text)=>null;}static class DelayCommand{internal static (string Action,int N)? Read(string text)=>null;}
static class AppWindows{internal static readonly Dictionary<string,string[]> Programs=new(){["chrome"]=["chrome"],["google chrome"]=["chrome"],["word"]=["winword"],["notepad"]=["notepad"]};}
static class JobPlan{internal static bool Counts(string q)=>false;internal static bool GoesOn(string q)=>false;}
static class TaskLanguage{internal static string Normalize(string q,string language)=>q;}
static partial class Actions{internal static int? SpokenNumber(string q)=>null;}
static class Apps{internal static IReadOnlyCollection<string> HereNames()=>["Notepad","Google Chrome","Spotify","Word"];internal static bool OpensFreely(string name)=>true;internal const bool CatalogReady=true;internal static bool Has(string name)=>name is "discord" or "word" or "spotify" or "steam";internal static IReadOnlyCollection<string> SpokenNames()=>["Notepad","Google Chrome","Spotify","Word"];internal static object? AppRequest(string q)=>null;}
interface IWindowsHardware{void OpenPage(string uri);string Sound();void Unmute();}
sealed class WindowsHardware:IWindowsHardware{
    internal readonly List<string> Done=new();bool muted=true;
    public void OpenPage(string uri){lock(Done)Done.Add("page");}
    public string Sound()=>muted?"Volume 40%, muted":"Volume 40%";
    public void Unmute(){muted=false;lock(Done)Done.Add("unmute");}
    internal static string Plain(string t)=>t;
}
sealed class WindowsDevices(IWindowsHardware hardware){
    Task<string> Do(string what){var done=((WindowsHardware)hardware).Done;lock(done)done.Add(what);return Task.FromResult("done");}
    internal Task<string> SetRadio(bool wifi,bool on,CancellationToken t)=>Do((wifi?"wifi ":"bluetooth ")+(on?"on":"off"));
    internal Task<string> RestartRadio(bool wifi,CancellationToken t)=>Do("restart");
    internal Task<string> ReadRadio(bool wifi,CancellationToken t)=>Task.FromResult("");
    internal Task<string> Media(WindowsControl c,CancellationToken t)=>Do("media");
    internal string Brightness(WindowsControl c,IntPtr w,CancellationToken t){Do("brightness "+c.Amount);return "";}
}
static class Intent{internal static bool IsDiscussion(string q)=>false;internal static bool MicCheck(string q)=>false;}
// Leaves every phrase with "stop" or "cancel" as it is, like the real one.
static class RequestForm{internal static string Normalize(string q)=>q;}
static class ScreenLookup{internal static object? Parse(string q)=>null;}
static class VisualMemory{internal static bool Reference(string q)=>false;}
sealed record VideoGoal(string Mode){internal static object? Read(string q,bool open)=>null;internal static string Clean(string q)=>q.ToLowerInvariant().Trim('.',' ');}
static class AppKnowledge{internal static string SpeechName(string q)=>q;}
public static partial class Desktop{
    internal static string CloseRequested(IntPtr h,string what,CancellationToken t){Popup.Closing?.Invoke();return "Closed.";}
    internal static Pointing? Pointer;
    internal static Pointing? PointNow()=>Pointer is {} p?p with{At=Clock.Now}:null;
    internal static object? ScrollRequest(string q)=>q.Contains("scroll")?q:null;
    internal static bool RequiresQueuePoint(string q)=>false;
    internal static bool NeedsControlIdentity(string q)=>false;
    static ControlIdentity? ReadControl(Pointing point)=>null;
    internal static nint TargetOrSeen(nint window)=>window;static string? RequestedMonitor(string q)=>null;static string Composed(string s)=>s;
    internal static bool RecoveryRequest(string q)=>false;
    internal static bool UpdateCheck(string q)=>false;
    
    internal static bool InSettings(IntPtr h)=>false;
    internal static bool Browser(IntPtr h)=>false;internal static bool MakesTitles(IntPtr h)=>false;
    internal static bool AtPointer(string q)=>false;
    internal static IntPtr Target(IntPtr window)=>window;
    internal static string Name(IntPtr window)=>"";
}
