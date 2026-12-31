using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using AllDay;
using Forms=System.Windows.Forms;

namespace DrewOrbit;

// Compiled only into the temporary copy made by AllDay.ps1 -WorkDay. Eight hours of use without the idle time between: the same
// made-up work, the newer parts, and once in every hour each of the troubles that a real day has.
public partial class Popup{
    static readonly int WorkHours=int.TryParse(Environment.GetEnvironmentVariable("ALL_DAY_HOURS"),out int h)?h:8;
    readonly List<(string Name,int Hour,bool Good,double Seconds,string Said)> workTroubles=[];
    long workSlept;
    bool workOrb; // Under Wine no orb is drawn at all.

    // For looking at one thing: ALL_DAY_ONLY names a part of what is wanted.
    static bool Only(string name)=>Environment.GetEnvironmentVariable("ALL_DAY_ONLY") is not {Length:>0} only || only.Split('|').Any(name.Contains);

    async Task<int> WorkRun(){
        using var window=await DayPrepare();
        // GitHub's Windows has animations off. The orb then stands still on purpose, and nothing could be told from it.
        FollowWindowsMotion.IsChecked=false;Motion.IsChecked=false;SetLook();
        OnlineReference.IsChecked=true;Day.Net.Start();
        var real=EngineRest.AsleepMs;EngineRest.AsleepMs=()=>real()+Interlocked.Read(ref workSlept);
        voice.ResolveDevice=(input,n)=>input?Day.MicNumber:n;
        DayLine($"WORKDAY {WorkHours} hours of {Day.Minutes/WorkHours:0.0} minutes, small disk for the settings: {Day.SmallDisk()?.ToString("0")??"no"} MB free, sleep can be told {EngineRest.AsleepMs()>=0}, orb draws {await WorkDraws() && (workOrb=SmallOrb.Frames>0)}");
        using var watchdog=DayWatchdog();
        var total=Stopwatch.StartNew();var samples=new List<Sample>();var hours=new List<Dictionary<string,double>>();
        var deck=new Queue<(string Name,Func<Task> Do)>();int shown=0;
        for(int hour=1;hour<=WorkHours;hour++){
            var clockHour=Stopwatch.StartNew();double length=Day.Minutes/WorkHours,busy=Processor();int from=dayRound;
            var troubles=new Queue<(string Name,Func<Task<(bool,string)>> Do)>(WorkTroubles().Where(t=>Only(t.Item1)).OrderBy(_=>dayRandom.Next()));int all=troubles.Count;
            while(clockHour.Elapsed.TotalMinutes<length || troubles.Count>0){
                if(troubles.Count>0 && clockHour.Elapsed.TotalMinutes>=length*(all-troubles.Count+.5)/all){await WorkTrouble(hour,troubles.Dequeue());continue;}
                if(deck.Count==0)deck=new(DayDeck().Concat(WorkDeck()).Where(x=>Only(x.Name)).SelectMany(x=>Enumerable.Repeat((x.Name,x.Do),x.Times)).OrderBy(_=>dayRandom.Next()));
                await DayRound(deck.Dequeue());
                if(dayRound%SampleEvery!=0)continue;
                shown=await DaySample(samples,total.Elapsed.TotalMinutes,shown);
            }
            dayStep="the end of the hour";
            double used=(Processor()-busy)/clockHour.Elapsed.TotalSeconds*100;
            await DaySettle();
            var n=new Dictionary<string,double>(await Task.Run(Meter.Read)){["busy %"]=used};
            // Percent of one processor, first with everything quiet and then with the microphone on in a silent room.
            await Task.Delay(1500);n["rest %"]=await WorkProcessor(10);
            n["listening %"]=await DayLive()?await WorkProcessor(6):-1;
            TaskAction("--stop");await DayUntil(()=>DayMic.Open==0,5000);
            var kept=Directory.EnumerateFiles(Folder,"*",SearchOption.AllDirectories).Select(f=>new FileInfo(f)).ToArray();
            n["files"]=kept.Length;n["files MB"]=kept.Sum(f=>f.Length)/1048576d;n["rounds"]=dayRound-from;
            hours.Add(n);
            DayLine($"HOUR {hour} | "+string.Join(" | ",n.Select(x=>x.Key+" "+(x.Value<100?x.Value.ToString("0.##"):x.Value.ToString("0")))));
        }
        var found=DayJudge(samples);
        foreach(var g in workTroubles.GroupBy(t=>t.Name)){
            var good=g.Where(t=>t.Good).Select(t=>t.Seconds).ToArray();
            DayLine($"TROUBLE {g.Key}: fine again {good.Length} of {g.Count()} times, {Verdict.Median(good):0.0} s in the middle, {good.DefaultIfEmpty().Max():0.0} s at most");
            if(good.Length<g.Count())found.Add(new(g.Key,Judged.Fail,$"{g.Key}: did not come back by itself {g.Count()-good.Length} of {g.Count()} times, "+string.Join(" / ",g.Where(t=>!t.Good).Take(3).Select(t=>$"hour {t.Hour} {t.Said}"))));
        }
        // Eight points are too few for a slope. The last three hours against hours two to four.
        foreach(var (name,most,least) in new[]{("rest %",1.5,.5),("listening %",1.5,2),("busy %",1.3,5),("files",1.3,20),("files MB",1.5,2)}){
            double[] v=[..hours.Select(h=>h[name])];double early=Verdict.Median([..v.Skip(1).Take(3)]),late=Verdict.Median([..v.TakeLast(3)]);
            found.Add(new(name,late>early*most && late>early+least?Judged.Fail:Judged.Ok,$"{name}: {early:0.##} in hours 2 to 4, {late:0.##} in hours 6 to 8"));
        }
        return DayEnd(found,total);
    }
    static double Processor(){using var me=Process.GetCurrentProcess();return me.TotalProcessorTime.TotalSeconds;}
    static async Task<double> WorkProcessor(double seconds){double was=Processor();var w=Stopwatch.StartNew();await Task.Delay(TimeSpan.FromSeconds(seconds));return (Processor()-was)/w.Elapsed.TotalSeconds*100;}

    async Task WorkTrouble(int hour,(string Name,Func<Task<(bool Good,string Said)>> Do) one){
        dayRound++;dayStep=one.Name;workBack=null;bool good=false;string said="";
        await DayUntil(DayIdle);
        try{(good,said)=await one.Do();}catch(Exception e){said=e.GetType().Name+": "+e.Message;}
        finally{Day.Net.State="up";Day.NoMic=false;Day.FreeDisk();StandIn.Behave("ok");}
        double took=workBack?.Elapsed.TotalSeconds??0;workTroubles.Add((one.Name,hour,good,took,said));
        DayLine($"{(good?"BACK":"LEFT")} hour {hour} {one.Name}: {took:0.0} s | {said}"+(good?"":DayTrace()));
        if(!good){if(Live)TaskAction("--stop");await DayUntil(()=>DayIdle() && DayMic.Open==0,8000);if(!IsVisible)ShowBar();}
    }
    Stopwatch? workBack; // Runs from the moment that the trouble is over.
    bool WorkHears()=>Live && !standby && recognizer is {IsCompletedSuccessfully:true} r && r.Result.Health?.State(Now)=="Listening";
    nint Mine=>new WindowInteropHelper(this).Handle;
    // Also hidden orbs count as fine. They have nothing to draw.
    // What keeps the orb from drawing, for the report.
    string WorkOrb(){
        const BindingFlags inside=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        object? Of(object o,string n)=>o.GetType().GetField(n,inside)?.GetValue(o);
        var gate=Of(SmallOrb,"gate")!;
        return "orb: "+OrbSight.Look(Mine)+" "+string.Join(" ",new[]{"running","shown","failed","paused","away"}.Select(n=>n+" "+Of(gate,n)))+$" unseen {SmallOrb.Unseen} waits {(Of(SmallOrb,"back") as System.Windows.Threading.DispatcherTimer)?.IsEnabled} seen {SmallOrb.IsVisible} size {SmallOrb.ActualWidth:0} mode {mode} mini {mini} design {SmallOrb.Design} still {SmallOrb.Still} away {putAway.Count} parked {SmallOrb.Parked} reduced {SmallOrb.Reduced} frames {SmallOrb.Frames}";
    }
    async Task<bool> WorkDraws(){
        SmallOrb.Showcase=true;long frames=SmallOrb.Frames;
        try{return await DayUntil(()=>SmallOrb.Frames>frames,4000) || !workOrb;}finally{SmallOrb.Showcase=false;}
    }
    async Task<(bool Typed,bool Spoken)> WorkAnswers()=>(await DayTyped("",DayQuestion(),DayAnswered),await DaySpoken("",DayQuestion(),DayAnswered));

    IEnumerable<(string,Func<Task<(bool,string)>>)> WorkTroubles(){
        yield return ("the display goes off",async()=>{
            if(!await DayLive())return (false,"live voice did not start");
            bool taken=false;
            if(Day.Shown)SendMessageW(Mine,0x112,0xF170,2);
            LightMessage(0,0x2B1,7,0,ref taken);await Task.Delay(2500);
            bool heard=await DaySpoken("",DayQuestion(),DayAnswered);await Task.Delay(1500);
            workBack=Stopwatch.StartNew();
            if(Day.Shown){SendMessageW(Mine,0x112,0xF170,-1);mouse_event(1,2,2,0,0);mouse_event(1,-2,-2,0,0);}
            LightMessage(0,0x2B1,8,0,ref taken);
            bool draws=await WorkDraws();workBack.Stop();var (typed,spoken)=await WorkAnswers();
            return (heard && draws && typed && spoken,$"heard while dark {heard}, draws again {draws}, typed {typed}, spoken {spoken}");
        });
        yield return ("the PC sleeps",async()=>{
            if(!await DayLive())return (false,"live voice did not start");
            SendMessageW(Mine,0x218,4,0);
            int starts=DayMic.Starts;Interlocked.Add(ref workSlept,3_600_000);Day.Later(TimeSpan.FromHours(1));
            // Devices and connections are gone when a PC wakes up.
            Day.NoMic=true;Day.Unplug=true;await Task.Delay(1200);Day.NoMic=false;
            workBack=Stopwatch.StartNew();SendMessageW(Mine,0x218,0x12,0);SendMessageW(Mine,0x218,7,0);
            bool back=await DayUntil(()=>DayMic.Starts!=starts && WorkHears(),20000);workBack.Stop();var (typed,spoken)=await WorkAnswers();
            return (back && typed && spoken,$"listens again {back}, typed {typed}, spoken {spoken}");
        });
        yield return ("another microphone",async()=>{
            if(!await DayLive())return (false,"live voice did not start");
            int next=Day.MicNumber+1;Day.MicNumber=next;Day.Unplug=true;workBack=Stopwatch.StartNew();
            bool back=await DayUntil(()=>DayMic.Number==next && WorkHears(),20000);workBack.Stop();bool spoken=await DaySpoken("",DayQuestion(),DayAnswered);
            return (back && spoken,$"listens with the new one {back}, spoken {spoken}");
        });
        yield return ("no microphone for a while",async()=>{
            if(!await DayLive())return (false,"live voice did not start");
            Day.NoMic=true;Day.Unplug=true;await Task.Delay(dayRandom.Next(2000,15000));
            string told=PillText.Text;bool typed=await DayTypedLive();int starts=DayMic.Starts;Day.NoMic=false;workBack=Stopwatch.StartNew();
            bool back=await DayUntil(()=>DayMic.Starts!=starts && WorkHears(),40000);workBack.Stop();bool spoken=back && await DaySpoken("",DayQuestion(),DayAnswered);
            return (back && spoken && typed,$"it said «{told}», typed meanwhile {typed}, listens again {back}, spoken {spoken}");
        });
        foreach(string how in new[]{"refuse","silent"})yield return ("no network, "+(how=="refuse"?"refused":"no answer"),async()=>{
            Day.Net.State=how;var w=Stopwatch.StartNew();int asked=Day.Net.Asked;
            bool ended=await DayTyped("",WorkLookUp(),()=>Answer.Text.Length>0 && !Answer.Text.StartsWith("Checking"));string said=Answer.Text;double took=w.Elapsed.TotalSeconds;
            bool local=await DayTyped("",DayQuestion(),DayAnswered);
            Day.Net.State="up";workBack=Stopwatch.StartNew();
            bool online=false;for(int i=0;i<3 && !online;i++)online=await DayTyped("",WorkLookUp(),DayAnswered);
            workBack.Stop();
            return (ended && took<10 && local && online,$"ended after {took:0.0} s with «{(said.Length>90?said[..90]:said)}», tried the network {Day.Net.Asked!=asked}, local answers {local}, looks things up again {online}");
        });
        if(Day.SmallDisk()!=null)yield return ("the disk is full",async()=>{
            string before="paper "+dayRound,later="glue "+dayRound,thing=WorkThing()+" "+dayRound;
            await DayTyped("",$"add {before} to my shopping list",WorkSaid);
            Day.FillDisk();double left=Day.SmallDisk()??-1;
            bool list=await DayTyped("",$"add {thing} to my shopping list",WorkSaid);string said=Answer.Text;
            bool timer=await DayTyped("","set a timer for twenty minutes",()=>waiting.Any);string timerSaid=Answer.Text;
            bool looked=await DayTyped("",WorkLookUp(),DayAnswered);
            saveBattery=!saveBattery;Keep();
            bool typed=await DayTyped("",DayQuestion(),DayAnswered),spoken=await DaySpoken("",DayQuestion(),DayAnswered);
            Day.FreeDisk();workBack=Stopwatch.StartNew();
            bool added=await DayTyped("",$"add {later} to my shopping list",WorkSaid),read=await DayTyped("","what is on my shopping list",WorkSaid);
            bool kept=Answer.Text.Contains(before,StringComparison.OrdinalIgnoreCase),newer=Answer.Text.Contains(later,StringComparison.OrdinalIgnoreCase);
            // Even a full disk may have a little room. What counts is that it told the truth.
            bool honest=said.Contains("disk is full")!=Answer.Text.Contains(thing,StringComparison.OrdinalIgnoreCase);
            await DayTyped("","cancel all timers",()=>!waiting.Any);
            saveBattery=!saveBattery;Keep();bool saved=await DayUntil(()=>WorkSaved()==saveBattery,4000);workBack.Stop();
            string[] parts=[..Directory.EnumerateFiles(Folder,"*",SearchOption.AllDirectories).Where(f=>f.EndsWith(".tmp") || f.EndsWith(".part")).Select(f=>Path.GetFileName(f)!)];
            return (list && honest && looked && timer && typed && spoken && added && read && kept && newer && saved,
                $"{left:0.0} MB left, list «{said}», timer {timer} «{timerSaid}», looked up {looked}, typed {typed}, spoken {spoken}, told the truth {honest}, afterwards: old entry {kept}, new entry {newer}, settings saved {saved}, half files left {parts.Length} {string.Join(" ",parts.Take(3))}");
        });
        if(Day.Shown)yield return ("another display size",async()=>{
            var was=Forms.Screen.PrimaryScreen!.Bounds.Size;var (x,y)=was.Width==1280?(1920,1080):(1280,720);
            bool changed=Resolution(x,y);await Task.Delay(1500);
            bool there=Inside(),typed=await DayTyped("",DayQuestion(),DayAnswered);
            workBack=Stopwatch.StartNew();Resolution(was.Width,was.Height);
            bool back=await DayUntil(()=>Forms.Screen.PrimaryScreen!.Bounds.Size==was && Inside(),6000);workBack.Stop();
            return (there && typed && back,$"changed {changed}, bar inside {there} and then {back}, typed {typed}");
            bool Inside(){var at=Forms.Screen.PrimaryScreen!.WorkingArea;return GetWindowRect(Mine,out var b) && b.L>=at.Left && b.T>=at.Top && b.R<=at.Right && b.B<=at.Bottom;}
        });
        if(Day.Shown)yield return ("a full-screen film",async()=>{
            using var film=Day.OpenFilm();bool seen=await DayUntil(()=>films.Now.Length>0,8000);
            bool typed=await DayTyped("",DayQuestion(),DayAnswered);await Task.Delay(1000);
            film.Kill();film.WaitForExit();workBack=Stopwatch.StartNew();
            bool over=await DayUntil(()=>films.Now.Length==0,6000),draws=await WorkDraws();workBack.Stop();
            return (seen && typed && over && draws && IsVisible,$"seen {seen}, typed {typed}, over {over}, draws again {draws}, bar {IsVisible}{(draws?"":", "+WorkOrb())}");
        });
    }
    // Typing doesn't end live voice here, as it does in the other rounds.
    async Task<bool> DayTypedLive(){await DayUntil(DayIdle);dayAsked=DayQuestion();Answer.Text="";Run(dayAsked);return await DayUntil(()=>session==null && DayAnswered());}
    bool? WorkSaved(){
        try{using var file=JsonDocument.Parse(File.ReadAllText(PrefFile));return file.RootElement.EnumerateObject().FirstOrDefault(p=>p.Name.Equals("SaveBattery",StringComparison.OrdinalIgnoreCase)).Value is {ValueKind:JsonValueKind.True or JsonValueKind.False} v?v.GetBoolean():null;}
        catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException){return null;}
    }
    bool WorkSaid()=>Answer.Text.Length>0;
    static readonly string[] things=["milk","apples","batteries","soap","string","rice","candles","tea"];
    string WorkThing()=>things[dayRandom.Next(things.Length)];
    // A new subject every time: a page that was read before is kept on the PC and needs no network.
    readonly Queue<string> workSubjects=new(("red fox,river otter,barn owl,lighthouse,steam locomotive,violin,sourdough,glacier,windmill,tide pool,hedgehog,puffin,octopus,sea turtle,honey bee,dragonfly,maple syrup,"+
        "cinnamon,saffron,espresso,origami,pottery,kite,compass,telescope,sundial,barometer,suspension bridge,aqueduct,canal lock,hot air balloon,bicycle,tram,paddle steamer,accordion,cello,harp,trombone,marimba,"+
        "volcano,geyser,waterfall,fjord,coral reef,mangrove,sequoia,bamboo,lavender,sunflower,tulip,mushroom,moss,lichen,penguin,walrus,koala,platypus,lynx,badger,beaver,heron,kingfisher,woodpecker,hummingbird,"+
        "cheddar cheese,croissant,ramen,falafel,paella,gazpacho,chess,backgammon,curling,fencing,rowing,archery,comet,aurora,eclipse,nebula,monsoon,tornado,hailstone,snowflake,quartz,amber,marble,limestone,"+
        "typewriter,gramophone,abacus,calligraphy,mosaic,stained glass,tapestry,basket weaving,clarinet,oboe,tuba,mandolin,banjo,ukulele").Split(',').OrderBy(_=>Random.Shared.Next()));
    string WorkLookUp(){string one=workSubjects.Dequeue();workSubjects.Enqueue(one);return "look up "+one;}

    // The parts that joined after the first long days. Each does its work the way a person asks for it.
    IEnumerable<(string Name,int Times,Func<Task> Do)> WorkDeck(){
        bool Says(params string[] any)=>any.Any(x=>Answer.Text.Contains(x,StringComparison.OrdinalIgnoreCase));
        yield return ("a sum",4,()=>{int a=dayRandom.Next(11,89),b=dayRandom.Next(11,89);return DayTyped("a sum",$"what is {a} plus {b}",()=>Says((a+b).ToString()));});
        yield return ("a spoken sum",3,()=>{int a=dayRandom.Next(11,89),b=dayRandom.Next(3,9);return DaySpoken("a spoken sum",$"what is {a} times {b}",()=>Says((a*b).ToString(),(a*b).ToString("N0")));});
        yield return ("a date",2,()=>DayTyped("a date",DayOther("how many days until christmas","what day is july 4th","what is the date tomorrow"),()=>Answer.Text.Length>0 && !DayAnswered()));
        yield return ("a list",3,async()=>{
            string thing=WorkThing()+" "+dayRandom.Next(100,999);
            await DayTyped("",$"add {thing} to my shopping list",WorkSaid);await DayTyped("","what is on my shopping list",WorkSaid);bool there=Says(thing);
            await DayTyped("",$"remove {thing} from my shopping list",WorkSaid);await DayTyped("","what is on my shopping list",WorkSaid);
            DayResult("a list",there && !Says(thing));
        });
        yield return ("another orb",2,async()=>{int was=design;await DayTyped("","show me the next orb",()=>design!=was);await Task.Delay(400);DayResult("another orb",design!=was);});
        yield return ("bigger answers",1,async()=>{
            string? was=JsonSerializer.Serialize(replyChoice);await DayTyped("","make the answers bigger",WorkSaid);bool changed=JsonSerializer.Serialize(replyChoice)!=was;string told=Answer.Text;
            await DayTyped("","undo that",WorkSaid);DayResult("bigger answers",changed && JsonSerializer.Serialize(replyChoice)==was,$"changed {changed} «{told}», then «{Answer.Text}»"+DayTrace());
        });
        yield return ("dark mode",1,async()=>{
            await DayTyped("","turn on dark mode",WorkSaid);bool dark=WorkLight()==0;string said=Answer.Text;await DayTyped("","turn off dark mode",WorkSaid);
            DayResult("dark mode",dark && WorkLight()==1,$"«{said}», then «{Answer.Text}»");
        });
        yield return ("two wishes",3,async()=>{
            int acts=Volatile.Read(ref Day.Acts),to=dayRandom.Next(4,18)*5;
            DayResult("two wishes",await DayTyped("",$"open edge and set the volume to {to} percent",()=>Volatile.Read(ref Day.Acts)>=acts+2),$"«{Answer.Text}» {Volatile.Read(ref Day.Acts)-acts} steps"+DayTrace());
        });
        yield return ("a correction",3,async()=>{
            int acts=Volatile.Read(ref Day.Acts);bool pad=dayRandom.Next(2)==0;string right=pad?"notepad":"calc";
            bool did=await DaySpoken("",pad?"open calculator no wait open notepad":"open notepad no wait open calculator",()=>Volatile.Read(ref Day.Acts)!=acts);
            DayResult("a correction",did && Day.Acted.Contains(right,StringComparison.OrdinalIgnoreCase) && Volatile.Read(ref Day.Acts)==acts+1,$"did «{Day.Acted}» for «{dayAsked}», {Volatile.Read(ref Day.Acts)-acts} steps, answer «{Answer.Text}»");
        });
        yield return ("a web search",2,()=>{int acts=Volatile.Read(ref Day.Acts);return DayTyped("a web search",$"search the web for {what[dayRandom.Next(what.Length)]} {dayRound}",()=>Volatile.Read(ref Day.Acts)!=acts);});
        yield return ("looked up",1,()=>DayTyped("looked up",WorkLookUp(),DayAnswered));
        yield return ("why so slow",1,async()=>{await DayTyped("",DayQuestion(),DayAnswered);await DayTyped("why so slow","why was that slow",()=>Answer.Text.Length>0 && !DayAnswered());});
        yield return ("this PC",2,()=>DayTyped("this PC",DayOther("how much space is left on my disk","how long has my computer been on","flip a coin"),()=>Answer.Text.Length>0 && !DayAnswered()));
        yield return ("the big window",2,async()=>{
            TaskAction("--open");bool open=await DayUntil(()=>!mini,3000);await Task.Delay(300);SetMini(true);
            DayResult("the big window",open && await DayUntil(()=>mini,3000));
        });
        if(Day.Shown)yield return ("a row in a list",2,async()=>{
            previous=Day.WindowHandle;string row="Row "+dayRandom.Next(1,9);string at=Volatile.Read(ref Day.Row);
            await DayTyped("","click "+row.ToLowerInvariant(),()=>PickOpen || Volatile.Read(ref Day.Row)!=at || WorkSaid());
            if(PickOpen)await DayTyped("","yes",WorkSaid);
            DayResult("a row in a list",await DayUntil(()=>Day.Row==row,1500),$"asked {row}, chosen «{Day.Row}», «{Answer.Text}»");
        });
    }
    static int WorkLight()=>Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is int v?v:1;
    [DllImport("user32.dll")] static extern nint SendMessageW(nint window,int message,nint w,nint l);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,int x,int y,uint data,nuint extra);
}

internal static partial class Day{
    internal static bool Shown=>!Hidden;
    internal static volatile int MicNumber;
    internal static volatile bool NoMic;
    internal static volatile string Row="";

    // A small disk of its own under the settings folder. Without one that trouble is left out.
    static string Filler=>Path.GetFullPath("profile/filler");
    internal static double? SmallDisk(){
        if(Environment.GetEnvironmentVariable("ALL_DAY_DISK") is not {Length:>0} disk)return null;
        return new DriveInfo(Path.GetPathRoot(disk)!).AvailableFreeSpace/1048576d;
    }
    internal static void FillDisk(){
        using var file=new FileStream(Filler,FileMode.Create,FileAccess.Write,FileShare.Read,1,FileOptions.WriteThrough);
        for(int size=4<<20;size>=512;size/=2)
            try{while(true){file.Write(new byte[size]);file.Flush(true);}}catch(IOException){}
    }
    internal static void FreeDisk(){try{File.Delete(Filler);}catch(IOException){}}

    // What stands between the app and the internet: a proxy that can refuse, say nothing, or let through.
    internal static class Net{
        internal static volatile string State="up";
        internal static int Asked;
        internal static int Port=>int.Parse(Environment.GetEnvironmentVariable("ALL_DAY_PROXY")??"0");
        internal static void Start(){
            if(Port==0)return;
            var listener=new TcpListener(IPAddress.Loopback,Port);listener.Start();
            _=Task.Run(async()=>{while(true){var c=await listener.AcceptTcpClientAsync();_=Task.Run(()=>Serve(c));}});
        }
        static async Task Serve(TcpClient client){
            using(client)try{
                Interlocked.Increment(ref Asked);string state=State;
                if(state=="refuse"){client.LingerState=new(true,0);return;}
                if(state=="silent"){for(int i=0;i<300 && State=="silent";i++)await Task.Delay(100);client.LingerState=new(true,0);return;}
                var stream=client.GetStream();var head=new List<byte>();var one=new byte[1];
                while(head.Count<8192 && !(head.Count>3 && head[^1]=='\n' && head[^3]=='\n')){if(await stream.ReadAsync(one)==0)return;head.Add(one[0]);}
                string[] ask=Encoding.ASCII.GetString([..head]).Split(' ');if(ask[0]!="CONNECT")return;
                using var far=new TcpClient();var to=ask[1].Split(':');await far.ConnectAsync(to[0],int.Parse(to[1])).WaitAsync(TimeSpan.FromSeconds(8));
                await stream.WriteAsync("HTTP/1.1 200 OK\r\n\r\n"u8.ToArray());var farStream=far.GetStream();
                var over=Task.WhenAny(stream.CopyToAsync(farStream),farStream.CopyToAsync(stream));
                // A lost network also cuts what is open.
                while(!over.IsCompleted && State=="up")await Task.WhenAny(over,Task.Delay(200));
            }catch(Exception e)when(e is IOException or SocketException or TimeoutException or ObjectDisposedException){}
        }
    }
}
