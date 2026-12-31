using System.Text.RegularExpressions;
namespace DrewOrbit;
// Speaks made-up requests to the app's own microphone filter, sentence detection, both speech readers and
// turn-taking, and counts how many reach the right action. No microphone, speakers, window or input.
partial class Popup{
    internal sealed class Plans{internal void Reset(){}}
    static readonly Voice voice=new();readonly Plans predictions=new();
    static readonly bool check=false;
    static long Now=>Clock.Now;
    CancellationTokenSource? session,live;
    bool standby;volatile bool decodeFailed;readonly bool mini=true;
    int mode,phrase,matching,speakerPending,speechEpoch,reviewCode;
    string heard="",echo="",earlyDone="",lastLive="",workingText="";
    long echoEnd,issuedAt,seenAt,holdStarted,lastInterruption,negativeUntil;bool negativeNeedsVerb;CancellationTokenSource? negativeSession;
    string stopPrefix="";CancellationTokenSource? holdOwner;TaskCompletionSource? pausedTask,possibleStop;
    Desktop.Pointing? spokenPoint;SpeechDraft? draft;CancellationTokenSource? pauseRead;Task? checkingEndpoint;Task speakerTail=Task.CompletedTask;
    readonly IntPtr previous=0;object? numberBoard;
    readonly dynamic ThreadPane=null!,Question=null!,Answer=null!;
    bool Live=>live!=null;
    void HearCalm(bool final,float[] samples){} void BindCalm(float[] samples){} void NotePhrase(int id,float[] samples){}
    static void WordDuringOpening(string words){} void KeepEarlyAnswer(string words){} void ObserveScreen(string words){} static bool ScreenHides(string words)=>false;
    bool ExactOn=>true;static string Tidy(string words)=>words;void BarHears(string words,bool careful=false,bool whole=false){}
    static class readerPart{internal const bool Resting=false;internal static readonly DateTimeOffset Until=default;} static string Soon(TimeSpan wait)=>"";
    internal static readonly Desk desk=new();
    int decoding;
    readonly SemaphoreSlim decodeLock=new(1);static Task<Streaming>? recognizer;static float Known;
#if FIXED
    void NotHeard(HearReason why,string? words=null){Steps.Add("reason: "+why);Said.Add(why+": "+words);}
#endif

    internal readonly List<string> Ran=new(),Steps=new(),Said=new();internal bool Stopped;
    async Task<string> Refine(float[] s,CancellationToken t){decoding++;try{decodeFailed=false;var said=await voice.Decode(s,t);Steps.Add("read: "+said);return said;}catch(OperationCanceledException){return "";}catch(Exception e){decodeFailed=true;Flow(phrase,"local decode failed "+e.Message);return "";}finally{decoding--;}}
    void Flow(int id,string stage){if(!stage.StartsWith("interim"))Steps.Add(stage);else last=stage;}string last="";
    readonly VoiceOnset onset=new();bool PickOpen=>false;void CutReply()=>Steps.Add("answer cut");void DropReplyAsk(){}static bool AnswersSecondLook(params object?[] _)=>false;static void DropParts(params object?[] _){}
    void Caption(string t)=>Said.Add(t);
    void Home(string? a=null,string? b=null){if(a!=null)Said.Add(a);}
    void Notice(string a,string b,string c,Action d)=>Said.Add(a);
    void ClearCard()=>heardOpen=null;partial void DropWindowsQuestion()=>heardOpen=null;
    void State(int next,string? label=null)=>mode=next;
    void EndTurn(){var ending=session;session=null;ending?.Cancel();pausedTask=null;mode=0;}
    void StopSession(){ResetTurns();live?.Cancel();live=null;EndTurn();}
    void Cancel(object s,EventArgs e){Stopped=true;Ran.Add("STOP");Clear();}
    void Clear(){ResetTurns();EndTurn();}
    void Run(string? text,bool conversationOnly=false,bool fromMic=false,Desktop.Pointing? point=null,int turn=0){
        var single=SingleBrowserTurn(text!,false);
        if(single==null){Flow(turn,"uncertain repetition");Caption("I heard a repeated phrase with an unclear ending. I paused.");return;}
        Ran.Add(single);
    }
    internal enum Visibility{Visible,Collapsed}
    static bool ReviewWords(string words,bool final)=>false;
    static bool NumberRequest(string q)=>false;
    static bool Wake(string q)=>false;static bool SleepMic(string q)=>false;static void Park(bool sleep){}
    static void Thread(string a,string b){}
    static void Predict(string words,CancellationToken token){}
    static void ObserveControls(IntPtr window){}
    static void ConsiderEarly(string words,CancellationToken token){}
    static Task CheckWake(Task<string> decode,int id,CancellationToken t)=>decode;
    static Task CheckReview(string w,Task<string> decode,int id,CancellationToken t)=>decode;
    // What the newer versions do beside listening: the calm "don't save", reading ahead, the opening, the reader's rest.
    void HearCalm(bool final,float[] samples){} void BindCalm(float[] samples){}
    void KeepEarlyAnswer(string words){} void ObserveScreen(string words){} static void WordDuringOpening(string words){}
    static bool ExactOn=>true;static string Tidy(string words)=>words;static bool ScreenHides(string words)=>false;static void NotePhrase(int id,float[] samples){}
    static string Soon(TimeSpan wait)=>"soon";sealed class Rest{internal bool Resting=>false;internal DateTimeOffset Until=>default;} static readonly Rest readerPart=new();
    static void TryStart(){}
    static Task PreviewTranscript(SpeechDraft d,int id,CancellationToken t)=>Task.CompletedTask;

    static Streaming engine=null!;static TurnSense sense=null!;
    internal readonly List<(long At,bool Final,string Words)> Seen=new();
    internal readonly List<(long At,string Words)> Screen=new();internal static bool Exactly;
    internal static int Lead=24000,Tail=48000;internal static float Noise=.0006f;internal static float MicGain=1;
    // Plays one take through the microphone path. Returns when 3 s of quiet have passed.
    internal static Popup Hear(float[] pcm,float level,int seed){
        var p=new Popup();var mic=new CancellationTokenSource();p.live=mic;var token=mic.Token;
        var clean=new MicrophoneFilter(voice.OutputReference);var random=new Random(seed);
#if FIXED
        var auto=new AutoLevel(Known){SetLow=Environment.GetEnvironmentVariable("SETLOW")!="0"};engine.Level=auto;
        if(Exactly){ExactWords.Wanted=null;ExactWords.Clock=()=>Clock.Now;engine.Exact.Shown=w=>p.Screen.Add((Clock.Now,w));}else engine.Exact.Shown=null;
        engine.Lost=(why,words)=>desk.Post(_=>{if(p.session==null && p.heard=="")p.NotHeard(why,words);},null);
#endif
#if FIXED
        Streaming.Feed.Ignored=why=>p.Steps.Add("["+Clock.Now%1000000+" "+why+"]");
#endif
        using var feed=new Streaming.Feed(engine,(words,final,samples)=>{p.Seen.Add((Clock.Now,final,words));p.Steps.Add("<"+Clock.Now%1000000+(final?" END ":" ")+words+">");var stamp=p.StampDelivery();bool half=Streaming.Half;desk.Post(_=>p.DeliverWords(stamp,words,final,samples,token,half:half),null);},
            samples=>{var stamp=p.StampDelivery();desk.Post(_=>{if(p.AcceptDelivery(stamp,token))p.EarlyDecode(samples!,token);},null);});
        int lead=Lead,total=lead+pcm.Length+Tail;
        for(int at=0;at<total;at+=512){
            var block=new float[512];
            for(int i=0;i<512;i++){int n=at+i-lead;double v=(random.NextDouble()*2-1)*Noise+(n>=0 && n<pcm.Length?pcm[n]*level*2:0);
                v=Math.Round(Math.Clamp(v*MicGain,-1,1)*32767)/32767;block[i]=(float)v;}
            Clock.Now+=32;
#if FIXED
            auto.Apply(block);
#endif
            clean.Process(block,voice.OutputReference.Position);
            feed.Push(block);
#if FIXED
            if(Exactly && engine.Exact.Reading is {IsCompleted:false} reading)reading.Wait();
#endif
            desk.Settle(()=>p.decoding>0 || p.decodeLock.CurrentCount==0 || p.speakerPending>0);
        }
        if(feed.Suppressed>0)p.Steps.Add("no speech detected x"+feed.Suppressed);
        mic.Cancel();return p;
    }
    sealed record Case(string Kind,string Say,string Want,int Who,float Speed=1,float Level=.1f,float Noise=.0006f,float Mic=1,int Lead=24000);
    static readonly string[] Requests=File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"requests.txt")).Where(l=>l.Trim()!="" && l[0]!='#').ToArray();
    static IEnumerable<Case> Cases(){
        int[] american=[2,3,16,11],british=[20,21,26,24],accents=[28,29,30,32,33,34,35,36,37,37,42,38,43,46,50];
        int n=0;
        foreach(var r in Requests){
            var f=r.Split('|');string say=f[0].Trim(),want=f.Length>1?f[1].Trim():say;int k=n++;
            yield return new("normal, American",say,want,american[k%4]);
            yield return new("normal, British",say,want,british[k%4]);
            yield return new("accented",say,want,accents[k%accents.Length]);
            yield return new("fast",say,want,american[(k+1)%4],1.45f);
            yield return new("slow",say,want,british[(k+1)%4],.72f);
            yield return new("quiet (peak 3%)",say,want,american[(k+2)%4],1,.03f);
            yield return new("very quiet (peak 1%)",say,want,american[(k+2)%4],1,.01f);
            yield return new("barely there (peak 0.5%)",say,want,american[(k+2)%4],1,.005f);
            yield return new("fan noise",say,want,british[(k+2)%4],1,.1f,.02f);
            yield return new("starts with um",(k%3) switch{0=>"Um, "+Lower(say),1=>"Uh… "+Lower(say),_=>"Okay, so, um, "+Lower(say)},want,american[(k+3)%4]);
            yield return new("halting",Halt(say),want,british[(k+3)%4]);
            yield return new("restart",Restart(say),want,american[k%4]);
        }
        // A microphone set far too high: the sound is cut off at full level. Quiet stretches peak at 0.02 to 0.04.
        foreach(var r in Requests.Concat(File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,Environment.GetEnvironmentVariable("SHORT")??"short.txt"))).Where(l=>l.Trim()!="")){
            var f=r.Split('|');string say=f[0].Trim(),want=f.Length>1?f[1].Trim():say;int k=n++;
            foreach(var (name,level) in new[]{("just full",1f),("2x too loud",2f),("4x too loud",4f),("10x too loud",10f),("25x too loud",25f)})
                yield return new("loud: "+name,say,want,new[]{2,16,21,26,3,11,20,24}[k%8],1,level,.014f);
        }
        n=0;
        foreach(var r in Requests){
            var f=r.Split('|');string say=f[0].Trim(),want=f.Length>1?f[1].Trim():say;int k=n++;
            yield return new("slider low (10%)",say,want,american[(k+2)%4],1,.1f,.0006f,.1f);
            yield return new("slider low (4%)",say,want,american[(k+2)%4],1,.1f,.0006f,.04f);
            yield return new("slider low (2%)",say,want,american[(k+2)%4],1,.1f,.0006f,.02f);
        }
        foreach(var r in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,Environment.GetEnvironmentVariable("SHORT")??"short.txt")).Where(l=>l.Trim()!="")){
            var f=r.Split('|');string say=f[0].Trim(),want=f.Length>1?f[1].Trim():say;
            foreach(int who in new[]{2,16,21,26,28,34})yield return new("short command",say,want,who);
            for(int k=0;k<20;k++)yield return new("repeat",say,want,3,1,.1f,.0006f,1,24000+k*797);
            for(int k=0;k<20;k++)yield return new("again loud",say,want,3,1,3f,.014f,1,24000+k*797);
            yield return new("right at the start",say,want,3,1,.1f,.0006f,1,3200);
        }
        foreach(var l in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"long.txt")).Where(l=>l.Trim()!=""))foreach(int who in new[]{2,16,21,26,29,34})yield return new("long sentence",l,l,who);
    }
    static string Lower(string s)=>s.StartsWith("I ")||s.StartsWith("I'")?s:char.ToLower(s[0])+s[1..];
    static string Halt(string s){var w=s.Split(' ');if(w.Length<3)return s;int i=w.Length/2;return string.Join(' ',w[..i])+"… "+string.Join(' ',w[i..]);}
    static string Restart(string s){var w=s.Split(' ');if(w.Length<3)return s;return string.Join(' ',w[..2])+"… "+Lower(s);}
    internal static string Plain(string s)=>Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("'",""),@"[^\p{L}\p{N}]+"," ")," +"," ").Trim();
    static readonly HashSet<string> filler=[.."um uh okay so please hey a the er".Split(' ')];
    internal static double Wrong(string want,string got){
        string[] Words(string s)=>Plain(s).Split(' ').Where(x=>!filler.Contains(x)).ToArray();
        var a=Words(want);var b=Words(got);var d=new int[a.Length+1,b.Length+1];
        for(int i=0;i<=a.Length;i++)d[i,0]=i;for(int j=0;j<=b.Length;j++)d[0,j]=j;
        for(int i=1;i<=a.Length;i++)for(int j=1;j<=b.Length;j++)d[i,j]=Math.Min(Math.Min(d[i-1,j],d[i,j-1])+1,d[i-1,j-1]+(a[i-1]==b[j-1]?0:1));
        return d[a.Length,b.Length]/(double)Math.Max(1,a.Length);
    }
    static bool Right(string want,string got){
        if(got=="STOP" || want=="STOP")return got==want;
        string a=Routes.Of(want),b=Routes.Of(got);
        return a.StartsWith("model")?Wrong(want,got)<=.2:a==b;
    }
    // Every recording in words.tsv: the quick live words just before the end, and the words that were acted on.
    // What the readers alone make of a recording, without any rule in front of them.
    static void Ceiling(string folder,string outFile){
        int part=int.Parse(Environment.GetEnvironmentVariable("PART")??"0"),parts=int.Parse(Environment.GetEnvironmentVariable("PARTS")??"1");
        Task.Run(()=>voice.Decode(new float[16000],default)).Wait();System.Threading.Thread.Sleep(9000);
        using var main=new StreamWriter(outFile+".final.tsv");using var second=new StreamWriter(outFile+".second.tsv");
        foreach(var row in File.ReadAllLines(Path.Combine(folder,"words.tsv")).Skip(1).Where((_,i)=>i%parts==part)){
            var f=row.Split('\t');var raw=File.ReadAllBytes(Path.Combine(folder,"clips",f[0]));var pcm=new float[(raw.Length-44)/2];
            for(int i=0;i<pcm.Length;i++)pcm[i]=BitConverter.ToInt16(raw,44+i*2)/32768f;
            pcm=pcm[24000..^16000];float top=pcm.Select(Math.Abs).OrderDescending().ElementAt(pcm.Length/200),up=Math.Min(200,.25f/Math.Max(top,1e-5f));
            for(int i=0;i<pcm.Length;i++)pcm[i]=Math.Clamp(pcm[i]*up,-1,1);
            main.WriteLine(f[0]+"\t"+Task.Run(()=>voice.Decode(pcm,default)).Result);second.WriteLine(f[0]+"\t"+voice.FirstReading(pcm,default).Result);main.Flush();second.Flush();
        }
    }
    static void Dictate(string folder,string outFile){
        using var live=new StreamWriter(outFile+".live.tsv");using var acted=new StreamWriter(outFile+".final.tsv");using var steps=new StreamWriter(outFile+".steps.tsv");
        Lead=9600;Noise=.0004f;if(Environment.GetEnvironmentVariable("ASIS")=="1"){Lead=0;Tail=4096;Noise=0;} // The recording brings its own room, before and after.
        int at=0;Exactly=Environment.GetEnvironmentVariable("EXACT")!="0";
        int part=int.Parse(Environment.GetEnvironmentVariable("PART")??"0"),parts=int.Parse(Environment.GetEnvironmentVariable("PARTS")??"1");
        using var screen=new StreamWriter(outFile+".screen.tsv");
        foreach(var row in File.ReadAllLines(Path.Combine(folder,"words.tsv")).Skip(1).Where((_,i)=>i%parts==part)){
            var f=row.Split('\t');var raw=File.ReadAllBytes(Path.Combine(folder,"clips",f[0]));var pcm=new float[(raw.Length-44)/2];
            for(int i=0;i<pcm.Length;i++)pcm[i]=BitConverter.ToInt16(raw,44+i*2)/32768f;
            var p=Hear(pcm,.5f,at++);
            var pieces=new List<string>();string now="";foreach(var x in p.Seen){if(x.Final){pieces.Add(x.Words);now="";}else now=x.Words;}if(now!="")pieces.Add(now);
            live.WriteLine(f[0]+"\t"+string.Join(" ",pieces));acted.WriteLine(f[0]+"\t"+string.Join(" ",p.Ran));steps.WriteLine(f[0]+"\t"+string.Join("; ",p.Steps)+"\t"+string.Join(" / ",p.Said));
            foreach(var x in p.Screen)screen.WriteLine(f[0]+"\texact\t"+x.At+"\t"+x.Words);foreach(var x in p.Seen)screen.WriteLine(f[0]+"\tquick\t"+x.At+"\t"+x.Words);screen.Flush();
            live.Flush();acted.Flush();steps.Flush();
        }
    }
    static void Main(string[] args){
        Speaker.Models=args[0];
        if(args.Length>1 && args[1]=="routes"){foreach(var r in Requests.Concat(File.ReadAllLines(Path.Combine(AppContext.BaseDirectory,"long.txt")))){var w=r.Split('|')[^1].Trim();Console.WriteLine(Routes.Of(w)+"\t"+w);}return;}
        SynchronizationContext.SetSynchronizationContext(null);
#if FIXED
        // The loudness of the person's voice, when it is already known.
        Known=float.Parse(Environment.GetEnvironmentVariable("VOICE")??"0",System.Globalization.CultureInfo.InvariantCulture);
#endif
        if(Environment.GetEnvironmentVariable("LEVELS") is {} levels)AutoLevel.On=levels=="1";
        Streaming.Playing=()=>Environment.GetEnvironmentVariable("OTHER")=="1";
        engine=new Streaming();recognizer=Task.FromResult(engine);sense=new TurnSense();engine.Completion=x=>Task.FromResult((float)sense.Score(x));
        SynchronizationContext.SetSynchronizationContext(desk);
        if(args.Length>1 && args[1]=="together"){Together(args[2]);Environment.Exit(0);}
        if(args.Length>1 && args[1]=="stops"){Stops(args[2]);Environment.Exit(0);}
        if(args.Length>1 && args[1]=="ceiling"){Ceiling(args[2],args[3]);Environment.Exit(0);}
        if(args.Length>1 && args[1]=="words"){Dictate(args[2],args[3]);Environment.Exit(0);}
        string only=args.Length>1?args[1]:"",file=args.Length>2?args[2]:"/tmp/spoken-run.tsv";int step=args.Length>3?int.Parse(args[3]):1;
        var all=Cases().Where(c=>c.Kind.Contains(only)).Where((_,i)=>true).ToArray();
        using var log=new StreamWriter(file);var tally=new Dictionary<string,(int n,int right,int wrong,int silent,int shown)>();
        int at=0;
        foreach(var group in all.GroupBy(c=>c.Kind)){
            foreach(var c in group.Where((_,i)=>i%step==0)){
                Noise=c.Noise;MicGain=c.Mic;Lead=c.Lead;var pcm=Speaker.Line(c.Say,c.Who,c.Speed);
                var p=Hear(pcm,c.Level,at++);
                string got=string.Join(" / ",p.Ran);bool right=p.Ran.Count>0 && (Right(c.Want,p.Ran[^1]) || Right(c.Want,string.Join(" ",p.Ran)));
                // Words that were only echoed on the bar while listening do not explain why nothing happened.
                string last=p.Said.LastOrDefault()??"";bool shown=p.Ran.Count==0 && p.Steps.Any(s=>s.StartsWith("reason")) || p.Ran.Count==0 && Regex.IsMatch(last,@"I |go on|\?$|No action|cleared|microphone",RegexOptions.IgnoreCase) && p.Steps.Any(s=>s.Contains("disagree")||s.Contains("asked")||s.Contains("waiting")||s.Contains("unclear")||s.Contains("without")||s.Contains("held")||s.Contains("repetition")||s.Contains("empty"));
                string result=right?"right":p.Ran.Count>0?"wrong":shown?"explained":"silent";
                var t=tally.GetValueOrDefault(c.Kind);tally[c.Kind]=(t.n+1,t.right+(right?1:0),t.wrong+(result=="wrong"?1:0),t.silent+(result=="silent"?1:0),t.shown+(shown?1:0));
                log.WriteLine(string.Join('\t',c.Kind,c.Who,result,c.Say,got,last,string.Join("; ",p.Steps)));log.Flush();
            }
            var g=tally[group.Key];Console.WriteLine($"{group.Key,-28} {g.right,3} of {g.n,3} right | wrong {g.wrong} | nothing, no reason {g.silent} | nothing, reason shown {g.shown}");
        }
        int N=tally.Values.Sum(x=>x.n);Console.WriteLine($"All: {tally.Values.Sum(x=>x.right)} of {N}, silent {tally.Values.Sum(x=>x.silent)}, wrong {tally.Values.Sum(x=>x.wrong)}");
        Environment.Exit(0);
    }
}
// The order of Popup.Run on the desktop, without carrying anything out. "model" needs the chat and screen model.
static class Routes{
    internal static string Of(string text){
        string q=AssistantAddress.Body(text.Trim());
        q=Desktop.FluentAction(q);if(!Actions.CommandText(q).StartsWith("copy ",StringComparison.OrdinalIgnoreCase))q=SpokenSites.Normalize(q);
        q=AppKnowledge.SpeechName(q);
        string cmd=Actions.CommandText(q).TrimEnd('.','?','!').ToLowerInvariant();
        if(Intent.MicCheck(q))return "mic check";
        if(Desktop.WindowGoal(q) is {} w)return "window:"+w;
        if(WindowsProblems.Match(cmd) is {} pr)return "problem:"+pr.Id;
        if(WindowsSettings.Parse(cmd,false) is {} s)return "settings:"+s.Page.Title;
        if(WindowsControl.Parse(cmd,Actions.SpokenNumber) is {} c)return "control:"+c;
        if(Desktop.WantsShot(cmd))return "screenshot";
        if(Desktop.ScrollRequest(q) is string d)return "scroll:"+d;
        string local=Desktop.RemoveDisplay(cmd);
        var site=Desktop.Destination(local);string? app=null;try{app=Apps.AppRequest(local);}catch{}
        if(local is "open settings" or "open windows settings")return "app:settings";
        if(local is "open file explorer" or "show file explorer")return "app:explorer";
        if(local is "open chrome" or "open google chrome")return "app:chrome";
        if(site!=null && app==null)return "site:"+site;
        if(Desktop.PaintGoal(cmd) is {} pg)return "paint:"+pg;
        if(Desktop.TabPosition(cmd)!=0)return "tab:"+Desktop.TabPosition(cmd);
        if(Desktop.SliderGoal(cmd) is {} sl)return "slider:"+sl;
        if(Intent.UnclearMute(q)!=null)return "asks which mute";
        if(SoundRequest.Resolve(q) is string so)return "sound:"+so;
        if(cmd is "copy this" or "copy that" or "copy it")return "copy";
        if(Desktop.Dictated(q) is string dict)return "type:"+Popup.Plain(dict);
        if(Desktop.CloseGoal(cmd) is string cl)return "close:"+cl;
        if(app!=null && !Intent.IsDiscussion(q))return "app:"+app;
        if(Desktop.TabGoal(cmd) is string tg)return "tab named:"+tg;
        if(cmd is "help" or "show commands" or "what can you do")return "help";
        if(!Intent.IsDiscussion(q)){
            Reply? r=null;try{r=Actions.Match(q,0)??Apps.Match(q);}catch(Exception e){return "local:"+e.GetType().Name;}
            if(r!=null)return "local:"+Regex.Replace(r.Text,@"\d\d:\d\d","time");
            if(Desktop.DirectLabel(q).Length>0)return "model, screen: click "+Desktop.DirectLabel(q);
        }
        return "model";
    }
}
