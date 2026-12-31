using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading.Tasks;
using System.Runtime.InteropServices;
using DrewOrbit;
// What can go wrong with taking the PC's sound out of the microphone: headphones, Bluetooth, several outputs, a late or
// drifting signal, a mute, a jump. Made-up rooms, no models, nothing is played or recorded. About half a minute.
// With a folder that holds talk.f32 and person.f32 (16 kHz, 32-bit) it uses real speech instead of made-up sound.
const int Rate=16000,Packet=512,Long=Rate*48;
static float[] Room(int seed){var r=new Random(seed);var h=new float[2880];h[0]=1;for(int i=24;i<h.Length;i++)h[i]=(float)((r.NextDouble()*2-1)*.22*Math.Exp(-6.9*i/h.Length));return h;}
// Sound with the ups and downs of speech.
static float[] Talk(int seed,int n){
    var r=new Random(seed);var y=new float[n];double a=0,b=0,f=140;
    for(int s=0;s<n;){
        int len=r.Next(1600,4800);bool on=r.NextDouble()<.8,noisy=r.NextDouble()<.3;double c=r.Next(400,2600),top=.05+.2*r.NextDouble();f=r.Next(100,220);
        for(int i=0;i<len && s<n;i++,s++){
            double e=on?top*Math.Sin(Math.PI*i/len):0,x=noisy?r.NextDouble()*2-1:(s*f/Rate%1<.12?3:-.2)+.1*(r.NextDouble()-.5);
            double w=2*Math.PI*c/Rate,q=.95,o=x+2*q*Math.Cos(w)*a-q*q*b;b=a;a=o;y[s]=(float)(o*e*.25);
        }
    }
    return y;
}
static float[] Load(string file){var x=MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(file)).ToArray();var y=new float[Long];for(int i=0;i<Long;i++)y[i]=x[i%x.Length];return y;}
static void Level(float[] x,double wanted){double p=0;int n=0;foreach(float v in x)if(Math.Abs(v)>.002){p+=v*v;n++;}float g=(float)(wanted/Math.Sqrt(p/Math.Max(1,n)));for(int i=0;i<x.Length;i++)x[i]*=g;}
string? given=args.FirstOrDefault(Directory.Exists);
var talk=given==null?Talk(1,Long):Load(Path.Combine(given,"talk.f32"));Level(talk,.12);
var other=given==null?Talk(2,Long):talk[(Long/2)..].Concat(talk[..(Long/2)]).ToArray();Level(other,.12);
var person=given==null?Talk(3,Long):Load(Path.Combine(given,"person.f32"));Level(person,.056);
// The person speaks 3 s in every 6.
for(int i=0;i<Long;i++)if(i%(6*Rate)<3*Rate)person[i]=0;
var rows=new List<(string Name,Func<Case> Make)>{
    ("Loudspeakers",()=>new()),
    ("Loudspeakers, soft",()=>new(){Gain=_=>.08}),
    ("Loudspeakers, very loud",()=>new(){Gain=_=>1.2}),
    ("Headphones",()=>new(){Gain=_=>0}),
    ("Headphones that leak a little",()=>new(){Gain=_=>.01}),
    ("Bluetooth speaker, 150 ms late",()=>new(){Delay=_=>2400}),
    ("Bluetooth speaker, 300 ms late",()=>new(){Delay=_=>4800}),
    ("Bluetooth speaker, 500 ms late",()=>new(){Delay=_=>8000}),
    ("Speaker 800 ms late",()=>new(){Delay=_=>12800}),
    ("Speaker 1.3 s late",()=>new(){Delay=_=>20800}),
    ("Bluetooth 450 ms late, clocks 0.02% apart",()=>new(){Delay=_=>7200,Drift=.0002}),
    ("Bluetooth jumps from 500 to 300 ms after 24 s",()=>new(){Delay=t=>t<24*Rate?8000:4800}),
    ("Bluetooth jumps 60 ms every 12 s",()=>new(){Delay=t=>3200+(t/(12*Rate)%2)*960}),
    ("Clocks 0.005% apart",()=>new(){Drift=.00005}),
    ("Clocks 0.02% apart",()=>new(){Drift=.0002}),
    ("Clocks 0.05% apart",()=>new(){Drift=.0005}),
    ("Windows gives the sound 60 ms late",()=>new(){Late=960}),
    ("Windows gives the sound 1 s late",()=>new(){Late=16000}),
    ("Windows gives no sound",()=>new(){Late=int.MaxValue/2}),
    ("Windows' times jump 30 ms every 12 s",()=>new(){Stamp=t=>t/(12*Rate)%2*480}),
    ("Two speakers, 200 ms apart",()=>new(){Second=.25,SecondDelay=3700}),
    ("Speakers, and other sound on headphones",()=>new(){Unheard=true}),
    ("Changes between speakers and headphones every 12 s",()=>new(){Gain=t=>t/(12*Rate)%2==0?.35:0}),
    ("Muted after 24 s",()=>new(){Gain=t=>t<24*Rate?.35:0}),
    ("Volume up and down every 6 s",()=>new(){Gain=t=>t/(6*Rate)%2==0?.35:.1}),
    ("Cheap speaker that distorts",()=>new(){Rough=8}),
    ("Microphone that changes its own strength",()=>new(){Pump=true}),
    ("A TV that is not this PC",()=>new(){Tv=true}),
};
// How much of everything but the person is gone (dB, higher is better), and the longest worse second.
var results=new (double Early,double Later,double Worst,double Voice,double Taken,double Ms,int Wait,bool Useless)[rows.Count];
Parallel.For(0,rows.Count,new ParallelOptions{MaxDegreeOfParallelism=Math.Max(1,Math.Min(3,Environment.ProcessorCount-1))},r=>{
    var c=rows[r].Make();var random=new Random(9);var a=Room(5);var b=Room(6);var mic=new float[Long];var dry=new float[Long];var dry2=new float[Long];
    for(int i=0;i<Long;i++){
        double place=i*(1+c.Drift);int k=(int)place;float u=(float)(place-k),v=k+1<Long?talk[k]*(1-u)+talk[k+1]*u:0;
        float s=MathF.Tanh(v*(float)c.Rough)/(float)c.Rough;int at=i+480+c.Delay(i);if(at<Long)dry[at]+=(float)(s*c.Gain(at)/.12*.35);
        if(c.Second>0 && i+480+c.SecondDelay<Long)dry2[i+480+c.SecondDelay]+=(float)(s*c.Second/.12*.35);
        if(c.Tv)dry[i]=(float)(other[i]*.35/.12*.35);
    }
    // The gain is given as loudness of the sound beside a person at .056. Scale it to that.
    void Reverb(float[] x,float[] h){for(int i=0;i<Long;i++)if(x[i]!=0){int n=Math.Min(h.Length,Long-i);var to=mic.AsSpan(i,n);for(int j=0;j<n;j+=j<24?24:1)to[j]+=x[i]*h[j]*.3f;}}
    Reverb(dry,a);if(c.Second>0)Reverb(dry2,b);
    double pump=1,env=0;
    for(int i=0;i<Long;i++){
        mic[i]+=(float)((random.NextDouble()*2-1)*.0006);
        if(c.Pump){env+=(Math.Abs(mic[i]+person[i])-env)*.0005;pump+=(Math.Clamp(.03/(env+.005),.3,2)-pump)*.0002;mic[i]=(float)(mic[i]*pump);}
    }
    var near=person;if(c.Pump)near=person; // The change of strength is put on the other sound only, so the person can be compared.
    var room=new RoomSound();var guard=new EchoGuard(new PlaybackReference(),room,()=>true,()=>0);
    const long Start=1_000_000;long sent=0;var got=new float[Long];double cost=0;int taken=0,before=1,changed=0;
    for(int t=0;t+Packet<=Long;t+=Packet){
        double end=(t+Packet)*(1+c.Drift);int late=random.Next(96);
        while(sent+160<=end+late-random.Next(400)-(double)c.Late){
            var part=new float[160];for(int i=0;i<160;i++){long q=sent+i;part[i]=q<Long?talk[q]+(c.Unheard?other[q]:0):0;}
            room.Add(Start+sent+c.Stamp((int)sent),part);sent+=160;
        }
        var x=new float[Packet];for(int i=0;i<Packet;i++)x[i]=mic[t+i]+near[t+i];
        long w=System.Diagnostics.Stopwatch.GetTimestamp();
        if(guard.Process(x,new(0,Start+(long)end+late)))taken++;
        cost+=System.Diagnostics.Stopwatch.GetElapsedTime(w).TotalMilliseconds;
        // Back to where it belongs in time.
        if(t>=guard.Later*Packet)x.CopyTo(got,t-guard.Later*Packet);
        if(guard.Later!=before){before=guard.Later;changed=t;}
    }
    double Before(int from,int to){double p=0;for(int i=from;i<to;i++)p+=mic[i]*mic[i];return p/(to-from)+1e-9;}
    double After(int from,int to){double p=0;for(int i=from;i<to;i++){double d=got[i]-near[i];p+=d*d;}return p/(to-from)+1e-9;}
    static double Db(double x)=>10*Math.Log10(x);
    int last=Long-4*Packet;double worst=99;for(int s=0;s+Rate<=last;s+=Rate/2)worst=Math.Min(worst,After(s,s+Rate)<1e-6?0:Db(Before(s,s+Rate)/After(s,s+Rate)));
    if(changed>12*Rate)worst=-99; // It must settle early.
    // How clean the person is while speaking, against today.
    double with=0,without=0,own=0;for(int i=0;i<last;i++)if(near[i]!=0){double d=got[i]-near[i];with+=d*d;without+=mic[i]*mic[i];own+=near[i]*near[i];}
    results[r]=(Db(Before(0,6*Rate)/After(0,6*Rate)),Db(Before(12*Rate,last)/After(12*Rate,last)),worst,Db(own/with)-Db(own/without),(double)taken*Packet/Long,cost*Packet/Long,guard.Later*32,guard.Useless);
});
Console.WriteLine($"{"",-52}{"first 6 s",10}{"later",8}{"worst 1 s",11}{"in speech",11}{"active",8}{"ms/packet",11}{"wait",8}  rests");
for(int r=0;r<rows.Count;r++){var x=results[r];Console.WriteLine($"{rows[r].Name,-52}{x.Early,10:0.0}{x.Later,8:0.0}{x.Worst,11:0.0}{x.Voice,11:0.0}{x.Taken,8:P0}{x.Ms,11:0.00}{x.Wait,5} ms  {(x.Useless?"yes":"")}");}

int failed=0;
void Check(bool ok,string what){if(!ok){failed++;Console.WriteLine("FAIL "+what);}}
for(int r=0;r<rows.Count;r++){
    var x=results[r];string name=rows[r].Name;
    Check(x.Worst>-5,name+": never clearly more sound than without, not even for a second");
    Check(x.Voice>-.5,name+": the person is never worse to understand");
    if(name is "Headphones" or "Windows gives no sound" or "Windows gives the sound 1 s late" or "A TV that is not this PC")Check(x.Taken<.005,name+": the microphone is left as it is");
    if(name is "Headphones" or "Muted after 24 s")Check(x.Useless,name+": the listener for stop rests");
    if(name.StartsWith("Loudspeakers") || name.StartsWith("Clocks") || name is "Bluetooth speaker, 150 ms late" or "Bluetooth speaker, 300 ms late" or "Bluetooth speaker, 500 ms late" or "Speaker 800 ms late" or "Windows gives the sound 60 ms late" or "Two speakers, 200 ms apart")Check(x.Later>8,name+": most of the sound is gone");
}
Console.WriteLine(failed==0?"All passed":failed+" failed");return failed;

sealed class Case{
    internal Func<int,double> Gain=_=>.35;internal Func<int,int> Delay=_=>0,Stamp=_=>0;internal double Drift,Second,Rough=1.8;
    internal int Late,SecondDelay;internal bool Unheard,Pump,Tv;
}

