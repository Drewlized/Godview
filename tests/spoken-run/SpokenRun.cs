using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
namespace DrewOrbit;

// Same surface as WaveInEvent. Plays queued recordings over quiet room noise at normal speed.
internal sealed class WavMic:IDisposable{
    internal static float Gain=1,Noise=.0006f;
    // Another voice, repeated without end, at this share of its own level.
    internal static float Behind;internal static float[] Video=[];static int videoAt;
    static readonly List<string> took=new(),trouble=new();
    internal static void Learned(string what){lock(took)trouble.Add("LEVEL "+what);}
    internal static void Trouble(string what){lock(took)trouble.Add($"TROUBLE {DateTime.Now:HH:mm:ss} {what}");}
    internal static string[] Troubles(){lock(took){var all=trouble.ToArray();trouble.Clear();return all;}}
    internal static bool WordsOnly;
    // When the last request was taken, counted from the end of the recording. Below zero: before the person was done.
    static long tookAt;internal static long TookAfter{get{lock(gate)return tookAt==0?-1:ended==0?-1:tookAt-ended;}}
    internal static void Took(string words){lock(gate)tookAt=Environment.TickCount64;lock(took)took.Add(words.Replace('\n',' '));}
    internal static string[] TakeAll(){lock(took){var all=took.ToArray();took.Clear();return all;}}
    static readonly object gate=new();
    static float[] playing=[];static int at;static long ended;
    // The same words of the video lie under the same request in every run. Else two versions can't be compared: how long
    // the program took to start would decide which ones.
    internal static void VideoFrom(int line){if(Video.Length>0)lock(gate)videoAt=(int)((line*104729L+line*line*7919L)%Video.Length);}
    internal static void Play(float[] samples){lock(gate){playing=samples;at=0;ended=tookAt=0;}}
    internal static long Ended{get{lock(gate)return ended;}}
    internal static volatile int Late;
    public int DeviceNumber{get;set;}
    public WaveFormat WaveFormat{get;set;}=new(16000,16,1);
    public int BufferMilliseconds{get;set;}
    public int NumberOfBuffers{get;set;}
    public event EventHandler<WaveInEventArgs>? DataAvailable;
    public event EventHandler<StoppedEventArgs>? RecordingStopped;
    volatile bool running;
    public void StartRecording(){
        running=true;
        new Thread(()=>{
            var random=new Random(7);var clock=Stopwatch.StartNew();
            int up=WaveFormat.SampleRate/16000,channels=WaveFormat.Channels;float last=0;
            var buffers=Enumerable.Range(0,Math.Max(2,NumberOfBuffers)).Select(_=>new byte[512*up*channels*2]).ToArray();
            for(long n=1;running;n++){
                int wait=(int)(n*32-clock.ElapsedMilliseconds);
                if(wait>0)Thread.Sleep(wait);else if(wait<-200)Late++;
                // The same buffers go round, as with a real microphone.
                var data=buffers[(int)((n-1)%buffers.Length)];int o=0;
                for(int i=0;i<512;i++){
                    float v=0;
                    lock(gate)if(at<playing.Length){v=playing[at++]*Gain;if(at==playing.Length)ended=Environment.TickCount64;}
                    if(Behind>0 && Video.Length>0){v+=Video[videoAt]*Behind;videoAt=(videoAt+1)%Video.Length;}
                    v+=((float)random.NextDouble()*2-1)*Noise*1.7f;
                    for(int k=1;k<=up;k++){
                        short x=(short)(Math.Clamp(last+(v-last)*k/up,-1,1)*32767);
                        for(int c=0;c<channels;c++){BitConverter.TryWriteBytes(data.AsSpan(o),x);o+=2;}
                    }
                    last=v;
                }
                DataAvailable?.Invoke(this,new(data,data.Length));
            }
            RecordingStopped?.Invoke(this,new());
        }){IsBackground=true,Priority=ThreadPriority.Highest}.Start();
    }
    public void StopRecording()=>running=false;
    public void Dispose()=>running=false;
}
public partial class Popup{
    static float[] Recording(int i,string folder="speech"){
        using var reader=new WaveFileReader($"../../{folder}/{i:d3}.wav");
        var b=new byte[reader.Length];int got=reader.Read(b,0,b.Length);var sound=new float[got/2];
        for(int k=0;k<sound.Length;k++)sound[k]=BitConverter.ToInt16(b,k*2)/32768f;
        return sound;
    }
    // The first recording is "Open Notepad."
    async Task StartCases(){
        Follow.IsChecked=true;
        async Task Case(string name,Action start,int silence){
            lock(Feature.Effects)Feature.Effects.Clear();
            var seen=new List<string>();long pressed=Now;
            WavMic.Play([..new float[silence],..Recording(0)]);
            start();
            string? early=null;
            for(long end=Now+9000;Now<end && !Acts().Contains("open:Notepad");await Task.Delay(10)){
                if(Live && recognizer is not {IsCompletedSuccessfully:true})early??=PillTitle.Text;
                if(seen.Count==0 || seen[^1]!=PillTitle.Text)seen.Add(PillTitle.Text);
            }
            Expect(Acts()=="open:Notepad",name,$"[{Acts()}] {Now-pressed} ms after the press, bar said: {string.Join(" > ",seen)}");
            if(early!=null)Expect(early=="Getting ready","the bar does not say Listening before it can hear",early);
            Note(name+": heard «"+Question.Text+"»");
            await Until(()=>session==null);StopSession();WavMic.Play([]);await Task.Delay(600);
        }
        await Case("words said right after the first press are kept",()=>Run(null),3200);
        Settings(null,new());await Task.Delay(200);Expect(Options.IsVisible,"settings are open");
        await Case("the microphone works while settings are open",()=>Run(null),3200);
        Settings(null,new());await Task.Delay(200);
        await Case("a typed request works while settings are open",()=>Run("open notepad"),0);
        Expect(!Options.IsVisible && mini,"settings closed and the small bar is back");
        Expect(SelectsEveryday(),"Balanced never picks the large model");
        steps?.Close();steps=null;
        string log=File.ReadAllText(Path.Combine(Folder,"voice-steps.log"));
        Expect(log.Contains("can hear after") && log.Contains("level average") && log.Contains("settings closed"),"the step log explains the session");
        Expect(!log.Contains("notepad",StringComparison.OrdinalIgnoreCase),"the step log holds no words that were said");
        if(phaseLog!=null)foreach(string line in log.Split('\n').Take(40))Note("log "+line.Trim());
    }
    // The same sentence at different moments after the microphone opens, with the model already loaded.
    async Task Leads(){
        Follow.IsChecked=true;await StartRecognizer();
        foreach(int silence in new[]{0,1600,3200,4800,6400,8000,9600,12800,16000,24000}){
            lock(Feature.Effects)Feature.Effects.Clear();
            WavMic.Play([..new float[silence],..Recording(1)]);Question.Text="";
            Run(null);await Until(()=>Acts()!="",7000);
            Expect(Acts()=="open:Notepad",$"open Notepad {silence/16} ms after the press",$"[{Acts()}] heard «{Question.Text}»");
            await Until(()=>session==null);StopSession();WavMic.Play([]);await Task.Delay(500);
        }
        foreach(int silence in new[]{3200,4800,6400,6400,8000,12800}){
            lock(Feature.Effects)Feature.Effects.Clear();lock(turnLog)turnLog.Clear();
            Settings(null,new());await Task.Delay(200);
            WavMic.Play([..new float[silence],..Recording(1)]);Question.Text="";
            Run(null);await Until(()=>Acts()!="",7000);
            Expect(Acts()=="open:Notepad",$"with settings open, {silence/16} ms after the press",$"[{Acts()}] heard «{Question.Text}» gain={voice.Gain}");
            lock(turnLog)foreach(var line in turnLog.Where(x=>x.Contains("endpoint") || x.Contains("decode")))Note("    "+line);
            await Until(()=>session==null);StopSession();WavMic.Play([]);await Task.Delay(500);
        }
    }
    // An action for later waits while somebody uses the PC, runs once when the PC is free, and not again.
    async Task Delayed(){
        Follow.IsChecked=true;await StartRecognizer();
        bool busy=true;using var hands=new System.Threading.Timer(_=>{if(busy)Feature.Input=unchecked((uint)Environment.TickCount);},null,0,50);
        lock(Feature.Effects)Feature.Effects.Clear();
        long asked=Now;WavMic.Play(Recording(0));Run(null);
        bool kept=await Until(()=>waiting.Any,9000);
        Expect(kept && Acts()=="","an action for later is kept and not run at once",$"[{Acts()}] heard «{Question.Text}» answer «{Answer.Text}»");
        await Until(()=>session==null);StopSession();WavMic.Play([]);
        if(!kept)return;
        await Task.Delay((int)Math.Max(0,asked+80000-Now));
        Expect(Acts()=="" && waiting.Any,"it waits while the mouse or keyboard is in use",$"[{Acts()}] {(Now-asked)/1000} s after the request");
        long free=Now;busy=false;
        bool ran=await Until(()=>Acts()!="",12000);
        Expect(ran && Acts()=="open:Notepad","it runs when the PC is free",$"[{Acts()}] {Now-free} ms after the last input");
        await Task.Delay(8000);
        Expect(Acts()=="open:Notepad" && !waiting.Any,"it runs once",$"[{Acts()}]");
    }
    // Waits, and puts away any question that comes up meanwhile.
    async Task Heard(int ms){
        for(long end=Now+ms;Now<end;await Task.Delay(15)){
            if(heardOpen!=null){WavMic.Took("(asks) "+PillText.Text);heardOpen=null;ClearCard();}
            if(mode==4){EndTurn();State(1,"Listening");}
        }
    }
    bool SelectsEveryday(){brain.SetProfile("Balanced","8B");return brain.SelectSize("compare these in detail",false,true,true)=="4B";}
    // Only the words that ask for something, without spaces, so "note pad" is "Notepad". GODVIEW leaves out "okay" and its name itself.
    // A reader may write "ten" or "10".
    static string Digits(string words){string[] n=["one","two","three","four","five","six","seven","eight","nine","ten"];for(int i=0;i<n.Length;i++)words=System.Text.RegularExpressions.Regex.Replace(words,@"\b"+n[i]+@"\b",(i+1).ToString());return words;}
    static string Plain(string words)=>System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(Digits(words.ToLowerInvariant()).Replace("(asks)",""),@"^\W*(?:(?:okay|ok|hey|so|um|uh|please|come on|(?:can|could) you|god ?view)\b\W*)+",""),@"\b(?:the|my|for me|google(?= chrome))\b|[^a-z0-9]+","");
    async Task SpokenPhase(){
        var set=File.ReadAllText("../../settings.txt").Split(' ').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
        WavMic.Gain=set[0];WavMic.Noise=set[1];WavMic.Behind=set[2];bool learn=set[3]>0;WavMic.WordsOnly=set.Length>4 && set[4]>0;
        if(set[2]>0)WavMic.Video=Directory.GetFiles("../../video").SelectMany((_,k)=>Recording(k,"video").Concat(new float[6400])).ToArray();
        int from=int.Parse(File.ReadAllText("../../from.txt"));
        var lines=File.ReadAllLines("../../lines.txt").Where(x=>x.Length>0 && x[0]!='#').ToArray();
        await Until(()=>Apps.CatalogReady,20000);
        SetMini(true);FakeWindow.Start();
        if(from==0 && WavMic.Behind==0 && lines[0].StartsWith("Open Notepad."))await StartCases();
        if(lines[0].StartsWith("Leads.")){await Leads();FakeWindow.Stop();return;}
        if(lines[0].StartsWith("In one minute")){await Delayed();FakeWindow.Stop();return;}
        float behind=WavMic.Behind;if(learn)WavMic.Behind=0;
        void Sides(){foreach(string t in WavMic.Troubles())Note(t);}
        long start=Now;BeginLive();
        bool ready=await Until(()=>recognizer is {IsCompletedSuccessfully:true} r && r.Result.Health!=null,40000);
        Note($"listening after {Now-start} ms ready={ready}");
        await Task.Delay(1500);
        if(learn){
            // GODVIEW learns how loud the person is from requests that it understood well. Then the other voice starts.
            // Three are enough in the app. One whose words both readers write differently doesn't count, so go on until it is sure.
            for(int i=0,sure=0;i<9 && sure==0;i++){
                var sound=Recording(i%lines.Length);WavMic.TakeAll();WavMic.Play(sound);await Heard(sound.Length/16+4200);Note("LEARN|"+string.Join("|",WavMic.TakeAll()));
                foreach(string t in WavMic.Troubles()){Note(t);if(t.EndsWith("sure True"))sure++;}
            }
            WavMic.Behind=behind;
        }
        if(WavMic.Behind>0){
            lock(Feature.Effects)Feature.Effects.Clear();WavMic.TakeAll();
            await Heard(25000);
            var alone=WavMic.TakeAll();
            Expect(alone.Length==0,$"a video in the background starts nothing (part {from})",$"[{Acts()}] {alone.Length} in 25 s");
            Note("ALONE|"+string.Join("|",alone));Sides();
            await Until(()=>session==null,4000);
        }
        for(int i=from;i<Math.Min(lines.Length,from+(WavMic.Behind>0?10:14));i++){
            var part=lines[i].Split('|');string said=System.Text.RegularExpressions.Regex.Replace(part[0].Trim(),@"\s*(?:\[\d+\]|\{[^}]*\})\s*"," ").Trim(),want=part.Length>1?part[1].Trim():"";
            float[] sound=Recording(i);
            if(!Live){Note("live voice had ended; starting it again");BeginLive();await Until(()=>recognizer!.Result.Health!=null,20000);await Task.Delay(900);}
            FakeWindow.Reset();await Task.Delay(150);
            lock(Feature.Effects)Feature.Effects.Clear();
            lock(turnLog)turnLog.Clear();
            WavMic.TakeAll();Answer.Text="";Caption("");var captions=new List<string>();long first=0;
            int late=WavMic.Late;WavMic.VideoFrom(i);WavMic.Play(sound);
            for(long end=Now+sound.Length/16+4200;Now<end;await Task.Delay(15)){
                string c=PillText.Text;if(captions.Count==0 || captions[^1]!=c)captions.Add(c);
                if(first==0 && Acts()!="" && WavMic.Ended!=0)first=Now-WavMic.Ended;
                if(heardOpen!=null){WavMic.Took("(asks) "+PillText.Text);Feature.Act("asks");heardOpen=null;ClearCard();}
                if(mode==4){Feature.Act("asks");captions.Add("[ASKS] "+c);EndTurn();State(1,"Listening");}
            }
            if(!Live)Feature.Act("mic off");
            string acts=Acts();
            bool ok=WavMic.WordsOnly || want.Length==0?WavMic.WordsOnly || acts!="" || Answer.Text!="" || !Live || captions.Count>2:want.Split(" or ").Any(w=>acts.Contains(w,StringComparison.OrdinalIgnoreCase));
            // A stop closes the microphone before its words are noted. A request with words missing or added is not heard.
            var taken=WavMic.TakeAll();if(taken.Length==0 && !Live)taken=["(microphone off)"];
            bool stop=!Live && Plain(said)=="stop",whole=stop || Plain(string.Join(" ",taken))==Plain(WavMic.WordsOnly && want.Length>0?want:said) && (!WavMic.WordsOnly || taken.Length==1 || taken.Length==2 && System.Text.RegularExpressions.Regex.Match(part[0],@"\] (?:Then|And) (?<rest>.+)$") is {Success:true} next && Plain(taken[1].StartsWith("then",StringComparison.OrdinalIgnoreCase) || taken[1].StartsWith("and",StringComparison.OrdinalIgnoreCase)?System.Text.RegularExpressions.Regex.Replace(taken[1],@"^\w+\W+",""):taken[1])==Plain(System.Text.RegularExpressions.Regex.Replace(next.Groups["rest"].Value,@"\[\d+\]",""))); // In two pieces it is no whole request, but two requests may come in two.
            if(ok && !whole)Note($"heard only in part: «{said}» as «{string.Join(" | ",taken)}»");
            ok&=whole;
            Expect(ok,$"«{said}»",$"[{acts}] after {first} ms · answer «{Answer.Text}» · live={Live} late={WavMic.Late-late}");
            Note((ok?"ok   ":"LOST ")+said);
            Sides();
            Note($"TIME|{WavMic.TookAfter}|{part[0].Trim()}");Note($"SAID|{(ok?1:0)}|{part[0].Trim()}|{string.Join("|",taken)}");
            Note("    shown: "+string.Join(" | ",captions.TakeLast(7)));
            lock(turnLog)foreach(var line in turnLog.Where(x=>!x.Contains("interim") && !x.Contains("capture") && !x.Contains("window sample")))Note("    "+line);
        }
        FakeWindow.Stop();
    }
}
