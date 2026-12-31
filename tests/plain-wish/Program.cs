// The wish inside a long sentence, and buttons asked for in other words. Needs the folder of the built app: dotnet run -- <folder> [sentences.txt]
using System.Collections;using System.Reflection;using System.Runtime.Loader;
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>File.Exists(Path.Combine(folder,n.Name+".dll"))?c.LoadFromAssemblyPath(Path.Combine(folder,n.Name+".dll")):null;
var app=AssemblyLoadContext.Default.LoadFromAssemblyPath(Directory.GetFiles(folder,"*.dll").First(f=>Path.GetFileName(f) is "Godview.dll" or "DrewOrbit.dll"));
const BindingFlags All=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
MethodInfo M(string type,string name)=>app.GetType("DrewOrbit."+type,true)!.GetMethods(All).First(m=>m.Name==name);
var wish=M("SeveralThings","Wish");var every=M("SeveralThings","Everyday");var of=M("PlainWish","Of");
Func<string,string?> apps=s=>System.Text.RegularExpressions.Regex.Match(s,"^open (chrome|spotify|discord|steam|obs|vlc)$") is {Success:true} m?m.Groups[1].Value:null;
string? Wish(string s)=>(string?)wish.Invoke(null,[s,apps]);string? Every(string s)=>(string?)every.Invoke(null,[s,apps]);
if(args.Length>1){foreach(var s in File.ReadLines(args[1]))if((Wish(s)??Every(s)) is {} w)Console.WriteLine(s+"\n    → "+w);return 0;}
int passed=0,failed=0;void Is(string? got,string? want,string what){if(got==want)passed++;else{failed++;Console.WriteLine($"FAIL {what}\n  got  {got}\n  want {want}");}}
foreach(var (said,want) in new (string,string?)[]{
 ("Can you save this webpage I'm looking at to bookmarks bar so I can come back to it later?","save this webpage to bookmarks bar"),
 ("Can you make my computer bring back the last tab I shut down?","bring back the last tab I shut down"),
 ("My screen is so bright and my eyes hurt. Could you turn the brightness down?","turn the brightness down"),
 ("Hey, could you please mute the sound because my mom is calling",null),
 ("help me to mute my speaker","mute my speaker"),
 // Something would be lost, or it isn't one clear wish.
 ("Can you open Chrome so I can read, and then close Spotify?",null),("Open Spotify. I want to hear jazz.",null),("Could you turn the volume down? Can you also open Chrome?",null),
 ("Can you not close this tab because I need it",null),("Don't mute the sound so I can hear it",null),("Can you mute the sound when the call starts so nobody hears it",null),
 // What is beside the wish tells which one, how much, or that it was a joke.
 ("Please close the window. It's the one on the left.",null),("Can you close the tab? The second one is the wrong one.",null),("Can you lower the volume so it is at 20 percent",null),("Turn the volume down so that it's at 10",null),
 ("Please go back, I'm reading the last page",null),("Please go back I'm reading the last page",null),("Can you mute? That was a joke.",null),
 ("Snap a photo of the current scene, save it as 'x.png', and put it on the Desktop, please.",null),("My brother said could you turn the volume down",null),
 ("I asked him. Could you turn the volume down, he said, because it's loud.",null),("Can you write that I am late because of the traffic?",null),("Can you tell me why the sound is so low?",null)})Is(Wish(said),want,said);
foreach(var (said,want) in new (string,string?)[]{("turn the music volume up","turn the volume up"),("turn up the music","turn the volume up"),("turn the music down a bit","turn the volume down a bit"),("unmute the headphones","unmute the sound"),("mute mic","mute my microphone"),("unmute microphone","unmute my microphone"),
 ("the music is up",null),("turn the music on",null),("mute my mic",null),("the speakers are muted",null),("I like the music up",null)})Is(Every(said),want,said);
// Buttons
var read=M("NamedPress","Read");var find=M("NamedPress","Find");
int Hits(string said,bool browser,params string[] labels){
 var ask=read.Invoke(null,[said]);if(ask==null)return -1;
 var list=new List<(string Kind,string Label)>();foreach(var l in labels){var p=l.Split(':',2);list.Add((p[0],p[1]));}
 var got=(int[])find.Invoke(null,[ask,list,browser])!;return got.Length;}
void Press(string said,int want,bool browser,params string[] labels)=>Is(Hits(said,browser,labels).ToString(),want.ToString(),said+" in "+string.Join("|",labels));
Press("add this to my wishlist",1,true,"Button:Add to your wishlist","Button:Add to Cart");Press("add this to my cart",1,true,"Hyperlink:Add to Cart");Press("go to the community",1,true,"Hyperlink:COMMUNITY","Hyperlink:STORE");
Press("open cats",0,true,"Hyperlink:Cats");Press("community",0,true,"Hyperlink:Community");Press("save this song",0,true,"Button:Save");Press("add this",0,true,"Button:Add");
Press("add a song to my playlist",0,true,"Button:Add to playlist");Press("share my screen",1,false,"Button:Share screen");Press("use the eraser",1,false,"Button:Eraser");
foreach(string s in new[]{"put this playlist on shuffle","play my music on shuffle"}){Press(s,1,true,"Button:Enable shuffle","Button:Enable repeat");Press(s,1,true,"Button:Disable shuffle");Press(s,0,true,"Hyperlink:Shuffle");}
Press("put the current song on repeat",1,true,"Button:Enable repeat","Button:Repeat after me");Press("put this song on my playlist",0,true,"Button:Repeat");Press("repeat the current song",1,false,"Button:Repeat");
var tells=M("NamedPress","Tells");foreach(var (label,want) in new (string,string)[]{("Enable shuffle","False"),("Disable repeat","True"),("Enable repeat one","True"),("Shuffle",""),("Enable payments","")})Is(tells.Invoke(null,[label])?.ToString()??"",want,label+" tells its state");
var back=M("NamedPress","Reversible");foreach(var (label,want) in new (string,string)[]{("Enable shuffle","True"),("Repeat","True"),("Enable payments","False"),("Shuffle and buy","False")})Is(back.Invoke(null,["Button",label,"click "+label.ToLowerInvariant(),false,"chrome",true])!.ToString()!,want,label+" on a page can be taken back");
// Skills that never ran: only a press that can be taken back or opens something, by the shared rules
var book=app.GetType("DrewOrbit.SkillBook",true)!;var one=M("OnePress","May");
var skills=((IEnumerable)book.GetProperty("All",All)!.GetValue(null)!).Cast<object>().ToArray();var mode=app.GetType("DrewOrbit.SkillMode",true)!;
string Id(object s)=>(string)s.GetType().GetProperty("Id",All)!.GetValue(s)!;bool One(object s,string m)=>(bool)one.Invoke(null,[s,Enum.Parse(mode,m)])!;
var may=skills.Where(s=>One(s,"Do")).Select(Id).ToHashSet();
foreach(var yes in new[]{"discord.mute","discord.deafen"})Is(may.Contains(yes).ToString(),"True",yes+" may run when its button shows");
foreach(var no in new[]{"discord.leave","discord.camera-on","obs.stream","obs.vcam-start"})Is(may.Contains(no).ToString(),"False",no+" goes the old way");
Is(skills.Any(s=>One(s,"Maybe")||One(s,"Explain")).ToString(),"False","never on a guess");
// The press is all that was asked, not the beginning of a longer job, and no remark.
var whole=M("OnePress","Whole");bool All1(string said,string id)=>(bool)whole.Invoke(null,[said,skills.First(s=>Id(s)==id)])!;
foreach(var (said,id) in new[]{("open filters","obs.filters"),("show me the comments","docs.comments"),("can you open the settings","discord.settings"),("deafen me","discord.deafen"),("turn my mic back on","discord.unmute"),("stop hearing everyone","discord.deafen"),("let me hear them again","discord.undeafen"),("kill the mic","discord.mute"),("turn off autoplay","youtube.autoplay-off"),("show the quick analysis","excel.quick-analysis")})Is(All1(said,id).ToString(),"True",said);
foreach(var (said,id) in new[]{("add a noise gate to my mic","obs.filters"),("cut out the green screen","obs.filters"),("what did people comment","docs.comments"),("analyze this data","excel.quick-analysis"),("mic back on","discord.unmute"),("can you hear them","discord.undeafen"),("can you still hear everyone","discord.undeafen")})Is(All1(said,id).ToString(),"False",said);
foreach(var id in new[]{"handbrake.video","handbrake.dimensions","handbrake.subtitles"})if(skills.Any(s=>Id(s)==id))foreach(var said in new[]{"make this video smaller","rotate the video","burn in the subtitles"})Is(All1(said,id).ToString(),"False",said);
if(Environment.GetEnvironmentVariable("SHOW")!=null)Console.WriteLine(string.Join("\n",may.Order()));
Console.WriteLine($"Plain wish checks: {passed} passed, {failed} failed.");return failed==0?0:1;
