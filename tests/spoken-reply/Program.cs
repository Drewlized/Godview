using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using NAudio.Wave;
using DrewOrbit;
using Ask=DrewOrbit.SpokenReply.Ask;

// "Go on" and "say that again" after a spoken reply. The app's own SpeakAsync and NAudio's own
// buffer run here with a made-up voice and a made-up speaker, so it is known what was heard.
int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}

var guardedVoice=new Voice{Choice=0,Seed=1};
guardedVoice.TestPlayer=_=>throw new Exception("A private reply reached playback");
await guardedVoice.SpeakAsync("Your password is meadow.",_=>throw new Exception("Unexpected level"),CancellationToken.None);
Check(true,"withhold private reply before playback");
if(args.Contains("--credential-only")){
    Console.WriteLine("Private reply blocked before playback.");
    return 0;
}

// What counts as asking.
void Is(Ask ask,params string[] all){foreach(string s in all)Check(SpokenReply.Read(s)==ask,$"\"{s}\" is {SpokenReply.Read(s)}, wanted {ask}");}
Is(Ask.GoOn,"go on","Go on.","Okay, go on.","Sorry, go on.","Sorry. Go on.","continue","please continue","keep going","carry on","I'm listening","I’m listening.","No, go on please","can you continue?","Okay, keep talking.");
Is(Ask.Back,"go on with what you were saying","continue your answer","finish what you were saying","Finish your sentence.","you were saying?","as you were saying","what were you saying?","Where were we?","pick up where you left off","go back to what you were saying","keep going from where you stopped","continue reading");
Is(Ask.Again,"say that again","Can you say that again?","what did you say?","Sorry, what did you just say?","repeat what you said","repeat the last sentence","I didn't catch that.","I missed that","come again?","pardon","could you say it again please");
Is(Ask.Repeat,"repeat that","can you repeat that?");
Is(Ask.None,"go on YouTube","go on to the next page","continue the video","continue watching","keep going down","go ahead and close it","go ahead","go back","carry on my wayward son","say that again in Spanish","say hello again","what did you say about Rome","what did he say","repeat the song","repeat that song","play it again","do that again","go on a diet plan","finish the download","finish your sandwich","continue the task","resume","yes","okay","stop","wait","hold on","where were you born","what were you saying about Rome","search for what did you say","don't go on","");

// Other rules see the words first. None of them may change or hold them.
// A half sentence such as "open" still waits for its rest and isn't listed.
string[] before=["","Tell me about Rome","open Chrome","scroll down","Search for cats"];
foreach(string s in new[]{"go on","continue","keep going","Sorry, go on.","what were you saying?","say that again","what did you say?","Finish what you were saying."})
    foreach(string prior in before)foreach(bool expected in new[]{false,true}){
        if(prior=="" && expected)continue;
        var turn=SpokenRepair.Resolve(s,prior,false,expected);
        Check(turn.Kind is SpokenRepair.Kind.Same or SpokenRepair.Kind.Rewritten or SpokenRepair.Kind.Replace && SpokenReply.Read(turn.Text)==SpokenReply.Read(s),$"\"{s}\" after \"{prior}\"{(expected?" and a wait":"")} becomes {turn.Kind} \"{turn.Text}\"");
    }

// When the words are about the reply.
const string Long="The first sentence is about Rome. The second one is about Athens. The third one is about Cairo.";
SpokenReply Told(string text,bool finished,long over,bool passed=false){
    var r=new SpokenReply{Text=text,Whole=true,Passed=passed};r.Over(finished,over);return r;
}
var cut=Told(Long,false,1000);var done=Told(Long,true,1000);
Check(SpokenReply.Answer(Ask.GoOn,cut,null,5000)==Long,"nothing was heard yet, so it starts again");
Check(SpokenReply.Answer(Ask.GoOn,done,null,5000)==null,"a finished reply has nothing to go on with");
Check(SpokenReply.Answer(Ask.GoOn,Told(Long,false,1000,true),null,5000)==null,"after another request, \"go on\" is about that one");
Check(SpokenReply.Answer(Ask.Back,Told(Long,false,1000,true),null,5000)==Long,"\"what were you saying\" still works after another request");
Check(SpokenReply.Answer(Ask.Back,done,cut,5000)==Long,"and after another reply");
Check(SpokenReply.Answer(Ask.GoOn,cut,null,62000)==null && SpokenReply.Answer(Ask.Back,cut,null,122000)==null && SpokenReply.Answer(Ask.Again,done,null,62000)==null,"old replies are left alone");
Check(SpokenReply.Answer(Ask.Again,done,null,5000)==Long,"a finished reply is said again in full");
Check(SpokenReply.Answer(Ask.Repeat,done,null,5000)==null && SpokenReply.Answer(Ask.Repeat,cut,null,5000)==Long,"\"repeat that\" counts only after a cut");
Check(SpokenReply.Answer(Ask.GoOn,Told("Opening YouTube.",false,1000),null,5000)==null,"\"continue\" after a short remark is for the video");
Check(SpokenReply.Answer(Ask.Again,Told("Opening YouTube.",false,1000),null,5000)=="Opening YouTube.","a short remark can be said again");
Check(SpokenReply.Answer(Ask.GoOn,Told("Should I close all of the seven windows that are open on the second monitor?",false,1000),null,5000)==null,"\"continue\" can be the answer to a question");
Check(SpokenReply.Answer(Ask.GoOn,null,null,5000)==null && SpokenReply.Answer(Ask.None,cut,cut,5000)==null,"nothing said, nothing asked");

// Real playback, cut at many moments.
string[] replies=[
    "Rome was founded in 753 BC, or so the story goes. It grew from a small town into an empire. Dr. Smith wrote that it fell in 476. Its language lives on in Italian, Spanish and French! Would you like to hear more about that?",
    "Your PC has 32 GB of RAM and an RTX GPU. That's plenty for games at 60 FPS. The CPU is at 40% right now, so nothing is slowing it down. If a game stutters, close Chrome first. Then check https://example.com/help for the newest driver.",
    "**First**, open Settings. Then choose [Display](https://example.com). After that, pick the second monitor, change its scale to 125%, and press Keep changes. You can undo it there too. That is all."
];
int cuts=0,again=0;
using var few=new SemaphoreSlim(6);
async Task Try(string text,int voice,bool stream,double at,int seed,bool slow){
    await Task.Yield();
    string where=$"voice {voice}{(stream?" streamed":"")}{(slow?" slow":"")} at {at:0.0}s: ";
    var v=new Voice{Choice=voice,Seed=seed,Slow=slow};
    Speaker? speaker=null;
    await few.WaitAsync();
    try{
    using var stop=new CancellationTokenSource();
    v.TestPlayer=source=>speaker=new Speaker(source,at,stop);
    var reply=new SpokenReply{Text=text,Whole=true};
    bool finished=false;
    try{
        if(!stream)await v.SpeakAsync(text,_=>{},stop.Token,told:reply);
        else{
            var pieces=Channel.CreateUnbounded<string>();
            var all=Voice.SentenceBreaks.Split(text);
            foreach(string s in all.Skip(1))pieces.Writer.TryWrite(s);
            pieces.Writer.Complete();
            await v.SpeakAsync(all[0],_=>{},stop.Token,pieces.Reader,reply);
        }
        finished=true;
    }catch(OperationCanceledException)when(stop.IsCancellationRequested){}
    reply.Over(finished,1000);
    if(finished){Check(SpokenReply.Answer(Ask.GoOn,reply,null,2000)==null,where+"finished");return;}
    cuts++;
    string rest=reply.Rest();
    // The truth: how many letters had left the speaker.
    int heard=v.Letters(speaker!.Heard),sum=0,index=0,truth=-1,got=-1;
    var sentences=Voice.SentenceBreaks.Split(text);
    int start=0;
    foreach(string s in sentences){
        int from=text.IndexOf(s,start,StringComparison.Ordinal);start=from+s.Length;
        sum+=Voice.PrepareSpeech(s).Count(c=>!char.IsWhiteSpace(c));
        if(truth<0 && sum>heard)truth=index;
        if(rest==text[from..].Trim())got=index;
        index++;
    }
    if(truth<0)truth=index-1;
    Check(got>=0,where+"it starts at a sentence, not \""+rest+"\"");
    Check(got<=truth,where+$"no sentence is lost (stopped in {truth}, went on at {got})");
    Check(got>=truth-1,where+$"at most one sentence more is repeated (stopped in {truth}, went on at {got})");
    if(got<truth)again++;
    }finally{few.Release();}
}
var random=new Random(7);
var runs=new List<Task>();
foreach(string text in replies)for(int voice=0;voice<3;voice++)foreach(bool stream in new[]{false,true})for(int i=0;i<14;i++)
    runs.Add(Try(text,voice,stream,.3+random.NextDouble()*16,random.Next(),i%3==2));
await Task.WhenAll(runs).WaitAsync(TimeSpan.FromSeconds(60));
Check(cuts>150,"enough cuts: "+cuts);
Console.WriteLine($"{cuts} cuts, {again} repeat the sentence before as well");

// The AI was still writing.
var half=new SpokenReply{Text="Rome is old. It has seven hills. The first of th"};
half.Over(false,1000);
Check(half.Rest()=="Rome is old. It has seven hills. That’s as far as I got. Ask me again for the rest.","half a sentence is never read: "+half.Rest());
half=new SpokenReply{Text="Rome is an old city with sev"};half.Over(false,1000);
Check(half.Rest()=="That’s as far as I got. Ask me again for the rest.","no whole sentence: "+half.Rest());
var code=new SpokenReply{Text="Use this. ```\nvar a = 1. + 2;\n``` Then run it.",Whole=true};code.Over(false,1000);
Check(code.Rest()=="Use this. See the code on screen. Then run it.","code stays one remark: "+code.Rest());
var chinese=new SpokenReply{Text="你好。今天是晴天。明天会下雨。",Whole=true};chinese.Over(false,1000);
Check(chinese.Rest()==chinese.Text,"Chinese sentences");

Console.WriteLine(failed==0?$"ALL {passed} PASSED":$"{failed} FAILED, {passed} passed");
return failed==0?0:1;

// Plays a hundred times faster than real, and stops after a given time of real sound.
sealed class Speaker(IWaveProvider source,double cutAt,CancellationTokenSource cut):IWavePlayer{
    public event EventHandler<StoppedEventArgs>? PlaybackStopped;
    public PlaybackState PlaybackState{get;private set;}
    public WaveFormat OutputWaveFormat=>source.WaveFormat;
    public float Volume{get;set;}
    public long Heard;
    int stop;
    public void Init(IWaveProvider s){}
    public void Pause(){}
    public void Play(){
        PlaybackState=PlaybackState.Playing;
        _=Task.Factory.StartNew(()=>{
            var block=new byte[source.WaveFormat.AverageBytesPerSecond/10&~1];
            while(Volatile.Read(ref stop)==0){
                int n=source.Read(block,0,block.Length);
                if(n==0)break;
                // Every made-up sample is 1, and silence while waiting for the voice is 0.
                for(int i=0;i<n;i+=2)if(block[i]==1)Heard+=2;
                if(Heard>=cutAt*source.WaveFormat.AverageBytesPerSecond){cut.Cancel();break;}
                Thread.Sleep(1);
            }
            PlaybackState=PlaybackState.Stopped;PlaybackStopped?.Invoke(this,new());
        },TaskCreationOptions.LongRunning);
    }
    public void Stop()=>Interlocked.Exchange(ref stop,1);
    public void Dispose(){}
}
