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
