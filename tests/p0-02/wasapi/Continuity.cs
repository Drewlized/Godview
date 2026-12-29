// Single consumer. A gap invalidates the entire current utterance.
// Only an explicit new utterance boundary can restore eligibility.
internal sealed class Continuity
{
    long generation=-1,next;
    internal bool Valid {get;private set;}
    internal void Begin(long stream,long firstFrame)
    {
        if(stream<0 || firstFrame<0 || stream<generation)throw new ArgumentOutOfRangeException();
        generation=stream;next=firstFrame;Valid=true;
    }
    internal bool Accept(long stream,long firstFrame,int frames,bool discontinuity=false)
    {
        if(stream!=generation)return false;
        if(discontinuity || frames<=0 || firstFrame!=next || firstFrame>long.MaxValue-frames)
        {Valid=false;return false;}
        next=firstFrame+frames;
        return Valid;
    }
    internal void Invalidate()=>Valid=false;
}
