using DrewOrbit;

static void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}

Check(LivePictures.Due(true,false,1000,0),"a new window gets a picture at once, even in silence");
Check(!LivePictures.Due(false,false,100000,0),"no sound yet means no more pictures");
Check(LivePictures.Due(false,false,7499,5000) && !LivePictures.Due(false,false,7500,5000),"pictures stop after the closing pause");
Check(LivePictures.Due(false,true,90000,5000),"unfinished words keep pictures coming");

// The live loop on the window's thread is the only caller, so it must stay.
string live=File.ReadAllText(Path.Combine(Root(),"src","Live.cs"));
Check(live.Contains("_=ObserveWindow(token);") && live.Contains("if(!standby)CaptureLive();"),"live voice still runs the loop that takes pictures");

// The loop looks 5 to 10 times a second. A pointer reference needs a picture within
// 350 ms of the moment that the pointer was read (VisualMemory.PointFrame).
const int Copy=80;
static List<long> Run(int tick,int offset,long end,Func<long,bool> sound,Func<long,bool> words){
    var pictures=new List<long>();
    long heard=0,busy=0;bool first=true;
    for(long now=1;now<end;now++){
        if(sound(now))heard=now;
        if((now-offset)%tick!=0 || now<busy)continue;
        if(!LivePictures.Due(first,words(now),now,heard))continue;
        first=false;pictures.Add(now);busy=now+Copy;
    }
    return pictures;
}
int worstStart=0,worstEnd=0;
foreach(int fps in new[]{5,6,10}){int tick=1000/fps;for(int offset=0;offset<tick;offset+=7)foreach(int spoken in new[]{300,900,4000}){
    const long begin=60000;long stop=begin+spoken;
    // First words 300 ms after the sound starts. The final text up to 1.6 s after it ends.
    var pictures=Run(tick,offset,stop+5000,t=>t>=begin && t<stop,t=>t>=begin+300 && t<stop+700);
    Check2(pictures.Count(p=>p<begin)==1,"one picture before speech");
    int Gap(long at)=>(int)pictures.Where(p=>p<=at+Copy).Min(p=>Math.Abs(p-at));
    worstStart=Math.Max(worstStart,Gap(begin+300));
    foreach(int late in new[]{430,700,1200,1600})worstEnd=Math.Max(worstEnd,Gap(stop+late));
    Check2(pictures.All(p=>p<stop+LivePictures.AfterSound),"stops after speech");
}}
Check(worstStart<=350,$"a picture is near the first words, at most {worstStart} ms away");
Check(worstEnd<=350,$"a picture is near the final text, at most {worstEnd} ms away");
int silent=Run(200,3,600000,_=>false,_=>false).Count,noisy=Run(200,3,600000,_=>true,_=>false).Count;
Check(silent==1 && noisy>2900,$"ten silent minutes take {silent} picture. Constant sound takes {noisy} at 5 a second, as before");

static void Check2(bool ok,string name){if(!ok)throw new Exception(name);}
static string Root(){
    var at=new DirectoryInfo(AppContext.BaseDirectory);
    while(at!=null && !File.Exists(Path.Combine(at.FullName,"src","Live.cs")))at=at.Parent;
    return at?.FullName??throw new Exception("Run this inside the repository.");
}
