using System.Text.RegularExpressions;
using DrewOrbit;

int passed=0;var bad=new List<string>();
void Check(bool ok,string name){if(ok)passed++;else bad.Add(name);}
void Is<T>(T got,T want,string name)=>Check(EqualityComparer<T>.Default.Equals(got,want),$"{name}: {got} instead of {want}");

// A stand-in for what Godview can do. The real check is ReadRoutine in RoutineTurn.cs.
string[] apps=["obs","obs studio","discord","spotify","chrome","google chrome","notepad","visual studio code","command and conquer","word","steam"];
Task<StepKind> Known(string step){
    string s=step.ToLowerInvariant();
    string app="(?:my |the )?(?:"+string.Join("|",apps)+")";
    bool yes=Regex.IsMatch(s,"^(?:open|launch|start|close|quit) "+app+"$|^open "+app+" on the (?:left|right) screen$|^(?:put|move) "+app+" (?:on|to) (?:the |my )?(?:left|right|main) (?:screen|monitor)$|^(?:maximize|minimize) "+app+"$|^open (?:youtube|twitch|downloads|bluetooth settings)$"+
        "|^set (?:the )?(?:volume|brightness) to \\d+(?: ?%| percent)?$|^turn (?:on|off) (?:the )?(?:wi-?fi|bluetooth|night light)$|^turn the volume (?:up|down)$|^(?:un)?mute(?: the sound)?$|^(?:play|pause)(?: the)? music$|^do my report job$");
    return Task.FromResult(!yes?StepKind.No:Regex.IsMatch(s,"^(?:close|quit)|report| to (?:8|9)\\d")?StepKind.Asks:StepKind.Yes);
}
string Split(string body)=>string.Join(" | ",RoutineText.Split(body,Known).Result);

// --- Making one
foreach(var (said,name,steps) in new[]{
    ("When I say streaming time, open OBS, Discord and Spotify, put OBS on the left screen, and set the volume to 30.","streaming time","open OBS | open Discord | open Spotify | put OBS on the left screen | set the volume to 30"),
    ("when i say streaming time open obs discord and spotify put obs on the left screen and set the volume to 30","streaming time","open obs | open discord | open spotify | put obs on the left screen | set the volume to 30"),
    ("When I say “movie night”, turn off the wifi and bluetooth, then set the brightness to 40.","movie night","turn off the wifi | turn off bluetooth | set the brightness to 40"),
    ("Whenever I say work mode, I want you to open Chrome and put it on the right screen","work mode","open Chrome | put Chrome on the right screen"),
    ("From now on, when I say focus, please close Discord and mute","focus","close Discord | mute"),
    ("Create a routine called game time that opens Steam and sets the volume to 20","game time","open Steam | set the volume to 20"),
    ("Create a routine called game time: open Steam, and maximize it.","game time","open Steam | maximize Steam"),
    ("make a new routine called game time, open Steam and Discord and close them","game time","open Steam | open Discord | close Steam | close Discord"),
    ("When I say start working, open Word","start working","open Word"),
    ("When I say good morning, open Command and Conquer and set volume to 20","good morning","open Command and Conquer | set the volume to 20"),
    ("if i say quiet time then set the volume to 10 and brightness to 20","quiet time","set the volume to 10 | set brightness to 20"),
    ("When I say code time. Open Visual Studio Code. Open Spotify and play music.","code time","open Visual Studio Code | open Spotify | play music"),
    ("when I say report day, do my report job and open Twitch","report day","do my report job | open Twitch"),
    ("when I say stream on the left open OBS on the left screen","stream on the left","open OBS on the left screen"),
    ("When I say streaming time","streaming time","")}){
    var made=RoutineText.Made(said);
    Is(made?.Name,name,said);Is(made==null?null:Split(made.Value.Body),steps,said);
}
foreach(string said in new[]{"when I say my browser, I mean Chrome","when I say X I mean Y","what happens when I say hello?","when I say stop, stop talking","when I say so, it is so","open OBS and Discord","I said streaming time yesterday","if I say hello, she waves","when I say hello, open Chrome","when I say yes, open Chrome","when I say stop, open Chrome","when I say go, open Chrome","set up my new routine","when I say my password is hunter2, open Chrome"})
    Is(RoutineText.Made(said),null,"not a routine: "+said);

// --- Asking for one
string[] names=["streaming time","work mode","movie night","stream"];
foreach(var (said,want) in new[]{
    ("Streaming time.","Run streaming time"),("streaming time please","Run streaming time"),("start streaming time","Run streaming time"),("it's streaming time","Run streaming time"),("run my streaming time routine","Run streaming time"),("Do work mode","Run work mode"),("Okay, movie night!","Run movie night"),
    ("What routines do I have?","List"),("show my routines","List"),("list my routines","List"),
    ("what does streaming time do?","Show streaming time"),("what's in work mode","Show work mode"),("what happens when I say movie night?","Show movie night"),
    ("change streaming time","Change streaming time"),("edit the streaming time routine","Change streaming time"),("change streaming time to open Chrome","Change streaming time: open Chrome"),
    ("add Chrome to streaming time","Add streaming time: Chrome"),("add open Chrome to my streaming time routine","Add streaming time: open Chrome"),("remove Discord from streaming time","Take streaming time: Discord"),("take Discord out of streaming time","Take streaming time: Discord"),
    ("delete streaming time","Delete streaming time"),("forget the work mode routine","Delete work mode"),("continue streaming time","GoOn streaming time"),
    // Not about a routine.
    ("is it streaming time yet","None"),("I love streaming time","None"),("streaming time is at eight","None"),("don't start streaming time","None"),("when is movie night","None"),("the streamer said streaming time","None"),("start streaming","None"),("add Bob to the call","None"),("remove the last word","None"),("open Chrome","None"),("change the volume","None"),("yes","None"),("stop","None")}){
    var (ask,name,text)=RoutineText.Read(said,names);
    Is((ask+(name==""?"":" "+name)+(text==""?"":": "+text)),want,"said: "+said);
}
Check(RoutineText.ForgetIt("Forget it.") && RoutineText.ForgetIt("delete that routine") && !RoutineText.ForgetIt("forget about lunch"),"forget it");
Check(RoutineText.LeaveOut("leave it out") && RoutineText.LeaveOut("skip that step") && !RoutineText.LeaveOut("leave Discord open"),"leave it out");

// --- Changing one
string[] five=["open OBS","open Discord","open Spotify","put OBS on the left screen","set the volume to 30"];
string Now(string said,RoutineAsk ask=RoutineAsk.Change){var e=RoutineText.Change(five,said,ask,Known).Result;return e.Why.Length>0?"? "+e.Why:string.Join(" | ",e.Steps);}
Is(Now("also open Chrome"),"open OBS | open Discord | open Spotify | put OBS on the left screen | set the volume to 30 | open Chrome","add");
Is(Now("Chrome",RoutineAsk.Add),"open OBS | open Discord | open Spotify | put OBS on the left screen | set the volume to 30 | open Chrome","only the name of an app");
Is(Now("open Chrome first"),"open Chrome | open OBS | open Discord | open Spotify | put OBS on the left screen | set the volume to 30","at the front");
Is(Now("set the volume to 20 instead"),"open OBS | open Discord | open Spotify | put OBS on the left screen | set the volume to 20","the later wish wins");
Is(Now("make the volume 20"),"open OBS | open Discord | open Spotify | put OBS on the left screen | set the volume to 20","other words for it");
Is(Now("volume to 20"),"open OBS | open Discord | open Spotify | put OBS on the left screen | set the volume to 20","without a verb");
Is(Now("put OBS on the right screen"),"open OBS | open Discord | open Spotify | put OBS on the right screen | set the volume to 30","another screen");
Is(Now("remove Discord"),"open OBS | open Spotify | put OBS on the left screen | set the volume to 30","take one out");
Is(Now("OBS",RoutineAsk.Take),"open Discord | open Spotify | set the volume to 30","with everything that needs it");
Is(Now("remove step 2"),"open OBS | open Spotify | put OBS on the left screen | set the volume to 30","by number");Is(Now("remove the last step"),"open OBS | open Discord | open Spotify | put OBS on the left screen","the last one");
Is(Now("the volume",RoutineAsk.Take),"open OBS | open Discord | open Spotify | put OBS on the left screen","the volume step");
Is(Now("Chrome instead of OBS"),"open Chrome | open Discord | open Spotify | put Chrome on the left screen | set the volume to 30","one app for another, also where it goes");
Is(Now("replace Spotify with Steam"),"open OBS | open Discord | open Steam | put OBS on the left screen | set the volume to 30","replace");
Check(Now("remove the calendar").StartsWith("? I see no step") && Now("remove step 9").StartsWith("? "),"nothing there");
Check(RoutineText.Change(["open OBS"],"remove OBS",RoutineAsk.Change,Known).Result.Why.Contains("no steps"),"the last step stays");

// --- Saving
var job=new ShownJob(Guid.NewGuid(),"streaming time",DateTimeOffset.UtcNow,RoutineText.Steps(five));
Check(JobRules.Valid(job) && RoutineText.Is(job),"can be saved");Is(JobRules.List(job).Split('\n')[3],"4. Put OBS on the left screen","list");
var yours=new ShownStep(JobDo.Yours,"","");
foreach(var (steps,why) in new (List<ShownStep>,string)[]{([..job.Steps,yours],"mixed with shown steps"),(RoutineText.Steps(["x"]),"too short"),(RoutineText.Steps(["type my password hunter2"]),"a password"),(RoutineText.Steps(["open OBS\nclose all"]),"two lines"),([job.Steps[0] with{App="chrome"}],"an app")})Check(!JobRules.Valid(job with{Steps=steps}),"refused: "+why);
{
    string file=Path.Combine(Directory.CreateTempSubdirectory("routines").FullName,"jobs.bin");
    JobStore Store()=>new(file,b=>b.Select(x=>(byte)(x^7)).ToArray(),b=>b.Select(x=>(byte)(x^7)).ToArray());
    var saved=Store().Add("streaming time",job.Steps,DateTimeOffset.UtcNow)!;Check(Store().Find("Streaming Time") is {} back && back.Steps.SequenceEqual(job.Steps),"saved and read again");
    Check(Store().Change(saved,saved with{Steps=RoutineText.Steps(["open OBS"])}) && Store().Find("streaming time")!.Steps.Count==1,"changed");
    Directory.Delete(Path.GetDirectoryName(file)!,true);
}

// --- Running
string Run(string[] steps,Func<string,string> world,out RoutineRun run){
    run=new("streaming time",steps);var did=new List<string>();
    while(run.Next() is int i){did.Add(steps[i]);var (end,why)=RoutineRun.Read(world(steps[i]));run.Ended(i,end,why);}
    return string.Join(" | ",did);
}
Is(Run(five,_=>"Done.",out var all),string.Join(" | ",five),"every step, in order");Is(all.Summary(),"“streaming time” is done, all 5 steps.","the end");
Is(Run(five,s=>s=="open OBS"?"I couldn't find OBS installed on this PC.":"Done.",out var some),"open OBS | open Discord | open Spotify | set the volume to 30","a step that fails takes only the one that needs it");
Is(some.Summary(),"“streaming time”: 3 of 5 steps are done. “open OBS” didn’t work: I couldn't find OBS installed on this PC. I left out “put OBS on the left screen”, because it needs “open OBS”.","what failed is named");
Run(["close Discord","open Chrome"],s=>s.StartsWith("close")?"Okay. I left it open.":"Opening Chrome. Verified on display 1.",out var no);Is(no.Summary(),"“streaming time”: 1 of 2 steps are done. I left out “close Discord”, as you said.","no is not a failure");
Run(["open Discord"],_=>"Opening Discord. I could not verify a matching window to move.",out var unsure);Is(unsure.Summary(),"“streaming time”: 0 of 1 steps are done. I couldn’t confirm “open Discord”.","not sure is said");
{var half=new RoutineRun("work mode",five);half.Ended(half.Next()!.Value,StepEnd.Done);Check(half.Summary().Contains("1 of 5") && half.Summary().Contains("continue work mode"),"stopped half way");Is(half.Next(),1,"and goes on there");Check(half.OpenedHere(3) && !half.OpenedHere(1) && !half.OpenedHere(4),"its window may still be on its way");}
foreach(string answer in new[]{"Element not found. (0x80070490)","Bring the browser window you mean to the front.","I couldn't find OBS installed on this PC.","I can’t do that.","OBS isn’t open.","Discord isn't open.","That isn’t available now. Nothing was changed.","There is no video in front now. Nothing was changed.","No music app is offering controls right now. Nothing was changed.","Windows declined to close Discord.","Which display should I use?","That took too long. Please try again.","The display layout changed. Please choose the display again.","The local llama.cpp engine is not installed. Open Settings.","That window changed. I left it alone.","I couldn’t verify that OBS was maximized.",""})Is(RoutineRun.Read(answer).End,StepEnd.Failed,"failed: "+answer);
foreach(string answer in new[]{"Already maximized.","Already minimized.","The window is already at its normal size.","Opening OBS. Verified on display 2.","Moved to display 1.","Already on display 1.","Volume 30%.","Bluetooth is on.","Opening Bluetooth & devices.","Maximized OBS.","Here’s the desktop.","Volume is 30%.","Night light is on."})Is(RoutineRun.Read(answer).End,StepEnd.Done,"done: "+answer);

// Only an answer that is known to mean success counts as done.
foreach(string answer in new[]{"System volume is 30%.","System volume is 30 %.","System volume is 0% and muted.","I brought the windows back.","Opening OBS Studio. Verified on display 2.","Opening Wi-Fi in Settings.","Opening Energy saver in Settings. If Windows shows a different page, this PC may not support it.","Opening YouTube. Moved to display 1.","Closed Discord.","OBS Studio is already minimized.","Restored Word.","Brought OBS Studio to the front.","Wi-Fi is off.","Bluetooth is already on.","I turned Wi-Fi off and on. It is on again.","Brightness now reads 40%.","Brightness on 2 screens now reads 40%.","Playing in Spotify.","Paused “What? Why.”.","Spotify is already playing.","Now Blue in Green.","Bluetooth is off. Wi-Fi is off.","I did all 3 steps of “report”.","I did all 2 steps of “report”. The last step was “press “Export””. Check that it did what you wanted.","I did the one step of “report” for “Smith”.","I did “report” for all 2: Smith, Jones."})Is(RoutineRun.Read(answer).End,StepEnd.Done,"done: "+answer);
foreach(string answer in new[]{"I asked Windows to turn Wi-Fi off, but it still reports on.","The change wasn’t accepted, and a screen still reads 40%.","Opening Night light in Settings. I haven’t changed anything. The control is on that page.","I did 1 of 3 steps, and 2 were yours.","That was “report”. I did 1 of 3 steps, and 2 were yours.","Turning Wi-Fi off didn’t work: Windows said no.","Bluetooth is off. Turning Wi-Fi off didn’t work: Windows said no.","No Bluetooth adapter was found.","No action taken."})Check(RoutineRun.Read(answer).End is StepEnd.Failed or StepEnd.Unsure,"not done: "+answer);
foreach(string answer in new[]{"Opening OBS Studio. I couldn’t find its window.","Bluetooth is still on.","Close Discord?","Thinking…","Opening Night light. Turn it on there.","I skipped it.","Request timed out","Something else is covering it.","Wi-Fi couldn’t be turned off.","You used a mouse button, so I stopped.","Here is the answer to “what time is it”.","I asked Discord to close. It may be waiting for you.","This PC has no Bluetooth.","More than one app is playing: Spotify and Edge.","“report” needs a file. Select it in File Explorer and say “do my report job” again.","I sent the request.","Requested the control action.","Step 2 of 3: Press “Send”?","At 100% it can be very loud. Do you want that?","I stopped before repeating the last action.","something nobody wrote yet"})Is(RoutineRun.Read(answer).End,StepEnd.Unsure,"not sure: "+answer);
Run(["open Discord","turn off Wi-Fi"],s=>s.StartsWith("turn")?"I asked Windows to turn Wi-Fi off, but it still reports on.":"Opening Discord.",out var still);Is(still.Summary(),"“streaming time”: 1 of 2 steps are done. “turn off Wi-Fi” didn’t work: I asked Windows to turn Wi-Fi off, but it still reports on.","what still is as it was");

// --- Names that already mean something
foreach(string name in "one|two|both|all of them|go on|fine|forget it|enough|that's enough|hold on|wait a second|close everything|shut down|what time is it|how are you|the first one|the second one|this one|try again|ask me|keep going|carry on|undo that|undo|leave it|skip it|save it|louder|turn it up|scroll down|go back|restart|lock the computer|play it|show me|hey there|thank god|take a screenshot|read this|volume up|I changed my mind".Split('|'))
    Check(RoutineText.Name(name)==null || RoutineText.Taken(RoutineText.Name(name)!) || Known(name).Result!=StepKind.No || name is "volume up","taken: "+name);
foreach(string name in "streaming time|work mode|movie night|good morning|good night|start working|stream on the left|report day|code time|game time|quiet time|bedtime|show time|play time|reading time|focus|gaming|party|home office|let's go|meeting|lunch break|one more round|morning|call time|night time".Split('|'))Check(!RoutineText.Taken(name),"free: "+name);

// --- A routine can't start one
foreach(string step in new[]{"start the playlist","resume the playlist","do the playlist","playlist","start my playlist again","run the playlist routine","continue the playlist","repeat the playlist"})Check(RoutineText.Starts(step,["movie night","playlist"]),"starts one: "+step);
foreach(string step in new[]{"play the playlist","open playlist","open OBS","resume the music"})Check(!RoutineText.Starts(step,["movie night","playlist"]),"an ordinary step: "+step);
foreach(var said in new[]{"do streaming time again","repeat streaming time","do my streaming time job","redo streaming time","streaming time again","start streaming time once more"})Is(RoutineText.Read(said,names).Ask,RoutineAsk.Run,"also starts it: "+said);

// --- Ending one, going on, not saving
foreach(var said in new[]{"stop streaming time","cancel streaming time","stop the streaming time routine","please stop streaming time now","end the routine","cancel the routine","stop my routine","don't do streaming time","quit streaming time"})Check(RoutineText.Stops(said,"streaming time"),"ends it: "+said);
foreach(var said in new[]{"stop work mode","stop the music","stop streaming","close Discord","cancel my order"})Check(!RoutineText.Stops(said,"streaming time"),"about something else: "+said);
foreach(var said in new[]{"wait","Hold on.","no, wait","that's wrong","that’s wrong","just a second","wrong one"})Check(RoutineText.Pauses(said),"nothing more after: "+said);
Check(!RoutineText.Pauses("wait for Discord") && RoutineText.GoesOn("Continue.") && !RoutineText.GoesOn("continue the video"),"longer sentences are something else");
foreach(var said in "don't save it|don’t save it|no don't save it|no, don't save that|do not save it|please don't keep it|never save that|I don't want to save it|forget it|forget about it|that's wrong|that’s not right|that's not what I said|wait|hold on|I changed my mind|I’ve changed my mind|not yet|not now|scrap that|discard it|yes but not now|drop it|cancel|cancel the routine|never mind|delete it|throw it away|throw that away|leave it|no way|later|maybe later|no thanks|stop|actually, scrap it|I don't want it|undo that".Split('|'))Check(RoutineText.Drops(said),"not saved: "+said);
foreach(var said in "yes|save it|yes, save it|okay|keep it|no, set the volume to 20|no, put it on the right screen|don't open Discord|without Discord|leave out Discord|not Discord, Spotify|remove the last step|also open Chrome|cancel the volume step|stop the music first|open Chrome later|wait for OBS".Split('|'))Check(!RoutineText.Drops(said),"no refusal: "+said);
Check(RoutineText.Wanted("When I say streaming time, open OBS") && RoutineText.Wanted("make a routine called streaming time") && !RoutineText.Wanted("when I say hello, she waves") && !RoutineText.Wanted("when I say streaming time") && !RoutineText.Wanted("streaming time"),"what is told while it is switched off");
{
    var at=DateTimeOffset.UtcNow;var saved=new ShownJob(Guid.NewGuid(),"streaming time",at,RoutineText.Steps(five));var run=new RoutineRun("streaming time",five,saved.Id,at);
    Check(run.Same(saved) && !run.Same(null) && !run.Same(saved with{Saved=at.AddSeconds(1)}) && !run.Same(saved with{Name="work"}) && !run.Same(saved with{Id=Guid.NewGuid()}) && !run.Same(saved with{Steps=RoutineText.Steps(["open OBS"])}),"one run belongs to what was saved then");
}

if(bad.Count>0){foreach(string b in bad)Console.WriteLine("FAIL "+b);throw new Exception(bad.Count+" failed");}
foreach(string q in new[]{"make me a routine for glowing skin","create a routine for the gym","start routine maintenance"}){
    if(RoutineText.Wanted(q) || RoutineText.Read(q,["focus"]).Ask!=RoutineAsk.None)throw new Exception("not about a routine of ours: "+q);
}
foreach(string q in new[]{"make a routine called gym","create a routine named gym time"})if(RoutineText.Read(q,[]).Ask!=RoutineAsk.Make)throw new Exception("a routine with a name: "+q);
if(RoutineText.Read("put Chrome in focus",["focus"]).Ask!=RoutineAsk.None)throw new Exception("a window, not a routine");
foreach(string q in new[]{"add Spotify to focus","put Spotify in my focus routine","put Spotify in the focus routine","put Spotify in focus routine"})if(RoutineText.Read(q,["focus"]) is not {Ask:RoutineAsk.Add,Name:"focus",Text:"Spotify"})throw new Exception("added: "+q);
Console.WriteLine($"PASS {passed} routine checks");
