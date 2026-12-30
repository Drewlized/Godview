namespace DrewOrbit;

// Times are elapsed monotonic milliseconds since the scroll was dispatched.
internal sealed class ScrollSettlement{
    internal const long LimitMs=1140;
    const long StableMs=120;
    const long WheelMinimumMs=660;
    double? last;
    long unchangedSince;

    internal bool Observe(double position,bool moved,bool wheel,long elapsed){
        if(last==null || last.Value!=position){last=position;unchangedSince=elapsed;}
        return moved && elapsed<LimitMs && elapsed-unchangedSince>=StableMs && (!wheel || elapsed>=WheelMinimumMs);
    }
}
