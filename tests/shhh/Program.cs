using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DrewOrbit;

// "Shhh" from the microphone, and everything that sounds a little like it. All sounds are made here.
// With a folder as argument it also counts how often recordings in it (.wav, 16 kHz mono) set it off.
const int Rate=16000;
int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else failed++;Console.WriteLine((ok?"PASS ":"FAIL ")+what);}

// Noise with a given loudness for every pitch.
float[] Noise(int seed,double seconds,double level,Func<double,double> loud){
    const int taps=257;var h=new double[taps];
    for(int n=0;n<taps;n++){
        double sum=0;for(int k=0;k<=200;k++)sum+=Math.Sqrt(loud(k*40.0))*Math.Cos(Math.PI*k*(n-128)/200)*(k is 0 or 200?.5:1);
        h[n]=sum*(.5-.5*Math.Cos(2*Math.PI*n/(taps-1)));
    }
    var r=new Random(seed);int count=(int)(seconds*Rate);var white=new double[count+taps];
    for(int i=0;i<white.Length;i++)white[i]=Math.Sqrt(-2*Math.Log(1-r.NextDouble()))*Math.Cos(2*Math.PI*r.NextDouble());
    var y=new float[count];double power=0;
    for(int i=0;i<count;i++){double s=0;for(int j=0;j<taps;j++)s+=h[j]*white[i+j];y[i]=(float)s;power+=s*s;}
    float gain=(float)(level/Math.Sqrt(power/count));for(int i=0;i<count;i++)y[i]*=gain;
    return y;
}
float[] Fade(float[] x,double start,double end){
    int a=Math.Max(1,(int)(start*Rate)),b=Math.Max(1,(int)(end*Rate));
    for(int i=0;i<x.Length;i++)x[i]*=Math.Min(1,Math.Min((i+1f)/a,(x.Length-i)/(float)b));
    return x;
}
double Hill(double f,double at,double wide)=>1/(1+Math.Pow((f-at)/wide,4));
// Loud around one pitch between 2.5 and 4.5 kHz, weak below, weaker above 6 kHz. Measured on "sh" in recorded speech.
float[] Shhh(int seed,double seconds,double level,double pitch=3300)=>
    Fade(Noise(seed,seconds,level,f=>Hill(f,pitch,1100)+(f<1300?.004:.05)),.05,.08);
float[] Speech(int seed,double seconds,double level){
    var r=new Random(seed);int n=(int)(seconds*Rate);var y=new float[n];double phase=0;
    for(int i=0;i<n;i++){
        double t=i/(double)Rate,syllable=Math.Max(0,Math.Sin(2*Math.PI*3.4*t+seed)),pitch=120+25*Math.Sin(t*2.1+seed);
        phase+=2*Math.PI*pitch/Rate;double s=0;for(int k=1;k<24;k++)s+=Math.Sin(k*phase)/k*(Hill(k*pitch,500,350)+.5*Hill(k*pitch,1700,300)+.02);
        y[i]=(float)(s*syllable*level);
    }
    // An "s" or "sh" of up to 0.2 seconds in every second.
    for(int at=Rate/3;at+Rate/4<n;at+=Rate){
        var hiss=Fade(Noise(seed+at,.08+.12*r.NextDouble(),level*.6,r.Next(2)==0?f=>Hill(f,3300,1100)+.004:f=>Hill(f,6500,1500)+.002),.02,.03);
        for(int i=0;i<hiss.Length;i++)y[at+i]=y[at+i]*.1f+hiss[i];
    }
    return y;
}
float[] Room(int seed,double seconds)=>Noise(seed,seconds,.0003,f=>1/(f+100));
float[] In(float[] room,float[] sound,double at){int a=(int)(at*Rate);for(int i=0;i<sound.Length && a+i<room.Length;i++)room[a+i]+=sound[i];return room;}
// When it hears a shhh, in seconds. own: GODVIEW's voice, which the loudspeaker also sends to the microphone.
List<double> Hear(float[] mic,float[]? own=null,Func<double,bool>? talking=null){
    var ear=new HushEar();var played=new PlaybackReference();var writer=new PlaybackReference.Writer(played,Rate);var clean=new MicrophoneFilter(played);
    var heard=new List<double>();
    for(int i=0;i+512<=mic.Length;i+=512){
        if(own!=null){
            var pcm=new short[512];for(int j=0;j<512;j++)pcm[j]=(short)Math.Clamp(own[i+j]*32767,-32767,32767);
            writer.Add(pcm);
        }
        var block=mic.AsSpan(i,512).ToArray();clean.Process(block,own==null?0:played.Position);
        if(ear.Push(block,talking?.Invoke(i/(double)Rate)??true))heard.Add((i+512)/(double)Rate);
    }
    return heard;
}

// It hears a shhh.
foreach(double seconds in new[]{.45,.7,1.1,2.0})foreach(double level in new[]{.008,.03,.12})foreach(double pitch in new[]{2900,3300,3900}){
    var heard=Hear(In(Room(1,seconds+2),Shhh((int)(pitch+seconds*100),seconds,level,pitch),1));
    Check(heard.Count==1 && heard[0]>=1+seconds-.15 && heard[0]<=1+seconds+.25,$"shhh of {seconds} s, level {level}, pitch {pitch}: {string.Join(", ",heard.Select(h=>h.ToString("0.00")))}");
}
Check(Hear(In(In(Room(2,4),Shhh(3,.5,.04),1),Shhh(4,.5,.04),2.2)).Count==2,"Shhh, shhh");
Check(Hear(In(Room(2,3),Shhh(3,.6,.04),1),talking:_=>false).Count==0,"Nothing when GODVIEW isn't talking");
Check(Hear(In(Room(2,3),Shhh(3,.6,.04),1),talking:t=>t>1.4).Count==0,"Nothing when it began to talk in the middle of the sound");
Check(Hear(In(Room(2,3),Shhh(3,.6,.04),1),talking:t=>t<1.3).Count==1,"Still heard when the answer ends meanwhile");

// Its own voice from the loudspeaker, alone and with a shhh over it.
int over=0;
foreach(double echo in new[]{.1,.3,.6})for(int seed=0;seed<4;seed++){
    var own=Speech(seed,5,.2);var back=new float[own.Length];
    for(int i=960;i<own.Length;i++)back[i]=(float)(echo*(own[i-960]+.35*(i>=1037?own[i-1037]:0)-.2*(i>=1190?own[i-1190]:0)));
    var room=In(Room(seed,5),back,0);
    Check(Hear(room.ToArray(),own).Count==0,$"Its own voice at {echo} doesn't silence it");
    var heard=Hear(In(room,Shhh(seed,.7,.05),2.3),own);
    if(heard.Count==1 && heard[0]>2.8)over++;
}
Check(over>=11,$"Shhh over its own voice: {over} of 12");

// Everything else.
void Never(string name,Func<int,float[]> make,int tries=6){
    int set=0;for(int i=0;i<tries;i++)set+=Hear(In(Room(i,6),make(i),1)).Count;
    Check(set==0,$"{name}: {set} false alarms in {tries}");
}
var lengths=new[]{.35,.6,1.0,1.6,2.4,4.8};
double Level(int i)=>new[]{.01,.03,.1}[i%3];
Never("TV static",i=>Fade(Noise(i,lengths[i],Level(i),f=>f is >200 and <7000?1:.001),.01,.01),6);
Never("White noise",i=>Fade(Noise(i,lengths[i],Level(i),f=>1),.01,.01));
Never("Rain or a shower",i=>Fade(Noise(i,lengths[i],Level(i),f=>1/(f+800)),.2,.2));
Never("A hiss just like a shhh that goes on",i=>Fade(Noise(i,3+i*.35,Level(i),f=>Hill(f,3300,1100)+.004),.05,.05));
Never("A hiss that slowly grows",i=>Fade(Noise(i,4,Level(i),f=>Hill(f,3300,1100)+.004),2.5,1.2));
Never("Breathing out",i=>Fade(Noise(i,lengths[i%5],Level(i)*.4,f=>Hill(f,1400,900)+.15*Hill(f,500,300)+.03),.15,.3));
Never("Breathing in",i=>Fade(Noise(i,lengths[i%5],Level(i)*.4,f=>Hill(f,1900,1300)+.08),.2,.1));
Never("Breath on the microphone",i=>Fade(Noise(i,lengths[i%5],Level(i),f=>1/(1+Math.Pow(f/300,2))+.001),.05,.2));
Never("A long s",i=>Fade(Noise(i,lengths[i%5],Level(i),f=>Hill(f,6800,1400)+.001),.04,.05));
Never("Speech with s and sh in it",i=>Speech(i,4.5,Level(i)*2),12);
Never("A slow word with sh",i=>{var sh=Fade(Noise(i,.4,.03,f=>Hill(f,3300,1100)+.004),.04,.01);var vowel=Speech(1,1,.3).Skip(Rate/20).Take(4000).ToArray();return [..sh,..vowel];});
Never("Clapping",i=>{var y=new float[4*Rate];for(int k=0;k<22;k++)In(y,Fade(Noise(i*100+k,.05,.12,f=>Hill(f,2500,1500)+.05),.002,.045),k*.17);return y;});
Never("A click",i=>Fade(Noise(i,.03,.2,f=>f>1500?1:.01),.001,.02));

// What the speech models write for it.
foreach(string s in new[]{"sh","Shh.","she","shhhh","ssh","sh sh","s","","hush"})Check(HushEar.Hushes(s,true),$"Right after a shhh \"{s}\" is no request");
foreach(string s in new[]{"stop","she is here","open Chrome","sh open Chrome","go on","no","yes","5"})Check(!HushEar.Hushes(s,true),$"\"{s}\" still counts");
foreach(string s in new[]{"shhh","Hush.","shush","sh"})Check(HushEar.Hushes(s,false),$"Written \"{s}\" also asks for quiet");
foreach(string s in new[]{"she","s","","chh","hush money","she sells"})Check(!HushEar.Hushes(s,false),$"\"{s}\" alone doesn't");

// The window's side of it.
{
    var p=new Popup();
    Check(!p.Only("sh") && p.voice.Quiet==0,"Without a voice, sh is left to the rest");
    p.voice.RecentOutput=true;
    Check(p.Only("shhh",false) && p.voice.Quiet==1 && p.Finals==0,"Written while it talks it silences the voice");
    p=new Popup{Heard="sh"};p.voice.RecentOutput=true;p.Sound();
    Check(p.voice.Quiet==1,"The sound silences the voice");p.voice.RecentOutput=false;
    Check(p.Only("she") && p.Heard=="" && p.Finals==1 && p.voice.Quiet==1,"and its leftover word is dropped");
    Check(!p.Only("stop") && !p.Only("open Chrome"),"but not stop, or a request");
    p.Later(Popup.HushWords+10);Check(!p.Only("she"),"Later the word counts again");
    p=new Popup{Mode=4};p.voice.RecentOutput=true;Check(!p.Only("shhh"),"A question is left alone");
}
foreach(var folder in args){
    int files=0,set=0;double minutes=0;
    Parallel.ForEach(System.IO.Directory.GetFiles(folder,"*.wav",System.IO.SearchOption.AllDirectories),file=>{
        var bytes=System.IO.File.ReadAllBytes(file);int at=44;for(int i=12;i+8<bytes.Length;){int size=BitConverter.ToInt32(bytes,i+4);if(bytes.AsSpan(i,4).SequenceEqual("data"u8)){at=i+8;break;}i+=8+size;}
        if(BitConverter.ToInt32(bytes,24)!=Rate || bytes[22]!=1)return;
        var x=new float[(bytes.Length-at)/2];for(int i=0;i<x.Length;i++)x[i]=BitConverter.ToInt16(bytes,at+2*i)/32768f;
        int n=Hear(x).Count;lock(args){files++;minutes+=x.Length/(double)Rate/60;set+=n;if(n>0)Console.WriteLine("  set off by "+file);}
    });
    Console.WriteLine($"{folder}: {set} times in {files} recordings, {minutes:0} minutes");
}
Console.WriteLine(failed==0?$"ALL {passed} PASSED":$"{failed} FAILED, {passed} passed");
return failed==0?0:1;

namespace DrewOrbit{
    // A stand-in for the window. src/HushTurn.cs runs on it unchanged.
    public partial class Popup{
        // The voice is silenced on another thread. Give it a moment before counting.
        internal sealed class Mouth{internal bool RecentOutput;int quiet;internal int Quiet{get{Thread.Sleep(60);return Volatile.Read(ref quiet);}}internal int By;internal void Hush(){By=Environment.CurrentManagedThreadId;Interlocked.Increment(ref quiet);}}
        internal sealed class Guess{internal void Reset(){}}
        internal readonly Mouth voice=new();readonly Guess predictions=new();
        static long ahead;static long Now=>Environment.TickCount64+ahead;
    partial void DropHush(string words,bool final,ref bool taken);
        bool standby;object? spokenPoint;int mode,phrase;string heard="";
        internal int Mode{set=>mode=value;}internal string Heard{get=>heard;init=>heard=value;}internal int Finals;
        void Hearing(string words,bool final){if(final)Finals++;}
        void DropDraft()=>_=(standby,spokenPoint,phrase);
        internal bool Only(string words,bool final=true)=>OnlyHush(words,final);
        internal void Sound()=>Hushed();internal void Later(int ms)=>ahead+=ms;
    }
}
