using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using DrewOrbit;
using SherpaOnnx;

// Synthetic rooms only. This does not replace a test with real speakers.
const int Rate=16000,Packet=512;
int failed=0;
void Assert(bool ok,string what){Console.WriteLine((ok?"PASS ":"FAIL ")+what);if(!ok)failed++;}
static double Power(float[] x,int from,int to){double p=0;for(int i=from;i<to;i++)p+=x[i]*x[i];return p/Math.Max(1,to-from);}
static double Db(double x)=>10*Math.Log10(Math.Max(x,1e-14));

// Loudspeaker, room and microphone.
static float[] Room(int seed,double seconds=.18){
    var r=new Random(seed);var h=new float[(int)(Rate*seconds)];
    h[0]=1;for(int i=24;i<h.Length;i++)h[i]=(float)((r.NextDouble()*2-1)*.22*Math.Exp(-6.9*i/h.Length));
    return h;
}
// Runs one recording. "played" is what the app wants to say.
(float[] old,float[] now,float[] mic) Run(float[] played,float[] near,double echoGain,int latency,int burst,int seed){
    Clock.Now=1000;
    var record=new PlaybackReference();var writer=new PlaybackReference.Writer(record,Rate);
    using var echo=new EchoCanceller(record.Copy);
    var filter=new MicrophoneFilter(record);var gate=new MicrophoneFilter(record);
    var room=Room(seed);var noise=new Random(seed+9);
    int n=(Math.Max(played.Length,near.Length)+Packet-1)/Packet*Packet;
    var heard=new float[n+latency+burst*2+room.Length];
    var mic=new float[n];var a=new float[n];var b=new float[n];
    int due=0;bool active=false;var pcm=new short[burst];
    for(int t=0;t<n;t+=Packet){
        Clock.Now=1000+t*1000L/Rate;
        // The speaker asks for whole buffers, as WaveOut does.
        while(due<=t){
            bool any=false;for(int i=0;i<burst;i++){float s=due+i<played.Length?played[due+i]:0;pcm[i]=(short)(s*32767);any|=pcm[i]!=0;}
            active=any || active && due<played.Length;
            if(active)writer.Add(pcm);
            // A small speaker distorts, then the room adds reflections.
            for(int i=0;i<burst;i++){
                float s=MathF.Tanh(pcm[i]/32768f*1.8f)/1.8f*(float)echoGain;if(s==0)continue;
                int start=due+i+latency;for(int j=0;j<room.Length && start+j<heard.Length;j++)heard[start+j]+=s*room[j];
            }
            due+=burst;
        }
        for(int i=t;i<t+Packet;i++)mic[i]=(float)(Math.Clamp(heard[i]+(i<near.Length?near[i]:0),-1,1)+(noise.NextDouble()*2-1)*.0006);
        var x=mic.AsSpan(t,Packet).ToArray();var y=(float[])x.Clone();
        long at=record.Position;
        echo.Process(y,at);
        // Echo is already gone, so only the noise gate of this filter is wanted.
        gate.Process(y,0);
        filter.Process(x,at);
        x.CopyTo(a,t);y.CopyTo(b,t);
    }
    return (a,b,mic);
}

static float[] Speech(float[] x){
    double k=Math.Exp(-2*Math.PI*600/Rate);var y=(float[])x.Clone();
    for(int pass=0;pass<4;pass++){double last=0,o=0;for(int i=0;i<y.Length;i++){double v=y[i];o=k*(o+v-last);last=v;y[i]=(float)o;}}
    return y;
}

// "missing" checks a computer where webrtc-apm.dll can't load.
if(args is ["missing"]){Assert(EchoCanceller.TryCreate((_,_)=>false)==null,"Without webrtc-apm the app keeps its current filter");return failed;}

// Checks that need no speech models.
{
    var r=new Random(4);var quiet=new float[Rate*4];var near=new float[Rate*4];
    for(int i=0;i<near.Length;i++)near[i]=(float)(.12*Math.Sin(i*.09)*Math.Max(0,Math.Sin(i*.0006))+.02*(r.NextDouble()*2-1));
    using(var plain=new EchoCanceller((_,_)=>false)){
        var got=new List<float>();
        for(int t=0;t+Packet<=near.Length;t+=Packet){var x=near.AsSpan(t,Packet).ToArray();plain.Process(x,0);got.AddRange(x);}
        // WebRTC always removes rumble below 100 Hz, which also shifts phase
        // just above it. Compare the speech band.
        var band=Speech(got.ToArray());var source=Speech(near);
        int lag=0;double best=double.MaxValue,power=0;
        for(int d=0;d<480;d++){double gap=0;for(int i=Rate;i<band.Length;i++)gap+=Math.Pow(band[i]-source[i-d],2);if(gap<best){best=gap;lag=d;}}
        for(int i=Rate;i<band.Length;i++)power+=source[i-lag]*source[i-lag];
        Assert(Db(best/power)<-15 && lag<=320,$"Nothing playing: speech is unchanged above 600 Hz ({Db(best/power):0} dB difference), {lag/16.0:0.0} ms late");
    }
    using var e=new EchoCanceller((_,_)=>false);
    foreach(int size in new[]{0,1,159,160,161,512,1000}){var x=new float[size];Assert(e.Process(x,0) && x.Length==size,$"Block of {size} samples keeps its length");}
    var z=new float[512];Assert(e.Process(z,99999) && z.All(float.IsFinite),"Playback record that is gone is treated as silence");
    e.Dispose();var k=new float[]{.5f};Assert(!e.Process(k,0) && k[0]==.5f && !e.Working,"After disposal audio passes through unchanged");
    var w=Stopwatch.StartNew();
    using var speed=new EchoCanceller((_,b)=>{for(int i=0;i<b.Length;i++)b[i]=(float)(r.NextDouble()*.2-.1);return true;});
    for(int i=1;i<=625;i++)speed.Process(new float[512],i*512L);
    Console.WriteLine($"INFO 20 s of audio took {w.ElapsedMilliseconds} ms ({w.Elapsed.TotalMilliseconds/625:0.00} ms per 32 ms packet)");
}

string? models=args.FirstOrDefault();
if(models==null){Console.WriteLine("Speech checks skipped. Pass a folder with the Kokoro and live speech models to run them.");return failed==0?0:1;}

string kokoro=Path.Combine(models,"kokoro-int8-multi-lang-v1_0");
OfflineTts? tts=null;
float[] Say(string text,int voice){
    string cache=Path.Combine(models,"cache");Directory.CreateDirectory(cache);
    string file=Path.Combine(cache,voice+"-"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..12]+".f32");
    if(!File.Exists(file)){
        if(tts==null){
            var c=new OfflineTtsConfig();c.Model.Kokoro.Model=Path.Combine(kokoro,"model.int8.onnx");c.Model.Kokoro.Voices=Path.Combine(kokoro,"voices.bin");
            c.Model.Kokoro.Tokens=Path.Combine(kokoro,"tokens.txt");c.Model.Kokoro.DataDir=Path.Combine(kokoro,"espeak-ng-data");c.Model.Kokoro.Lang="en-us";c.Model.NumThreads=4;
            tts=new OfflineTts(c);
        }
        var g=tts.Generate(text,1,voice);var s=g.Samples;int m=(int)((long)s.Length*Rate/g.SampleRate);
        // Average each step so 24 kHz sound does not fold back at 16 kHz.
        var o=new float[m];for(int i=0;i<m;i++){double p=i*1.5;int q=(int)p;float f=(float)(p-q);float A(int z)=>z>0 && z+1<s.Length?.25f*s[z-1]+.5f*s[z]+.25f*s[z+1]:0;o[i]=A(q)*(1-f)+A(q+1)*f;}
        float peak=o.Max(MathF.Abs);for(int i=0;i<m;i++)o[i]*=.5f/peak;
        File.WriteAllBytes(file,MemoryMarshal.AsBytes(o.AsSpan()).ToArray());
    }
    return MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(file)).ToArray();
}
string z0=Path.Combine(models,"sherpa-onnx-streaming-zipformer-en-2023-06-26"),tail="-epoch-99-avg-1-chunk-16-left-128";
var live=new OnlineRecognizerConfig();
live.ModelConfig.Transducer.Encoder=Path.Combine(z0,"encoder"+tail+".int8.onnx");live.ModelConfig.Transducer.Decoder=Path.Combine(z0,"decoder"+tail+".int8.onnx");
live.ModelConfig.Transducer.Joiner=Path.Combine(z0,"joiner"+tail+".int8.onnx");live.ModelConfig.Tokens=Path.Combine(z0,"tokens.txt");live.ModelConfig.NumThreads=1;
var listener=new OnlineRecognizer(live);
string Hear(float[] x){
    using var s=listener.CreateStream();s.AcceptWaveform(Rate,x);s.AcceptWaveform(Rate,new float[Rate]);s.InputFinished();
    while(listener.IsReady(s))listener.Decode(s);
    return listener.GetResult(s).Text.Trim().ToLowerInvariant();
}
static float[] At(float[] x,int offset,int length,float gain=1){var y=new float[length];for(int i=0;i<x.Length && i+offset<length;i++)y[i+offset]=x[i]*gain;return y;}

string[] replies={
    "I found three videos about boats. The first one is about restoring an old wooden boat, and the second is about sailing alone across the Atlantic.",
    "Your calendar is open. You have a meeting with the design team at ten, and lunch with Sam at half past twelve."};
string[] orders={"Stop talking.","Go back to the first tab.","Please close this window."};
string[] keys={"stop","back","close"};
int Count(string s)=>s.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length;
int part=args.Length>1?int.Parse(args[1]):0,parts=args.Length>2?int.Parse(args[2]):1;
// Without echo, how many of the commands can the live model hear at all?
if(part==0){
    for(int o=0;o<orders.Length;o++)Console.WriteLine($"INFO No echo: \"{orders[o]}\" heard as [{Hear(At(Say(orders[o],16),Rate,Rate*4,.5f))}]");
}
int index=0;
foreach(double gain in new[]{.12,.35,.9})foreach(int latency in new[]{1600,3200,5600})for(int r=0;r<replies.Length;r++){
    if(index++%parts!=part)continue;
    var played=Say(replies[r],3);
    var (old,now,mic)=Run(played,new float[played.Length+Rate],gain,latency,1600,r+latency);
    int from=Rate*2,to=played.Length;double m=Power(mic,from,to);
    string h1=Hear(old),h2=Hear(now);
    Console.WriteLine($"ALONE|{gain}|{latency/16}|{Count(h1)}|{Count(h2)}|{Db(m/Power(old,from,to)):0.0}|{Db(m/Power(now,from,to)):0.0}|{h2}");
    for(int o=0;o<orders.Length;o++){
        var near=At(Say(orders[o],16),Rate*3,played.Length+Rate,.5f);
        var x=Run(played,near,gain,latency,1600,r+latency+o);
        string w1=Hear(x.old),w2=Hear(x.now);
        Console.WriteLine($"OVER|{gain}|{latency/16}|{(w1.Contains(keys[o])?1:0)}|{(w2.Contains(keys[o])?1:0)}|{keys[o]}|{w1}|{w2}");
    }
}
return failed==0?0:1;
