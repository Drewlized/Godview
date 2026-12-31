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
{var l=Clear();l.Hidden=true;Refused("layer the browser doesn't describe",l);}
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
Check(Bitmap.Open==0,"every picture is released");
Console.WriteLine($"PASS {passed} page layer checks");
