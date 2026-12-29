// Single producer / single consumer. Lock protects indices and copies.
// No allocations after construction; overflow rejects newest frames.
internal sealed class FrameRing
{
    readonly byte[] buffer;
    readonly int alignment;
    readonly object gate=new();
    int read,write,count;
    internal long DroppedFrames {get;private set;}
    internal FrameRing(int frames,int blockAlign)
    {
        if(frames<=0 || blockAlign<=0)throw new ArgumentOutOfRangeException();
        alignment=blockAlign;
        buffer=new byte[checked(frames*blockAlign)];
    }
    internal int Write(ReadOnlySpan<byte> source)
    {
        if(source.Length%alignment!=0)throw new ArgumentException("Partial frame");
        lock(gate){
            int n=Math.Min(source.Length,buffer.Length-count);
            int first=Math.Min(n,buffer.Length-write);
            source[..first].CopyTo(buffer.AsSpan(write));
            source.Slice(first,n-first).CopyTo(buffer);
            write=(write+n)%buffer.Length;
            count+=n;
            DroppedFrames+=(source.Length-n)/alignment;
            return n/alignment;
        }
    }
    internal int Read(Span<byte> destination)
    {
        if(destination.Length%alignment!=0)throw new ArgumentException("Partial frame");
        lock(gate){
            int n=Math.Min(destination.Length,count);
            int first=Math.Min(n,buffer.Length-read);
            buffer.AsSpan(read,first).CopyTo(destination);
            buffer.AsSpan(0,n-first).CopyTo(destination[first..]);
            read=(read+n)%buffer.Length;
            count-=n;
            return n/alignment;
        }
    }
}
