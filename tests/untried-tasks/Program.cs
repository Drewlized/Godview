// Known tasks whose steps never ran in the real program: what goes at once, what asks, and what stays with the model. Also the buttons
// that tell which way they go, the mix-up with the own microphone, and music for Spotify.
// Needs the folder of the built app with its folder skills: dotnet run -- <folder> [-write]
using System.Collections;using System.Reflection;using System.Runtime.Loader;
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>File.Exists(Path.Combine(folder,n.Name+".dll"))?c.LoadFromAssemblyPath(Path.Combine(folder,n.Name+".dll")):null;
var app=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder,"Godview.dll"));
const BindingFlags All=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
Type T(string n)=>app.GetType("DrewOrbit."+n,true)!;
MethodInfo M(string t,string n)=>T(t).GetMethods(All).First(m=>m.Name==n);
object? P(object? o,string n)=>o?.GetType().GetProperty(n,All)!.GetValue(o);
int passed=0,failed=0;void Is(object? got,object? want,string what){if(Equals(got,want))passed++;else{failed++;Console.WriteLine($"FAIL {what}\n  got  {got??"null"}\n  want {want??"null"}");}}

// 1. The whole list, so that a new skill or a loosened rule shows up in a review.
var of=M("Untried","Of");var doIt=Enum.Parse(T("SkillMode"),"Do");
var ways=((IEnumerable)T("SkillBook").GetProperty("All",All)!.GetValue(null)!).Cast<object>().Where(s=>(string?)P(s,"Tested")=="none")
    .Select(s=>(Id:(string)P(s,"Id")!,Way:of.Invoke(null,[s,doIt,"open it"])!.ToString()!,Skill:s)).ToArray();
string pinned=Path.Combine(AppContext.BaseDirectory,"../../../goes.txt");
var now=ways.Where(w=>w.Way!="Before").Select(w=>w.Way+" "+w.Id).Order(StringComparer.Ordinal).ToArray();
if(args.Contains("-write"))File.WriteAllLines(pinned,now);
var was=File.ReadAllLines(pinned);
Is(string.Join(", ",now.Except(was)),"","goes now and isn't in goes.txt");Is(string.Join(", ",was.Except(now)),"","is in goes.txt and doesn't go");
string Way(string id)=>ways.FirstOrDefault(w=>w.Id==id).Way??"proven";
// These reach other people, spend, delete, or concern an account.
foreach(string id in "steam.settings-account steam.purchases steam.profile-name discord.leave discord.camera-on obs.stream obs.stream-stop obs.vcam-start obs.record zoom.camera-on teams.leave".Split(' '))Is(Way(id),"Ask",id);
foreach(string id in "discord.group discord.share discord.status-online discord.status-invisible discord.server-read discord.push-to-talk discord.keybinds discord.noise spotify.clear-queue spotify.new-playlist spotify.private spotify.like spotify.shuffle spotify.repeat obs.add-scene obs.transition obs.fit steam.activate".Split(' '))
    if(id is not ("discord.push-to-talk" or "discord.keybinds" or "discord.noise"))Is(Way(id),"Before",id);
foreach(var mode in new[]{"Maybe","Explain"})foreach(var w in ways)if(of.Invoke(null,[w.Skill,Enum.Parse(T("SkillMode"),mode),"open it"])!.ToString()!="Before")Is(mode+" "+w.Id,"","only a clear request");
// Opening the filters is only the beginning of these.
object Skill(string id)=>ways.First(w=>w.Id==id).Skill;
Is(of.Invoke(null,[Skill("obs.filters"),doIt,"add a noise gate"])!.ToString(),"Before","add a noise gate");
Is(of.Invoke(null,[Skill("obs.filters"),doIt,"can you open the filters"])!.ToString(),"Show","can you open the filters");
// A key of a program never goes to a browser, and no key that answers a question.
var own=M("Desktop+FastDesk","KeyIsOwn");
foreach(var (program,key,want) in new[]{("spotify","Ctrl+K",true),("discord","Ctrl+I",true),("chrome","Ctrl+S",false),("msedge","Ctrl+R",false),("explorer","Ctrl+N",false),("","Ctrl+N",false),("discord","Enter",false),("discord","Space",false)})Is(own.Invoke(null,[program,key]),want,program+" "+key);

// 2. Buttons that say which way they go.
var read=M("SwitchPair","Read");
string? Pair(string said)=>read.Invoke(null,[said]) is {} p?((string[])P(p,"Wanted")!)[0]+((bool)P(p,"Switch")!?(bool)P(p,"On")!?"=on":"=off":"")+((bool)P(p,"Harmless")!?"":" asks"):null;
foreach(var (said,want) in new (string,string?)[]{
 ("please put this playlist on shuffle","enable shuffle"),("turn shuffle on","enable shuffle"),("shuffle my music","enable shuffle"),("stop shuffling","disable shuffle"),("take this playlist off shuffle","disable shuffle"),
 ("put the current song on repeat","enable repeat"),("loop this song in spotify","enable repeat"),("turn off repeat","disable repeat"),
 ("save this song in my favorites","add to liked songs asks"),("add this to my liked songs","add to liked songs asks"),("remove this song from my library","remove from liked songs asks"),("unlike this song","remove from liked songs asks"),
 ("hide the member list","hide member list"),("could you show the lyrics panel please","show lyrics panel"),("show the chat panel","show chat panel asks"),
 ("mute mic","mute 'mic/aux'=on"),("unmute my microphone","mute 'mic/aux'=off"),("mute the desktop audio","mute 'desktop audio'=on"),
 // Not this kind of request, or not one at all.
 ("repeat that",null),("repeat it",null),("I put this on repeat yesterday",null),("don't put this on shuffle",null),("if it is on shuffle turn it off",null),("is shuffle on?",null),("keep this song",null),("add this song",null),
 ("put this song on repeat and shuffle",null),("save this",null),("save this file to my library",null),("show me the way",null),("shuffle",null)})Is(Pair(said),want,said);
// A name that sells or deletes stays a question, whatever stands around it.
Is(Pair("show the payment menu"),"show payment menu asks","show the payment menu");

// 3. "Mute" in a call is the person's own microphone.
var mix=M("MuteMixup","Of");var examine=M("SecondCheck","Examine");var step=T("SecondCheck+Step");
foreach(var (said,process,label,want) in new (string,string,string,string?)[]{
 ("completely mute a channel in Discord","discord","Mute","channel"),("mute this server","discord","Mute","server"),("mute him","discord","Mute","him"),("can you mute everyone","zoom","Mute","everyone"),("unmute the group","ms-teams","Unmute","group"),
 ("turn it down or mute the notifications","discord","Mute","notifications"),
 ("mute me","discord","Mute",null),("mute my mic in this channel","discord","Mute",null),("mute myself in the group call","teams","Mute",null),("mute this channel","discord","Mute Channel",null),("mute","discord","Mute",null),
 ("mute Anna","discord","Mute","Anna"),("please mute Anna and Ben","discord","Mute","Anna"),("mute that annoying kid for me","zoom","Mute","annoying kid"),("mute the call","teams","Mute","call"),
 ("mute it","discord","Mute",null),("mute, please","discord","Mute",null),("mute and deafen","discord","Mute",null),("mute while i eat","discord","Mute",null),("press the mute button","discord","Mute",null),("mute my audio","discord","Mute",null),("turn mute off","discord","Unmute",null),
 ("mute this tab","chrome","Mute",null),("leave the channel","discord","Mute",null)}){
 Is(mix.Invoke(null,[said,process,label]),want,said+" / "+label);
 var found=examine.Invoke(null,[said,Activator.CreateInstance(step,"click",label,"Button",process,""),null,"",false]);
 Is(P(found,"Why") as string=="mixup",want!=null,"second look: "+said+" / "+label);
 if(want!=null)Is(P(found,"Look")!.ToString(),"Stop","stops: "+said);
}

var chats=M("MuteMixup","ForChats");var named=M("SwitchPair","NamesTheMic");
foreach(string p in new[]{"slack","Skype","telegram","whatsapp.root"})Is(chats.Invoke(null,[p]),true,p+" can mute a chat");
foreach(string p in new[]{"discord","ms-teams","zoom","webexhost","teamspeak3","mumble","obs64"})Is(chats.Invoke(null,[p]),false,p+" has one Mute");
{
 var mine=(string[])P(read.Invoke(null,["mute my mic"]),"Wanted")!;var theirs=(string[])P(named.Invoke(read.Invoke(null,["mute my mic"]),[]),"Wanted")!;
 Is(mine.Contains("mute") && mine.Contains("mute mic"),true,"a plain Mute and Mute mic");Is(theirs.Length>0 && theirs.All(n=>n.Contains("mic")),true,"only names with the microphone in a messenger");
}

// 4. Music for Spotify.
var music=M("SpotifyPlay","Read");
foreach(var (said,front,want) in new (string,bool,string?)[]{
 ("play imagine dragons",true,"imagine dragons"),("i want to hear snow by red hot chili peppers",true,"snow by red hot chili peppers"),("play imagine dragons",false,null),("play imagine dragons on spotify",false,"imagine dragons"),
 ("play some songs by daft punk",true,"daft punk"),("put on the album called thriller please",true,"thriller"),
 ("play imagine dragons on youtube",true,null),("play this",true,null),("play the next song",true,null),("play my trance list",true,null),("play song from my trance list",true,null),("play a video about cats",true,null),("play a game",true,null),
 ("play music",true,null),("play it again",true,null),("play it louder",true,null),("play the movie dune",true,null),("play abba and then close spotify",true,null),("he wants to play guitar",true,null),("play",true,null)})Is(music.Invoke(null,[said,front]),want,said+(front?" (Spotify in front)":""));
Is(M("SpotifyPlay","Address").Invoke(null,["a&b://c?d"]),"spotify:search:a%26b%3A%2F%2Fc%3Fd","the words stay words in the address");

Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;
