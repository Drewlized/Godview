using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using SherpaOnnx;
namespace DrewOrbit;

internal static class SpeakerFilter
{
    static readonly string path=Path.Combine(AppPaths.LocalDataRoot,"Drew Orbit","speaker.dat");
    static readonly Lazy<SpeakerEmbeddingExtractor> model=new(()=>{
        var file=Path.Combine(AppContext.BaseDirectory,"wespeaker_en_voxceleb_resnet34.onnx");
        if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))!="6928C40C3B5C695352998C261CB6F2250C4E52A991E324C0F63C2E10FE7C31F8")
            throw new InvalidDataException("Voice filter model damaged.");
        return new SpeakerEmbeddingExtractor(new SpeakerEmbeddingExtractorConfig{Model=file,Provider="cpu",NumThreads=2});
    });
    static volatile float[]? profile;
    public static bool Enabled=>profile!=null;
    // An unreadable profile still blocks every voice, but it must say so.
    internal static string Waiting=>profile is {Length:0}?"Your saved voice can’t be read. Train it again in Settings.":"Listening for your voice";
    internal static float[] Extract(float[] input){
        int first=Array.FindIndex(input,x=>Math.Abs(x)>.003f),last=Array.FindLastIndex(input,x=>Math.Abs(x)>.003f);
        if(first<0 || last-first<3500)throw new InvalidDataException("Too little speech.");
        var pcm=input[Math.Max(0,first-800)..Math.Min(input.Length,last+801)];
        var engine=model.Value;
        lock(engine){
            using var s=engine.CreateStream();s.AcceptWaveform(16000,pcm);s.InputFinished();
            if(!engine.IsReady(s))throw new InvalidDataException("Need more speech.");
            var v=engine.Compute(s);
            float norm=MathF.Sqrt(v.Sum(x=>x*x));
            if(!float.IsFinite(norm)||norm<1e-6)throw new InvalidDataException();
            return v.Select(x=>x/norm).ToArray();
        }
    }
    public static float Score(float[] a,float[] b)=>a.Length==b.Length?a.Zip(b,(x,y)=>x*y).Sum():-1;
    public static bool Allow(float[] samples){
        var p=profile;if(p==null)return true;
        try{return Score(p,Extract(samples))>=.52f;}catch{return false;}
    }
    // Unlike Allow, this is false when no voice was trained.
    internal static bool Matches(float[] samples)=>profile is {Length:>0} && Allow(samples);
    public static float[] Train(float[] data){
        if(data.Count(x=>Math.Abs(x)>.01f)<7000)throw new InvalidDataException("Too quiet. Speak for the full ten seconds.");
        int mid=data.Length/2;
        if(Score(Extract(data[..mid]),Extract(data[mid..]))<.42f)throw new InvalidDataException("Inconsistent voice. Try again in a quiet room.");
        return Extract(data);
    }
    public static void Save(float[]? p){
        if(p==null){File.Delete(path);profile=null;return;}
        byte[] b=new byte[p.Length*4];Buffer.BlockCopy(p,0,b,0,b.Length);
        File.WriteAllBytes(path+".tmp",ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser));
        File.Move(path+".tmp",path,true);profile=p;
    }
    public static void Load(){
        if(!File.Exists(path))return;
        try{
            var b=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
            var p=new float[b.Length/4];Buffer.BlockCopy(b,0,p,0,b.Length);profile=p;
        }catch{profile=[];}
    }
}
