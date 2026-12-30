using System.Diagnostics;
using DrewOrbit;

// Stand-in readings only. No window, no model.
int passed=0,failed=0;
void Is(string what,bool ok){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}

// Which places are known.
foreach(var (process,title,address,known) in new[]{
    ("excel","Book1","",true),("OBS64","OBS","",true),("notepad","Untitled","",true),("applicationframehost","Settings","",true),
    ("applicationframehost","Some store app","",false),("acmecad","Acme","",false),("","","",false),
    ("chrome","Inbox","https://mail.google.com/mail/u/0/",true),("firefox","Video","https://www.youtube.com/watch?v=1",true),
    ("chrome","Shop","https://shop.example/",false),("msedge","No address","",false),("chrome","YouTube","https://youtube.com.evil.example/",false),
    ("acmecad","x","https://www.youtube.com/",false)})
    Is($"{process} {address} known={known}",Familiar.Knows(process,title,address)==known);

// One reading against another.
var go=new Spot("Button","Export",100,200,80,30);
var other=new Spot("Button","Import",200,200,80,30);
Is("same",LookTwice.Compare(go,1,[other,go])==Sight.Same);
Is("half a pixel is the same place",LookTwice.Compare(go,1,[go with{X=100.5}])==Sight.Same);
Is("moved",LookTwice.Compare(go,1,[go with{Y=260}])==Sight.Moved);
Is("resized",LookTwice.Compare(go,1,[go with{Width=160}])==Sight.Moved);
Is("renamed",LookTwice.Compare(go,1,[go with{Name="Export all"}])==Sight.Gone);
Is("another kind",LookTwice.Compare(go,1,[go with{Kind="Hyperlink"}])==Sight.Gone);
Is("vanished",LookTwice.Compare(go,1,[other])==Sight.Gone);
Is("a second one with the name",LookTwice.Compare(go,1,[go,go with{X=400}])==Sight.Another);
Is("the same one listed twice",LookTwice.Compare(go,1,[go,go])==Sight.Same);
Is("a pair that was there before",LookTwice.Compare(go,2,[go,go with{X=400}])==Sight.Same);
Is("a third beside a pair",LookTwice.Compare(go,2,[go,go with{X=400},go with{X=600}])==Sight.Another);

// A whole step. Each plan is a number, each reading comes from the list.
async Task<(int Plan,string? Stop,int Looks,int Plans)> Step(bool familiar,bool chosen,string act,string value,CancellationToken token,params Sight[] readings)
{
    int looks=0,plans=1;
    var r=await LookTwice.Check<int>(1,_=>Task.FromResult(LookTwice.Needed(chosen,act,value,()=>familiar)?(Sight?)readings[looks++]:null),()=>Task.FromResult(++plans),token);
    return (r.Plan,r.Stop,looks,plans);
}
Is("same goes on",await Step(false,true,"click","3",default,Sight.Same) is (1,null,1,1));
Is("unfinished look goes on to the checks of today",await Step(false,true,"click","3",default,Sight.Unsure) is (1,null,1,1));
foreach(var change in new[]{Sight.Moved,Sight.Another,Sight.Gone}){
    Is(change+" plans again once",await Step(false,true,"click","3",default,change,Sight.Same) is (2,null,2,2));
    Is(change+" on every reading stops",await Step(false,true,"click","3",default,change,change,change) is {Stop:not null,Looks:2,Plans:2});
}
Is("familiar place is not read twice",await Step(true,true,"click","3",default) is (1,null,0,1));
Is("not the model's choice",await Step(false,false,"click","3",default) is (1,null,0,1));
Is("typing",await Step(false,true,"type","hello",default) is (1,null,0,1));
Is("scrolling",await Step(false,true,"scroll","down",default) is (1,null,0,1));
Is("a bare point always asks already",await Step(false,true,"click","",default) is (1,null,0,1));
bool asked=false;
LookTwice.Needed(true,"scroll","down",()=>asked=true);
Is("the place is not even checked for other steps",!asked);

// The new plan can be to stop or to scroll. It then needs no look.
int round=0;
var changed=await LookTwice.Check<string>("click",p=>Task.FromResult(p=="click"?(Sight?)Sight.Gone:null),()=>{round++;return Task.FromResult("done");},default);
Is("a new plan without a press",changed is ("done",null) && round==1);

// Cancelling.
async Task<bool> Cancelled(Func<Task> run){try{await run();return false;}catch(OperationCanceledException){return true;}}
using(var stop=new CancellationTokenSource()){
    int plans=0;
    Is("cancelled during the look",await Cancelled(()=>LookTwice.Check<int>(1,_=>{stop.Cancel();return Task.FromResult<Sight?>(Sight.Gone);},()=>{plans++;return Task.FromResult(2);},stop.Token)) && plans==0);
}
Is("cancelled before the look",await Cancelled(()=>LookTwice.Within(()=>Sight.Same,400,new CancellationToken(true))));

// A stuck app.
Is("a quick reading",await LookTwice.Within(()=>Sight.Moved,5000,default)==Sight.Moved);
using(var release=new ManualResetEventSlim()){
    var clock=Stopwatch.StartNew();
    Is("a stuck reading is left behind",await LookTwice.Within(()=>{release.Wait();return Sight.Same;},LookTwice.MostMs,default)==Sight.Unsure);
    Is($"within half a second or so ({clock.ElapsedMilliseconds} ms)",clock.ElapsedMilliseconds is >=350 and <1500); // Room for a busy test machine.
    bool started=false;
    Is("no second one starts meanwhile",await LookTwice.Within(()=>{started=true;return Sight.Same;},5000,default)==Sight.Unsure && !started);
    release.Set();
}
var again=Sight.Unsure;
for(int i=0;i<200 && again==Sight.Unsure;i++){again=await LookTwice.Within(()=>Sight.Same,5000,default);if(again==Sight.Unsure)await Task.Delay(10);}
Is("works again after it ends",again==Sight.Same);
using(var stop=new CancellationTokenSource(50))
using(var release=new ManualResetEventSlim()){
    Is("cancelled while stuck",await Cancelled(()=>LookTwice.Within(()=>{release.Wait();return Sight.Same;},5000,stop.Token)));
    release.Set();
}
Is("off without the switch",LookTwice.On==(Environment.GetEnvironmentVariable("ORBIT_LOOK_TWICE")=="1"));

Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
