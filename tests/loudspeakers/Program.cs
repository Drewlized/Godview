using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using DrewOrbit;
using NAudio.Wave;

// Needs Windows. Plays a tone for a few seconds that is too soft to hear (-70 dB) and looks whether the app's own copy of
// the loudspeaker's sound has it, at the right moment. Nothing is recorded with a microphone.
//   loudspeakers.exe          the check, about ten seconds
//   loudspeakers.exe tone     the same with a soft tone that can be heard
//   loudspeakers.exe watch    one line a second for a minute, to change the output meanwhile
int failed=0;
var errors=new System.Collections.Generic.HashSet<string>();
AppDomain.CurrentDomain.FirstChanceException+=(_,e)=>{lock(errors)if(errors.Add(e.Exception.Message))Console.WriteLine("note "+e.Exception.GetType().Name+": "+e.Exception.Message+" "+e.Exception.StackTrace?.Split('\n')[^1].Trim());};
void Check(bool ok,string what){Console.WriteLine((ok?"ok   ":"FAIL ")+what);if(!ok)failed++;}
bool strong=args.FirstOrDefault()=="tone";
var room=new RoomSound();var cpu=Process.GetCurrentProcess();
var speakers=new Loudspeakers(room);
int devices=WaveInterop.waveOutGetNumDevs();
Console.WriteLine(devices+" outputs");
var began=Stopwatch.StartNew();
while(!speakers.Working && began.ElapsedMilliseconds<4000)Thread.Sleep(20);
Console.WriteLine($"Windows gives the sound: {speakers.Working}, after {began.ElapsedMilliseconds} ms");
if(args.FirstOrDefault()=="watch"){
    for(int i=0;i<60;i++){Thread.Sleep(1000);Console.WriteLine($"{i+1,2} s: working {speakers.Working}, heard {room.Heard(RoomSound.Moment,1000)}, output changed {speakers.Turns} times");}
    speakers.Dispose();return 0;
}
if(devices==0){
    Check(!speakers.Working,"without an output it says that it has nothing");
}else if(!speakers.Working)Check(false,"there is an output, but no sound from it");
else{
    Console.WriteLine("quiet before the tone: "+!room.Heard(RoomSound.Moment,500));
    using var player=new WaveOutEvent();var tone=new Tone(strong?.02f:.0003f);player.Init(tone);
    cpu.Refresh();var used=cpu.TotalProcessorTime;player.Play();Thread.Sleep(2500);
    long now=RoomSound.Moment;var got=new float[8000];room.Read(now-12000,1,got);
    double sin=0,cos=0,all=0;for(int i=0;i<got.Length;i++){double p=2*Math.PI*440*i/16000;sin+=got[i]*Math.Sin(p);cos+=got[i]*Math.Cos(p);all+=got[i]*got[i];}
    double level=2*Math.Sqrt(sin*sin+cos*cos)/got.Length,pure=level*level/2/Math.Max(1e-12,all/got.Length);
    Check(level>(strong?.001:.00005) && pure>.8,$"the tone is there: strength {level:0.0000}, {pure:P0} of the sound is the tone");
    int holes=0;for(int i=0;i+160<=got.Length;i+=160)if(got.AsSpan(i,160).ToArray().Max(Math.Abs)<level*.3)holes++;
    Check(holes==0,"without gaps: "+holes);
    cpu.Refresh();Console.WriteLine($"processor: {(cpu.TotalProcessorTime-used).TotalMilliseconds/25:0.0}% of one core");
    player.Stop();Thread.Sleep(1500);
    if(strong)Check(!room.Heard(RoomSound.Moment,900),"quiet after it");
}
var end=Stopwatch.StartNew();speakers.Dispose();Check(end.ElapsedMilliseconds<600 && !speakers.Working,$"it ends in {end.ElapsedMilliseconds} ms");
Console.WriteLine(failed==0?"PASS loudspeakers":"FAILED "+failed);
return failed==0?0:1;

static class WaveInterop{[System.Runtime.InteropServices.DllImport("winmm.dll")] internal static extern int waveOutGetNumDevs();}
sealed class Tone(float strength):IWaveProvider{
    int at;public WaveFormat WaveFormat{get;}=WaveFormat.CreateIeeeFloatWaveFormat(48000,2);
    public int Read(byte[] buffer,int offset,int count){
        for(int i=0;i+8<=count;i+=8){float v=(float)Math.Sin(2*Math.PI*440*at++/48000)*strength;for(int c=0;c<8;c+=4)BitConverter.TryWriteBytes(buffer.AsSpan(offset+i+c,4),v);}
        return count;
    }
}
