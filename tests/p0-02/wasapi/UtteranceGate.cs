// Single serialized owner; no action dispatch. Session IDs must be unique.
internal readonly record struct UtteranceTicket(Guid Session,long Generation,long Utterance,long Revision,long Start,long End);
internal sealed class UtteranceGate
{
    readonly Guid session=Guid.NewGuid();
    long generation=-1,utterance,revision,start,end;
    bool valid,final;
    internal void Begin(long stream,long first)
    {
        if(stream<0 || stream<generation || first<0)throw new ArgumentOutOfRangeException();
        generation=stream;utterance=checked(utterance+1);revision=0;start=end=first;valid=true;final=false;
    }
    internal UtteranceTicket Issue(long last)
    {
        if(!valid || final || last<=start || last<end)throw new InvalidOperationException();
        end=last;revision=checked(revision+1);
        return new(session,generation,utterance,revision,start,end);
    }
    internal void Invalidate()=>valid=false;
    internal bool AcceptFinal(UtteranceTicket ticket)
    {
        if(!valid || final || revision==0 || ticket!=new UtteranceTicket(session,generation,utterance,revision,start,end))return false;
        final=true;return true;
    }
}
