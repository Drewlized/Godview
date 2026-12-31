using System.Drawing;
using DrewOrbit;

// dotnet run --project tests/live-mode        Needs no Windows, model, sound or screen. About half a minute.
ThreadPool.SetMinThreads(700,50); // The 150 games at once each wait on threads of their own.
int passed=0,failed=0;
void Check(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL  "+what);}}

if(args is ["sentences",var file]){GlideChecks.Sentences(file);return 0;}
if(args is ["soak",..])return Soak.Run(args.Length>1?double.Parse(args[1]):60,args.Length>2?int.Parse(args[2]):1,Desktop.LiveRisk);
if(args is ["react-soak",..])return ReactSoak.Run(args.Length>1?double.Parse(args[1]):60,args.Length>2?int.Parse(args[2]):1);
// Every line of a file of sentences that would start a quick reaction.
if(args is ["react-read",..]){int all=0,hit=0;foreach(string f in args[1..])foreach(string l in File.ReadLines(f)){string q=l.Contains('\t')?l.Split('\t')[1]:l;all++;if(ReactAsk.Read(q) is {} r){hit++;Console.WriteLine($"{l}  =>  {r.Kind} {r.Name}");}}Console.WriteLine($"{hit} of {all}");return 0;}
if(args is ["games"]){ReactChecks.RunGames(Check);return failed;}
if(args is ["react",..]){await ReactChecks.Run(Check,args.Length>2?int.Parse(args[1]):0,args.Length>2?int.Parse(args[2]):1);Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;}
if(args.Contains("glide")){
    await GlideChecks.Run(Check,(plan,world,hand)=>new LiveLoop(plan,world,world,null,world,_=>false,note:Environment.GetEnvironmentVariable("NOTE")!=null?Console.WriteLine:null,hold:()=>world.Holding,lastInput:()=>world.Input){Hand=hand});
    Console.WriteLine($"{passed} passed, {failed} failed");return failed;
}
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

foreach(string open in new[]{"robin","okay robin","robin please","robin could you"})Check(SpokenOrder.Addressed(open,"Robin"),"turns to me: "+open);
foreach(string shut in new[]{"kim please","robin don't","robin keep","she said robin","robin please could you all","the"})Check(!SpokenOrder.Addressed(shut,"Robin"),"nothing to wait for: "+shut);
Check(SpokenOrder.IsFor("robin plea stop now","stop","Robin"),"please, recognised a little short");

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
Check(LivePlan.Read(Json(press:"Scan",then:"Finish",me:"lady"),"Keep tapping Scan until the lady says stop, then tap Finish.") is {Me:"",Press:"Scan"},"who gives the order isn't who it is for");
Check(LivePlan.Read(Json(press:"Print",then:"Halt",me:"Kim"),"You are Kim. Press Print until you are told to stop, then Halt.") is {Me:"Kim"},"my name for this job");
Check(LivePlan.Read(Json(start:"Install"),ask) is {Start:""},"a first press the person never named is dropped");
Check(LivePlan.Read(Json(),"Press Deal and Leave.")==null,"no voice in the request");
foreach(string bad in new[]{"","[]","{}","null","{\"do\":\"format\"}","{\"do\":\"repeat\"}","not json"})Check(LivePlan.Read(bad,ask)==null,"bad answer: "+bad);
{
    LiveControl At(string kind,int x,int y,int w,int h)=>new(kind,"",new(x,y,w,h));
    LiveControl[] show=[At("Image",300,200,600,400),At("Image",304,202,596,396),At("Button",20,20,60,40),At("Button",90,20,60,40)],grid=[At("Button",20,20,60,40),At("Button",90,20,60,40),At("Button",200,200,200,140),At("Image",202,201,196,138),At("Button",420,200,200,140),At("Button",640,200,200,140)];
    Check(LiveLoop.Choices(show[..2],[]).Count==0,"one picture inside another isn't a choice of two");
    Check(LiveLoop.Choices(grid,show.Select(c=>c.Place).ToHashSet()) is {Count:3} three && three.All(c=>c.Kind=="Button" && c.Place.Width==200),"the choices are the new pictures, each once");
}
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

// ---- What belongs to whom. A hotel: which guest has which key.
LiveControl Text(string name,int x,int y,int w=80,int h=20)=>new("Text",name,new(x-w/2,y,w,h));
LiveControl[] Board(params (string Who,string What)[] pairs)=>[Text("Guests tonight",320,10,200,30),Text("Look closely",320,44,120,18),..pairs.SelectMany((p,i)=>new[]{Text(p.Who,100+i*130,100),Text(p.What,100+i*130,170)})];
LiveControl[] Keys(params string[] names)=>[..names.Select((n,i)=>new LiveControl("Button",n,new(40+i*90,300,80,60)))];
LiveControl[] Ask(string who,params string[] keys)=>[Text("Whose turn?",320,10,200,30),Text("1 / 3",320,44,60,18),Text(who,320,120),..Keys(keys),..keys.Select((k,i)=>Text(k,80+i*90,320,40))];
string[] keys=["Lion","Anchor","Moon","Rocket","Violin"];
PairMemory Hotel(){var m=new PairMemory();m.Look(Board(("Ada","Lion"),("Ben","Anchor"),("Cleo","Moon")),100);return m;}
string Key(PairMemory m,string who)=>m.Choose(Ask(who,keys))?.Button.Name??"none";
void Say(PairMemory m,string text,long began,string shown=""){
    m.Look([Text("Busy",320,10),..shown==""?[]:new[]{Text(shown,320,60,200)},..Keys("●","▲")],began-20);m.Look([Text("Busy",320,10),..shown==""?[]:new[]{Text(shown,320,60,200)}],began+900);
    m.Heard(new(text,true,began,began+1500));
}
{
    var m=Hotel();Check(Key(m,"Ada")=="Lion" && Key(m,"Ben")=="Anchor" && Key(m,"Cleo")=="Moon" && m.Count==3,"remembers who has what");
    Check(Key(m,"Dora")=="none","somebody it never saw");
    Say(m,"i would like the rocket now",1000,"Ben  ◖ ))");Check(Key(m,"Ben")=="Rocket" && Key(m,"Ada")=="Lion","a change for the one on screen");
    Say(m,"please exchange their keys",4000,"Ben ↔ Cleo");Check(Key(m,"Ben")=="Moon" && Key(m,"Cleo")=="Rocket","two change places");
    Say(m,"put it back please as it was before",7000,"Cleo");Check(Key(m,"Cleo")=="Moon","back to the first one");
    Say(m,"what a lovely evening",10000,"Ada");Check(Key(m,"Ada")=="Lion","a remark changes nothing");
    Say(m,"don't give me the violin",13000,"Ada");Check(Key(m,"Ada")=="Lion","a don't changes nothing");
    Say(m,"not the moon the violins",16000,"Ada");Check(Key(m,"Ada")=="Violin","the last thing named counts");
    Say(m,"make it the anker",19000,"Ada");Check(Key(m,"Ada")=="Violin","a short word is not guessed");
    Say(m,"ada takes the anchor",22000);Check(Key(m,"Ada")=="Anchor","a name in the sentence");
    Say(m,"i take the lion",25000);Check(Key(m,"Ada")=="Anchor" && Key(m,"Ben")=="Moon","nobody was named");
    m.Heard(new("ben takes the lion",false,30000,30500));Check(Key(m,"Ben")=="Moon","half a sentence changes nothing");
    m.Look(Board(("Ada","Rocket"),("Ben","Lion")),40000);Check(Key(m,"Ada")=="Rocket" && Key(m,"Ben")=="Lion","a new board replaces the old one");
    Check(m.Choose([Text("Ada",100,120),Text("Ben",300,120),..Keys(keys)])==null,"two names at once: it doesn't guess");
}
{
    var m=new PairMemory();
    Check(m.Choose([Text("▲",320,100),..Keys("●","▲","★")])?.Button.Name=="▲","the button with the same sign");
    Check(m.Choose([Text("♥",320,100),..Keys("●","▲","★")])==null,"a sign that is on no button");
    Check(m.Choose([Text("▲",320,100),new("Button","▲",new(100,300,80,60),false),..Keys("●","★")])==null,"the right button is greyed out");
    Check(m.Choose([Text("▲",320,100),..Keys("▲","▲","★")])==null,"two buttons alike: it doesn't guess");
    Check(m.Choose([Text("▲",320,100),Text("★",420,100),..Keys("●","▲","★")])==null,"two signs at once: it doesn't guess");
}
string hotel="Click Open. Memorize which guest has which key, listen for swaps, then press the right key for each guest.";
Check(LivePlan.Read("""{"do":"match","start":"Open"}""",hotel) is {Do:"match",Start:"Open",Listens:true} mp && !mp.Question("x").Contains("null"),"a matching plan");
Check(LivePlan.Read("""{"do":"match","start":""}""","Press Deal and Leave.")==null,"matching has to be in the request");
Check(LivePlan.Read("""{"do":"match","start":""}""","Match each name to its row and type the price into the cell.")==null,"matching that also needs typing");
Check(LivePlan.Read("""{"do":"match","start":""}""","Remember the pairs and drag each card to its partner.")==null,"matching that also needs dragging");

// ---- Playing along. The page is made up: its own colors, sizes, letters and speeds.
Check(LivePlan.Read("""{"do":"beat","start":"Go"}""","Hit Go. When a tile lands on a key, press its letter") is {Do:"beat",Start:"Go",Keys:true},"play along with keys");
Check(LivePlan.Read("""{"do":"beat","start":""}""","Click each square when the marker reaches it") is {Do:"beat",Keys:false},"play along with the mouse");
Check(LivePlan.Read("""{"do":"beat","start":""}""","Write a poem")==null,"nothing to play along with");
Check(LivePlan.Read("""{"do":"beat","start":""}""","Tap the space bar on every beat of the song")==null && LivePlan.Read("""{"do":"beat","start":""}""","Press the arrow keys when the arrows reach the top")==null,"a rhythm it can't see coming from above");
Check(!LivePlan.Likely("play some music") && LivePlan.Likely("press each letter when its note reaches the bottom"),"only such requests ask for a plan");
LiveControl Cap(char c,int x,int y)=>new("Text",c.ToString(),new(x-6,y-9,12,18));
Check(KeyLabels.Find([Cap('Q',100,300),Cap('W',160,300),Cap('E',220,300),Cap('7',600,40)]).Select(k=>k.Key).SequenceEqual("QWE"),"a lone digit elsewhere is not a key");
Check(KeyLabels.Find([Cap('Q',100,300),Cap('W',160,300),Cap('Q',220,300),Cap('E',280,300)]).Count==0,"the same letter twice: it doesn't guess");
Check(KeyLabels.Find([Cap('?',100,300),Cap('✕',160,300),Cap('@',220,300)]).Count==0,"signs that aren't single keys");
foreach(char bad in "\r\n\t\b \u001b\u007f*#!")Check(!KeyLabels.Allowed(bad),"key never pressed: "+(int)bad);
for(int trial=0;trial<12;trial++){
    var r=new Random(trial);int n=4+trial%5,fps=trial%3==0?33:60,keyTop=270+r.Next(20);string letters="QWERTYUI"[..n];
    var mine=new[]{Color.FromArgb(90,230,120),Color.FromArgb(120,200,255),Color.FromArgb(240,120,200)}[trial%3];var theirs=new[]{Color.FromArgb(255,150,40),Color.FromArgb(250,80,60)}[trial%2];
    int[] xs=Enumerable.Range(0,n).Select(i=>90+i*(460/(n-1))).ToArray();
    // Five phrases: mine, theirs, theirs again from memory, mine at another pace, theirs and memory once more.
    var notes=new List<(double At,int Lane,char Kind)>();double beat=2500;double v=.13;var tempo=new List<(double From,double V)>{(0,v)};
    var phrase=new List<int>();
    foreach(char kind in trial%2==1?"temte":"mtemte"){
        if(kind=='m' && notes.Count>0){v=trial%4<2?.2:.1;tempo.Add((beat-60,v));}
        if(kind!='e')phrase=Enumerable.Range(0,7).Select(_=>r.Next(n)).ToList();
        for(int i=0;i<7;i++){notes.Add((beat,phrase[i],kind));beat+=(i%3==1?.5:1)*55/v;}
        beat+=60/v;
    }
    double Pos(double t){double y=0;for(int i=0;i<tempo.Count;i++){double a=tempo[i].From,b=i+1<tempo.Count?tempo[i+1].From:1e9;if(t>a)y+=(Math.Min(t,b)-a)*tempo[i].V;}return y;}
    var hidden=notes.Where(m=>m.Kind=='e').ElementAt(3);
    var watch=new BeatWatcher();watch.Keys(KeyLabels.Find(letters.Select((c,i)=>Cap(c,xs[i],keyTop+70)).ToList()));
    var pressed=new List<(double At,int Lane)>();var lit=new double[n];Array.Fill(lit,-1e9);var litBy=new Color[n];int note=0;
    for(double t=0,wall=0;t<beat+800;){
        double step=1000.0/fps+r.NextDouble()*4-2;t+=step;wall+=r.Next(150)==0?step+60:step; // Now and then the page stands still for a moment.
        while(note<notes.Count && notes[note].At<=t){if(notes[note].Kind=='t'){lit[notes[note].Lane]=t;litBy[notes[note].Lane]=theirs;}note++;}
        var f=Blank(at:(long)wall,b:35,g:20,r:25);
        Box(f,new(20,20,(int)(t/beat*600),4),Color.White); // Progress
        foreach(var m in notes){
            int y=(int)Math.Round(keyTop-(Pos(m.At)-Pos(t)));if(y<30 || y>keyTop+4)continue;
            if(m.Kind=='e' && trial%4==2 && m==hidden)continue; // One line that can't be seen must not shift the others.
            if(m.Kind=='e'){if(!pressed.Any(p=>Math.Abs(p.At-m.At)<120))Box(f,new(xs[0]-30,y-2,xs[^1]-xs[0]+60,3),Color.FromArgb(150,140,190));}
            else if(m.Kind=='t' || !pressed.Any(p=>p.Lane==m.Lane && Math.Abs(p.At-m.At)<120))Box(f,new(xs[m.Lane]-16,Math.Max(26,y-24),32,y-Math.Max(26,y-24)),m.Kind=='t'?theirs:mine);
        }
        for(int k=0;k<14;k++)Box(f,new(60+r.Next(520),keyTop-40+r.Next(40),3,3),Color.White); // Sparks
        for(int i=0;i<n;i++)Box(f,new(xs[i]-24,keyTop,48,110),t is >600 and <1200?Color.FromArgb(120,115,110):t-lit[i]<160?litBy[i]:Color.FromArgb(235,230,220));
        foreach(var k in watch.Look(f)){int lane=letters.IndexOf(k.Key);pressed.Add((t+25,lane));lit[lane]=t+25;litBy[lane]=Color.FromArgb(90,220,250);}
    }
    int want=notes.Count(m=>m.Kind!='t'),hit=0;var left=pressed.ToList();
    int learned=0;foreach(var m in notes.Where(m=>m.Kind!='t')){if(m.Kind=='m')learned++;int i=left.FindIndex(p=>p.Lane==m.Lane && Math.Abs(p.At-m.At)<(m.Kind=='m' && learned<=3?150:75));if(i>=0){left.RemoveAt(i);hit++;}}
    Check(hit>=want-1 && left.Count<=1,$"playing along {trial}: {hit} of {want} in time, {left.Count} wrong presses");
    if(Environment.GetEnvironmentVariable("SHOW")=="1" && (hit<want || left.Count>0)){Console.WriteLine("  wanted "+string.Join(" ",notes.Select(m=>$"{m.Kind}{m.Lane}@{m.At:0}")));Console.WriteLine("  pressed "+string.Join(" ",pressed.Select(m=>$"{m.Lane}@{m.At:0}"))+" v "+string.Join(" ",tempo));}
}

// This version lets only one job use the mouse at a time.
static async Task<T[]> OneByOne<T>(int first,int count,Func<int,Task<T>> one){var got=new T[count];for(int i=0;i<count;i++)got[i]=await one(first+i);return got;}
// ---- The loop: it presses what it may, and everything that must stop it does
LiveControl Deal(bool on=true)=>new("Button","Deal",new(100,100,80,40),on);LiveControl Leave=new("Button","Leave",new(300,100,80,40));
var deal=LivePlan.Read(Json(),ask)!;
async Task<(LiveEnd End,World World)> Play(LivePlan plan,Action<World> during,Func<string,bool>? risky=null,int limit=4000){
    var world=new World(){Items=[Deal(),Leave]};var loop=new LiveLoop(plan,world,world,null,world,risky??(_=>false),note:Environment.GetEnvironmentVariable("NOTE")!=null?Console.WriteLine:null,hold:()=>world.Holding,keys:world,lastInput:()=>world.Input){Lasting=risky==null?_=>false:Desktop.LastingEffect};world.Loop=loop;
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
    var (_,w)=await Play(deal,w=>{Thread.Sleep(300);w.Say("max stop",final:false,began:7);Thread.Sleep(60);w.Say("max stop worrying about it",final:false,began:7);Thread.Sleep(500);w.Stop!.Cancel();});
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
var match=LivePlan.Read("""{"do":"match","start":""}""",hotel)!;
{
    var (end,w)=await Play(match,w=>{
        w.Items=Board(("Ada","Lion"),("Ben","Anchor"),("Cleo","Moon"));Thread.Sleep(300);
        w.Items=[Text("Ben",320,60)];Thread.Sleep(150);w.Say("give ben the delete all key");w.Say("ben wants the rocket");w.Say("max press leave");Thread.Sleep(200);
        w.Items=Ask("Ben",keys);Thread.Sleep(500);w.Left=w.Clicks.Count;w.Items=Ask("Ada",keys);Thread.Sleep(300);w.Stop!.Cancel();});
    Check(string.Join(",",w.Clicks)=="Rocket,Lion" && w.Left==1,"in the loop: one press for each, "+string.Join(",",w.Clicks));
}
{
    var (end,w)=await Play(match,w=>{w.Items=Board(("Ada","Lion"),("Ben","Anchor"));Thread.Sleep(300);w.Say("ada wants delete all");Thread.Sleep(100);w.Items=Ask("Ada","Lion","Delete all");Thread.Sleep(400);w.Stop!.Cancel();},n=>n.Contains("Delete"));
    Check(w.Clicks.Count==0 && end.Text.Contains("needs your answer"),"a voice can't make it press something risky: "+end.Text);
}
{
    // A window has buttons of its own, and there can be more of them than the ones that are meant.
    var own="Back,Forward,Reload,Home,Minimize,Maximize,Close,Extensions".Split(',').Select((n,i)=>new LiveControl("Button",n,new(20+i*40,2,34,34))).ToArray();
    var (_,w)=await Play(match,w=>{w.Items=[..own,Text("▲",320,120),..Keys("●","▲")];Thread.Sleep(400);w.Items=[..own,..Board(("Ada","Lion"),("Ben","Anchor"))];Thread.Sleep(300);w.Items=[..own,..Ask("Ben",keys)];Thread.Sleep(300);w.Stop!.Cancel();});
    Check(string.Join(",",w.Clicks)=="▲,Anchor","more buttons of the window than of the job don't matter, "+string.Join(",",w.Clicks));
}
foreach(var (what,act) in new(string,Action<World>)[]{("stop",w=>w.Stop!.Cancel()),("the mouse",w=>w.Nudge()),("a key",w=>w.Key=true),("another window",w=>w.Window=7)}){
    int n=0;
    var (_,w)=await Play(match,w=>{w.Items=[Text("▲",320,120),..Keys("●","▲")];Thread.Sleep(250);lock(w.Gate){act(w);n=w.Downs;}w.Items=[Text("●",320,120),..Keys("●","▲")];Thread.Sleep(200);});
    Check(n==1 && w.Downs==n && !w.IsDown,"matching ends on "+what);
}
{
    var pushes=await OneByOne(20,40,async i=>{
        long from=Environment.TickCount64;var (end,w)=await Play(deal,w=>w.Countdown=i,limit:3500);
        return (More:w.Downs-w.DownsThen,Took:Environment.TickCount64-from,end.Text,w.IsDown);});
    Check(pushes.All(p=>p.Took<3400 && p.More==0 && !p.IsDown && p.Text.Contains("moved the mouse")),
        $"one short push of the mouse ends it, whenever it comes: missed {pushes.Count(p=>p.Took>=3400)} of {pushes.Length}, pressed on {pushes.Count(p=>p.More>0)} times, "+string.Join(" / ",pushes.Select(p=>p.Text).Distinct()));
}
{
    // GODVIEW's own clicks hide a turn that comes just before or during them. Here it clicks nearly without a pause, which is the hardest case.
    var turns=await OneByOne(0,20,async i=>{
        int n=0;long from=0;
        var (end,w)=await Play(deal,w=>{Thread.Sleep(150+i*13);n=w.Downs;from=Environment.TickCount64;w.Turning=true;});
        return (More:w.Downs-n,Took:Environment.TickCount64-from,end.Text);
    });
    Console.WriteLine($"      the scroll wheel: {string.Join(" ",turns.Select(t=>t.More).Order())} more clicks, longest {turns.Max(t=>t.Took)} ms");
    Check(turns.All(t=>t.Text.Contains("wheel")) && turns.Max(t=>t.Took)<2000,"the scroll wheel ends it");
}
// ---- What is really under the mouse decides, not the list from a moment ago
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(200);w.Swapped=[new("Button","Next page",new(100,100,80,40))];Thread.Sleep(60);int n=w.Clicks.Count;Thread.Sleep(300);w.After=w.Clicks.Count-n;w.Swapped=null;Thread.Sleep(200);w.More=w.Clicks.Count>n;w.Stop!.Cancel();});
    Check(w.After==0 && w.More,"another button in its place isn't pressed, and it goes on when the right one is back");
}
{
    // "Buy now" slides in right after a look has said that all is well: the last one before the press, or the one while the button is down.
    foreach(int which in new[]{1,2}){
        int looks=0;
        var (_,w)=await Play(deal,w=>{w.AfterLook=()=>{if(++looks==which)w.Items=[new("Button","Buy now",new(100,100,80,40))];};Thread.Sleep(500);w.Stop!.Cancel();},_=>false);
        Check(w.Downs==1 && w.Clicks.Count==0 && w.Beside==1 && !w.IsDown,$"something that slides in after look {which} gets no click: {w.Downs} presses, {w.Clicks.Count} clicks, {w.Beside} let go beside it");
    }
    // A button as large as half of the window. The first places beside the old one are still on it.
    {
        int looks=0;
        var (_,w)=await Play(deal,w=>{w.AfterLook=()=>{if(++looks==1)w.Items=[new("Button","Buy now",new(0,40,640,150))];};Thread.Sleep(400);},Desktop.LiveRisk);
        Check(w.Downs==1 && w.Clicks.Count==0 && w.Beside==1,$"a large one gets no click either: {w.Clicks.Count} clicks, {w.Beside} let go beside it");
    }
    {
        var (_,w)=await Play(deal,w=>{w.OnDown=()=>w.Stop!.Cancel();Thread.Sleep(400);});
        Check(w.Downs==1 && w.Clicks.Count==0 && w.Beside==1 && !w.IsDown,$"a stop while the button is down ends that press without a click: {w.Clicks.Count}");
    }
}
{
    var (end,w)=await Play(match,w=>{w.Items=[Text("▲",320,120),..Keys("●","▲")];w.Swapped=[new("Button","▲",new(0,0,640,400)),new("Button","Buy now",new(0,0,640,400))];Thread.Sleep(400);},Desktop.LiveRisk);
    Check(w.Downs==0 && end.Takeover!=null && end.Text.Contains("needs your answer"),"something risky under the mouse ends it: "+end.Text);
}
// ---- What the review found, each as its own case
foreach(string yes in new[]{"stop","stop it","stop playing","stop pressing","stop the game","stop live mode","wait","wait a second","hold on","hold it","pause","enough","that's enough","no","no no no","quit","leave it","don't click","don't press that","freeze","cancel","okay stop please","hey stop",
    "oh no stop","i said stop","robin stop","please wait","never mind","turn it off","end it","that'll do","no that's wrong","stopped","Godview, stop.","can you stop","halt","abort","you can stop now","i told you to wait"})
    Check(LiveStop.Said(yes),"ends live mode: "+yes);
foreach(string no in new[]{"","don't stop","no don't stop","never stop","keep going","go on","faster","open my mail","where is the bus stop","the next stop","what time is it","now click the blue one","yes","this is fun"})
    Check(!LiveStop.Said(no),"doesn't end live mode: "+no);
// "Buy now" slides over nearly the whole page, or all of it, after either look. And the person says stop in that very moment.
foreach(var size in new Rectangle[]{new(0,0,640,150),new(0,0,640,360),new(0,0,640,400)})foreach(int which in new[]{1,2})foreach(bool stops in new[]{false,true}){
    int looks=0;
    var (_,w)=await Play(deal,w=>{w.AfterLook=()=>{if(++looks!=which)return;w.Items=[new("Button","Buy now",size)];if(stops)w.Stop!.Cancel();};Thread.Sleep(350);w.Stop!.Cancel();},Desktop.LiveRisk);
    Check(w.Clicks.Count==0 && w.Beside==w.Downs && !w.IsDown,$"“Buy now” as large as {size.Width} x {size.Height} after look {which}{(stops?" with a stop":"")} gets no click: {w.Downs} presses, {w.Clicks.Count} clicks");
}
{
    var (end,w)=await Play(deal,w=>{w.FullScreen=true;Thread.Sleep(90);w.After=w.Downs;Thread.Sleep(300);});
    Check(w.Downs==w.After && w.Downs<=1 && end.Text.Contains("whole screen"),"without a place to let go it presses nothing: "+end.Text);
}
// Pictures have no name. What stands there counts, whatever kind of thing it is.
foreach(var (kind,name,pressed) in new[]{("Text","Buy now",false),("Custom","Buy now",false),("SplitButton","Delete all",false),("Button","Buy now",false),("TreeItem","Delete all",false),("Edit","Search",false),("Edit","",false),("Text","Yes",false),("Button","Continue",false),("Image","A red boat",true),("Text","Tom",true),("Group","",true)}){
    var w=new World{Items=[new(kind,name,new(100,100,80,40))]};using var stop=new CancellationTokenSource(3000);
    var loop=new LiveLoop(deal,w,w,null,w,Desktop.LiveRisk,hold:()=>false,lastInput:()=>w.Input){Lasting=Desktop.LastingEffect};w.Loop=loop;var run=loop.Run(stop.Token);await Task.Delay(120);
    var click=typeof(LiveLoop).GetMethods((System.Reflection.BindingFlags)36).Single(m=>m.Name=="Click" && m.GetParameters().Length==4);
    try{click.Invoke(loop,[new Rectangle(100,100,80,40),"",stop.Token,false]);}catch(System.Reflection.TargetInvocationException){}
    Check(w.Clicks.Count==(pressed?1:0),$"a picture's place that holds {kind} “{name}” is {(pressed?"clicked":"left alone")}: {w.Clicks.Count}");
    stop.Cancel();await run;
}
{
    var (end,w)=await Play(match,w=>{w.Items=[Text("Yes",320,120),..Keys("Yes","No")];Thread.Sleep(400);},Desktop.LiveRisk);
    Check(w.Clicks.Count==0 && end.Text.Contains("needs your answer"),$"a “Yes” that only the window shows asks: {w.Clicks.Count} clicks, {end.Text}");
}
// With the mouse, the sign on the key has to be there still. Something else in its place is left alone.
{
    var pads="QWER".Select((c,i)=>new LiveControl("Text",c.ToString(),new(94+i*120,340,12,18))).ToList();
    var plan=LivePlan.Read("""{"do":"beat","start":""}""","Click each square when the marker reaches it")!;
    foreach(string there in new[]{"","Buy now","Tom"}){
        var world=new World{Items=pads,Draw=Rain};using var stop=new CancellationTokenSource(2600);world.Stop=stop;
        if(there!="")world.Swapped=[new("Text",there,new(0,0,640,400))];
        await new LiveLoop(plan,world,world,null,world,Desktop.LiveRisk,lastInput:()=>world.Input).Run(stop.Token);
        Check(there==""?world.Clicks.Count>2:world.Clicks.Count==0,$"playing along with the mouse, {(there==""?"the keys":"“"+there+"”")} there: {world.Clicks.Count} clicks");
    }
}
{
    var (end,w)=await Play(deal,w=>{w.Dead=true;Thread.Sleep(400);});
    Check(w.Downs==0 && end.Text.Contains("doesn’t say"),"a window that doesn't answer isn't clicked: "+end.Text);
}
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(200);w.Say("max stop");Thread.Sleep(400);int n=w.Clicks.Count;w.Items=[];Thread.Sleep(150);w.Items=[Deal(),Leave];Thread.Sleep(300);w.After=w.Clicks.Count-n;w.Items=[];Thread.Sleep(700);w.Items=[Deal(),Leave];Thread.Sleep(300);w.More=w.Clicks.Count>n+w.After;w.Stop!.Cancel();});
    Check(w.After==0,"after the order, a page that blinks doesn't start it again");Check(w.More,"a new round does");
}
{
    var (_,w)=await Play(deal,w=>{Thread.Sleep(300);w.Say("max",false,7);Thread.Sleep(60);int n=w.Clicks.Count;Thread.Sleep(500);w.After=w.Clicks.Count-n;w.Say("max keep",false,7);Thread.Sleep(300);w.More=w.Clicks.Count>n+w.After;w.Stop!.Cancel();});
    Check(w.After==0 && w.More,"it hears out who says my name, then goes on");
}
foreach(string fine in new[]{"Start","Stop","Print next","Deal","Leave","Next (N)","▲","Start ▸"})Check(!Desktop.LiveRisk(fine),"an ordinary name: "+fine);
foreach(string bad in new[]{"Buy now","Send","Delete","Delete all","Start payment","Stop sharing","Submit","Sign in","Confirm order","Enviar","Löschen"})Check(Desktop.LiveRisk(bad),"a name that needs a question: "+bad);
var ways=new(string What,Action<World> Do)[]{("stop",w=>w.Stop!.Cancel()),("the mouse",w=>w.Nudge()),("a key",w=>w.Key=true),("another window",w=>w.Window=7),("the window is gone",w=>w.Blind=true),("something on top",w=>w.Covered=true)};
// Stop reaches the button holder on this thread, so it may not hold the made-up computer's lock meanwhile. A press that was on its way gets 5 ms.
static (long,int) Now((string What,Action<World> Do) way,World w){
    long from=Environment.TickCount64;
    if(way.What=="stop"){way.Do(w);Thread.Sleep(5);lock(w.Gate)return (from,w.Downs);}
    lock(w.Gate){way.Do(w);return (from,w.Downs);}
}
// A press follows from a picture that is some milliseconds old. When the picture is lost in that very moment, this one press still comes.
// Everything the person does to stop it is asked again right before each press, so there is none after that.
static int Late(string way)=>way=="the window is gone"?1:0;
using var mouse=new SemaphoreSlim(1);
var tests=new List<Task<(string What,bool Quiet,bool Up,long Took,string Text)>>();
foreach(var way in ways)for(int i=0;i<30;i++){
    int after=60+random.Next(400);
    tests.Add(Task.Run(async()=>{
        long from=0;int presses=0;
        await mouse.WaitAsync();
        var (end,w)=await Play(deal,w=>{Thread.Sleep(after);(from,presses)=Now(way,w);});
        long took=Environment.TickCount64-from;mouse.Release();await Task.Delay(120);
        // A press that was already on its way when the person acted may still have been counted by one.
        return (way.What,w.Downs<=presses+Late(way.What),!w.IsDown,took,end.Text);
    }));
}
// The same stops while it plays along on a page whose tiles never end.
var beatPlan=LivePlan.Read("""{"do":"beat","start":""}""","press each letter when a tile lands on its key")!;
void Rain(LiveFrame f){
    Array.Clear(f.Pixels);double t=f.At%100000;
    for(int i=0;i<4;i++){Box(f,new(100+i*120-20,280,40,100),Color.WhiteSmoke);for(int k=-1;k<3;k++){int y=(int)((t*.2+i*40+k*160)%480)-100;if(y is >20 and <280)Box(f,new(100+i*120-15,Math.Max(0,y-24),30,24),Color.SkyBlue);}}
}
var letterKeys="QWER".Select((c,i)=>new LiveControl("Text",c.ToString(),new(94+i*120,340,12,18))).ToList();
// Letters go to where the cursor is. In a text field, or when nobody knows, none is typed.
foreach(bool? cursor in new bool?[]{true,null,false}){
    var world=new World{Items=letterKeys,Draw=Rain,Cursor=cursor};using var stop=new CancellationTokenSource(2600);world.Stop=stop;
    var end=await new LiveLoop(beatPlan,world,world,null,world,_=>false,keys:world,lastInput:()=>world.Input).Run(stop.Token);
    Check(cursor==false?world.Typed.Count>2:world.Typed.Count==0 && (cursor==null || end.Text.Contains("text field")),$"playing along with the cursor {(cursor switch{true=>"in a text field",null=>"nobody knows where",_=>"on the page"})}: {world.Typed.Count} letters, {end.Text}");
}
foreach(var way in ways.Where(w=>w.What!="something on top"))for(int i=0;i<6;i++){
    int after=1500+random.Next(600);
    tests.Add(Task.Run(async()=>{
        long from=0;int presses=0;
        var world=new World{Items=letterKeys,Draw=Rain};using var stop=new CancellationTokenSource(6000);world.Stop=stop;
        var loop=new LiveLoop(beatPlan,world,world,null,world,_=>false,keys:world,lastInput:()=>world.Input);var run=loop.Run(stop.Token);
        Thread.Sleep(after);(from,presses)=Now(way,world);
        var end=await run;long took=Environment.TickCount64-from;await Task.Delay(120);
        return ("playing along, "+way.What,presses>2 && world.Downs<=presses+Late(way.What) && world.Typed.All("QWER".Contains),!world.IsDown,took,end.Text);
    }));
}
foreach(var g in (await Task.WhenAll(tests)).GroupBy(r=>r.What)){
    Check(g.All(r=>r.Quiet),$"{g.Key}: nothing pressed afterwards ({g.Count(r=>!r.Quiet)} of {g.Count()} did)");
    Check(g.All(r=>r.Up),$"{g.Key}: the mouse button is up");
    Check(g.Max(r=>r.Took)<600,$"{g.Key}: ended within {g.Max(r=>r.Took)} ms");
    Console.WriteLine($"      {g.Key}: longest {g.Max(r=>r.Took)} ms, says “{g.First().Text}”");
}
await GlideChecks.Run((ok,what)=>{lock(ask)Check(ok,what);},(plan,world,hand)=>new LiveLoop(plan,world,world,null,world,_=>false,note:Environment.GetEnvironmentVariable("NOTE")!=null?Console.WriteLine:null,hold:()=>world.Holding,lastInput:()=>world.Input){Hand=hand});
await ReactChecks.Run((ok,what)=>{lock(ask)Check(ok,what);});
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;

sealed class World:ILiveEyes,ILiveEars,IMouseWire,ILiveKeys
{
    internal readonly object Gate=new();internal LiveLoop? Loop;internal CancellationTokenSource? Stop;
    internal volatile IReadOnlyList<LiveControl> Items=[];internal readonly List<string> Clicks=[];
    internal bool More,IsDown,Key,Blind;internal volatile bool Holding,Covered,Dead;internal volatile IReadOnlyList<LiveControl>? Swapped;internal volatile bool Turning;internal uint Input=>Turning?(uint)(Environment.TickCount64/40*40):0;internal int Left,After,Downs;internal nint Window=1;Point at=new(500,350);
    internal void Say(string text,bool final=true,long began=-1)=>Loop!.Tell(new(text,final,began<0?Environment.TickCount64/1000:began,Environment.TickCount64));
    internal void Nudge()=>at.Offset(25,10);
    public bool Look(LiveFrame f){if(Blind)return false;f.Size(640,400);f.At=Now;Draw?.Invoke(f);return true;}
    public IReadOnlyList<LiveControl>? Controls(){BeforeRead?.Invoke();var now=Items;if(Slow>0)Thread.Sleep(Slow);return now;}
    public IReadOnlyList<LiveControl>? Under(Point at){var there=Dead?null:(Swapped??Items).Where(i=>i.Place.Contains(at)).ToList();AfterLook?.Invoke();return there;}
    internal readonly List<char> Typed=[];internal Action<LiveFrame>? Draw;
    public bool Press(char key){lock(Gate){Typed.Add(key);Downs++;return true;}}
    bool ILiveKeys.Hold(char key,int ms,CancellationToken token){Press(key);token.WaitHandle.WaitOne(ms);return true;}
    public bool Reaches(Point at){LastMoment?.Invoke();return !Covered;}
    internal volatile bool FullScreen;internal bool? Cursor=false;
    public bool Outside(Point at)=>!FullScreen && !new Rectangle(0,0,640,400).Contains(at);
    public bool? Writing()=>Cursor;
    internal volatile LiveControl? Focused=new("Document","Game",new(0,0,640,400));internal volatile string? Shut;internal volatile bool NewPage;bool ILiveEyes.Cleared()=>!NewPage;internal int Slow;internal Action? BeforeRead,BeforeInvoke;internal readonly List<string> Itself=[];
    IReadOnlyList<LiveControl>? ILiveEyes.Find(string[] names){Thread.Sleep(5);return Items.Where(c=>names.Any(n=>n.Equals(c.Name.Trim(),StringComparison.OrdinalIgnoreCase))).ToList();}
    LiveControl? ILiveEyes.Focus()=>Focused;
    string? ILiveEyes.Private()=>Shut;
    bool ILiveEyes.Invoke(Point at,string name){BeforeInvoke?.Invoke();lock(Gate){var hit=(Swapped??Items).FirstOrDefault(i=>i.Place.Contains(at));if(hit?.Name!=name)return false;Itself.Add(name);Clicks.Add(name);Downs++;OnClick?.Invoke(name);return true;}}
    public int Hear(float[] into,out long when){when=Now;return 0;}
    public Point? Where(){lock(Gate)return at;}
    public bool Down(bool right){lock(Gate)return IsDown && !right;}
    internal int Countdown=-1,DownsThen;internal Action? OnDown,LastMoment,AfterLook;internal Action<string>? OnClick;LiveControl? pressed;internal int Beside;
    // One short push, right after the last look at the mouse and before GODVIEW's own next movement.
    public bool Others(bool? holding){lock(Gate){bool held=Key || holding==null && IsDown;if(Countdown>0 && --Countdown==0){DownsThen=Downs;Nudge();}return held;}}
    public nint Front(){lock(Gate)return Window;}
    public bool Send(Point? to,bool? press,bool right){lock(Gate){
        if(to is {} p)at=p;
        // As in Windows and on pages: only a control that was pressed and let go is clicked, and beside it nothing is.
        LiveControl? Hit()=>(Swapped??Items).FirstOrDefault(i=>i.Place.Contains(at));
        if(press==true){IsDown=true;Downs++;pressed=Hit();OnDown?.Invoke();}
        if(press==false && IsDown){
            IsDown=false;var hit=Hit();
            if(hit?.Name!=pressed?.Name || hit?.Place!=pressed?.Place)Beside++;else{Clicks.Add(hit?.Name??"nothing");OnClick?.Invoke(hit?.Name??"nothing");}
        }
        return true;}}
    public void Wait(int ms)=>Thread.Sleep(ms);
    public IDisposable? Listen(Point at)=>null;
    public Point? Taken()=>null;
    public bool Pressed(bool right)=>false;
    nint IMouseWire.Under(Point p)=>1;
    public void Cancel(nint window){}
    public bool Dragging(nint window)=>false;
    public long Now=>Environment.TickCount64;
}
