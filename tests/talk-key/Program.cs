// Runs on any system: dotnet run --project tests/talk-key
// Holding the talk key while the PC is busy. Every sample carries its own number, so a missing piece shows.
using System.Diagnostics;
using DrewOrbit;
using NAudio.Wave;

int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
async Task<(float[] Got,int Until)> Take(int busyAt,int busyFor,int releaseAt,bool stereo=false,bool held=true,int endpoint=0){
    WaveInEvent.Refuses16=stereo;WaveInEvent.Reset();
    var voice=new Voice{Held=held};Voice.Endpoint.Stops=endpoint;var done=new TaskCompletionSource();bool slept=false;
    var take=Task.Run(()=>voice.Go(_=>{if(!slept && busyFor>0 && WaveInEvent.Ms>=busyAt){slept=true;Thread.Sleep(busyFor);}},done));
    if(releaseAt>0){while(WaveInEvent.Ms<releaseAt)await Task.Delay(2);int until=WaveInEvent.Ms;done.TrySetResult();return(await take.WaitAsync(TimeSpan.FromSeconds(8)),until);}
    return(await take.WaitAsync(TimeSpan.FromSeconds(8)),0);
}
// Milliseconds missing in the middle, and the last one that is there.
(int Gap,int End) Read(float[] got){int gap=0;for(int i=1;i<got.Length;i++)gap+=Math.Abs((int)got[i]-(int)got[i-1]-1);return(gap,got.Length==0?0:(int)got[^1]);}

foreach(int busy in new[]{0,120,250,500,900}){
    var (got,until)=await Take(400,busy,1700);var (gap,end)=Read(got);
    Check(gap==0,$"busy for {busy} ms: {gap} ms missing in the middle");
    Check(end>=until-8,$"busy for {busy} ms: the last {until-end} ms before the release are missing");
    Check(end<=until+120,$"busy for {busy} ms: {end-until} ms after the release were kept");
}
// The key goes up while the PC is still busy.
foreach(int busy in new[]{200,350}){
    var (got,until)=await Take(900,busy,1050);var (gap,end)=Read(got);
    Check(gap==0 && end>=until-8,$"released while busy for {busy} ms: {gap} ms and the last {until-end} ms missing");
}
// A pause ends it by itself when no key is held, and nothing waits after that.
{var clock=Stopwatch.StartNew();var (got,_)=await Take(0,0,0,held:false,endpoint:640);var (gap,end)=Read(got);
 Check(gap==0 && end is >=630 and <=700,$"ended by the pause at {end}");Check(clock.ElapsedMilliseconds<1000,$"no waiting after a pause: {clock.ElapsedMilliseconds} ms");}
// A microphone that only gives 48 kHz stereo.
{var (got,until)=await Take(300,300,900,stereo:true);Check(got.Length>=(until-60) && got.Length<=until+150,$"48 kHz stereo: {got.Length} ms of {until}");}
// The microphone goes away while the key is held.
{WaveInEvent.DiesAt=300;string said="";try{await Take(0,0,900);}catch(IOException e){said=e.Message;}WaveInEvent.DiesAt=0;Check(said.StartsWith("Microphone disconnected"),"a lost microphone is said: "+said);}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;

namespace DrewOrbit{
    sealed class MicLevel{internal static readonly MicLevel Mine=new();internal void Offer(byte[] b,int n,float gain){}}
    sealed partial class Voice{
        const int Rate=16000;int InputDevice=1;float Gain=1;Func<bool,int,int>? ResolveDevice=null;
        internal volatile bool Held;
        static float Meter(ReadOnlySpan<short> pcm)=>0;
        internal Task<float[]> Go(Action<float> level,TaskCompletionSource done)=>Capture(level,done,default,1,()=>true);
        // Keeps one number for each millisecond.
        internal sealed class Endpoint:IDisposable{
            internal static int Stops;readonly List<float> all=[];int n;
            internal bool Add(ReadOnlySpan<short> pcm){foreach(short v in pcm)if(n++%16==0)all.Add(v);return Stops>0 && all.Count>=Stops;}
            internal bool Full=>false;internal float[] Finish()=>all.ToArray();public void Dispose(){}
        }
    }
}
namespace NAudio{enum MmResult{Ok,Bad=32} class MmException:Exception{public MmResult Result=MmResult.Bad;}}
namespace NAudio.Wave{
    record WaveFormat(int Rate,int Bits,int Channels);
    record Packet(byte[] Buffer,int BytesRecorded);
    record Ended(Exception? Exception);
    // Like Windows: buffers are filled in the order they were given, in real time, and sound without a free one is lost.
    // Like NAudio: one thread looks through the list from the first to the last.
    sealed class WaveInEvent:IDisposable{
        internal static bool Refuses16;internal static int DiesAt;static Stopwatch clock=new();
        internal static int Ms=>(int)clock.ElapsedMilliseconds;internal static void Reset()=>clock=new();
        sealed class Buffer(int size){internal readonly byte[] Data=new byte[size];internal volatile bool Done;}
        public int DeviceNumber,BufferMilliseconds,NumberOfBuffers;public WaveFormat? WaveFormat;
        public event EventHandler<Packet>? DataAvailable;public event EventHandler<Ended>? RecordingStopped;
        readonly System.Collections.Concurrent.ConcurrentQueue<Buffer> given=new();Buffer[] all=[];volatile bool on;readonly AutoResetEvent ready=new(false);
        public void StartRecording(){
            if(Refuses16 && WaveFormat!.Rate==16000)throw new NAudio.MmException();
            int per=WaveFormat!.Rate/16000*WaveFormat.Channels;
            all=Enumerable.Range(0,NumberOfBuffers).Select(_=>new Buffer(BufferMilliseconds*16*per*2)).ToArray();foreach(var b in all)given.Enqueue(b);
            on=true;clock.Restart();
            new Thread(()=>{for(int at=0;on;at++){
                int wait=(at+1)*BufferMilliseconds-Ms;if(wait>0)Thread.Sleep(wait);if(!given.TryDequeue(out var b))continue;
                for(int i=0;i<b.Data.Length/2;i++)BitConverter.TryWriteBytes(b.Data.AsSpan(i*2),(short)(at*BufferMilliseconds+i/per/16));
                b.Done=true;ready.Set();}}){IsBackground=true,Priority=ThreadPriority.Highest}.Start();
            new Thread(()=>{while(on){ready.WaitOne(50);if(DiesAt>0 && Ms>DiesAt)break;
                foreach(var b in all)if(b.Done){DataAvailable?.Invoke(this,new(b.Data,b.Data.Length));if(on){b.Done=false;given.Enqueue(b);}}}
                on=false;RecordingStopped?.Invoke(this,new(null));}){IsBackground=true}.Start();
        }
        public void StopRecording(){on=false;ready.Set();}
        public void Dispose()=>on=false;
    }
}
