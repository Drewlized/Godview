using DrewOrbit;

static void Check(bool condition,string name){
    if(!condition)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}

var mic=new MicHealth("fixture",48000,4);
mic.Start(1000);
Check(mic.State(1000)=="Starting mic","before first packet");
Check(mic.Observe([1,-.999f,0],1032),"first packet");
Check(mic.Details(6).Contains("first packet 32 ms") && mic.Details(6).Contains("2 clipped samples"),"startup and clipping");
Check(mic.Observe([0],1132),"100 ms gap remains continuous");
Check(mic.Observe([],1500),"empty block does not change packet time");
Check(mic.Observe([0],1631),"499 ms gap remains continuous");
Check(!mic.Observe([0],2131),"500 ms gap rejects continuity");
Check(mic.Details(6).Contains("max gap 500 ms") && mic.Details(6).Contains("3 gaps ≥100 ms"),"gap diagnostics");
Check(mic.State(3432)=="Mic stalled","stall state");
