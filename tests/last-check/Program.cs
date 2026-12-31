using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using DrewOrbit;
using Rect=System.Windows.Rect;

// Something happens at each single read before an action is sent, one run per read. The last check
// must catch it every time, so there is no moment left in which the person is ignored.
int failed=0,passed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
var wide=new DrewOrbit.Monitor(1,"A",new(0,0,1920,1080),true);
var second=new DrewOrbit.Monitor(2,"B",new(1920,0,1920,1080),false);
AutomationElement Node(ControlType kind,string label,double x,double y,double w,double h)=>new(){Kind=kind,Label=label,Area=new(x,y,w,h)};
void Reset(bool browser,string process){
    World.Box=new(0,0,1000,800);World.Screens=[wide,second];World.Cover=null;World.Browser=browser;World.Process=process;
    World.Held=World.Verified=World.SwapPage=World.VoiceStop=false;World.At=100;World.Mouse=new(500,400);World.Front=World.App;
    World.Sent=[];World.From=0;World.Reads=0;World.Trigger=0;World.Event=null;World.Stop=new();
    World.Root=Node(ControlType.Window,"Window",0,0,1000,800);World.Root.Handle=World.App;
}
void Page(){
    Reset(true,"chrome");
    var tab=Node(ControlType.TabItem,"News",0,0,200,30);tab.Selected=true;
    var page=Node(ControlType.Document,"News",0,40,1000,760);page.Scrolls=true;
    World.Root.Add(tab,page);
}
void Folders(){
    Reset(false,"explorer");
    var first=Node(ControlType.TabItem,"Music",0,0,200,30);first.Selected=true;
    World.Root.Add(first,Node(ControlType.TabItem,"Pictures",200,0,200,30),Node(ControlType.Pane,"files",0,40,1000,760));
}
string Act(Func<string> work){try{return work();}catch(OperationCanceledException){return "stopped";}catch(InvalidOperationException e){return e.Message;}}
string Scroll()=>Act(()=>Desktop.NavigateScroll(World.App,"scroll down",World.Stop.Token,World.Ready));
string Named()=>Act(()=>Desktop.FocusNamedTab("pictures",World.Stop.Token,"",World.Ready));
string Second()=>Act(()=>Desktop.ChooseTab(World.App,2,World.Stop.Token,false,World.Ready));
void AtEveryRead(string what,Action scene,Func<string> run,int from,Action happens,string? only=null){
    scene();run();
    int reads=World.Reads;
    if(World.Sent.Count!=1){Check(false,what+": the undisturbed run sent "+World.Sent.Count);return;}
    int missed=0,late=0;
    for(int at=from;at<=reads;at++){
        scene();World.Trigger=at;World.Event=happens;run();
        if(only==null?World.Sent.Count>0:World.Sent.Contains(only)){missed++;late=at;}
    }
    Check(missed==0,$"{what}: ignored at {missed} of {reads-from+1} reads, the last at read {late}");
}
void Press(){World.At++;World.Held=true;}
void Click(){World.At++;}                          // Pressed and already released.
void Move(){World.At++;World.Verified=true;World.Mouse=new(300,300);}
void Elsewhere(){World.At++;World.Verified=true;World.Mouse=new(2500,300);}
void Cover()=>World.Cover=new(0,0,1000,800);

foreach(var (name,scene,run) in new (string,Action,Func<string>)[]{("scroll",Page,Scroll),("tab by name",Folders,Named),("tab by number",Folders,Second)}){
    scene();var said=run();
    Check(World.Sent.Count==1 && (said.StartsWith("Scrolled down") || said.StartsWith("Showing")),name+" works when nothing happens: "+said);
    // The third route waits for its window first. Which window was in front before that is judged by the caller, as before.
    int from=1;
    if(run==(Func<string>)Second){scene();World.Front=World.Other;int focus=0;World.Event=()=>{};
        for(int i=1;focus==0 && i<60;i++){scene();World.Front=World.Other;World.Trigger=i;World.Event=()=>{if(World.Front==World.App)focus=World.Reads;};run();}
        from=focus;}
    AtEveryRead(name+", a held button",scene,run,1,Press);
    AtEveryRead(name+", a click or wheel turn",scene,run,1,Click);
    AtEveryRead(name+", the mouse over the window",scene,run,1,Move);
    AtEveryRead(name+", a stop",scene,run,1,()=>World.Stop.Cancel());
    AtEveryRead(name+", a possible spoken stop",scene,run,1,()=>World.VoiceStop=true);
    AtEveryRead(name+", another app in front",scene,run,from,()=>World.Front=World.Other);
    AtEveryRead(name+", another app on top",scene,run,from,Cover);
}
// Places on a page: the top, the end, and a heading further down.
void Long(){
    Page();var page=World.Root.Kids[1];page.Percent=20;
    foreach(var (kind,label,y) in new[]{(ControlType.Text,"Start",-400.0),(ControlType.Text,"Prices",900.0),(ControlType.Text,"Reviews",1800.0),(ControlType.Hyperlink,"Careers",2400.0)}){
        var e=Node(kind,label,100,y,600,30);e.Heads=kind==ControlType.Text;e.Off=y is <40 or >800;page.Add(e);
    }
}
string Edge(string said)=>Act(()=>Desktop.PlaceEdge(World.App,PlaceWish.Read(said)!,World.Stop.Token,World.Ready)??"no");
Desktop.PlaceView Seen(){var v=Desktop.ReadPlaces(World.App,default).Result!;World.Reads=0;return v;}
string Go(string name){var v=Seen();return Act(()=>Desktop.BringPlace(World.App,v,PlaceText.Find(new("named",name),v.Spots).At,World.Stop.Token,World.Ready));}
Long();Check(Edge("back to the top")=="At the top." && World.Root.Kids[1].Percent==0,"to the top");
Check(Edge("scroll back to where I was")=="Back where you were." && Math.Abs(World.Root.Kids[1].Percent-20)<.01,"back to where it was");
Long();Check(Edge("scroll to the bottom")=="At the end." && World.Sent.SequenceEqual(["scroll"]),"to the end, without a wheel");
Long();var went=Go("prices");Check(went=="Here is “Prices”." && World.Root.Kids[1].Kids[1].Area.Top is >40 and <300,$"a heading stands near the top: {went} {World.Root.Kids[1].Kids[1].Area.Top}");
Check(Act(()=>Desktop.NavigateScroll(World.App,"scroll repeat",World.Stop.Token,World.Ready))=="Scrolled down.","“keep scrolling” goes on from there");
Long();Check(Go("careers").StartsWith("I only found the link “Careers”"),"a link is called a link");
Long();Go("prices");World.Sent=[];Check(Go("prices")=="“Prices” is in view already." && World.Sent.Count==0,"what is in view stays where it is");
Long();{var v=Seen();World.Root.Kids[1].Kids[1].Label="Buy now";Check(Act(()=>Desktop.BringPlace(World.App,v,1,default,World.Ready)).Contains("changed") && World.Sent.Count==0,"a page that changed is left alone");}
foreach(var (name,run) in new (string,Func<string>)[]{("to the top",()=>Edge("scroll to the top"))}){
    AtEveryRead(name+", a click",Long,run,1,Click);
    AtEveryRead(name+", a stop",Long,run,1,()=>World.Stop.Cancel());
    AtEveryRead(name+", a possible spoken stop",Long,run,1,()=>World.VoiceStop=true);
    AtEveryRead(name+", another app in front",Long,run,1,()=>World.Front=World.Other);
}
// A place that was named takes two moves. Whatever happens before the first stops both, and a stop between them stops the second.
{
    Long();Go("prices");Check(World.Sent.SequenceEqual(["into","scroll"]),"two moves: "+string.Join(" ",World.Sent));
    foreach(var (what,happens) in new (string,Action)[]{("a click",Click),("a stop",()=>World.Stop.Cancel()),("another app in front",()=>World.Front=World.Other)})
        foreach(int sent in new[]{0,1}){
            Long();var v=Seen();World.From=sent;Act(()=>Desktop.BringPlace(World.App,v,1,World.Stop.Token,World.Ready));int reads=World.Reads,missed=0;
            for(int at=1;at<=reads;at++){Long();v=Seen();World.From=sent;World.Trigger=at;World.Event=happens;Act(()=>Desktop.BringPlace(World.App,v,1,World.Stop.Token,World.Ready));if(World.Sent.Count>sent)missed++;}
            Check(missed==0,$"to a heading, {what} after {sent} moves: ignored at {missed} of {reads} reads");
        }
}
// The wheel never turns the value of a field that lies where it would turn.
Page();World.Root.Kids[1].Add(Node(ControlType.Spinner,"Quantity",400,380,200,80));
Check(Scroll()=="Scrolled down." && World.Sent.SequenceEqual(["scroll"]),"over a number the page moves without the wheel: "+string.Join(" ",World.Sent));

// Before the page's surface is known this only changes the way of scrolling. A wheel turn must never go to a new one.
AtEveryRead("scroll, another page in the same place",Page,Scroll,1,()=>World.SwapPage=true,"wheel");

// Moving the mouse on another display has never stopped a scroll, and must not start to.
for(int at=1;at<60;at+=4){Page();World.Trigger=at;World.Event=Elsewhere;Scroll();if(World.Sent.Count!=1){Check(false,"the mouse on another display stopped a scroll");break;}}
for(int at=1;at<60;at+=2){Folders();World.Trigger=at;World.Event=Elsewhere;Second();if(World.Sent.Count!=1){Check(false,"the mouse on another display stopped a tab by number, read "+at);break;}}

// A tab that can't be seen is never chosen.
Folders();World.Cover=new(150,0,300,40);var hidden=Named();
Check(World.Sent.Count==0 && hidden.Contains("covered by Media Player"),"a covered tab names what covers it: "+hidden);
Folders();World.Cover=new(500,300,300,300);Named();
Check(World.Sent.Count==1,"an app over another part of the window changes nothing");
Folders();World.Root.Add(Node(ControlType.Pane,"menu",150,0,300,40));Named();
Check(World.Sent.Count==0,"something in the same app over the tab");
Folders();World.Root.Kids[1].Off=true;Named();
Check(World.Sent.Count==0,"a tab scrolled out of view");
Folders();World.Root.Kids[0].Selected=false;World.Root.Kids[1].Selected=true;World.Cover=new(150,0,300,40);
Check(Named()=="Showing Pictures." && World.Sent.Count==0,"a tab that is already open needs no selection");
Folders();World.Front=World.Other;World.Root.Kids[1].Area=new(200,-300,200,30);
{int left=60;World.Trigger=30;void Slide(){World.Root.Kids[1].Area=new(200,0,200,30);}World.Event=Slide;var slid=Named();Check(World.Sent.Count==1,"a window that is still sliding into place gets a moment: "+slid+left);}
foreach(var (what,change) in new (string,Action)[]{("renamed",()=>World.Root.Kids[1].Label="Invoices"),("moved under another app",()=>{World.Cover=new(420,0,200,30);World.Root.Kids[1].Area=new(420,0,200,30);}),("closed",()=>World.Root.Kids[1].Off=true)}){
    // The last two reads belong to the final comparison itself, so a change there can only be seen by the next check.
    Folders();Named();int reads=World.Reads,wrong=0;
    for(int at=12;at<reads-2;at++){Folders();World.Trigger=at;World.Event=change;Named();if(World.Sent.Count>0)wrong=at;}
    Check(wrong==0,$"a tab that is {what} is left alone, read {wrong} of {reads}");
}

// Nothing covers a window whose middle is on no display.
var low=new DrewOrbit.Monitor(1,"A",new(0,540,1920,1080),true);
var tall=new DrewOrbit.Monitor(2,"B",new(-1280,0,1280,1024),false);
void Across(Rectangle box,params DrewOrbit.Monitor[] screens){
    Page();World.Box=box;World.Screens=screens;
    World.Root.Area=new(box.X,box.Y,box.Width,box.Height);World.Root.Kids[1].Area=new(box.X,box.Y+40,box.Width,box.Height-40);World.Root.Kids[0].Area=new(box.X,box.Y,200,30);
}
Across(new(-200,0,1000,700),tall,low);
Check(Scroll()=="Scrolled down." && World.Sent.SequenceEqual(["wheel"]),"a window across a gap between displays still scrolls");
Across(new(1500,100,1000,700),wide);
Check(Scroll()=="Scrolled down.","a window hanging off the edge still scrolls");
Across(new(1500,100,1000,700),wide);World.Cover=new(1400,0,600,900);
var over=Scroll();Check(World.Sent.Count==0 && over.Contains("covered by Media Player"),"a real cover over the part that shows is still refused: "+over);
Across(new(3000,100,1000,700),wide);
var off=Scroll();Check(World.Sent.Count==0 && off.Contains("off the edge") && !off.Contains("pop-up"),"a window on no display is refused for the real reason: "+off);
Check(Desktop.ShownPart(new(-8,-8,1936,1056),[wide.Bounds,second.Bounds])==new Rectangle(-8,-8,1936,1056),"a maximized window keeps its middle");
Check(Desktop.ShownPart(new(1000,0,1000,800),[wide.Bounds,second.Bounds])==new Rectangle(1000,0,1000,800),"a window across two joined displays keeps its middle");
Page();{var plain=Desktop.Covering(World.App,new(500,400));Check(!plain.Contains("covered") && plain.Contains("ask again"),"the page itself is no cover: "+plain);}
Page();World.Root.Kids[1].Add(Node(ControlType.Group,"Accept <b>cookies</b>?\nNow",400,300,300,200));{var named=Desktop.Covering(World.App,new(500,400));Check(named.Contains("covered by “Accept b cookies b Now” on the page"),"what lies on top is named: "+named);}
Page();World.Root.Kids[1].Add(Node(ControlType.Group,"",400,300,300,200));{var unnamed=Desktop.Covering(World.App,new(500,400));Check(unnamed.Contains("something without a name"),"a layer without a name: "+unnamed);}
{Page();var card=Node(ControlType.Group,"Card",400,300,300,200);var inner=Node(ControlType.Button,"Go",420,320,20,20);card.Add(inner);World.Root.Kids[1].Add(card);var around=Desktop.Covering(World.App,new(500,400),"That link",inner);Check(!around.Contains("covered") && around.Contains("that link"),"what a control stands in is no cover: "+around);}
Page();World.Box=new(0,0,100,100);
Check(!Desktop.Covering(World.App,new(500,400)).Contains("cover"),"no cover is claimed when Windows names no window");
Console.WriteLine(failed==0?$"All {passed} passed.":$"{failed} failed, {passed} passed.");
return failed==0?0:1;
