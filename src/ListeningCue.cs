using System;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
namespace DrewOrbit;
internal static class ListeningCue {
    internal static bool Enabled;
    internal static short[] Signal(){
        var data=new short[2880];
        for(int i=0;i<data.Length;i++){
            double t=i/16000d,u=i/(data.Length-1d);
            double phase=Math.Tau*(560*t+39*(u-(1-Math.Exp(-4*u))/4));
            double env=Math.Pow(Math.Sin(Math.PI*u),1.6)*Math.Exp(-2.3*u);
            data[i]=(short)(7700*env*(Math.Sin(phase)+.19*Math.Sin(2.01*phase)*Math.Exp(-6*u)));
        }
        return data;
    }
    sealed class Source(PlaybackReference reference):IWaveProvider{
        readonly PlaybackReference.Writer writer=new(reference,16000);
        readonly short[] data=Signal();
        int pos;
        public WaveFormat WaveFormat{get;}=new(16000,16,1);
        public int Read(byte[] buffer,int offset,int count){
            int n=Math.Min(count/2,data.Length-pos);
            if(n==0)return 0;
            Buffer.BlockCopy(data,pos*2,buffer,offset,n*2);
            writer.Add(data.AsSpan(pos,n));pos+=n;return n*2;
        }
    }
    internal static Task Play(Voice voice,CancellationToken token)=>Task.Run(()=>{
        try{
            if(token.IsCancellationRequested)return;
            using var output=new WaveOutEvent{DeviceNumber=voice.ResolveDevice?.Invoke(false,voice.OutputDevice)??voice.OutputDevice,DesiredLatency=60};
            output.Init(new Source(voice.OutputReference));
            if(token.IsCancellationRequested)return;
            output.Play();
            while(output.PlaybackState==PlaybackState.Playing&&!token.WaitHandle.WaitOne(15)){}
            output.Stop();
        }catch(Exception ex){System.Diagnostics.Trace.WriteLine("Listening cue: "+ex.GetType().Name);}
    });
}
