using System;
using System.Runtime.InteropServices;
using NAudio.Wave;
namespace DrewOrbit;

// The two formats GODVIEW asks Windows for. Windows converts whatever the
// device delivers, such as four channels or 32-bit float, into one of them.
internal static class MicFormat{
    internal static WaveFormat Wave(bool stereo)=>stereo?new(48000,16,2):new(16000,16,1);
    // Only a refused format selects the second one. Other failures are final.
    internal static T Open<T>(Func<bool,T> open){
        try{return open(false);}
        catch(NAudio.MmException refused) when((int)refused.Result==32){return open(true);}
    }
    internal static short[] Samples(ReadOnlySpan<byte> packet,Input48? converter){
        if(converter==null)return MemoryMarshal.Cast<byte,short>(packet).ToArray();
        var mono=converter.Convert(packet,1);
        var pcm=new short[mono.Length];
        for(int i=0;i<pcm.Length;i++)pcm[i]=(short)Math.Clamp(mono[i]*32768f,short.MinValue,short.MaxValue);
        return pcm;
    }
}
