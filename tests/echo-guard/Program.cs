using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using DrewOrbit;
using SherpaOnnx;

// Everything the PC plays against a person who talks over it. Synthetic rooms only.
const int Rate=16000,Packet=512;
int failed=0,passed=0;
void Assert(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
static double Power(float[] x,int from,int to){double p=0;for(int i=from;i<to;i++)p+=x[i]*x[i];return p/Math.Max(1,to-from);}
static double Db(double x)=>10*Math.Log10(Math.Max(x,1e-14));
static float[] Room(int seed,double seconds=.18){
    var r=new Random(seed);var h=new float[(int)(Rate*seconds)];
    h[0]=1;for(int i=24;i<h.Length;i++)h[i]=(float)((r.NextDouble()*2-1)*.22*Math.Exp(-6.9*i/h.Length));
    return h;
}
static void Mix(float[] room,float s,Span<float> into){
    int n=Math.Min(room.Length,into.Length),i=0;var v=new Vector<float>(s);
    for(;i+Vector<float>.Count<=n;i+=Vector<float>.Count)(new Vector<float>(into[i..])+v*new Vector<float>(room,i)).CopyTo(into[i..]);
    for(;i<n;i++)into[i]+=s*room[i];
}
// A tune with drums. shift gives the other channel other notes.
static float[] Music(int seed,int n,int shift=0){
    var r=new Random(seed);var y=new float[n];double[] notes={220,261.6,329.6,392,440,523,196,174.6};
    for(int s=0;s<n;s+=8000){
        double[] now={notes[(r.Next(8)+shift)%8],notes[(r.Next(8)+shift)%8]*1.5,notes[r.Next(8)]/2};
        for(int i=0;i<12000 && s+i<n;i++){
            double v=0,e=Math.Exp(-i/5000.0);foreach(double f in now)for(int k=1;k<6;k++)v+=Math.Sin(2*Math.PI*f*k*i/16000)/k*e*.12;
            if(i<1500)v+=(r.NextDouble()*2-1)*.5*Math.Exp(-i/250.0);
            y[s+i]+=(float)v;
        }
    }
    float peak=y.Max(MathF.Abs);for(int i=0;i<n;i++)y[i]*=.5f/peak;return y;
}
// Left and right reach the microphone on different ways. "Now" is what the app does with
// the new classes, "old" what it did before. own: Godview's own voice, which the old filter knows.
(float[] Old,float[] Now,float[] Mic,List<(double At,string Words)> Stops,double Cost,double Ear) Run(float[] left,float[] right,bool own,float[] near,double gain,int latency,int seed,OnlineRecognizer? listener=null,double drift=0,bool loopback=true,double change=0,double blind=0){
    Clock.Now=1000;int given=0;double turn=change>0?change*Rate:1e12;
    var record=new PlaybackReference();var writer=new PlaybackReference.Writer(record,Rate);
    var room=new RoomSound();using var guard=new EchoGuard(record,loopback?room:null,null,()=>given>=turn+blind*Rate?1:0);using var ear=listener==null?null:new StopEar(listener);
    var filter=new MicrophoneFilter(record);var gate=new MicrophoneFilter(record);
    
    var a=Room(seed);var b=Room(seed+100);var a2=Room(seed+50);var random=new Random(seed+9);
    int n=near.Length/Packet*Packet;var mic=new float[n];var old=new float[n];var fresh=new float[n];
    for(int i=0;i<Math.Min(n,left.Length);i++){
        // A small speaker distorts, then the room adds reflections.
        double place=i*(1+drift);int k=(int)place;float u=(float)(place-k);float Between(float[] v)=>k+1<v.Length?v[k]*(1-u)+v[k+1]*u:0;
        float l=MathF.Tanh(Between(left)*1.8f)/1.8f*(float)gain,r=MathF.Tanh(Between(right)*1.8f)/1.8f*(float)gain;int at=i+latency+(i>=turn?1300:0);if(at>=n || l==0 && r==0)continue;
        if(i>=turn)Mix(a2,l*.7f,mic.AsSpan(at));else if(ReferenceEquals(left,right))Mix(a,l,mic.AsSpan(at));else{Mix(a,l*.5f,mic.AsSpan(at));Mix(b,r*.5f,mic.AsSpan(at));}
    }
    for(int i=0;i<n;i++)mic[i]=(float)(Math.Clamp(mic[i]+near[i],-1,1)+(random.NextDouble()*2-1)*.0006);
    const long Start=1_000_000;var stops=new List<(double,string)>();int ownDue=0;double cost=0,earCost=0;
    for(int t=0;t+Packet<=n;t+=Packet){
        // The microphone's clock and the PC's differ by "drift". Packets arrive up to 6 ms late.
        double end=(t+Packet)*(1+drift);Clock.Now=1000+(long)(end*1000/Rate);
        int late=random.Next(96),sound=random.Next(400);
        while(given+160<=end+late-sound){
            var part=new float[160];for(int i=0;i<160;i++){int q=given+i;part[i]=q<left.Length?(left[q]+right[q])/2:0;}
            // After a change of the output, Windows gives the new one's sound a little later.
            if(given<turn || given>=turn+blind*Rate)room.Add(Start+given,part);given+=160;
        }
        while(own && ownDue<=end){
            // Godview hands its voice over in larger parts and earlier than it is heard.
            var pcm=new short[1440];for(int i=0;i<pcm.Length;i++){int q=ownDue+i;pcm[i]=(short)((q<left.Length?left[q]:0)*32767);}
            writer.Add(pcm);ownDue+=pcm.Length;
        }
        var x=mic.AsSpan(t,Packet).ToArray();var y=(float[])x.Clone();
        var stamp=new EchoGuard.Stamp(record.Position,Start+(long)end+late);
        filter.Process(x,stamp.Own);x.CopyTo(old,t);
        var w=Stopwatch.StartNew();
        bool removed=guard.Process(y,stamp);cost+=w.Elapsed.TotalMilliseconds;
        gate.Process(y,removed?0:stamp.Own);y.CopyTo(fresh,t);
        w.Restart();var said=ear?.Push(guard.Open,guard.Played,guard.Playing);earCost+=w.Elapsed.TotalMilliseconds;
        if(said is {} got)stops.Add((t/(double)Rate,got.Words));
    }
    return(old,fresh,mic,stops,cost*Packet/n,earCost*Packet/n);
}
static float[] At(float[] x,int offset,int length,float gain=1){var y=new float[length];for(int i=0;i<x.Length && i+offset<length;i++)y[i+offset]=x[i]*gain;return y;}

// Checks without models.
{
    var tone=Enumerable.Range(0,Rate*8).Select(i=>(float)(.3*Math.Sin(i*.21)*Math.Abs(Math.Sin(i*.0007))+.1*Math.Sin(i*.93))).ToArray();
    foreach(int rate in new[]{16000,44100,48000,96000}){
        var room=new RoomSound();var writer=new RoomWriter(room,rate);int size=rate/100;var r=new Random(1);
        for(int k=0;k<150;k++){var part=new float[size];for(int i=0;i<size;i++)part[i]=(float)(.3*Math.Sin((k*size+i)*2*Math.PI*440/rate));writer.Add(part,50+k*.01+r.NextDouble()*.002);}
        var got=new float[4000];room.Read(RoomSound.At(50.9),1,got);double sin=0,cos=0,all=0;
        for(int i=0;i<got.Length;i++){double p=(RoomSound.At(50.9)-RoomSound.At(50)+i)*2*Math.PI*440/16000;sin+=got[i]*Math.Sin(p);cos+=got[i]*Math.Cos(p);all+=got[i]*got[i];}
        double level=2*Math.Sqrt(sin*sin+cos*cos)/got.Length,ms=Math.Atan2(cos,sin)/(2*Math.PI*440)*1000,rest=all/got.Length-level*level/2;
        // Within a period of 2.3 ms. The moments themselves are up to 2 ms uneven.
        Assert(Math.Abs(level-.3)<.01 && Math.Abs(ms)<1.15 && rest<2e-5,$"{rate} Hz arrives at the right moment and strength: {level:0.000} {ms:0.00} ms, rest {rest:0.0e0}");
    }
    {
        var room=new RoomSound();room.Add(1000,[1,1,1,1]);room.Add(1002,[1,1]);room.Add(1004,new float[8]);var two=new float[2];room.Read(1002,1,two);Assert(two[0]>1.9f,"two outputs add up");
        room.Add(200000,new float[16]);room.Read(1000,1,two);Assert(two[0]==0 && !room.Heard(200000,600) && room.Heard(1010,600),"old sound is gone after two seconds");
    }
    var silent=new float[Rate*6];var voice=At(tone,Rate,Rate*6);
    var plain=Run(silent,silent,false,voice,0,480,1);
    Assert(Db(Power(plain.Now,Rate*2,Rate*5)/Power(plain.Mic,Rate*2,Rate*5)) is > -1.5 and <1.5,"nothing plays: a voice keeps its strength");
    var hiss=new Random(3);var video=tone.Select((v,i)=>v*.3f+(float)((hiss.NextDouble()-.5)*.4*Math.Abs(Math.Sin(i*.0004)))).ToArray();
    foreach(double drift in new[]{0,.00005,-.00005}){var x=Run(video,video,false,new float[tone.Length],.35,800,2,null,drift);double cut=Db(Power(x.Mic,Rate*5,Rate*7)/Power(x.Now,Rate*5,Rate*7));Assert(cut>15,$"a video is gone, clocks {drift*1e6:0} millionths apart: {cut:0} dB");}
    var alone=Run(tone,tone,true,new float[tone.Length],.35,3200,3,null,0,false);Assert(Db(Power(alone.Mic,Rate*5,Rate*7)/Power(alone.Now,Rate*5,Rate*7))>20,"without the loudspeaker's sound, Godview's own voice is still removed");
    using var guard=new EchoGuard(new PlaybackReference(),new RoomSound(),()=>false);
    foreach(int size in new[]{512,512,480,511,1,1000}){var x=new float[size];guard.Process(x,new(0,5000));Assert(x.Length==size && x.All(float.IsFinite) && guard.Open.Length is 0 || guard.Open.Length==size,"any packet size "+size);}
    var once=new StopEar.Once();
    Assert(once.Main("stop",false,1000) && once.Ear(1100) && !once.Main("stop",true,1400) && once.Main("stop the music",true,1500) && once.Main("stop",true,3200) && !once.Ear(3300) && once.Ear(5300),"one stop counts once, and a later one counts again");
    Console.WriteLine($"{(failed==0?"PASS":"FAILED")} {passed} echo guard checks, {plain.Cost:0.00} ms for each packet of 32 ms");
}
string? models=args.FirstOrDefault();
if(models==null){Console.WriteLine("Speech checks skipped. Pass a folder with the Kokoro and live speech models.");return failed==0?0:1;}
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
live.ModelConfig.Transducer.Joiner=Path.Combine(z0,"joiner"+tail+".int8.onnx");live.ModelConfig.Tokens=Path.Combine(z0,"tokens.txt");live.ModelConfig.NumThreads=1;live.EnableEndpoint=1;live.Rule1MinTrailingSilence=2.2f;live.Rule2MinTrailingSilence=.43f;live.Rule3MinUtteranceLength=24;
var listener=new OnlineRecognizer(live);
// As the live listener does: words so far, and a sentence at each pause.
(bool Stop,string All) Listen(float[] x){
    using var s=listener.CreateStream();bool stop=false;string all="";
    for(int t=0;t<x.Length+Rate;t+=Packet){
        s.AcceptWaveform(Rate,t<x.Length?x.AsSpan(t,Math.Min(Packet,x.Length-t)).ToArray():new float[Packet]);
        while(listener.IsReady(s))listener.Decode(s);
        if(listener.IsEndpoint(s)){string w=listener.GetResult(s).Text.Trim();stop|=StopRequest.Is(w);all+=" "+w;listener.Reset(s);}
    }
    string last=listener.GetResult(s).Text.Trim();stop|=StopRequest.Is(last);
    return(stop,(all+" "+last).Trim().ToLowerInvariant());
}
int Count(string s)=>s.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length;
var watch=Stopwatch.StartNew();
double gain=args.Length>1?double.Parse(args[1],System.Globalization.CultureInfo.InvariantCulture):.35;
string kindWanted=args.Length>2?args[2]:"";
var own=Say("I found three videos about boats. The first one is about restoring an old wooden boat, and the second is about sailing alone across the Atlantic. Your calendar is open. You have a meeting with the design team at ten.",3);
var talk=Say("Welcome back to the channel. Today we are looking at how a small engine works, and why it can fail in cold weather. First we remove the cover and check the valve. It should move freely.",7);
var says=Say("The bus does not stop here. You can stop at any time. Stop. Look at the top shelf in the shop. Please stop talking. We never stop learning.",7);
var music=Music(3,Rate*14);var other=Music(3,Rate*14,3);
// The sound moves to another output after 7 seconds: other way, other delay, other strength.
if(kindWanted=="change"){
    foreach(double blind in new[]{.2,1.6}){
        int[] stop=new int[2],order=new int[2];int n=0;string misses="";
        foreach(double after in new[]{.3,1.5,3,5})foreach(float level in new[]{.5f,.15f}){
            var x=Run(talk,talk,false,At(Say("Stop.",16),(int)(Rate*(7+after)),Rate*15,level),gain,1600,n+3,listener,0,true,7,blind);n++;
            if(Listen(x.Old).Stop)stop[0]++;if(Listen(x.Now).Stop || x.Stops.Any(e=>e.At>7))stop[1]++;else misses+=$" [{after} s, {level}]";
            var y=Run(talk,talk,false,At(Say("Please close this window.",16),(int)(Rate*(7+after)),Rate*15,level),gain,1600,n+3,null,0,true,7,blind);
            if(Listen(y.Old).All.Contains("close"))order[0]++;if(Listen(y.Now).All.Contains("close"))order[1]++;
        }
        var quiet=Run(talk,talk,false,new float[talk.Length+Rate],gain,1600,5,listener,0,true,7,blind);var h=Listen(quiet.Now);
        Console.WriteLine($"{gain} output changes, new sound known after {blind} s: stop {stop[0]} -> {stop[1]} of {n} | requests {order[0]} -> {order[1]} of {n} | words from the PC {Count(Listen(quiet.Old).All)} -> {Count(h.All)}: {h.All} | false stops {quiet.Stops.Count}{misses}");
        Assert(quiet.Stops.Count==0 && !h.Stop,"a change says no stop");Assert(stop[1]>=stop[0],"a change makes stop no harder");
    }
    return failed==0?0:1;
}
// Nobody speaks. Every stop here is false. Godview, a video and other voices say "stop" in many ways.
if(kindWanted=="nobody"){
    string[] texts=["The bus does not stop here. You can stop at any time. Stop. Look at the top shelf in the shop. Please stop talking. We never stop learning.",
        "Stop. That was the last word of the story. Then everything was quiet. Stop it now. The end.",
        "Your timer is done. Say stop to end it. I can stop reading at any time. Should I stop?",
        "Welcome back to the channel. Today we are looking at how a small engine works, and why it can fail in cold weather. First we remove the cover and check the valve. It should move freely.",
        "He got up and walked to the shop. The top step was wet. Start again. It was hot, and the pot was on the stove."];
    int before=0,main=0,extra=0,runs=0;double minutes=0;string which="";
    foreach(string text in texts)foreach(int who in new[]{3,7,16})foreach(bool mine in new[]{true,false}){
        var x0=Say(text,who);var x=Run(x0,x0,mine,new float[x0.Length+Rate],gain,mine?3200:1600,runs+20,listener);runs++;minutes+=x0.Length/(60.0*Rate);
        if(Listen(x.Old).Stop)before++;if(Listen(x.Now).Stop)main++;extra+=x.Stops.Count;foreach(var e in x.Stops)which+=$" [{(mine?"own":"video")} {who} {text[..12]} {e.At:0.0} {e.Words}]";
    }
    Console.WriteLine($"{gain} nobody speaks, {runs} recordings, {minutes:0.0} minutes: recordings with a false stop {before} -> {main} main, {extra} stops from the ear{which}");
    int wrong=0,other2=0;string heard="";
    foreach(string words in new[]{"Stop the music.","Stop the timer in the kitchen.","Start the video again.","Open the shop page."})foreach(var under in new[]{talk,own})foreach(float level in new[]{.5f,.15f}){
        var x=Run(under,under,ReferenceEquals(under,own),At(Say(words,16),Rate*5,Rate*10,level),gain,1600,other2+40,listener);other2++;if(x.Stops.Count>0){wrong++;heard+=$" [{words} {level}: {x.Stops[0].Words}]";}
    }
    Console.WriteLine($"{gain} another request is said: {wrong} of {other2} taken for a stop by the ear{heard}");
    Assert(main<=before && extra==0,"no false stops");Assert(wrong==0,"another request is no stop");
    return failed==0?0:1;
}
foreach(var (kind,left,right) in new[]{("own voice",own,own),("video",talk,talk),("music",music,music),("stereo music",music,other),("video says stop",says,says)}){
    if(!kind.StartsWith(kindWanted) || kindWanted=="video" && kind!="video")continue;
    int[] stop=new int[3],order=new int[2];int stops=0,orders2=0;double cost=0;string misses="";
    if(kind!="video says stop"){
        foreach(string words in new[]{"Stop.","Stop talking.","Stop it now."})foreach(int who in new[]{16,2})foreach(float level in new[]{.5f,.15f}){
            var near=At(Say(words,who),Rate*(level>.3f?5:7),Rate*10,level);int latency=who==16?640:kind=="own voice"?3200:1600;
            var x=Run(left,right,kind=="own voice",near,gain,latency,latency+stops,listener);stops++;cost+=x.Cost;
            bool was=Listen(x.Old).Stop,main=Listen(x.Now).Stop,ear=x.Stops.Any(e=>e.At>4.5);
            if(was)stop[0]++;if(main)stop[1]++;if(main||ear)stop[2]++;else misses+=$" [{words} {who} {level}]";
        }
        foreach(var (words,key) in new[]{("Go back to the first tab.","back"),("Please close this window.","close"),("Turn the volume down.","volume")})foreach(float level in new[]{.5f,.15f}){
            var x=Run(left,right,kind=="own voice",At(Say(words,16),Rate*5,Rate*10,level),gain,1600,orders2+7);orders2++;
            if(Listen(x.Old).All.Contains(key))order[0]++;if(Listen(x.Now).All.Contains(key))order[1]++;
        }
    }
    var quiet=Run(left,right,kind=="own voice",new float[left.Length+Rate],gain,1600,5,listener);var h1=Listen(quiet.Old);var h2=Listen(quiet.Now);
    Console.WriteLine($"{gain} {kind}: stop {stop[0]} -> {stop[1]} main, {stop[2]} with ear, of {stops} | requests {order[0]} -> {order[1]} of {orders2} | words from the PC {Count(h1.All)} -> {Count(h2.All)} | false stop {(h1.Stop?1:0)} -> {(h2.Stop?1:0)} main, {quiet.Stops.Count} ear | {quiet.Cost:0.00} ms + ear {quiet.Ear:0.00} ms{misses}");
    Assert(!h2.Stop && quiet.Stops.Count==0,kind+": nobody said stop");Assert(stop[2]>=stop[0] && !misses.Contains(" 0.5]"),kind+": a normal voice can always stop it");Assert(Count(h2.All)<=Math.Max(3,Count(h1.All)/4),kind+": what was played is not heard as words");
}
Console.WriteLine($"{watch.Elapsed.TotalSeconds:0} s");
return failed==0?0:1;
