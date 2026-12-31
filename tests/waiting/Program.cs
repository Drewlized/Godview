using System.Globalization;
using DrewOrbit;

// Usage: dotnet run --project tests/waiting [-- <file with one phrase per line>]
// Timers, reminders and delayed actions: the words, the clock, stopping, and what is kept. Nothing is started or shown.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
var zone=TimeZoneInfo.CreateCustomTimeZone("test",TimeSpan.FromHours(-5),"test","test");
var now=new DateTimeOffset(2026,12,30,14,30,0,TimeSpan.FromHours(-5)); // Wednesday, 2:30 in the afternoon.
if(args.Length>0){
    foreach(string line in File.ReadLines(args[0])){var (r,p)=DelayRequest.Read(line,now,zone);var c=DelayCommand.Read(line);if(r!=null||p!=null||c!=null)Console.WriteLine($"{(r!=null?r.Kind+" ["+r.Text+"] "+r.Due.ToString("MM-dd HH:mm:ss"):p!=null?"ASKS":c!.Action+" "+c.Name)}: {line}");}
    return 0;
}
string Show(string q){var (r,p)=DelayRequest.Read(q,now,zone);return r!=null?$"{r.Kind} [{r.Text}] {TimeZoneInfo.ConvertTime(r.Due,zone):dd HH:mm:ss}":p==null?"none":p==DelayRequest.AskTime?"when":"limit";}

foreach(var (q,want) in new[]{
    ("Set a timer for ten minutes.","Timer [] 30 14:40:00"),("set a ten minute timer","Timer [] 30 14:40:00"),("Can you start a 5-minute timer please?","Timer [] 30 14:35:00"),
    ("timer for 90 seconds","Timer [] 30 14:31:30"),("set a pasta timer for twelve minutes","Timer [pasta] 30 14:42:00"),("set a timer for 12 minutes for the pasta","Timer [pasta] 30 14:42:00"),
    ("set a timer called tea for four minutes","Timer [tea] 30 14:34:00"),("Set a timer for an hour and a half","Timer [] 30 16:00:00"),("set a timer for one and a half hours","Timer [] 30 16:00:00"),
    ("set a timer for 1 hour and 20 minutes","Timer [] 30 15:50:00"),("set a timer for half an hour","Timer [] 30 15:00:00"),("set a half hour timer","Timer [] 30 15:00:00"),("start a timer for a quarter of an hour","Timer [] 30 14:45:00"),
    ("set a timer for forty five minutes","Timer [] 30 15:15:00"),("set a timer for forty-five seconds","Timer [] 30 14:30:45"),("give me a couple of minutes timer","Timer [] 30 14:32:00"),("set a timer for a couple of minutes","Timer [] 30 14:32:00"),
    ("set an alarm for 7 am","Timer [Alarm] 31 07:00:00"),("wake me up at half past six tomorrow morning","Timer [Alarm] 31 06:30:00"),("new alarm for six am","Timer [Alarm] 31 06:00:00"),("set a wake up call for ten am","Timer [Alarm] 31 10:00:00"),("set my alarm for Friday at 6 pm","Timer [Alarm] 01 18:00:00"),("turn on an alarm for 3:30 pm today","Timer [Alarm] 30 15:30:00"),("wake me in 20 minutes","Timer [Alarm] 30 14:50:00"),
    ("remind me on friday to call Anna at 5","Reminder [call Anna] 01 17:00:00"),("remind me tomorrow to call Anna at 5 pm","Reminder [call Anna] 31 17:00:00"),("remind me tonight to call Anna at 9","Reminder [call Anna] 30 21:00:00"),("remind me on friday to call Anna","when"),
    ("set an alarm for Wednesday at 9 pm","Timer [Alarm] 30 21:00:00"),("set an alarm for Wednesday at nine","Timer [Alarm] 30 21:00:00"),("set an alarm for Wednesday at 1 pm","Timer [Alarm] 06 13:00:00"),("set an alarm for Thursday at 9 pm","Timer [Alarm] 31 21:00:00"),("set an alarm for next Wednesday at 9 pm","limit"),
    ("set a timer","when"),("set a reminder","when"),("remind me later","when"),
    ("Remind me in ten minutes to call Sam","Reminder [call Sam] 30 14:40:00"),("remind me to call Sam in ten minutes.","Reminder [call Sam] 30 14:40:00"),("In ten minutes, remind me to call Sam","Reminder [call Sam] 30 14:40:00"),
    ("remind me at five to pick up Mia","Reminder [pick up Mia] 30 17:00:00"),("remind me to pick up Mia at 5:15 p.m.","Reminder [pick up Mia] 30 17:15:00"),("Could you remind me about the oven in 25 minutes","Reminder [the oven] 30 14:55:00"),
    ("remind me in an hour","Reminder [] 30 15:30:00"),("remind me tomorrow at nine to send the invoice","Reminder [send the invoice] 31 09:00:00"),("remind me tomorrow at three to stretch","Reminder [stretch] 31 15:00:00"),
    ("remind me at noon to eat","Reminder [eat] 31 12:00:00"),("remind me at 2 to eat","Reminder [eat] 31 02:00:00"),("remind me at quarter to three to stretch","Reminder [stretch] 30 14:45:00"),("remind me to stretch at 16:05","Reminder [stretch] 30 16:05:00"),
    ("set a reminder for 5 pm to stretch","Reminder [stretch] 30 17:00:00"),("set a reminder in two hours to stretch","Reminder [stretch] 30 16:30:00"),("remind me that the meeting starts at 4 in one hour","Reminder [the meeting starts at 4] 30 15:30:00"),
    ("remind me to call Sam","when"),("remind me what this app does","none"),("remind me in 30 days to renew","limit"),
    ("Pause the music in ten minutes.","Action [Pause the music] 30 14:40:00"),("in ten minutes pause the music","Action [pause the music] 30 14:40:00"),("In 10 minutes, can you open Notepad?","Action [open Notepad] 30 14:40:00"),
    ("open YouTube at nine tonight","Action [open YouTube] 30 21:00:00"),("turn the wifi off in half an hour","Action [turn the wifi off] 30 15:00:00"),("wait five minutes and then pause the music","Action [pause the music] 30 14:35:00"),
    ("pause the music ten minutes from now","Action [pause the music] 30 14:40:00"),("mute after 30 seconds","Action [mute] 30 14:30:30"),("please open Spotify at 3 pm","Action [open Spotify] 30 15:00:00"),("tonight at nine open Netflix","Action [open Netflix] 30 21:00:00"),
    // Not for later.
    ("pause the music","none"),("don't pause the music in ten minutes","none"),("in ten minutes don't pause the music","none"),("how do I cook rice in ten minutes","none"),("search for a workout in ten minutes","none"),("play Gone in 60 seconds","none"),
    ("type I will be there in ten minutes","none"),("set the brightness at 20","none"),("set volume at 5","none"),("skip ahead 30 seconds","none"),("what happens in ten minutes","none"),("watch the video at 5","none"),("\"set a timer for ten minutes\"","none"),
    ("if it rains open the weather in ten minutes","none"),("tell Sam I am coming in ten minutes","none"),("open the timer app","none"),("start the timer","none"),("is the shop open at nine","none")})
    Check(Show(q)==want,$"“{q}” → {want}, got {Show(q)}");
// Every way to say a time on a clock. Before, "five oh five pm" rang at five, and "ten past six" was not understood.
foreach(var (q,want) in new (string,string)[]{
    ("remind me at five oh five pm to call","Reminder [call] 30 17:05:00"),("remind me at a quarter to seven pm to call","Reminder [call] 30 18:45:00"),
    ("wake me up at ten past six","Timer [Alarm] 30 18:10:00"),("set an alarm for twenty to eight tomorrow morning","Timer [Alarm] 31 07:40:00"),
    ("remind me at ten to six to leave","Reminder [leave] 30 17:50:00"),("remind me at five to ten","Reminder [] 30 21:55:00"),
    ("remind me to call Anna at quarter after four","Reminder [call Anna] 30 16:15:00"),("remind me at twenty five minutes past nine pm to call","Reminder [call] 30 21:25:00"),
    ("set an alarm for six ten am","Timer [Alarm] 31 06:10:00"),("remind me at seven twenty five to eat","Reminder [eat] 30 19:25:00"),
    ("play music at five to three","Action [play music] 30 14:55:00"),("remind me tomorrow at ten to twelve pm to eat","Reminder [eat] 31 11:50:00"),
    ("wake me at five to one am","Timer [Alarm] 31 00:55:00"),
    ("remind me at five to call Anna","Reminder [call Anna] 30 17:00:00"),("remind me at ten to take the bus","Reminder [take the bus] 30 22:00:00"),
    ("remind me at five to one day visit Anna","Reminder [one day visit Anna] 30 17:00:00"),("remind me at six ten people arrive","Reminder [ten people arrive] 30 18:00:00"),
    ("remind me at half past six to call","Reminder [call] 30 18:30:00"),("mute until ten past six","none")})
    Check(Show(q)==want,$"“{q}” → {want}, got {Show(q)}");
Check(DelayRequest.MuteUntil("mute until ten past six",now,zone) is {} quiet && quiet==DelayRequest.MuteUntil("mute until 6:10",now,zone),"mute until ten past six");
Check(Show("play music in ten minutes")=="Action [play music] 30 14:40:00","music is an action, not a title");

// A clock change must not move or lose a time.
var paris=TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");var eve=new DateTimeOffset(2026,3,28,20,0,0,TimeSpan.FromHours(1));
Check(DelayRequest.Read("remind me tomorrow at 8 am to vote",eve,paris).Request!.Due==new DateTimeOffset(2026,3,29,8,0,0,TimeSpan.FromHours(2)),"a clock change keeps the spoken hour");
Check(DelayRequest.Read("remind me tomorrow at 2:30 am to vote",eve,paris).Request!.Due==new DateTimeOffset(2026,3,29,3,30,0,TimeSpan.FromHours(2)),"an hour that does not exist moves to the next one");

// Other people's words.
foreach(var (q,want) in new[]{("wake me up on Friday at 5 in the morning, I need to catch the train","Timer [Alarm] 01 05:00:00"),("start the timer now","when"),("start the timer on the page","none"),("fix an alarm","when"),("set an alarm for next tuesdays meeting","when"),
    ("remind me at five to read the daily news","Reminder [read the daily news] 30 17:00:00"),("wake me at 5, I mean 6","none"),("wake me up at six, I have to go but not before Friday","none")})Check(Show(q)==want,$"“{q}” → {want}, got {Show(q)}");
foreach(string q in new[]{"I want a reminder that repeats every week","set a daily alarm at 7","remind me to call mom every day at five","wake me up at 7 every morning"})Check(DelayRequest.Read(q,now,zone).Problem==DelayRequest.Once,$"“{q}” says that it rings once");
foreach(var (q,want) in new[]{("cancel all alarms for tomorrow","cancel-all||tomorrow"),("delete my alarm for Friday morning","cancel||friday"),("remove the alarm set for four hundred am","cancel|four hundred am|"),("pls turn off the alarm","cancel||"),("what alarms will wake me up tomorrow","list||"),
    ("Can you tell me about the alarm called 'Bed'?","list||"),("What's the alarm situation for tomorrow?","list||"),("alarm settings","list||"),("what reminders are good for studying","none"),("tell me about alarms","none")}){
    var c=DelayCommand.Read(q);string got=c==null?"none":$"{c.Action}|{c.Name}|{c.Day}";Check(got==want,$"“{q}” → {want}, got {got}");}
{
    var l=With(("set an alarm for 6 am",5),("set an alarm for 6 pm",5),("set an alarm for friday at 4 am",5),("set a timer for 6 minutes",0));
    string Picked(string q)=>string.Join(" ",l.Named(DelayCommand.Read(q)!,now,zone).Select(i=>TimeZoneInfo.ConvertTime(i.Due,zone).ToString("ddHH")).Order());
    foreach(var (q,want) in new[]{("cancel all alarms for tomorrow","3106"),("cancel the alarm for six am","3106"),("remove the alarm set for four hundred am","0104"),("delete my alarm for Friday","0104"),("cancel the alarm for 9 am",""),("cancel the 6 minute timer","3014")})
        Check(Picked(q)==want,$"“{q}” picks {want}, got {Picked(q)}");
}
// More of other people's words.
foreach(var (q,want) in new[]{("set an alarm at 10:00AM tomorrow and label it as meeting","Timer [meeting] 31 10:00:00"),("set an alarm for 7 am called gym","Timer [gym] 31 07:00:00"),("wake me up at six and call it train","Timer [train] 30 18:00:00"),
    ("don't forget to tell me to call my mother","when"),("Don't forget to remind me at five to call my mother","Reminder [call my mother] 30 17:00:00"),("don't let me forget to water the plants in ten minutes","Reminder [water the plants] 30 14:40:00"),
    ("make sure to remind me tomorrow at nine about the rent","Reminder [the rent] 31 09:00:00"),("don't forget to lock the door","none"),("don't remind me","none"),("don't tell me to call my mother at five","none"),("make sure you tell me the truth","none")})Check(Show(q)==want,$"“{q}” → {want}, got {Show(q)}");
foreach(string q in new[]{"PLEASE SET ALARM FOR ALL DAYS","set an alarm for 7 am everyday"})Check(DelayRequest.Read(q,now,zone).Problem==DelayRequest.Once,$"“{q}” says that it rings once");
{
    var l=With(("set an alarm for 6 am",5),("set an alarm for 6 pm",2),("set an alarm for friday at 4 am",9),("set a timer for 6 minutes",0));
    string Picked(string q)=>DelayCommand.Read(q) is {Action:"cancel" or "cancel-all"} c?string.Join(" ",l.Named(c,now,zone).Select(i=>TimeZoneInfo.ConvertTime(i.Due,zone).ToString("ddHH")).Order()):"none";
    foreach(var (q,want) in new[]{("Get rid of my wake up alarm set for Friday.","0104"),("get rid of the alarm for 6 pm","3018"),("disable all alarms for tomorrow","3106"),("cancel my wake up alarm for tomorrow","3106"),
        ("get rid of this","none"),("disable the alarm sound","none"),("kill the timer app","none"),("delete the alarm app","none"),("turn off the alarm clock","none")})
        Check(Picked(q)==want,$"“{q}” picks {want}, got {Picked(q)}");
    foreach(var (q,made) in new[]{("delete the alarm i just set",0),("cancel the timer I just started",0)})
        Check(DelayCommand.Read(q) is {Newest:true} c && l.Named(c,now,zone) is [var one] && one.Made==now.AddMinutes(-made),$"“{q}” is the newest one");
}
// Mute that ends by itself.
{
    var sound=new WaitingItem(Guid.NewGuid(),DelayKind.SoundBack,"unmute",now.AddHours(-2),now.AddHours(-1));
    Check(WaitingList.Next(sound,now,true)==WaitingStep.Run && WaitingList.Next(sound,now,false)==WaitingStep.None,"the sound comes back late rather than never");
    Check(WaitingList.Next(new(Guid.NewGuid(),DelayKind.Action,"open Chrome",now.AddHours(-2),now.AddHours(-1)),now,true)==WaitingStep.Missed,"other actions are not done an hour late");
    Check(WaitingList.Next(new(Guid.NewGuid(),DelayKind.Action,"unmute",now.AddHours(-2),now.AddHours(-1)),now,true)==WaitingStep.Missed,"nor is “unmute at five”, asked for by itself");
    WaitingList Muted(int ago,bool more=true){var l=new WaitingList();var made=now.AddMinutes(-ago);
        if(more)foreach(string q in new[]{"pause the music in an hour","unmute in an hour"})l.Add(DelayRequest.Read(q,now.AddMinutes(-20),zone).Request!,now.AddMinutes(-20));
        l.Add(new(DelayKind.SoundBack,"unmute",made.AddHours(1)),made);return l;}
    string Kinds(WaitingList l)=>string.Join(" ",l.Items.Select(i=>i.Kind).Order());
    var later=Muted(10);Check(later.DropSoundBack() && Kinds(later)=="Action Action" && !later.DropSoundBack(),"a later “mute” drops the sound that was to come back, and nothing else");
    var stopped=Muted(10);Check(stopped.Stop(true,now).Length==2 && Kinds(stopped)=="SoundBack","a later “stop” leaves the sound to come back");
    foreach(bool stop in new[]{true,false}){
        var alone=Muted(10,false);Check(alone.Stop(stop,now).Length==0 && Kinds(alone)=="SoundBack","also when nothing else waits, and for “cancel that”");
        var fresh=Muted(1,false);Check(fresh.Stop(stop,now).Length==1 && !fresh.Any,"within two minutes it goes");
    }
    foreach(string q in new[]{"cancel the unmute","cancel unmute","don't unmute","do not unmute it"}){
        var byName=DelayCommand.Read(q);Check(byName is {Action:"cancel"} && Muted(10,false).Named(byName,now,zone).Length==1,$"“{q}” finds it by name");}
}
foreach(var (q,want) in new[]{("mute for 1 hour","30 15:30"),("Go silent for a day.","31 14:30"),("please mute the sound for ten minutes","30 14:40"),("mute until 5","30 17:00"),("mute the computer until tomorrow","-"),("mute","-"),("mute the video for a minute","-"),("mute for real","-"),("don't mute for an hour","-"),("mute for 30 days","-")}){
    string got=DelayRequest.MuteUntil(q,now,zone) is {} due?TimeZoneInfo.ConvertTime(due,zone).ToString("dd HH:mm"):"-";Check(got==want,$"“{q}” → {want}, got {got}");}

foreach(var (q,want) in new[]{("what are you waiting for?","list"),("Show me my timers","list"),("when does my alarm go off","list"),("have I set any alarms for the morning","list"),("my alarms","list"),("what alarms are coming up","list"),("how much time is left on the timer","list"),("how long is left","list"),("do I have any reminders","list"),("what timers do I have","list"),
    ("cancel all my timers","cancel-all Timer"),("cancel everything that's waiting","cancel-all"),("delete all reminders","cancel-all Reminder"),("cancel all waiting requests","cancel-all"),
    ("cancel the timer","cancel [] Timer"),("stop the timer please","cancel [] Timer"),("cancel the pasta timer","cancel [pasta] Timer"),("cancel the reminder to call Sam","cancel [call sam] Reminder"),("cancel my last reminder","cancel [] Reminder"),
    ("keep my timers after a restart","keep"),("don't keep reminders after a restart","forget"),("forget my reminders after a restart","forget"),
    ("cancel","none"),("stop","none"),("unmute","none"),("don't mute","none"),("don't unmute until five","none"),("cancel the meeting","none"),("what is on my screen","none"),("stop watching the screen","none"),("cancel the download","none"),("delete the file","none")}){
    var c=DelayCommand.Read(q);string got=c==null?"none":(c.Action+(c.Action=="cancel"?$" [{c.Name}]":"")+(c.Kind!=null?" "+c.Kind:""));Check(got==want,$"“{q}” → {want}, got {got}");}

// Stopping.
WaitingList With(params (string Q,int Ago)[] what){var l=new WaitingList();foreach(var (q,ago) in what){var made=now.AddMinutes(-ago);l.Add(DelayRequest.Read(q,made,zone).Request!,made);}return l;}
string Titles(IEnumerable<WaitingItem> i)=>string.Join("|",i.Select(x=>x.Title).Order());
var three=With(("set a tea timer for 60 minutes",30),("pause the music in an hour",20),("remind me in an hour to call Sam",10));
Check(Titles(three.Stop(true,now))=="Pause the music" && three.Items.Count==2,"“stop” drops waiting actions and keeps older timers and reminders");
Check(three.Stop(true,now).Length==0 && three.Stop(false,now).Length==0 && three.Items.Count==2,"with several older ones, “cancel that” guesses nothing");
three.Add(DelayRequest.Read("set a timer for 9 minutes",now,zone).Request!,now);
Check(Titles(three.Stop(false,now.AddMinutes(1)))=="Timer","“cancel that” drops the one just made");
var single=With(("set a timer for 60 minutes",30));Check(single.Stop(false,now).Length==1,"“cancel that” works on the only one");
var ring=With(("set a tea timer for 60 minutes",30),("pause the music in an hour",1));ring.Items.First(i=>i.Kind==DelayKind.Timer).State=WaitingState.Ringing;
Check(Titles(ring.Stop(true,now))=="Timer: tea" && ring.Items.Count==1,"“stop” at a ringing timer only silences it");
var named=With(("set a pasta timer for 12 minutes",1),("set a timer for ten minutes",1),("remind me in an hour to call Sam",1));
Check(Titles(named.Named(new("cancel","pasta",DelayKind.Timer)))=="Timer: pasta" && named.Named(new("cancel","ten minute",DelayKind.Timer)).Length==1 && named.Named(new("cancel","",DelayKind.Timer)).Length==2 && named.Named(new("cancel","call Sam",DelayKind.Reminder)).Length==1 && named.Named(new("cancel","rice",DelayKind.Timer)).Length==0,"a name or a length picks one");

// When the time comes.
var item=With(("pause the music in ten minutes",0)).Items[0];var bell=With(("set a timer for ten minutes",0)).Items[0];
Check(WaitingList.Next(item,now.AddMinutes(9.9),true)==WaitingStep.None && WaitingList.Next(item,now.AddMinutes(10),true)==WaitingStep.Run,"an action runs at its time, not before");
Check(WaitingList.Next(item,now.AddMinutes(12),false)==WaitingStep.None && WaitingList.Next(item,now.AddMinutes(12),true)==WaitingStep.Run,"a busy app holds it");
Check(WaitingList.Next(item,now.AddMinutes(16),true)==WaitingStep.Missed && WaitingList.Next(item,now.AddHours(9),false)==WaitingStep.Missed,"after sleep or a long task it is not done late");
Check(WaitingList.Next(bell,now.AddHours(9),false)==WaitingStep.Ring,"a timer rings even when late or busy");
item.State=WaitingState.Asking;item.Since=now;Check(WaitingList.Next(item,now.AddMinutes(9),true)==WaitingStep.None && WaitingList.Next(item,now.AddMinutes(11),true)==WaitingStep.Missed,"an unanswered question ends without acting");

var culture=CultureInfo.GetCultureInfo("de-DE");
Check(WaitingList.Left(TimeSpan.FromSeconds(9.2))=="10 s" && WaitingList.Left(TimeSpan.FromSeconds(125))=="2:05" && WaitingList.Left(TimeSpan.FromMinutes(25))=="25 min" && WaitingList.Left(TimeSpan.FromMinutes(125))=="2 h 5 min","time left reads well");
Check(WaitingList.Long(TimeSpan.FromMinutes(80))=="1 hour 20 minutes" && WaitingList.Long(TimeSpan.FromMinutes(10))=="10 minutes" && WaitingList.Long(TimeSpan.FromSeconds(1))=="1 second","and in a sentence");
Check(WaitingList.Clock(now.AddHours(20),now,zone,culture)=="tomorrow at 10:30" && WaitingList.Clock(now.AddHours(1),now,zone,culture)=="at 15:30","the clock time follows the PC's format");
Check(new WaitingList().Text(now,zone,culture)=="Nothing is waiting." && named.Text(now,zone,culture).Split('\n').Length==3,"the list names each one");

// Storage is off until it is turned on, and off means deleted.
string folder=Directory.CreateTempSubdirectory("godview-waiting-").FullName,file=Path.Combine(folder,"sub","waiting.bin");
byte[] Flip(byte[] d)=>d.Select(b=>(byte)(b^0x5A)).ToArray();
try{
    var store=new WaitingStore(file,Flip,Flip);store.Save(named.Items);
    Check(!store.Enabled && !File.Exists(file) && store.Load().Length==0,"nothing is written before it is turned on");
    store.TurnOn(named.Items);var asking=With(("open YouTube in ten minutes",0));asking.Items[0].State=WaitingState.Asking;
    Check(new WaitingStore(file,Flip,Flip).Load().Select(i=>i.Title).SequenceEqual(named.Items.Select(i=>i.Title)),"turned on, a restart brings them back");
    Check(!File.ReadAllText(file).Contains("pasta"),"the file goes through the encryption step");
    store.Save(asking.Items);Check(store.Load().Length==0,"a question that was open is not kept");
    File.WriteAllBytes(file,[1,2,3]);bool bad=false;try{store.Load();}catch(Exception){bad=true;}Check(bad,"a damaged file is reported");
    store.TurnOff();Check(!File.Exists(file) && Directory.GetFiles(Path.GetDirectoryName(file)!).Length==0,"turning it off deletes it");
}finally{Directory.Delete(folder,true);}
Check(DelayCommand.Read("Is the alarm going off in the video")==null && DelayCommand.Read("is my alarm set")?.Action=="list","an alarm in a video is not one of ours");
Console.WriteLine($"Waiting checks: {passed} passed, {failed} failed.");
return failed==0?0:1;
