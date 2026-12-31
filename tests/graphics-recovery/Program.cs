using System.Diagnostics;
using DrewOrbit;
using Microsoft.Extensions.Time.Testing;

// Runs on Linux: the engine is this program under another name.
if(args.Length>1 && args[0]=="hold"){using var turn=await GraphicsTurn.Take(default,null,args[1]);Console.WriteLine("held");Thread.Sleep(60_000);return 0;}
if(args.Length>0)return Engine.Run(args);
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name+"\n"+string.Join('\n',Engine.Started));passed++;Console.WriteLine("PASS "+name);}

// When the card may be used again.
var t0=new DateTimeOffset(2026,12,30,16,0,0,TimeSpan.Zero);
DateTimeOffset At(double minutes)=>t0.AddMinutes(minutes);
double Until(params (DateTimeOffset,GraphicsSign)[] signs)=>(GraphicsPause.Judge(signs).Until-t0).TotalMinutes;
const GraphicsSign Bad=GraphicsSign.DriverError,Down=GraphicsSign.UnexpectedShutdown;
Check(GraphicsPause.Judge([]).Last==null,"no problem, no pause");
Check(Until((At(0),Bad))==5,"one problem pauses for 5 minutes");
Check(Until(Enumerable.Range(0,58).Select(i=>(At(i/60d),Bad)).ToArray())==57/60d+5,"58 errors in a minute are one problem, counted from the last");
Check(Until((At(0),Bad),(At(1),Down))==31,"a PC that goes down right after pauses for 30 minutes from the restart");
Check(GraphicsPause.Judge([(At(0),Down),(At(5),Down)]).Last==null,"shutdowns without a driver problem change nothing");
Check(Until((At(0),Bad),(At(60),Down))==5,"a shutdown an hour later is not counted");
Check(Until((At(0),Bad),(At(20),Bad))==50 && Until((At(0),Bad),(At(20),Bad),(At(90),Bad))==90+360,"the wait grows to 30 minutes, then 6 hours");

var clock=new FakeTimeProvider(t0);var pause=new GraphicsPause(clock);var told=new List<bool>();
pause.Changed+=()=>throw new Exception("a listener failed");
pause.Changed+=()=>told.Add(pause.Paused);
for(int i=0;i<58;i++){pause.Report(Bad);clock.Advance(TimeSpan.FromSeconds(1));}
Check(told.SequenceEqual([true]),"58 errors are announced once, even when a listener fails");
clock.Advance(TimeSpan.FromSeconds(290));Check(pause.Paused && told.Count==1,"the pause lasts until 5 quiet minutes have passed");
clock.Advance(TimeSpan.FromSeconds(12));Check(!pause.Paused && told.SequenceEqual([true,false]),"its end is announced once");
clock.Advance(TimeSpan.FromHours(5));Check(told.Count==2,"nothing runs afterwards");
var restarted=new GraphicsPause(clock);restarted.Report([(clock.GetUtcNow().AddMinutes(-3),Bad),(clock.GetUtcNow().AddMinutes(-1),Down)]);
Check(restarted.Paused && restarted.Until==clock.GetUtcNow().AddMinutes(29),"after a crash and restart Godview begins paused");
restarted=new(clock);restarted.Report([(clock.GetUtcNow().AddDays(-2),Bad)]);Check(!restarted.Paused,"problems older than a day are forgotten");
Check(GraphicsPause.Lighter("27B",_=>true)=="4B" && GraphicsPause.Lighter("27B",m=>m=="2B")=="2B" && GraphicsPause.Lighter("27B",_=>false)=="27B" &&
    GraphicsPause.Lighter("2B",_=>true)=="2B" && GraphicsPause.Lighter("Qwen4-CPU",_=>true)=="Qwen4-CPU","a large model is replaced by an installed small one during a pause");
Check(GraphicsPause.Crowded(2559) && !GraphicsPause.Crowded(2560) && !GraphicsPause.Crowded(null),"nothing goes on a card with under 2.5 GB free");

// The orb.
{
    var posts=new Queue<Action>();int joined=0;var gate=new RenderGate(posts.Enqueue,()=>joined++,()=>joined--);
    gate.Show(true);gate.Pause(true);gate.Wake();while(posts.TryDequeue(out var run))run();
    Check(joined==0,"the orb draws nothing during a pause, even when touched");
    gate.Pause(false);Check(joined==1,"it draws again afterwards");
    gate.Pause(true);gate.Show(false);gate.Pause(false);Check(joined==0,"a hidden orb stays off");
}

// One load at a time.
string dir=Engine.Dir=Directory.CreateTempSubdirectory("graphics-recovery-").FullName;
string gatePath=Path.Combine(dir,"turn");
{
    var first=await GraphicsTurn.Take(default,null,gatePath);
    var second=GraphicsTurn.Take(default,null,gatePath);
    await Task.Delay(250);Check(!second.IsCompleted,"a second load waits");
    first.Dispose();first.Dispose();(await second).Dispose();Check(true,"it starts when the first ends");
    using var other=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,["hold",gatePath]){RedirectStandardOutput=true})!;
    other.StandardOutput.ReadLine();
    var told2="";try{await GraphicsTurn.Take(default,TimeSpan.FromMilliseconds(400),gatePath);}catch(IOException e){told2=e.Message;}
    Check(told2.Contains("still loading"),"another copy of Godview is waited for, and the wait ends with a plain message");
    var third=GraphicsTurn.Take(default,null,gatePath);other.Kill();(await third).Dispose();Check(true,"a copy that crashes gives up its turn");
    using var stop=new CancellationTokenSource();using(await GraphicsTurn.Take(default,null,gatePath)){
        var waiting=GraphicsTurn.Take(stop.Token,null,gatePath);stop.Cancel();
        bool canceled=false;try{await waiting;}catch(OperationCanceledException){canceled=true;}Check(canceled,"a cancelled request stops waiting");
    }
    (await GraphicsTurn.Take(default,TimeSpan.FromSeconds(1),gatePath)).Dispose();
}

// The real Brain.cs with a stand-in engine.
Environment.SetEnvironmentVariable("STAND_DIR",dir);ModelStore.EngineRuntimeDirectory=dir;
// On Windows a program finds its own files beside it, also through a link, so they come along.
if(OperatingSystem.IsWindows()){
    foreach(string file in Directory.GetFiles(AppContext.BaseDirectory))File.Copy(file,Path.Combine(dir,Path.GetFileName(file)));
    File.Copy(Environment.ProcessPath!,Path.Combine(dir,"llama-server.exe"));
}else File.CreateSymbolicLink(Path.Combine(dir,"llama-server.exe"),Environment.ProcessPath!);
Brain.ReturnAfterMs=Brain.RestAfterMs=300;
Engine.Behave("ok");
Brain.Clock=GraphicsGuard.Clock;Brain.LongestRest=TimeSpan.Zero;
long asleep=0;EngineRest.AsleepMs=()=>Interlocked.Read(ref asleep);
using var brain=new Brain{Model="4B"};
async Task<string> Ask(){try{return await brain.Ask("Hi",null,_=>{},default).WaitAsync(TimeSpan.FromSeconds(20));}catch(Exception e)when(e is not TimeoutException){return e.GetType().Name+": "+e.Message;}}
string Last()=>Engine.Started[^1];
int Loads()=>Engine.Started.Count(l=>l!="scan");
Check(await Ask()=="Hello." && Last()=="4B Vulkan0 full []","normally the model uses the card");
Engine.Behave("refuse");Check((await Ask()).Contains("HTTP 400") && !GraphicsGuard.Paused && Loads()==1,"a refused request is not a graphics problem");
foreach(string how in new[]{"compute error","late compute error","die"}){
    Engine.Behave(how+", then ok");int before=Loads(),asked=Engine.Asked;
    // A word that is already out can't be taken back, so that answer ends and the next one comes from the processor.
    bool late=how.StartsWith("late");var said=await Ask();
    Check((late?said.EndsWith("I had to stop that answer.") && Engine.Asked==asked+1 && await Ask()=="Hello.":said=="Hello.") && GraphicsGuard.Paused,how+": it pauses, and "+(late?"says why the answer ends":"the same question is answered"));
    Check(Loads()==before+1 && Engine.Asked==asked+2 && Last()=="4B none other [,]",how+": by the processor, once, without touching the card");
    await Ask();await Ask();Check(Loads()==before+1,how+": and it stays loaded");
    GraphicsGuard.Clock.Advance(TimeSpan.FromHours(7));await Task.Delay(400);
    Check(await Ask()=="Hello." && Last()=="4B Vulkan0 full []",how+": it returns to the card after the pause");
    GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));
}
{
    Engine.Behave("hang");var stuck=Ask();await Task.Delay(500);
    var clock2=Stopwatch.StartNew();Engine.Behave("ok");GraphicsGuard.Pause.Report(Bad);
    Check(await stuck=="Hello." && Last().Contains(" none "),$"a driver error during an answer stops the engine, and the processor answers after {clock2.ElapsedMilliseconds} ms");
    GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));await Task.Delay(400);await Ask();
    Engine.Behave("stall");stuck=Ask();await Task.Delay(700);int asked=Engine.Asked;GraphicsGuard.Pause.Report(Bad);
    Check((await stuck).EndsWith("I had to stop that answer.") && Engine.Asked==asked,"with words already out, it says why it stopped and doesn't begin again");
    GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));await Task.Delay(400);Engine.Behave("ok");await Ask();
    using(var stop=new CancellationTokenSource()){
        Engine.Behave("hang");var mine=brain.Ask("Hi",null,_=>{},stop.Token);await Task.Delay(500);asked=Engine.Asked;stop.Cancel();GraphicsGuard.Pause.Report(Bad);
        bool ended=false;try{await mine;}catch(OperationCanceledException){ended=true;}await Task.Delay(300);
        Check(ended && Engine.Asked==asked,"a request that was stopped is not asked again");
    }
    Engine.Behave("ok");int before=Engine.Started.Length;brain.Model="27B";
    Check(await brain.Ask("Hi",null,_=>{},default)=="Hello." && Last()=="4B none other [,]" && !Engine.Started[before..].Contains("scan"),"27B is replaced by 4B on the processor, and the card is not even listed");
    brain.Model="4B";GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));await Task.Delay(400);
}
{
    Engine.Behave("fail to load");brain.Release();int cards=Engine.Started.Count(l=>l.Contains("Vulkan0"));
    await Ask();Check(Engine.Started.Count(l=>l.Contains("Vulkan0"))==cards+1 && Last().Contains(" none "),"a load that fails on the card is not tried there again");
    var tries=new List<string>();for(int i=0;i<5;i++){await Ask();tries.Add(Last());}
    Check(tries.All(l=>l.Contains(" none ")),"five more requests never touch the card");
    Engine.Behave("ok");GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));Check(await Ask()=="Hello." && Last().Contains("Vulkan0"),"it recovers by itself");
}
{
    await Task.Delay(400);Engine.Behave("resting");int before=Loads();
    await Ask();Check(Loads()==before,"a resting model with room is left to wake by itself");
    await Task.Delay(400);AdapterBudget.Free=5000;await Ask();
    Check(Loads()==before+1 && Last()=="4B Vulkan0 other []","a resting model that no longer fits is placed again with room to spare");
    AdapterBudget.Free=2000;brain.Release();Engine.Behave("ok");await Ask();
    Check(Last()=="4B none other [,]" && brain.Backend.Contains("nearly full"),"a nearly full card is left alone");
    AdapterBudget.Free=16000;
}
{
    brain.Release();
    for(int i=0;i<6;i++){brain.Model=i%2==0?"27B":"4B";_=Ask();await Task.Delay(i*60);brain.Release();}
    brain.Model="4B";Check(await Ask()=="Hello." && !Engine.Started.Contains("OVERLAP"),"rapid model changes never leave two engines running");
}
// Nothing that is stuck may keep Godview from answering.
{
    brain.Model="4B";GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));await Task.Delay(400);Engine.Behave("ok");await Ask();
    Check(Last().Contains("Vulkan0"),"the card is in use again");
    Brain.CloseMs=500;ModelRetirement.Stuck=true;brain.Release();ModelRetirement.Stuck=false;
    var watch=Stopwatch.StartNew();
    Check(await Ask()=="Hello." && Last()=="4B none other [,]" && GraphicsGuard.Paused && watch.ElapsedMilliseconds<5000,$"an engine that can't be closed: the answer comes from the processor in {watch.ElapsedMilliseconds} ms");
    using var holder=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,["hold",GraphicsTurn.Shared]){RedirectStandardOutput=true})!;
    holder.StandardOutput.ReadLine();
    brain.Release();watch.Restart();Check(await Ask()=="Hello." && watch.ElapsedMilliseconds<3000,"during a pause another copy's turn isn't waited for");
    Brain.OthersMs=700;brain.Release();GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));await Task.Delay(400);watch.Restart();
    Check(await Ask()=="Hello." && Last()=="4B none other [,]" && !GraphicsGuard.Paused && watch.ElapsedMilliseconds<5000,"a copy that never finishes: 4B answers on the processor");
    await Task.Delay(400);int before=Loads();watch.Restart();await Ask();
    Check(Loads()==before && watch.ElapsedMilliseconds<600,"and the next request doesn't wait for that copy again");
    brain.Release();using(var stop=new CancellationTokenSource(200)){watch.Restart();bool canceled=false;
        try{await brain.Ask("Hi",null,_=>{},stop.Token);}catch(OperationCanceledException){canceled=true;}
        Check(canceled && watch.ElapsedMilliseconds<600,$"stop while waiting for a turn takes {watch.ElapsedMilliseconds-200} ms");}
    brain.Model="27B";Check((await Ask()).Contains("still loading"),"27B says that the card is busy");
    holder.Kill();holder.WaitForExit();brain.Model="4B";Brain.BusyMs=0;brain.Release();
    Check(await Ask()=="Hello." && Last().Contains("Vulkan0"),"the card is used again when that copy is gone");
    int closings=CardWatch.Closings;brain.Release();Check(CardWatch.Closings==closings+1,"the watch of the card ends with the engine");
}
{
    // Each kind of request keeps its own slot, so its instructions are read once.
    async Task<string> Slots(string model){
        brain.Model=model;string used="";
        foreach(var ask in new Func<Task>[]{()=>brain.Ask("Hi",null,_=>{},default),()=>brain.Plan("Plan.","Hi",null,default),()=>brain.Route("Route.","Hi",default),()=>brain.RouteWindows("Windows.","Hi",default)}){
            await ask();used+=File.ReadAllText(Path.Combine(dir,"slot"));}
        return File.ReadAllText(Path.Combine(dir,"slots"))+": "+used;
    }
    // Between two steps the engine keeps the rules of the steps and the picture. A question about the end may not push them out.
    async Task<string> End(string model){brain.Model=model;await brain.Plan("Plan.","Hi",null,default);string step=Slot();await brain.PlanCheck("Is it finished?","Hi",default,"Hi");return step+Slot();
        string Slot()=>File.ReadAllText(Path.Combine(dir,"slot"));}
    Check(await End("4B")=="04","is it finished: asked beside the steps, not in their slot");
    Engine.Behave("cut off");string half="";try{half=await brain.PlanCheck("Is it finished?","Hi",default,"Hi");}catch(Exception e){half=e.GetType().Name;}Engine.Behave("ok");
    Check(half=="IncompleteReplyException","half an answer never counts as finished, "+half);
    // The same list with the same wish has the same answer, for example when a page is looked at a second time for one request.
    async Task<int> Asks(string wish,string list){int was=Engine.Asked;Check(await SmallIcon.AskOnce(brain,wish,null,"",4,default,list)=="Hello.","a pick is answered");return Engine.Asked-was;}
    Check(await Asks("open the log","1. Log")==1 && await Asks("open the log","1. Log")==0,"the same list and wish go to the model once");
    Check(await Asks("open the log","1. Log\n2. Logs")==1 && await Asks("open the logs","1. Log")==1,"another list or another wish is another question");
    SmallIcon.Forget();
    Check(await Slots("4B")=="5: 1023","chat, planner and both routers have a slot each");
    string two=await Slots("27B");Check(two=="2: 1000","27B keeps its two slots, "+two);
}
// Another program, such as a game, needs the card.
{
    var time=new FakeTimeProvider(t0);var room=new CardRoom(time);
    void Later(double seconds)=>time.Advance(TimeSpan.FromSeconds(seconds));
    const long FourB=3L<<30;
    room.Placed(FourB,6500);room.Look(1200);Later(10);
    Check(Enumerable.Range(0,20).All(_=>{Later(2);return room.Look(1100)==CardNeed.None;}),"little room since the start is the model's own doing");
    room.Placed(FourB,7000);room.Look(5000);Later(3);room.Look(3000);Later(3);room.Look(1200);Later(10);
    Check(room.Look(1200)==CardNeed.None && room.Look(1100)==CardNeed.None,"what the model takes while it loads is its own doing");
    room.Placed(FourB,16000);room.Look(1300);Later(10);room.Look(5000);
    Check(room.Look(1400)==CardNeed.None && room.Look(1400)==CardNeed.Soon,"a resting model gives memory back, and what falls after that is somebody else's");
    room.Placed(FourB,16000);room.Look(9000);Later(10);
    Check(room.Look(1400)==CardNeed.None && room.Look(6000)==CardNeed.None && room.Look(1400)==CardNeed.None,"one low reading is not enough");
    Check(room.Look(1400)==CardNeed.Soon,"two in a row are");
    Check(room.Look(600)==CardNeed.Now,"a nearly full card doesn't wait for a second one");
    Check(room.Look(null)==CardNeed.None && room.Look(1400)==CardNeed.None,"an unreadable counter moves nothing");
    Check(!room.Return(16000),"there is nothing to return from");
    room.Leave();Check(room.Aside && room.Look(100)==CardNeed.None,"standing aside, it asks for nothing more");
    bool After(double seconds,int? free){bool back=false;for(double t=0;t<seconds && !back;t+=2){Later(2);back=room.Return(free);}return back;}
    Check(!After(600,6100),"it needs room for the model and its reserve");
    Check(!After(50,8000) && !After(2,5000) && !After(50,8000) && After(14,8000) && !room.Aside,"and that for a whole minute without a break");
    room.Placed(FourB,16000);room.Leave();
    Check(!After(290,9000) && After(20,9000),"pushed out again soon, it waits at least 5 minutes");
    room.Placed(FourB,16000);room.Leave();Check(!After(1190,9000) && After(20,9000),"then 20");
    Later(3600);room.Placed(FourB,16000);room.Leave();Check(After(64,9000),"after a calm hour it starts from the beginning");
    // 27B takes most of a 16 GB card. The desktop uses 1,400 MiB of it.
    const long TwentySevenB=13421L<<20;const int Empty=16376-1400;
    Later(3600);room.Placed(TwentySevenB,Empty);room.Look(Empty-13421);Later(10);
    Check(room.Look(1100)==CardNeed.None && room.Look(1100)==CardNeed.Soon,"beside a large model a game is noticed too");
    room.Leave();Check(!After(1200,1100+13421),"with the game still there, a large model stays away");
    Check(After(64,Empty-100),"when the game is closed, a large model comes back");
    Later(3600);room.Placed(TwentySevenB,null);room.Leave();Check(!After(600,Empty),"without that number it needs its whole reserve");
    // A game that starts while the model still settles in.
    room=new(time);room.Placed(FourB,16000);room.Look(10500);Later(2);room.Look(6000);Later(2);room.Look(1200);
    Check(room.Look(1200)==CardNeed.Soon,"a game that starts right after the model is not taken for the model");
    // A game that loads is seen before the card is full.
    int at=0;
    CardNeed Load(int from,int pace,int to){room.Placed(FourB,16000);room.Look(from);Later(10);room.Look(from);int free=from;while(free>to){Later(.5);free=Math.Max(to,free-pace/2);var need=room.Look(free);if(need!=CardNeed.None){at=free;return need;}}for(int i=0;i<5;i++){Later(2);if(room.Look(to)!=CardNeed.None)return CardNeed.Soon;}return CardNeed.None;}
    Check(Load(10500,1500,0)!=CardNeed.None && at>2500,$"a game that takes 1.5 GB each second is seen with more than 2.5 GB left, {at}");
    Check(Load(10500,300,0)!=CardNeed.None && at is >1000 and <2000,$"a slower one is seen later, {at}");
    Check(Load(10500,1500,8000)==CardNeed.None && Load(10500,60,3000)==CardNeed.None,"a program that takes a little, or slowly, moves nothing");
    room.Placed(FourB,16000);room.Look(10500);Later(10);room.Look(10500);Later(2);
    Check(room.Look(4000)==CardNeed.None && !Enumerable.Range(0,9).Any(_=>{Later(2);return room.Look(4000)!=CardNeed.None;}),"one jump that leaves room moves nothing");
    // The program that took the card has ended.
    bool Back(double seconds,int free,bool? over){bool back=false;for(double t=0;t<seconds && !back;t+=2){Later(2);back=room.Return(free,over);}return back;}
    Later(3600);room.Placed(FourB,16000);room.Leave();Check(!Back(20,3000,true) && Back(8,15000,true),"when the game has ended and there is room, the model is back within seconds");
    room.Placed(FourB,16000);room.Leave();Check(!Back(58,15900,false) && Back(8,15900,false),"a game that still runs, but let go of the card, gets a whole minute");
    room.Placed(FourB,16000);room.Leave();Check(!Back(290,15900,false) && Back(20,15900,false),"and more the second time");
    Later(3600);room.Placed(FourB,16000);room.Leave();Check(!Back(12,15900,null) && Back(8,15900,null),"as empty as before, it doesn't wait a minute");
    // Which program it was.
    const string card="luid_0x00000000_0x0000ABCD";const long M=1<<20;
    var was=CardTaker.Sum([("pid_10_"+card+"_phys_0",500*M),("pid_20_"+card+"_phys_0",5000*M)],card);
    var now=CardTaker.Sum([("pid_10_"+card+"_phys_0",600*M),("pid_20_"+card+"_phys_0",9000*M),("pid_30_"+card+"_phys_0",4000*M),("pid_30_luid_0x00000000_0x00001111_phys_0",900*M),("odd",M)],card);
    Check(now.Count==3 && now[30]==4000*M && CardTaker.Most(was,now,id=>id==20)==30,"the one that grew most took it, Godview's own engine doesn't count");
    now[10]=4000*M;Check(CardTaker.Most(was,now,id=>id==20)==0 && CardTaker.Most(was,[],_=>false)==0,"two that share it, or none, is nobody");
    Check(!CardTaker.Ended(0) && !CardTaker.Ended(Environment.ProcessId) && CardTaker.Ended(int.MaxValue-7),"a program that is gone is seen as gone");
    Later(3600);room.Placed(FourB,6000);room.Leave();Check(!After(300,5600) && After(64,5800),"on a card that was half full before, a small model wants no more than there was");
}
{
    void Game(int? free){CardWatch.Look(free);}
    void Wait(double seconds)=>GraphicsGuard.Clock.Advance(TimeSpan.FromSeconds(seconds));
    async Task Settled(Func<bool> done,string name){for(int i=0;i<100 && !done();i++)await Task.Delay(50);Check(done(),name);}
    async Task Home(){for(int i=0;i<700 && CardWatch.Aside;i++){Wait(2);Game(12000);}Check(!CardWatch.Aside,"the card has room again");await Task.Delay(300);if(!brain.Ready)await Ask();await Settled(()=>Last().Contains("Vulkan0") && brain.Ready,"and the model is back on it");Wait(3600);}
    GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));AdapterBudget.Free=16000;Engine.Behave("ok");brain.Release();brain.Model="4B";
    int said=0;brain.SteppedAside+=()=>said++;bool talking=false,open=false;brain.Hearing=()=>talking;brain.Listening=()=>open;
    await Ask();Game(9000);Wait(10);Check(Last().Contains("Vulkan0"),"before the game, the model is on the card");
    int before=Loads();Game(1200);Game(1200);
    await Settled(()=>!brain.Ready && CardWatch.Aside,"the game gets the card within a moment");
    Check(said==1 && Loads()==before,"it is said once, and nothing is loaded that nobody waits for");
    Check(await Ask()=="Hello." && Last()=="4B none other [,]" && brain.Backend.Contains("Another program"),"the next answer comes from the processor");
    for(int i=0;i<5;i++)await Ask();Check(Loads()==before+1,"and it stays there");
    brain.Model="27B";Check(await Ask()=="Hello." && Last().StartsWith("4B none"),"a large model is not loaded beside a game");brain.Model="4B";
    await Home();
    open=true;Game(9000);Wait(10);Game(9000);Game(1200);Game(1200);await Settled(()=>CardWatch.Aside && Last().Contains(" none ") && brain.Ready,"a second game gets the card too");await Task.Delay(300);
    CardWatch.Over=true;for(int i=0;i<4 && CardWatch.Aside;i++){Wait(2);Game(15000);}CardWatch.Over=null;
    await Settled(()=>!CardWatch.Aside && Last().Contains("Vulkan0") && brain.Ready,"when it ends, the model is back and loaded within seconds");Wait(3600);open=false;
    // The microphone is on and someone is speaking.
    open=talking=true;Game(9000);Wait(10);Game(9000);Game(1200);Game(1200);await Task.Delay(400);
    Check(brain.Ready && Last().Contains("Vulkan0"),"it doesn't move while the person speaks");
    talking=false;await Settled(()=>Last().Contains(" none ") && brain.Ready,"it moves right after, and is ready before the next question");
    open=false;await Home();
    // It waits politely for the person, and then the card gets full.
    int polite=Brain.HurriedMs;Brain.HurriedMs=200;talking=true;Game(9000);Wait(10);Game(9000);Game(1200);Game(1200);await Task.Delay(300);
    Check(brain.Ready && Last().Contains("Vulkan0"),"it waits while the person speaks");
    var hurry=Stopwatch.StartNew();Game(300);await Settled(()=>CardWatch.Aside,$"a card that gets full meanwhile makes it hurry");
    Check(hurry.ElapsedMilliseconds<1500,"within its short limit");Brain.HurriedMs=polite;talking=false;await Settled(()=>said>=3,"and it is said");await Home();
    // In the middle of an answer.
    Game(9000);Wait(10);Game(9000);Engine.Behave("slow");var running=Ask();await Task.Delay(300);Game(1200);Game(1200);
    Check(await running=="Hello." && Last().Contains("Vulkan0"),"an answer is finished first");
    await Settled(()=>!brain.Ready,"then the model leaves");Engine.Behave("ok");await Home();
    Brain.HurriedMs=200;Game(9000);Wait(10);Game(9000);Engine.Behave("hang");running=Ask();await Task.Delay(300);Game(100);
    await Task.Delay(150);Engine.Behave("ok");
    Check(await running=="Hello." && Last().Contains(" none ") && !GraphicsGuard.Paused,"a nearly full card can't wait: the same question is answered on the processor");
    await Home();
    Game(9000);Wait(10);Game(9000);Engine.Behave("stall");running=Ask();await Task.Delay(500);Game(100);
    Check((await running).Contains("had to stop that answer") && !GraphicsGuard.Paused,"with words already out, it says why it stopped");
    Engine.Behave("ok");await Ask();await Home();
    GraphicsGuard.Pause.Report(Bad);await Ask();Game(100);await Task.Delay(300);
    Check(Last().Contains(" none ") && brain.Ready,"during a driver pause a full card changes nothing");
    Check(!Engine.Started.Contains("OVERLAP"),"there was never a second engine");
}
// The model fails on the processor too. That is not the card's fault.
{
    void Wait(double seconds)=>GraphicsGuard.Clock.Advance(TimeSpan.FromSeconds(seconds));
    GraphicsGuard.Clock.Advance(TimeSpan.FromHours(25));GraphicsGuard.Pause.Report(Bad);
    for(int i=0;i<80;i++){GraphicsGuard.Pause.Report(Bad);} // A long pause, so everything here is on the processor.
    Engine.Behave("ok");brain.Release();Check(await Ask()=="Hello." && Last().Contains(" none "),"the processor answers during the pause");
    Engine.Behave("die");int before=Loads();var tries=new List<string>();for(int i=0;i<3;i++)tries.Add(await Ask());
    Check(tries[1].Contains("keeps failing") && !tries[0].Contains("keeps failing") && Loads()==before+2,"a failed question is tried once more by itself, and the third failure in a row gives the model a rest, "+(Loads()-before)+" "+string.Join(" | ",tries));
    before=Loads();var watch=Stopwatch.StartNew();
    Check((await Ask()).Contains("Simple commands still work") && Loads()==before && watch.ElapsedMilliseconds<100,"during the rest it says so at once and loads nothing");
    Engine.Behave("ok");brain.Listening=()=>true;Wait(21);for(int i=0;i<60 && !brain.Ready;i++)await Task.Delay(50);
    Check(brain.Ready && Loads()==before+1,"with the microphone on it is back before the next question");
    Check(await Ask()=="Hello.","and answers");brain.Listening=()=>false;
    GraphicsGuard.Pause.Report(Bad);Brain.Patience=TimeSpan.FromMilliseconds(400);Engine.Behave("hang");before=Loads();
    var said=await Ask();Check(said.Contains("didn’t answer in time") && !brain.Ready,"an engine that says nothing is closed at its time limit");
    Engine.Behave("ok");Brain.Patience=null;Check(await Ask()=="Hello." && Loads()==before+1,"and the next question gets a new one");
    Engine.Behave("die");before=Loads();brain.Release();var second=Ask();for(int i=0;i<200 && Loads()==before;i++)await Task.Delay(5);Engine.Behave("ok");
    Check(await second=="Hello.","an engine that stops once is started again, and the same question is answered");
    Engine.Behave("refuse");for(int i=0;i<5;i++)await Ask();Check(!brain.Health.Resting,"refused requests never count");
    Engine.Behave("ok");Engine.Behave("die");brain.Release();for(int i=0;i<3;i++)await Ask();Check(brain.Health.Resting,"a new row of failures rests again");
    Wait(30);Check((await Ask()).Contains("keeps failing")==true,"longer than the first time");Wait(40);Engine.Behave("ok");
    Check(await Ask()=="Hello.","and then it works again");
}
{
    var time=new FakeTimeProvider(t0);var part=new PartHealth(time,3,10,60,600);
    void Later(double seconds)=>time.Advance(TimeSpan.FromSeconds(seconds));
    double Rests(){double s=0;while(part.Resting){Later(1);s++;}return s;}
    Check(!part.Failed() && !part.Failed() && part.Failed() && part.Resting && !part.Failed(),"a rest begins once, at the third failure");
    Check(Rests()==10,"first 10 seconds");Check(part.Failed() && Rests()==60 && part.Failed() && Rests()==600 && part.Failed() && Rests()==600,"then one failure is enough, and each rest is longer up to the last");
    part.Worked();Check(!part.Failed() && !part.Failed() && part.Failed() && Rests()==600,"one good answer doesn't shorten the next rest");
    part.Worked();Later(601);part.Worked();part.Failed();part.Failed();Check(part.Failed() && Rests()==10,"ten good minutes do");
    part.Worked();part.Failed();part.Failed();Later(3600);Check(!part.Failed(),"failures an hour apart don't add up");
    part.Failed();part.Failed();part.Worked();Rests();Check(part.Failed(),"an old success that arrives during the rest changes nothing");
    var slow=new PartHealth(time,3,900);slow.Failed();slow.Failed();slow.Failed();Later(901);Check(slow.Failed(),"one failure is enough after a long rest too");
}
// Ready before the next question, and no question is lost.
{
    void Wait(double seconds)=>GraphicsGuard.Clock.Advance(TimeSpan.FromSeconds(seconds));
    async Task<bool> Soon(Func<bool> ok){for(int i=0;i<100 && !ok();i++)await Task.Delay(50);return ok();}
    async Task Card(){Engine.Behave("ok");brain.Listening=()=>false;brain.Release();Wait(25*3600);await Ask();if(!Last().Contains("Vulkan0"))throw new Exception("not on the card: "+Last());}
    await Card();
    int checks=ModelSafety.Checks;for(int i=0;i<3;i++){brain.Release();await Ask();}
    Check(ModelSafety.Checks==checks,"the same model file is not read again when the engine starts again");
    await CheckedModels.Forget();brain.Release();await Ask();Check(ModelSafety.Checks==checks+1,"after a new installation it is");
    File.WriteAllText(Path.Combine(dir,"other"),"");CheckedModels.Paths=s=>[Path.Combine(dir,"other")];brain.Release();await Ask();
    Check(ModelSafety.Checks==checks+2,"and when another file has its place");CheckedModels.Paths=s=>[Path.Combine(dir,s)];brain.Release();await Ask();

    // Several waiting for one check, one gives up, and the files close with their last owner.
    await CheckedModels.Forget();ModelSafety.CheckMs=300;checks=ModelSafety.Checks;
    using(var early=new CancellationTokenSource(80)){
        var gone=CheckedModels.Take("2B",early.Token);var stays=CheckedModels.Take("2B",default);
        bool left=false;try{await gone;}catch(OperationCanceledException){left=true;}
        using var files=await stays;Check(left && files!=null && ModelSafety.Checks==checks+1,"two that wait share one check, and one of them can leave");
        await CheckedModels.Forget();Check(files!.TotalBytes>0,"forgotten files stay open for the engine that uses them");
        using var again=await CheckedModels.Take("2B",default);Check(ModelSafety.Checks==checks+2,"and the next one checks again");
    }
    using(var only=new CancellationTokenSource(80)){try{await CheckedModels.Take("8B",only.Token);}catch(OperationCanceledException){}}
    await Task.Delay(400);checks=ModelSafety.Checks;(await CheckedModels.Take("8B",default))?.Dispose();Check(ModelSafety.Checks==checks+1,"a check that nobody waits for any more ends");
    ModelSafety.CheckMs=0;await CheckedModels.Forget();checks=ModelSafety.Checks;await brain.CheckAhead();brain.Release();await Ask();
    Check(ModelSafety.Checks==checks+1,"checked ahead, the first question doesn't wait for it");

    // The rules of the next requests.
    brain.Rules=()=>[(EngineSlots.Router,new string('r',1000)),(EngineSlots.WindowsRouter,new string('w',700))];
    brain.Release();int asked=Engine.Asked;await brain.Prepare();Check(await Soon(()=>Engine.Asked==asked+3),"after a start the engine reads its three sets of rules ahead, "+(Engine.Asked-asked));
    asked=Engine.Asked;await Ask();await Task.Delay(1900);Check(Engine.Asked==asked+1,"and not again after a question");
    GraphicsGuard.Pause.Report(Bad);asked=Engine.Asked;await brain.Prepare();await Task.Delay(400);
    Check(Last().Contains(" none ") && Engine.Asked==asked,"on the processor it does that only while the microphone is on");
    brain.Listening=()=>true;brain.Release();await brain.Prepare();await Soon(()=>Engine.Asked>=asked+7);await Task.Delay(300);
    Check(Engine.Asked-asked ==7,"and in small pieces, "+(Engine.Asked-asked));
    Engine.Behave("slow");brain.Release();asked=Engine.Asked;await brain.Prepare();await Soon(()=>Engine.Asked==asked+1);Engine.Behave("ok");
    Check(await Ask()=="Hello." && Engine.Asked==asked+2,"a question waits for one piece at most, "+(Engine.Asked-asked));
    Check(await Soon(()=>Engine.Asked>=asked+9),"and the rest is read when nobody asks any more");
    brain.Rules=null;

    // The engine ends while nobody asks.
    int before=Loads();Engine.End();Check(await Soon(()=>brain.Ready && Loads()==before+1),"with the microphone on, a lost engine is back before the next question");
    Check(await Ask()=="Hello." && Loads()==before+1,"which gets its answer at once");
    brain.Listening=()=>false;before=Loads();Engine.End();await Task.Delay(500);Check(Loads()==before && !brain.Ready,"without the microphone nothing starts by itself");
    await Card();brain.Listening=()=>true;before=Loads();Engine.End();
    Check(await Soon(()=>brain.Ready && Loads()==before+1) && GraphicsGuard.Paused && Last().Contains(" none "),"lost on the card, it comes back on the processor");
    await Card();brain.Listening=()=>true;before=Loads();GraphicsGuard.Pause.Report(Bad);
    Check(await Soon(()=>brain.Ready && Loads()==before+1) && Last().Contains(" none "),"after a driver fault too");

    // The engine is closed in the very moment in which it ends. Whoever closes it has Godview's lock and needs the process,
    // and the notice of the end has the process. If that waited for the lock, both would wait forever, and the window too.
    await Card();var ours=typeof(Brain).GetField("lifecycle",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(brain)!;
    var closing=new Thread(()=>{lock(ours){Engine.End();Thread.Sleep(500);brain.Release();}}){IsBackground=true};closing.Start();
    if(!closing.Join(8000)){Console.WriteLine("FAIL closing an engine that ends at that moment waits forever");Environment.Exit(1);}
    Check(await Ask()=="Hello.","an engine that ends while it is being closed holds nothing up");

    // The PC slept.
    await Card();Brain.Patience=TimeSpan.FromMilliseconds(400);Engine.Behave("hang");var question=Ask();await Task.Delay(150);Interlocked.Add(ref asleep,3_600_000);Engine.Behave("ok");
    Check(await question=="Hello." && !brain.Health.Resting && !GraphicsGuard.Paused,"a question during which the PC slept is answered afterwards, and the card isn't blamed");
    Engine.Behave("stall");question=Ask();await Task.Delay(150);Interlocked.Add(ref asleep,3_600_000);var cut=await question;Engine.Behave("ok");
    Check(cut.Contains("PC went to sleep"),"with words already out, it says why it stopped: "+cut);Brain.Patience=null;
    await Card();before=Loads();brain.Listening=()=>true;asked=Engine.Asked;await brain.Woke();Check(Loads()==before && Engine.Asked==asked+1,"after waking up, a healthy engine stays");
    Engine.Behave("compute error");await brain.Woke();Engine.Behave("ok");Check(await Soon(()=>brain.Ready && Loads()==before+1) && !GraphicsGuard.Paused,"one that lost its model starts again before the next question");
    brain.Listening=()=>false;before=Loads();brain.Release();await brain.Woke();await Task.Delay(200);Check(Loads()==before,"without the microphone nothing starts");
    brain.Expect();Check(await Soon(()=>brain.Ready),"it starts when somebody begins to speak or type");

    // What decides an action is not carried out in another situation.
    await Card();Engine.Behave("slow");asked=Engine.Asked;var plan=Do(()=>brain.Plan("Rules","Close this",null,default));await Task.Delay(300);Interlocked.Add(ref asleep,3_600_000);
    Check(await plan=="late" && Engine.Asked==asked+1,"a step planned before the PC slept isn't done afterwards, "+plan.Result);
    Brain.Patience=TimeSpan.FromMilliseconds(400);Engine.Behave("hang");asked=Engine.Asked;plan=Do(()=>brain.Route("Rules","Close this",default));await Task.Delay(150);Interlocked.Add(ref asleep,3_600_000);Engine.Behave("ok");
    Check(await plan=="late" && Engine.Asked==asked+1 && !GraphicsGuard.Paused,"a request sorted before the PC slept is asked about, never tried again, "+plan.Result);
    Engine.Behave("hang");plan=Do(()=>brain.Route("Rules","Close this",default));await Task.Delay(150);Interlocked.Add(ref asleep,20_000);Engine.Behave("ok");
    Check(await plan=="Hello.","after a few seconds of sleep it simply goes on, "+plan.Result);Brain.Patience=null;
    async Task<string> Do(Func<Task<string>> what){try{return await what();}catch(LateRequestException e){return e.Why.StartsWith("The PC slept")?"late":"late, another window";}catch(Exception e){return e.GetType().Name;}}

    // A second call for the same request knows its age, also when the first one's error was swallowed.
    var moment=new RequestMoment(()=>Interlocked.Read(ref asleep));brain.AskedAt=()=>moment.At(true,false);
    moment.Begin(1,false);Interlocked.Add(ref asleep,3_600_000);asked=Engine.Asked;
    Check(await Do(()=>brain.Route("Rules","Close this",default))=="late" && Engine.Asked==asked && await Ask()=="Hello.","a new call for an old request asks no model, and a question is still answered");
    moment.Begin(2,false);Check(await Do(()=>brain.Route("Rules","Close this",default))=="Hello.","the next request is fresh");brain.AskedAt=null;

    // Words from before the sleep, and everything that makes them fresh again.
    bool Late(){try{moment.Require();return false;}catch(LateRequestException){return true;}}
    void Sleep(long ms)=>Interlocked.Add(ref asleep,ms);
    moment.Hear(5,true);Sleep(600_000);moment.Hear(5,false);Check(moment.At(false,true)<asleep,"a forecast knows when its words were said");
    moment.Begin(5,true);Check(Late(),"words said before the sleep and read after it are late");
    moment.Renew();Check(!Late(),"after a yes they are not");Sleep(30_000);Check(!Late(),"a short sleep changes nothing");Sleep(40_000);Check(Late() && !moment.Stepped,"sleeps add up");
    moment.Step();Check(moment.Stepped,"a step was done");moment.Begin(6,true);Check(!Late() && !moment.Stepped,"a new request starts clean");
    moment.Hear(7,true);Sleep(600_000);moment.Hear(7,true);moment.Begin(7,true);Check(!Late(),"new first words after a sleep are new");
    moment.Begin(8,false);long? first=moment.At(true,false);moment.End();Sleep(600_000);moment.Begin(8,true,first);Check(Late(),"a later part of a sentence is as old as the sentence");
    moment.Begin(9,false);Sleep(600_000);moment.End();Check(!Late() && moment.At(true,true)==null,"without a request nothing is late");
    moment.Renew();Check(moment.At(true,true)==null,"and a late resume makes none");

    // An engine that can't read ahead isn't asked all day.
    brain.Rules=()=>[(EngineSlots.Router,"r")];await Card();await Task.Delay(300);brain.Release();Engine.Behave("refuse");asked=Engine.Asked;await brain.Prepare();await Task.Delay(300);
    for(int i=0;i<4;i++){await Ask();await Task.Delay(1700);}
    Check(Engine.Asked==asked+6,"two failed readings are enough for one engine, "+(Engine.Asked-asked));Engine.Behave("ok");
    await Card();await Task.Delay(1900);brain.Release();asked=Engine.Asked;Engine.Behave("refuse, then ok");await brain.Prepare();
    Check(await Soon(()=>Engine.Asked==asked+3),"after one failed reading the rules are read again, before anybody asks, "+(Engine.Asked-asked));brain.Rules=null;
    await Card();Brain.AgainMs=300;brain.Listening=()=>true;GraphicsGuard.Pause.Report(Bad);await Soon(()=>brain.Ready);before=Loads();Engine.Behave("fail to load");Engine.End();
    await Soon(()=>Loads()==before+1);Engine.Behave("ok");Check(await Soon(()=>brain.Ready) && Loads()==before+2,"a lost engine that fails to start once is started again, "+(Loads()-before));
    Brain.AgainMs=600;before=Loads();Engine.Behave("fail to load");Engine.End();await Soon(()=>Loads()==before+1);await Task.Delay(300);brain.Release();Engine.Behave("ok");await Task.Delay(1200);
    Check(Loads()==before+1 && !brain.Ready,"but not when it was closed on purpose in between, "+(Loads()-before));Brain.AgainMs=300;
    await Card();

    // A short rest after three failures.
    GraphicsGuard.Pause.Report(Bad);for(int i=0;i<80;i++)GraphicsGuard.Pause.Report(Bad);
    Brain.LongestRest=TimeSpan.FromSeconds(65);Wait(3600);Engine.Behave("ok");GraphicsGuard.Pause.Report(Bad);await Ask();
    int restFor=0;brain.Kept+=seconds=>restFor=seconds;Engine.Behave("die");question=null;
    for(int i=0;i<3 && restFor==0;i++){question=Ask();for(int k=0;k<60 && restFor==0 && !question.IsCompleted;k++)await Task.Delay(50);}
    Check(restFor is >=1 and <=65 && question is {IsCompleted:false},"a question that meets a short rest waits, and is told "+restFor+" seconds");
    Engine.Behave("ok");Wait(restFor+1);var later=await question!;Check(later=="Hello.","and is answered afterwards: "+later);
    // The same with an action, while the person goes on working.
    nint front=1;brain.Front=()=>front;
    foreach(nint now in new nint[]{1,2}){
        front=1;restFor=0;Wait(3600);GraphicsGuard.Pause.Report(Bad);Engine.Behave("ok");await Ask();Engine.Behave("die");
        for(int i=0;i<4 && restFor==0;i++){plan=Do(()=>brain.Route("Rules","Close this",default));for(int k=0;k<60 && restFor==0 && !plan.IsCompleted;k++)await Task.Delay(50);}
        front=now;Engine.Behave("ok");Wait(restFor+1);
        Check(await plan==(now==1?"Hello.":"late, another window"),now==1?"an action waits for a short rest too":"but not when another window is in front by then, "+plan.Result);
    }
}
// The lesson for sorting requests.
{
    brain.Dispose();await Task.Delay(300);Engine.Behave("ok");GraphicsGuard.Clock.Advance(TimeSpan.FromHours(8));
    string file=Path.Combine(dir,SortingLesson.Name);
    const string Off="{\"lora\":[{\"id\":0,\"scale\":0}],",On="{\"lora\":[{\"id\":0,\"scale\":1}],";
    async Task<(string[] Sorted,string[] Others,string Lesson,bool Answered)> Try(bool on,string? content,string how="ok",string model="4B",string saved=""){
        if(content==null)File.Delete(file);else File.WriteAllText(file,content);
        SortingLesson.On=on;SortingLesson.Failed=false;Engine.Behave(how);Engine.Bodies();
        using var own=new Brain{Model=model};Brain.Memories=saved==""?null:(_,_)=>saved;own.Rules=()=>[(EngineSlots.Router,"today's rules")];
        await own.Prepare();await Task.Delay(500);
        var ask=SortingLesson.For("Search Google for cheap flights","","Start - Google Chrome\nVisible controls: Back",["Paint"]);
        Engine.Bodies();await own.Route("Today's rules","Today's prompt\nNewest user utterance: Search Google for cheap flights",ask,default);var sorted=Engine.Bodies();
        await own.Route("Today's rules","Today's prompt",default);await own.Ask("Hello there",null,_=>{},default);
        var got=(sorted,Engine.Bodies(),Engine.Lesson,ask?.Answered==true);own.Dispose();await Task.Delay(300);await CheckedModels.Forget();return got;
    }
    var off=await Try(false,"the lesson");
    Check(off.Lesson=="" && !off.Answered && off.Sorted.Concat(off.Others).All(b=>!b.Contains("lora")) && off.Sorted.Single().Contains("Today's prompt".Replace("'","\\u0027")),"switched off: no lesson, and nothing about it is sent");
    foreach(var (name,content,model) in new[]{("missing",(string?)null,"4B"),("damaged","the lessom","4B"),("for another model","the lesson","8B")}){
        var none=await Try(true,content,model:model);
        Check(none.Lesson=="" && !none.Answered && none.Sorted.Concat(none.Others).All(b=>!b.Contains("lora")) && (model!="4B" || none.Sorted.SequenceEqual(off.Sorted)),"a lesson that is "+name+": the same bytes as without it");
    }
    var with=await Try(true,"the lesson");
    Check(with.Lesson==SortingLesson.Name && with.Answered && with.Sorted.Single().StartsWith(On) && with.Sorted[0].Contains("\"id_slot\":"+SortingLesson.Slot) && with.Sorted[0].Contains("cheap flights") && !with.Sorted[0].Contains("Today") && !with.Sorted[0].Contains("Visible controls"),"with it, the sorting question is asked its way");
    Check(with.Others.Length>=2 && with.Others.All(b=>b.StartsWith(Off)),"and every other question says that it isn't meant, "+with.Others.Length);
    var remembered=await Try(true,"the lesson",saved:"I call Paint my canvas.");
    Check(!remembered.Answered && remembered.Sorted.Single().StartsWith(Off),"what the person had it remember goes today's way");
    int pauses=0;void Counted()=>pauses++;GraphicsGuard.Changed+=Counted;var refused=await Try(true,"the lesson","refuse the lesson");GraphicsGuard.Changed-=Counted;
    Check(refused.Lesson=="" && !refused.Answered && refused.Sorted.SequenceEqual(off.Sorted) && pauses==0 && SortingLesson.Failed,"an engine that won't start with it starts without it, and the graphics card isn't blamed");SortingLesson.Failed=false;
    Check(SortingLesson.For("öffne den Rechner","","x",[])==null && SortingLesson.For("play that again","play lofi","x",[])==null && SortingLesson.For("play lofi beats","open Paint","x",[])!=null,"other languages and follow-ups go today's way");
    SortingLesson.On=false;Brain.Memories=null;
    Check(SortingLesson.Dropped("{\"kind\":\"chat\",\"value\":\"\"}",true) && !SortingLesson.Dropped("{\"kind\":\"chat\",\"value\":\"\"}",false) && !SortingLesson.Dropped("{\"kind\":\"app\",\"value\":\"Paint\"}",true) && SortingLesson.Dropped("",true),"a request it calls talk is asked again, talk is not");
}
await Task.Delay(300);await CheckedModels.Forget();Directory.Delete(dir,true);
Console.WriteLine(passed+" checks passed.");
return 0;
