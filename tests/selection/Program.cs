using DrewOrbit;
using System.Diagnostics;

var reader=new BoundedTextReader();
var limit=TimeSpan.FromSeconds(2);
foreach(bool cancel in new[]{true,false}){
    using var source=new CancellationTokenSource();
    using var release=new ManualResetEventSlim();
    var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var timer=Stopwatch.StartNew();
    var pending=reader.TryRead(_=>{
        entered.SetResult();
        if(!release.Wait(limit))throw new TimeoutException();
        return "obsolete";
    },cancel?limit:TimeSpan.FromMilliseconds(150),source.Token);
    await entered.Task.WaitAsync(limit);
    try{
        if(cancel){
            timer.Restart();
            source.Cancel();
            try{await pending;throw new Exception("lost cancellation");}
            catch(OperationCanceledException)when(source.IsCancellationRequested){}
        }else if(await pending!=null)throw new Exception("late result");
        Console.WriteLine($"{(cancel?"cancel":"deadline")} {timer.Elapsed.TotalMilliseconds:F2} ms");
        for(int i=0;i<32;i++)
            if(await reader.TryRead(_=>throw new Exception("overlap"),limit,default)!=null)
                throw new Exception("accepted while busy");
    }finally{release.Set();}
    using var recovery=new CancellationTokenSource(limit);
    while(await reader.TryRead(_=>"fresh",limit,recovery.Token)!="fresh")
        await Task.Delay(5,recovery.Token);
}
Console.WriteLine("64 overlaps rejected, both recoveries passed");
var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var stopped=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
using var caller=new CancellationTokenSource();
var ocr=reader.TryReadAsync(async ct=>{
    started.SetResult();
    try{await Task.Delay(Timeout.Infinite,ct);}
    finally{stopped.SetResult();}
    return "stale";
},limit,caller.Token);
await started.Task.WaitAsync(limit);
caller.Cancel();
try{await ocr;throw new Exception("OCR escaped cancellation");}
catch(OperationCanceledException)when(caller.IsCancellationRequested){}
await stopped.Task.WaitAsync(limit);
Console.WriteLine("async OCR stub observed cancellation");
