using System.Drawing;
using System.Windows.Automation;
using DrewOrbit;
using Rect=System.Windows.Rect;

// Runs the real layer rule and reader on made-up pages.
int passed=0;
void Check(bool ok,string what){if(!ok)throw new Exception("FAIL "+what);passed++;}
const string Url="https://example.com/a";
AutomationElement link=null!;
AutomationElement Box(double x,double y,double w,double h,int z,string name="",ControlType type=ControlType.Group)=>new(){BoundingRectangle=new(x,y,w,h),Z=z,Name=name,ControlType=type};
AutomationElement Clear(int z=5)=>Box(0,0,1000,800,z);
bool Ask(bool dialogKnown=false)=>Desktop.LinkUnderLayer(1,link,new(250,115),dialogKnown,default);
// Forgets the last answer, so each case starts with the browser's guess about an earlier spot.
void Scene(params AutomationElement[] top){
    link=Box(100,100,300,30,1,"Read the full story",ControlType.Hyperlink);link.Url=Url;
    Desktop.Page=Box(0,0,1000,800,0,"News",ControlType.Document);Desktop.Page.Url="https://example.com/";
    Desktop.Page.Add(link);foreach(var t in top)Desktop.Page.Add(t);
    Desktop.OnScreen="Read the full story";Desktop.Foreign=default;Desktop.OnAsk=null;AutomationElement.Asked=0;Desktop.Reads=0;AutomationElement.Settle(null);
}
void Allowed(string what,params AutomationElement[] top){Scene(top);Check(!Desktop.Receives(link,new(250,115)),"the ordinary rule says no: "+what);Check(Ask(),"allowed: "+what);}
void Refused(string what,params AutomationElement[] top){Scene(top);Check(!Ask(),"refused: "+what);}

Allowed("clear layer over the page",Clear());
Allowed("small clear layer over a card",Box(80,80,400,120,5));
{var card=Box(80,80,400,120,5,"Story card",ControlType.Hyperlink);card.Url=Url;Allowed("whole-card link to the same address",card);}
{var card=Box(80,80,400,120,5,"",ControlType.Hyperlink);card.Url=Url;card.Add(Box(80,80,400,120,6,"Story",ControlType.Text));Allowed("words of a link to the same address",card);}
{Scene();AutomationElement.Settle(Clear());Check(!Desktop.ReceivesNow(link,new(250,115)) && Ask() && Desktop.Reads==0,"a wrong first answer is corrected without reading the screen");}

{var card=Box(80,80,400,120,5,"Offer",ControlType.Hyperlink);card.Url="https://ads.example/x";Refused("link to another address",card);}
{var card=Box(80,80,400,120,5,"",ControlType.Hyperlink);card.Url=Url+"?x=1";Refused("nearly the same address",card);}
{var card=Box(80,80,400,120,5,"",ControlType.Hyperlink);card.Url=Url;card.Add(Box(80,80,400,120,6,"Save",ControlType.Button));Refused("a button inside the same link",card);}
Refused("invisible button",Box(0,0,1000,800,5,"Allow",ControlType.Button));
Refused("named layer",Box(0,0,1000,800,5,"Advert"));
{var l=Clear();l.HelpText="Close";Refused("layer with a description",l);}
{var l=Clear();l.IsKeyboardFocusable=true;Refused("layer that takes the keyboard",l);}
{var l=Clear();l.Add(Box(400,300,200,100,6,"Yes",ControlType.Button));Refused("layer with something inside",l);}
{var l=Clear();l.Hidden=true;Allowed("layer the browser doesn't describe, with the words in plain sight",l);}
{var l=Clear();l.Hidden=true;l.Solid=true;Refused("solid layer the browser doesn't describe",l);}
{var l=Clear();l.Hidden=true;var d=Box(300,300,300,200,6,"Cookies");d.Dialog=true;Refused("undescribed layer behind a dialog",l,d);}
{var f=Box(0,0,1000,800,5,"",ControlType.Document);f.Add(Clear(6));Refused("clear frame",f);}
{var l=Box(80,80,400,120,5);l.Solid=true;Refused("solid empty box",l);}
{var l=Box(80,80,400,120,5);l.Solid=true;l.Name="Sign up now";Refused("solid box with words",l);}
{var d=Box(300,300,300,200,6,"Cookies");d.Dialog=true;Refused("proper dialog",Clear(),d);}
Refused("box without a role after the layer",Clear(),Box(300,300,300,200,6));
// Earlier in the page and lifted by its style. Only the spots can meet these.
foreach(var (x,y,w,h) in new[]{(300,300,300,200),(690,690,300,100),(10,10,205,165),(400,0,210,90)}){
    Scene();Desktop.Page.Kids.Insert(0,Box(x,y,w,h,9,"Accept cookies?"));Desktop.Page.Add(Clear());Check(!Ask(),$"refused: box lifted above the layer at {x},{y}");
}
Scene(Clear());Check(!Ask(true),"refused: a dialog was already seen");
{var d=Box(300,300,300,200,6);d.Dialog=true;d.IsOffscreen=true;Allowed("a dialog that isn't showing",Clear(),d);}
Scene(Clear());Desktop.Foreign=new(100,100,60,30);Check(!Ask(),"refused: another window over part of the link");
Scene(Clear());Desktop.Foreign=new(850,650,150,150);Check(!Ask(),"refused: another window over a spot");
foreach(string bad in new[]{"javascript:void(0)","https://example.com/","https://example.com/#top","https://example.com/logout","https://example.com/cart/checkout","https://u:p@example.com/a","mailto:a@example.com","https://example.com/reset-password","file:///C:/a"}){Scene(Clear());link.Url=bad;Check(!Ask(),"refused address: "+bad);}
Scene(Clear());link.Name="Delete account";Desktop.OnScreen=link.Name;Check(!Ask(),"refused: lasting action");
Scene(Clear());link.ControlType=ControlType.Button;Check(!Ask(),"refused: buttons");
Scene(Clear());link.NoInvoke=true;Check(!Ask(),"refused: a link that only a mouse can press");

{ // The four seconds of trust cover the slow parts only.
    Scene(Clear());Check(Ask(),"first check");int asked=AutomationElement.Asked,reads=Desktop.Reads;
    Check(Ask() && AutomationElement.Asked-asked<8 && Desktop.Reads==reads,"the next check is quick");
    var late=Box(300,300,300,200,6);late.Dialog=true;Desktop.Page.Add(late);Check(!Ask(),"a dialog that opens later still stops it");
    Scene(Clear());Check(Ask(),"first check");Desktop.Page.Add(Clear(8)).Add(Box(300,300,300,200,9));Check(!Ask(),"a pop-up without a role that opens later stops it");
    Scene(Clear());Check(Ask(),"first check");Desktop.OnScreen="Subscribe now";Check(!Ask(),"changed pixels are read again");
    Scene(Clear());Desktop.OnAsk=n=>{if(n==30)link.BoundingRectangle=new(100,400,300,30);};Check(!Ask(),"a link that moves meanwhile stops it");
    Scene(Clear());using var stop=new CancellationTokenSource();Desktop.OnAsk=n=>{if(n==20)stop.Cancel();};
    bool ended=false;try{Desktop.LinkUnderLayer(1,link,new(250,115),false,stop.Token);}catch(OperationCanceledException){ended=true;}Check(ended,"stop ends the check at once");
}
Check(LayerRule.WordsShown("Read the full story","Read the fu11 story") && LayerRule.WordsShown("Weather forecast for Rome","Weather\nforccast for Rome"),"misread letters");
Check(!LayerRule.WordsShown("Read the full story","Sign up now") && !LayerRule.WordsShown("Weather forecast","Weather") && !LayerRule.WordsShown("","anything") && !LayerRule.WordsShown("▶","▶"),"missing words");
Check(LayerRule.WordsShown("Go","Go") && !LayerRule.WordsShown("news news news news","news"),"short and repeated words");
Check(LayerRule.Spots(new(0,0,1000,800)).Count()==LayerRule.SpotCount && LayerRule.Spots(new(-1920,0,1000,800)).All(p=>new Rectangle(-1920,0,1000,800).Contains(p)),"spots stay on the page, left display too");
Check(!LayerRule.Allow(new(true,false,true,false,true,double.NaN,false,0)) && !LayerRule.Allow(new(true,false,true,false,true,.6,false,24)) && LayerRule.Allow(new(true,false,true,false,true,.6,false,25)),"one missing spot is enough to refuse");
{ // A plain link around a heading and a line of text. The page owns the space between the two, and Chrome's first answer hides that.
    AutomationElement head=null!,line=null!;
    void Card(){
        Scene();link.BoundingRectangle=new(100,100,200,95);link.Name="Red mountain boots From 80 euro";
        link.Add(head=Box(100,125,150,24,3,"Red mountain boots",ControlType.Text)).Add(line=Box(100,172,190,20,3,"From 80 euro",ControlType.Text));
        link.Gaps=[new(100,100,200,24),new(100,150,200,21)];AutomationElement.Guessing=true;
    }
    Card();Check(Desktop.ReceivesNow(link,new(200,160)),"the guess takes the gap for the link");
    Card();var at=Desktop.ActionPoint(link);Check(head.BoundingRectangle.Contains(at.X,at.Y),"the heading is pressed, not the gap");
    AutomationElement.Settle(null);Check(Desktop.Receives(link,at),"the last check agrees with that spot");
    int asked=AutomationElement.Asked;Check(Desktop.ActionPoint(link)==at && AutomationElement.Asked==asked,"the same link is not searched twice");
    Card();AutomationElement.Settle(Desktop.Page);at=Desktop.ActionPoint(link);Check(head.BoundingRectangle.Contains(at.X,at.Y),"an old answer that names the page doesn't hide the heading");
    Card();Desktop.Page.Add(Box(90,90,300,65,9,"Offer",ControlType.Button));at=Desktop.ActionPoint(link);Check(line.BoundingRectangle.Contains(at.X,at.Y),"a button over the heading: the other line is used");
    Card();Desktop.Page.Add(Box(90,90,300,120,9,"Offer",ControlType.Button));Check(!Desktop.Receives(link,Desktop.ActionPoint(link)),"a button over the whole card still stops it");
    Card();link.ControlType=ControlType.Button;Desktop.Page.Add(Box(90,90,300,120,9,"Accept cookies"));Check(!Desktop.Receives(link,Desktop.ActionPoint(link)),"a pop-up over a button still stops it");
}
{ // A drawn tick box over the real one.
    AutomationElement tick=null!,drawn=null!,row=null!;
    void Row(params AutomationElement[] more){Scene();AutomationElement.Guessing=false;tick=Box(100,300,20,20,2,"Remember me",ControlType.CheckBox);drawn=Box(100,300,20,20,4);
        row=Box(100,295,300,30,1);row.Add(tick).Add(drawn);foreach(var m in more)row.Add(m);Desktop.Page.Add(row);}
    bool Reached()=>Desktop.Receives(tick,Desktop.ActionPoint(tick));
    Row();Check(Reached(),"the drawing of a tick box is the tick box");
    Row(Box(300,300,60,20,2,"Delete",ControlType.Button));Check(!Reached(),"beside another control nothing is assumed");
    Row();drawn.BoundingRectangle=new(60,200,600,300);Check(!Reached(),"a box that reaches out of the row is something else");
    Row();drawn.Name="Accept all";Check(!Reached(),"something with its own name that can be pressed is something else");
    Row();drawn.Add(Box(100,300,20,20,5,"Delete",ControlType.Text));Check(!Reached(),"a word in a clickable box is something else");
    Row();drawn.Add(Box(100,300,20,20,5,"Remember me",ControlType.Text));Check(Reached(),"the label of the tick box is the tick box");
    foreach(var kind in new[]{ControlType.Button,ControlType.Edit,ControlType.ComboBox}){
        void Archive(){Row();tick.ControlType=kind;tick.Name="Archive";}
        Archive();drawn.NoInvoke=true;Check(Reached(),"a drawing over a "+kind);
        Archive();drawn.Add(Box(100,300,20,20,5,"Delete",ControlType.Text));Check(!Reached(),"Delete in a clickable box over a "+kind);
        Archive();drawn.ControlType=ControlType.Image;Check(!Reached(),"a clickable picture without a name over a "+kind);
        Archive();drawn.Add(new(){BoundingRectangle=new(100,300,20,20),Z=5,ControlType=ControlType.Image,NoInvoke=true});Check(!Reached(),"a picture in a clickable box without a name over a "+kind);
    }
    Row();drawn.ControlType=ControlType.Button;Check(!Reached(),"a button over it is something else");
    Row();row.BoundingRectangle=new(100,200,300,400);Check(!Reached(),"a large area is no row");
    Row();Desktop.Page.Add(Box(0,0,1000,800,9));Check(!Reached(),"a layer over the page still stops it");
}
Check(Bitmap.Open==0,"every picture is released");
Console.WriteLine($"PASS {passed} page layer checks");
