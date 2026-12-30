namespace DrewOrbit;

// Answers GODVIEW's questions through the app's own turn-taking code. Fixed texts
// stand in for the two recognizers. No window, microphone, model or input.
partial class Popup{
    internal sealed class Ears{internal string Language="en",WhisperModel="default";internal bool RecentOutput;internal Task<string> Whisper(float[] pcm,CancellationToken t)=>Task.FromResult("");}
    static class PhraseGuard{internal static bool Lasting(string s)=>false;} // Has its own test.
internal sealed class Plans{internal void Reset(){}}
    readonly Ears voice=new();readonly Plans predictions=new();
    void KeepEarlyAnswer(string words){} void ObserveScreen(string words){} // Reading ahead for questions about the screen.
    static readonly bool check=false;
    static long Now=>Clock.Now;
    CancellationTokenSource? session,live,holdOwner;
    bool standby,decodeFailed;
    // The second check has its own test.
    readonly bool secondLook=false;bool AnswersSecondLook(string words,float[] samples,CancellationToken t)=>false;
    int mode,phrase,matching,speakerPending,speechEpoch,reviewCode;
    string heard="",echo="",earlyDone="",lastLive="",stopPrefix="",caption="",decoded="",workingText="";
    long echoEnd,issuedAt,holdStarted;
    Desktop.Pointing? spokenPoint;SpeechDraft? draft;
    TaskCompletionSource? pausedTask,possibleStop;Task? checkingEndpoint;long negativeUntil;bool negativeNeedsVerb;CancellationTokenSource? negativeSession;Task speakerTail=Task.CompletedTask;
    bool Live=>live!=null;
    readonly List<string> ran=new();
    async Task<string> Refine(float[] s,CancellationToken t){await Task.Delay(5,t);return decoded;}
    void Flow(int id,string stage){}
    void CutReply(){}void DropReplyAsk(){}
    void Caption(string t)=>caption=t;
    void NotHeard(HearReason why,string? words=null)=>caption=BarStory.Text(why);
    bool BarShowsWords=>false;static bool BarHides(string words)=>false;static bool ScreenHides(string words)=>false;void BarHears(string words,bool careful=false,bool whole=false){}
    static string Tidy(string quick)=>quick;
    static bool ExactOn=>false;
    string? ScreenWords(string quick,bool final)=>quick;
    void Home(string? a=null,string? b=null)=>caption=a??"";
    void State(int next,string? label=null)=>mode=next;
    void EndTurn(){var ending=session;session=null;ending?.Cancel();pausedTask=null;mode=0;}
    void StopSession(){ResetTurns();live?.Cancel();live=null;EndTurn();}
    void Cancel(object s,EventArgs e)=>StopSession();
    void Run(string text,bool conversationOnly=false,bool fromMic=false,Desktop.Pointing? point=null,int turn=0){
        var asked=TakeReply(fromMic,turn);EndTurn();var current=session=new();mode=2;ran.Add(text);
        last=Finish();
        async Task Finish(){
            try{answer=await WindowsTurn(text,0,asked,current.Token)??"";}catch(OperationCanceledException){}
            if(session==current)EndTurn();
        }
    }
    Task last=Task.CompletedTask;string answer="";
    // Questions from everyday requests, in place of the windows and files they would touch.
    sealed record NamedAsk(string Question);
    Task<string> RunNamedWindow(NamedAsk ask,CancellationToken token){Did("closed");return Task.FromResult("Closed.");}
    // The files stand-in records what would open.
    sealed class Shelf(Popup owner){internal string? Open(FoundFile file){owner.Did("open "+file.FileName);return null;}}
    Shelf files=>new(this);
    void Did(string what){lock(Done)Done.Add(what);}
    // Word is open and closes without a question of its own.
    async Task<string?> NamedWindowTurn(string q,IntPtr target,CancellationToken token,bool click=false){
        if(q!="close word")return null;
        if(click)await Review(q,"Close Word?","Close",token,true);
        Did("closed");return "Closed.";
    }
    static Task<string?> CloseTurn(string q,IntPtr target,CancellationToken token)=>Task.FromResult<string?>(null);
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
    static Task<string?> UndoReply(string q,string cmd,WindowsOpen open,CancellationToken token)=>Task.FromResult<string?>(null);
    static Task<string> FilesTurn(string q,FileRequest wanted,CancellationToken token)=>throw new NotSupportedException();
    static Task<bool?> NamesSomethingElse(string q,string cmd,CancellationToken token)=>Task.FromResult<bool?>(false);
    static Task<string> Playback(VideoGoal goal,string q,IntPtr target,Desktop.Pointing? point,CancellationToken token)=>throw new NotSupportedException();
    static Task<string> Operate(string q,IntPtr target,CancellationToken token,int trace)=>throw new NotSupportedException();
    static void Attach(int kind){}
    static bool MuteMic(bool spoken=false)=>false;
    static void Hearing(string words,bool final){}
    static void Typing(object? s,EventArgs? e){}
    static void RefreshPill(){}
    static string OfferFiles(FileList list)=>"Which one should I open?";
    void StopSaid(string words)=>Cancel(this,EventArgs.Empty);
    // The small card and its Yes button.
    Action? cardYes;
    void Notice(string text,string more,string button,Action yes)=>cardYes=yes;
    void ClearCard()=>cardYes=null;
    static void ConsiderEarly(string words,CancellationToken token){}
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
    static bool StraySpeech(string live,string decoded)=>false;
    static string? SelectionConflict(string live,string decoded)=>null;
    static bool SuppressRepeat(string a,string b,long c,string d,string e,bool f,bool g)=>false;
    static bool NumberRequest(string q)=>false;
    static bool Wake(string q)=>false;
    static bool SleepMic(string q)=>false;
    static void Thread(string a,string b){}
    static void Predict(string words,CancellationToken token){}
    static void ObserveControls(IntPtr window){}
    static void Park(bool sleep)=>throw new NotSupportedException();
    static Task HearOverSpeech(string words,float[] pcm,CancellationToken t)=>throw new NotSupportedException();
    static Task RecoverMissed(Task<string> decode,int id,CancellationToken t)=>throw new NotSupportedException();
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

    static async Task Main(){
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
                ("closing an app","yes",_=>new(null,0,null,false,new NamedAsk("Close Word?"))),
                ("an everyday step","yes",x=>new(null,0,null,false,Each:new("Press Enter?",_=>{x.Did("pressed");return Task.FromResult("Pressed.");}))),
                ("opening a found file","the first one",_=>new(null,0,null,false,Files:TwoFiles())),
                ("moving files to the Recycle Bin","yes",_=>new(null,0,null,false,Direct:new("Move 2 files to the Recycle Bin?"))),
                ("naming the app to close","word",_=>new(null,0,null,false,CloseWhat:true)),
                ("closing this window","this window",_=>new(null,0,null,false,CloseWhat:true))}){
                Hear(room);p=Open();var owner=p;Closing=()=>owner.Did("closed");p.Ask(ask(p),45);await p.Say(say);
                Is((p.Done.Count>0)!=blocked && p.Card==blocked,what+": "+at);
                if(blocked){p.Click();await p.Settle();Is(p.Done.Count>0,what+" by click: "+at);}
                Hear(room);p=Open();p.Ask(ask(p),45);await p.Say("no");
                Is(p.Done.Count==0 && !p.Card,what+" refused: "+at);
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
        string[] tried=["Own","Ask","Window","Pages","Fix","Named","Files","Each","CloseWhat","Click","Direct"];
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
            if(blocked){Is(h.caption==ClickHint,"unsure close hint: "+at);h.cardYes!();await h.Settle();Is(h.ran.Contains("close chrome tab"),"unsure close by click: "+at);}
            h=await Heard();await h.Say("no");Is(h.ran.Count==0 && h.heardOpen==null,"no to an unsure close: "+at);
        }
        SpeakerFilter.Enabled=false;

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

        // Undo in File Explorer would take back something older.
        Hear(Room.Quiet);var made=Open();await made.Say("hello");DirectTurns.Log.Add(new("",[],[new("move","a","b")],false,"Moved “a” to “Documents”."));await made.Say("undo that");
        Is(made.answer.StartsWith("I can’t undo my own changes") && made.answer.EndsWith("Moved “a” to “Documents”."),"undo right after a job: "+made.answer);await made.Say("undo that");Is(made.answer=="","only right after it");
        Desktop.Folder=true;await made.Say("undo that");Is(made.answer.StartsWith("I can’t undo my own changes"),"or whenever a folder is in front");Desktop.Folder=false;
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
        Console.WriteLine($"{passed} passed, {failed} failed");
        Environment.Exit(failed==0?0:1);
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
static class TaskLanguage{internal static string Normalize(string q,string language)=>q;}
static partial class Actions{internal static int? SpokenNumber(string q)=>null;}
static class Apps{internal static object? AppRequest(string q)=>null;}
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
sealed record VideoGoal(string Mode){internal static object? Read(string q,bool open)=>null;}
static class AppKnowledge{internal static string SpeechName(string q)=>q;}
public static partial class Desktop{
    internal static string CloseRequested(IntPtr h,string what,CancellationToken t){Popup.Closing?.Invoke();return "Closed.";}
    internal static Pointing? PointNow()=>null;
    internal static bool RequiresQueuePoint(string q)=>false;
    internal static bool NeedsControlIdentity(string q)=>false;
    static ControlIdentity? ReadControl(Pointing point)=>null;
    internal static bool LastingEffect(string t)=>false;
    internal static bool RecoveryRequest(string q)=>false;
    internal static bool UpdateCheck(string q)=>false;
    internal static bool Folder;internal static bool FolderWindow(IntPtr h)=>Folder;
    internal static bool InSettings(IntPtr h)=>false;
    internal static bool Browser(IntPtr h)=>false;
    internal static bool AtPointer(string q)=>false;
    internal static IntPtr Target(IntPtr window)=>window;
    internal static string Name(IntPtr window)=>"";
}
