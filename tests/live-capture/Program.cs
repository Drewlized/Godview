using System.Drawing;
using System.Runtime.InteropServices;
using DrewOrbit;

static void Check(bool ok,string caseName){
    if(!ok)throw new Exception(caseName);
    Console.WriteLine("PASS "+caseName);
}
var limit=TimeSpan.FromSeconds(5);
foreach(string mode in new[]{"reset","timeout","cancel","fault"}){
    var capture=new LiveCapture();
    using var stop=new CancellationTokenSource();
    using var release=new ManualResetEventSlim();
    var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    int calls=0;
    string Blocked(){
        Interlocked.Increment(ref calls);
        started.SetResult();
        if(!release.Wait(limit))throw new Exception("Fixture worker stuck");
        if(mode=="fault")throw new IOException();
        return "old frame";
    }
    var pending=capture.Read(Blocked,mode=="timeout"?TimeSpan.FromMilliseconds(50):limit,stop.Token);
    await started.Task.WaitAsync(limit);
    try{
        if(mode=="reset"){
            capture.Invalidate();
            Check(await pending.WaitAsync(TimeSpan.FromSeconds(2))==null && !release.IsSet,
                "reset releases the wait while native capture is still blocked");
        }
        if(mode=="cancel")stop.Cancel();
        if(mode is "cancel" or "timeout"){
            try{await pending;throw new Exception("Wait should end");}
            catch(TimeoutException)when(mode=="timeout"){}
            catch(OperationCanceledException)when(mode=="cancel"){}
        }
        Check(capture.Busy && await capture.Read(Blocked,limit,default)==null && calls==1,mode+" prevents overlap");
    }finally{release.Set();}
    if(mode=="reset")Check(await pending==null,"discard pre-reset result");
    if(mode=="fault"){
        try{await pending;throw new Exception("Expected provider failure");}
        catch(IOException){}
    }
    Check(SpinWait.SpinUntil(()=>!capture.Busy,limit) && await capture.Read(()=>"fresh",limit,default)=="fresh",mode+" recovery");
}

foreach(var reason in new[]{"timeout","reset","stop"}){
    var queue=new PausedScheduler();
    var capture=new LiveCapture(queue);
    using var stop=new CancellationTokenSource();
    int nativeCopies=0;
    var pending=capture.Read(()=>{nativeCopies++;return "stale";},reason=="timeout"?TimeSpan.Zero:limit,stop.Token);
    if(reason=="reset")capture.Invalidate();
    if(reason=="stop")stop.Cancel();
    if(reason!="timeout")queue.Drain();
    try{
        var result=await pending;
        Check(reason=="reset" && result==null,"queued reset returns no frame");
    }catch(TimeoutException)when(reason=="timeout"){}
    catch(OperationCanceledException)when(reason=="stop"){}
    queue.Drain();
    Check(nativeCopies==0 && !capture.Busy,reason+" skips queued native capture");
    var retry=capture.Read(()=>"new",limit,default);
    queue.Drain();
    Check(await retry=="new",reason+" queued recovery");
}

var frameArea=new Rectangle(-1280,10,1280,700);
var capturedWindow=new Desktop.Snapshot(10,3,"Inbox",frameArea,5000,"fixture");
bool Publish(int handle=10,uint pid=3,string title="Inbox",Rectangle? bounds=null,bool minimized=false,long now=5001)=>
    capturedWindow.CanPublish(handle,pid,title,bounds??frameArea,minimized,now);
Check(Publish(now:5000) && Publish(now:6999),"window capture within memory budget");
Check(!Publish(now:7000) && !Publish(now:4999),"expired or future capture");
Check(!Publish(handle:11) && !Publish(pid:4) && !Publish(pid:0),"changed handle or process");
Check(!Publish(title:"Draft") && !Publish(minimized:true),"title change or minimization after capture");
Check(!Publish(bounds:new(-1279,10,1280,700)) && !Publish(bounds:new(-1280,10,1279,700)),"moved or resized window");

var cadence=new PanelCadence();
for(int t=0;t<=5000;t+=200)cadence.Record(t);
Check(cadence.Rate(5000)==5,"five-second half-open window");
Check(cadence.Rate(7000)==3,"rate decays during a stall");
Check(cadence.Rate(10000)==0,"stall clears all deliveries");
cadence.Reset();
cadence.Record(11000);
Check(cadence.Rate(15999)==null,"new session needs a full window");

var timings=new PanelTimings();
Check(!timings.CanCopy(500,1,2,false) && !timings.CanCopy(500,2,2,true) && timings.Skipped==0,"retired captures leave session counters untouched");
int copies=0;
foreach(int age in new[]{0,210,375,500}){
    if(!timings.CanCopy(age,2,2,false))break;
    copies++;
}
Check(copies==2 && timings.Expired==1 && timings.Published==0,"slow set stops before third monitor");
Check(timings.CanCopy(0,2,2,false),"fresh capture admitted after expiration");
timings.Reset();
Check(timings.P95()==null,"no capture duration yet");
foreach(int delay in new[]{374,375,400,450,451,-1}){
    bool accepted=timings.TryPublish(1000,1000+delay,999);
    Check(accepted==(delay==374),"publish age "+delay+" ms");
}
Check(!timings.TryPublish(1000,1001,1000) && !timings.TryPublish(999,1001,1000),"duplicate and older captures rejected");
Check(timings.Published==1 && timings.Skipped==7 && timings.P95()==374,"expired frames excluded from delivery statistics");
timings.Reset();
for(int i=0;i<100;i++)timings.TryPublish(1000+i,1000+2*i,999+i);
Check(timings.P95()==96,"capture p95 uses only the latest 60 sets");
timings.SkipBusy();timings.SkipExpired();timings.Fail();
Check(timings.Busy==1 && timings.Expired==1 && timings.Failures==1,"separate capture loss reasons");
timings.Reset();
Check(timings.Published==0 && timings.Skipped==0 && timings.P95()==null && timings.Busy==0 && timings.Expired==0 && timings.Failures==0,"capture timing reset");
var image=new Size(320,180);
Check(DisplayPatch.Crop(new(-2.5f,170.4f,13.7f,20),image,new(4,176))==new Rectangle(0,170,12,10),"outward rounding and clipping");
Check(DisplayPatch.Crop(new(310,20,5,10),image,new(306,25)).IsEmpty,"center outside crop");
Check(DisplayPatch.Crop(new(float.NaN,0,10,10),image,new(4,5)).IsEmpty,"invalid geometry");
Check(DisplayPatch.Crop(new(320,0,10,10),image,new(319,5)).IsEmpty,"padded OCR outside monitor");
Check(DisplayPatch.Context(new(50,10,60,20),image,new(80,20))==new Rectangle(30,8,100,24),"recheck neighboring signs and units");
Check(DisplayPatch.Context(new(0,0,20,10),image,new(8,5))==new Rectangle(0,0,30,12),"clip context to screen");
Check(DisplayPatch.Context(default,image,new(0,0)).IsEmpty,"never expand a missing hit");
Check(DisplayPatch.SameCenter(new(106,107,59,26),new(103,98,66,46)),"two scales with deskew inflation");
Check(!DisplayPatch.SameCenter(new(106,107,59,26),new(103,110,66,46)),"separate rows");
Check(!DisplayPatch.SameCenter(new(106,107,59,26),new(90,98,90,46)),"different label widths");
Check(DisplayPatch.Context(new(10,10,20,10),image,new(6,12)).IsEmpty,"context cannot rescue invalid OCR geometry");
byte[] Samples(byte[] data,int start,int stride){
    var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
    try{return DisplayPatch.Rows(IntPtr.Add(pin.AddrOfPinnedObject(),start),stride,new Size(1,2));}
    finally{pin.Free();}
}
var expected=Samples([1,2,3,45,6,7,8,9,4,5,6,77],0,8);
Check(expected.SequenceEqual(new byte[]{1,2,3,4,5,6}),"skip parent stride");
Check(expected.SequenceEqual(Samples([4,5,6,9,1,2,3,8],4,-4)),"bottom-up and padding");
Check(!expected.SequenceEqual(Samples([1,2,3,0,4,5,7,0],0,4)),"last visible byte changed");
try{Samples(new byte[8],0,2);throw new Exception("accepted short stride");}
catch(ArgumentException){Console.WriteLine("PASS short row rejected");}

var slots=new OcrSlots();
var releaseSlots=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
using var stopped=new CancellationTokenSource();
int captures=0;
Task<int> Capture(){
    Interlocked.Increment(ref captures);
    return releaseSlots.Task;
}
var running=slots.Run(Capture,stopped.Token);
var active=slots.Run(Capture,default);
var queued=Enumerable.Range(0,6).Select(_=>slots.Run(Capture,stopped.Token)).ToArray();
Check(captures==2,"eight displays admitted only two captures");
stopped.Cancel();
foreach(var job in queued){
    try{await job.WaitAsync(limit);throw new Exception("started cancelled capture");}
    catch(OperationCanceledException){}
}
var next=slots.Run(Capture,default);
Check(captures==2 && !next.IsCompleted,"stalled decoder retains its slot after cancellation");
releaseSlots.SetResult(17);
try{await running.WaitAsync(limit);throw new Exception("accepted late frame");}
catch(OperationCanceledException){}
Check(await active.WaitAsync(limit)==17 && await next.WaitAsync(limit)==17 && captures==3,
    "only one fresh capture after six queued cancellations");
try{await slots.Run<int>(()=>throw new IOException(),default);throw new Exception("lost fault");}
catch(IOException){}
var gate=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
int starts=0;
var pair=Enumerable.Range(0,2).Select(_=>slots.Run(()=>{starts++;return gate.Task;},default)).ToArray();
Check(starts==2,"both slots reusable after capture fault");
gate.SetResult(1);
await Task.WhenAll(pair).WaitAsync(limit);

Desktop.Monitor left=new(1,"DISPLAY1",new(-1920,0,1920,1080),false);
Desktop.Monitor mainPanel=new(2,"DISPLAY2",new(0,0,1920,1080),true);
Desktop.Monitor[] displays=[left,mainPanel];
var rightPanel=mainPanel with {Number=3,Device="DISPLAY3",Primary=false,Bounds=new(1920,0,1200,1920)};
var stacked=rightPanel with {Bounds=new(0,-1080,1920,1080)};
Check(Desktop.MiddleMonitor([rightPanel,left,mainPanel])==mainPanel,"unique horizontal middle regardless of numbering");
Check(Desktop.MiddleMonitor([left,mainPanel,stacked])==null,"two displays tied at middle");
Check(Desktop.MiddleMonitor(displays)==null,"no middle in even layout");
Check(Desktop.MiddleMonitor([mainPanel])==mainPanel,"single monitor retained");
static string Hits(string label,params string[] words){
    var line=new DisplayPhrase(words);
    var key=DisplayPhrase.Key(label);
    return string.Join(",",Enumerable.Range(0,words.Length)
        .Select(i=>(i,end:line.MatchEnd(i,key))).Where(x=>x.end>=0).Select(x=>$"{x.i}-{x.end}"));
}
Check(Hits("+42","balance","+","42")=="1-2","split positive sign after a label");
Check(Hits("42","balance","+","42")=="","bare target excludes split positive sign");
Check(Hits("−42","42","−42")=="1-1","signed OCR value");
Check(Hits("42","−","42","or","42")=="3-3","exclude split negative sign");
Check(Hits("-42","−","42")=="0-1","include sign in guide bounds");
Check(Hits("42","42","%","and","42%")=="","percent cannot match bare number");
Check(Hits("42%","42","％")=="0-1","split fullwidth percent");
Check(Hits("12.50","12","50","12.50")=="2-2","decimal distinct from spaced digits");
Check(Hits("12,50","12.50","12",",","50")=="1-3","decimal comma retains separator");
Check(Hits("50","12",".","50")=="","fraction cannot match standalone number");
Check(Hits("$12.50","$","12",".","50")=="0-3","split currency and decimals");
Check(Hits("12:30","12","30","12:30")=="2-2","clock punctuation");
Check(Hits("C++","C#","C","+","+")=="1-3","programming label symbols");
Check(Hits("C#","C++","C#")=="1-1","hash label distinct from plus");
Check(Hits("Sign in","SIGN-IN")=="0-0","ordinary hyphenated label");
Check(Hits("Print queue","Print","queue:")=="0-1","ordinary label punctuation");
Check(Hits("错误","错误","错误")=="0-0,1-1","duplicate Unicode labels remain ambiguous");
Check(Hits("7","17","7","70")=="1-1" && DisplayPhrase.Searchable("7"),"single exact digit");
Check(!DisplayPhrase.Searchable("") && !DisplayPhrase.Searchable("x"),"empty and single letter remain rejected");
foreach(string amount in new[]{"425","7","4.25","425%","12:30"})
    Check(DisplayPhrase.NeedsAgreement(DisplayPhrase.Key(amount)),"read at both scales "+amount);
foreach(string label in new[]{"-425","Print queue","3D model","C++",""})
    Check(!DisplayPhrase.NeedsAgreement(DisplayPhrase.Key(label)),"retain exact single scale "+label);
foreach(var alias in new[]{"middle","center","centre"})
    Check(ScreenLookup.Parse($"find total on the {alias} screen")==new ScreenLookup("total",alias+" screen"),"OCR scope "+alias);
var matchSnapshot=new Desktop.SearchSnapshot(displays,10000);
Check(matchSnapshot.IsCurrent([left with {},mainPanel],10374),"fresh OCR guide after dispatcher handoff");
Check(!matchSnapshot.IsCurrent(displays,10375),"queued OCR guide expired");
Check(!matchSnapshot.IsCurrent([left with {Bounds=new(-1080,0,1080,1920)},mainPanel],10001),"rotation after OCR");
Check(!matchSnapshot.IsCurrent([left,mainPanel with {Device="DISPLAY4"}],10001),"replacement after OCR");
Check(Desktop.CanReusePanels(displays,[left with {},mainPanel with {}],374),"equivalent offset display layout");
Check(!Desktop.CanReusePanels(displays,[left with {Device="DISPLAY3"},mainPanel],0),"same bounds different device");
Check(!Desktop.CanReusePanels(displays,[left,mainPanel with {Primary=false}],0),"primary changed");
Check(!Desktop.CanReusePanels(displays,[left with {Number=3},mainPanel],1),"number changed");
Check(!Desktop.CanReusePanels(displays,[left,mainPanel with {Bounds=new(0,0,1080,1920)}],1),"other display rotated");
Check(!Desktop.CanReusePanels(displays,[mainPanel],1),"monitor disconnected");
Check(!Desktop.CanReusePanels(displays,displays,375) && !Desktop.CanReusePanels(displays,displays,-1),"expired or future image");
Check(!Desktop.CanReusePanels([],[],0),"empty snapshot");

Check(ScreenLookup.Parse("find invoice on monitor 2")==new ScreenLookup("invoice","monitor 2"),"numbered display");
Check(ScreenLookup.Parse("look for the text Save As on my left screen")==new ScreenLookup("Save As","left screen"),"directional display");
Check(ScreenLookup.Parse("find project 12 on the display number three")==new ScreenLookup("project 12","display number three"),"preserve label digits");
Check(ScreenLookup.Parse("locate 错误 on screen #4")==new ScreenLookup("错误","screen #4"),"unicode display label");
Check(ScreenLookup.Parse("find pluto across all three screens")==new ScreenLookup("pluto",null),"preserve all displays");
Check(ScreenLookup.Parse("find receipt on monitor 0")?.Scope=="monitor 0","invalid number kept for rejection");
Check(ScreenLookup.Parse("search this page for monitor 2")==null,"page query untouched");
Check(ScreenLookup.Parse("find \"invoice on display 2\"")==null,"quoted query untouched");
Check(ScreenLookup.Parse("type find invoice on display 2")==null,"dictation untouched");
Check(ScreenLookup.Parse("do not find invoice on display 2")==null,"negation untouched");
Check(ScreenLookup.Parse("show me numbers on monitor 2")==null,"numbered controls untouched");
Check(ScreenLookup.Parse("show me what is on display 2")==null,"display description untouched");
Check(ScreenLookup.Parse("highlight the text Export on the second display")==new ScreenLookup("Export","second display"),"explicit highlight");

string[] ScopeOf(string command){
    var scope=ScreenLookup.Parse(command)?.Scope??throw new Exception(command);
    return ScreenLookup.Targets(scope);
}
Check(ScopeOf("find invoice on monitors 1 and 3").SequenceEqual(new[]{"display 1","display 3"}),"nonadjacent subset");
Check(ScopeOf("look for code 82 across my displays 1, 2, and 4").Length==3,"serial comma");
Check(ScopeOf("find text on monitor two and screen #4").SequenceEqual(new[]{"display two","display 4"}),"repeated display noun");
Check(ScopeOf("locate report in screens 2,3").Length==2,"compact list");
Check(ScopeOf("find notes on screen 2 or 3").Length==0,"alternative requires clarification");
Check(ScopeOf("find notes on screen 1 and 99").Last()=="display 99","missing peer not silently dropped");
Check(ScopeOf("find notes on the primary screen").Single()=="primary screen","direction remains scoped");
Check(ScreenLookup.Parse("search this page for monitors 1 and 2")==null,"explicit page literal");

// A capture that Windows never finishes.
{
    var stuck=new List<ManualResetEventSlim>();var capture=new LiveCapture();long later=Environment.TickCount64+20_000;
    async Task Hang(){var held=new ManualResetEventSlim();stuck.Add(held);try{await capture.Read<object>(()=>{held.Wait();return new();},TimeSpan.FromMilliseconds(40),default);}catch(TimeoutException){}}
    await Hang();Check(capture.Busy && !capture.Restart(Environment.TickCount64),"a slow capture gets ten seconds");
    Check(await capture.Read(()=>new object(),TimeSpan.FromSeconds(1),default)==null,"nothing else is taken meanwhile");
    Check(capture.Restart(later) && !capture.Busy && !capture.Restart(later),"then it is left behind, once");
    Check(await capture.Read(()=>new object(),TimeSpan.FromSeconds(1),default)!=null,"and pictures work again");
    await Hang();Check(capture.Restart(later),"a second time");await Hang();Check(capture.Restart(later),"and a third");
    await Hang();Check(!capture.Restart(later) && capture.Busy,"but never more than three threads");
    stuck[0].Set();for(int i=0;i<100 && !capture.Restart(later);i++)await Task.Delay(20);Check(!capture.Busy,"one that finishes after all makes room");
    foreach(var held in stuck)held.Set();
}
void WindowTrial(int reject,bool afterCopy,string reason){
    int copies=0,blankTests=0;
    bool Signal(int condition)=>reject!=condition || (afterCopy && copies==0);
    string error="";
    try{
        VisibleCapture.Copy(()=>Signal(1),()=>Signal(2),()=>Signal(3)?null:VisibleCapture.Covered,()=>Signal(4),
            ()=>copies++,()=>{blankTests++;return reject==5;});
    }catch(InvalidOperationException ex){error=ex.Message;}
    Check(copies==(afterCopy || reject==0?1:0) && blankTests==(reject is 0 or 5?1:0) &&
        (reject==0 ? error=="" : error.Contains(reason)), $"window condition {reject}, after copy={afterCopy}");
}
WindowTrial(0,false,"");
foreach(bool after in new[]{false,true}){
    WindowTrial(1,after,"moved");
    WindowTrial(2,after,"front");
    WindowTrial(3,after,"quarter");
    WindowTrial(4,after,"belongs");
}
WindowTrial(5,true,"empty");
// Each reason says what happened. Only a real cover asks for a window to be moved.
Check(new[]{VisibleCapture.Unknown,VisibleCapture.Changed}.All(s=>!s.Contains("cover",StringComparison.OrdinalIgnoreCase) && !s.Contains("Move ")),"an unknown or changing view is not called covered");

// Windows on top of each other hide the same pixels. Checked against a count of every pixel.
{
    long Counted(System.Drawing.Rectangle[] covers){
        var hidden=new bool[60,60];long n=0;
        foreach(var c in covers)for(int x=c.Left;x<c.Right;x++)for(int y=c.Top;y<c.Bottom;y++)if(!hidden[x,y]){hidden[x,y]=true;n++;}
        return n;
    }
    var random=new Random(7);bool same=VisibleCapture.CoveredArea([])==0;
    for(int i=0;i<2000;i++){
        var covers=Enumerable.Range(0,random.Next(1,9)).Select(_=>new System.Drawing.Rectangle(random.Next(40),random.Next(40),random.Next(1,20),random.Next(1,20))).ToArray();
        same&=VisibleCapture.CoveredArea(covers)==Counted(covers);
    }
    Check(same,"covered area equals the pixels really covered, 2000 layouts");
    System.Drawing.Rectangle strip=new(0,0,15,100),other=new(50,0,15,100);
    bool Shares(params System.Drawing.Rectangle[] covers)=>VisibleCapture.CoveredArea(covers)*4<=100*100;
    Check(Shares(strip,strip) && Shares(strip,new(5,0,15,100)),"two windows over the same strip still leave most of the window in view");
    Check(!Shares(strip,other) && !Shares(new System.Drawing.Rectangle(0,0,26,100)),"separate strips and one large cover are still refused");
    Check(VisibleCapture.CoveredArea([new(-3000,-3000,60000,60000),new(-3000,-3000,60000,60000)])==3600000000,"very large displays do not overflow");
}

sealed class PausedScheduler:TaskScheduler{
    readonly Queue<Task> tasks=new();
    protected override IEnumerable<Task> GetScheduledTasks()=>tasks.ToArray();
    protected override void QueueTask(Task task)=>tasks.Enqueue(task);
    protected override bool TryExecuteTaskInline(Task task,bool previouslyQueued)=>false;
    internal void Drain(){
        while(tasks.TryDequeue(out var task))TryExecuteTask(task);
    }
}
