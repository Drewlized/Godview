using System.Threading;

namespace DrewOrbit;

// Runs the screen index only around speech. A sound starts one round of looking,
// which ends by itself. Between rounds nothing runs, so silence costs nothing.
internal sealed class SceneTrigger{
    // Long enough for the last words to be read and the request to begin.
    internal const long Tail=4000;
    // How long after the last round the pictures in memory are dropped.
    internal const int KeepMs=120_000;
    long soundAt=long.MinValue/2;
    int running;
    // From any thread. True means that the caller must start a round.
    internal bool Sound(long now){
        Interlocked.Exchange(ref soundAt,now);
        return Interlocked.CompareExchange(ref running,1,0)==0;
    }
    internal bool More(long now)=>now-Interlocked.Read(ref soundAt)<Tail;
    // Ends a round. False means that a sound arrived meanwhile and the round goes on.
    internal bool End(long now,bool stopped){
        Interlocked.Exchange(ref running,0);
        return stopped || !More(now) || Interlocked.CompareExchange(ref running,1,0)!=0;
    }
}
