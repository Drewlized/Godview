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

foreach(string f in failed)Console.WriteLine("FAIL "+f);
Console.WriteLine($"{(failed.Count==0?"PASS":"FAILED")} {passed} watch-for checks, {failed.Count} failed");
return failed.Count==0?0:1;
