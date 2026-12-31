namespace DrewOrbit;
// Stands in for parts of the app that this test has no window, speakers or running task for.
partial class Popup{
    static bool SoundWithin(float[] audio,int late=0)=>false;
    const int MostReading=12;
    static bool Other=Environment.GetEnvironmentVariable("OTHER")=="1"; // Another app plays sound.
    static bool OtherSoundDuring(float[] audio)=>Other;
    static bool TrustsVoice(float[] audio,bool matched)=>true;
    static void StampTurn(int id,float[] audio){}
    readonly HashSet<int> clickTurns=new();
    const string ClickHint="";sealed class Label{internal string Text="";}static readonly Label CodeHint=new();
    static readonly bool WindowsQuestionOpen=false;
    static void DropWaitingParts(){}
    bool earlierSound;
    static string? ScreenWords(string quick,bool final)=>quick;
    static void BarHears(string words){}
    static readonly bool BarShowsWords=false;
    static void Hearing(string words,bool final){}
    static bool Refuses(string words)=>false;static bool OnlyRefuses(string words)=>false;static void Refused(){}
    void StopSaid(string words)=>Cancel(this,new());
    // Added since: a list with parts still to come, the job's own words, the reply, and the first sound of the voice.
    static void DropParts(){}static bool AnswersSecondLook(string words,float[] audio,CancellationToken token)=>false;
    // Dictation, live mode, jobs shown once and the first look at the screen are off here.
    static readonly bool Dictating=false,ExactOn=false,LiveModeOn=false,JobListening=false;
    static bool DictationWords(string words,bool final,float[] samples,CancellationToken token)=>false;static bool GlideHears(string words,bool final)=>false;
    static bool CancelsBox(string words)=>false;static bool ScreenHides(string words)=>false;static string Tidy(string words)=>words;static string Soon(TimeSpan wait)=>"soon";
    static void DropDictation(){}static void HearCalm(bool final,float[] samples){}static void BindCalm(float[] samples){}static void WordDuringOpening(string words){}
    static void NotePhrase(int id,float[] samples){}static void ExpectRequest(){}static void KeepEarlyAnswer(string words){}static void ObserveScreen(string words){}
    sealed class First{internal void Hear(int sentence,bool begins){}internal void Renew(){}}static readonly First moment=new();
    sealed class Rested{internal bool Resting=false;internal DateTimeOffset Until=default;}static readonly Rested readerPart=new();
    // The window in front of the test for lists of presses. As in KnownTurn, without reading a real one.
    static readonly string[] named=["File","Music","Library","View","List view","Grid view","Home","Downloads","Settings","Display","Sound","Photos","Calendar","Recent","Family photos","Bluetooth & devices","Personalization","Documents","Pictures","Videos","Edit"];
    bool listed;partial void MoreOfList(ref string words){if(listed)words=FastAsked.More(words);}
    async Task EndsWithList(SpeechDraft pause,float[] samples,CancellationToken token){
        if(Environment.GetEnvironmentVariable("LISTS")=="0")return;
        try{
            string said=AssistantAddress.Body((await pause.Text.WaitAsync(token)).Trim());
            if(!FastAsked.Possible(said) || NeedsCompleteSpeech(said) || SpokenRepair.Dangling(said) || session!=null || !FastAsked.Whole(said,named))return;
            listed=true;pause.WholeList=true;engine.WholeList=samples;
        }catch(OperationCanceledException){}
    }
    bool MuteMic(bool spoken=false){Ran.Add("MICROPHONE OFF");return true;}
}
