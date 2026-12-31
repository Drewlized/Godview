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
Brain.Clock=GraphicsGuard.Clock;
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
    brain.Model="4B";string last=await Ask();
    Check(!Engine.Started.Contains("OVERLAP"),"rapid model changes never leave two engines running");
    Check(last=="Hello.","and the last one answers, got "+last);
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
    brain.Release();watch.Restart();Check(await Ask()=="Hello." && watch.ElapsedMilliseconds<20_000,"during a pause another copy's turn isn't waited for");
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
    Check(await Slots("4B")=="5: 1023","chat, planner and both routers have a slot each");
    string two=await Slots("27B");Check(two=="2: 1000","27B keeps its two slots, "+two);
}
// Another program, such as a game, needs the card.
{
    var time=new FakeTimeProvider(t0);var room=new CardRoom(time);
    void Later(double seconds)=>time.Advance(TimeSpan.FromSeconds(seconds));
    const long FourB=3L<<30;
    room.Placed(FourB,16000);room.Look(1200);Later(10);
    Check(Enumerable.Range(0,20).All(_=>{Later(2);return room.Look(1100)==CardNeed.None;}),"little room since the start is the model's own doing");
    room.Placed(FourB,16000);room.Look(9000);Later(3);room.Look(3000);Later(3);room.Look(1200);Later(10);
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
brain.Dispose();await Task.Delay(300);Directory.Delete(dir,true);
Console.WriteLine(passed+" checks passed.");
return 0;
