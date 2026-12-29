// The native capture boundary is simulated. check.py inserts Voice.Capture unchanged.
using System.Runtime.InteropServices;

class CaptureFixture
{
    const int Rate=16000;
    int InputDevice=1;
    float Gain=1;
    Func<bool,int,int>? ResolveDevice;
    static float Meter(ReadOnlySpan<short> pcm) => 0;

    class Endpoint : IDisposable
    {
        public bool Add(ReadOnlySpan<short> pcm) => true;
        public float[] Finish() => [1];
        public void Dispose() {}
    }
    record WaveFormat(int Rate,int Bits,int Channels);
    record Packet(byte[] Buffer,int BytesRecorded);
    record Stopped(Exception? Exception);
    class WaveInEvent : IDisposable
    {
        public int DeviceNumber,BufferMilliseconds,NumberOfBuffers;
        public WaveFormat? WaveFormat;
        public event EventHandler<Packet>? DataAvailable;
        public event EventHandler<Stopped>? RecordingStopped;
        public void StartRecording()
        {
            if(DeviceNumber!=1)throw new Exception("Unexpected endpoint");
            if(disconnect) RecordingStopped?.Invoke(this,new(null));
            else DataAvailable?.Invoke(this,new(new byte[64],packetBytes));
        }
        public void StopRecording()=>RecordingStopped?.Invoke(this,new(null));
        public void Dispose() {}
    }
    static bool disconnect;
    static int packetBytes=64;

    // CAPTURE

    public static async Task Run(Action<bool,string> check)
    {
        var fixture=new CaptureFixture();
        foreach(string scenario in new[]{"disconnect","reindexed","during open","after capture","odd packet","oversized packet","negative packet","stable"})
        {
            disconnect=scenario=="disconnect";
            packetBytes=scenario switch {"odd packet"=>63,"oversized packet"=>66,"negative packet"=>-1,_=>64};
            int lookups=0;
            fixture.ResolveDevice=(_,_)=>{
                lookups++;
                return scenario=="reindexed" || (scenario=="during open" && lookups==2) ||
                    (scenario=="after capture" && lookups==3)?0:1;
            };
            try{
                var data=await fixture.Capture(_=>{},new TaskCompletionSource(),default,1);
                check(scenario=="stable" && data.Length==1,"capture completed on stable input");
            }
            catch(IOException){
                check(scenario!="stable",scenario+" rejects incomplete or mismatched audio");
            }
        }
    }
}
