using System.Buffers.Binary;
internal enum SampleKind { Pcm16,Pcm24,Pcm32,Float32 }
internal static class PcmConvert
{
    internal static int Mono(ReadOnlySpan<byte> input,Span<float> output,SampleKind kind,int channels)
    {
        int width=kind switch {SampleKind.Pcm16=>2,SampleKind.Pcm24=>3,SampleKind.Pcm32 or SampleKind.Float32=>4,_=>throw new ArgumentException()};
        if(channels<1 || channels>32)throw new ArgumentOutOfRangeException(nameof(channels));
        int block=width*channels;
        if(input.Length%block!=0 || output.Length<input.Length/block)throw new ArgumentException("Invalid frame alignment or capacity");
        int frames=input.Length/block;
        for(int i=0;i<frames;i++){
            double sum=0;
            for(int c=0;c<channels;c++){
                var s=input.Slice(i*block+c*width,width);
                float v=kind switch {
                    SampleKind.Pcm16=>BinaryPrimitives.ReadInt16LittleEndian(s)/32768f,
                    SampleKind.Pcm24=>((s[0]|s[1]<<8|s[2]<<16)<<8>>8)/8388608f,
                    SampleKind.Pcm32=>BinaryPrimitives.ReadInt32LittleEndian(s)/2147483648f,
                    _=>BinaryPrimitives.ReadSingleLittleEndian(s)};
                if(!float.IsFinite(v))throw new ArgumentException("Nonfinite sample");
                sum+=Math.Clamp(v,-1f,1f);
            }
            output[i]=(float)(sum/channels);
        }
        return frames;
    }
}
