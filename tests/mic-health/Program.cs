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
// Words at the level of the slider, over the room and the converter's own noise, as 32 ms packets after the 16 bits.
static (int Told,int At,string State) Soft(Func<int,double> voice,double set,int seconds,float gain=1){
    var m=new MicHealth("fixture",16000,0);var r=new Random(4);int told=0,at=-1;long now=0;
    for(int i=0;i<seconds*31;i++){
        var block=new float[512];double loud=voice(i);
        for(int k=0;k<512;k++)block[k]=(float)(Math.Round(((Math.Sin(2*Math.PI*150*(i*512+k)/16000)*loud+(r.NextDouble()*2-1)*.0004)*set+(r.NextDouble()*2-1)*.000026)*32767)/32767)*gain;
        now=1000+i*32;m.Observe(block,now);if(m.TooSoft(block,gain,now)){told++;if(at<0)at=i*32/1000;}
    }
    return (told,at,m.State(now));
}
// Two seconds of words, then four of quiet.
double Talk(int i)=>i%186<62 && i%9<7?.085:0;
Check(Soft(Talk,.001,20) is {Told:>0,At:<15},"a voice of a few steps is noticed within fifteen seconds");
Check(Soft(Talk,.001,20,4).Told>0,"GODVIEW's own gain doesn't hide that");
Check(Soft(Talk,.01,60) is {Told:0,State:"Listening"},"one percent is low, but it can be lifted, and it doesn't show as low input");
Check(Soft(Talk,1,60).Told==0,"a normal microphone says nothing");
Check(Soft(_=>0,.001,120).Told==0 && Soft(_=>0,1,120).Told==0,"an empty room says nothing");
Check(Soft(i=>i%300<6?.085:0,.001,120).Told==0,"a knock now and then says nothing");
Check(mic.Observe([0],2131),"after a 500 ms gap it first waits for the kept sound");
Check(mic.Observe([0],2380),"it waits 250 ms");
Check(!mic.Observe([0],2381),"sound that never came ends the sentence");
Check(mic.Details(6).Contains("max gap 500 ms") && mic.Details(6).Contains("4 gaps ≥100 ms"),"gap diagnostics");
Check(mic.State(3682)=="Mic stalled","stall state");
{
    // A busy PC: the callback is 900 ms late, and Windows then hands over everything it kept.
    var late=new MicHealth("fixture",16000,0);
    late.Start(0);
    bool whole=late.Observe(new float[512],32);
    for(int i=0;i<28;i++)whole&=late.Observe(new float[512],932+i);
    for(int i=1;i<40;i++)whole&=late.Observe(new float[512],960+i*32);
    Check(whole,"a late callback with all its sound loses nothing");
    // The same delay, but only the newest five packets were kept.
    late=new MicHealth("fixture",16000,0);
    late.Start(0);late.Observe(new float[512],32);
    whole=true;
    for(int i=0;i<5;i++)whole&=late.Observe(new float[512],932+i);
    for(int i=1;i<20;i++)whole&=late.Observe(new float[512],937+i*32);
    Check(!whole,"missing sound is still noticed");
}
// Sound that waits after a start. cost: milliseconds to read 32 ms of sound at that moment. Gives the longest
// time that sound waited once reading had begun and settled, how much was left out, and whether the order held.
static (int Worst,int Out,bool Order,int Left) Wait(int loading,Func<long,int> cost,long until=90000){
    var q=new SpeechBacklog();long now=0,said=0;int worst=0,left=0;float last=0;bool order=true;long began=loading;
    void Say(){while(said*32<now)q.Add([++said],0);}
    now=loading;Say();
    while(now<until){
        if(q.Waiting==0){now+=32;Say();continue;}
        var (pcm,_,_)=q.Next(default)!.Value;q.Pace(now);left+=q.TakeDropped();
        order&=pcm[0]>last;last=pcm[0];
        if(now>began+4000)worst=Math.Max(worst,q.Waiting*32);
        now+=cost(now);Say();
    }
    return(worst,left*32,order,q.Waiting*32);
}
var pace=Wait(2000,_=>3);Check(pace.Out==0 && pace.Order,"a normal start loses nothing");
pace=Wait(15000,_=>3);Check(pace.Out==0 && pace.Left<100,"15 seconds of loading are read afterwards");
foreach(int slow in new[]{31,33,45,60}){pace=Wait(12000,_=>slow);Check(pace.Worst<=5000 && pace.Out>0 && pace.Order,$"reading at {slow} ms never falls far behind: {pace}");}
pace=Wait(12000,t=>t<45000?45:3);Check(pace.Worst<=5000 && pace.Left<100,"and it recovers");
pace=Wait(500,t=>t<4000?3:t<30000?40:3);Check(pace.Worst<=5000 && pace.Out>0,"also when the PC gets busy a few seconds after the start");
int hit=0;pace=Wait(500,t=>t>10000 && hit++==0?4000:3);Check(pace.Out==0,"one hold-up of four seconds loses nothing");
pace=Wait(500,t=>t<70000?3:45,120000);Check(pace.Out==0 && pace.Worst>10000,"later, sound waits up to 40 seconds as before");
{var q=new SpeechBacklog();for(int i=1;i<=SpeechBacklog.Most+1;i++)q.Add([i],0);Check(q.Waiting is >150 and <200 && q.TakeDropped()>1000 && q.TakeDropped()==0,"a full queue keeps the newest seconds");}
Console.WriteLine("Waiting sound checked");
