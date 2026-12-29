// Experimental baseline, not a production-quality anti-alias filter.
// Integer phase preserves exact rate ratio across arbitrary packet boundaries.
internal sealed class StreamingResampler
{
    readonly int inputRate,outputRate;
    long phase;
    double sum;
    internal StreamingResampler(int inputRate,int outputRate=16000)
    {
        if(outputRate<=0 || inputRate<outputRate || inputRate>384000)throw new ArgumentOutOfRangeException();
        this.inputRate=inputRate;this.outputRate=outputRate;
    }
    internal void Reset(){phase=0;sum=0;}
    internal int Process(ReadOnlySpan<float> input,Span<float> output,CancellationToken ct=default)
    {
        ct.ThrowIfCancellationRequested();
        long required=(phase+(long)input.Length*outputRate)/inputRate;
        if(required>output.Length)throw new ArgumentException("Insufficient output capacity");
        foreach(float sample in input)if(!float.IsFinite(sample))throw new ArgumentException("Nonfinite input");
        int written=0;
        foreach(float sample in input){
            if(ct.IsCancellationRequested){Reset();ct.ThrowIfCancellationRequested();}
            long remaining=outputRate;
            double value=Math.Clamp(sample,-1f,1f);
            while(remaining>0){
                long take=Math.Min(remaining,inputRate-phase);
                sum+=value*take;phase+=take;remaining-=take;
                if(phase==inputRate){output[written++]=(float)(sum/inputRate);phase=0;sum=0;}
            }
        }
        return written;
    }
}
