using DrewOrbit;

static void Check(bool condition,string name){
    if(!condition)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}

var settle=new ScrollSettlement();
Check(!settle.Observe(0,false,false,0),"no movement");
Check(!settle.Observe(10,true,false,30),"first movement");
Check(!settle.Observe(10,true,false,149),"not stable yet");
Check(settle.Observe(10,true,false,150),"stable after 120 ms");
Check(!settle.Observe(11,true,false,160),"movement resets stability");
Check(!settle.Observe(11,true,true,280),"wheel waits for compositor");
Check(settle.Observe(11,true,true,660),"wheel minimum reached");
Check(!settle.Observe(11,true,true,ScrollSettlement.LimitMs),"deadline rejects late observation");
Check(!settle.Observe(11,false,false,900),"unchanged position cannot confirm movement");

var idle=new ScrollSettlement();
Check(idle.CanPoll(1139) && !idle.CanPoll(1140),"no extended wait without movement");
Check(!idle.Observe(2,true,false,1140) && !idle.CanPoll(1141),"late provider return cannot grant grace");
var late=new ScrollSettlement();
Check(!late.Observe(0,false,false,1000),"long list waiting for motion");
Check(!late.Observe(0.001,true,false,1100),"small percentage starts stability window");
Check(late.CanPoll(1150) && !late.Observe(0.001,true,false,1150),"moving list gets time to settle");
Check(late.Observe(0.001,true,false,1220),"late movement verified after stability");
Check(!late.CanPoll(1800) && !late.Observe(0.001,true,false,1800),"grace period cannot extend again");

// Slash-separated paths model a UIA tree. Coordinates deliberately carry
// no information about ancestry or which panel is larger.
var center=new System.Drawing.Point(500,400);
var side=new System.Drawing.Point(870,350);
ScrollChoice<string> Panels(string? owner)=>new(owner,center,
    (parent,child)=>parent==child || child.StartsWith(parent+"/",StringComparison.Ordinal));
var page=Panels("document");
page.Consider("document/sidebar",side);
Check(page.Target==("document",center),"off-center widget cannot steal page scroll");
page.Consider("document/sidebar/list",side);
Check(page.Target==("document",center),"deep widget cannot steal page scroll");
page.Consider("document/other",side);
Check(page.Ambiguous && page.Target==null,"separate children remain ambiguous despite shared parent");
page.Consider("document",center);
Check(page.Target==null,"later ancestor cannot erase ambiguity");
var nested=Panels("document/player/list");
nested.Consider("document",side);
nested.Consider("document/player",side);
Check(nested.Target==("document/player/list",center),"center nested owner retained");
nested.Consider("document/other",side);
Check(nested.Ambiguous && nested.Target==null,"center does not break sibling tie");
var blank=Panels(null);
Check(blank.Target==null && !blank.Ambiguous,"no owner");
blank.Consider("viewer",side);
Check(blank.Target==("viewer",side),"only viewer accepted");
blank.Consider("viewer/pages",center);
Check(blank.Target==("viewer/pages",center),"descendant wins on one branch without center");
var reverse=Panels(null);
reverse.Consider("viewer/pages",center);
reverse.Consider("viewer",side);
Check(reverse.Target==blank.Target,"ancestor enumeration order irrelevant");
reverse.Consider("other",center);
Check(reverse.Ambiguous && reverse.Target==null,"overlapping siblings rejected");
