using System;

namespace DrewOrbit;

// How long the PC's sound takes from Windows to the microphone, for loudspeakers that play it late, such as some Bluetooth
// ones. Compares two seconds of the microphone with what was played up to 1.5 seconds earlier, by the shape of the waves
// only. Nothing is kept but the last two seconds of the microphone, in memory. Call from one thread.
internal sealed class EchoDelay
{
    const int Window=32768,Bits=16,Size=1<<Bits,Reach=24000;
    readonly float[] heard=new float[Window];int place,filled;
    readonly float[] re=new float[Size],im=new float[Size],mic=new float[Window],played=new float[Window+Reach];
    static readonly float[] cos=new float[Size/2],sin=new float[Size/2];
    static EchoDelay(){for(int i=0;i<Size/2;i++){cos[i]=(float)Math.Cos(2*Math.PI*i/Size);sin[i]=(float)Math.Sin(2*Math.PI*i/Size);}}
    internal bool Ready=>filled>=Window;
    internal void Hear(ReadOnlySpan<float> sound)
    {
        foreach(float v in sound){heard[place]=v;place=(place+1)%Window;}
        filled=Math.Min(Window,filled+sound.Length);
    }
    internal void Clear()=>filled=0;
    /// <summary>The delay in samples, or -1 when the microphone doesn't clearly hold what was played. end: the moment behind
    /// the newest sound given to Hear.</summary>
    internal int Find(RoomSound room,double end,double step)
    {
        if(!Ready)return -1;
        for(int i=0;i<Window;i++)mic[i]=heard[(place+i)%Window];
        room.Read(end-(Window+Reach)*step,step,played);
        Array.Clear(re);Array.Clear(im);
        played.CopyTo(re,0);mic.CopyTo(im,Reach);
        Turn(re,im,false);
        // Both were real, so one turn holds both. Every pitch counts the same: then only the true delay stands out.
        for(int k=0,m;k<=Size/2;k++){
            m=(Size-k)&(Size-1);
            float ar=(re[k]+re[m])/2,ai=(im[k]-im[m])/2,br=(im[k]+im[m])/2,bi=(re[m]-re[k])/2;
            float cr=br*ar+bi*ai,ci=bi*ar-br*ai,size=MathF.Sqrt(cr*cr+ci*ci);
            // Below 100 Hz and above 7 kHz there is mostly noise.
            float weight=k<Size/160 || k>Size*7/16 || size<1e-12f?0:1/size;
            re[k]=cr*weight;im[k]=ci*weight;re[m]=re[k];im[m]=-im[k];
        }
        Turn(re,im,true);
        double all=0;float best=0;
        for(int i=0;i<Reach;i++){all+=re[i]*re[i];best=Math.Max(best,re[i]);}
        if(best<=0 || best<Sure*Math.Sqrt(all/Reach))return -1;
        // Music repeats itself, and a room has echoes. The first that is nearly as clear is the way from the loudspeaker.
        for(int i=0;i<Reach;i++)if(re[i]>=best*.7f){while(i+1<Reach && re[i+1]>re[i])i++;return i;}
        return -1;
    }
    const double Sure=12;
    static void Turn(float[] re,float[] im,bool back)
    {
        for(int i=1,j=0;i<Size;i++){int bit=Size>>1;for(;(j&bit)!=0;bit>>=1)j^=bit;j^=bit;if(i<j){(re[i],re[j])=(re[j],re[i]);(im[i],im[j])=(im[j],im[i]);}}
        float sign=back?1:-1;
        for(int half=1,step=Size/2;half<Size;half*=2,step/=2)
            for(int a=0;a<Size;a+=2*half)
                for(int k=0,t=0;k<half;k++,t+=step){
                    float c=cos[t],s=sign*sin[t];int p=a+k,b=p+half;float x=re[b]*c-im[b]*s,y=re[b]*s+im[b]*c;
                    re[b]=re[p]-x;im[b]=im[p]-y;re[p]+=x;im[p]+=y;
                }
    }
}
