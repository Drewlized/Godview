using System.Collections.Generic;

namespace DrewOrbit;

// Only count published display sets. A busy timer tick is not a new frame.
internal sealed class PanelCadence{
    const int WindowMs=5000;
    readonly Queue<long> published=new();
    long? first;
    void Prune(long now){
        while(published.TryPeek(out long at) && now-at>=WindowMs)published.Dequeue();
    }
    internal void Record(long now){
        lock(published){
            first??=now;
            Prune(now);
            published.Enqueue(now);
        }
    }
    internal double? Rate(long now){
        lock(published){
            Prune(now);
            return first is long start && now-start>=WindowMs ? published.Count*1000d/WindowMs : null;
        }
    }
    internal void Reset(){
        lock(published){published.Clear();first=null;}
    }
}
