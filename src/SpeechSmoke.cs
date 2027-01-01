using System;
using System.IO;
using System.Linq;
using NAudio.Wave;

namespace DrewOrbit;

public partial class Popup
{
    // Invoked before the singleton, profile migration or WPF startup. Only the
    // normal model resolver uses the installed profile. No audio devices or UI.
    static int RunSpeechSmoke(string[] args)
    {
        if(args.Length is not (2 or 4) || args[0]!="--speech-smoke" ||
            (args.Length==4 && args[2]!="--smoke-root"))return 2;
        try{
            if(args.Length==4)AppPaths.UseIsolatedLocalDataRoot(args[3]);
            using var wav=new WaveFileReader(args[1]);
            var format=wav.WaveFormat;
            if(format.Encoding!=WaveFormatEncoding.Pcm || format.Channels!=1 || format.SampleRate!=16000 ||
               format.BitsPerSample!=16 || wav.Length is <=0 or >640000 || wav.Length%2!=0)
                throw new InvalidDataException("Expected up to 20 seconds of mono 16 kHz PCM16.");
            int finals=0,letters=0;
            using var recognizer=new Streaming();
            using var feed=new Streaming.Feed(recognizer,(words,final,_)=>{
                if(!final || !words.Any(char.IsLetterOrDigit))return;
                finals++;
                letters+=words.Count(char.IsLetterOrDigit);
            });
            byte[] block=new byte[1024];
            while(wav.Position<wav.Length){
                int n=wav.Read(block,0,block.Length);
                if(n==0 || n%2!=0)throw new InvalidDataException("Incomplete PCM data.");
                float[] samples=new float[n/2];
                for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(block,2*i)/32768f;
                feed.Push(samples);
            }
            // Let the production speech gate and recognizer end the utterance.
            for(int i=0;i<96 && finals==0;i++)feed.Push(new float[512]);
            Console.WriteLine($"speech-smoke finals={finals} characters={letters}");
            return finals>0?0:1;
        }catch(Exception ex){
            Console.Error.WriteLine("speech-smoke failed: "+ex.GetType().Name);
            return 3;
        }
    }
}
