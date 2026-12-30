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

// A voice that is cut off at full level, as one 100 ms packet of 48 kHz sound at a time.
static byte[] Packet(double drive,int seed,bool quiet=false){
    var r=new Random(seed);var pcm=new short[4800];
    for(int i=0;i<pcm.Length;i++){
        double t=i/48000.0,v=quiet?0:Math.Sin(2*Math.PI*140*t)*.55+Math.Sin(2*Math.PI*430*t)*.3+Math.Sin(2*Math.PI*2100*t)*.12;
        pcm[i]=(short)Math.Round(Math.Clamp(v*drive+(r.NextDouble()-.5)*.02,-1,1)*32767);
    }
    return System.Runtime.InteropServices.MemoryMarshal.AsBytes(pcm.AsSpan()).ToArray();
}
static int Told(Func<int,double> drive,int seconds){
    var m=new MicHealth("fixture",48000,0);int told=0;
    for(int i=0;i<seconds*10;i++)if(m.TooLoud(Packet(drive(i),i,i%20>=14),1000+i*100))told++;
    return told;
}
Check(Told(_=>.9,60)==0,"a loud voice that still fits says nothing");
Check(Told(_=>1.6,10)==1,"a cut-off voice is noticed within ten seconds");
Check(Told(_=>1.6,120)==1,"and only once in ten minutes");
Check(Told(i=>i%200==0?3:.3,60)==0,"a single bang now and then says nothing");
Check(Told(i=>i is 3 or 4 or 5?3:.3,60)==0,"one slam on the desk says nothing");
