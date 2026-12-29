using System;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace DrewOrbit;

// Smart Turn v3.2 CPU. Audio only, no network. No new native runtime:
// Sherpa already ships ONNX Runtime on Windows.
internal sealed class TurnSense : IDisposable
{
    const int Width=400,Frames=800,Bands=80,Samples=128000;
    readonly InferenceSession engine;
    readonly float[][] cos=new float[201][],sin=new float[201][];
    readonly (int bin,float weight)[][] filters=new (int,float)[Bands][];
    public TurnSense(){
        var bytes=File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"smart-turn-v3.2-cpu.onnx"));
        if(Convert.ToHexString(SHA256.HashData(bytes))!="2BB026316B14A660486A75B1733CD3FBAB8C2FD0314DC9AF7BE49F8CCA967E4F")
            throw new InvalidDataException("Turn model checksum mismatch.");
        using var options=new SessionOptions{IntraOpNumThreads=2,InterOpNumThreads=1,EnableCpuMemArena=false};
        engine=new InferenceSession(bytes,options);
        // Fuse the periodic Hann window with the real DFT basis.
        for(int k=0;k<=200;k++){
            var c=cos[k]=new float[Width];var s=sin[k]=new float[Width];
            for(int n=0;n<Width;n++){
                double phase=2*Math.PI*n/Width,window=.5-.5*Math.Cos(phase);
                c[n]=(float)(Math.Cos(k*phase)*window);
                s[n]=(float)(Math.Sin(k*phase)*window);
            }
        }
        double step=Math.Log(6.4)/27;
        double Hz(int i){
            double mel=(15+Math.Log(8)/step)*i/(Bands+1);
            return mel<15?mel*1000/15:1000*Math.Exp((mel-15)*step);
        }
        for(int m=0;m<Bands;m++){
            var band=new System.Collections.Generic.List<(int,float)>();
            double a=Hz(m),b=Hz(m+1),c=Hz(m+2);
            for(int j=1;j<200;j++){
                double w=Math.Min((40*j-a)/(b-a),(c-40*j)/(c-b));
                if(w>0)band.Add((j,(float)(2*w/(c-a))));
            }
            filters[m]=band.ToArray();
        }
    }
    static float Dot(float[] a,float[] b){
        var sum=Vector<float>.Zero;
        int n=0;
        for(;n<=Width-Vector<float>.Count;n+=Vector<float>.Count)
            sum+=new Vector<float>(a,n)*new Vector<float>(b,n);
        float result=Vector.Sum(sum);
        for(;n<Width;n++)result+=a[n]*b[n];
        return result;
    }
    float[] Mel(float[] data){
        var audio=new float[Samples];
        int len=Math.Min(data.Length,Samples);
        Array.Copy(data,data.Length-len,audio,Samples-len,len);
        double total=0,squares=0;
        foreach(double sample in audio){total+=sample;squares+=sample*sample;}
        double mean=total/Samples,scale=1/Math.Sqrt(squares/Samples-mean*mean+1e-7);
        for(int i=0;i<Samples;i++)audio[i]=(float)((audio[i]-mean)*scale);
        var features=new float[Bands*Frames];
        var frame=new float[Width];var power=new float[201];
        float max=-10;
        for(int t=0;t<Frames;t++){
            int start=t*160-200;
            if(t>0 && start+Width<=Samples-len){
                for(int j=0;j<Bands;j++)features[j*Frames+t]=features[j*Frames];
                continue;
            }
            for(int n=0;n<Width;n++){
                int i=Math.Abs(start+n);
                frame[n]=audio[i<Samples?i:2*Samples-i-2];
            }
            for(int k=1;k<200;k++){
                float r=Dot(frame,cos[k]),s=Dot(frame,sin[k]);
                power[k]=r*r+s*s;
            }
            for(int j=0;j<Bands;j++){
                float v=0;
                foreach(var (k,w) in filters[j])v+=power[k]*w;
                float log=MathF.Log10(Math.Max(v,1e-10f));
                features[j*Frames+t]=log;max=Math.Max(max,log);
            }
        }
        for(int j=0;j<features.Length;j++)features[j]=(Math.Max(features[j],max-8)+4)*.25f;
        return features;
    }
    internal float Score(float[] pcm){
        var tensor=new DenseTensor<float>(Mel(pcm),new int[]{1,Bands,Frames});
        using var result=engine.Run(new[]{NamedOnnxValue.CreateFromTensor("input_features",tensor)});
        return result[0].AsTensor<float>().GetValue(0);
    }
    public void Dispose()=>engine.Dispose();
}

