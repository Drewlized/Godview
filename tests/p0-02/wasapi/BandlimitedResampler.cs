// Causal FIR followed by exact rational rate conversion. Single owner.
internal sealed class BandlimitedResampler
{
    readonly double[] taps;
    readonly float[] history;
    readonly StreamingResampler rate;
    int cursor;
    internal int DelayInputFrames=>taps.Length/2;
    internal BandlimitedResampler(int inputRate,int outputRate=16000,int length=129)
    {
        if(length<3 || length>1025 || length%2==0)throw new ArgumentOutOfRangeException(nameof(length));
        rate=new StreamingResampler(inputRate,outputRate);
        taps=new double[length];history=new float[length];
        double cutoff=.42*outputRate/inputRate,sum=0;
        for(int i=0;i<length;i++){
            int k=i-length/2;
            double sinc=k==0?2*cutoff:Math.Sin(2*Math.PI*cutoff*k)/(Math.PI*k);
            taps[i]=sinc*(.42-.5*Math.Cos(2*Math.PI*i/(length-1))+.08*Math.Cos(4*Math.PI*i/(length-1)));
            sum+=taps[i];
        }
        for(int i=0;i<length;i++)taps[i]/=sum;
    }
    internal void Reset(){Array.Clear(history);cursor=0;rate.Reset();}
    internal int Process(ReadOnlySpan<float> input,Span<float> scratch,Span<float> output,CancellationToken ct=default)
    {
        if(scratch.Length<input.Length || output.Length<input.Length)throw new ArgumentException("Capacity");
        ct.ThrowIfCancellationRequested();
        foreach(float v in input)if(!float.IsFinite(v))throw new ArgumentException("Nonfinite input");
        try{
            for(int i=0;i<input.Length;i++){
                ct.ThrowIfCancellationRequested();
                history[cursor]=Math.Clamp(input[i],-1f,1f);
                double sum=0;int j=cursor;
                foreach(double tap in taps){sum+=tap*history[j];if(--j<0)j=history.Length-1;}
                scratch[i]=(float)sum;
                if(++cursor==history.Length)cursor=0;
            }
            return rate.Process(scratch[..input.Length],output,ct);
        }catch(OperationCanceledException){Reset();throw;}
    }
}
