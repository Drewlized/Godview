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

// Chrome on Windows leaves an empty box out, and answers with the page around it.
AutomationElement Gone(AutomationElement e){e.Hidden=true;return e;}
AutomationElement At(double x,double y,double w,double h,int z,string name,ControlType type)=>Box(x,y,w,h,z,name,type);
Allowed("a layer over the whole page that Chrome leaves out",Gone(Clear()));
Allowed("the same with more links under it",At(100,300,200,30,1,"Second story",ControlType.Hyperlink),At(100,500,200,30,1,"Third story",ControlType.Hyperlink),Gone(Clear()));
Refused("the same with a cookie box",Gone(Clear()),At(300,300,300,200,6,"",ControlType.Group).Add(At(420,420,80,30,7,"Accept",ControlType.Button)));
Refused("the same with a tiny box between the spots",Gone(Clear()),At(205,165,60,30,7,"OK",ControlType.Button));
Refused("the same with a box that has words only",Gone(Clear()),At(560,560,300,200,7,"We use cookies",ControlType.Text));
Refused("a cookie box with many links on a page with few",At(100,140,300,30,1,"Second story",ControlType.Hyperlink),Gone(Clear()),
    At(300,500,400,200,6,"",ControlType.Group).Add(At(320,520,80,20,7,"Accept",ControlType.Button)).Add(At(320,560,80,20,7,"Policy",ControlType.Hyperlink)).Add(At(420,560,80,20,7,"Partners",ControlType.Hyperlink)).Add(At(520,560,80,20,7,"Reject",ControlType.Button)));
// The page from the trial in real Chrome: one layer over the link itself, among other cards.
void Trial(params AutomationElement[] top){
    Scene();var kids=Desktop.Page.Kids;kids.Clear();
    Desktop.Page.Add(At(500,300,200,90,1,"Layered video",ControlType.Hyperlink)).Add(Gone(Box(500,300,200,90,2)));
    Desktop.Page.Add(At(750,300,200,90,1,"Hidden video",ControlType.Hyperlink)).Add(At(750,300,200,90,3,"Cookie notice",ControlType.Button));
    Desktop.Page.Add(link).Add(Gone(Box(100,100,420,44,2))).Add(At(100,200,420,44,1,"Quiet garden guide",ControlType.Hyperlink));
    foreach(var t in top)Desktop.Page.Add(t);
}
Trial();Check(!Desktop.Receives(link,new(250,115)) && Ask(),"allowed: an empty layer over one link");
Trial(Gone(Clear()));Check(Ask(),"allowed: a page-wide layer with nothing above it");
Trial(Gone(Clear()),At(300,560,420,120,6,"",ControlType.Group).Add(At(500,600,90,24,7,"Accept them",ControlType.Button)));Check(!Ask(),"refused: the same with a cookie box");
{Scene();Desktop.Page.Kids.Insert(0,At(100,50,300,30,1,"News of today",ControlType.Text));Desktop.Page.Add(Gone(Clear())).Add(At(300,560,420,120,6,"",ControlType.Group).Add(At(500,600,90,24,7,"Accept them",ControlType.Button)));Check(!Ask(),"refused: a cookie box right after the only link");}
{var l=Gone(Box(80,80,400,120,5));l.Solid=true;Refused("a solid box that Chrome leaves out",l);}
{var l=Gone(Box(80,80,400,120,5));l.Solid=true;l.Name="Sign up now";Refused("solid words that Chrome leaves out",l);}
void List(bool cover,params AutomationElement[] top){ // Cards in one list, a layer over the first.
    Scene();var list=At(80,80,900,700,0,"",ControlType.Pane);Desktop.Page.Kids.Clear();Desktop.Page.Add(list);list.Add(link);
    for(int i=0;i<6;i++)list.Add(At(100+(i%2)*400,240+i*80,300,30,1,"Story "+i,ControlType.Hyperlink));
    if(cover)Desktop.Page.Add(Gone(Box(80,80,400,120,5)));foreach(var t in top)Desktop.Page.Add(t);
}
List(true);Check(!Desktop.Receives(link,new(250,115)) && Ask(),"allowed: a layer over one card in a list");
List(true,At(200,100,60,20,8,"Close",ControlType.Button));Check(!Ask(),"refused: a button on top of that card");
List(false,Gone(Clear()),At(300,300,300,250,6,"",ControlType.Group).Add(At(320,320,80,20,7,"Accept",ControlType.Button)).Add(At(320,360,80,20,7,"Policy",ControlType.Hyperlink)).Add(At(420,360,80,20,7,"Partners",ControlType.Hyperlink)));
Check(!Ask(),"refused: a cookie box over a list");
List(false,Gone(Box(80,80,900,300,5)));Check(!Ask(),"refused: a layer that also covers the next card");
List(false,Gone(Box(80,80,900,300,5)),At(410,280,60,20,8,"Accept",ControlType.Button));Check(!Ask(),"refused: a box above those cards");
List(false,Gone(Box(80,80,900,700,5)),At(300,300,300,250,6,"",ControlType.Group).Add(At(320,320,80,20,7,"Accept",ControlType.Button)));Check(!Ask(),"refused: a layer over the whole list with a box above it");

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
// From the review: a cookie bar must never count as harmless.
AutomationElement Bar(int y,int h){var b=At(0,y,1000,h,6,"",ControlType.Group);b.Add(At(600,y+10,80,h-20,7,"Accept",ControlType.Button)).Add(At(700,y+10,80,h-20,7,"Reject",ControlType.Button)).Add(At(800,y+10,80,h-20,7,"Settings",ControlType.Button));return b;}
{Scene();var main=At(0,0,1000,800,0,"",ControlType.Pane);Desktop.Page.Kids.Clear();Desktop.Page.Add(main);main.Add(link);
main.Add(At(100,150,300,30,1,"Second",ControlType.Hyperlink)).Add(At(100,200,300,30,1,"Third",ControlType.Hyperlink)).Add(Gone(Clear())).Add(Bar(650,120));Check(!Ask(),"refused: a cookie bar inside the same part of the page");}
{Scene();Desktop.Page.Kids.Insert(0,At(20,20,80,30,8,"Home",ControlType.Button));Desktop.Page.Add(Gone(Clear())).Add(Bar(650,120));Check(!Ask(),"refused: a fixed header and a cookie bar next to the only link");}
{Scene();Desktop.Page.Kids.Insert(0,At(20,20,80,30,8,"Home",ControlType.Hyperlink));var bar=Bar(650,120);bar.Add(At(20,690,200,30,7,"Privacy policy",ControlType.Hyperlink));Desktop.Page.Add(Gone(Clear())).Add(bar);Check(!Ask(),"refused: links in the header and the bar are not the same list");}
{Scene();Desktop.Page.Add(Gone(Clear())).Add(At(100,700,200,30,7,"Privacy policy",ControlType.Hyperlink));Check(!Ask(),"refused: a far link in line with this one is not the next of the list");}
{Scene();for(int i=0;i<5;i++)Desktop.Page.Add(At(100,150+i*40,300,30,1,"Story "+i,ControlType.Hyperlink));
Desktop.Page.Add(Gone(Clear())).Add(Bar(745,50));for(int i=0;i<9;i++)Desktop.Page.Add(At(10+i*60,700,50,20,1,"Foot "+i,ControlType.Hyperlink));Check(!Ask(),"refused: a low bar with many links after it");}
Refused("a low bar with words only",Gone(Clear()),At(300,745,400,50,7,"Save changes before leaving?",ControlType.Text));
Refused("a low bar without words or buttons",Gone(Clear()),At(0,750,1000,50,7,"",ControlType.Image));
{Scene(Gone(Clear()));Check(Ask(),"allowed before a bar arrives");Desktop.Page.Add(Bar(650,120));Check(!Ask(),"refused: a bar that arrives after one pass");}
{Scene(Gone(Clear()));for(int i=0;i<12;i++)Desktop.Page.Add(At(100,150+i*40,300,30,1,"Story "+i,ControlType.Hyperlink));Desktop.OnAsk=n=>{if(n==20){Desktop.OnAsk=null;Desktop.Page.Add(Bar(650,120));}};Check(!Ask(),"refused: a bar that arrives during the look around");}
{Scene();Desktop.Page.Add(Gone(Clear())).Add(At(80,300,500,60,6,"",ControlType.Group).Add(At(100,310,200,30,7,"Privacy policy",ControlType.Hyperlink)));Check(!Ask(),"refused: a link in a near box is not the next of the list");}
{Scene(Gone(Clear()));for(int i=0;i<12;i++)Desktop.Page.Add(At(100,150+i*40,300,30,1,"Story "+i,ControlType.Hyperlink));Desktop.OnAsk=n=>{if(n==20){Desktop.OnAsk=null;Desktop.Page.Add(At(205,165,60,30,7,"OK",ControlType.Button));}};Check(!Ask(),"refused: a small box that arrives during the look around");}
List(true,At(105,102,40,20,8,"Close",ControlType.Button));Check(!Ask(),"refused: a button elsewhere on top of the link");
{Scene(Gone(Clear()));for(int i=0;i<60;i++)Desktop.Page.Add(At(420+i%10*50,150+i/10*60,40,20,1,"Story "+i,ControlType.Hyperlink));Check(!Ask(),"refused: more items than can be asked");}
Check(LayerRule.WordsShown("Read the full story","Read the fu11 story") && LayerRule.WordsShown("Weather forecast for Rome","Weather\nforccast for Rome"),"misread letters");
Check(!LayerRule.WordsShown("Read the full story","Sign up now") && !LayerRule.WordsShown("Weather forecast","Weather") && !LayerRule.WordsShown("","anything") && !LayerRule.WordsShown("▶","▶"),"missing words");
Check(LayerRule.WordsShown("How to bake bread at home by Good Food 1.2M views 3 days ago 12 minutes","How to bake bread at home"),"a video title without its extra details");
Check(!LayerRule.WordsShown("How to bake bread at home by Good Food 1.2M views 3 days ago 12 minutes","Accept cookies to bake how we like it"),"other words over a video");
Check(LayerRule.WordsShown("Go","Go") && !LayerRule.WordsShown("news news news news","news"),"short and repeated words");
Check(LayerRule.Spots(new(0,0,1000,800)).Count()==LayerRule.SpotCount && LayerRule.Spots(new(-1920,0,1000,800)).All(p=>new Rectangle(-1920,0,1000,800).Contains(p)),"spots stay on the page, left display too");
Check(!LayerRule.Allow(new(true,false,true,false,true,double.NaN,false,0)) && !LayerRule.Allow(new(true,false,true,false,true,.6,false,LayerRule.SpotCount-1)) && LayerRule.Allow(new(true,false,true,false,true,.6,false,LayerRule.SpotCount)),"one missing spot is enough to refuse");
Check(Bitmap.Open==0,"every picture is released");
Console.WriteLine($"PASS {passed} page layer checks");
