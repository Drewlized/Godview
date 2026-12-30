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

    readonly SemaphoreSlim wake=new(0,1);
    TaskCompletionSource<bool>? pending,draining;
    bool closed;

    // A question must observe the decoded segment on the dispatcher before reading captions.
    internal Task<bool> Flush(){
        lock(buffer){
            if(closed)return Task.FromResult(false);
            if(count==0 && pending==null && draining!=null)return draining.Task;
            if(pending==null){
                pending=new(TaskCreationOptions.RunContinuationsAsynchronously);
                if(wake.CurrentCount==0)wake.Release();
            }
            return pending.Task;
        }
    }

    internal void Append(object? sender,WaveInEventArgs packet){
        long now=Environment.TickCount64;
        lock(buffer){
            if(closed)return;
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
        if(count>0)Array.Clear(buffer);
        count=start=0;
        overflow=false;
    }

    public async Task Listen(Func<long,string,string,bool,Task> publish,CancellationToken token){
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
            await publish(Environment.TickCount64,"Listening · "+device.FriendlyName,"",false).ConfigureAwait(false);
            await Pump(voice.CaptionOutput,publish,ended.Task,token).ConfigureAwait(false);
        }finally{
            source.DataAvailable-=Append;
            Close();
            source.StopRecording();
        }
    }

    internal void Close(){
        lock(buffer){
            closed=true;
            Reset();
            pending?.TrySetResult(false);
            draining?.TrySetResult(false);
            pending=draining=null;
        }
    }

    static bool HasSignal(ReadOnlySpan<float> samples){
        double power=0;
        foreach(float value in samples)power+=value*value;
        return power>=samples.Length*0.00000025;
    }

    internal async Task Pump(Func<float[],CancellationToken,Task<string?>> decode,
        Func<long,string,string,bool,Task> publish,Task ended,CancellationToken token){
        bool current=true,missed=false;
        while(true){
            await wake.WaitAsync(300,token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if(ended.IsCompleted)throw new InvalidOperationException("Output stopped.");
            float[] pcm;
            long at;
            bool gap;
            TaskCompletionSource<bool>? request;
            lock(buffer){
                if(closed)return;
                at=lastPacket;
                request=pending;pending=null;
                if(request==null && count<Rate*3.6 && Environment.TickCount64-at<420)continue;
                if(count<Rate/2){
                    // A short voiced tail cannot be decoded yet. Keep it for the next
                    // packet, but never silently substitute the preceding sentence.
                    bool expired=Environment.TickCount64-at>420;
                    if(count>0 && (expired || request!=null) && HasSignal(buffer.AsSpan(0,count))){
                        current=false;
                        if(expired)missed=true;
                    }
                    request?.TrySetResult(current);
                    if(expired)Reset();
                    continue;
                }
                draining=request;
                pcm=new float[count];
                int first=Math.Min(count,buffer.Length-start);
                Array.Copy(buffer,start,pcm,0,first);
                Array.Copy(buffer,0,pcm,first,count-first);
                gap=overflow || missed;
                Reset();
            }
            try{
                if(HasSignal(pcm)){
                    current=false;
                    var words=await decode(pcm,token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    if(ended.IsCompleted)throw new InvalidOperationException("Output stopped.");
                    lock(buffer){if(closed)return;}
                    current=!string.IsNullOrWhiteSpace(words);
                    await publish(at,words==null?"Mic has priority · skipped a segment":gap?"Listening · gap in captions":"Listening · local captions",words??"",gap).ConfigureAwait(false);
                    missed=!current;
                }else if(gap){
                    missed=true;
                    current=false;
                }
                request?.TrySetResult(current);
            }finally{
                Array.Clear(pcm);
                lock(buffer)draining=null;
                request?.TrySetResult(false);
            }
        }
    }
}
