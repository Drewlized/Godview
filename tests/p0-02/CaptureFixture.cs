// The native capture boundary is simulated. check.py inserts Voice.Capture unchanged.
using System.Runtime.InteropServices;

class CaptureFixture
{
    const int Rate=16000;
    int InputDevice=1;
    float Gain=1;
    Func<bool,int,int>? ResolveDevice;
    static float Meter(ReadOnlySpan<short> pcm) => 0;

    bool Held=false;
    class Endpoint : IDisposable
    {
        public bool Add(ReadOnlySpan<short> pcm) => true;
        public float[] Finish() => [1];
        public bool Full => false;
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
        public void Late()
        {
            DataAvailable?.Invoke(this,new(new byte[64],64));
            RecordingStopped?.Invoke(this,new(new IOException("obsolete")));
        }
        public void StartRecording()
        {
            if(DeviceNumber!=1)throw new Exception("Unexpected endpoint");
            opens++;
            if(mode=="format" && WaveFormat!.Rate==16000)
                throw new NAudio.MmException((NAudio.MmResult)32,"open");
            if(mode=="format")
            {
                old!.Late();
                if(WaveFormat!.Rate!=48000 || WaveFormat.Channels!=2)throw new Exception("bad fallback");
            }
            if(mode=="open")throw new IOException("failed open");
            if(mode=="zero"){DataAvailable?.Invoke(this,new([],0));return;}
            if(mode=="cancel")cancel!.Cancel();
            if(disconnect) RecordingStopped?.Invoke(this,new(null));
            else DataAvailable?.Invoke(this,new(new byte[64],packetBytes));
        }
        public void StopRecording()=>RecordingStopped?.Invoke(this,new(null));
        public void Dispose()
        {
            old=this;disposals++;
            if(mode=="dispose")throw new IOException("failed dispose");
        }
    }
    static string mode="";
    static WaveInEvent? old;
    static CancellationTokenSource? cancel;
    static int opens,disposals;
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
                var data=await fixture.Capture(_=>{},new TaskCompletionSource(),default,1,()=>true);
                check(scenario=="stable" && data.Length==1,"capture completed on stable input");
            }
            catch(IOException){
                check(scenario!="stable",scenario+" rejects incomplete or mismatched audio");
            }
        }
        fixture.ResolveDevice=(_,_)=>1;
        foreach(string fault in new[]{"open","cancel","format","dispose","zero","stable","stable"})
        {
            mode=fault;
            opens=disposals=0;
            int packets=0;
            using var source=new CancellationTokenSource();
            cancel=source;
            string outcome="ok";
            var done=new TaskCompletionSource();
            try{await fixture.Capture(_=>packets++,done,source.Token,1,()=>true).WaitAsync(TimeSpan.FromSeconds(6));}
            catch(IOException ex){outcome=ex.Message;}
            catch(OperationCanceledException){outcome="cancel";}
            string expected=fault switch{
                "open"=>"failed open","dispose"=>"failed dispose","cancel"=>"cancel",
                "zero"=>"No microphone packets received.",_=>"ok"};
            check(outcome==expected && opens==disposals && opens==(fault=="format"?2:1),
                "bounded ownership "+fault+" "+outcome);
            old!.Late();
            check(packets==(fault is "open" or "cancel" or "zero"?0:1),
                "retired callback excluded "+fault);
        }
    }
}
