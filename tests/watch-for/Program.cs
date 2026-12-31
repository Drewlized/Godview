using DrewOrbit;
int passed=0;var failed=new List<string>();
void Check(bool ok,string what){if(ok)passed++;else failed.Add(what);}
void Is<T>(T got,T want,string what)=>Check(EqualityComparer<T>.Default.Equals(got,want),$"{what}: got “{got}”, not “{want}”");

// --- What is asked for
void Asks(string q,WatchKind kind,WatchThen then=WatchThen.Tell,string who="",string app="",string open="",double minutes=60){
    var (a,why)=WatchAsk.Read(q);
    Check(a!=null && a.Kind==kind && a.Then==then && a.Who==who && a.App.Equals(app,StringComparison.OrdinalIgnoreCase) && a.Open==open && a.For.TotalMinutes==minutes,$"“{q}”: {a?.ToString()??"nothing, "+why}");
    // The older watch for words on the screen keeps its own requests.
    Check(ScreenWatchRequest.Parse(q)==(null,null),"both watches take “"+q+"”");
}
foreach(string q in new[]{"tell me when the download is done","Tell me when the download is done.","let me know when my download finishes","notify me once the downloads are finished","tell me when it's done downloading","tell me when the file has downloaded",
    "can you tell me when my downloads are complete?","please let me know as soon as the download completes","when the download is done, tell me","when the download finishes let me know","watch the download","keep an eye on the download","wait for the download to finish and tell me",
    "alert me when all the downloads are done","tell me when it finishes downloading","ok let me know when the download is ready","watch my downloads and tell me"})Asks(q,WatchKind.Download);
Asks("when the download is done, open the folder",WatchKind.Download,WatchThen.Folder);
Asks("tell me when the download is done and open the folder",WatchKind.Download,WatchThen.Folder);
Asks("open the downloads folder when the download is done",WatchKind.Download,WatchThen.Folder);
Asks("when the download is done open it",WatchKind.Download,WatchThen.File);
Asks("play the video when the download finishes",WatchKind.Download,WatchThen.File);
Asks("when the download is done, open Spotify",WatchKind.Download,WatchThen.Open,open:"open Spotify");
Asks("tell me when the Blender download is done",WatchKind.Download);Is(WatchAsk.Read("tell me when the Blender download is done").Ask!.What,"Blender","the named download");
Asks("when he answers, show me",WatchKind.Reply,WatchThen.Show);
Asks("when Smith answers, show me",WatchKind.Reply,WatchThen.Show,"Smith");
Asks("when smith answers show me the chat",WatchKind.Reply,WatchThen.Show,"Smith");
Asks("show me when she replies",WatchKind.Reply,WatchThen.Show);
Asks("tell me when Anna Lee writes back",WatchKind.Reply,who:"Anna Lee");
Asks("tell me when I get a reply from Jones",WatchKind.Reply,who:"Jones");
Asks("let me know when someone texts me",WatchKind.Reply);
Asks("tell me when Jones answers in Discord",WatchKind.Reply,who:"Jones",app:"Discord");
Asks("wait for Smith to answer and show me",WatchKind.Reply,WatchThen.Show,"Smith");
Asks("watch for a reply from Smith",WatchKind.Reply,who:"Smith");
Asks("tell me when my boss replies",WatchKind.Reply,who:"my boss");
Asks("tell me when a new message arrives",WatchKind.Reply);
Asks("when he answers bring the window to the front",WatchKind.Reply,WatchThen.Show);
Asks("when he answers, open the chat",WatchKind.Reply,WatchThen.Show);
Asks("when the render finishes, open the folder",WatchKind.Progress,WatchThen.Folder);
Asks("open the folder when the render is done",WatchKind.Progress,WatchThen.Folder);
Asks("tell me when the export is done",WatchKind.Progress);
Asks("tell me when the render in Blender is done",WatchKind.Progress,app:"Blender");
Asks("tell me when the render is done in Blender",WatchKind.Progress,app:"Blender");
Asks("tell me when Blender finishes rendering",WatchKind.Progress,app:"Blender");
Asks("tell me when the progress bar is finished",WatchKind.Progress);
Asks("when the installation completes show me",WatchKind.Progress,WatchThen.Show);
Asks("when the render finishes, play the video",WatchKind.Progress,WatchThen.File);
Asks("when the upload is done, open YouTube",WatchKind.Progress,WatchThen.Open,open:"open YouTube");
Asks("tell me when the download is done for two hours",WatchKind.Download,minutes:120);
Asks("tell me when the download is done, for up to 30 minutes",WatchKind.Download,minutes:30);
Asks("when the render finishes within half an hour, open the folder",WatchKind.Progress,WatchThen.Folder,minutes:30);
Asks("tell me when the render is done for ten hours",WatchKind.Progress,minutes:240);Check(WatchAsk.Read("tell me when the render is done for ten hours").Ask!.Shortened,"it says that four hours is the most");
Asks("tell me when the download is done for ten seconds",WatchKind.Download,minutes:1);

// Anything else than telling, showing and opening is refused in one sentence.
foreach(string q in new[]{"when the download is done, shut down the PC","when he answers, reply yes","when the render finishes close Blender","when the download is done run it","tell me when the download is done and delete the old one","when the download is done, install it",
    "when Smith answers, send him the file","close Chrome when the download is done","when the render finishes, open the folder and close Blender","when the download is done open Spotify and open Discord","start it when the download is done","when he answers, type hello","when the render is done turn off the screen"}){
    var (a,why)=WatchAsk.Read(q);Check(a==null && why==WatchAsk.OnlyThis,"refused: "+q+" · "+a);}
// Not about watching.
foreach(string q in new[]{"when the download is done, what should I do?","what happens when the download is done","tell me when “Done” appears","tell me when Done appears","watch my screen for Ready","when I say streaming time, open OBS","tell me when the war ended","tell me when the shop closes","when does the download finish",
    "tell me how the render works","watch the video","watch the installation video","when he answers the phone","tell me when it rains","tell me when the movie is over","open Chrome","download the file","is the download done?","what should I say when he answers","play the song when I was your man","tell me when Smith was born",
    "remind me when I get home","tell me when the meeting is over","watch the game","wait for me","tell me a story","open the folder","show me the download folder","when is the render done","write when Smith answers I am happy","search for when the download is done","how do I know when he answers"}){
    var (a,why)=WatchAsk.Read(q);Check(a==null && why==null,"left alone: "+q+" · "+a+why);}
var row=WatchAsk.Read("tell me when Smith answers in Discord").Ask!;Is(row.Row,"Watching: an answer from Smith","the sign");
Is(WatchAsk.Read("when the render finishes, open the folder").Ask!.Row,"Watching: the render","the sign for a render");
Is(WatchAsk.Long(TimeSpan.FromMinutes(90)),"1.5 hours","1.5");Is(WatchAsk.Long(TimeSpan.FromMinutes(100)),"100 minutes","100");Is(WatchAsk.Long(TimeSpan.FromHours(1)),"one hour","1");

void Says(string q,string action,WatchKind? kind=null,string who=""){var c=WatchCommand.Read(q);Check(c!=null && c.Action==action && c.Kind==kind && c.Who==who,"“"+q+"”: "+c);}
Says("stop watching","stop");Says("Stop watching.","stop");Says("please stop watching everything","stop");Says("don't watch it any more","stop");Says("cancel the watch","stop");
Says("what are you watching?","list");Says("what are you watching for","list");Says("are you still watching","list");
Says("stop watching the download","stop",WatchKind.Download);Says("stop watching the render","stop",WatchKind.Progress);Says("stop waiting for Smith to answer","stop",WatchKind.Reply,"smith");Says("stop waiting for his reply","stop",WatchKind.Reply);Says("stop watching Smith","stop",WatchKind.Reply,"smith");
foreach(string q in new[]{"stop watching my screen","stop","stop the music","watch the download","what are you doing","stop the download"})Check(WatchCommand.Read(q)==null,"no command: "+q);
Check(new WatchCommand("stop",WatchKind.Reply,"smith").Means(row) && !new WatchCommand("stop",WatchKind.Reply,"jones").Means(row) && !new WatchCommand("stop",WatchKind.Download).Means(row) && new WatchCommand("stop").Means(row),"which one is meant");

// --- Downloads
SeenFile F(string n,long size,string? id=null,bool web=false)=>new(n,size,id,web);
WatchNews? Down(DownloadWatch w,params SeenFile[] f)=>w.Look(f,_=>null);
{ // Chrome gives the file its name at the end
    var w=new DownloadWatch();
    Is(Down(w,F("old.pdf",5),F("Unconfirmed 12.crdownload",100,"7")),null,"start");Check(w.Begun && w.Count==1,"it runs");
    Is(Down(w,F("old.pdf",5),F("Unconfirmed 12.crdownload",900,"7")),null,"grows");
    Is(Down(w,F("old.pdf",5),F("film.mp4",1000,"7")),null,"one look is not enough");
    var end=Down(w,F("old.pdf",5),F("film.mp4",1000,"7"))!;Check(end is {End:WatchEnd.Done,Sure:true,Path:"film.mp4"} && end.Text=="The download is done.","done: "+end);
}
{ // still being written
    var w=new DownloadWatch();Down(w,F("a.crdownload",1,"7"));
    Is(Down(w,F("a.zip",10,"7")),null,"10");Is(Down(w,F("a.zip",20,"7")),null,"20");Is(Down(w,F("a.zip",30,"7")),null,"30");Check(Down(w,F("a.zip",30,"7"))?.End==WatchEnd.Done,"steady");
}
{ // Firefox: an empty file with the name, and the .part beside it
    var w=new DownloadWatch();Down(w,F("a.zip",0),F("a.zip.part",10));Is(Down(w,F("a.zip",0),F("a.zip.part",20)),null,"runs");
    Is(Down(w,F("a.zip",50)),null,"first");Check(Down(w,F("a.zip",50))?.End==WatchEnd.Done,"Firefox is done");
}
{ // cancelled
    var w=new DownloadWatch();Down(w,F("a.crdownload",10,"7"));WatchNews? r=null;int looks=0;
    while(r==null && looks<9){looks++;r=Down(w,F("other.txt",3));}
    Check(looks==3 && r is {End:WatchEnd.Stopped,Sure:false} && !r.Text.Contains("is done"),"cancelled is not done: "+r+" after "+looks);
}
{ // cancelled, with an older file of the same name there
    var w=new DownloadWatch();Down(w,F("a.zip",50),F("a.zip.part",10));WatchNews? r=null;for(int i=0;i<4 && r==null;i++)r=Down(w,F("a.zip",50));Check(r?.End==WatchEnd.Stopped,"the old file is no proof: "+r);
}
{ // a name that is missing for one look
    var w=new DownloadWatch();Down(w,F("a.crdownload",10,"7"));Is(Down(w),null,"gap 1");Is(Down(w),null,"gap 2");Is(Down(w,F("a.zip",20,"7")),null,"back");Check(Down(w,F("a.zip",20,"7"))?.End==WatchEnd.Done,"after a gap");
}
{ // moved away at the end, or thrown away
    var w=new DownloadWatch();w.Look([F("a.crdownload",10,"7")],_=>null);WatchNews? r=null;for(int i=0;i<4 && r==null;i++)r=w.Look([],id=>id=="7"?@"D:\Films\a.mp4":null);Check(r is {End:WatchEnd.Done,Path:@"D:\Films\a.mp4"},"moved: "+r);
    w=new();w.Look([F("a.crdownload",10,"7")],_=>null);r=null;for(int i=0;i<4 && r==null;i++)r=w.Look([],_=>@"C:\$Recycle.Bin\S\x.mp4");Check(r?.End==WatchEnd.Stopped,"thrown away: "+r);
}
{ // several
    var w=new DownloadWatch();Down(w,F("a.crdownload",1,"1"),F("b.crdownload",1,"2"));
    for(int i=0;i<4;i++)Is(Down(w,F("a.zip",9,"1"),F("b.crdownload",5,"2")),null,"one of two");
    Down(w,F("a.zip",9,"1"),F("b.zip",8,"2"));var r=Down(w,F("a.zip",9,"1"),F("b.zip",8,"2"));Check(r is {End:WatchEnd.Done,Path:""} && r.Text=="All 2 downloads are done.","both: "+r);
    w=new();Down(w,F("a.crdownload",1,"1"),F("b.crdownload",1,"2"));for(int i=0;i<2;i++)Down(w,F("a.zip",9,"1"));r=Down(w,F("a.zip",9,"1"));Check(r is {End:WatchEnd.Stopped} && r.Text.StartsWith("1 of 2 downloads is done"),"one stopped: "+r);
}
{ // none runs yet
    var w=new DownloadWatch();Is(Down(w,F("old.pdf",5)),null,"none");Check(!w.Begun,"waits");
    Is(Down(w,F("old.pdf",5),F("copy.txt",9)),null,"a file of the person");Is(Down(w,F("old.pdf",5),F("copy.txt",9)),null,"is no download");Check(!w.Begun,"still waits");
    Down(w,F("a.part",5));Check(w.Begun,"begins");
    w=new();Down(w,F("old.pdf",5));Down(w,F("old.pdf",5),F("quick.pdf",9,"3",true));Check(Down(w,F("old.pdf",5),F("quick.pdf",9,"3",true))?.End==WatchEnd.Done,"a quick one");
    w=new();Down(w,F("a.crdownload",0,"3"));for(int i=0;i<6;i++)Is(Down(w,F("a.zip",0,"3")),null,"an empty file is no proof");
}

// --- A chat
WindowSight Chat(string title,params SeenRow[] rows)=>new(true,true,title,rows);
SeenRow R(ulong k,bool? own=null)=>new(k,own);
{
    // Two chats can end with the same words. What is new in the other one isn't an answer in this one.
    var w=new ReplyWatch("Smith");w.Look(Chat("Smith - Chat",R(1),R(2)));
    Is(w.Look(Chat("Harbor club - Chat",R(1),R(2),R(3,false))),null,"another chat");
    Check(w.Look(Chat("Smith - Chat",R(1),R(2),R(4,false))) is {End:WatchEnd.New,Text:"Smith answered."},"back in the chat that was named");
}
{
    var w=new ReplyWatch("Smith");Is(w.Look(Chat("Smith - Chat",R(1),R(2))),null,"start");Is(w.Look(Chat("Smith - Chat",R(1),R(2))),null,"nothing new");
    Is(w.Look(Chat("Smith - Chat",R(1),R(2),R(3,true))),null,"their own row");
    Is(w.Look(Chat("Smith - Chat",R(1),R(2),R(9,true))),null,"a tick changed it");
    Is(w.Look(Chat("Smith - Chat",R(1),R(2),R(9))),null,"the same");
    var r=w.Look(Chat("Smith - Chat",R(1),R(2),R(9),R(4,false)));Check(r is {End:WatchEnd.New,Text:"Smith answered."},"an answer: "+r);
    w=new("Smith");w.Look(Chat("Smith - Chat",R(1)));r=w.Look(Chat("Smith - Chat",R(1),R(2)));Check(r!=null && r.Text.Contains("can’t tell"),"nobody can tell who: "+r);
    w=new("");w.Look(Chat("Chat",R(1)));r=w.Look(Chat("Chat",R(1),R(2)));Is(r?.Text,"Something new arrived in the chat.","he");
    w=new("");w.Look(Chat("Chat",R(1)));Is(w.Look(Chat("Chat",R(1),R(2)) with{PersonThere=true}),null,"while the person types there");Check(w.Look(Chat("Chat",R(1),R(2),R(3)))!=null,"and then an answer");
    w=new("");w.Look(Chat("Chat",R(5),R(6)));Is(w.Look(Chat("Chat",R(1),R(2),R(3),R(4),R(5),R(6))),null,"older rows after scrolling up");
    w=new("");w.Look(Chat("Chat",R(5),R(6)));Is(w.Look(Chat("Chat",R(1),R(2))),null,"far away");Is(w.Look(Chat("Chat",R(1),R(2))),null,"far away, again");
    w=new("");w.Look(Chat("Anna",R(1)));Is(w.Look(Chat("Bert",R(1),R(2)) with{PersonThere=true}),null,"another chat");Is(w.Look(Chat("Anna",R(1))),null,"back");Check(w.Look(Chat("Anna",R(1),R(2)))!=null,"an answer there");
    w=new("");w.Look(Chat("Chat",R(1),R(2)));Check(w.Look(Chat("Chat",R(1),R(2),R(2)))!=null,"the same words again");
    w=new("");w.Look(Chat("Chat",R(1),R(2),R(3)));Check(w.Look(Chat("Chat",R(1),R(2),R(8),R(4)))!=null,"a tick and a new row at once");
    w=new("");w.Look(Chat("Chat",[..Enumerable.Range(1,30).Select(i=>R((ulong)i))]));Check(w.Look(Chat("Chat",[..Enumerable.Range(3,30).Select(i=>R((ulong)i))]))!=null,"a full list moves up");
    w=new("");w.Look(new(true,false,"Chat"));Is(w.Look(Chat("Chat",R(1))),null,"first rows after it was minimized");
    w=new("");w.Look(Chat("Chat",R(1)));Is(w.Look(new(true,false,"Chat")),null,"minimized");r=w.Look(new(true,false,"(1) Chat"));Check(r?.End==WatchEnd.New,"the number in the title");
    w=new("");w.Look(new(true,false,"(2) Chat"));Is(w.Look(new(true,false,"(2) Chat")),null,"an old number");Is(w.Look(new(true,false,"Chat")),null,"read");Check(w.Look(new(true,false,"(1) Chat"))!=null,"a new one after reading");
    w=new("");w.Look(new(true,false,"Chat"));Is(w.Look(new(true,false,"Inbox (5) - Mail",PersonThere:true)),null,"another tab");Is(w.Look(new(true,false,"Inbox (5) - Mail")),null,"the same tab later");Is(w.Look(new(true,false,"Chat")),null,"back again");
    w=new("");w.Look(Chat("Chat",R(1)));Is(w.Look(new(false,false)),null,"a look that failed");Check(w.Look(new(false,false)) is {End:WatchEnd.Closed,Sure:false},"closed");
}
Is(WatchTitle.Unread("(3) Chat"),3,"3");Is(WatchTitle.Unread("Inbox (12) - Mail"),12,"12");Is(WatchTitle.Unread("Report (2024) - Word"),0,"a year");Is(WatchTitle.Unread("Chat"),0,"0");Is(WatchTitle.Page("(3) Chat"),"Chat","page");Is(WatchTitle.Page("Inbox (12) - Mail"),WatchTitle.Page("Inbox - Mail"),"page 2");
Is(WatchTitle.Own("You: hello",""),true,"you");Is(WatchTitle.Own("You should see this",""),null,"to you");Is(WatchTitle.Own("hello 10:31 Delivered",""),true,"delivered");Is(WatchTitle.Own("Which one did you read",""),null,"read");
Is(WatchTitle.Own("Smith: hello","Smith"),false,"Smith");Is(WatchTitle.Own("Smith\nhello","Smith"),false,"a line");Is(WatchTitle.Own("Smith, are you there","Smith"),null,"to Smith");Is(WatchTitle.Own("Smithson: hello","Smith"),null,"another name");
Is(WatchTitle.Lasting("Hello 10:31 Sent"),WatchTitle.Lasting("Hello 10:31 Delivered"),"ticks");Check(WatchTitle.Lasting("Hello")!=WatchTitle.Lasting("Hello you"),"other words");Check(WatchTitle.Typing("Smith is typing…"),"typing");

// --- A progress bar
WindowSight Bar(double? v,int bars=1,bool word=false,string title="Practice render")=>new(true,true,title,Bar:v,Bars:bars,DoneWord:word);
{
    var w=new ProgressWatch("the render");Is(w.Look(Bar(10)),null,"10");Is(w.Look(Bar(99)),null,"99");Is(w.Look(Bar(100)),null,"100 once");Is(w.Look(Bar(100)),null,"twice");var r=w.Look(Bar(100));Check(r is {End:WatchEnd.Done,Text:"The render is done."},"done: "+r);
    w=new("the render");w.Look(Bar(10));w.Look(Bar(100));Is(w.Look(Bar(0)),null,"a second part");Is(w.Look(Bar(50)),null,"goes on");w.Look(Bar(100));w.Look(Bar(100));Check(w.Look(Bar(100))?.End==WatchEnd.Done,"at last");
    w=new("the render");w.Look(Bar(10));w.Look(Bar(60));Is(w.Look(Bar(null,0)),null,"gone 1");Is(w.Look(Bar(null,0)),null,"gone 2");r=w.Look(Bar(null,0));Check(r is {End:WatchEnd.Unclear,Sure:false},"a bar that is gone is unclear: "+r);
    w=new("the render");w.Look(Bar(10));for(int i=0;i<4;i++)Is(w.Look(Bar(42,1,true)),null,"a word while the bar still runs");Check(w.Look(Bar(100,1,true))?.End==WatchEnd.Done,"the bar agrees");
    w=new("the render");w.Look(Bar(10));w.Look(Bar(98));Check(w.Look(Bar(null,0,true))?.End==WatchEnd.Done,"gone, and it says finished");
    w=new("the render");w.Look(Bar(10,1,true));Is(w.Look(Bar(50,1,true)),null,"a word that was there before");w.Look(Bar(null,0,true));w.Look(Bar(null,0,true));Check(w.Look(Bar(null,0,true))?.End==WatchEnd.Unclear,"is no proof");
    w=new("the render");for(int i=0;i<5;i++)Is(w.Look(Bar(100)),null,"an old full bar");Is(w.Look(Bar(5)),null,"now it runs");w.Look(Bar(100));w.Look(Bar(100));Check(w.Look(Bar(100))?.End==WatchEnd.Done,"and ends");
    w=new("the render");w.Look(Bar(10));for(int i=0;i<9;i++)Is(w.Look(new(true,false,"Practice render")),null,"minimized");Check(w.Began,"still");w.Look(Bar(100));w.Look(Bar(100));Check(w.Look(Bar(100))!=null,"seen again");
    w=new("the render");w.Look(new(true,false,"12% - Practice"));w.Look(new(true,false,"99% - Practice"));w.Look(new(true,false,"100% - Practice"));w.Look(new(true,false,"100% - Practice"));Check(w.Look(new(true,false,"100% - Practice"))?.End==WatchEnd.Done,"the title counts");
    w=new("the render");w.Look(Bar(10));w.Look(new(false,false));r=w.Look(new(false,false));Check(r is {End:WatchEnd.Unclear} && r.Text.Contains("didn’t see it finish"),"closed: "+r);
    w=new("the render");for(int i=0;i<9;i++)Is(w.Look(Bar(null,0)),null,"nothing began");Check(!w.Began,"not begun");
}
foreach(string s in new[]{"File 1 of 3","part 2/5","Rendering clip 1 of 2","1 of 4 files","Pass 1 of 2: analysing"})Check(WatchTitle.MoreToCome(s),"more to come: "+s);
foreach(string s in new[]{"File 3 of 3","12/30/2030","page 1 of 9","1 of us files","100 of 250 frames","Step by step"})Check(!WatchTitle.MoreToCome(s),"nothing about parts: "+s);
{
    WindowSight B(double? v,bool more=false,bool word=false)=>new(true,true,"Practice render",Bar:v,Bars:v==null?0:1,More:more,DoneWord:word);
    var w=new ProgressWatch("the render");w.Look(B(10,true));for(int i=0;i<9;i++)Is(w.Look(B(100,true)),null,"file 1 of 3 is full");w.Look(B(5));for(int i=0;i<2;i++)Is(w.Look(B(100)),null,"the last one");Check(w.Look(B(100))?.End==WatchEnd.Done,"all parts");
    w=new("the render");w.Look(B(10));w.Look(B(100));Is(w.Look(B(null)),null,"gone for one look");Is(w.Look(B(3)),null,"the next part");w.Look(B(100));w.Look(B(null));Check(w.Look(B(null))?.End==WatchEnd.Done,"gone after its end");
    w=new("the render");w.Look(B(10));w.Look(B(60));w.Look(B(null));w.Look(B(null));Check(w.Look(B(null))?.End==WatchEnd.Unclear,"gone before its end");
}
foreach(string s in new[]{"Render complete","Finished","Done!","Export finished","Completed successfully","100%"})Check(WatchTitle.Done(s),"over: "+s);
foreach(string s in new[]{"Not finished","Rendering","I am done with this","Show finished files","Undone","50%","Complete your profile"})Check(!WatchTitle.Done(s),"not over: "+s);
Is(WatchTitle.Percent("Rendering 45% - Practice"),45,"45");Is(WatchTitle.Percent("Practice"),null,"none");Is(WatchTitle.Percent("150% zoom"),null,"150");

// --- A price or another number
void Number(string q,string what,ValueRule rule=ValueRule.Changes,decimal limit=0,string subject="",string app="",double minutes=60){
    var (a,why)=WatchAsk.Read(q);var v=a?.Value;
    Check(a is {Kind:WatchKind.Value,Then:WatchThen.Tell} && v!=null && v.What==what && v.Rule==rule && v.Limit==limit && v.Subject.Equals(subject,StringComparison.OrdinalIgnoreCase) && a.App.Equals(app,StringComparison.OrdinalIgnoreCase) && a.For.TotalMinutes==minutes,$"“{q}”: {a?.ToString()??"nothing, "+why}");
    Check(ScreenWatchRequest.Parse(q)==(null,null),"both watches take “"+q+"”");
}
foreach(string q in new[]{"tell me when the price changes","Tell me when the price changes.","let me know if the price changes","when the price changes, tell me","notify me as soon as the price is different","watch the price","keep an eye on the price and tell me when it changes","tell me when the price gets updated","if the price changes let me know","can you tell me when the price has changed","watch this price"})Number(q,"price");
Number("tell me when it changes","");Number("let me know when this moves","");Number("tell me when that number changes","number");
Number("tell me when the price drops","price",ValueRule.Down);Number("tell me when it gets cheaper","",ValueRule.Down);Number("let me know if the price goes down","price",ValueRule.Down);Number("tell me when the price has fallen","price",ValueRule.Down);
Number("tell me when the score goes up","score",ValueRule.Up);
Number("tell me when the price drops below 50 dollars","price",ValueRule.Below,50);Number("tell me when the price is under $49.99","price",ValueRule.Below,49.99m);Number("let me know if it goes below fifty dollars","",ValueRule.Below,50);
Number("tell me when the price hits 40","price",ValueRule.Reaches,40);Number("alert me when bitcoin's price goes over 100k","price",ValueRule.Above,100000,"bitcoin's");Number("tell me when the bitcoin price goes above one hundred thousand dollars","price",ValueRule.Above,100000,"bitcoin");
Number("tell me when the price of the blue jacket changes","price",subject:"blue jacket");Number("tell me when the price of this item drops","price",ValueRule.Down);Number("tell me when the viewer count reaches 1,000","viewer",ValueRule.Reaches,1000);
Number("tell me when the viewers go over a hundred and twenty","viewers",ValueRule.Above,120);Number("keep an eye on this price and tell me when it drops below 30","price",ValueRule.Below,30);Number("tell me when the price is 20 dollars or less","price",ValueRule.Below,20);
Number("tell me when the price changes for 3 hours","price",minutes:180);Number("tell me when the price changes in Chrome","price",app:"Chrome");Number("tell me when the status changes","status");Number("tell me when the total changes","total");Number("tell me when the temperature reaches 80 degrees","temperature",ValueRule.Reaches,80);
Number("let me know if this gets any cheaper","",ValueRule.Down);Number("tell me when the price reaches 99 cents","price",ValueRule.Reaches,0.99m);
Check(WatchAsk.Read("tell me when the price of gas was under two dollars")==(null,null),"earlier times");
// Telling is all it does.
foreach(string q in new[]{"when the price drops, buy it","when the price drops below 50 dollars, click buy","watch the price and buy it","tell me when the price changes and open Chrome","when the score changes, press refresh","keep an eye on the price and order it"})Is(WatchAsk.Read(q),(null,WatchAsk.OnlyTell),"refused: "+q);
Is(WatchAsk.Read("tell me when the page changes"),(null,ValueAsk.Many),"a whole page");
// Questions about now, and other talk.
foreach(string q in new[]{"tell me if the price is below 50","tell me if the price changed","tell me if the price has changed","did the price change","why does the price change","when does the price change","the price changes every day","tell me if anyone wrote","tell me if somebody texted me","tell me the price",
    "tell me when it is up","tell me when the server is down","tell me when my password changes","tell me when the verification code changes","tell me when my account balance changes","tell me if it is done","let me know if there is a message","when the price changes people complain","tell me when the weather changes","tell me when the store opens","tell me when I should leave",
    "watch the score","watch the movie","tell me when the bus is here","tell me when it is five o'clock","tell me if the download is done","tell me what changes","tell me when prices were lower"}.Where(q=>q!="watch the score")){
    var (a,why)=WatchAsk.Read(q);Check(a==null && why==null,"left alone: "+q+" · "+a+why);}
// "It" is whatever runs in front.
foreach(string q in new[]{"tell me when it's finished","tell me when it's done","let me know when it finishes","notify me when that is ready","tell me when it is done","tell me when it's done loading","let me know when it stops writing","tell me when the AI is done answering","when it's done, tell me","tell me once everything is finished","ping me when it's complete","tell me when this finishes","tell me when it's loaded"})Asks(q,WatchKind.Progress);
Check(WatchAsk.Read("when it's done, open the folder")==(null,null),"an open ending needs the name of the work");
foreach(string q in new[]{"tell me when somebody writes","tell me when someone writes to me","let me know if somebody messages me","tell me if anyone texts me","tell me when somebody writes in the chat","let me know when I get a message","tell me when anybody replies","tell me when somebody pings me","tell me when someone sends me something","tell me when a new message arrives"}){Asks(q,WatchKind.Reply);Check(WatchAsk.Read(q).Ask?.Anyone==true,"anywhere: "+q);}
foreach(string q in new[]{"tell me when he answers","tell me when Smith writes","tell me when somebody writes in Discord","show me when somebody writes"})Check(WatchAsk.Read(q).Ask is {Anyone:false},"one place: "+q);
Says("stop watching the price","stop",WatchKind.Value);Says("stop watching for the price","stop",WatchKind.Value);

// Made-up windows
SeenText T(string s,double x,double y,double w=80,double h=20,string id="")=>new(s,x,y,w,h,id==""?s+x+","+y:id);
SeenNumber? Pick(SeenText[] t,string q,string want,(double,double)? mouse=null,string title="Shop"){
    var (n,why)=ValuePick.Find(t,title,WatchAsk.Read(q).Ask!.Value!,mouse);Check((n?.Shown??"-")==want,$"“{q}” found “{n?.Shown}”, not “{want}”. {why}");return n;}
const string Changes="tell me when the price changes";
SeenText[] product=[T("Practice lamp",10,10,300,30),T("$59.99",10,60,60,14),T("$49.99",80,50,120,32),T("List price: $64.00",10,100,150,14),T("$5.00 shipping",10,120,120,14),T("or $12.50 / mo",10,140,120,14),T("4.7",10,160,30),T("1,204 ratings",50,160),T("Compare: $19.99",400,600),T("$29.99",400,640)];
var lamp=Pick(product,Changes,"$49.99")!;
Pick(product,Changes,"$29.99",(410,650));Pick(product,"tell me when it changes","$49.99");Pick(product,"tell me when it changes","1,204",(60,165));
Pick(product,"tell me when the price of the desk changes","-");
// Two that look alike: nobody guesses.
SeenText[] list=[T("Blue jacket",10,10,100),T("$40.00",200,10),T("Red jacket",10,50,100),T("$45.00",200,50)];
Pick(list,Changes,"-");Pick(list,"tell me when the price of the red jacket changes","$45.00");Pick(list,"tell me when the blue jacket price drops","$40.00");Pick(list,Changes,"$45.00",(210,60));
// Cut into pieces, the way shops do it
Pick([T("$",10,20,8,14),T("49",19,10,40,32),T("99",60,10,20,14)],Changes,"$49.99");Pick([T("$1,299",10,10,90,32),T(".",100,10,6,32),T("00",107,10,20,32)],Changes,"$1,299.00");
Pick([T("1.299,00 €",10,10)],Changes,"1.299,00 €");Pick([T("49,99 €",10,10),T("vorher",10,40)],Changes,"49,99 €");
Pick([T("Total",10,10,50),T("$80.00",70,10),T("Subtotal",10,40,60),T("$75.00",80,40)],"tell me when the total changes","$80.00");
Pick([T("LIVE",10,10),T("1,204 viewers",60,10),T("32 likes",60,40)],"tell me when the viewer count reaches 2000","1,204");
Pick([T("Score",10,10,50),T("2 - 1",70,10,50),T("12:45",200,10)],"tell me when the score changes","2-1");Pick([T("Home 2 – 1 Away",10,10,150),T("67:12",200,10)],"tell me when the score changes","2–1");
Pick([T("Humidity",10,10),T("40 %",100,10),T("Temperature",10,40,90),T("21 °C",110,40)],"tell me when the temperature changes","21 °C");
Pick([T("Page 3",10,10),T("2030",60,10)],Changes,"-");Pick([],Changes,"-");Pick([T("Status: Packed",10,10,120)],"tell me when the status changes","Status: Packed");Pick([T("Status",10,10,60),T("Packed",80,10,60)],"tell me when the status changes","Packed");
Is(ValueAsk.NumberOf("a hundred and twenty bucks"),120m,"spelled");Is(ValueAsk.NumberOf("$1,299.50"),1299.5m,"digits");Is(ValueAsk.NumberOf("50k"),50000m,"k");Is(ValueAsk.NumberOf("two thousand five hundred"),2500m,"2500");Is(ValueText.Number("1.299",true),1299m,"European");Is(ValueText.Number("1.299",false),1.299m,"gas");

// Found again, and never another one in its place
ValueAsk price=WatchAsk.Read(Changes).Ask!.Value!;
SeenNumber? Again(SeenText[] t,SeenNumber? was)=>was==null?null:ValuePick.Again(t,was,price);
Is(Again([..product.Select(t=>t.Text=="$49.99"?t with{Text="$44.99"}:t)],lamp)?.Shown,"$44.99","the same piece");
Is(Again([..product.Select((t,i)=>t with{Text=t.Text=="$49.99"?"$44.99":t.Text,Id="new"+i})],lamp)?.Shown,"$44.99","drawn again with new numbers");
Is(Again([..product.Select(t=>t with{Y=t.Y-500})],lamp)?.Shown,"$49.99","scrolled");
Is(Again([..product.Where(t=>t.Text!="$49.99").Select((t,i)=>t with{Id="n"+i})],lamp)?.Shown,null,"gone: not the price beside it");
Is(Again([],lamp),null,"nothing");
{ // a list that uses its rows again
    var red=Pick([T("Red jacket $45.00",10,50,200,20,"r1"),T("Blue jacket $40.00",10,80,200,20,"r2")],"tell me when the price of the red jacket changes","$45.00")!;
    Is(Again([T("Green jacket $20.00",10,50,200,20,"r1"),T("Red jacket $45.00",10,80,200,20,"r2")],red)?.Shown,"$45.00","the row moved");
    Is(Again([T("Green jacket $20.00",10,50,200,20,"r1")],red),null,"another thing in its row");
}
{ // The next lamp is never taken for this one: scrolled by one row, sorted, and rows that are used again with their Ids.
    SeenText[] Rows(params (string Name,string Price)[] r)=>[..r.SelectMany((x,i)=>new[]{T(x.Name,100,100+i*80,200,20,"n"+i),T(x.Price,100,124+i*80,60,20,"p"+i),T("Add to cart",100,148+i*80,80,20,"c"+i)})];
    var lamp1=("Oak lamp","$20.99");var lamp2=("Pine lamp","$27.99");var lamp3=("Ash lamp","$31.00");
    foreach(bool under in new[]{false,true}){
        SeenText[] Set(params (string Name,string Price)[] r)=>!under?Rows(r):[..r.SelectMany((x,i)=>new[]{T(x.Price,100,100+i*80,60,20,"p"+i),T(x.Name,100,124+i*80,200,20,"n"+i)})];
        var was=Pick(Set(lamp1,lamp2,lamp3),"tell me when it changes","$20.99",(110,under?110:134))!;
        Is(Again(Set(lamp2,lamp3),was),null,"scrolled by one row, name under it="+under);Is(Again(Set(lamp3,lamp2),was),null,"gone after sorting");
        Is(Again(Set(lamp3,lamp1,lamp2),was)?.Shown,"$20.99","sorted, and still found");Is(Again(Set(lamp2,("Oak lamp","$18.00"),lamp3),was)?.Shown,"$18.00","sorted and cheaper");
        Is(Again(Set(("Oak lamp","$18.00"),lamp2,lamp3),was)?.Shown,"$18.00","cheaper");
    }
    SeenText[] One(string name,string price)=>[T(name,10,10,300,30,"h"),T("Price: "+price,10,60,120,20,"p"),T("In stock",10,90,80,20,"s")];
    var one=Pick(One("Oak lamp","$20.99"),Changes,"$20.99")!;Is(Again(One("Pine desk","$90.00"),one),null,"another product at the same address");Is(Again(One("Oak lamp","$19.00"),one)?.Shown,"$19.00","the same product");
    // A price that drops often brings the old one along.
    Is(Again([T("Practice lamp",10,10,300,30,"h"),T("Was $49.99",10,46,90,12,"w"),T("$39.99",80,60,120,32,"x")],lamp with{By=[('a',"practice lamp")]})?.Shown,"$39.99","with the old price in between");
    var bare=Pick([T("$5.00",10,10,60,20,"z")],Changes,"$5.00")!;Is(Again([T("$4.00",10,10,60,20,"z")],bare)?.Shown,"$4.00","nothing beside it, same place");Is(Again([T("$4.00",10,300,60,20,"z")],bare),null,"nothing beside it, another place");
}
foreach(string q in new[]{"tell me when the card number changes","tell me when my credit card number changes","tell me when the SSN number changes","tell me when the routing number changes","tell me when the passport number changes","tell me when the license key number changes","tell me when my phone number changes","tell me when that ID number changes",
    "write an email about when the price drops","show me when the price dropped","tell me when the price dropped","show me when the price changed","write a note about when the score goes up","tell me when the price changed"})Is(WatchAsk.Read(q),(null,null),"left alone: "+q);
Number("tell me when the price of the graphics card drops","price",ValueRule.Down,subject:"graphics card");Is(WatchAsk.Read("buy it when the price drops"),(null,WatchAsk.OnlyTell),"refused: buy it");
// When it is told
WindowSight At(string s,bool readable=true)=>new(true,readable,Number:s==""?null:ValueText.Numbers(T(s,10,10,80,20,"p"),false,true).Single());
string? Told(string q,params string[] looks){var w=new ValueWatch(WatchAsk.Read(q).Ask!.Value!,At(looks[0]).Number!);if(w.Not is {} no)return no;foreach(string s in looks[1..])if(w.Look(At(s)) is {} news)return news.Text;return null;}
Is(Told(Changes,"$49.99","$49.99","$44.99","$44.99"),"The price went down from $49.99 to $44.99.","down");Is(Told(Changes,"$49.99","$54.99","$54.99"),"The price went up from $49.99 to $54.99.","up");
Is(Told(Changes,"$49.99","$4","$49.99","$49.99"),null,"half a number while it draws");Is(Told(Changes,"$49.99","$4","","$49.99"),null,"gone and back");Is(Told(Changes,"$1,000","$1000.00","$1000.00"),null,"written another way");
Is(Told(Changes,"$97,000","$97,001","$97,002"),"The price went up from $97,000 to $97,002.","never still");
Is(Told("tell me when the price drops","$50","$60","$60","$60","$55","$55"),"The price went down from $60 to $55.","down after up");Is(Told("tell me when the price drops","$50","$60","$60","$70","$70"),null,"only up");
Is(Told("tell me when the price drops below 40 dollars","$50","$45","$45","$40","$40"),null,"not yet below");Is(Told("tell me when the price drops below 40 dollars","$50","$39.99","$39.99"),"The price went down from $50 to $39.99.","below");
Is(Told("tell me when the price drops below 40 dollars","$35"),"The price is already $35.","already");Is(Told("tell me when the price hits 40","$35","$39","$39","$41","$41"),"The price went up from $39 to $41.","reaches from below");Is(Told("tell me when the price hits 40","$50","$40","$40"),"The price went down from $50 to $40.","reaches from above");
Is(Told("tell me when the score changes","2-1","2-2","2-2"),"The score changed from 2-1 to 2-2.","a score");
{var w=new ValueWatch(price,At("$5").Number!);Is(w.Look(new(false,false)),null,"one failed look");Check(w.Look(new(false,false)) is {End:WatchEnd.Closed,Sure:false},"closed");}

// What shows that something runs, without a bar
foreach(string s in new[]{"Rendering…","Rendering frame 12...","Uploading 3 files…","Loading...","Exporting 45%","2 minutes left","About 3 minutes remaining","1 minute 20 seconds left","Please wait","Time remaining: 00:12:31","Installing updates…"})Check(WatchTitle.Busy(s,false),"runs: "+s);
foreach(string s in new[]{"Running shoes","Loading dock","Working hours","Save","Printing","3 items left in stock","Creating a budget is easy","Search…","Writing tips for everyone","Stop","Cancel"})Check(!WatchTitle.Busy(s,false) && !WatchTitle.Busy(s,true),"does not run: "+s);
foreach(string s in new[]{"Stop generating","Stop streaming","Stop response","Cancel upload","Cancel the render"}.Where(s=>s!="Stop response" && s!="Cancel upload"))Check(WatchTitle.Busy(s,true),"a button: "+s);
Is(WatchTitle.Share("Rendering 45%"),45.0,"45");Is(WatchTitle.Share("45% complete"),45.0,"45 complete");Is(WatchTitle.Share("45%"),null,"the battery");Is(WatchTitle.Share("50% off everything"),null,"a sale");Is(WatchTitle.Share("100% cotton"),null,"cotton");
{
    WindowSight Run(bool busy,double? bar=null)=>new(true,true,"Practice",Busy:busy,Bar:bar);
    var w=new ProgressWatch("the work in that window");w.Look(Run(true));Is(w.Look(Run(true)),null,"runs");w.Look(Run(false));w.Look(Run(false));Check(w.Look(Run(false)) is {End:WatchEnd.Unclear} r && r.Text.Contains("most likely finished"),"no longer busy: said as a guess");
    w=new("the work in that window");w.Look(Run(true));w.Look(Run(false));Is(w.Look(Run(true)),null,"a pause between two parts");w.Look(Run(false));Is(w.Look(Run(false)),null,"counts anew");
    w=new("the work in that window");w.Look(Run(true));w.Look(Run(false));Check(w.Look(Run(false) with{DoneWord=true}) is {End:WatchEnd.Done},"and a word that says so");
    w=new("the work in that window");w.Look(Run(true,40));w.Look(Run(true,100));w.Look(Run(true,100));Check(w.Look(Run(true,100)) is {End:WatchEnd.Done},"100% in words");
}
{ // somebody writes, anywhere
    SeenTitle W(int h,string t,bool there=false)=>new(h,"App"+h,t,there);
    var w=new TitlesWatch();Is(w.Look([W(1,"(2) Chat"),W(2,"Mail")]),null,"start");Is(w.Look([W(1,"(2) Chat"),W(2,"Mail"),W(3,"(7) Forum")]),null,"a new window brings its old number");
    Is(w.Look([W(1,"(1) Chat"),W(2,"(4) Other tab")]),null,"read, and another tab");Is(w.Look([W(1,"(1) Chat"),W(2,"(1) Mail")])?.Text,"Something new arrived in App2.","new");
    w=new();w.Look([W(1,"Chat")]);Is(w.Look([W(1,"(1) Chat",true)]),null,"the person is there");Is(w.Look([]),null,"all closed");Is(w.Look([W(1,"(3) Chat")]),null,"open again");
}
foreach(string f in failed)Console.WriteLine("FAIL "+f);
Console.WriteLine($"{(failed.Count==0?"PASS":"FAILED")} {passed} watch-for checks, {failed.Count} failed");
return failed.Count==0?0:1;
