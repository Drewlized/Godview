using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using DrewOrbit;

// How long the first request takes after a start and after a lost engine, with the model that is already on this PC.
// One part of it, in a process of its own. run.ps1 starts the parts one after the other. See README.md.
//   first-request.exe <asked-at-once|ready|lost> <version>
// No window, no sound, no microphone, no picture of the screen. It writes nothing except its own lines.
// Exit code: 0 measured, 1 something was wrong, 2 not started, 3 stopped for a reason that Watch.cs gives.
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
if(args is ["--pretend-card",var lines]){Watch.Pretend(lines);return 0;}
AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{Console.WriteLine("FAILED: "+e.ExceptionObject);Console.Out.Flush();};
string? Option(string name){int i=Array.IndexOf(args,name);return i>=0 && i+1<args.Length?args[i+1]:null;}
bool processor=args.Contains("--processor"); // For a computer without a graphics card. Not for this PC.
string part=args[0],version=args[1],model=Option("--model")??"4B";
if(Option("--data") is string data)AppPaths.UseIsolatedLocalDataRoot(data);

if(!ModelSafety.Required(ModelSafety.Suffix(model)).All(ModelSafety.Present) || !File.Exists(Path.Combine(ModelStore.EngineRuntimeDirectory,"llama-server.exe"))){
    Console.WriteLine($"NOT STARTED: the {model} model or the AI engine isn't on this PC. Nothing is downloaded.");return 2;
}
Brain? brain=null;
int EngineId(){try{return brain!=null && Engine.GetValue(brain) is Process p?p.Id:0;}catch(InvalidOperationException){return 0;}}
void End(){
    try{brain?.Dispose();}catch(Exception e)when(e is not OutOfMemoryException){Console.WriteLine("Closing: "+e.GetType().Name);}
}
using var watch=new Watch(EngineId,processor,Option("--pretend"),int.TryParse(Option("--cool"),out int cool)?cool:180);
if(await watch.MayStart() is string no){Console.WriteLine("NOT STARTED: "+no);return 2;}
// Whatever the measurement does at that moment: the engine ends first, then this program. Windows ends the engine too
// when this program is gone, however it ends.
watch.Stopped+=why=>{Console.WriteLine("STOPPED: "+why);Console.Out.Flush();var ending=Task.Run(End);ending.Wait(4000);Environment.Exit(3);};
watch.Begin();

brain=new Brain{Model=model,Listening=()=>true};
string route=Rules("Intent"),windows=Rules("WindowsIntent");
// The version before doesn't have these two.
typeof(Brain).GetField("Rules",All)?.SetValue(brain,(Func<(int,string)[]>)(()=>[(EngineSlots.Router,route),(EngineSlots.WindowsRouter,windows)]));
var ahead=typeof(Brain).GetMethod("CheckAhead",All);
(string Say,string Kind)[] said=[("could you get my browser up","app"),("play some music","view"),("open the calculator for me","app"),("what is a leap year","chat")];
int asked=0,wrong=0;
try{
    if(part=="asked-at-once"){
        await Ask("a request with nothing ready");await Ask("the next request");
    }else{
        var clock=Stopwatch.StartNew();
        if(ahead!=null){await (Task)ahead.Invoke(brain,null)!;Say("checking the model files ahead",clock.Elapsed);clock.Restart();}
        await brain.Prepare().WaitAsync(TimeSpan.FromMinutes(2));Say("starting the engine",clock.Elapsed,Where());
        if(part=="ready"){
            await Task.Delay(15000);await Ask("the first request, 15 s after the start");await Ask("the next request");
            Lose();await Task.Delay(5000);await Ask("a request 5 s after the engine was lost");
        }else{
            await Task.Delay(5000);
            Lose();
            var busy=Busy();
            var lost=Stopwatch.StartNew();string last="";
            while(lost.Elapsed.TotalSeconds<30){
                string now=State();if(now!=last)Console.WriteLine($"STATE\t{lost.Elapsed.TotalSeconds:0.0} s\t{last=now}");
                await Task.Delay(100);
            }
            Used("after the loss",busy,lost.Elapsed);busy=Busy();lost.Restart();
            await Ask("a request 30 s after the engine was lost");Used("during the request",busy,lost.Elapsed);
        }
    }
}catch(Exception e)when(e is not OutOfMemoryException){Console.WriteLine($"FAILED: {e.GetType().Name}: {e.Message}");wrong++;}
watch.End();End();
for(int i=0;i<50 && watch.Engines().Length>0;i++)await Task.Delay(100);
if(watch.Engines().Length>0){Console.WriteLine("FAILED: an engine is still open");wrong++;}
Console.WriteLine(watch.Seen());
return wrong==0?0:1;

async Task Ask(string name){
    var (say,kind)=said[asked++%said.Length];var clock=Stopwatch.StartNew();
    string answer=await brain!.Route(route,"Applications: Google Chrome, Notepad, Calculator\nNewest user utterance: "+say,default).WaitAsync(TimeSpan.FromMinutes(3));
    bool right=answer.Contains($"\"{kind}\"");
    Say(name,clock.Elapsed,Where()+(right?"":", unexpected answer"));
}
// Which programs used the processor. Only on GitHub's computers, because the names of open programs are nobody's business.
Dictionary<int,(string Name,double Seconds)> Busy(){
    var all=new Dictionary<int,(string,double)>();
    if(processor)foreach(var p in Process.GetProcesses())using(p)try{all[p.Id]=(p.ProcessName,p.TotalProcessorTime.TotalSeconds);}catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
    return all;
}
void Used(string when,Dictionary<int,(string Name,double Seconds)> was,TimeSpan time){
    if(!processor)return;
    var most=Busy().Select(p=>(p.Value.Name,Seconds:p.Value.Seconds-(was.TryGetValue(p.Key,out var w) && w.Name==p.Value.Name?w.Seconds:0))).OrderByDescending(p=>p.Seconds).Take(4);
    Console.WriteLine($"USED\t{when}, {time.TotalSeconds:0.0} s\t{string.Join(", ",most.Select(p=>$"{p.Name} {p.Seconds:0.0}"))}");
}
// What the engine does while nobody asks.
string State(){
    object? F(string name)=>typeof(Brain).GetField(name,All)?.GetValue(brain);
    var start=(Task?)F("startup");
    return $"start {start?.Status.ToString()??"none"}{(start?.Exception is {} e?" "+e.GetBaseException().Message:"")}, ready {brain!.Ready}, reading {F("reading")!=null}, rules read {Equals(F("rulesRead"),F("generation"))}";
}
// Only the engine that this program started itself.
void Lose(){((Process)Engine.GetValue(brain)!).Kill();}
string Where()=>Placed.GetValue(brain) is {} at && at.GetType().GetField("Item2")?.GetValue(at) is string?"on the graphics card":"on the processor";
void Say(string name,TimeSpan time,string note="")=>Console.WriteLine($"TIME\t{version}\t{name}\t{time.TotalSeconds:0.00}\t{note}");
static string Rules(string type)=>(string?)typeof(Brain).Assembly.GetType("DrewOrbit."+type)?.GetField("Instructions",All)?.GetValue(null) is {Length:>500} text?text:throw new Exception("No rules in "+type);

partial class Program{
    const BindingFlags All=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static readonly FieldInfo Engine=typeof(Brain).GetField("process",All)!,Placed=typeof(Brain).GetField("placed",All)!;
}
