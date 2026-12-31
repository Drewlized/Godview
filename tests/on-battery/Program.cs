using System.Text.Json;
using DrewOrbit;
using static DrewOrbit.PowerLevel;

int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}

// Mains or battery, flags, percent, battery saver. 255 is unknown.
foreach(var (line,flags,percent,saver,want,name) in new (byte,byte,byte,byte,PowerLevel,string)[]{
    (1,128,255,0,Normal,"a desktop"),
    (0,128,255,0,Normal,"a desktop that says it is offline"),
    (1,128,255,1,Normal,"a desktop with energy saver on"),
    (255,255,255,0,Normal,"nothing known"),
    (0,255,255,0,Normal,"an unreadable battery"),
    (255,1,80,0,Normal,"an unknown power line"),
    (1,8,10,0,Normal,"charging at 10%"),
    (1,1,100,0,Normal,"full on mains"),
    (0,1,90,0,Light,"on battery at 90%"),
    (0,0,20,0,Light,"on battery at exactly 20%"),
    (0,2,19,0,Low,"on battery at 19%"),
    (0,4,3,0,Low,"on battery at 3%"),
    (0,0,255,0,Light,"on battery with an unknown charge"),
    (0,1,90,1,Low,"on battery with battery saver"),
    (1,8,90,1,Low,"battery saver on mains"),
    (255,255,255,1,Low,"battery saver with nothing else known")})
    Check(PowerSense.Read(line,flags,percent,saver)==want,name+" is "+want);

{
    var p=new PowerSense();
    Check(p.Level==Normal,"normal before the first reading");
    Check(p.Add(Light,0)==0 && p.Level==Light,"a start on battery counts at once");
    p=new();p.Add(Normal,0);
    Check(p.Add(Light,1000)==5000 && p.Level==Normal,"unplugging waits, and says for how long");
    Check(p.Add(Light,3000)==3000 && p.Level==Normal,"another message doesn't start the wait again");
    Check(p.Add(Light,6000)==0 && p.Level==Light,"after 5 s it counts");
    Check(p.Add(Normal,7000)==5000 && p.Level==Light && p.Add(Light,9000)==0 && p.Add(Normal,13000)==5000 && p.Level==Light,"a plug that slips out again starts over");
    Check(p.Add(Low,14000)==5000 && p.Add(Low,19000)==0 && p.Level==Low,"battery saver counts after the same wait");
}
{
    // A loose plug, off and on every 2 s for two minutes, read the way PowerTurn does.
    var p=new PowerSense();p.Add(Normal,0);int changes=0;var level=p.Level;long? due=null;
    for(long t=0;t<150000;t+=100){
        bool plugged=t>=120000 || t/2000%2==0;
        if(t%2000!=0 && t!=due)continue;
        long wait=p.Add(plugged?Normal:Light,t);due=wait>0?t+wait:null;
        if(p.Level!=level){level=p.Level;changes++;}
    }
    Check(changes==0 && level==Normal,"a loose plug changes nothing");
}

// Pictures of the front window. The rule: one within 350 ms of the moment that somebody points.
Check(LivePictures.FirstDue(true,0,false) && !LivePictures.FirstDue(false,9000,false),"off battery a new window gets its picture at once");
Check(!LivePictures.FirstDue(true,799,true) && LivePictures.FirstDue(true,800,true),"on battery it gets one when it stays");
static List<long> Run(int offset,long end,bool saving,Func<long,int> window,Func<long,bool> sound,Func<long,bool> words){
    const int Copy=80;int tick=1000/(saving?LivePictures.SavingRate:10);
    var pictures=new List<long>();long heard=0,busy=0,frontAt=0;int front=-1,target=-1;
    for(long now=1;now<end;now++){
        if(sound(now))heard=now;
        if((now-offset)%tick!=0 || now<busy)continue;
        int h=window(now);if(h!=front){front=h;frontAt=now;}
        if(!LivePictures.Due(LivePictures.FirstDue(target!=h,now-frontAt,saving),words(now),now,heard))continue;
        target=h;pictures.Add(now);busy=now+Copy;
    }
    return pictures;
}
{
    int worst=0,quiet=0;const long begin=60000;
    for(int offset=0;offset<200;offset+=7)foreach(int before in new[]{0,100,300,700,900,5000}){
        // The window changes shortly before a voice starts. First words after 300 ms, last text 1.6 s after the end.
        int Window(long t)=>t<begin-before?1:2;
        var normal=Run(offset,begin+6000,true,Window,t=>t>=begin && t<begin+900,t=>t>=begin+300 && t<begin+1600);
        foreach(long at in new[]{begin+300,begin+900,begin+2500})worst=Math.Max(worst,(int)normal.Where(p=>p>=begin-before).Min(p=>Math.Abs(p-at)));
        // A voice too soft for the sound level: only its words show it.
        var soft=Run(offset,begin+6000,true,Window,_=>false,t=>t>=begin+300 && t<begin+1600);
        quiet=Math.Max(quiet,(int)soft.Where(p=>p>=begin-before).Min(p=>Math.Abs(p-(begin+300))));
    }
    Check(worst<=350,$"on battery a picture is at most {worst} ms from any word, also right after a window change");
    Check(quiet<=350,$"and {quiet} ms from the first word of a soft voice");
}
{
    // Going through ten windows in 4 seconds, in silence.
    int Window(long t)=>t<10000?0:t<14000?(int)((t-10000)/400)+1:10;
    int saving=Run(3,30000,true,Window,_=>false,_=>false).Count,normal=Run(3,30000,false,Window,_=>false,_=>false).Count;
    Check(saving==2 && normal==11,$"going through ten windows takes {saving-1} picture on battery, {normal-1} otherwise");
    saving=Run(3,60000,true,_=>1,_=>true,_=>false).Count;normal=Run(3,60000,false,_=>1,_=>true,_=>false).Count;
    Check(saving*2<=normal+5,$"a minute of constant noise takes {saving} pictures on battery, {normal} at the fastest setting");
}

// The orb.
Check(OrbRest.Pause(false,false,true)>.05 && OrbRest.Pause(true,false,true)>=OrbRest.Pause(true,false,false) && OrbRest.Pause(false,false,false)==1/60d,"the moving orb draws less on battery, and as before otherwise");
foreach(int hz in new[]{60,75,100,120,144,165,240}){
    int drawn=0;var pace=new OrbPace();
    for(int i=1;i<=hz*10;i++){if(!pace.Next(i/(double)hz) || !pace.Due(OrbRest.Pause(false,false,true)))continue;pace.Draw();drawn++;}
    Check(drawn is >=140 and <=170,$"about {drawn/10.0} pictures a second on a {hz} Hz display");
}

// Saved settings and the places that use the level.
Check(JsonSerializer.Deserialize<Popup.Pref>("""{"Read":true,"Version":4}""")!.SaveBattery,"an old settings file loads, with the switch on");
Check(!JsonSerializer.Deserialize<Popup.Pref>(JsonSerializer.Serialize(new Popup.Pref(SaveBattery:false)))!.SaveBattery,"off stays off");
string root=AppContext.BaseDirectory;while(!File.Exists(Path.Combine(root,"src","Live.cs")))root=Path.GetDirectoryName(root)??throw new Exception("Run this inside the repository.");
string Source(string file)=>File.ReadAllText(Path.Combine(root,"src",file));
Check(Source("Live.cs").Contains("Due(NeedsFirstPicture(h),") && Source("Live.cs").Contains("DelayMs(PictureRate,"),"the picture loop uses both rules");
Check(Source("LivePlanner.cs").Contains("if(SkipForecast ||") && Source("PowerTurn.cs").Contains("SkipForecast=>Power==PowerLevel.Low"),"early planning stops only when the charge is low");
Check(!Source("PowerTurn.cs").Contains("new Timer("),"nothing polls");
Console.WriteLine($"{passed} checks passed");
