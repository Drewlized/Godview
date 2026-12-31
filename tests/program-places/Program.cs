// What a request wants in a chat, mail or game program, and which button that is. Needs the folder of the built app: dotnet run -- <folder>
using System.Reflection;using System.Runtime.Loader;
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>File.Exists(Path.Combine(folder,n.Name+".dll"))?c.LoadFromAssemblyPath(Path.Combine(folder,n.Name+".dll")):null;
var app=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder,"Godview.dll"));
const BindingFlags All=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
MethodInfo M(string t,string n)=>app.GetType("DrewOrbit."+t,true)!.GetMethods(All).First(m=>m.Name==n);
object? P(object? o,string n)=>o?.GetType().GetProperty(n,All)!.GetValue(o);
int passed=0,failed=0;void Is(object? got,object? want,string what){if(Equals(got,want))passed++;else{failed++;Console.WriteLine($"FAIL {what}\n  got  {got??"null"}\n  want {want??"null"}");}}
var read=M("ProgramPlaces","Read");object? Read(string q,string p)=>read.Invoke(null,[q,p]);
string Pick(object? w,string kind,params string[] shown)=>w==null?"-":shown.Select(s=>(Name:s,Rank:(int)M("ProgramPlaces+Wish","Rank").Invoke(w,[kind,s])!)).Where(x=>x.Rank>0).OrderBy(x=>x.Rank).Select(x=>x.Name).FirstOrDefault()??"none";

// 1. The same words, the names of different programs.
foreach(var (q,p,kind,shown,want) in new (string,string,string,string[],string)[]{
 ("call anna","whatsapp.root","Button",["Video call","Voice call","Calls"],"Voice call"),("call anna","ms-teams","Button",["Video call","Audio call","Calls"],"Audio call"),("give mom a ring","telegram","Button",["Call","Calls"],"Call"),
 ("video call ben","ms-teams","Button",["Video call","Audio call"],"Video call"),("show my call history","slack","Button",["Call","Calls"],"Calls"),
 ("attach a photo","slack","Button",["Attach","Record video clip"],"Attach"),("send a file","telegram","Button",["Attach file","Send"],"Attach file"),
 ("leave the meeting","zoom","Button",["End meeting for all","Leave"],"Leave"),("hang up","ms-teams","Button",["Leave (Ctrl+Shift+H)"],"Leave (Ctrl+Shift+H)"),
 ("send this message","slack","Button",["Send now","Record video clip"],"Send now"),("delete this email","olk","Button",["Delete","Archive"],"Delete"),
 ("open my chat with anna","whatsapp.root","ListItem",["Ben, ok, 11:02","Anna Berger, see you tomorrow, 12:04"],"Anna Berger, see you tomorrow, 12:04"),("open the random channel","slack","TreeItem",["general","random"],"random"),
 ("launch rocket league","epicgameslauncher","Button",["Launch Fortnite","Launch Rocket League"],"Launch Rocket League"),("what's in my cart","epicgameslauncher","Hyperlink",["Cart","Add To Cart"],"Cart"),
 ("open the slack settings","slack","MenuItem",["Preferences","Profile"],"Preferences"),("who is in this meeting","zoom","Button",["Participants","Chat"],"Participants"),("mute my microphone","zoom","Button",["Mute, currently unmuted, Alt+A"],"Mute, currently unmuted, Alt+A"),("mute my mic","telegram","Button",["Mute","Mute notifications"],"none"),("find the email from my bank","olk","ComboBox",["Search"],"Search"),
 // A person is no button, and a list is no call.
 ("call anna","slack","ListItem",["Call"],"none"),("open my chat with an","whatsapp.root","ListItem",["Anna Berger"],"-")})
    Is(Pick(Read(q,p),kind,shown),want,p+": "+q);

// 2. What reaches others, costs money or is gone afterwards always asks, and it is never called a view.
foreach(string q in new[]{"show my face","turn my camera on","unmute me","call anna","ring mom","phone him","give her a call","start a call","video call ben","start a video call with him","start a huddle","join the meeting","start a new meeting","record this meeting","send a voice message","send it","send this message","post it",
 "share my screen","present my screen","leave the call","hang up","reply to this email","answer everyone","forward this mail","delete this chat","delete this email","get rid of this message","block this person","sign me out","log out","buy this game","buy it","install it","download the game","get the free game","add this to the cart"}){
    var w=Read(q,"slack");Is(P(w,"Asks"),true,"asks: "+q);Is(P(w,"Shows"),false,"no view: "+q);
}
// 3. Nothing that only shows can fit a button that acts.
var acting=new[]{"Call","Voice call","Video call","Audio call","Send","Send now","Reply","Reply all","Forward","Delete","Delete chat","Block","Clear chat","Leave","Leave group","Join","New meeting","Record","Share","Share screen","Buy","Buy now","Get","Install","Add to cart","Play","Launch","Sign out","Log out","End meeting for all","Mute","Unmute","Start Video","Post","Accept","Decline","Invite","Submit","Pay","Checkout","Turn camera on","Report","Uninstall","Remove"};
foreach(string q in new[]{"show my calls","show me the stories","open starred messages","what did i save","open the archived chats","show the threads","open my direct messages","what did i miss","show my notifications","show my calendar","show my contacts","who is online","who is in this call","open the chat","show my files",
 "show only unread chats","search in this chat","search for a game","open my drafts","open the sent mail","open the spam folder","open the trash","open my inbox","show my wishlist","open the cart","open my library","go to the store","show my downloads","show me game pass","play a game from the cloud","read the news","go home","open slack settings","show his profile","open the menu","go back","add an emoji","attach a photo","write a new email","write to someone new"}){
    var w=Read(q,"slack");Is(P(w,"Shows"),true,"a view: "+q);Is(Pick(w,"Button",acting),"none","fits nothing that acts: "+q);
}
// 4. Talk, other programs and other jobs.
foreach(string q in new[]{"call it a day","call me later","call an ambulance","call of duty","ring ring","i called anna","tell anna to call me","don't call anna","never send it","how do i call someone","why did he leave the meeting","send it to anna","delete the message from anna","delete everything","leave the channel","leave the group",
 "open settings","search for shoes online","open my chat with anna in discord","show my games in steam","call anna and send it","it","open it","open the last file","share this","who is it","he said call anna","show the desktop"})Is(Pick(Read(q,"slack"),"Button",acting),Read(q,"slack")==null?"-":"none","left alone: "+q);
foreach(string p in new[]{"chrome","msedge","explorer","notepad","excel","","systemsettings"})Is(Read("call anna",p),null,"not in "+p);
foreach(var (q,who) in new[]{("call anna","anna"),("give anna a ring","anna"),("call anna on video","anna"),("call her",""),("start a call",""),("call anna berger","anna berger")})Is(P(Read(q,"slack"),"Who"),who,"who: "+q);
// 5. A menu that is only unfolded.
foreach(string menu in new[]{"Own","This"}){var w=M("ProgramPlaces","Opener").Invoke(null,[Enum.Parse(app.GetType("DrewOrbit.ProgramPlaces+Menu")!,menu)]);Is(Pick(w,"Button",acting),"none","the menu "+menu+" is no act");Is(Pick(w,"Button",["User Settings"]),"none","user settings are no menu");}
Is(Pick(M("ProgramPlaces","Opener").Invoke(null,[Enum.Parse(app.GetType("DrewOrbit.ProgramPlaces+Menu")!,"Own")]),"Button",["User: Drew"]),"User: Drew","the menu of a person");

// 6. A folder and a command with the same name: only the folder in a list opens without a question.
var harmless=M("ProgramPlaces","Harmless");
foreach(var (q,label) in new[]{("open my junk mail","Junk"),("show the spam","Spam"),("open the trash","Trash"),("show the bin","Bin"),("show the deleted mails","Deleted"),("show only unread mails","Unread")})foreach(var (kind,free) in new[]{("Button",false),("MenuItem",false),("SplitButton",false),("TabItem",true),("TreeItem",true),("ListItem",true)}){
    if(label=="Unread" && kind is "TreeItem" or "ListItem")continue;
    Is(harmless.Invoke(null,[Read(q,"olk"),kind,label]),free,$"{q}: {kind} {label}");
}
foreach(string kind in new[]{"Button","MenuItem"})Is(Pick(Read("show archived chats","whatsapp.root"),kind,"Archive chats"),"none","archiving is no view");
Is(Pick(Read("show archived chats","whatsapp.root"),"Button","Archived"),"Archived","the archive itself");
foreach(string q in new[]{"call mom tomorrow","call mom later","ring Anna tonight","video call ben at 5","start a meeting in an hour","send it later","join the meeting on monday","phone dad next week"})Is(Read(q,"slack"),null,"for later: "+q);
Is(P(Read("what meetings do i have tomorrow","ms-teams"),"Shows"),true,"tomorrow's meetings can be looked at now");
foreach(string q in new[]{"start it","play this","run that"}){Is(Read(q,"slack"),null,"no game in a chat program: "+q);Is(Pick(Read(q,"epicgameslauncher"),"Button","Launch"),"Launch","a game: "+q);}

Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;
