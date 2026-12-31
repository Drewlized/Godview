using System.Diagnostics;
using AllDay;
using DrewOrbit;

// Thousands of requests through the real Brain.cs in about a minute, on Linux. The engine is this program
// under another name. Arguments: rounds, seed, and "plant <what>" to add a leak that must be found.
if(args.Contains("--port") || args.Contains("--list-devices"))return StandIn.Run(args);
if(!OperatingSystem.IsWindows())EngineRest.AsleepMs=()=>0;
if(!OperatingSystem.IsLinux()){Console.WriteLine("SKIPPED: this part runs on Linux.");return 0;}
int rounds=args.Length>0?int.Parse(args[0]):3000,seed=args.Length>1?int.Parse(args[1]):1,every=Math.Max(20,rounds/60);
string plant=Array.IndexOf(args,"plant") is var p and >=0?args[p+1]:"";

string dir=StandIn.Dir=Directory.CreateTempSubdirectory("all-day-").FullName;
Environment.SetEnvironmentVariable("STAND_DIR",dir);ModelStore.EngineRuntimeDirectory=dir;
File.CreateSymbolicLink(Path.Combine(dir,"llama-server.exe"),Environment.ProcessPath!);
Brain.RestAfterMs=Brain.ReturnAfterMs=0;StandIn.Behave("ok");
var brain=new Brain{Model="4B"};
var random=new Random(seed);var answers=new List<Answer>();var samples=new List<Sample>();
var done=new SortedDictionary<string,int>();var wrong=new List<string>();var kept=new List<object>();
string picture=Convert.ToBase64String(new byte[180_000]);
var total=Stopwatch.StartNew();int shown=0;

async Task Timed(string kind,int round,Func<Task<string>> ask,Func<string,bool> good){
    var watch=Stopwatch.StartNew();string said;
    try{said=await ask().WaitAsync(TimeSpan.FromSeconds(20));}catch(Exception e){said=e.GetType().Name+": "+e.Message;}
    if(plant=="slowdown" && kind=="short")await Task.Delay(round*60/rounds);
    answers.Add(new(round,kind,watch.Elapsed.TotalMilliseconds));
    if(good(said))done[kind]=done.GetValueOrDefault(kind)+1;else if(wrong.Count<20)wrong.Add($"round {round} {kind}: {said}");
}
Task<string> Ask(string text,string? image=null,CancellationToken stop=default)=>brain.Ask(text,image,_=>{},stop);
Task Fine(string kind,int round,string text="And now?",string? image=null)=>Timed(kind,round,()=>Ask(text,image),s=>s.StartsWith("Here is") || s.StartsWith("Sentence 1 "));

for(int round=1;round<=rounds;round++){
    int roll=random.Next(1000);
    if(roll<560)await Fine("short",round,"What about number "+round+"?");
    else if(roll<600)await Fine("long",round,"Explain it in detail.");
    else if(roll<700)await Fine("picture",round,"What is in this picture?",picture);
    else if(roll<830)await Timed("plan",round,()=>brain.Plan("Choose one step.","Click save",null,default,"click save"),s=>s.Contains("done"));
    else if(roll<940)await Timed("route",round,()=>brain.Route("Choose a kind.","Newest user utterance: hello",default),s=>s.Contains("chat"));
    else if(roll<965){using var stop=new CancellationTokenSource(random.Next(1,25));await Timed("stopped",round,()=>Ask("Explain it in detail.",null,stop.Token),s=>s.Contains("Canceled") || s.StartsWith("Sentence"));}
    else if(roll<972){
        StandIn.Behave("hang");using var stop=new CancellationTokenSource(60);
        await Timed("stopped while stuck",round,()=>Ask("Hello?",null,stop.Token),s=>s.Contains("Canceled"));StandIn.Behave("ok");
    }
    else if(roll<976){await brain.WakeIfResting();StandIn.Behave("resting");AdapterBudget.Free=random.Next(2)==0?16000:5000;await Fine("after a rest",round);AdapterBudget.Free=16000;StandIn.Behave("ok");}
    else if(roll<980){brain.Release();await Fine("after unloading",round);}
    else if(roll<984){brain.Model=brain.Model=="4B"?"2B":"4B";await Fine("after a model change",round);}
    else if(roll<988){
        StandIn.Behave(random.Next(2)==0?"die":"compute error");await Timed("engine lost",round,()=>Ask("Hello?"),s=>s.StartsWith("Here is"));StandIn.Behave("ok"); // It answers by itself, on the processor.
        await Fine("on the processor",round);
        GraphicsGuard.Clock.Advance(TimeSpan.FromHours(30));await Fine("back on the card",round);
    }
    else if(roll<990){StandIn.Behave("refuse");await Timed("refused",round,()=>Ask("Hello?"),s=>s.Contains("HTTP 400"));StandIn.Behave("ok");}
    else{_=brain.WakeIfResting();_=brain.UsageHint();_=brain.LoadingStage;await Fine("short",round);}
    if(plant=="handles" && round%20==0)kept.Add(File.OpenRead("/dev/null"));
    if(plant=="memory"){var some=new byte[6000];Array.Fill(some,(byte)1);kept.Add(some);}
    if(plant=="threads" && round%100==0)new Thread(()=>Thread.Sleep(-1)){IsBackground=true}.Start();
    if(round%every!=0)continue;
    // The same state each time: one loaded engine and nothing running.
    brain.Model="4B";await Ask("And now?");Meter.Settle();
    var sample=new Sample(round,Meter.Read());samples.Add(sample);answers.Add(new(round,Verdict.Yardstick,Meter.Yardstick()));
    if(samples.Count%6==0 || samples.Count==1){Console.WriteLine(Verdict.Line(sample,total.Elapsed.TotalMinutes,answers.Skip(shown)));shown=answers.Count;}
}
double seconds=total.Elapsed.TotalSeconds;
brain.Dispose();await Task.Delay(300);
int left=(int)Meter.Read()["children"];
Directory.Delete(dir,true);
var limits=new Limit[]{new("handles",5),new("threads",2),new("heap",1.5," MB"),new("private",5," MB"),new("children",.5)};
// Kinds that need a new engine are rare here. They have to work, but their times are not judged.
var often=answers.GroupBy(a=>a.Kind).Where(g=>g.Count()>=100 || g.Key==Verdict.Yardstick).SelectMany(g=>g).OrderBy(a=>a.Round).ToList();
Console.WriteLine("ANSWERS "+string.Join(", ",done.Select(d=>$"{d.Key} {d.Value}")));
foreach(string w in wrong)Console.WriteLine("WRONG "+w);
var (lines,code)=Verdict.Report(Verdict.Judge(samples,often,limits));
foreach(string line in lines)Console.WriteLine(line);
Console.WriteLine($"{rounds} rounds, seed {seed}, {seconds:0} seconds, {left} engines left after closing.");
if(wrong.Count>0 || left>0){Console.WriteLine("FAIL some answers were wrong or an engine was left");return 1;}
return code;
