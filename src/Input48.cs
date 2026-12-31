using System;
namespace DrewOrbit;
// Stereo PCM16 at 48 kHz to mono at 16 kHz. Retain history across capture buffers.
internal sealed class Input48 {
    static readonly float[] kernel=Design();
    readonly float[] history=new float[49];
    int next,phase;
    // Some microphones send the same sound inverted on the second channel, so
    // the average is silence. Follow each channel and the average, and move to
    // the louder channel only while the average has nearly vanished.
    const float Follow=1f/960,Audible=1e-6f,Step=1f/480;
    const int Settle=2400;
    float leftWeight=.5f,rightWeight=.5f,leftPower,rightPower,middlePower;
    int opposed,inverted;
    bool single,useRight;
    float Mix(float left,float right){
        float middle=(left+right)*.5f;
        leftPower+=(left*left-leftPower)*Follow;
        rightPower+=(right*right-rightPower)*Follow;
        middlePower+=(middle*middle-middlePower)*Follow;
        float loud=Math.Max(leftPower,rightPower);
        if(loud>Audible){
            bool change=single?middlePower>loud*.16f:middlePower<loud*.04f;
            if(!change)opposed=0;
            else if(Math.Max(left*left,right*right)>Audible)opposed++;
            // Waiting 50 ms for an almost perfect cancellation erases short onsets.
            // Require 2 ms of actual opposing signal, not a decaying peak in silence.
            // Keep the slow hysteresis for ordinary stereo and return to the mix.
            if(single || middlePower>=loud*.005f)inverted=0;
            else if(left*right < -Audible)inverted++;
            if(opposed>=Settle || inverted>=96){
                inverted=opposed=0;single=!single;
                if(single)useRight=rightPower>leftPower;
            }
        }else inverted=opposed=0;
        leftWeight=Toward(leftWeight,!single?.5f:useRight?0:1);
        rightWeight=Toward(rightWeight,!single?.5f:useRight?1:0);
        return left*leftWeight+right*rightWeight;
    }
    static float Toward(float value,float goal)=>value<goal?Math.Min(goal,value+Step):Math.Max(goal,value-Step);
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
            history[next]=Mix(BitConverter.ToInt16(pcm[i..])/32768f,BitConverter.ToInt16(pcm[(i+2)..])/32768f);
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
