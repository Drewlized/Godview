using System;
using System.Linq;

namespace DrewOrbit;

// Learns how sound travels from the loudspeaker to the microphone and takes exactly that
// away. It never turns anything down, so a person who speaks at the same time is not
// damaged. What the loudspeaker distorts stays behind. A Kalman filter in the frequency
// domain: it slows its learning by itself while someone else is talking.
// 16 kHz mono, blocks of Hop samples. Call from one thread.
internal sealed class EchoFilter
{
    internal const int Hop=256,Size=2*Hop,Bins=Hop+1;
    const float Forget=.9992f,Start=.3f;
    readonly int parts;
    readonly float[][] xr,xi,wr,wi,trust; // Newest first after turning by "newest".
    readonly float[] noise=new float[Bins],previous=new float[Hop],er=new float[Size],ei=new float[Size],tr=new float[Size],ti=new float[Size];
    readonly float[] yr=new float[Bins],yi=new float[Bins],scale=new float[Bins];
    int newest,tidy;bool started;
    // reach: the longest delay plus reverberation that can be learned, in milliseconds.
    internal EchoFilter(int reach=544)
    {
        parts=(reach*16+Hop-1)/Hop;
        float[][] Make()=>[..Enumerable.Range(0,parts).Select(_=>new float[Bins])];
        xr=Make();xi=Make();wr=Make();wi=Make();trust=Make();
        for(int p=0;p<parts;p++)Array.Fill(trust[p],Start*MathF.Pow(.92f,p));
    }
    // The way through the room as it was when it worked, for when the delay jumps.
    float[][]? goodR,goodI,goodT;
    internal void Keep()
    {
        float[][] Made()=>[..Enumerable.Range(0,parts).Select(_=>new float[Bins])];
        goodR??=Made();goodI??=Made();goodT??=Made();
        for(int p=0;p<parts;p++){wr[p].CopyTo(goodR[p],0);wi[p].CopyTo(goodI[p],0);trust[p].CopyTo(goodT[p],0);}
    }
    internal void Back()
    {
        if(goodR==null)return;
        for(int p=0;p<parts;p++){goodR[p].CopyTo(wr[p],0);goodI![p].CopyTo(wi[p],0);goodT![p].CopyTo(trust[p],0);}
    }
    // mic is changed in place.
    internal void Process(Span<float> mic,ReadOnlySpan<float> played)
    {
        previous.CopyTo(tr,0);played.CopyTo(tr.AsSpan(Hop));played.CopyTo(previous);Array.Clear(ti);
        Fourier.Run(tr,ti,false);
        newest=(newest+parts-1)%parts;
        tr.AsSpan(0,Bins).CopyTo(xr[newest]);ti.AsSpan(0,Bins).CopyTo(xi[newest]);
        Array.Clear(yr);Array.Clear(yi);Array.Clear(scale);
        for(int p=0;p<parts;p++){
            int n=(newest+p)%parts;float[] ar=xr[n],ai=xi[n],br=wr[p],bi=wi[p],t=trust[p];
            for(int k=0;k<Bins;k++){
                yr[k]+=ar[k]*br[k]-ai[k]*bi[k];yi[k]+=ar[k]*bi[k]+ai[k]*br[k];
                scale[k]+=t[k]*(ar[k]*ar[k]+ai[k]*ai[k]);
            }
        }
        Unfold(yr,yi,tr,ti);
        Array.Clear(er);Array.Clear(ei);
        for(int i=0;i<Hop;i++)er[Hop+i]=mic[i]-tr[Hop+i];
        for(int i=0;i<Hop;i++)mic[i]=er[Hop+i];
        Fourier.Run(er,ei,false);
        float quick=started?.5f:1;started=true;
        for(int k=0;k<Bins;k++){
            float power=er[k]*er[k]+ei[k]*ei[k];
            noise[k]+=(power-noise[k])*(power>noise[k]?quick:.1f);
        }
        for(int p=0;p<parts;p++){
            int n=(newest+p)%parts;float[] ar=xr[n],ai=xi[n],br=wr[p],bi=wi[p],t=trust[p];
            for(int k=0;k<Bins;k++){
                float gain=t[k]/(.5f*scale[k]+noise[k]+1e-9f),own=.5f*gain*(ar[k]*ar[k]+ai[k]*ai[k]);
                br[k]+=gain*(ar[k]*er[k]+ai[k]*ei[k]);bi[k]+=gain*(ar[k]*ei[k]-ai[k]*er[k]);
                t[k]=Forget*Forget*(1-Math.Min(own,1))*t[k]+(1-Forget*Forget)*(br[k]*br[k]+bi[k]*bi[k])+1e-10f;
            }
        }
        // Each part covers Hop samples. What spills over is removed, some parts at a time.
        for(int i=0;i<6;i++){tidy=(tidy+1)%parts;Tidy(tidy);}
    }
    void Tidy(int p)
    {
        Unfold(wr[p],wi[p],tr,ti);
        for(int i=Hop;i<Size;i++)tr[i]=0;Array.Clear(ti);
        Fourier.Run(tr,ti,false);
        tr.AsSpan(0,Bins).CopyTo(wr[p]);ti.AsSpan(0,Bins).CopyTo(wi[p]);
    }
    static void Unfold(float[] r,float[] i,float[] outr,float[] outi)
    {
        for(int k=0;k<Bins;k++){outr[k]=r[k];outi[k]=i[k];}
        for(int k=Bins;k<Size;k++){outr[k]=r[Size-k];outi[k]=-i[Size-k];}
        Fourier.Run(outr,outi,true);
    }
}

internal static class Fourier
{
    const int Size=EchoFilter.Size;
    static readonly float[] cos=new float[Size/2],sin=new float[Size/2];
    static readonly int[] order=new int[Size];
    static Fourier()
    {
        for(int i=0;i<Size/2;i++){cos[i]=(float)Math.Cos(2*Math.PI*i/Size);sin[i]=(float)Math.Sin(2*Math.PI*i/Size);}
        int bits=System.Numerics.BitOperations.Log2(Size);
        for(int i=0;i<Size;i++){int r=0;for(int b=0;b<bits;b++)r|=(i>>b&1)<<(bits-1-b);order[i]=r;}
    }
    internal static void Run(float[] re,float[] im,bool back)
    {
        for(int i=0;i<Size;i++){int j=order[i];if(j>i){(re[i],re[j])=(re[j],re[i]);(im[i],im[j])=(im[j],im[i]);}}
        float sign=back?1:-1;
        for(int half=1,step=Size/2;half<Size;half*=2,step/=2)
            for(int k=0;k<half;k++){
                float c=cos[k*step],s=sign*sin[k*step];
                for(int a=k;a<Size;a+=2*half){
                    int b=a+half;float x=re[b]*c-im[b]*s,y=re[b]*s+im[b]*c;
                    re[b]=re[a]-x;im[b]=im[a]-y;re[a]+=x;im[a]+=y;
                }
            }
        if(back)for(int i=0;i<Size;i++){re[i]/=Size;im[i]/=Size;}
    }
}
