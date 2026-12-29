using System;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;

namespace DrewOrbit;

// Runs off the dispatcher. One bounded PCM window, one local decode, no backlog.
internal sealed class PlaybackListener(Voice voice)
{
    const int Rate=16000;
    readonly float[] buffer=new float[Rate*5];
    int start,count;
    long lastPacket,ignoreUntil;
    bool overflow;

    TaskCompletionSource? pending;
    internal Task Flush(){
        lock(buffer)return (pending??=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
    }

    void Append(object? sender,WaveInEventArgs packet){
        long now=Environment.TickCount64;
        lock(buffer){
            if(voice.PlayingReply)ignoreUntil=now+450;
            if(now<ignoreUntil){
                Reset();
                return;
            }
            if(now-lastPacket>700 && count>0){
                Reset();
                overflow=true;
            }
            lastPacket=now;
            var samples=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,short>(packet.Buffer.AsSpan(0,packet.BytesRecorded));
            foreach(var sample in samples){
                if(count==buffer.Length){
                    start=(start+1)%buffer.Length;
                    count--;
                    overflow=true;
                }
                buffer[(start+count++)%buffer.Length]=sample/32768f;
            }
        }
    }

    void Reset(){
        Array.Clear(buffer);
        count=start=0;
        overflow=false;
    }

    public async Task Listen(Action<long,string,string> publish,CancellationToken token){
        token.ThrowIfCancellationRequested();
        using var device=WasapiLoopbackCapture.GetDefaultLoopbackCaptureDevice();
        using var source=new WasapiLoopbackCapture(device){WaveFormat=new WaveFormat(Rate,16,1)};
        var ended=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        source.RecordingStopped+=(_,_)=>ended.TrySetResult();
        source.DataAvailable+=Append;
        try{
            token.ThrowIfCancellationRequested();
            source.StartRecording();
            using var stop=token.Register(source.StopRecording);
            publish(Environment.TickCount64,"Listening · "+device.FriendlyName,"");
            using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(300));
            while(await timer.WaitForNextTickAsync(token).ConfigureAwait(false)){
                if(ended.Task.IsCompleted)throw new InvalidOperationException("Output stopped.");
                float[] pcm;
                long at;
                bool gap;
                TaskCompletionSource? request;
                lock(buffer){
                    at=lastPacket;
                    request=pending;pending=null;
                    if(request==null && count<Rate*3.6 && Environment.TickCount64-at<420)continue;
                    if(count<Rate/2){request?.TrySetResult();if(Environment.TickCount64-at>420)Reset();continue;}
                    pcm=new float[count];
                    int first=Math.Min(count,buffer.Length-start);
                    Array.Copy(buffer,start,pcm,0,first);
                    Array.Copy(buffer,0,pcm,first,count-first);
                    gap=overflow;
                    Reset();
                }
                try{
                    double power=0;
                    foreach(float value in pcm)power+=value*value;
                    if(power<pcm.Length*0.00000025)continue;
                    var words=await voice.CaptionOutput(pcm,token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    publish(at,words==null?"Mic has priority · skipped a segment":gap?"Listening · gap in captions":"Listening · local captions",words??"");
                }finally{Array.Clear(pcm);request?.TrySetResult();}
            }
        }finally{
            source.DataAvailable-=Append;
            try{source.StopRecording();}finally{lock(buffer){Reset();pending?.TrySetCanceled();pending=null;}}
        }
    }
}
