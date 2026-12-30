using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using Microsoft.ML.OnnxRuntime;

namespace DrewOrbit;

// Makes voices behind the person softer, such as a TV, with Hush (Apache-2.0), on this PC, no network.
// It knows nobody's voice and keeps nothing: it only holds the last 20 ms and a small memory of the sound
// so far, which Reset forgets. The person gets softer too, so its output is for measuring who speaks and
// not for reading words. Blocks of any length go in, and as many samples come out, Delay samples later.
// The sound features follow DeepFilterNet's libDF (MIT or Apache-2.0), rewritten in C#.
internal sealed class MainVoice : IDisposable
{
    internal const int Delay=2*Hop;
    internal const string Model="hush-voice.onnx";
    const string Sha256="46662D9153F81A2F929C727D35487A65A043CF8D5453E5F3FD84A95CF9A77399";
    const int Size=320,Hop=160,Bins=Size/2+1,Bands=32,Fine=64,Order=5,Look=2;
    static readonly int[] widths=Widths();
    static readonly float[][] cos=new float[Bins][],sin=new float[Bins][],backCos=new float[Size][],backSin=new float[Size][];
    readonly InferenceSession engine;
    readonly float[] waiting=new float[Hop],before=new float[Hop],tail=new float[Hop];
    readonly float[] loud=new float[Bands],strength=new float[Fine];
    readonly float[] bandsBefore=new float[Look*Bands],fineBefore=new float[2*Look*Fine];
    readonly float[] pastRe=new float[Order*Fine],pastIm=new float[Order*Fine]; // The oldest first.
    readonly float[] memory;
    readonly long[] memoryShape;
    float[] ready=[];
    int held;

    static MainVoice(){
        var window=new double[Size];
        for(int n=0;n<Size;n++){double s=Math.Sin(Math.PI*(n+.5)/Size);window[n]=Math.Sin(Math.PI/2*s*s);}
        const double scale=2.0*Hop/Size/Size;
        for(int k=0;k<Bins;k++){
            cos[k]=new float[Size];sin[k]=new float[Size];
            for(int n=0;n<Size;n++){
                double turn=2*Math.PI*k*n/Size;
                cos[k][n]=(float)(Math.Cos(turn)*window[n]*scale);sin[k][n]=(float)(-Math.Sin(turn)*window[n]*scale);
            }
        }
        for(int n=0;n<Size;n++){
            backCos[n]=new float[Bins];backSin[n]=new float[Bins];
            for(int k=0;k<Bins;k++){
                double turn=2*Math.PI*k*n/Size,twice=k is 0 or Bins-1?1:2;
                backCos[n][k]=(float)(Math.Cos(turn)*window[n]*twice);backSin[n][k]=(float)(-Math.Sin(turn)*window[n]*twice);
            }
        }
    }
    // How many frequencies each of the 32 bands holds, narrow ones first, as the ear hears them.
    static int[] Widths(){
        double top=9.265*Math.Log(1+8000/(24.7*9.265))/Bands;
        var made=new int[Bands];int last=0,over=0;
        for(int i=1;i<=Bands;i++){
            int at=(int)Math.Floor(24.7*9.265*(Math.Exp(i*top/9.265)-1)/50+.5),count=at-last-over;
            over=Math.Max(0,2-count);made[i-1]=Math.Max(count,2);last=at;
        }
        made[^1]+=1;made[^1]-=Math.Max(0,made.Sum()-Bins);
        return made;
    }
    internal MainVoice(string? file=null){
        var bytes=File.ReadAllBytes(file??Path.Combine(AppContext.BaseDirectory,Model));
        if(Convert.ToHexString(SHA256.HashData(bytes))!=Sha256)throw new InvalidDataException("Main voice model checksum mismatch.");
        using var options=new SessionOptions{IntraOpNumThreads=1,InterOpNumThreads=1,EnableCpuMemArena=false,LogSeverityLevel=OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR};
        engine=new InferenceSession(bytes,options);
        memoryShape=engine.InputMetadata["memory"].Dimensions.Select(d=>(long)d).ToArray();
        memory=new float[memoryShape.Aggregate(1L,(a,b)=>a*b)];
        Reset();
    }
    /// <summary>Forgets the sound so far.</summary>
    internal void Reset(){
        foreach(var part in new[]{waiting,before,tail,bandsBefore,fineBefore,pastRe,pastIm,memory})Array.Clear(part);
        for(int i=0;i<Bands;i++)loud[i]=-60-30f*i/(Bands-1);
        for(int i=0;i<Fine;i++)strength[i]=.001f-.0009f*i/(Fine-1);
        held=0;ready=new float[Hop]; // With the half block that the first turn gives, this makes Delay.
    }
    static float Dot(float[] a,ReadOnlySpan<float> b){
        var sum=Vector<float>.Zero;int n=0;
        for(;n<=b.Length-Vector<float>.Count;n+=Vector<float>.Count)sum+=new Vector<float>(a,n)*new Vector<float>(b[n..]);
        float result=Vector.Sum(sum);
        for(;n<b.Length;n++)result+=a[n]*b[n];
        return result;
    }
    /// <summary>The next block of 16 kHz sound. Gives as many samples back, Delay samples late. One caller at a time.</summary>
    internal float[] Clean(float[] pcm){
        int frames=(held+pcm.Length)/Hop;
        float[] made=frames==0?[]:Turn(pcm,frames);
        // Keep what does not fill a step yet.
        int left=held+pcm.Length-frames*Hop,from=frames==0?held:0;
        pcm.AsSpan(pcm.Length-(left-from)).CopyTo(waiting.AsSpan(from));held=left;
        var all=new float[ready.Length+made.Length];
        ready.CopyTo(all,0);made.CopyTo(all,ready.Length);
        ready=all[pcm.Length..];
        return all[..pcm.Length];
    }
    float[] Turn(float[] pcm,int frames){
        var re=new float[frames*Bins];var im=new float[frames*Bins];
        var bands=new float[(frames+Look)*Bands];var fine=new float[2*(frames+Look)*Fine];
        bandsBefore.CopyTo(bands,0);
        for(int c=0;c<2;c++)Array.Copy(fineBefore,c*Look*Fine,fine,c*(frames+Look)*Fine,Look*Fine);
        var part=new float[Size];
        for(int t=0;t<frames;t++){
            before.CopyTo(part,0);
            int start=t*Hop-held;
            for(int n=0;n<Hop;n++)part[Hop+n]=start+n<0?waiting[held+start+n]:pcm[start+n];
            Array.Copy(part,Hop,before,0,Hop);
            for(int k=0;k<Bins;k++){re[t*Bins+k]=Dot(cos[k],part);im[t*Bins+k]=Dot(sin[k],part);}
            for(int b=0,k=0;b<Bands;b++){
                double power=0;int end=k+widths[b];
                for(;k<end;k++)power+=(double)re[t*Bins+k]*re[t*Bins+k]+(double)im[t*Bins+k]*im[t*Bins+k];
                float level=(float)(10*Math.Log10(power/widths[b]+1e-10));
                loud[b]=level*.01f+loud[b]*.99f;
                bands[(Look+t)*Bands+b]=(level-loud[b])/40;
            }
            for(int k=0;k<Fine;k++){
                float a=re[t*Bins+k],b=im[t*Bins+k];
                strength[k]=MathF.Sqrt(a*a+b*b)*.01f+strength[k]*.99f;
                float by=1/MathF.Sqrt(strength[k]);
                fine[(Look+t)*Fine+k]=a*by;fine[(frames+Look+Look+t)*Fine+k]=b*by;
            }
        }
        Array.Copy(bands,frames*Bands,bandsBefore,0,Look*Bands);
        for(int c=0;c<2;c++)Array.Copy(fine,(c*(frames+Look)+frames)*Fine,fineBefore,c*Look*Fine,Look*Fine);

        using var run=new RunOptions();
        using var first=OrtValue.CreateTensorValueFromMemory(bands,[1,1,frames+Look,Bands]);
        using var second=OrtValue.CreateTensorValueFromMemory(fine,[1,2,frames+Look,Fine]);
        using var third=OrtValue.CreateTensorValueFromMemory(memory,memoryShape);
        using var got=engine.Run(run,["feat_erb","feat_spec","memory"],[first,second,third],["m","coefs","memory_after"]);
        var mask=got[0].GetTensorDataAsSpan<float>();var mix=got[1].GetTensorDataAsSpan<float>();

        var result=new float[frames*Hop];
        var outRe=new float[Bins];var outIm=new float[Bins];
        for(int t=0;t<frames;t++){
            Array.Copy(pastRe,Fine,pastRe,0,(Order-1)*Fine);Array.Copy(pastIm,Fine,pastIm,0,(Order-1)*Fine);
            Array.Copy(re,t*Bins,pastRe,(Order-1)*Fine,Fine);Array.Copy(im,t*Bins,pastIm,(Order-1)*Fine,Fine);
            for(int b=0,k=0;b<Bands;b++){
                float keep=mask[t*Bands+b];
                for(int end=k+widths[b];k<end;k++){outRe[k]=re[t*Bins+k]*keep;outIm[k]=im[t*Bins+k]*keep;}
            }
            // The lower half is rebuilt from the last five steps.
            for(int k=0;k<Fine;k++){
                float a=0,b=0;int at=(t*Fine+k)*2*Order;
                for(int o=0;o<Order;o++){
                    float x=pastRe[o*Fine+k],y=pastIm[o*Fine+k],c=mix[at+2*o],d=mix[at+2*o+1];
                    a+=x*c-y*d;b+=x*d+y*c;
                }
                outRe[k]=a;outIm[k]=b;
            }
            for(int n=0;n<Hop;n++)result[t*Hop+n]=tail[n]+Dot(backCos[n],outRe)+Dot(backSin[n],outIm);
            for(int n=0;n<Hop;n++)tail[n]=Dot(backCos[Hop+n],outRe)+Dot(backSin[Hop+n],outIm);
        }
        got[2].GetTensorDataAsSpan<float>().CopyTo(memory);
        return result;
    }
    public void Dispose()=>engine.Dispose();
}
