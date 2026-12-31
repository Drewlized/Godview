using System.Text.Json;
using DrewOrbit;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
bool Call(string microphone,string output="")=>CallRule.InCall(List(microphone),()=>List(output));
static string[] List(string names)=>names.Split(',',StringSplitOptions.RemoveEmptyEntries);

// Who is in a call.
Check(!Call("","chrome,Spotify"),"music with a free microphone is not a call");
foreach(string recorder in List("obs64,obs32,Streamlabs OBS,NVIDIA Broadcast,NVIDIA Share,nvcontainer,voicemeeter8x64,SteelSeriesSonar,RtkAudUService64,audacity,Wispr Flow,VoiceAccess,TextInputHost,natspeak,DrewOrbit"))
    Check(!Call(recorder,recorder+",chrome"),recorder+" holds the microphone and plays sound, and that is no call");
Check(Call("Discord"),"Discord counts, even when its sound comes from elsewhere");
Check(Call("Discord,obs64","obs64,game"),"Discord beside a recorder counts");
Check(Call("Zoom.exe") && Call("ms-teams","ms-teams"),"Zoom and Teams count");
Check(Call("chrome","chrome") && Call("msedge","spotify,msedge"),"a browser with microphone and sound counts");
Check(!Call("chrome","spotify"),"a browser with only the microphone doesn't");
Check(!Call("obs64","eldenring,obs64"),"a game with a recorder is not a call");
Check(Call("fortniteclient-win64-shipping","FortniteClient-Win64-Shipping"),"a game with its voice chat on counts, as written in CallRule");
Check(!Call("newrecorder","chrome"),"an unknown program that only listens doesn't count");
Check(Call("obsidian","obsidian"),"a name that only begins like a recorder is not one");
bool read=false;
CallRule.InCall(["obs64"],()=>{read=true;return[];});
Check(!read,"the outputs are not read when only a recorder listens");

// Holding on, running out, and failing.
{
    var w=new CallWatch();
    Check(!w.In(0) && !w.Add(false,0) && !w.In(0),"no call at first");
    Check(w.Add(true,1000) && w.In(1000),"one sighting is enough, and it is reported as new");
    Check(!w.Add(true,3500),"the same call is not reported again");
    w.Add(false,6000);Check(w.In(6000) && !w.Add(true,8500),"one missed reading doesn't end it or start a new one");
    w.Add(false,11000);Check(w.In(11000),"still held 2.5 s after the last sighting");
    w.Add(false,14500);Check(!w.In(14500),"over 6 s after the last sighting");
}
{
    var w=new CallWatch();
    for(long t=0;t<60000;t+=2500){w.Add(null,t);if(w.In(t))throw new Exception("an error became a call");}
    Check(!w.In(60000),"readings that fail mean speaking as usual");
    w.Add(true,60000);w.Add(null,62500);Check(w.In(62500),"one failed reading in a call doesn't make it speak");
    w.Add(null,65000);w.Add(null,67500);Check(!w.In(67500),"readings that keep failing do");
    w.Add(true,70000);Check(!w.In(90000),"without readings an old sighting runs out");
}
{
    // On and off every 2.5 s for two minutes.
    var w=new CallWatch();int began=0,told=0;
    for(int i=0;i<48;i++){if(w.Add(i%2==0,i*2500))began++;if(w.In(i*2500) && w.Tell())told++;}
    Check(began==1 && told==1,"a flickering microphone is one call with one line");
}
{
    var w=new CallWatch();
    w.Add(true,0);Check(w.Tell() && !w.Tell(),"the line comes once");
    w.Add(true,600000);Check(!w.Tell(),"ten quiet minutes in the same call don't bring it back");
    w.Add(false,607000);w.Add(true,609500);Check(w.Tell(),"the next call says it again");
}

// A call that begins while Godview speaks: when does it stop?
{
    int worst=0;
    for(int start=0;start<2500;start+=50){
        var w=new CallWatch();int? stopped=null;
        for(int t=0;t<20000 && stopped==null;t+=2500)if(w.Add(t>=start+5000,t))stopped=t;
        worst=Math.Max(worst,stopped!.Value-start-5000);
    }
    Check(worst<=2500,$"it stops at most {worst} ms after the call begins, plus the reading itself");
}

// The real CallTurn.cs with stand-ins for the window, the voice and Windows' list of programs.
{
    var talking=(int flow)=>new[]{"Discord"};
    const string Line="You’re in a call, so I’ll answer in text.";
    var p=new Popup();p.Watch();
    async Task Call2(bool on){OtherSound.Read=on?talking:_=>["obs64"];if(!on)Popup.Skip+=CallWatch.Hold;await p.Cue();}
    await Call2(false);
    Check(ListeningCue.Played==1,"the listening cue plays without a call");
    p.Begin("hello");Check(await p.End("hello","Hi.",default) && p.voice.Finished==1 && p.Screen.SequenceEqual(["Hi."]),"without a call the reply is spoken, with a recorder open");

    await Call2(true);p.Begin("hello");await Task.Delay(50);
    Check(!await p.End("hello","Hi there.",default) && p.voice.Started==1 && p.Screen[^1]=="Hi there.\n"+Line,"in a call it is shown with the line, and not spoken");
    p.Begin("again");await Task.Delay(50);int shownBefore=p.Screen.Count;
    Check(!await p.End("again","Second.",default) && p.Screen[^1]=="Second." && p.Screen.Count==shownBefore+1,"the next reply in that call comes without the line, once");
    await p.Cue();var bell=new System.Media.SystemSound();p.Ring(bell);p.Tell("Time’s up.",true);await Task.Delay(200);
    Check(ListeningCue.Played==1 && bell.Played==0 && p.tray.Shown==0 && p.Screen[^1]=="card: Time’s up.","no cue, no timer sound and no notification. The words are on screen");
    p.Tell("Missed.",false);await Task.Delay(200);Check(p.tray.Shown==1,"a message with no other place still uses Windows' notification");
    p.Begin("what is this? say it out loud");Check(await p.End("q","Aloud.",default) && p.voice.Finished==2,"asking for it out loud wins");
    p.Begin("next");Check(!await p.End("next","Quiet again.",default),"for that one reply");

    // The call starts between the last reading and the reply.
    await Call2(false);p.Begin("late");await Task.Delay(50);OtherSound.Read=talking;
    int started=p.voice.Started;
    Check(!await p.End("late","Late.",default) && p.voice.Started==started && p.Screen[^1]=="Late.\n"+Line,"the look right before speaking finds a call that just began");
    await Call2(false);OtherSound.Read=talking;p.mode=3;await p.Stream("First sentence.");
    Check(p.voice.Started==started && p.mode==2,"a streamed reply too");

    // The call starts while it speaks.
    await Call2(false);p.Begin("long");await Task.Delay(50);
    int finished=p.voice.Finished;var clock=System.Diagnostics.Stopwatch.StartNew();
    var speaking=p.End("long","A long reply.",default);await Task.Delay(100);
    Check(p.voice.Started==started+1 && p.Screen[^1]=="A long reply.","it is speaking");
    OtherSound.Read=talking;Check(!await speaking,"a reply that a call cuts off counts as not finished, so “go on” can continue it");await Task.Delay(50);
    Check(p.voice.Finished==finished && clock.ElapsedMilliseconds<3000 && p.Screen[^1]=="A long reply.\n"+Line,$"it stops {clock.ElapsedMilliseconds} ms in and shows everything");

    // Errors, a hanging reading, the switch, and stopping.
    await Call2(false);OtherSound.Read=_=>throw new InvalidCastException("no audio service");
    p.Begin("e");Check(await p.End("e","Error.",default),"an error from Windows means speaking as usual");
    Check(p.Ask("you can talk during calls") is not null && p.QuietCalls.IsChecked==false,"the request changes the switch");
    OtherSound.Read=talking;int reads=OtherSound.Reads;
    p.Begin("off");Check(await p.End("off","Off.",default) && OtherSound.Reads==reads,"switched off: it speaks, and Windows is never asked");
    p.Ask("stay quiet during calls");p.mode=0;await Task.Delay(100);reads=OtherSound.Reads;await Task.Delay(5500);
    Check(OtherSound.Reads==reads,"idle: Windows is not asked");
    Popup.Skip+=CallWatch.Hold;OtherSound.Read=_=>[];await p.Cue();
    using var stop=new CancellationTokenSource();p.Begin("s");var stopped=p.End("s","Stop me.",stop.Token);await Task.Delay(100);stop.Cancel();
    bool cancelled=false;try{await stopped;}catch(OperationCanceledException){cancelled=true;}
    Check(cancelled && p.mode==3,"stop still ends the turn itself, as before");
    p.mode=0;await Task.Delay(100);
    using var hang=new ManualResetEventSlim();OtherSound.Read=_=>{hang.Wait();return [];};
    clock.Restart();var cue=p.Cue();await cue;
    Check(clock.ElapsedMilliseconds<700 && ListeningCue.Played>2,$"a reading that hangs holds a sound back for {clock.ElapsedMilliseconds} ms at most");
    hang.Set();p.Close();
}

// A voice that keeps failing rests alone, and answers come in text meanwhile.
{
    OtherSound.Read=_=>[];var p=new Popup();p.voice.Broken=true;
    async Task<bool> Reply(string words){try{return await p.End("q",words,default);}catch(IOException){return true;}}
    for(int i=0;i<3;i++)await Reply("Answer "+i+".");
    Check(p.Restarts==1 && p.voice.Started==3,"the third failure restarts the voice, once");
    int before=p.voice.Started;Check(!await Reply("In text.") && p.voice.Started==before,"while it rests, nothing tries to speak");
    Check(p.Screen.Contains("In text.") && !p.Screen.Any(s=>s.Contains("in a call")),"the answer is shown, without blaming a call");
    await Task.Delay(1100);p.voice.Broken=false;var speaking=Reply("Aloud.");await Task.Delay(500);
    Check(p.voice.Started==before+1,"after its rest it speaks again");p.Close();
}

// Asking for sound anyway.
foreach(string s in new[]{"read it aloud","say it out loud","What's the weather? Say it out loud please.","summarize this page and read it aloud","can you read this out loud","Please tell me the answer out loud","GODVIEW, read that aloud"})
    Check(CallRule.Aloud(s),"“"+s+"” is spoken");
foreach(string s in new[]{"what does this say","don't say it out loud","please don't read it aloud","how do I make Word read aloud","he laughed out loud","read this page","never read it aloud","say hello to Loud"})
    Check(!CallRule.Aloud(s),"“"+s+"” is not a wish for sound");
foreach(string s in new[]{"you can talk during calls","You can talk during calls.","okay, talk while I'm in a call","speak during my calls please"})
    Check(QuietTime.Change(s) is {Quiet:false,Calls:true,Full:false},"“"+s+"” switches it off");
foreach(string s in new[]{"stay quiet during calls","Please be quiet when I'm in a call","don’t talk during calls","answer in text during calls"})
    Check(QuietTime.Change(s) is {Quiet:true,Calls:true,Full:false},"“"+s+"” switches it on");
foreach(string s in new[]{"can you talk during calls?","you can talk during calls?","stay quiet","call mom","talk","mute the call","what happens if you talk during calls"})
    Check(QuietTime.Change(s)==null,"“"+s+"” changes nothing");

// Games, films and calls in other words.
string Said(string s)=>QuietTime.Change(s) is {} w?(w.Quiet?"quiet":"loud")+(w.Calls?" calls":"")+(w.Full?" full":""):"nothing";
foreach(string file in args)foreach(string s in File.ReadLines(file))Console.WriteLine(s+"  =>  "+Said(s));
foreach(string s in new[]{"don't talk while I'm gaming","stay quiet when I'm in a game","be quiet during movies","answer in text while I'm playing","no talking during games","when I'm watching a movie, answer in text","stop talking when I'm playing a game","please be silent in full screen","shut up when I'm on a call","don't speak while I'm in a meeting","keep quiet during my calls","reply in text only when I'm on the phone","don't say anything out loud during a game","stay quiet during calls and games","never talk over a movie","don't interrupt me when I'm gaming","while I'm on a call write the answers","if I'm watching something just answer in text","no voice while I'm on a call please","hey godview don't talk to me when I'm playing a video game","when I'm in a zoom meeting stay silent","be quiet whenever a movie is on","quit talking while I'm watching youtube","only write your answers when I'm gaming","don't read answers out loud during meetings","stay quiet when I'm streaming a game","stay silent while I'm playing elden ring","don't speak during a teams meeting","quiet please while the film is running","don't read things to me when I'm in a match","keep it down during my show","be silent when I'm presenting"})Check(Said(s).StartsWith("quiet"),"“"+s+"” gives "+Said(s));
foreach(string s in new[]{"you can talk in games","talk to me while I'm playing","it's okay to talk during movies","speak up in games again","you can talk while I'm in a meeting","use your voice when I'm gaming","you don't have to be quiet in games anymore","let me hear you during games again","you may speak while I watch netflix","no need to be quiet when I'm on the phone","stop being quiet during meetings","answer me out loud even when I'm gaming"})Check(Said(s).StartsWith("loud"),"“"+s+"” gives "+Said(s));
foreach(string s in new[]{"stay quiet","stop talking","mute the call","mute the game","turn on game mode","quiet the game down","turn down the game","pause the movie","open my games","play a game","call mom","don't talk","close the game","full screen","go full screen","turn on do not disturb","be quiet for an hour","write an email while I'm in a meeting","remind me to be quiet in the meeting","type don't talk during the movie","tell Sam not to talk during the movie","search for how to stay quiet in games","can you talk during games?","answer the call","keep playing","what happens if you talk during games","write in text that I'm in a meeting","stop the video when I'm on a call","say hello in the game","talk to Sam in the game chat","turn the sound off during the movie","read this out loud during the meeting","don't talk while the music is playing","keep the game quiet while I'm on a call"})Check(Said(s)=="nothing","“"+s+"” gives "+Said(s));
Check(Said("stay quiet during calls and games")=="quiet calls full" && Said("don't talk while I'm gaming")=="quiet full" && Said("shut up when I'm on a call")=="quiet calls","calls and full screens are told apart");
// The one rule.
{
    QuietTime.State game=new(Full:true),call=new(Call:true),both=new(true,true),plain=new();
    Check(!QuietTime.Written(plain) && !QuietTime.Written(game) && QuietTime.Written(call) && QuietTime.Written(both),"in a game it speaks unless that was switched off, in a call it writes");
    Check(QuietTime.Written(game with{TextInFull=true}) && !QuietTime.Written(call with{TextInCalls=false}) && !QuietTime.Written(call with{Aloud=true}),"the two wishes, and asking for sound");
    Check(QuietTime.Fills(plain) && !QuietTime.Fills(game) && !QuietTime.Fills(call) && !QuietTime.Fills(game with{Aloud=true}),"nothing is said that nobody asked for");
    Check(QuietTime.Focus(plain,false) && !QuietTime.Focus(game,false) && QuietTime.Focus(game,true) && QuietTime.Focus(call,false),"the talk key leaves the keyboard to the game");
    Check(!QuietTime.Opens(game,true) && QuietTime.Opens(game,false) && QuietTime.Opens(plain,true) && QuietTime.Opens(call,true),"what was planned for later opens no window over a game");
}

// The words must be readable when they are not spoken.
string longReply="The meeting notes say that the delivery moves to Thursday and that Sam sends the new list before noon tomorrow.";
Check(!SmallBar.NeedsCard(longReply,true) && SmallBar.NeedsCard(longReply,false),"a long reply gets a card when it is not spoken");
Check(SmallBar.NeedsCard("It’s four.\nYou’re in a call, so I’ll answer in text.",false),"a short reply with the call line gets a card");

// Saved settings.
Check(JsonSerializer.Deserialize<Popup.Pref>("""{"Read":true,"Version":4,"Model":"4B"}""")!.QuietCalls,"an old settings file loads, with quiet calls on");
Check(!JsonSerializer.Deserialize<Popup.Pref>(JsonSerializer.Serialize(new Popup.Pref(QuietCalls:false)))!.QuietCalls,"off stays off");

// The places in the app that make a sound go through the check.
string root=AppContext.BaseDirectory;while(!File.Exists(Path.Combine(root,"src","Live.cs")))root=Path.GetDirectoryName(root)??throw new Exception("Run this inside the repository.");
string Source(string file)=>File.ReadAllText(Path.Combine(root,"src",file));
string popup=Source("Popup.cs"),live=Source("Live.cs"),delay=Source("DelayTurn.cs");
Check(!popup.Contains("voice.SpeakAsync(") && !live.Contains("voice.SpeakAsync("),"replies are only spoken through SayAloud");
Check(popup.Contains("await MaySpeak(token)") && live.Contains("popup.Quiet || text.Length<=sent"),"both ways to start speaking ask first");
Check(!popup.Contains("ListeningCue.Play(") && !System.Text.RegularExpressions.Regex.IsMatch(delay,@"SystemSounds\.\w+\.Play"),"the cue and the timer sound ask first");
Check(!delay.Contains("ShowBalloonTip(") && !Source("ScreenWatchTurn.cs").Contains("ShowBalloonTip("),"so do Windows' notifications");
Console.WriteLine($"{passed} checks passed");
