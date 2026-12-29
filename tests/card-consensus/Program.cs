using System;
using System.Diagnostics;
using System.Threading;
using DrewOrbit;
using static DrewOrbit.CardDurationEvidence;

static void Assert(bool ok) { if (!ok) throw new Exception("Duration invariant failed"); }
Assert(NeedsClarification("play the green 07:12 video", Missing));
Assert(NeedsClarification("pick the 8:94 clip", Missing));
Assert(NeedsClarification("watch the video with 3 : 15 and 7:42", Missing));
Assert(!NeedsClarification("pick the 3:15 video", 195));
Assert(!NeedsClarification("play the green video", Missing));
Assert(Read("1 : 02 : 03")==3723 && Read("1:03")==63);
Assert(Read("0:00")==Conflict && Read("1:60")==Conflict && Read("1:00:60")==Conflict);
Assert(Read("1:01 and 1:02")==Conflict && Read("Title")==Missing);
Assert(Combine(60,60)==60 && Combine(60,61)==Conflict && Combine(Missing,60)==60);
Assert(Select([60],[],60,default)<0 && Select(new int[13],new int[13],60,default)<0);
try { Select([60],[60],60,new CancellationToken(true)); Assert(false); }
catch(OperationCanceledException) {}
int[] values=[Conflict,Missing,60,61,62];
int cases=0, accepted=0, legacyWrong=0;
foreach(int a in values) foreach(int b in values)
foreach(int x in values) foreach(int y in values) {
    bool compatible=(a==Missing || a==x) && (b==Missing || b==y);
    int expected=compatible && x>0 && y>0 && ((x==60) != (y==60)) ? (x==60?0:1) : -1;
    int result=Select([a,b],[x,y],60,default);
    Assert(Math.Max(-1,result)==expected);
    // Model the old UIA shortcut and OCR fallback, excluding model guesses.
    int old=a==60 ? (b==60?-1:0) : b==60 ? 1 : x==60 ? (y==60?-1:0) : y==60 ? 1 : -1;
    if(old>=0 && old!=expected)legacyWrong++;
    cases++;
    if(result>=0)accepted++;
}
Console.WriteLine($"Synthetic cases={cases} accepted={accepted} legacy unsafe selections={legacyWrong} new=0");
Assert(cases==625 && accepted==16 && legacyWrong>0);
int[] labels=[Missing,61], print=[60,61];
long[] times=new long[1000];
for(int i=0;i<times.Length;i++){
    long start=Stopwatch.GetTimestamp();
    for(int j=0;j<1000;j++) Assert(Select(labels,print,60,default)==0);
    times[i]=Stopwatch.GetElapsedTime(start).Ticks;
}
Array.Sort(times);
Console.WriteLine($"Synthetic 1k decisions p50/p95/p99 (100ns ticks) {times[499]}/{times[949]}/{times[989]}");

string frame = new string('A', 256*1024);
string identical = new string(frame.ToCharArray());
string changed = frame[..^1] + "B";
Assert(!ReusePrinted("", "") && !ReusePrinted(frame, changed) && ReusePrinted(frame, identical));
int reads=0;
for(int i=0;i<times.Length;i++){
    string next=i%2==0?identical:changed;
    long start=Stopwatch.GetTimestamp();
    if(!ReusePrinted(frame,next)) reads++;
    times[i]=Stopwatch.GetElapsedTime(start).Ticks;
}
Assert(reads==500);
Array.Sort(times);
Console.WriteLine($"Synthetic 256 KiB frame comparison p50/p95/p99 (100ns ticks) {times[499]}/{times[949]}/{times[989]}, OCR requests 1000 -> {reads}");
