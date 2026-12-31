using DrewOrbit;

static void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}

Check(OrbRest.Moving(1,false,false,false) && OrbRest.Moving(2,false,false,false) && OrbRest.Moving(3,false,false,false),"moves while listening, working and speaking");
Check(!OrbRest.Moving(0,false,false,false) && !OrbRest.Moving(4,false,false,false),"rests when idle and while a review waits");
Check(!OrbRest.Moving(1,false,false,true),"rests in standby");
Check(OrbRest.Moving(0,true,false,false) && OrbRest.Moving(1,true,false,true),"moves while dragged");
Check(OrbRest.Moving(0,false,true,false),"a design preview keeps moving");

foreach(int hz in new[]{24,60,144}){
    var rest=new OrbRest();
    float dt=1f/hz,before=rest.Drive,step=0;
    int frames=0;
    while(!rest.Advance(dt,false,[0,0])){
        step=Math.Max(step,before-rest.Drive);
        Quiet(rest.Drive<=before,"slowing never speeds up");
        before=rest.Drive;
        if(++frames>hz*5)throw new Exception("never rests");
    }
    double seconds=frames/(double)hz;
    Check(seconds is >1.5 and <3 && step<.1f && before<.011f,$"{hz} Hz coasts to a stop in {seconds:F1} s without a jump");
    Check(rest.Drive==0,$"{hz} Hz stops completely");
    rest.Advance(dt,true,[0]);
    float first=rest.Drive;
    for(int i=0;i<hz;i++)Quiet(!rest.Advance(dt,true,[0]),"never rests while moving");
    Check(first is >0 and <.3f && rest.Drive>.99f,$"{hz} Hz starts smoothly");
}
var glowing=new OrbRest();
for(int i=0;i<600;i++)Quiet(!glowing.Advance(1/60f,false,[0,.2f]),"waits for a fading part");
Check(glowing.Advance(1/60f,false,[0,.001f]),"rests only when every part has faded");
Check(!new OrbRest().Advance(10,false,[float.NaN]),"an invalid value never counts as settled");

// The gate, on a pretend window thread.
var queue=new Queue<Action>();
int joined=0,left=0;
var gate=new RenderGate(queue.Enqueue,()=>joined++,()=>left++);
void Pump(){while(queue.TryDequeue(out var next))next();}
gate.Wake();Pump();
Check(!gate.Running && joined==0,"a hidden orb stays off");
gate.Show(true);
Check(gate.Running && joined==1,"showing starts drawing");
gate.Show(true);gate.Wake();
Check(joined==1 && queue.Count==0,"never subscribes twice, and a running orb posts nothing");
gate.Begin();gate.Rest();
Check(!gate.Running && left==1,"rests when nothing changed");
gate.Wake();gate.Wake();gate.Wake();
Check(queue.Count==1,"many changes post once");
Pump();
Check(gate.Running && joined==2,"a change wakes it");
gate.Begin();gate.Wake();gate.Rest();
Check(gate.Running && joined==3 && left==2,"a change during the last picture draws again");
gate.Begin();gate.Rest();gate.Wake();gate.Show(false);Pump();
Check(!gate.Running && joined==left,"a change posted before hiding does not draw while hidden");
gate.Show(true);gate.Begin();gate.Rest();gate.Wake();Pump();
Check(gate.Running,"works again after being shown");
gate.Fail();gate.Wake();Pump();gate.Show(false);gate.Show(true);
Check(!gate.Running && joined==left,"a failed renderer stays off");
gate.Retry();
Check(gate.Running && !gate.Failed && joined==left+1,"another orb gets a new chance after a failed one");
gate.Retry();
Check(gate.Running && joined==left+1,"and only then");
gate.Away(true);gate.Wake();Pump();
Check(!gate.Running,"nothing is drawn while nobody can see it");
gate.Away(false);
Check(gate.Running && joined==left+1,"and it goes on when it is seen again");

// An even pace on every display. The refresh times shake a little, as they do in Windows.
foreach(var (hertz,every,slow) in new[]{(60,1,2),(75,1,2),(100,1,3),(120,2,4),(144,2,4),(165,2,5),(240,4,8)}){
    foreach(var (pause,want) in new[]{(1/60d,every),(1/30d,slow)}){
        var pace=new OrbPace();var shake=new Random(hertz);var steps=new Dictionary<int,int>();int since=0;double at=10;
        for(int i=0;i<2000;i++){
            at+=1d/hertz;since++;
            double now=at+(shake.NextDouble()-.5)*.0004;
            Quiet(pace.Next(now) && !pace.Next(now),"the same refresh counts once");
            if(!pace.Due(pause))continue;
            pace.Draw();if(i>200)steps[since]=steps.GetValueOrDefault(since)+1;since=0;
        }
        Check(steps.Count==1 && steps.ContainsKey(want),$"{hertz} Hz: a picture every {want} refreshes, always ({string.Join(", ",steps)})");
    }
}
{
    // The window moves from a fast display to a slow one and back.
    var pace=new OrbPace();double at=0;
    foreach(int hertz in new[]{144,60,144}){for(int i=0;i<60;i++)pace.Next(at+=1d/hertz);Check(Math.Abs(pace.Refresh-1d/hertz)<.0005,$"follows the display to {hertz} Hz");}
}
{
    OrbSight.Seen Is(bool shown,int state,bool fills=false,bool same=false)=>new(shown,state,fills,same);
    Check(!OrbSight.Hidden(Is(true,5)) && !OrbSight.Busy(Is(true,5)),"an ordinary desktop: seen");
    Check(OrbSight.Hidden(Is(false,5)) && OrbSight.Hidden(Is(true,1)),"minimized, put away or a locked computer: hidden");
    Check(OrbSight.Hidden(Is(true,3,true,true)) && !OrbSight.Hidden(Is(true,3,true,false)),"a game that owns this display hides it, one on another display doesn't");
    Check(OrbSight.Busy(Is(true,3,true,false)) && OrbSight.Busy(Is(true,2,true,true)),"a resting eye stays still during a full-screen game");
    Check(!OrbSight.Hidden(Is(true,2,true,true)) && !OrbSight.Busy(Is(true,2,false,true)),"talking to it over a film still moves, and presentation mode alone changes nothing");
}

// The clocks of the window at rest.
Check(RestPace.Dock(3,true,0)==60 && RestPace.Dock(3,true,1999)==60 && RestPace.Dock(3,true,2000)==250,"with several displays the small bar follows the mouse at once, and looks four times a second while the mouse rests");
Check(RestPace.Dock(1,true,0)==1000 && RestPace.Dock(3,false,0)==1000,"with one display, or as a window, nothing has to follow the mouse");
Check(RestPace.Clock(true,false)==240 && RestPace.Clock(false,true)==240 && RestPace.Clock(false,false)==1000,"quick while something goes on or words stand under the bar, slow otherwise");
Check(RestPace.Eye(false,0)==80 && RestPace.Eye(false,5000)==200 && RestPace.Eye(true,0)==1000,"the eye sees a moving mouse at once and looks around less while it rests or can't be seen");

// Sound levels come from another thread. The last one must always be drawn.
for(int round=0;round<3000;round++){
    var posts=new System.Collections.Concurrent.ConcurrentQueue<Action>();
    var shared=new RenderGate(posts.Enqueue,()=>{},()=>{});
    int value=0,drawn=0;
    shared.Show(true);
    var writer=Task.Run(()=>{Volatile.Write(ref value,1);shared.Wake();});
    void Draw(){if(!shared.Running)return;shared.Begin();drawn=Volatile.Read(ref value);shared.Rest();}
    while(!writer.IsCompleted){Draw();while(posts.TryDequeue(out var next))next();}
    for(int i=0;i<4;i++){while(posts.TryDequeue(out var next))next();Draw();}
    if(drawn!=1 || shared.Running)throw new Exception("lost change in round "+round);
}
Console.WriteLine("PASS no change from another thread is lost in 3000 rounds");

// The eye looks at the mouse and blinks, and draws nothing in between.
{
    Quiet(Glance.Toward(0,0,238,153)==(0,0) && Glance.Toward(5,5,0,0)==(0,0),"straight ahead");
    var far=Glance.Toward(4000,-3000,238,153);
    Quiet(far.X>0 && far.Y>0 && MathF.Abs(MathF.Sqrt(far.X*far.X+far.Y*far.Y)-1)<.01f,"never looks further than the edge, and up is up");
    var eye=new Glance(()=>.5);double now=0;int drawn=0,blinks=0;bool shut=false;
    (float,float) to=(.5f,-.2f);bool running=false;
    for(int tick=0;tick<60*60;tick++){ // One minute at 60 pictures a second.
        now=tick/60.0;
        if(!running && tick%5==0 && eye.Due(now,to))running=true;
        if(!running)continue;
        drawn++;running=!eye.Step(now,1/60f,to);
        if(!running)Quiet(eye.Blink==0,"never rests with the eye half closed");
        if(eye.Blink>.9 && !shut){shut=true;blinks++;}
        if(eye.Blink<.1)shut=false;
    }
    Quiet(MathF.Abs(eye.X-.5f)<.01f && MathF.Abs(eye.Y+.2f)<.01f,"looks where the mouse is");
    Quiet(blinks is >=8 and <=11,"blinks "+blinks+" times a minute");
    Quiet(drawn<60*60*.15,"draws "+drawn+" of 3600 pictures while the mouse is still");
    var calm=new Glance(()=>.5);calm.Due(0,(0,0));Quiet(!calm.Due(1,(.02f,0)) && calm.Due(1,(.2f,0)),"only a move that shows is worth a picture");
    Console.WriteLine($"PASS the eye blinks {blinks} times a minute and draws {drawn} of 3600 pictures while the mouse rests");
}

static void Quiet(bool ok,string name){if(!ok)throw new Exception(name);}
