namespace DrewOrbit;

// Used on the audio settings dispatcher. Device notifications can arrive while
// a preview or local speech check is using the current endpoint selection.
internal sealed class EndpointRefreshQueue
{
    internal bool Pending { get; private set; }
    internal void Changed()=>Pending=true;
    internal bool TakeWhenIdle(bool busy)
    {
        if(busy || !Pending)return false;
        Pending=false;
        return true;
    }
}
