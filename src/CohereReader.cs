using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using Microsoft.ML.OnnxRuntime;

namespace DrewOrbit;

// Reads a finished sentence with Cohere Transcribe 2 Nano (Apache-2.0), on this PC, no network.
// The sherpa-onnx release that the app uses gives this model the prompt of an older one and gets
// no words, so the two parts of the model run here on the ONNX Runtime that sherpa already ships.
// The prompt, the sound features and the decoding follow sherpa-onnx scripts/cohere_transcribe/v2
// and kaldi-native-fbank's NeMo features (both Apache-2.0), rewritten in C#.
internal sealed class CohereReader : ISpeechReader
{
    internal const int Rate=16000;
    // The model was made for up to 35 seconds. The listener never keeps more than 28.
    internal const int Longest=35*Rate;
    const int Bands=128,Fft=512,Width=400,Hop=160,Bins=Fft/2+1,End=3;
    readonly InferenceSession encoder,decoder;
    readonly string[] tokens;
    readonly long[] prompt;
    readonly long[] cache;
    static readonly float[] window=Enumerable.Range(0,Width).Select(i=>(float)(.5-.5*Math.Cos(2*Math.PI*i/(Width-1)))).ToArray();
    static readonly (int First,float[] Weights)[] filters=Filters();
    static readonly Complex[] turns=Enumerable.Range(0,Fft/2).Select(k=>Complex.FromPolarCoordinates(1,-2*Math.PI*k/Fft)).ToArray();

    // "Clean" leaves out um, uh and repeated words. Otherwise every sound is written down.
    internal CohereReader(string folder,int threads,bool clean=false){
        var index=new Dictionary<string,int>(StringComparer.Ordinal);
        foreach(var line in File.ReadLines(Path.Combine(folder,"tokens.txt"))){
            int at=line.LastIndexOf(' ');
            if(at>=0)index[line[..at]]=int.Parse(line.AsSpan(at+1),NumberStyles.None,CultureInfo.InvariantCulture);
        }
        tokens=new string[index.Count];
        foreach(var (token,id) in index)tokens[id]=token;
        prompt=new[]{"\u2581","<|startofcontext|>","<|startoftranscript|>","<|pnc|>",clean?"<|clean|>":"<|verbatim|>","<|en|>"}.Select(t=>(long)index[t]).ToArray();
        using var options=new SessionOptions{IntraOpNumThreads=threads,InterOpNumThreads=1,LogSeverityLevel=OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR};
        encoder=new InferenceSession(Path.Combine(folder,"cohere-encoder.int8.onnx"),options);
        try{decoder=new InferenceSession(Path.Combine(folder,"cohere-decoder.int8.onnx"),options);}
        catch{encoder.Dispose();throw;}
        cache=decoder.InputMetadata["in_n_layer_self_k_cache"].Dimensions.Select(d=>(long)Math.Max(1,d)).ToArray();
    }

    static (int,float[])[] Filters(){
        // Slaney's scale: even steps up to 1 kHz, then even ratios.
        double step=Math.Log(6.4)/27,top=15+Math.Log(8)/step;
        double Hz(int i){double mel=top*i/(Bands+1);return mel<15?mel*200/3:1000*Math.Exp((mel-15)*step);}
        var made=new (int,float[])[Bands];
        for(int m=0;m<Bands;m++){
            double a=Hz(m),b=Hz(m+1),c=Hz(m+2);
            int first=-1;var weights=new List<float>();
            for(int k=0;k<Bins;k++){
                double f=k*(double)Rate/Fft,w=Math.Min((f-a)/(b-a),(c-f)/(c-b));
                if(w>0){if(first<0)first=k;weights.Add((float)(w*2/(c-a)));}
            }
            made[m]=(Math.Max(0,first),weights.ToArray());
        }
        return made;
    }
    static void Transform(Complex[] a){
        for(int i=1,j=0;i<Fft;i++){
            int bit=Fft>>1;
            for(;(j&bit)!=0;bit>>=1)j^=bit;
            j^=bit;
            if(i<j)(a[i],a[j])=(a[j],a[i]);
        }
        for(int size=2;size<=Fft;size<<=1)
            for(int i=0;i<Fft;i+=size)
                for(int k=0;k<size/2;k++){
                    var u=a[i+k];var v=a[i+k+size/2]*turns[k*(Fft/size)];
                    a[i+k]=u+v;a[i+k+size/2]=u-v;
                }
    }
    // One row for each band, and one column for every 10 ms.
    internal static float[] Features(ReadOnlySpan<float> pcm,out int frames){
        frames=pcm.Length/Hop;
        var sound=new float[pcm.Length];
        for(int i=0;i<sound.Length;i++)sound[i]=i==0?pcm[0]:pcm[i]-.97f*pcm[i-1];
        var result=new float[Bands*frames];
        var buffer=new Complex[Fft];var power=new float[Bins];
        for(int t=0;t<frames;t++){
            Array.Clear(buffer);
            int start=t*Hop-Width/2;
            for(int n=Math.Max(0,-start);n<Width && start+n<sound.Length;n++)buffer[(Fft-Width)/2+n]=sound[start+n]*window[n];
            Transform(buffer);
            for(int k=0;k<Bins;k++)power[k]=(float)(buffer[k].Real*buffer[k].Real+buffer[k].Imaginary*buffer[k].Imaginary);
            for(int m=0;m<Bands;m++){
                float sum=0;var (first,weights)=filters[m];
                for(int k=0;k<weights.Length;k++)sum+=power[first+k]*weights[k];
                result[m*frames+t]=MathF.Log(sum+1f/(1<<24));
            }
        }
        for(int m=0;m<Bands;m++){
            var row=result.AsSpan(m*frames,frames);
            double mean=0,spread=0;
            foreach(var v in row)mean+=v;
            mean/=Math.Max(1,frames);
            foreach(var v in row)spread+=(v-mean)*(v-mean);
            double scale=Math.Sqrt(spread/Math.Max(1,frames-1))+1e-5;
            for(int t=0;t<frames;t++)row[t]=(float)((row[t]-mean)/scale);
        }
        return result;
    }
    static readonly string[] asks=["tokens","in_n_layer_self_k_cache","in_n_layer_self_v_cache","n_layer_cross_k","n_layer_cross_v","offset"];
    internal string Read(ReadOnlySpan<float> pcm,CancellationToken ct=default){
        if(pcm.Length<2*Hop)return "";
        if(pcm.Length>Longest)pcm=pcm[^Longest..];
        var features=Features(pcm,out int frames);
        using var run=new RunOptions();
        // A cancelled reading stops inside the model too.
        using var stop=ct.Register(()=>{try{run.Terminate=true;}catch(ObjectDisposedException){}});
        try{
            using var mel=OrtValue.CreateTensorValueFromMemory(features,[1,Bands,frames]);
            using var heard=encoder.Run(run,["mel"],[mel],["n_layer_cross_k","n_layer_cross_v"]);
            long cells=cache.Aggregate(1L,(a,b)=>a*b);
            using var emptyK=OrtValue.CreateTensorValueFromMemory(new float[cells],cache);
            using var emptyV=OrtValue.CreateTensorValueFromMemory(new float[cells],cache);
            var outputs=decoder.OutputNames.ToArray(); // The words, then the two memories.
            IDisposableReadOnlyCollection<OrtValue>? before=null;
            try{
                var said=new List<int>();
                var next=prompt;long offset=0;
                // At most 12 pieces for each second, so noise can't make it write on and on.
                int most=(int)Math.Min(Math.Max(32,frames*12/100),cache[3]-prompt.Length);
                while(true){
                    ct.ThrowIfCancellationRequested();
                    using var words=OrtValue.CreateTensorValueFromMemory(next,[1,next.Length]);
                    using var place=OrtValue.CreateTensorValueFromMemory(new[]{offset},[]);
                    var after=decoder.Run(run,asks,[words,before?[1]??emptyK,before?[2]??emptyV,heard[0],heard[1],place],outputs);
                    before?.Dispose();before=after;
                    var scores=after[0].GetTensorDataAsSpan<float>()[^tokens.Length..];
                    int best=0;
                    for(int i=1;i<scores.Length;i++)if(scores[i]>scores[best])best=i;
                    if(best==End)break;
                    if(said.Count>=most)return ""; // Cut off, so not what was said. The usual reader takes it.
                    said.Add(best);offset+=next.Length;next=[best];
                }
                return Text(said);
            }finally{before?.Dispose();}
        }catch(OnnxRuntimeException)when(ct.IsCancellationRequested){throw new OperationCanceledException(ct);}
    }
    string ISpeechReader.Read(float[] pcm,CancellationToken ct)=>Read(pcm,ct);
    string Text(List<int> said){
        var bytes=new List<byte>();
        foreach(int id in said){
            string t=tokens[id];
            if(t.StartsWith("<|",StringComparison.Ordinal) && t.EndsWith("|>",StringComparison.Ordinal))continue;
            // A letter outside the list comes as its bytes, such as <0xE4>.
            if(t.Length==6 && t.StartsWith("<0x",StringComparison.Ordinal) && byte.TryParse(t.AsSpan(3,2),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out byte raw))bytes.Add(raw);
            else bytes.AddRange(Encoding.UTF8.GetBytes(t.Replace('\u2581',' ')));
        }
        return Encoding.UTF8.GetString(bytes.ToArray()).Trim();
    }
    public void Dispose(){encoder.Dispose();decoder.Dispose();}
}
