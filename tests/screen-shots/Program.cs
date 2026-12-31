using System.Drawing;
using DrewOrbit;

// Which sentences ask for a picture or a short clip of the screen in a message, which window and which part of it is
// meant, and where it goes. Made-up windows only.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else failed++;if(!ok)Console.WriteLine("FAIL "+name);}
string Show(ShotRequest? r)=>r==null?"none":$"{(r.Source==""?"?":r.Source)} / {(r.Part==""?"all":r.Part)} > {(r.Into==""?"?":r.Into)}{(r.Seconds>0?$" {r.Seconds}s":"")}{(r.Send?" send":"")}";
foreach(var (q,want) in new[]{
    ("Put a picture of this chart in my reply","? / chart > my reply"),
    ("Can you put a screenshot of this chart in my reply?","? / chart > my reply"),
    ("attach a screenshot of the Chrome window to this email","the chrome window / all > this email"),
    ("Take a screenshot of this chart and attach it to my reply.","? / chart > my reply"),
    ("take a picture of the map and put it in the email to Anna","? / map > the email to anna"),
    ("grab a screenshot of Chrome and paste it here","chrome / all > here"),
    ("take a screenshot and attach it to this email","? / all > this email"),
    ("take a screenshot and attach it","? / all > ?"),
    ("screenshot this chart and attach it to my reply","? / chart > my reply"),
    ("Screenshot the budget sheet and put it in my reply","the budget sheet / all > my reply"),
    ("insert a screenshot of the revenue chart in the budget sheet into this email please","the budget sheet / revenue chart > this email"),
    ("add this chart as a picture to my reply","? / chart > my reply"),
    ("put a picture of what's on my screen in the chat","? / all > the chat"),
    ("put a picture of this in my Outlook email","? / all > my outlook email"),
    ("put a picture of this chart in my reply but don't send it","? / chart > my reply"),
    ("paste a screenshot of the table into this message and send it","? / table > this message send"),
    ("Record this for three seconds and attach it to my reply","? / all > my reply 3s"),
    ("record the sphere for 3 seconds and attach it to the reply","? / sphere > the reply 3s"),
    ("record Chrome for ten seconds and put it in this email","chrome / all > this email 10s"),
    ("record three seconds of this and attach it here","? / all > here 3s"),
    ("record this and attach it to my reply","? / all > my reply 5s"),
    ("make a five second clip of the map and put it in my reply","? / map > my reply 5s"),
    ("make a short video of this and add it to the message","? / all > the message 5s"),
    ("put a short video of the animation in my reply","? / animation > my reply 5s"),
    ("record the screen for sixty seconds and attach it here","? / all > here 60s"),
    ("record my screen for a minute and attach it","? / all > ? 60s"),("record this for half a minute and attach it here","? / all > here 30s"),("record Chrome for two minutes and put it in this email","chrome / all > this email 120s"),
    ("take a screenshot of my budget sheet and put it in my reply","my budget sheet / all > my reply"),
    // Pictures of something that isn't on the screen.
    ("Add a picture of a cat to my presentation","none"),("insert an image of a sunset in my document","none"),("attach a photo of my cat to this email","none"),("add a video of a dog to my slide","none"),
    ("take a picture of my dog and send it to the chat","none"),("put a picture of a chart in my document","none"),
    // Another job, a file that exists, or nothing at all.
    ("take a screenshot","none"),("take a screenshot of my left monitor","none"),("record my screen","none"),
    ("attach the latest screenshot","none"),("attach the picture of the dog to this email","none"),("attach my newest photo here","none"),
    ("don't put a picture of this chart in my reply","none"),("how do I put a screenshot in an email?","none"),
    ("put a picture of the chart and the table in my reply","none"),("take a screenshot if it changes and attach it here","none"),
    ("take a picture of me and put it in my reply","none"),("put this chart in my reply","none"),
    ("every time it changes take a screenshot and attach it here","none"),("record a voice message and attach it here","none"),
    ("record this meeting tomorrow and attach it to the invite","none"),("take a photo of both charts and attach it here","none"),
    ("I put a picture of the chart in my reply","none"),("write a caption for the picture of this chart in my reply","none"),
})Check(Show(ShotRequest.Read(q))==want,$"“{q}” is {Show(ShotRequest.Read(q))}, not {want}");
// A name that fits no window goes on to the others, unless the words say that it is on the screen.
foreach(string q in new[]{"put a picture of the Eiffel tower on this slide","film the kids and send it to the chat","take a picture of the sunset and put it in my reply"})Check(ShotRequest.Read(q) is not {Screen:true},q+" may be about something else");
foreach(string q in new[]{"put a screenshot of the budget in my reply","put a picture of the budget window in my reply","record this and attach it","put a picture of that map here"})Check(ShotRequest.Read(q) is {Screen:true},q+" is about the screen");
// Neither reader takes the other's sentences.
foreach(string q in new[]{"attach the latest screenshot to this email","attach my resume here","upload my newest photo here"})Check(ShotRequest.Read(q)==null && AttachRequest.Read(q,DateTime.Now)!=null,q+" is about a file");

foreach(string yes in new[]{"yes","Yes, attach it.","put it in","go ahead","okay, put it there"})Check(ShotRequest.Yes(yes),yes+" is a yes");
foreach(string no in new[]{"no","sure","don't attach it","the whole window","again","put it in the other chat","open Chrome"})Check(!ShotRequest.Yes(no),no+" is no yes");

WindowCard Card(int h,string process,string title,bool minimized=false,bool readable=true,bool hidden=false)=>new(h,(uint)h,100+h,"class",process,title,1,"",minimized,readable,hidden);
var gmail=Card(1,"chrome","Re: Budget - me@example.com - Gmail - Google Chrome");
var news=Card(2,"chrome","Quarterly results - Example News - Google Chrome");
var sheet=Card(3,"excel","budget.xlsx - Excel");
var mail=Card(4,"outlook","Re: Trip - Message (HTML)");
var chat=Card(5,"discord","#general | Friends - Discord");
var notes=Card(6,"notepad","list.txt - Notepad");
string Plan(string q,int front,int under,params WindowCard[] cards){
    var p=ShotWindows.Read(ShotRequest.Read(q)!,cards,front,under);
    return p.Say==ShotWindows.Say.Ready?$"{p.From!.Handle}>{p.To!.Handle}":p.Say+(p.Choices.Length>0?" "+string.Join(",",p.Choices.Select(c=>c.Handle)):"");
}
void Win(string want,string got,string what)=>Check(want==got,$"{what}: {got}, not {want}");
const string Reply="put a picture of this chart in my reply",Here="put a picture of this chart here";
Win("2>4",Plan(Reply,2,2,news,mail),"looking at the chart, the reply is behind");
Win("2>4",Plan(Reply,4,4,mail,news),"writing the reply, only one other window");
Win("2>4",Plan(Reply,4,2,mail,news,sheet),"writing the reply, the mouse is on the chart");
Win("WhichSource 2,3",Plan(Reply,4,4,mail,news,sheet),"writing the reply, two other windows");
Win("2>1",Plan(Reply,2,2,news,gmail),"Gmail is the reply");
Win("WhichTarget 1,4",Plan(Reply,2,2,news,gmail,mail),"two mails are open");
Win("2>5",Plan(Reply,2,2,news,chat,notes),"no mail, but a chat");
Win("2>5",Plan("put a picture of this chart in the chat",2,2,news,chat,mail),"the chat is named");
Win("2>4",Plan(Here,4,4,mail,news),"here is where the person writes");
Win("NoSource",Plan(Here,4,4,mail),"nothing else is open");
Win("NoSource",Plan(Here,4,4,mail,news with{Minimized=true}),"a hidden window is never guessed");
Win("NoSource",Plan(Here,4,4,mail,news with{Readable=false}),"a protected window is never guessed");
Win("3>4",Plan("attach a screenshot of the budget sheet to this email",4,4,mail,news,sheet),"a named window");
Win("3>4",Plan("attach a screenshot of the budget sheet to my reply",3,3,sheet,news,mail),"a named window in front");
// The picture was taken before, and only the place for it is asked.
string Goal(string q,int front,params WindowCard[] cards)=>string.Join(",",ShotWindows.Goal(ShotRequest.Goes(q)!.Value.Into,cards,front).Select(c=>c.Handle));
Win("4",Goal("put it in the mail",2,news,mail,chat),"the mail is behind");
Win("4",Goal("put it in the mail",4,mail,gmail,news),"the mail in front, not the other one");
Win("1,4",Goal("put it in my reply",2,news,gmail,mail),"two mails, so the person chooses");
Win("",Goal("put it in the mail",2,news,notes),"no mail is open, so none is guessed");
Win("5",Goal("drop it in discord",2,news,mail,chat),"a program by its name");
Win("5",Goal("paste it in the chat",2,news,mail,chat),"the chat");
Win("4",Goal("attach it",4,mail,news),"no place named: the window in front");
Win("",Goal("attach it",0,mail,news),"no window in front");
Win("2",Goal("put it on the page",2,news,mail),"the page in front");
Win("NoSource",Plan("attach a screenshot of the garden plan window to this email",4,4,mail,news,sheet),"a named window that isn't open");
Win("2>1",Plan("grab a screenshot of Chrome and paste it here",1,1,gmail,news,sheet),"Chrome, while the mail is in Chrome too");
Win("NoTarget",Plan("take a screenshot of the budget sheet and attach it",3,3,sheet,news),"no place to put it");
Win("NoTarget",Plan(Here,0,0,mail,news),"no window in front");
Win("2>4",Plan("Record this for three seconds and attach it to my reply",2,2,news,mail),"a clip goes the same way");

var window=new Rectangle(100,50,1000,800);
ShotPart.Seen S(string kind,string name,int x,int y,int w,int h)=>new(kind,name,new(x,y,w,h));
string Part(string part,Point? mouse,params ShotPart.Seen[] all)=>ShotPart.Choose(part,all,window,mouse) is {} r?$"{r.X},{r.Y} {r.Width}x{r.Height}":"all";
var chart=S("Image","Revenue by quarter",300,200,500,300);var small=S("Image","logo",110,60,90,60);var other=S("Image","Costs",300,520,500,300);
var page=S("Document","Quarterly results",100,50,1000,800);
Win("300,200 500x300",Part("chart",null,page,chart,small),"the only large picture");
Win("all",Part("chart",null,page,chart,other),"two alike are not guessed");
Win("300,520 500x300",Part("chart",new(400,600),page,chart,other),"the mouse decides");
Win("300,200 500x300",Part("revenue chart",null,page,chart,other),"its name decides");
Win("300,200 500x300",Part("chart",null,page,S("Custom","Line chart",300,200,500,300),other),"one that calls itself a chart");
Win("all",Part("chart",null,page,small),"a tiny one is not it");
Win("all",Part("",null,page,chart),"the whole window was asked for");
Win("300,200 500x300",Part("table",null,page,S("Table","",300,200,500,300),other),"a table");
Win("300,200 500x300",Part("part",new(400,300),page,S("Group","",300,200,500,300)),"this part, under the mouse");
Win("all",Part("part",null,page,chart),"this part, without the mouse");
Win("800,700 300x150",Part("chart",null,page,S("Image","Sales",800,700,500,300)),"only what is inside the window");
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
