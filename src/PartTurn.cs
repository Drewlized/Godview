using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace DrewOrbit;

// Restarts only the part that keeps failing, and says so in one line. Stopping never goes
// through any of this: the key, the button and the tray only cancel.
public partial class Popup
{
    const string VoiceLine="My voice stopped working, so I’m answering in text and restarting it.",
        ReaderLine="My speech reader stopped working, so I’m restarting it.",
        ScreenLine="Taking pictures of the screen got stuck, so I restarted it.",
        MicLine="The microphone stopped working. I’ll keep trying, less and less often.",
        FaultLine="Something in Godview failed, so I stopped what I was doing. You can go on.";
    readonly PartHealth voicePart=new(TimeProvider.System,3,30,120,600);
    readonly PartHealth readerPart=new(TimeProvider.System,3,5,30,120,600);
    readonly PartHealth windowPart=new(TimeProvider.System,5,60);

    internal static string Soon(TimeSpan wait)=>wait.TotalSeconds switch{<=10=>"in a few seconds",<=90=>$"in about {Math.Ceiling(wait.TotalSeconds/10)*10:0} seconds",_=>$"in about {Math.Ceiling(wait.TotalMinutes):0} minutes"};
    static readonly int[] MicRests=[15000,30000,60000,120000,300000];
    internal static int MicWait(int attempt)=>attempt<MicRetries.Length?MicRetries[attempt]:MicRests[Math.Min(attempt-MicRetries.Length,MicRests.Length-1)];
    TaskCompletionSource? micAgain;
    // True when the PC woke up meanwhile. Then the microphone is tried at once, and quickly again.
    async Task<bool> MicPause(int wait,CancellationToken token){
        var again=micAgain=new(TaskCreationOptions.RunContinuationsAsynchronously);
        var pause=Task.Delay(wait,token);
        if(await Task.WhenAny(pause,again.Task)==again.Task)return true;
        await pause;return false;
    }
    // The microphone works, but what reads it may not. Missing files can't be repaired by trying again.
    static bool MicMayReturn(Exception ex)=>ex is not (FileNotFoundException or InvalidDataException or UnauthorizedAccessException or OutOfMemoryException);
    async Task<Streaming> FreshRecognizer(Streaming old){
        recognizer=null;
        try{
            var fresh=await StartRecognizer();
            _=Task.Run(old.Dispose);
            return fresh;
        }catch(Exception e)when(e is not OutOfMemoryException){recognizer=Task.FromResult(old);return old;}
    }

    void VoiceFailed(){
        if(!voicePart.Failed())return;
        _=voice.RestartVoice();Flow(phrase,"voice restarted");
        Caption(VoiceLine);
    }
    void ReaderFailed(Exception error){
        // A file that is missing needs the person, not a restart.
        for(Exception? e=error;e!=null;e=e.InnerException)if(e is FileNotFoundException)return;
        if(!readerPart.Failed() && error is not TimeoutException)return;
        Voice.RestartReader();Flow(phrase,"speech reader restarted");
        Caption(ReaderLine);
    }

    // One bad moment in the window must not end Godview. What it was doing ends, because nobody
    // knows how far it came. When it keeps happening, closing is more honest.
    void GuardWindow(){
        Dispatcher.UnhandledException+=Fault;
        Closed+=(_,_)=>Dispatcher.UnhandledException-=Fault;
    }
    void Fault(object sender,DispatcherUnhandledExceptionEventArgs e){
        if(e.Exception is OutOfMemoryException || !loaded || windowPart.Failed())return;
        e.Handled=true;Flow(phrase,"unexpected fault "+e.Exception.GetType().Name);
        try{EndTurn();Caption(FaultLine);}catch(Exception){e.Handled=false;}
    }
}
