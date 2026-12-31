using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace DrewOrbit;

/// <summary>Plays the sounds of an opening or a menu style. Godview's hearing knows them like its own voice, so it
/// can take them out of the microphone.</summary>
internal sealed class OpeningSound
{
    /// <summary>Set once the voice is there. Before that Windows' normal speaker is used and nothing listens yet.</summary>
    internal static Func<int>? Speaker;
    internal static PlaybackReference? Reference;

    sealed class Source(short[] sound,Func<bool> hushed):IWaveProvider{
        PlaybackReference.Writer? writer;int at,left=Fade;
        const int Fade=OpeningScore.Rate/20;
        short[] mono=[];
        public WaveFormat WaveFormat{get;}=new(OpeningScore.Rate,16,2);
        public int Read(byte[] buffer,int offset,int count){
            int frames=Math.Min(count/4,(sound.Length-at)/2);
            if(frames<=0 || left<=0)return 0;
            if(mono.Length<frames)mono=new short[frames];
            bool quiet=hushed();
            for(int i=0;i<frames;i++,at+=2){
                double g=quiet?Math.Max(0,left--)/(double)Fade:1;
                short l=(short)(sound[at]*g),r=(short)(sound[at+1]*g);int o=offset+4*i;
                buffer[o]=(byte)l;buffer[o+1]=(byte)(l>>8);buffer[o+2]=(byte)r;buffer[o+3]=(byte)(r>>8);
                mono[i]=(short)((l+r)/2);
            }
            if(writer==null && Reference is {} reference)writer=new(reference,OpeningScore.Rate);
            writer?.Add(mono.AsSpan(0,frames));
            return frames*4;
        }
    }
    volatile bool hush;
    /// <summary>Fades it out in a twentieth of a second.</summary>
    internal void Hush()=>hush=true;
    internal static Func<bool>? Silent;
    internal static OpeningSound Play(short[] sound){
        var it=new OpeningSound();
        if(Silent?.Invoke()==true)return it; // The person is in a call.
        _=Task.Run(()=>{
            try{
                using var ended=new ManualResetEventSlim();
                using var output=new WaveOutEvent{DeviceNumber=Speaker?.Invoke()??-1,DesiredLatency=70};
                output.PlaybackStopped+=(_,_)=>ended.Set();
                output.Init(new Source(sound,()=>it.hush));
                if(it.hush)return;
                output.Play();ended.Wait(TimeSpan.FromSeconds(sound.Length/2d/OpeningScore.Rate+3));output.Stop();
            }catch(Exception e){Trace.WriteLine("Opening sound: "+e.GetType().Name);} // No speaker. The picture goes on without.
        });
        return it;
    }
}
