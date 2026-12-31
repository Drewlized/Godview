using System;using System.IO;using System.Linq;using System.Runtime.InteropServices;
using DrewOrbit;using SherpaOnnx;
// Tries the counting of "Godview.exe --echo-check" with made-up rooms: loudspeakers, headphones and a PC that gives no sound.
// Arguments: folder of the live speech model, and a folder with talk.f32, stop.f32, calculator.f32 and long.f32 (16 kHz, 32-bit).
const int Rate=16000,Packet=512;int failed=0;
void Check(bool ok,string what){Console.WriteLine((ok?"ok   ":"FAIL ")+what);if(!ok)failed++;}
float[] Load(string n)=>MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(Path.Combine(args[1],n+".f32"))).ToArray();
string F(string n)=>Directory.GetFiles(args[0],n+"*.onnx").OrderBy(f=>n=="joiner"==f.Contains("int8")).ThenBy(f=>f.Contains("left-64")).First();
var cfg=new OnlineRecognizerConfig();cfg.ModelConfig.Transducer.Encoder=F("encoder");cfg.ModelConfig.Transducer.Decoder=F("decoder");cfg.ModelConfig.Transducer.Joiner=F("joiner");
cfg.ModelConfig.Tokens=Path.Combine(args[0],"tokens.txt");cfg.ModelConfig.NumThreads=1;cfg.EnableEndpoint=1;cfg.Rule1MinTrailingSilence=2.2f;cfg.Rule2MinTrailingSilence=.43f;cfg.Rule3MinUtteranceLength=24;
using var decoder=new OnlineRecognizer(cfg);
var talk=Load("talk");var stop=Load("stop");var calculator=Load("calculator");var longer=Load("long");
EchoCheck.Compare Try(double gain,bool sound){
    var room=new RoomSound();var c=new EchoCheck.Compare(decoder,new(new PlaybackReference(),room,()=>true,()=>0),sound=>{
        // The live reader stands in for the careful one.
        using var s=decoder.CreateStream();s.AcceptWaveform(Rate,sound);s.AcceptWaveform(Rate,new float[Rate/2]);while(decoder.IsReady(s))decoder.Decode(s);return decoder.GetResult(s).Text;});
    int n=(int)(Rate*(EchoCheck.Length+1))/Packet*Packet;var mic=new float[n];var r=new Random(3);var h=new float[2400];h[0]=1;for(int i=30;i<h.Length;i++)h[i]=(float)((r.NextDouble()*2-1)*.2*Math.Exp(-6.9*i/h.Length));
    if(gain>0)for(int i=0;i<n;i++){float v=(float)(talk[i%talk.Length]*gain);if(v==0)continue;int m=Math.Min(h.Length,n-i-700);for(int j=0;j<m;j++)mic[i+700+j]+=v*h[j];}
    foreach(var p in EchoCheck.Parts)if(p.Expect!=""){var x=p.Expect=="stop"?stop:p.Expect=="long"?longer:calculator;float g=p.Show.Contains("softly")?.5f:1;int at=(int)((p.From+1.2)*Rate);for(int i=0;i<x.Length;i++)mic[at+i]+=x[i]*g;}
    for(int t=0;t<n;t+=Packet){
        if(sound){var part=new float[Packet];for(int i=0;i<Packet;i++)part[i]=talk[(t+i)%talk.Length];room.Add(100000+t,part);}
        var y=mic.AsSpan(t,Packet).ToArray();for(int i=0;i<Packet;i++)y[i]+=(float)((r.NextDouble()*2-1)*.0006);
        c.Push(y,new(0,100000+t+Packet+r.Next(96)),t/(double)Rate);
    }
    c.End();return c;
}
using var speakers=Try(1,true);Console.WriteLine(speakers.Report(null));Check(speakers.Good(null) && speakers.Said.Count==6,"loudspeakers: it says that it can be on");
Check(speakers.LongAfter>=speakers.LongBefore && speakers.LongAfter>=9,"the long request is read with it");
Check(speakers.With.Usual>2*speakers.Without.Usual && speakers.With.Usual>speakers.With.Soft*1.5,"the voice stands out more, and a soft one less than a normal one");
using var phones=Try(0,true);Check(double.IsNaN(phones.Proof) && phones.Rests && phones.Said.Count(s=>s.After)==phones.Said.Count(s=>s.Before),"headphones: left alone, nothing lost");
Check(!phones.Good(null),"headphones alone are no reason to turn it on");
using var missing=Try(1,false);Check(!missing.Good(null) && double.IsNaN(missing.Proof),"Windows gives no sound: it says to keep it off");
Check(EchoCheck.Right("open the red door","Open a red, red door.")==3 && EchoCheck.Right("open it","")==0,"words are counted in their order");
Console.WriteLine(failed==0?"All passed":failed+" failed");return failed;
