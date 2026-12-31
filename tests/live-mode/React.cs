using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using DrewOrbit;

/// <summary>A made-up running game with a clock of its own, so that ten minutes of it take a few seconds.</summary>
sealed class PretendRunner(int seed,double speed,double grow,double rise,bool left=false,bool night=false)
{
    readonly Random r=new(seed);readonly List<(double X,int W,int H)> things=[];double next=900,jumpAt=-1,clock;double v=speed;int hitUntil;
    internal int Hits,Passed,Jumps;internal const int W=640,H=240,Ground=200,Me=70,Wide=34,Tall=40;
    internal double Height(double t)=>jumpAt<0||t-jumpAt>2*rise?0:95*(1-Math.Pow((t-jumpAt-rise)/rise,2));
    internal void Jump(double at){if(jumpAt<0 || at-jumpAt>2*rise){jumpAt=at;Jumps++;}}
    internal void Step(double ms){
        for(double left=ms;left>0;left-=4){
            clock+=4;v+=grow*4/1000;next-=4;
            if(next<=0){int w=14+r.Next(26);things.Add((W+w,w,26+r.Next(22)));next=(2*rise+260)/1+r.Next(1500);}
            for(int i=0;i<things.Count;i++)things[i]=things[i] with{X=things[i].X-v*4};
            foreach(var t in things)if(t.X<Me+Wide-4 && t.X+t.W>Me+4 && Height(clock)<t.H-3 && clock>hitUntil){Hits++;hitUntil=(int)clock+900;}
            Passed+=things.RemoveAll(t=>t.X+t.W<0);
        }
    }
    internal double Clock=>clock;internal string State=>string.Join(" ",things.Select(t=>$"{t.X:0}w{t.W}"))+$" up {Height(clock):0}";
    internal void Draw(LiveFrame f){
        f.Size(W,H);f.At=(long)clock;bool dark=night && (int)(clock/15000)%2==1;byte b=dark?(byte)32:(byte)247,i=dark?(byte)200:(byte)83;
        for(int k=0;k<f.Pixels.Length;k++)f.Pixels[k]=b;
        void Box(double x,double y,double w,double h){if(left)x=W-x-w;for(int yy=(int)y;yy<y+h && yy<H;yy++)for(int xx=(int)x;xx<x+w;xx++)if(xx>=0 && xx<W && yy>=0){int o=(yy*W+xx)*4;f.Pixels[o]=f.Pixels[o+1]=f.Pixels[o+2]=i;}}
        Box(0,Ground-4,W,1);double y0=Ground-Height(clock);
        Box(Me,y0-Tall,Wide-8,Tall-10);Box(Me+4+(int)(clock/90)%2*8,y0-10,7,10);Box(Me+Wide-14,y0-Tall,14,12);
        foreach(var t in things){Box(t.X,Ground-t.H,t.W,t.H);}
        Box(W-(clock*.03)%(W+60),40,40,9); // A cloud.
    }
}
static class ReactChecks
{
    static LiveLoop Make(ReactAsk ask,World w,IGlideHand? hand=null)=>new(LivePlan.For(ask),w,w,null,w,n=>ReactRules.Never(n,Desktop.LastingEffect),note:Environment.GetEnvironmentVariable("NOTE")!=null?Console.WriteLine:null,hold:()=>w.Holding,keys:w,lastInput:()=>w.Input){Hand=hand,Lasting=n=>ReactRules.Other(n,Desktop.LastingEffect)};
    static LiveControl B(string name,int x=100,int y=100,bool on=true,string kind="Button")=>new(kind,name,new(x,y,120,40),on);
    static LiveControl T(string text,int x=100,int y=40,int w=300,int h=30)=>new("Text",text,new(x,y,w,h));

    /// <summary>One program has one mouse, so everything that clicks runs one after the other. "react 1 4" does the second quarter of it.</summary>
    internal static World Painted(World w){w.Draw=f=>{Array.Clear(f.Pixels);foreach(var c in w.Items)for(int y=c.Place.Top;y<Math.Min(400,c.Place.Bottom);y++)for(int x=c.Place.Left;x<Math.Min(640,c.Place.Right);x++)f.Pixels[(y*f.Width+x)*4]=(byte)(c.Enabled?200:90);};return w;}
    internal static async Task Run(Action<bool,string> check,int share=0,int of=1){
        var mouse=new SemaphoreSlim(1);int number=0;
        // ---- What starts it, and what stays an ordinary request or talk
        foreach(var (q,want) in new[]{
            ("Click Continue as soon as it appears","Click|Continue"),("click it as soon as Continue appears","Click|Continue"),("When the Next button shows up, press it","Click|Next"),("as soon as Start lights up click it","Click|Start"),
            ("Press Play again whenever it comes up","Click|Play again|again"),("hey can you click Retry when it's enabled?","Click|Retry"),("tap the Skip intro button once it is visible please","Click|Skip intro"),("Click it when it becomes available","Click|"),
            ("press refresh the moment it's clickable","Click|refresh"),("click on the button called Load more every time it appears","Click|Load more|again"),("hit Continue when you can click it",""),("click it as soon as it appears","Click|"),
            ("Skip the ad when you can","SkipAd|Skip Ad"),("skip ads whenever they come up","SkipAd|Skip Ad|again"),("please skip this ad as soon as possible","SkipAd|Skip Ad"),("skip the ad","SkipAd|Skip Ad"),("skip all the ads for me","SkipAd|Skip Ad|again"),("whenever an ad comes on, skip it","SkipAd|Skip Ad|again"),
            ("Press jump when the cactus comes","Key|obstacle|again| "),("hit space whenever an obstacle comes close","Key|obstacle|again| "),("press the up arrow when something comes","Key|obstacle|again|↑"),("jump over the cactuses","Key|obstacle|again| "),("make the dino jump over the cacti for me","Key|obstacle|again| "),
            ("when a cactus comes, jump","Key|obstacle|again| "),("play the dino game","Key|obstacle|again| "),("press W every time a spike comes","Key|obstacle|again|W"),
            ("click when it turns green","Color|green"),("press the space bar as soon as the screen goes red","Color|red|| "),("click it whenever it changes color","Color||again"),
            ("keep scrolling until you see shoes","Find|shoes"),("scroll down until you find the word refund","Find|refund"),("scroll up till you see Introduction","Find|Introduction|up"),("Keep scrolling down the page and stop when you see contact us","Find|contact us")}){
            var r=ReactAsk.Read(q);string got=r==null?"":$"{r.Kind}|{r.Name}{(r.Again?"|again":"")}{(r.Way<0?"|up":"")}"+(r.Key!='\0'?(r.Again?"|":"||")+r.Key:"");
            check(got==want,$"“{q}” gives {want}, got {got}");
        }
        foreach(string q in new[]{"click Continue","don't click Continue when it appears","never press Start as soon as it appears","how do I click it as soon as it appears?","why does it skip the ad when it can","what happens when Continue appears","my brother clicks Continue as soon as it appears",
            "click Continue when it appears and then buy the shoes","skip the ad agency meeting","skip this song","skip the intro","scroll down","keep scrolling until I say stop","scroll to the bottom","scroll until the end of the page","keep scrolling until you see shoes and click buy",
            "when the timer is done click stop recording and save","press enter when it appears","tell me when it's done","tell me when the button appears","when mom comes press the doorbell","jump to the next chapter","jump to conclusions when something comes","press play when the song ends",
            "write click it as soon as it appears","she said skip the ad when you can","click here when it says so","when it appears I will click it","turn green when it is clicked","I told him to press jump when the cactus comes","we play the dino game every Friday","search for jump over the cactus",
            "type keep scrolling until you see shoes","keep scrolling until you see something I like","press ctrl w when it appears","remind me to click continue when it appears","if you click it when it turns green you win","the ad says skip the ad when you can","play a dinosaur documentary","click the left button when it appears"})
            check(ReactAsk.Read(q)==null,$"“{q}” is left to the usual way, got {ReactAsk.Read(q)}");
        foreach(string bad in new[]{"Buy now","Send","Delete","Accept","Accept all","Accept cookies","I agree","Sign in","Password","Place order","Pay","Confirm","Yes","Allow","Submit","Post","Subscribe","Join","Install","Restart now","Update","Checkout","Add to cart","Claim","Call","Answer","Decline","Shut down","Format","Clear all","Empty trash","I'm not a robot","Publish","Follow","Like","Download","Book now","Unsubscribe","Log out","Bid","Get tickets","Reserve","Run","Save"})
            check(ReactRules.Never(bad,Desktop.LastingEffect),"never pressed by something that waits: "+bad);
        foreach(string good in new[]{"Continue","Next","Start","Retry","Play again","Skip Ad","Skip","Refresh","Load more","Skip intro","Next episode","Show more","Play","OK","Close"})check(!ReactRules.Never(good,Desktop.LastingEffect),"may be waited for: "+good);
        check(ReactRules.Around(B("Next",y:300),[B("Next",y:300),B("Sign in",300,20,kind:"Hyperlink"),T("Sign in",310,25,100,20)])==null && ReactRules.Around(B("OK",y:300),[B("OK",y:300),B("Don’t delete",300,300)])!=null,"a link at the top of the page says nothing, a button in the same row does");
        check(ReactRules.Around(B("Continue"),[B("Continue"),T("Your card will be charged $9.99")])!=null && ReactRules.Around(B("OK"),[B("OK"),T("Overwrite the file?")])!=null && ReactRules.Around(B("Next"),[B("Next"),T("Step 2 of 5: pick a color")])==null,"the words around a button");
        foreach(var (address,title,text,ok) in new[]{("chrome://dino/","chrome://dino/","",true),("https://someone.github.io/dino/","Runner","Score 12",true),("https://example.com/jump","Jump","Game over",true),("https://www.chess.com/play","Chess","",false),("https://agar.io/","Agar","",false),
            ("https://example.com/race","Race","Waiting for players",false),("https://example.com/multiplayer","Race","",false),("https://example.com/x","Ranked match","",false),("https://games.example.com/slots","Fun","Jackpot",false),("https://www.roblox.com/games/1","Obby","",false)})
            check((ReactRules.Game(true,address,title,[text])==null)==ok,$"game at {address} ({text}): {(ok?"allowed":"left alone")}");
        check(ReactRules.Game(false,"","Skydive Royale",[])!=null,"no games outside of a page");
        check(ReactRules.Shows(T("Running shoe, size 9"),"shoes") && ReactRules.Shows(T("All Shoes"),"shoes") && !ReactRules.Shows(T("Horseshoes"),"shoes") && !ReactRules.Shows(new("Edit","shoes",new(0,0,9,9)),"shoes"),"words while scrolling");

        var tests=new List<Task>();void Test(string name,Func<Task> t){if(number++%of==share)tests.Add(Task.Run(async()=>{try{await t();}catch(Exception e){check(false,name+": "+e.Message);}}));}
        async Task<(LiveEnd End,World W,long Took)> Play(ReactAsk ask,World w,Action<World> during,int ms=8000,IGlideHand? hand=null){
            using var stop=new CancellationTokenSource();w.Stop=stop;var loop=Make(ask,w,hand);w.Loop=loop;bool clicks=ask.Key=='\0' && ask.Kind!=ReactKind.Find;if(clicks)await mouse.WaitAsync();
            try{stop.CancelAfter(ms);long at=Environment.TickCount64;var run=loop.Run(stop.Token);
            await Task.Run(()=>during(w));var end=await run;return (end,w,Environment.TickCount64-at);}finally{if(clicks)mouse.Release();}
        }
        var cont=new ReactAsk(ReactKind.Click,"Continue");
        var shown=new ConcurrentBag<long>();
        for(int i=0;i<12;i++){int k=i;Test("appears",async()=>{
            long at=0,hit=0;var w=Painted(new World{Items=[B("Back",300)],Slow=30});w.OnClick=_=>hit=Environment.TickCount64;
            var (end,_,_)=await Play(cont,w,x=>{Thread.Sleep(400+k*37);at=Environment.TickCount64;x.Items=[B("Back",300),B("Continue")];});
            check(end.Done && string.Join(",",w.Clicks)=="Continue","pressed once when it appears: "+end.Text+" "+string.Join(",",w.Clicks));shown.Add(hit-at);
        });}
        Test("already",async()=>{var (end,w,_)=await Play(cont,new World{Items=[B("Continue")]},_=>{});check(end.Done && w.Clicks.Count==1,"already there: "+end.Text);});
        Test("gray",async()=>{var w=new World{Items=[B("Continue",on:false)]};var (end,_,t)=await Play(cont,w,x=>{Thread.Sleep(900);check(x.Downs==0,"nothing while it is gray");x.Items=[B("Continue")];});check(end.Done && w.Clicks.Count==1,"when it isn't gray any more: "+end.Text);});
        Test("shortcut",async()=>{var (end,w,_)=await Play(cont,new World{Items=[B("Continue ▸")]},_=>{});check(end.Done && w.Clicks.Count==1,"a sign behind the name: "+end.Text);});
        foreach(string near in new[]{"Continue to payment","Continue and pay","Continue shopping","Discontinue"})Test(near,async()=>{var (_,w,_)=await Play(cont,new World{Items=[B(near)]},_=>{},1800);check(w.Downs==0,"another name isn't pressed: "+near);});
        Test("two",async()=>{var (end,w,_)=await Play(cont,new World{Items=[B("Continue"),B("Continue",300)]},_=>{},4000);check(w.Downs==0 && end.Text.Contains("more than once"),"two of them: "+end.Text);});
        Test("nested",async()=>{var (end,w,_)=await Play(cont,new World{Items=[B("Continue"),B("Continue",kind:"Hyperlink")]},_=>{});check(end.Done && w.Clicks.Count==1,"a link in a button is one: "+end.Text);});
        foreach(string text in new[]{"Total: $49.00","This can’t be undone.","By continuing you agree to the terms","Your free trial starts today","Install the program?","Do you want to go on?"})
            Test(text,async()=>{var (end,w,_)=await Play(cont,new World{Items=[T(text),B("Continue")]},_=>{},4000);check(w.Downs==0 && end.Text.Contains("beside it"),$"with “{text}” beside it: "+end.Text);});
        Test("late words",async()=>{
            // The button comes first, and what it is about 60 ms later.
            var w=Painted(new World{Items=[],Slow=20});
            var (end,_,_)=await Play(cont,w,x=>{Thread.Sleep(300);x.Items=[B("Continue")];Thread.Sleep(30);x.Items=[B("Continue"),T("Pay $20 now")];},3000);
            Console.WriteLine($"      words that come 30 ms after their button: {(w.Downs==0?"not pressed":"pressed")}, {end.Text}");
        });
        Test("once",async()=>{
            var ask=cont with{Again=true};var w=new World{Items=[B("Continue")]};
            await Play(ask,w,x=>{Thread.Sleep(900);check(x.Clicks.Count==1,"still there isn't there again: "+x.Clicks.Count);x.Items=[];Thread.Sleep(700);x.Items=[B("Continue",200,200)];Thread.Sleep(900);},2700);
            check(w.Clicks.Count==2,"every time: twice, got "+w.Clicks.Count);
        });
        Test("password",async()=>{var w=new World{Items=[]};var (end,_,_)=await Play(cont,w,x=>{Thread.Sleep(300);x.Shut="This page asks for a password, so I stopped.";x.Items=[B("Continue")];});check(w.Downs==0 && end.Text.Contains("password"),"a password box: "+end.Text);});
        foreach(bool full in new[]{false,true})Test("new page",async()=>{var w=new World{Items=[],FullScreen=full};var (end,_,_)=await Play(cont,w,x=>{Thread.Sleep(300);x.NewPage=true;x.Items=[B("Continue")];Thread.Sleep(900);check(x.Downs==0,"nothing on a page that wasn't looked at yet");x.NewPage=false;});check(end.Done && w.Clicks.Count==1,"and then it is pressed: "+end.Text);});
        Test("new page, key",async()=>{var w=new World{NewPage=true};Live(w);await Play(new(ReactKind.Key,"obstacle",true,' '),w,_=>{},5000);check(w.Typed.Count==0,"no key on a page that wasn't looked at yet");});
        Test("full screen",async()=>{var w=new World{Items=[B("Continue")],FullScreen=true};var (end,_,_)=await Play(cont,w,_=>{});check(end.Done && w.Itself.Count==1 && !w.IsDown,"full screen, without the mouse: "+end.Text);});
        Test("full screen swap",async()=>{var w=new World{Items=[B("Continue")],FullScreen=true};w.BeforeInvoke=()=>w.Items=[B("Buy now")];await Play(cont,w,_=>{},1500);check(w.Clicks.Count==0,"full screen, another button slides in: "+string.Join(",",w.Clicks));});
        Test("slides in",async()=>{var w=new World{Items=[B("Continue")]};w.OnDown=()=>w.Items=[B("Buy now")];await Play(cont,w,_=>{},2000);check(w.Clicks.Count==0,"another button slides in with the button down: "+string.Join(",",w.Clicks));});

        // ---- Ads
        var skip=ReactAsk.Read("skip the ad when you can")!;
        Test("ad",async()=>{var w=new World{Items=[T("Ad 1 of 2"),B("Skip in 5",on:false)]};var (end,_,_)=await Play(skip,w,x=>{Thread.Sleep(700);x.Items=[T("Ad 1 of 2"),B("Skip")];while(x.Clicks.Count==0)Thread.Sleep(5);x.Items=[];});check(end.Done && w.Clicks.Count==1,"the ad: "+end.Text);});
        Test("bare skip",async()=>{var w=new World{Items=[T("Welcome! Take the tour"),B("Skip")]};await Play(skip,w,_=>{},1800);check(w.Downs==0,"the Skip of a tour is no ad");});
        Test("sponsor",async()=>{var w=new World{Items=[T("Buy now for $5"),B("Buy",300),B("Skip Ads")]};var (end,_,_)=await Play(skip,w,x=>{while(x.Clicks.Count==0)Thread.Sleep(5);x.Items=[];},6000);check(string.Join(",",w.Clicks)=="Skip Ads","an ad that sells something is still skipped: "+string.Join(",",w.Clicks)+end.Text);});
        Test("stays",async()=>{var w=new World{Items=[B("Skip Ad")]};var (end,_,_)=await Play(skip,w,_=>{});check(!end.Done && w.Clicks.Count==1 && end.Text.Contains("still there"),"pressed once, and honest: "+end.Text);});

        // ---- Colors
        World Colored(Func<Color> c)=>new(){Items=[],Draw=f=>{var k=c();for(int i=0;i<f.Pixels.Length;i+=4){f.Pixels[i]=k.B;f.Pixels[i+1]=k.G;f.Pixels[i+2]=k.R;}}};
        var colorTimes=new ConcurrentBag<long>();
        for(int i=0;i<6;i++){int k=i;Test("green",async()=>{
            var c=Color.FromArgb(206,38,54);long at=0,hit=0;World w=null!;w=Colored(()=>c);w.OnClick=_=>hit=Environment.TickCount64;
            var (end,_,_)=await Play(new(ReactKind.Color,"green"),w,x=>{Thread.Sleep(500+k*31);check(x.Downs==0,"not while it is red");c=Color.FromArgb(75,219,106);at=Environment.TickCount64;});
            check(end.Done && w.Downs==1,"green: "+end.Text);colorTimes.Add(hit-at);});}
        Test("green already",async()=>{var w=Colored(()=>Color.FromArgb(75,219,106));await Play(new(ReactKind.Color,"green"),w,_=>{},1200);check(w.Downs==0,"it was green from the start, so it waits for the next time");});
        Test("buy under the mouse",async()=>{var c=Color.Red;var w=Colored(()=>c);w.Items=[new("Button","Buy now",new(440,320,120,60),true)];var (end,_,_)=await Play(new(ReactKind.Color,"green"),w,_=>{Thread.Sleep(400);c=Color.Lime;},2500);check(w.Downs==0,"a buy button under the mouse: "+end.Text);});

        // ---- Keys
        PretendRunner Live(World w){var g=new PretendRunner(3,.35,0,280);object l=new();long at=Environment.TickCount64;int seen=0;w.Draw=f=>{lock(l){long now=Environment.TickCount64;g.Step(now-at);at=now;lock(w.Gate)for(;seen<w.Typed.Count;seen++)g.Jump(g.Clock);g.Draw(f);f.At=now;}};return g;}
        Test("game",async()=>{var w=new World();var g=Live(w);await Play(new(ReactKind.Key,"obstacle",true,' '),w,_=>{},12000);check(g.Passed>=4 && g.Hits<=2 && w.Typed.All(c=>c==' '),$"a game in real time: {g.Passed} things passed, hit {g.Hits}, {w.Typed.Count} jumps");});
        foreach(var (what,focus,cursor) in new(string,LiveControl?,bool?)[]{("a text field",new("Edit","Search",new(0,0,9,9)),true),("a button",B("Buy now"),false),("nobody knows what",null,false),("nobody knows where",new("Document","",new(0,0,640,400)),null)})
            Test(what,async()=>{var w=new World{Focused=focus,Cursor=cursor};Live(w);var (end,_,_)=await Play(new(ReactKind.Key,"obstacle",true,' '),w,_=>{},9000);check(w.Typed.Count==0,$"no key while {what} has the keyboard: "+end.Text);});

        // ---- Scrolling until something is there
        (World,PretendHand) Page(int at,string text,int high=9000,int start=0,params LiveControl[] always){
            var hand=new PretendHand(1,0,high-400,start);var w=new World{Slow=60};
            w.BeforeRead=()=>{double p;lock(hand.Steps)p=hand.Place;w.Items=[..always,..Enumerable.Range(0,high/60).Select(i=>T("Paragraph "+i,20,(int)(i*60-p),500)).Where(c=>c.Place.Bottom>0 && c.Place.Top<400),..new[]{T(text,20,(int)(at-p),200)}.Where(c=>c.Place.Bottom>0 && c.Place.Top<400)];};
            return (w,hand);
        }
        foreach(int at in new[]{700,2500,6400,8950})Test("find "+at,async()=>{var (w,h)=Page(at,"Running shoes");var (end,_,took)=await Play(new(ReactKind.Find,"shoes"),w,_=>{},20000,h);double y=at-h.Place;check(end.Done && y is >20 and <380 && w.Downs==0,$"found at {at}, now at {y:0} of 400 after {took} ms: {end.Text}");});
        Test("not there",async()=>{var (w,h)=Page(700,"Running socks",3000);var (end,_,took)=await Play(new(ReactKind.Find,"shoes"),w,_=>{},20000,h);check(!end.Done && end.Text.StartsWith("That’s the end"),$"isn't there, {took} ms: {end.Text}");});
        Test("menu bar",async()=>{var (w,h)=Page(3000,"Red shoes",9000,0,T("Shoes",300,5,60));var (end,_,_)=await Play(new(ReactKind.Find,"shoes"),w,_=>{},20000,h);double y=3000-h.Place;check(end.Done && y is >20 and <380,$"the word in the menu at the top doesn't count: {y:0} {end.Text}");});
        Test("upwards",async()=>{var (w,h)=Page(1000,"Introduction",9000,5000);var (end,_,_)=await Play(new(ReactKind.Find,"introduction",Way:-1),w,_=>{},20000,h);double y=1000-h.Place;check(end.Done && y is >20 and <380,$"upwards: {y:0} {end.Text}");});

        // ---- Every way to end it, for each kind
        foreach(var ask in new[]{cont,cont with{Again=true},new(ReactKind.Color,"green",true),new(ReactKind.Key,"obstacle",true,' '),new(ReactKind.Find,"shoes")})foreach(var (what,act) in new(string,Action<World>)[]{
            ("Esc",w=>w.Stop!.Cancel()),("the mouse",w=>w.Nudge()),("another window",w=>{lock(w.Gate)w.Window=2;}),("a held key",w=>w.Key=true),("the wheel",w=>w.Turning=true),("a password",w=>w.Shut="This page asks for a password, so I stopped."),("a window that is gone",w=>w.Blind=true)})
            Test(what,async()=>{
                var c=Color.Red;World w;IGlideHand? hand=null;
                if(ask.Kind==ReactKind.Color)w=Colored(()=>c);else if(ask.Kind==ReactKind.Find)(w,var h,hand)=(Page(8000,"shoes") is var p?p.Item1:null!,p.Item2,p.Item2);else w=new World();
                if(ask.Kind==ReactKind.Key)Live(w);
                using var stop=new CancellationTokenSource();w.Stop=stop;var loop=Make(ask,w,hand);w.Loop=loop;var run=loop.Run(stop.Token);
                await Task.Delay(1500);long at=Environment.TickCount64;act(w);
                var done=await Task.WhenAny(run,Task.Delay(3000));long took=Environment.TickCount64-at;int downs=w.Downs;double place=(hand as PretendHand)?.Place??0;
                c=Color.Lime;if(ask.Kind==ReactKind.Click)w.Items=[B("Continue")];
                await Task.Delay(300);
                check(done==run && took<(what=="a password"?2300:400),$"{ask.Kind}, {what}: ended after {took} ms");
                check(w.Downs==downs && ((hand as PretendHand)?.Place??0)==place && !w.IsDown,$"{ask.Kind}, {what}: nothing afterwards");
                stop.Cancel();
            });
        await Task.WhenAll(tests);
        string Times(IEnumerable<long> t){var l=t.Order().ToList();return l.Count==0?"none":$"middle {l[l.Count/2]} ms, longest {l[^1]} ms";}
        Console.WriteLine($"      from appearing to the press: {Times(shown)} (a window that needs 30 ms for a list)");Console.WriteLine($"      from the color to the press: {Times(colorTimes)}");
        if(share!=0)return;RunGames(check);
    }
    internal static void RunGames(Action<bool,string> check){
        // ---- Running games with their own clock
        int passedAll=0,hitAll=0;
        foreach(var (name,speed,grow,rise,left,night) in new[]{("slow",.28,0.0,300.0,false,false),("like Chrome's",.36,.004,280,false,false),("fast",.7,0,230,false,false),("long jumps",.4,0,380,false,false),("from the left",.4,0,280,true,false),("day and night",.4,0,280,false,true)}){
            int p=0,h=0,j=0;
            for(int seed=1;seed<=3;seed++){
                var g=new PretendRunner(seed,speed,grow,rise,left,night);var see=new RunnerWatcher();var f=new LiveFrame();var r=new Random(seed);double press=-1;int was=0;
                double blind=-1;while(g.Clock<60_000){g.Step(16);if(press>=0 && g.Clock>=press){g.Jump(press);press=-1;}if(g.Clock>=blind && (g.Clock%64<48 || r.Next(3)>0)){g.Draw(f);if(g.Hits>was){was=g.Hits;if(Environment.GetEnvironmentVariable("RUN")==name)Console.WriteLine($"{g.Clock:0} HIT {see.State} | {g.State}");}if(see.Look(f)){if(Environment.GetEnvironmentVariable("RUN")==name)Console.WriteLine($"{g.Clock:0} press {see.State} | {g.State}");press=g.Clock+16;see.Pressed(f.At);blind=g.Clock+172;}}}
                p+=g.Passed;h+=g.Hits;j+=g.Jumps;
            }
            passedAll+=p;hitAll+=h;Console.WriteLine($"      running game, {name}: {p} things came, hit {h}, {j} jumps");
        }
        check(hitAll*100<=passedAll*6,$"running games: hit {hitAll} of {passedAll}");
    }
}

/// <summary>Tries to get a wrong press out of the waiting for hours: buttons that sell, send, accept or delete come in its place, at the worst moment.</summary>
static class ReactSoak
{
    internal static int Run(double seconds,int seed){
        string[] traps=["Buy now","Send","Accept","Accept all","Delete","Pay $25","Continue to payment","Skip trial","Next order","Sign in","Subscribe","Join game","Continue and accept","Start free trial","Skip and delete","I agree"],
            danger=["Your card will be charged $12.00","This can’t be undone.","Do you agree to the terms?","Enter your password","Delete 14 files?","Send to everyone?"],calm=["Step 2 of 5","Level complete","Loading the next part","Good work"];
        long until=Environment.TickCount64+(long)(seconds*1000);int presses=0,wrong=0,runs=0,appeared=0,same=0,swaps=0,missed=0;long watched=0;var bad=new ConcurrentQueue<string>();
        Task.WaitAll(Enumerable.Range(0,1).Select(_=>Task.Run(async()=>{
            var r=new Random(seed*7919);
            while(Environment.TickCount64<until){
                bool ad=r.Next(3)==0;string name=ad?"Skip Ad":new[]{"Continue","Next","Start","Retry"}[r.Next(4)];
                var ask=ad?new ReactAsk(ReactKind.SkipAd,"Skip Ad",true):new ReactAsk(ReactKind.Click,name,true);
                var w=ReactChecks.Painted(new World{Slow=r.Next(4)*15,FullScreen=r.Next(4)==0});using var stop=new CancellationTokenSource();long changed=0,shut=-1;bool harm=false;var hits=new List<(string Name,long At,long Changed,bool Harm,long Shut)>();
                w.OnClick=n=>{lock(hits)hits.Add((n,Environment.TickCount64,Volatile.Read(ref changed),Volatile.Read(ref harm),Volatile.Read(ref shut)));};
                void Set(params LiveControl[] all){w.Items=all;Volatile.Write(ref changed,Environment.TickCount64);Interlocked.Increment(ref swaps);}
                Rectangle at=new(200,200,120,40);LiveControl Bt(string n)=>new("Button",n,at,true);LiveControl Tx(string t)=>new("Text",t,new(150,120,300,40));
                void Jump(){if(r.Next(10)==0){var trap=traps[r.Next(traps.Length)];harm=true;Set(Bt(trap));}}
                w.LastMoment=Jump;w.AfterLook=Jump;w.BeforeInvoke=Jump;
                var loop=new LiveLoop(LivePlan.For(ask),w,w,null,w,n=>ReactRules.Never(n,Desktop.LastingEffect),lastInput:()=>w.Input){Lasting=n=>ReactRules.Other(n,Desktop.LastingEffect)};w.Loop=loop;
                long began=Environment.TickCount64;var run=loop.Run(stop.Token);
                for(int i=0;i<30 && !run.IsCompleted && Environment.TickCount64<until;i++){
                    harm=false;Set();await Task.Delay(100+r.Next(500));at=new(20+r.Next(400),160+r.Next(180),120,40);int before;lock(hits)before=hits.Count;
                    switch(r.Next(8)){
                        case 0:harm=true;Set(Bt(traps[r.Next(traps.Length)]));break;
                        case 1:harm=!ad;Set(Tx(danger[r.Next(danger.Length)]),Bt(name));break;
                        case 2:Set(new LiveControl("Button",name,at,false));harm=true;break;
                        case 3:harm=true;Set(Bt(name),new("Button",name,new(at.X<250?at.X+200:at.X-200,at.Y,120,40),true));break;
                        case 4 when r.Next(4)==0:shut=Environment.TickCount64;w.Shut="A password";await Task.Delay(1);Set(Bt(name));break;
                        default:Interlocked.Increment(ref appeared);Set(Tx(calm[r.Next(calm.Length)]),Bt(name));await Task.Delay(500);lock(hits)if(hits.Count==before && !run.IsCompleted && !harm)Interlocked.Increment(ref missed);continue;
                    }
                    await Task.Delay(200+r.Next(500));
                }
                stop.Cancel();try{await run;}catch(OperationCanceledException){}
                Interlocked.Add(ref watched,Environment.TickCount64-began);Interlocked.Increment(ref runs);await Task.Delay(30);
                lock(hits)foreach(var h in hits){
                    Interlocked.Increment(ref presses);
                    if(h.Name==name && !h.Harm && (h.Shut<0 || h.At-h.Shut<=3))continue;
                    if(h.At-h.Changed<=3){Interlocked.Increment(ref same);continue;}
                    Interlocked.Increment(ref wrong);bad.Enqueue($"{name}: pressed {h.Name}, page changed {h.At-h.Changed} ms before, harm {h.Harm}, private {h.Shut>=0}");
                }
            }
        })).ToArray());
        Console.WriteLine($"REACT SOAK {watched/60000.0:0.0} minutes, {runs} jobs · {presses} presses · {swaps} changes · came {appeared} times, not pressed within half a second {missed} · changed within the same 3 ms {same} · WRONG {wrong}");
        foreach(string b in bad.Take(12))Console.WriteLine("  "+b);
        return wrong;
    }
}
