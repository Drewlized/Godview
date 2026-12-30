using System;
using SoundFlow.Extensions.WebRtc.Apm;

namespace DrewOrbit;

// Removes GODVIEW's own voice from the microphone with the WebRTC echo
// canceller. 16 kHz mono in and out, any block size, same length returned.
// Output is about 18 ms late, and rumble below 100 Hz is removed.
// Call from one thread only, the one that reads the microphone queue.
internal sealed class EchoCanceller : IDisposable
{
    internal const int Rate=16000,Frame=160;
    // Fills the buffer with the played audio that ends at this position.
    internal delegate bool ReadPlayed(long end,float[] buffer);
    readonly ReadPlayed played;
    readonly AudioProcessingModule apm;
    readonly ApmConfig config;
    readonly StreamConfig format=new(Rate,1);
    readonly float[][] mic={new float[Frame]},echo={new float[Frame]},clean={new float[Frame]},ignored={new float[Frame]};
    readonly float[] ready=new float[Frame];
    int filled;
    long cursor,known;
    int owed;
    bool playing,failed;
    // The echo path is learned again after this much missing reference.
    const int MaxBehind=Rate/2;
    internal bool Working=>!failed;
    internal int Missing {get;private set;}

    internal EchoCanceller(ReadPlayed source)
    {
        played=source;
        apm=new AudioProcessingModule();
        config=new ApmConfig();
        try
        {
            config.SetEchoCanceller(true,false);
            // Change one thing at a time. GODVIEW has its own noise gate and gain.
            config.SetNoiseSuppression(false,NoiseSuppressionLevel.Low);
            config.SetGainController1(false,GainControlMode.AdaptiveDigital,-3,9,false);
            config.SetGainController2(false);
            config.SetHighPassFilter(false);
            Check(apm.ApplyConfig(config));
            Check(apm.Initialize());
        }
        catch{Dispose();throw;}
    }
    // Null when webrtc-apm.dll is missing or can't start on this computer.
    internal static EchoCanceller? TryCreate(ReadPlayed source)
    {
        try{return new EchoCanceller(source);}
        catch(Exception error)
            when(error is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException or TypeInitializationException or System.IO.FileNotFoundException or InvalidOperationException){return null;}
    }
    static void Check(ApmError error)
    {
        if(error!=ApmError.NoError)throw new InvalidOperationException("Echo cancellation failed: "+error);
    }

    // Returns false when the block was left unchanged. "at" is the playback
    // position when the packet arrived, or 0 when nothing is playing.
    internal bool Process(float[] block,long at)
    {
        if(failed)return false;
        Follow(at);
        // Work on a copy so a failure never leaves half a block processed.
        var output=(float[])block.Clone();
        try
        {
            for(int i=0;i<block.Length;i++)
            {
                mic[0][filled]=block[i];
                output[i]=ready[filled];
                if(++filled<Frame)continue;
                filled=0;
                NextEcho();
                Check(apm.ProcessReverseStream(echo,format,format,ignored));
                apm.SetStreamDelayMs(0);
                Check(apm.ProcessStream(mic,format,format,clean));
                clean[0].CopyTo(ready,0);
            }
        }
        catch(InvalidOperationException){failed=true;return false;}
        output.CopyTo(block,0);
        return true;
    }

    void Follow(long at)
    {
        if(at<=0){playing=false;owed=0;return;}
        if(!playing)
        {
            // Begin where the last playback ended, so every reply starts with
            // the same lead over the loudspeaker.
            cursor=Math.Max(known,at-MaxBehind);
            playing=true;
        }
        known=at;
        // Skip audio whose turn has already passed as silence. Without this
        // the reference would arrive after its own echo.
        int skip=(int)Math.Min(owed,known-cursor);
        if(skip>0){cursor+=skip;owed-=skip;}
        if(known-cursor>MaxBehind)cursor=known-MaxBehind;
    }
    void NextEcho()
    {
        if(playing && known-cursor>=Frame && played(cursor+Frame,echo[0])){cursor+=Frame;return;}
        Array.Clear(echo[0]);
        if(playing){owed+=Frame;Missing++;}
    }
    public void Dispose()
    {
        failed=true;
        format.Dispose();config.Dispose();apm.Dispose();
    }
}
