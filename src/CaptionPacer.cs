namespace DrewOrbit;

// Partial speech and streamed replies can change many times a second. Long lines
// are drawn at most once per interval. The newest one always gets its turn, so a
// final answer or an error is never lost behind an earlier line.
internal sealed class CaptionPacer{
    internal const int Interval=80,Long=45;
    long last;
    bool shown;
    (string Text,int State)? waiting;

    // Zero means draw now. Otherwise ask again with Due after this many milliseconds.
    internal int Offer(string text,int state,long now){
        long left=shown?last+Interval-now:0;
        if(text.Length<=Long || left<=0){
            waiting=null;last=now;shown=true;return 0;
        }
        waiting=(text,state);
        return (int)System.Math.Min(left,Interval);
    }
    internal (string Text,int State)? Due(long now){
        if(waiting==null || now<last+Interval)return null;
        var next=waiting;waiting=null;last=now;
        return next;
    }
    internal void Clear()=>waiting=null;
}
