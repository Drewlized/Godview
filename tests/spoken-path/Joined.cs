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
    static readonly string workingText="";static void DropWaitingParts(){}static void CutReply(){}readonly VoiceOnset onset=new();static void NotePhrase(int id,float[] audio){}static void DropParts(){}static readonly bool PickOpen=false,ExactOn=false;static void WordDuringOpening(string words){}static string Tidy(string words)=>words;static bool AnswersSecondLook(string words,float[] audio,CancellationToken token)=>false;static void KeepEarlyAnswer(string words){}static void ObserveScreen(string words){}static bool ScreenHides(string words)=>false;static void DropReplyAsk(){}
    static void HearCalm(bool final,float[] samples){}static void BindCalm(float[] samples){}static string Soon(TimeSpan wait)=>"";readonly PartHealth readerPart=new(TimeProvider.System,3,5,30,120,600);
    // The window in front of the test for lists of presses. As in KnownTurn, without reading a real one.
    static readonly string[] screen=["File","Music","Library","View","List view","Grid view","Home","Downloads","Settings","Display","Sound","Photos","Calendar","Recent","Family photos","Bluetooth & devices","Personalization","Documents","Pictures","Videos","Edit"];
    bool listed;partial void MoreOfList(ref string words){if(listed)words=FastAsked.More(words);}
    async Task EndsWithList(SpeechDraft pause,float[] samples,CancellationToken token){
        if(Environment.GetEnvironmentVariable("LISTS")=="0")return;
        try{
            string said=AssistantAddress.Body((await pause.Text.WaitAsync(token)).Trim());
            if(!FastAsked.Possible(said) || NeedsCompleteSpeech(said) || SpokenRepair.Dangling(said) || session!=null || !FastAsked.Whole(said,screen))return;
            listed=true;pause.WholeList=true;engine.WholeList=samples;
        }catch(OperationCanceledException){}
    }
    bool MuteMic(bool spoken=false){Ran.Add("MICROPHONE OFF");return true;}
}
