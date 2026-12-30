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
        if(mode=="reset")capture.Invalidate();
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

var cadence=new PanelCadence();
for(int t=0;t<=5000;t+=200)cadence.Record(t);
Check(cadence.Rate(5000)==5,"five-second half-open window");
Check(cadence.Rate(7000)==3,"rate decays during a stall");
Check(cadence.Rate(10000)==0,"stall clears all deliveries");
cadence.Reset();
cadence.Record(11000);
Check(cadence.Rate(15999)==null,"new session needs a full window");

var timings=new PanelTimings();
Check(timings.P95()==null,"no capture duration yet");
for(int i=0;i<100;i++)timings.Record(i);
Check(timings.P95()==96,"capture p95 uses only the latest 60 sets");
timings.SkipBusy();timings.SkipExpired();timings.Fail();
Check(timings.Busy==1 && timings.Expired==1 && timings.Failures==1,"separate capture loss reasons");
timings.Reset();
Check(timings.P95()==null && timings.Busy==0 && timings.Expired==0 && timings.Failures==0,"capture timing reset");
