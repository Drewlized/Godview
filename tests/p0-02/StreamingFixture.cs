// Compile the actual Streaming.Listen method with controlled capture events.
// No real microphone, native recognizer, external accounts or audio files.
using System.Threading.Channels;
using NAudio.Wave;
using DrewOrbit;

internal sealed class StreamingFixture
{
    internal Action<float[]>? Observe;
    internal Action? Hushed;
    internal int Dropped;
    internal volatile MicHealth? Health;
    internal int CaptureRate {get;private set;}
    sealed class Reference { public long Position; public void Clear(){} }
    sealed class Voice
    {
        public float Gain=1;
        public Reference OutputReference=new();
        public CancellationTokenSource Route=new();
        public int Index=1;
        public bool Valid=true;
        public (CancellationToken Token,Func<bool> Current,Func<int> Resolve) CaptureRoute()
            =>(Route.Token,()=>Valid,()=>Valid?Index:throw new IOException("route retired"));
        public void Retire(){Valid=false;Route.Cancel();}
    }
    sealed class MicrophoneFilter(Reference reference)
    { public float Process(float[] pcm,long at)=>0; }
    sealed class Feed(StreamingFixture owner,Action<string,bool,float[]> deliver,Action<float[]?>? pause):IDisposable
    {
        public void Push(float[] block)=>deliver("fixture",true,block);
        public void Dispose(){}
    }
    sealed class WaveInEvent:IDisposable
    {
        public static Action<WaveInEvent>? Script;
        public static List<(int Device,int Rate)> Opens=[];
        public static int Stops,Disposals;
        public event EventHandler<WaveInEventArgs>? DataAvailable;
        public event EventHandler<StoppedEventArgs>? RecordingStopped;
        public int DeviceNumber,BufferMilliseconds,NumberOfBuffers;
        public WaveFormat WaveFormat=null!;
        public static (string ProductName,int Channels) GetCapabilities(int index)=>("fixture",2);
        public void StartRecording(){Opens.Add((DeviceNumber,WaveFormat.SampleRate));Script?.Invoke(this);}
        public void Packet(int bytes=3840,int capacity=3840)
        {
            var data=new byte[capacity];
            for(int i=0;i+1<capacity;i+=2){data[i]=0x00;data[i+1]=0x20;}
            DataAvailable?.Invoke(this,new WaveInEventArgs(data,bytes));
        }
        // Made-up "shhh": quiet, a rush of air between 2 and 6 kHz, quiet.
        public void Shhh()
        {
            var random=new Random(5);double a=0,b=0;
            for(int packet=0,n=0;packet<45;packet++)
            {
                var data=new byte[1024];
                for(int i=0;i<512;i++,n++)
                {
                    double y=random.NextDouble()*2-1+.2*a-.8*b;b=a;a=y; // Loudest near 4 kHz.
                    double z=y*(n is >8000 and <17000?.03:.00005);
                    BitConverter.TryWriteBytes(data.AsSpan(i*2),(short)(z*32767));
                }
                DataAvailable?.Invoke(this,new WaveInEventArgs(data,data.Length));
            }
        }
        public void Disconnect()=>RecordingStopped?.Invoke(this,new StoppedEventArgs());
        public void StopRecording(){Stops++;Disconnect();}
        public void Dispose()=>Disposals++;
    }

    // STREAMING

    internal static async Task Run(Action<bool,string> check)
    {
        async Task Case(string name, Action<WaveInEvent,Voice> script,
            bool expectDelivery,int[] expectedRates, bool canceled=false,
            int? expectedDrops=null)
        {
            using var token=new CancellationTokenSource();
            var voice=new Voice();
            var engine=new StreamingFixture();
            WaveInEvent.Opens.Clear();WaveInEvent.Stops=WaveInEvent.Disposals=0;
            WaveInEvent.Script=mic=>script(mic,voice);
            int delivered=0;
            Exception? error=null;
            try
            {
                await engine.Listen(voice,(words,final,pcm)=>{
                    if(final && pcm.Length>0)delivered++;
                    token.Cancel();
                },_=>{},token.Token).WaitAsync(TimeSpan.FromSeconds(8));
            }
            catch(Exception ex){error=ex;}
            finally{WaveInEvent.Script=null;voice.Route.Dispose();}
            bool result=(delivered==(expectDelivery?1:0))
                && WaveInEvent.Opens.Select(x=>x.Rate).SequenceEqual(expectedRates)
                && WaveInEvent.Opens.All(x=>x.Device==1)
                && WaveInEvent.Disposals==expectedRates.Length
                && engine.Health==null
                && (canceled?error is OperationCanceledException:error is IOException or NAudio.MmException)
                && (expectedDrops==null || engine.Dropped==expectedDrops);
            check(result,"streaming "+name+"; deliveries="+delivered+" opens="+string.Join(",",WaveInEvent.Opens.Select(x=>x.Rate))+" error="+error?.GetType().Name);
        }
        foreach(bool talking in new[]{true,false})
        {
            using var token=new CancellationTokenSource(700);
            var voice=new Voice();voice.OutputReference.Position=talking?1:0;
            int hushed=0;var engine=new StreamingFixture{Hushed=()=>{hushed++;token.Cancel();}};
            WaveInEvent.Script=mic=>{if(mic.WaveFormat.SampleRate==48000)throw new NAudio.MmException((NAudio.MmResult)32,"open");mic.Shhh();};
            try{await engine.Listen(voice,(_,_,_)=>{},_=>{},token.Token).WaitAsync(TimeSpan.FromSeconds(8));}catch(OperationCanceledException){}
            finally{WaveInEvent.Script=null;}
            check(hushed==(talking?1:0),"shhh from the microphone "+(talking?"is reported while GODVIEW talks":"means nothing while it is silent"));
        }
        await Case("positive complete packet",(mic,_)=>mic.Packet(),true,[48000],true);
        await Case("malformed stereo packet invalidates queued audio",(mic,_)=>{mic.Packet();mic.Packet(3);},false,[48000]);
        await Case("out-of-range packet",(mic,_)=>mic.Packet(3842),false,[48000]);
        await Case("zero byte packets are not valid speech",(mic,_)=>{mic.Packet(0);mic.Disconnect();},false,[48000]);
        await Case("disconnect rejects buffered audio",(mic,_)=>{mic.Packet();mic.Disconnect();},false,[48000]);
        await Case("overflow retires discontinuous utterance",(mic,_)=>{for(int i=0;i<65;i++)mic.Packet();},false,[48000],expectedDrops:1);
        await Case("endpoint index changed during start",(mic,voice)=>{mic.Packet();voice.Index=2;},false,[48000]);
        await Case("route generation revoked during start",(mic,voice)=>{mic.Packet();voice.Retire();},false,[48000]);
        await Case("format-only fallback",(mic,_)=>{
            if(mic.WaveFormat.SampleRate==48000)throw new NAudio.MmException((NAudio.MmResult)32,"open");
            mic.Packet(1280,1280);
        },true,[48000,16000],true);
        await Case("driver error does not fall back",(mic,_)=>throw new NAudio.MmException((NAudio.MmResult)4,"open"),false,[48000]);
        await Case("missing packets bounded by watchdog",(mic,_)=>{},false,[48000]);
    }
}
