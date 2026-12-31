using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DrewOrbit;
using SherpaOnnx;

// How a quick answer is spoken: the first half starts, and it may be made while the person is still pausing.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
#if REAL
string root=args[0];
var config=new OfflineTtsConfig();
config.Model.Kokoro.Model=Path.Combine(root,File.Exists(Path.Combine(root,"model.onnx"))?"model.onnx":"model.int8.onnx");config.Model.Kokoro.Voices=Path.Combine(root,"voices.bin");
config.Model.Kokoro.Tokens=Path.Combine(root,"tokens.txt");config.Model.Kokoro.DataDir=Path.Combine(root,"espeak-ng-data");config.Model.Kokoro.Lang="en";config.Model.NumThreads=4;config.Model.Provider="cpu";config.MaxNumSentences=1;
var voice=new Voice(new OfflineTts(config));
double First(string answer,bool quick,int head){
    string text=Voice.PrepareSpeech(answer);voice.QuickReply=quick?text:null;
    if(head>=0){voice.PrepareQuick(answer);Thread.Sleep(head);}
    var clock=Stopwatch.StartNew();double first=-1;
    voice.GenerateKokoro(text,0,1,(b,n)=>{if(first<0)first=clock.Elapsed.TotalMilliseconds;},default);return first;
}
First("Hello there.",false,-1);
var rows=new List<(double Before,double Split,double Ready)>();
foreach(string s in File.ReadAllLines(args[1]).Where(x=>x!="")){
    var r=(First(s,false,-1),First(s,true,-1),First(s,true,800));rows.Add(r);
    Console.WriteLine($"{r.Item1,6:0} {r.Item2,6:0} {r.Item3,6:0}  {s}");
}
double Mid(IEnumerable<double> v)=>v.OrderBy(x=>x).ElementAt(rows.Count/2);
Console.WriteLine($"First sound after, middle value in ms: whole {Mid(rows.Select(r=>r.Before)):0}, first half {Mid(rows.Select(r=>r.Split)):0}, made 800 ms ahead {Mid(rows.Select(r=>r.Ready)):0}");
#else
foreach(var (said,want) in new[]{("A 15% tip on $62.40 is $9.36.","A 15 percent tip on 62 dollars and 40 cents is 9 dollars and 36 cents."),("$36","36 dollars"),("It costs $1.","It costs 1 dollar."),("−$5.50","minus 5 dollars and 50 cents"),("€20 and £3.05","20 euros and 3 pounds and 5 pence"),
    ("$5 million","5 million dollars"),("$1,250.00","1,250 dollars"),("Rhythm is spelled R-H-Y-T-H-M.","Rhythm is spelled R, H, Y, T, H, M."),("A T-shirt and an X-ray","A T-shirt and an X-ray"),("$PATH","$PATH"),("costs $3.999","costs $3.999")})
    Check(Voice.PrepareSpeech(said)==want,$"“{said}” is read as “{Voice.PrepareSpeech(said)}”");
foreach(var (text,want) in new[]{("15 percent of 80 is 12.","15 percent of 80|is 12."),("100 divided by 3 is about 33.33.","100 divided by 3|is about 33.33."),("It’s 4:24 PM.","It’s 4:24 PM."),("Christmas is Saturday, December 25, 2027.","Christmas is Saturday, December 25, 2027."),
    ("It’s 6:24 AM Thursday in Tokyo.","It’s 6:24 AM Thursday|in Tokyo."),("The battery is at 63 percent, about 2 hours and 30 minutes left.","The battery is at 63 percent,|about 2 hours and 30 minutes left.")})
    Check(string.Join("|",Voice.QuickParts(text))==want,$"“{text}” is made as {string.Join("|",Voice.QuickParts(text))}");
Voice New()=>new(new OfflineTts());
string Spoken(Voice v,string text,int index=0,double speed=1){var all=new List<byte>();v.GenerateKokoro(text,index,speed,(b,n)=>all.AddRange(b[..n]),default);return OfflineTts.Read(all);}
const string sum="15 percent of 80 is 12.";
var voice=New();
Check(Spoken(voice,sum)=="0:"+sum && voice.Tts.Made==1,"Any other reply is made as before");
voice.QuickReply=sum;Check(Spoken(voice,sum)=="0:15 percent of 80|0:is 12.","A quick answer comes in two parts");
voice=New();voice.PrepareQuick("15% of 80 is 12.");voice.QuickReply=sum;
Check(Spoken(voice,sum)=="0:15 percent of 80|0:is 12." && voice.Tts.Made==2,"A prepared answer is spoken whole and made once");
Check(voice.reading.Said is [] or ["15 percent of 80","is 12."],"Every part is on record once, or there is no record");
Check(Spoken(voice,sum)=="0:15 percent of 80|0:is 12." && voice.Tts.Made==4,"It is used once");
voice=New();voice.PrepareQuick("12 times 5 is 60.");voice.QuickReply=sum;
Check(Spoken(voice,sum)=="0:15 percent of 80|0:is 12.","Another answer than the prepared one is made fresh");
voice=New();voice.PrepareQuick("15% of 80 is 12.");
Check(Spoken(voice,"Opening Chrome.")=="0:Opening Chrome.","A prepared answer is never heard in place of another reply");
voice=New();voice.PrepareQuick("15% of 80 is 12.");voice.QuickReply=sum;
Check(Spoken(voice,sum,3)=="3:15 percent of 80|3:is 12.","Another voice isn't served the old sound");
voice=New();voice.PrepareQuick("15% of 80 is 12.");voice.PrepareQuick("15% of 80 is 12.");Thread.Sleep(200);Check(voice.Tts.Made==2,"The same answer is prepared once");
voice=New();voice.Tts.Slow=150;voice.PrepareQuick("15% of 80 is 12.");Thread.Sleep(50);voice.DropQuick();Thread.Sleep(400);
Check(voice.Tts.Made==1,"An answer nobody wants any more isn't made to the end");
voice=New();voice.Tts.Slow=150;voice.PrepareQuick("15% of 80 is 12.");Thread.Sleep(50);voice.PrepareQuick("12 times 5 is 60.");Thread.Sleep(700);
Check(voice.Tts.Made is 2 or 3,"A newer answer ends the older one");
voice=New();voice.Tts.Slow=150;voice.PrepareQuick("15% of 80 is 12.");Thread.Sleep(50);Spoken(voice,"Opening Chrome.");Thread.Sleep(400);
Check(voice.Tts.Made==2,"Another reply waits for one part at most");
voice=New();voice.Tts.Slow=150;voice.PrepareQuick("15% of 80 is 12.");voice.QuickReply=sum;Thread.Sleep(50);
using(var stop=new CancellationTokenSource(20)){try{voice.GenerateKokoro(sum,0,1,(b,n)=>{},stop.Token);}catch(OperationCanceledException){}}
Thread.Sleep(400);Check(voice.Tts.Made==1,"After stop, the rest isn't made");
voice=New();voice.Tts.Fail=true;voice.PrepareQuick("15% of 80 is 12.");Thread.Sleep(100);voice.Tts.Fail=false;voice.QuickReply=sum;
Check(Spoken(voice,sum)=="0:15 percent of 80|0:is 12.","A failed preparation doesn't cost the answer");
voice=New();voice.Cold=true;voice.PrepareQuick("15% of 80 is 12.");Thread.Sleep(60);Check(voice.Tts.Made==0,"A model that isn't loaded isn't loaded for this");
voice=New();voice.Tts.Slow=400;voice.PrepareQuick("15% of 80 is 12.");voice.QuickReply=sum;
using(var stop=new CancellationTokenSource(50)){var clock=Stopwatch.StartNew();bool ended=false;try{voice.GenerateKokoro(sum,0,1,(b,n)=>{},stop.Token);}catch(OperationCanceledException){ended=true;}Check(ended && clock.ElapsedMilliseconds<300,"Stop ends it while it is being made");}
Check(voice.Tts.Most==1,"The model never makes two sounds at once");
Console.WriteLine(failed==0?$"ALL {passed} PASSED":$"{failed} FAILED, {passed} passed");
Environment.Exit(failed==0?0:1);
#endif

namespace DrewOrbit{
    internal partial class Voice(OfflineTts tts){
        // "Go on" keeps a record of what was said, when that change is in. Then it must hold every part once.
        internal sealed class Record{internal List<string> Said=[];internal void Part(string s)=>Said.Add(s);internal void PartDone(){}}
        internal readonly Record reading=new();
        internal OfflineTts Tts=>tts;internal bool Cold;
        sealed class Model(Voice v){internal bool IsValueCreated=>!v.Cold;internal OfflineTts Value=>v.Tts;}
        Model kokoro=>new(this);
        readonly object selectionLock=new();readonly CancellationTokenSource shutdown=new();
        string selectedVoice=Voices[0];double Speed=1;
        static readonly int[] SpeakerIds=[26,24,25,27];static readonly string[] Voices=["a","b","c","d","Windows"];
        static readonly Dictionary<string,int> PiperChoices=new();
    }
}
#if !REAL
namespace SherpaOnnx{
    delegate int OfflineTtsCallbackProgressWithArg(IntPtr samples,int n,float progress,IntPtr arg);
    class OfflineTtsGenerationConfig{public int Sid;public float Speed,SilenceScale;public System.Collections.Hashtable? Extra;}
    // Stands for the voice model. Its "sound" is the text itself, so a test can read what would be heard.
    class OfflineTts{
        internal int Made,Slow,Most;int now;internal bool Fail;
        internal sealed class Clip(float[] samples):IDisposable{public float[] Samples=>samples;public void Dispose(){}}
        internal Clip GenerateWithConfig(string text,OfflineTtsGenerationConfig config,OfflineTtsCallbackProgressWithArg? callback){
            Most=Math.Max(Most,Interlocked.Increment(ref now));
            try{
                if(Fail)throw new Exception("no sound");
                Thread.Sleep(Slow);Interlocked.Increment(ref Made);
                var samples=((char)config.Sid+text+"\n").Select(c=>(c+.5f)/32767f).ToArray();
                if(callback!=null){var p=System.Runtime.InteropServices.Marshal.AllocHGlobal(samples.Length*4);System.Runtime.InteropServices.Marshal.Copy(samples,0,p,samples.Length);callback(p,samples.Length,1,0);System.Runtime.InteropServices.Marshal.FreeHGlobal(p);}
                return new(samples);
            }finally{Interlocked.Decrement(ref now);}
        }
        internal static string Read(List<byte> pcm)=>string.Join("|",new string(System.Runtime.InteropServices.MemoryMarshal.Cast<byte,short>(pcm.ToArray()).ToArray().Select(s=>(char)s).ToArray()).Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(x=>Array.IndexOf([26,24,25,27],(int)x[0])+":"+x[1..]));
    }
}
#endif
