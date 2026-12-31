using System.Drawing;
using DrewOrbit;

/// <summary>What is moved, without any window: it adds up the steps and keeps when each one came.</summary>
sealed class PretendHand(double least,double from=0,double to=double.MaxValue,double start=0):IGlideHand
{
    internal readonly List<(long At,double By)> Steps=[];internal double Place=start;
    public double Least=>least;public bool Presses=>false;
    public bool Move(double by){lock(Steps){double next=Math.Clamp(Place+by,from,to);if(next==Place)return false;Steps.Add((Environment.TickCount64,next-Place));Place=next;return true;}}
    internal double Pace(int ms){lock(Steps){long t=Environment.TickCount64;return Steps.Where(s=>t-s.At<=ms).Sum(s=>s.By)*1000/ms;}}
    public void Dispose(){}
}
static class GlideChecks
{
    internal static async Task Run(Action<bool,string> check,Func<LivePlan,World,IGlideHand,LiveLoop> make){
        // ---- What starts it
        foreach(var (q,want) in new[]{
            ("Scroll slowly while I read","scroll 1  0.6"),("keep scrolling down until I say stop","scroll 1  1"),("Can you please scroll up slowly until I tell you to stop","scroll -1  0.6"),
            ("start scrolling the page very slowly","scroll 1  0.35"),("auto scroll","scroll 1  1"),("Keep zooming until I say stop","zoom 1  1"),("zoom out slowly","zoom -1  0.6"),
            ("Drag this slider until it looks right","slider 1 this 1"),("move the brightness slider down slowly","slider -1 brightness 0.6"),("keep moving the zoom slider to the left","slider -1 zoom 1"),
            ("Turn the volume down slowly","volume -1  0.6"),("slowly turn up the volume until I say stop","volume 1  0.6"),("lower the volume bit by bit until it sounds good","volume -1  1")})
            check(GlideRequest.Read(q) is {} r && FormattableString.Invariant($"{r.Kind} {r.Way} {r.Name} {r.Pace}")==want,$"“{q}” starts {want}, got {GlideRequest.Read(q)}");
        foreach(string q in new[]{"scroll down","scroll down slowly","scroll down a little","zoom in","turn the volume down","turn the volume down to twenty","move the brightness slider to forty percent","don't keep scrolling",
            "how do I scroll slowly while I read","scroll slowly while I read and send the mail","keep scrolling and click buy now","move this slider","drag this file to the trash until it is gone","keep zooming meetings short","write scroll slowly while I read",
            "delete the page slowly","turn the music down","move the money slowly","scroll to the end"})
            check(GlideRequest.Read(q)==null,$"“{q}” is left to the usual way, got {GlideRequest.Read(q)}");

        // ---- What it does in the loop, with a sentence that grows word by word
        async Task<(LiveEnd End,PretendHand Hand)> Play(string q,PretendHand hand,Action<Action<string>,PretendHand,World> during){
            var world=new World();var loop=make(LivePlan.For(GlideRequest.Read(q)!),world,hand);world.Loop=loop;long id=1;
            using var stop=new CancellationTokenSource(9000);world.Stop=stop;
            void Say(string text){var w=text.Split(' ');for(int i=1;i<=w.Length;i++){loop.Tell(new(string.Join(" ",w[..i]),false,id,0));Thread.Sleep(60);}loop.Tell(new(text,true,id++,0));Thread.Sleep(30);}
            var run=loop.Run(stop.Token);during(Say,hand,world);
            return (await run,hand);
        }
        var tests=new List<Task>();
        void Test(Func<Task> t)=>tests.Add(Task.Run(t));
        Test(async()=>{
            double a=0,b=0,c=0,d=0,e=0;
            var (end,h)=await Play("scroll slowly while I read",new(1),(say,h,w)=>{
                Thread.Sleep(900);a=h.Pace(700);say("faster");Thread.Sleep(800);b=h.Pace(700);say("a lot faster");Thread.Sleep(800);c=h.Pace(700);
                say("slow down");Thread.Sleep(800);d=h.Pace(700);say("wait");Thread.Sleep(900);e=h.Pace(700);say("stop");});
            check(Math.Abs(a-33)<6 && Math.Abs(b/a-1.7)<.35 && Math.Abs(c/b-2.9)<.6 && Math.Abs(c/d-1.7)<.35 && e==0,$"faster, a lot faster, slow down and wait change the pace: {a:0} {b:0} {c:0} {d:0} {e:0} points a second");
            check(end.Text=="Stopped." && end.Done,"“stop” ends it: "+end.Text);
        });
        {
            var w=new GlideWords("scroll");
            check(w.Take("FASTER",false,true)=="faster" && w.Take("FAS",false,false)==null && w.Take("FASTER",false,false)==null,"the quick way comes first, and the ordinary way doesn't say it twice");
            check(w.Take("bastard",true,false)=="faster","a short order heard less well at the end stays as it was");
            check(w.Take("bastard",true,false)=="faster" && GlideSteer.Read(w.Take("bastard file",true,false)??"",true,"scroll")==null && w.Take("bastard file of the old king",true,false) is {} five && GlideSteer.Read(five,true,"scroll")==null,"a short sentence that sounds like an order is one, a longer one isn't");
            w.Take("faster",false,true);string? longer=w.Take("faster than anyone expected the river rose",true,false);
            check(longer!=null && GlideSteer.Read(longer,true,"scroll")==null,"a sentence that only begins like an order takes it back");
            check(w.Take("the river rose above the bridge",false,true)==null,"other words don't come through the quick way");
            check(new GlideWords("zoom").Take("ZUM OUT",false,true)=="zoom out" && new GlideWords("scroll").Take("ZUM OUT",false,true)==null,"“zoom out” is only guessed while zooming");
            foreach(string s in new[]{"o k stop","SNOB","stab it","please stob","o kay king stop","weight","cold on","that's good",GlideWords.Unknown,"daub"})foreach(bool early in new[]{true,false})
                if(early || s!=GlideWords.Unknown)check(GlideSteer.Read(new GlideWords("scroll").Take(s,!early,early)??"",true,"scroll") is {Moves:false} or {Stop:true},$"could be “stop”, so it waits: {s} ({(early?"quick":"ordinary")})");
            w=new("scroll");w.Take(GlideWords.Unknown,false,true);
            check((w.Take("go",false,false) is null or "wait") && w.Take("keep going",true,false)=="keep going","after a pause one bare “go” isn't enough, “keep going” is");
            foreach(string s in new[]{"there","so","yeah, we're good.","That's okay.","look here","the river","come on","good","no","step"})
                check(new GlideWords("scroll").Take(s,false,true)==null,"ordinary words don't pause it by themselves: "+s);
            foreach(string s in new[]{"","s","staff","Dumb.","sc"})check(GlideWords.Doubtful(s),$"no real word, so by itself it may have been “stop”: “{s}”");
            foreach(string s in new[]{"no.","on","yes","that is right","left"})check(!GlideWords.Doubtful(s),"a real word: "+s);
            w=new("scroll");w.Take(GlideWords.Unknown,false,true);
            check(w.Take("the river rose above the old bridge",false,false) is {} talk && GlideSteer.Read(talk,false,"scroll")==null,"a pause for the first words of other talk is taken back");
            check(GlideWords.Halts("she never said so okay stop") && !GlideWords.Halts("where is the bus stop") && !GlideWords.Halts("please don't stop"),"over music only a clear “stop” at the end counts");
        }
        Test(async()=>{
            double before=0,after=0,back=0,on=0;
            var (_,h)=await Play("keep scrolling down until I say stop",new(1,0,99999,500),(say,h,w)=>{
                Thread.Sleep(700);before=h.Pace(500);say("he drove faster and faster down the road");Thread.Sleep(700);after=h.Pace(500);
                double p=h.Place;say("go back a little");Thread.Sleep(300);back=h.Place-p;Thread.Sleep(600);on=h.Pace(400);w.Stop!.Cancel();});
            check(Math.Abs(after/before-1)<.25,$"reading aloud changes nothing: {before:0} then {after:0}");
            check(back<-40 && on>30,$"“go back a little” goes back and then on: {back:0}, then {on:0} a second");
        });
        {
            foreach(string t in new[]{"stuff.","still","Scalp","snap","he stopped","start","dop","Shot."})check(GlideWords.CouldBeStop(t),"may have been “stop”: "+t);
            foreach(string t in new[]{"","yeah","oh","that","dark","no more","mm-hmm.","so i am here","I start to like this song"})check(!GlideWords.CouldBeStop(t),"wasn't “stop”: "+t);
            var w=new GlideWords("scroll");
            check(w.Take(GlideWords.Unknown,false,true)==GlideWords.Unknown && w.Take("that",false,false)==null && w.Take("that",true,false)==null,"a word that is no order leaves a doubtful pause as it is");
            w=new("scroll");w.Take(GlideWords.Unknown,false,true);check(w.Take("stuff",false,false)=="wait","a word like “stop” right after it makes it last");
            w=new("scroll");w.Take(GlideWords.Unknown,false,true);check(w.Take(GlideWords.Likely,false,true)=="wait","so does the second, careful reading");
        }
        Test(async()=>{
            double a=0,b=0,c=0,d=0;
            void Doubt(World w,long id)=>w.Loop!.Tell(new(GlideWords.Unknown,false,id,0));
            var (_,h)=await Play("scroll slowly while I read",new(1),(say,h,w)=>{
                Thread.Sleep(700);Doubt(w,50);Thread.Sleep(700);a=h.Pace(500);Thread.Sleep(1300);b=h.Pace(500);
                // Said again soon after it went on by itself: now it stays.
                Doubt(w,51);Thread.Sleep(2200);c=h.Pace(500);say("keep going");Thread.Sleep(700);d=h.Pace(500);w.Stop!.Cancel();});
            check(a==0 && b>20 && c==0 && d>20,$"a doubtful pause goes on by itself, the second one soon after stays, “keep going” goes on: {a:0} {b:0} {c:0} {d:0}");
        });
        Test(async()=>{
            double a=0;
            var (_,h)=await Play("scroll slowly while I read",new(1),(say,h,w)=>{Thread.Sleep(600);w.Loop!.Tell(new(GlideWords.Unknown,false,50,0));Thread.Sleep(300);w.Loop!.Tell(new("wait",false,50,0));Thread.Sleep(2000);a=h.Pace(500);w.Stop!.Cancel();});
            check(a==0,$"a pause that turned out to be meant doesn't go on: {a:0}");
        });
        Test(async()=>{
            double p1=0,p2=0,p3=0,p4=0;
            var (end,h)=await Play("drag this slider until it looks right",new(.5,0,100,30),(say,h,w)=>{
                Thread.Sleep(800);say("wait");Thread.Sleep(200);p1=h.Place;Thread.Sleep(400);p2=h.Place;say("a bit more");Thread.Sleep(600);p3=h.Place;say("back a little");Thread.Sleep(600);p4=h.Place;say("that looks right");});
            check(p1>33 && p1==p2 && Math.Abs(p3-p2-3)<=.6 && Math.Abs(p4-p3+3)<=1.1,$"slider: waits at {p2}, a bit more {p3}, back a little {p4}");
            check(end.Text.Contains("left it"),"“that looks right” ends it: "+end.Text);
        });
        Test(async()=>{
            double top=0,down=0;
            var (end,h)=await Play("slowly turn up the volume until I say stop",new(1,0,79,76),(say,h,w)=>{Thread.Sleep(1300);top=h.Place;say("too loud");Thread.Sleep(500);down=h.Place;say("stop it now");});
            check(top==79 && down is 75 or 76,$"the volume goes no further than {top}, “too loud” takes it to {down}");
        });
        Test(async()=>{var (end,h)=await Play("scroll slowly while I read",new(1,0,40),(_,_,_)=>{});check(end.Text.Contains("end of the page") && h.Place==40,"the end of the page ends it: "+end.Text);});
        foreach(var (what,act) in new(string,Action<World>)[]{("stop",w=>w.Stop!.Cancel()),("the mouse",w=>w.Nudge()),("a key",w=>w.Key=true),("another window",w=>w.Window=7),("the window is gone",w=>w.Blind=true)})
            Test(async()=>{int n=0;long from=0;var (end,h)=await Play("scroll slowly while I read",new(1),(_,h,w)=>{Thread.Sleep(600);lock(w.Gate)act(w);from=Environment.TickCount64;lock(h.Steps)n=h.Steps.Count;});
                long took=Environment.TickCount64-from;await Task.Delay(150);check(h.Steps.Count<=n+1 && n>5 && took<150,$"moving ends on {what} within {took} ms, {h.Steps.Count-n} more steps");});
        await Task.WhenAll(tests);
    }
    /// <summary>Sentences from a file: kind, sentence, what is wanted.</summary>
    internal static void Sentences(string file){
        int good=0,all=0;var each=new Dictionary<string,(int Good,int All)>();
        foreach(string line in File.ReadAllLines(file)){
            var p=line.Split('\t');if(p.Length<3)continue;
            string got=Meaning(GlideSteer.Read(p[1],true,p[0]),p[0]=="scroll"?-1:1),want=p[2].Trim();all++;
            var e=each.GetValueOrDefault(want);bool ok=got==want || want=="done" && got=="stop";if(ok)good++;each[want]=(e.Good+(ok?1:0),e.All+1);
            if(!ok)Console.WriteLine($"  {p[0]}: “{p[1]}” wanted {want}, got {got}");
        }
        Console.WriteLine($"{good} of {all} sentences: "+string.Join(", ",each.Select(e=>$"{e.Key} {e.Value.Good}/{e.Value.All}")));
    }
    static string Meaning(GlideSteer? s,int up)=>s==null?"none":s.Stop?"stop":s.Done?"done":s.Nudge!=0?(s.Relative?s.Nudge>0?"more":"back":s.Nudge*up>0?"smallup":"smalldown"):
        s.Way==2?"other":s.Way!=0?s.Way*up>0?"up":"down":s.Speed>1?"faster":s.Speed<1?"slower":s.Moves==false?"wait":s.Moves==true?"go":"none";
}
