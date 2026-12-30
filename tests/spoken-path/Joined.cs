namespace DrewOrbit;
// Stands in for parts of the app that this test has no window, speakers or running task for.
partial class Popup{
    static bool SoundWithin(float[] audio,int late=0)=>false;
    const int MostReading=12;
    sealed class Onset{internal void Known(){}}static readonly Onset onset=new();
    static readonly bool Other=Environment.GetEnvironmentVariable("OTHER")=="1"; // Another app plays sound.
    static bool OtherSoundDuring(float[] audio)=>Other;
    static bool TrustsVoice(float[] audio,bool matched)=>true;
    static void StampTurn(int id,float[] audio){}
    readonly HashSet<int> clickTurns=new();
    const string ClickHint="";sealed class Label{internal string Text="";}static readonly Label CodeHint=new();
    static readonly bool WindowsQuestionOpen=false;
    bool earlierSound;
    static string? ScreenWords(string quick,bool final)=>quick;
    static void BarHears(string words){}
    static readonly bool BarShowsWords=false;
    static void Hearing(string words,bool final){}
    static bool Refuses(string words)=>false;static bool OnlyRefuses(string words)=>false;static void Refused(){}
    void StopSaid(string words)=>Cancel(this,new());
    bool MuteMic(bool spoken=false){Ran.Add("MICROPHONE OFF");return true;}
}
