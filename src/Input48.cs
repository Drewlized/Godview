using System;
namespace DrewOrbit;
// Stereo PCM16 at 48 kHz to mono at 16 kHz. Retain history across capture buffers.
internal sealed class Input48 {
    static readonly float[] kernel=Design();
    readonly float[] history=new float[49];
    int next,phase;
    static float[] Design(){
        var h=new float[49];double sum=0;
        for(int i=0;i<h.Length;i++){
            int t=i-24;
            double sinc=t==0?.29:Math.Sin(Math.PI*.29*t)/(Math.PI*t);
            h[i]=(float)(sinc*(.54-.46*Math.Cos(2*Math.PI*i/48)));
            sum+=h[i];
        }
        for(int i=0;i<h.Length;i++)h[i]/=(float)sum;
        return h;
    }
    internal float[] Convert(ReadOnlySpan<byte> pcm,float gain){
        if(pcm.Length%4!=0)throw new ArgumentException("Incomplete stereo frame.");
        var output=new float[(phase+pcm.Length/4)/3];int k=0;
        for(int i=0;i<pcm.Length;i+=4){
            history[next]=(BitConverter.ToInt16(pcm[i..])+BitConverter.ToInt16(pcm[(i+2)..]))/65536f;
            if(++next==history.Length)next=0;
            if(++phase!=3)continue;
            phase=0;float sum=0;int pos=next;
            for(int j=0;j<kernel.Length;j++){
                sum+=history[pos]*kernel[j];
                if(++pos==history.Length)pos=0;
            }
            output[k++]=Math.Clamp(sum*gain,-1f,1f);
        }
        return output;
    }
}
