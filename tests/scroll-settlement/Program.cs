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
