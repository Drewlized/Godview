namespace DrewOrbit;

// Times are elapsed monotonic milliseconds since the scroll was dispatched.
internal sealed class ScrollSettlement{
    // A long list can start moving late. Only after something moved it may take a little longer to come to rest.
    // Nothing is ever sent twice.
    const long NoMotionMs=1140;
    internal const long LimitMs=1800;
    bool sawMotion;
    internal bool CanPoll(long elapsed)=>elapsed<(sawMotion?LimitMs:NoMotionMs);
    /// <summary>It moved again after it seemed to rest. The longer time stays.</summary>
    internal void Again()=>last=null;
    const long StableMs=120;
    const long WheelMinimumMs=660;
    double? last;
    long unchangedSince;

    internal bool Observe(double position,bool moved,bool wheel,long elapsed){
        if(!CanPoll(elapsed))return false;
        sawMotion|=moved;
        if(last==null || last.Value!=position){last=position;unchangedSince=elapsed;}
        return moved && elapsed-unchangedSince>=StableMs && (!wheel || elapsed>=WheelMinimumMs);
    }
}
