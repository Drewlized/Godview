using System.Threading;

namespace DrewOrbit;

// "Shhh" ends the talking and nothing else. The answer stays on the screen, a job goes on,
// and the microphone stays on. "Stop" still stops everything.
public partial class Popup{
    internal const int HushWords=2500;
    long hushedAt=long.MinValue/2;
    // Comes from the microphone's own thread.
    // Ending the voice runs what waits for it, so that happens elsewhere.
    void Hushed(){Interlocked.Exchange(ref hushedAt,Now);System.Threading.Tasks.Task.Run(voice.Hush);}
    partial void DropHush(string words,bool final,ref bool taken)=>taken=taken || OnlyHush(words,final);
    bool OnlyHush(string words,bool final){
        bool just=Now-Interlocked.Read(ref hushedAt)<HushWords;
        if(!just && !voice.RecentOutput || mode==4 || standby || !HushEar.Hushes(words,just))return false;
        if(!just)Hushed();
        Hearing(words,final);
        if(final){heard="";phrase++;spokenPoint=null;DropDraft();predictions.Reset();}
        return true;
    }
}
