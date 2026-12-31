namespace DrewOrbit;

// Stand-ins for the parts of Godview that need Windows. Popup's own code comes from src/LivePlanner.cs.
record Intent(string Kind,string Value=""){
    internal static List<string> Asked=[];
    internal static int ModelMs=60;
    internal static bool Slept; // During the next question to the model.
    internal static bool IsDiscussion(string t)=>false;
    internal static bool MicCheck(string t)=>false;
    internal static async Task<Intent> Resolve(Brain brain,string text,string recent,string window,CancellationToken token){
        Asked.Add(window);await Task.Delay(ModelMs,token);token.ThrowIfCancellationRequested();
        if(Slept){Slept=false;throw new LateRequestException(RequestMoment.Slept);}
        return new("app",text+" #"+Asked.Count);
    }
}
class Brain{internal string? Online;internal string ActiveModel="4B",Profile="Balanced";internal bool Ready=true;}
static class ModelSafety{internal const string Qwen4="Q",Qwen4Cpu="QC";}
static class Actions{internal static string CommandText(string t)=>t;}
static class Apps{internal static void WarmCatalog(){}}
static class AssistantAddress{internal static string Body(string t)=>t;internal static bool Discussion(string t)=>false;}
enum StopReason{NotInFront}
class InputTakeoverException(string m,StopReason r):Exception(m){internal StopReason Reason=>r;}
class SpeechDraft{internal Task<string> Text=Task.FromResult("");}
static class Desktop{
    internal static string Title="Page",Labels="Play | Next";
    internal static int ReadMs=5,Reads;
    internal static string Name(IntPtr h)=>Title;
    internal static string VisibleLabels(IntPtr h){Interlocked.Increment(ref Reads);string now=Labels;Thread.Sleep(ReadMs);return now;}
    internal static IntPtr Target(IntPtr h)=>7;
    internal static string? AnswerChoice(string a,object b)=>null;
    internal static object? ContinueOnTab(string a)=>null;
    internal static bool VisualCardRequest(string a)=>false;
    internal static object? ToolbarIntent(string a)=>null;
    internal static object? PageIntent(string a)=>null;
    internal static bool AtPointer(string a)=>false;
    internal static string DirectLabel(string a)=>"";
    internal static object? Destination(string a)=>null;
}
public partial class Popup{
    bool SkipForecast=>false;
    // The clock is moved by hand.
    internal static long Now;
    bool AnswerEarly(string words,CancellationToken token)=>false; Task<bool> EarlyAnswerHolds()=>Task.FromResult(true);
    bool Live=true,check=false,standby=false,mini=false;
    object? numberBoard=null,pendingChoice=null,session=null;
    int mode=0,attach=0,phrase=0;
    IntPtr previous=0;
    string recent="",heard="",earlyDone="";
    string LastFor(string request)=>LastExchange.For(request,recent,true);
    readonly Brain brain=new();
    CancellationTokenSource? live=new();
    SpeechDraft? draft=null;
    (string Text,int _) Answer;
    void Caption(string t){}
    bool BarShowsWords=>false; static bool ScreenHides(string words)=>false; void BarHears(string words,bool careful=false,bool whole=false){}
    bool IsEcho(string t)=>false;
    bool KnownAction(string t)=>false;

    internal void Observe()=>ObserveControls(7);
    internal void Say(string words,bool pause=false)=>Predict(words,live!.Token,pause);
    internal async Task<string> Final(string words)=>(await RouteSpoken(words,7,default)).Value;
    internal void Talked(string what)=>recent=what;
}
