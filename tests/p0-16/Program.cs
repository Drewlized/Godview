using DrewOrbit;
using System.Diagnostics;

var passed=0;
void Check(bool condition,string name)
{
    if(!condition)throw new Exception("FAIL "+name);
    Console.WriteLine("PASS "+name);
    passed++;
}

var ct=CancellationToken.None;
var successful=await ModelSafety.VerifyAll([
    _=>Task.FromResult(true),
    _=>Task.FromResult(true)
],ct);
Check(successful,"all assets pass only when every complete verifier succeeds");

var invalidObserved=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var canceledSibling=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
async Task<bool> WaitForCancellation(CancellationToken token)
{
    invalidObserved.TrySetResult();
    try{
        await Task.Delay(Timeout.Infinite,token);
        return true;
    }catch(OperationCanceledException){
        canceledSibling.TrySetResult();
        throw;
    }
}
var invalid=await ModelSafety.VerifyAll([
    async token=>{await invalidObserved.Task.WaitAsync(token);return false;},
    WaitForCancellation
],ct);
Check(!invalid && canceledSibling.Task.IsCompleted,"invalid asset cancels sibling verification and returns failure");

async Task<bool> SimulatedRead(CancellationToken token,Action chunk)
{
    for(int i=0;i<40;i++){
        token.ThrowIfCancellationRequested();
        await Task.Delay(4,token);
        chunk();
    }
    return true;
}
var baselineChunks=0;
var baselineTimer=Stopwatch.StartNew();
await Task.WhenAll(
    Task.Run(async()=>{await Task.Delay(80);return false;}),
    SimulatedRead(ct,()=>Interlocked.Increment(ref baselineChunks))
);
baselineTimer.Stop();
var fastFailChunks=0;
var fastFailTimer=Stopwatch.StartNew();
var fastFail=await ModelSafety.VerifyAll([
    async token=>{await Task.Delay(80,token);return false;},
    async token=>await SimulatedRead(token,()=>Interlocked.Increment(ref fastFailChunks))
],ct);
fastFailTimer.Stop();
Check(!fastFail && fastFailChunks<baselineChunks,"failed verification avoids remaining synthetic 1 MiB read chunks");
Console.WriteLine($"Synthetic read-work baseline: {baselineChunks} MiB-equivalent in {baselineTimer.ElapsedMilliseconds} ms; fail-fast: {fastFailChunks} MiB-equivalent in {fastFailTimer.ElapsedMilliseconds} ms. Not physical disk I/O.");

using(var canceled=new CancellationTokenSource())
{
    canceled.CancelAfter(20);
    bool propagated=false;
    try{
        await ModelSafety.VerifyAll([async token=>{await Task.Delay(Timeout.Infinite,token);return true;}],canceled.Token);
    }catch(OperationCanceledException) when(canceled.IsCancellationRequested){propagated=true;}
    Check(propagated,"caller cancellation remains distinguishable from integrity failure");
}

var exceptionSiblingCanceled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
async Task<bool> WaitForExceptionCancellation(CancellationToken token)
{
    try{
        await Task.Delay(Timeout.Infinite,token);
        return true;
    }catch(OperationCanceledException){
        exceptionSiblingCanceled.TrySetResult();
        throw;
    }
}
bool originalExceptionPreserved=false;
try{
    await ModelSafety.VerifyAll([
        _=>Task.FromException<bool>(new IOException("fixture failure")),
        WaitForExceptionCancellation
    ],ct);
}catch(IOException e) when(e.Message=="fixture failure"){originalExceptionPreserved=true;}
Check(originalExceptionPreserved && exceptionSiblingCanceled.Task.IsCompleted,"verification errors cancel sibling reads and retain the original error");

Console.WriteLine($"Verified {passed} P0-16 checks.");
