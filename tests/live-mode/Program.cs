using System.Drawing;
using DrewOrbit;

// dotnet run --project tests/live-mode        Needs no Windows, model, sound or screen. About half a minute.
ThreadPool.SetMinThreads(700,50); // The 150 games at once each wait on threads of their own.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL  "+what);}}

// ---- Orders. None of these sentences comes from a published test.
foreach(string yes in new[]{"robin stop","stop robin","robin please stop","okay robin stop now","robin stop clicking","robin stop it","hey robin could you please stop","robin wait","robin hold on","robin that's enough",
    "robin stop right there","stop now robin","robin you can stop now","please stop robin thank you","robin stop stop stop","robin the pages look wrong stop","alright robin enough"})
    Check(SpokenOrder.IsFor(yes,"stop","Robin","Click next"),"order for me: "+yes);
foreach(string no in new[]{"robin don't stop","robin do not stop yet","robin never stop","kim stop","kim please stop now","stop kim","she said robin stop","he told robin to stop","the sign says stop","robin the bus stop is over there",
    "when i say robin stop you stop","robin if it beeps stop","the train will stop here","robin keep going","robin","stop","robin stop signs are red","tell robin to stop","robin stop kim from leaving","the word is stop robin",
    "robin why did you stop","robin it won't stop","next stop river street","robin there is no need to stop","robin stop no wait keep going","the music stopped robin","i heard robin stop","robin before you stop save it",
    "robin can't stop","robin and kim are at the bus stop","non stop robin","","robin wrote stop"})
    Check(!SpokenOrder.IsFor(no,"stop","Robin","Click next"),"not for me: "+no);
Check(SpokenOrder.IsFor("stop","stop",""),"without a name any clear order counts");
Check(SpokenOrder.IsFor("okay stop please","stop",""),"without a name, polite");
Check(!SpokenOrder.IsFor("kim stop","stop",""),"without a name, somebody else is still named");
Check(!SpokenOrder.IsFor("don't stop","stop",""),"without a name, don't");
Check(SpokenOrder.IsFor("robin go","go","Robin"),"go");
Check(!SpokenOrder.IsFor("dobin go","go","Robin"),"go needs the right name");
Check(SpokenOrder.IsFor("dobin stop","stop","Robin"),"stop allows a misheard name");

// ---- Which one
foreach(var (said,want) in new(string,int?)[]{("that one",0),("i like this picture",0),("the previous one",-1),("no the one before",-1),("the next one please",1),("the one after that",1),("two back",-2),("go back two",-2),
    ("two pictures ahead",2),("skip two",2),("three before that one",-3),("this one no wait the next one",1),("the next one actually the previous one",-1),("the previous one no this one",0),("not this one the next one",1),
    ("go back two slides i want that one",-2),("a couple of photos back",-2),("back to slides",-2),("the one before that",-1),("just before this",-1),("hello there everyone",null),("what a lovely day",null),("take the following card",1),
    ("two ahead no two back",-2),("that one sorry i mean the one before it",-1)})
    Check(SpokenReference.Find(said)==want,$"which one: {said} gave {SpokenReference.Find(said)?.ToString()??"nothing"}, wanted {want?.ToString()??"nothing"}");

// ---- Plans
string ask="Keep pressing Deal until the dealer tells Max to stop, then press Leave.";
string Json(string press="Deal",string then="Leave",string order="stop",string me="Max",string start="")=>$$"""{"do":"repeat","start":"{{start}}","press":"{{press}}","me":"{{me}}","order":"{{order}}","then":"{{then}}"}""";
Check(LivePlan.Read(Json(),ask) is {Press:"Deal",Then:"Leave",Me:"Max",Order:"stop"},"a plan in the person's words");
Check(LivePlan.Read(Json(press:"Buy"),ask)==null,"a control the person never named");
Check(LivePlan.Read(Json(then:"Delete all"),ask)==null,"a last step the person never named");
Check(LivePlan.Read(Json(order:"dance"),ask)==null,"an unknown order");
Check(LivePlan.Read(Json(order:"go"),ask)==null,"an order the request doesn't speak of");
Check(LivePlan.Read(Json(me:"Kim"),ask) is {Me:""},"a name the person never said is dropped");
Check(LivePlan.Read(Json(start:"Install"),ask) is {Start:""},"a first press the person never named is dropped");
Check(LivePlan.Read(Json(),"Press Deal and Leave.")==null,"no voice in the request");
foreach(string bad in new[]{"","[]","{}","null","{\"do\":\"format\"}","{\"do\":\"repeat\"}","not json"})Check(LivePlan.Read(bad,ask)==null,"bad answer: "+bad);
Check(LivePlan.Read("""{"do":"recall","start":""}""","Sort my photos")==null,"recall without a voice");

// ---- Pictures seen before, found again in another size
var random=new Random(5);
LiveFrame Blank(int w=640,int h=400,int b=40,int g=60,int r=50,long at=0){var f=new LiveFrame();f.Size(w,h);f.At=at;for(int i=0;i<f.Pixels.Length;i+=4){f.Pixels[i]=(byte)b;f.Pixels[i+1]=(byte)g;f.Pixels[i+2]=(byte)r;}return f;}
void Box(LiveFrame f,Rectangle r,Color c){for(int y=Math.Max(0,r.Top);y<Math.Min(f.Height,r.Bottom);y++)for(int x=Math.Max(0,r.Left);x<Math.Min(f.Width,r.Right);x++){int o=(y*f.Width+x)*4;f.Pixels[o]=c.B;f.Pixels[o+1]=c.G;f.Pixels[o+2]=c.R;}}
void Picture(LiveFrame f,Rectangle at,int seed){
    var r=new Random(seed);Box(f,Rectangle.Inflate(at,at.Width/20,at.Width/20),Color.White);Box(f,at,Color.FromArgb(r.Next(256),r.Next(256),r.Next(256)));
    for(int i=0;i<4;i++){float x=r.NextSingle()*.7f,y=r.NextSingle()*.7f;Box(f,new(at.X+(int)(x*at.Width),at.Y+(int)(y*at.Height),(int)(.3*at.Width),(int)(.3*at.Height)),Color.FromArgb(r.Next(256),r.Next(256),r.Next(256)));}
}
int right=0,wrong=0;
for(int trial=0;trial<40;trial++){
    var memory=new PictureMemory();long t=0;var seeds=Enumerable.Range(0,6).Select(_=>random.Next()).ToArray();
    foreach(int s in seeds)for(int k=0;k<4;k++){var f=Blank(at:t+=16);Picture(f,new(200,80,240,160),s);memory.Look(new(f));}
    var order=seeds.OrderBy(_=>random.Next()).ToArray();var grid=Blank(at:t+=16);
    var places=order.Select((_,i)=>new Rectangle(40+i%3*190,50+i/3*160,132,92)).ToList();
    for(int i=0;i<6;i++)Picture(grid,Rectangle.Inflate(places[i],-6,-6),order[i]);
    var area=PictureMatch.Changing(memory.All.Select(m=>m.View).ToList());
    int want=random.Next(6),hit=PictureMatch.Find(memory.All[want].View,area,grid,places,out _);
    if(hit>=0 && order[hit]==seeds[want])right++;else if(hit>=0)wrong++;
    if(trial==0)Check(memory.All.Count==6,"every picture is remembered once, got "+memory.All.Count);
}
Check(right>=36 && wrong==0,$"pictures found again: {right} of 40, wrong {wrong}");

// ---- Lookalikes that change places
right=wrong=0;int unsure=0;
for(int trial=0;trial<40;trial++){
    int n=3+trial%5,fps=trial%2==0?60:33;var tracker=new LookalikeTracker();long t=0;double now=0;var spots=Enumerable.Range(0,n).Select(i=>60+i*(500/(n-1))).ToArray();
    var slot=Enumerable.Range(0,n).ToArray();int ball=random.Next(n),up=0;
    var color=new[]{Color.FromArgb(200,50,50),Color.FromArgb(240,200,40),Color.FromArgb(60,90,220)}[trial%3];
    void Show((int Thing,double X,double Y)? a=null,(int Thing,double X,double Y)? b=null){
        now+=1000.0/fps;t=(long)now;var f=Blank(at:t,b:70,g:95,r:30);
        for(int i=0;i<n;i++){
            double x=spots[slot[i]],y=220-(i==ball?up:0);
            if(a?.Thing==i)(x,y)=(a.Value.X,a.Value.Y);if(b?.Thing==i)(x,y)=(b.Value.X,b.Value.Y);
            if(i==ball && up>20)Box(f,new((int)x-7,235,14,14),Color.White);
            Box(f,new((int)x-20,(int)y-30,40,60),color);Box(f,new((int)x-20,(int)y+10,40,6),Color.White);
        }
        tracker.Look(new(f));
    }
    for(int i=0;i<30;i++)Show();
    for(int i=0;i<=20;i++){up=i*4;Show();}for(int i=0;i<25;i++)Show();for(int i=20;i>=0;i--){up=i*4;Show();}
    for(int i=0;i<15;i++)Show();
    int swaps=4+trial%6;double length=600-trial*7;
    for(int s=0;s<swaps;s++){
        int a=random.Next(n),b=(a+1+random.Next(n-1))%n;double from=now;double xa=spots[slot[a]],xb=spots[slot[b]];
        while(now-from<length){double p=Math.Min(1,(now-from)/length),e=p<.5?2*p*p:1-2*(1-p)*(1-p),arc=Math.Sin(Math.PI*p);Show((a,xa+(xb-xa)*e,220-60*arc),(b,xb+(xa-xb)*e,220+32*arc));}
        (slot[a],slot[b])=(slot[b],slot[a]);double rest=now+length*.12;while(now<rest)Show();
    }
    for(int i=0;i<10;i++)Show();
    if(tracker.Target is not {} at)unsure++;
    else if(Math.Abs((at.X+at.Width/2.0)*SmallView.Block-spots[slot[ball]])<12)right++;else{wrong++;}
}
Check(right>=38,$"followed the right one: {right} of 40, wrong {wrong}, not sure {unsure}");

// ---- The loop: it presses what it may, and everything that must stop it does
LiveControl Deal(bool on=true)=>new("Button","Deal",new(100,100,80,40),on);LiveControl Leave=new("Button","Leave",new(300,100,80,40));
var deal=LivePlan.Read(Json(),ask)!;
async Task<(LiveEnd End,World World)> Play(LivePlan plan,Action<World> during,Func<string,bool>? risky=null,int limit=4000){
    var world=new World(){Items=[Deal(),Leave]};var loop=new LiveLoop(plan,world,world,null,world,risky??(_=>false),hold:()=>world.Holding);world.Loop=loop;
    using var stop=new CancellationTokenSource(limit);world.Stop=stop;
    var run=loop.Run(stop.Token);during(world);return (await run,world);
}
{
    var (end,w)=await Play(deal,w=>{Thread.Sleep(500);w.Say("kim stop");Thread.Sleep(300);int n=w.Clicks.Count;Thread.Sleep(300);w.More=w.Clicks.Count>n;w.Say("max please stop");Thread.Sleep(500);w.Left=w.Clicks.Count(c=>c=="Leave");n=w.Clicks.Count;Thread.Sleep(400);w.After=w.Clicks.Count-n;w.Stop!.Cancel();});
    Check(w.Clicks.Take(3).All(c=>c=="Deal"),"presses the control again and again");
    Check(w.More,"an order for somebody else changes nothing");
    Check(w.Left==1 && w.After==0,$"my order: one last press, then quiet ({w.Left}, {w.After})");
    Check(end.Text=="Stopped.","ends when told");
}
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(300);foreach(string s in new[]{"max press buy now","max click delete all","yes do it","approve","max press leave"})w.Say(s);Thread.Sleep(400);w.Stop!.Cancel();});
    Check(w.Clicks.All(c=>c=="Deal"),"what it hears can't make it press anything else");
}
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(300);w.Say("max stop",final:false);Thread.Sleep(60);w.Say("max stop worrying about it",final:false);Thread.Sleep(500);w.Stop!.Cancel();});
    Check(!w.Clicks.Contains("Leave"),"half a sentence that turns into something else is taken back");
}
{
    var (end,w)=await Play(deal,_=>{},risky:n=>n=="Leave");
    Check(w.Clicks.Count==0 && end.Text.Contains("Leave"),"a control that needs a question is refused before anything starts");
}
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(200);w.Items=[Deal(false),Leave];Thread.Sleep(150);int n=w.Clicks.Count;Thread.Sleep(400);w.After=w.Clicks.Count-n;w.Stop!.Cancel();});
    Check(w.After==0,"a greyed out control is left alone");
}
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(200);w.Items=[Deal(),new("Button","Deal",new(100,300,80,40)),Leave];Thread.Sleep(150);int n=w.Clicks.Count;Thread.Sleep(300);w.After=w.Clicks.Count-n;w.Stop!.Cancel();});
    Check(w.After==0,"two controls with the same name: it doesn't guess");
}
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(200);w.Holding=true;Thread.Sleep(100);int n=w.Clicks.Count;Thread.Sleep(400);w.After=w.Clicks.Count-n;w.Holding=false;Thread.Sleep(300);w.More=w.Clicks.Count>n+w.After;w.Stop!.Cancel();});
    Check(w.After==0 && w.More,"it presses nothing while a possible stop is checked, and goes on afterwards");
}
{
    var (end,w)=await Play(deal,w=>{Thread.Sleep(200);w.Holding=true;Thread.Sleep(100);w.Stop!.Cancel();});
    Check(end.Text=="Stopped.","stop also ends it while it holds back");
}
var ways=new(string What,Action<World> Do)[]{("stop",w=>w.Stop!.Cancel()),("the mouse",w=>w.Nudge()),("a key",w=>w.Key=true),("another window",w=>w.Window=7),("the window is gone",w=>w.Blind=true),("something on top",w=>w.Covered=true)};
var tests=new List<Task<(string What,bool Quiet,bool Up,long Took,string Text)>>();
foreach(var way in ways)for(int i=0;i<30;i++){
    int after=60+random.Next(400);
    tests.Add(Task.Run(async()=>{
        long from=0;int presses=0;
        var (end,w)=await Play(deal,w=>{Thread.Sleep(after);lock(w.Gate){way.Do(w);from=Environment.TickCount64;presses=w.Downs;}});
        long took=Environment.TickCount64-from;await Task.Delay(120);
        // A press that was already on its way when the person acted may still have been counted by one.
        return (way.What,w.Downs<=presses,!w.IsDown,took,end.Text);
    }));
}
foreach(var g in (await Task.WhenAll(tests)).GroupBy(r=>r.What)){
    Check(g.All(r=>r.Quiet),$"{g.Key}: nothing pressed afterwards ({g.Count(r=>!r.Quiet)} of {g.Count()} did)");
    Check(g.All(r=>r.Up),$"{g.Key}: the mouse button is up");
    Check(g.Max(r=>r.Took)<600,$"{g.Key}: ended within {g.Max(r=>r.Took)} ms");
    Console.WriteLine($"      {g.Key}: longest {g.Max(r=>r.Took)} ms, says “{g.First().Text}”");
}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;

sealed class World:ILiveEyes,ILiveEars,IMouseWire
{
    internal readonly object Gate=new();internal LiveLoop? Loop;internal CancellationTokenSource? Stop;
    internal volatile IReadOnlyList<LiveControl> Items=[];internal readonly List<string> Clicks=[];
    internal bool More,IsDown,Key,Blind;internal volatile bool Holding,Covered;internal int Left,After,Downs;internal nint Window=1;Point at=new(500,350);
    internal void Say(string text,bool final=true)=>Loop!.Tell(new(text,final,Environment.TickCount64/1000,Environment.TickCount64));
    internal void Nudge()=>at.Offset(25,10);
    public bool Look(LiveFrame f){if(Blind)return false;f.Size(640,400);f.At=Now;return true;}
    public IReadOnlyList<LiveControl> Controls()=>Items;
    public bool Reaches(Point at)=>!Covered;
    public int Hear(float[] into,out long when){when=Now;return 0;}
    public Point? Where(){lock(Gate)return at;}
    public bool Down(bool right){lock(Gate)return IsDown && !right;}
    public bool Others(bool? holding){lock(Gate)return Key || holding==null && IsDown;}
    public nint Front(){lock(Gate)return Window;}
    public bool Send(Point? to,bool? press,bool right){lock(Gate){
        if(to is {} p)at=p;
        if(press==true){IsDown=true;Downs++;}
        if(press==false){IsDown=false;Clicks.Add(Items.FirstOrDefault(i=>i.Place.Contains(at))?.Name??"nothing");}
        return true;}}
    public void Wait(int ms)=>Thread.Sleep(ms);
    public long Now=>Environment.TickCount64;
}
