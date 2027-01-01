using DrewOrbit;
using System.Diagnostics;
using System.Security.Cryptography;

var passed=0;
void Check(bool condition,string name)
{
    if(!condition)throw new Exception("FAIL "+name);
    Console.WriteLine("PASS "+name);
    passed++;
}

var ct=CancellationToken.None;
Check(ModelInstaller.CheckManifest(),"pinned speech, Whisper and llama.cpp setup manifest is complete");
await SetupChecks.Run(Check);
var speechSandbox=Directory.CreateTempSubdirectory("speech-restore-");
AppPaths.UseIsolatedLocalDataRoot(speechSandbox.FullName);
try{
    if(Directory.Exists(Path.Combine(ModelStore.LegacyVoiceRoot,"stream")))
        throw new InvalidOperationException("Run this fixture in a clean test output without bundled speech models.");
    string root=ModelStore.ManagedVoiceRoot,target=Path.Combine(root,"stream"),previous=target+".previous-fixture";
    string[] oldFiles=["encoder.int8.onnx","joiner.int8.onnx","obsolete.txt"];
    string[] goodFiles=["encoder.int8.onnx","decoder.int8.onnx","joiner.onnx","tokens.txt"];
    void Seed(string folder,string[] files,string prefix){
        Directory.CreateDirectory(folder);
        foreach(string file in files)File.WriteAllText(Path.Combine(folder,file),prefix+file);
    }
    bool Matches(string folder,string[] files,string prefix)=>Directory.GetFiles(folder).Length==files.Length &&
        files.All(file=>File.ReadAllText(Path.Combine(folder,file))==prefix+file);
    bool Clean()=>!Directory.EnumerateDirectories(root,"stream.repair-*").Any();
    Seed(target,oldFiles,"old:");
    Seed(previous,goodFiles,"good:");
    int attempts=0;
    bool Validate(string stage){
        attempts++;
        return stage.StartsWith(target+".repair-",StringComparison.Ordinal) &&
            Matches(stage,goodFiles,"good:") && Matches(target,oldFiles,"old:");
    }
    bool rejected=await ModelInstaller.RestoreLocalSpeech("stream",stage=>{
        Check(Validate(stage),"speech repair validates a separate complete stage before replacement");
        return false;
    });
    Check(!rejected && attempts==1 && Clean() && Directory.GetDirectories(root).Length==2 &&
        Matches(target,oldFiles,"old:") && Matches(previous,goodFiles,"good:"),
        "rejected speech repair preserves both originals and discards staging");
    bool restored=await ModelInstaller.RestoreLocalSpeech("stream",Validate);
    Check(restored && attempts==2 && Clean() && Matches(target,goodFiles,"good:"),
        "accepted speech repair replaces the entire set without stale files");
    string backup=Directory.GetDirectories(root,"stream.previous-*").Single(path=>path!=previous);
    Check(Matches(backup,oldFiles,"old:") && Matches(previous,goodFiles,"good:"),
        "speech repair retains the displaced directory and the original source");
}finally{speechSandbox.Delete(true);}
foreach(var suffix in new[]{"-2B",ModelSafety.Q4Suffix}){
    var files=ModelSafety.Required(suffix);
    var available=files.Select((name,i)=>(Root:i==0?"managed":"legacy",Name:name)).ToHashSet();
    string? Pick()=>ModelSafety.CompleteRoot(files,(dir,name)=>available.Contains((dir,name)),"managed","legacy");
    Check(Pick()==null,"reject split model components "+suffix);
    available.Add(("legacy",files[0]));
    Check(Pick()=="legacy","complete legacy set beats partial managed "+suffix);
    foreach(string name in files)available.Add(("managed",name));
    Check(Pick()=="managed","prefer complete managed set "+suffix);
}
if(Environment.GetEnvironmentVariable("GODVIEW_TEST_RUNTIME_ZIP") is string archive){
    var sandbox=Directory.CreateTempSubdirectory("runtime-repair-");
    AppPaths.UseIsolatedLocalDataRoot(sandbox.FullName);
    try{
        var target=ModelStore.ManagedRuntimeRoot;
        var cache=Path.Combine(ModelStore.Root,"Downloads","llama-b13805-bin-win-vulkan-x64.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
        async Task Repair(){
            File.Copy(archive,cache,true);
            await ModelInstaller.InstallEngineRuntimeAsync(null,ct);
            Check(ModelInstaller.ManagedRuntimePresent(),"pinned runtime installed");
        }
        await Repair();
        var dll=Path.Combine(target,"llama.dll");
        File.Delete(dll);
        Check(!ModelInstaller.ManagedRuntimePresent(),"missing DLL invalidates runtime");
        await Repair();
        File.WriteAllBytes(dll,[1]);
        Check(!ModelInstaller.ManagedRuntimePresent(),"truncated DLL invalidates runtime");
        File.Copy(archive,cache,true);
        using var cancel=new CancellationTokenSource();
        try{
            await ModelInstaller.InstallEngineRuntimeAsync(p=>{if(p.Stage=="Extracting")cancel.Cancel();},cancel.Token);
            throw new Exception("expected cancellation");
        }catch(OperationCanceledException){}
        Check(new FileInfo(dll).Length==1&&!Directory.EnumerateDirectories(ModelStore.ManagedEngineRoot,"*.install-*").Any(),"cancel preserves target and cleans stage");
        await Repair();
        Check(Directory.EnumerateDirectories(ModelStore.ManagedEngineRoot,"*.previous-*").Count()==2,"both backups retained");
    }finally{sandbox.Delete(true);}
}
var fixturePath=Path.Combine(Path.GetTempPath(),"godview-p016-"+Guid.NewGuid().ToString("N")+".gguf");
try{
    const int mebibyte=1024*1024;
    using(var output=new FileStream(fixturePath,FileMode.CreateNew,FileAccess.Write,FileShare.None,mebibyte,FileOptions.SequentialScan)){
        output.Write("GGUF"u8);
        var data=new byte[mebibyte];
        new Random(16016).NextBytes(data);
        for(int i=0;i<96;i++)output.Write(data);
    }
    string expectedHash;
    using(var input=File.OpenRead(fixturePath))expectedHash=Convert.ToHexString(SHA256.HashData(input));
    var bytes=new FileInfo(fixturePath).Length;
    Check(ModelSafety.VerifyFile(fixturePath,expectedHash,ct),"production verifier accepts a complete synthetic GGUF with its expected digest");
    Check(!ModelSafety.VerifyFile(fixturePath,new string('0',64),ct),"production verifier rejects a mismatched digest");
    using(var pinned=ModelSafety.VerifyFileAndPin(fixturePath,expectedHash,ct)){
        Check(pinned is not null,"pinned verifier returns a handle only after a complete digest match");
        bool replacementBlocked=false;
        try{using var writer=new FileStream(fixturePath,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);}catch(IOException){replacementBlocked=true;}
        Check(replacementBlocked,"verified asset lease blocks write/replacement after hashing completes");
    }
    bool replacementReleased=false;
    try{using var writer=new FileStream(fixturePath,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);replacementReleased=true;}catch(IOException){}
    Check(replacementReleased,"disposing verified asset lease releases the update lock");
    using(var canceledPinnedHash=new CancellationTokenSource()){
        bool canceled=false;
        try{using var lease=ModelSafety.VerifyFileAndPin(fixturePath,expectedHash,canceledPinnedHash.Token,n=>{if(n>=mebibyte)canceledPinnedHash.Cancel();});}catch(OperationCanceledException){canceled=true;}
        bool releasedAfterCancellation=false;
        try{using var writer=new FileStream(fixturePath,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);releasedAfterCancellation=true;}catch(IOException){}
        Check(canceled&&releasedAfterCancellation,"canceled pinned verification releases its file handle");
    }
    using(var rejected=ModelSafety.VerifyFileAndPin(fixturePath,new string('0',64),ct))
        Check(rejected is null,"pinned verifier never returns a lease for a mismatched digest");
    var siblingPath=Path.Combine(Path.GetDirectoryName(fixturePath)!,"godview-p016-sibling-"+Guid.NewGuid().ToString("N")+".gguf");
    try{
        File.WriteAllBytes(siblingPath,"GGUF-sibling"u8.ToArray());
        var names=new[]{Path.GetFileName(fixturePath),Path.GetFileName(siblingPath)};
        var hashes=new Dictionary<string,string>{{names[0],expectedHash},{names[1],new string('0',64)}};
        var validHashes=new Dictionary<string,string>(hashes){
            [names[1]]=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(siblingPath)))
        };
        var other=Directory.CreateTempSubdirectory("gguf-projection-");
        try{
            var moved=Path.Combine(other.FullName,names[1]);
            File.Copy(siblingPath,moved);
            using var split=await ModelSafety.VerifyFilesAndPin(names,name=>name==names[0]?fixturePath:moved,validHashes,ct);
            Check(split==null,"even correctly hashed model and projector cannot span installations");
        }finally{other.Delete(true);}
        bool switched=false;
        string Resolve(string name)=>(name==names[0])^switched?fixturePath:siblingPath;
        using(var files=await ModelSafety.VerifyFilesAndPin(names,Resolve,validHashes,ct)){
            switched=true;
            Check(files!=null && files.ModelPath==fixturePath && files.ProjectorPath==siblingPath &&
                files.TotalBytes==new FileInfo(fixturePath).Length+new FileInfo(siblingPath).Length,
                "launch paths and sizes remain pinned when storage priority changes");
            using var lease=files!.Transfer();
            Check(lease.ModelPath==fixturePath && lease.ProjectorPath==siblingPath,
                "ownership transfer preserves the verified file order");
        }
        using var partial=await ModelSafety.VerifyFilesAndPin(names,Path.GetDirectoryName(fixturePath)!,hashes,ct);
        bool verifiedSiblingReleased=false;try{using var writer=new FileStream(fixturePath,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);verifiedSiblingReleased=true;}catch(IOException){}
        Check(partial is null&&verifiedSiblingReleased,"multi-asset pin failure releases already verified sibling handles");
    }finally{if(File.Exists(siblingPath))File.Delete(siblingPath);}
    var badHeaderPath=Path.Combine(Path.GetTempPath(),"godview-p016-bad-"+Guid.NewGuid().ToString("N")+".gguf");
    try{
        File.WriteAllBytes(badHeaderPath,"NOPE"u8.ToArray());
        Check(!ModelSafety.VerifyFile(badHeaderPath,expectedHash,ct),"production verifier rejects a non-GGUF header");
    }finally{if(File.Exists(badHeaderPath))File.Delete(badHeaderPath);}
    var truncatedPath=Path.Combine(Path.GetTempPath(),"godview-p016-short-"+Guid.NewGuid().ToString("N")+".gguf");
    try{
        File.WriteAllBytes(truncatedPath,"GG"u8.ToArray());
        Check(!ModelSafety.VerifyFile(truncatedPath,expectedHash,ct),"production verifier rejects a truncated GGUF header");
    }finally{if(File.Exists(truncatedPath))File.Delete(truncatedPath);}
    bool writeBlocked=false,attemptedWrite=false;
    bool replacementGuarded=ModelSafety.VerifyFile(fixturePath,expectedHash,ct,_=>{
        if(attemptedWrite)return;
        attemptedWrite=true;
        try{using var writer=new FileStream(fixturePath,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);}
        catch(IOException){writeBlocked=true;}
    });
    Check(replacementGuarded && attemptedWrite && writeBlocked,"read-only verification handle blocks replacing file contents during hashing");
    var concurrent=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Task.Run(()=>ModelSafety.VerifyFile(fixturePath,expectedHash,ct))));
    Check(concurrent.All(x=>x),"concurrent independent verification calls preserve complete hash checks");
    long progressed=0;
    Check(ModelSafety.VerifyFile(fixturePath,expectedHash,ct,n=>Interlocked.Add(ref progressed,n)) && progressed==bytes,"progress reports every verified byte");
    using(var canceledHash=new CancellationTokenSource()){
        canceledHash.Cancel();
        bool propagated=false;
        try{ModelSafety.VerifyFile(fixturePath,expectedHash,canceledHash.Token);}catch(OperationCanceledException){propagated=true;}
        Check(propagated,"file verifier honors cancellation before reading");
    }
    using(var canceledDuringHash=new CancellationTokenSource()){
        bool propagated=false;
        try{ModelSafety.VerifyFile(fixturePath,expectedHash,canceledDuringHash.Token,n=>{if(n>=mebibyte)canceledDuringHash.Cancel();});}
        catch(OperationCanceledException){propagated=true;}
        Check(propagated,"file verifier honors cancellation between read chunks");
    }
    // Warm the OS file cache, then compare the current 1 MiB verifier buffer
    // with larger candidates. This is a local synthetic benchmark, not a model run.
    _=ModelSafety.VerifyFile(fixturePath,expectedHash,ct);
    var medians=new List<(int UserBuffer,int StreamBuffer,double Milliseconds,long Allocated)>();
    foreach(int streamBuffer in new[]{mebibyte,1}){
        foreach(int buffer in new[]{mebibyte,4*mebibyte,8*mebibyte}){
            var samples=new double[3];
            long allocated=0;
            for(int i=0;i<samples.Length;i++){
                long before=GC.GetAllocatedBytesForCurrentThread();
                var timer=Stopwatch.StartNew();
                bool valid=ModelSafety.VerifyFile(fixturePath,expectedHash,ct,bufferSize:buffer,streamBufferSize:streamBuffer);
                timer.Stop();
                if(!valid)throw new Exception("FAIL verifier rejected benchmark fixture");
                samples[i]=timer.Elapsed.TotalMilliseconds;
                allocated+=GC.GetAllocatedBytesForCurrentThread()-before;
            }
            Array.Sort(samples);
            medians.Add((buffer,streamBuffer,samples[1],allocated/samples.Length));
        }
    }
    double mib=bytes/(double)mebibyte;
    foreach(var result in medians)
        Console.WriteLine($"Warm synthetic hash: read={result.UserBuffer/mebibyte} MiB, FileStream={result.StreamBuffer} B, median={result.Milliseconds:F2} ms, throughput={mib*1000/Math.Max(0.001,result.Milliseconds):F1} MiB/s, allocated={result.Allocated/1024} KiB/run.");
}finally{if(File.Exists(fixturePath))File.Delete(fixturePath);}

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

using(var late=new CancellationTokenSource()){
    try{
        await ModelSafety.VerifyAll([_=>{late.Cancel();return Task.FromResult(true);}],late.Token);
        throw new Exception("Late cancellation was lost");
    }catch(OperationCanceledException){Check(late.IsCancellationRequested,"cancel after final verifier returns cannot publish success");}
}
var pinPath=Path.GetTempFileName();
try{
    var pin=File.Open(pinPath,FileMode.Open,FileAccess.Read,FileShare.Read);
    var lease=new VerifiedModelFiles([pin]);
    using var proc=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -Command Start-Sleep -Seconds 30"){UseShellExecute=false,CreateNoWindow=true})!;
    using var observed=Process.GetProcessById(proc.Id);
    await ModelRetirement.Stop(proc,lease).WaitAsync(TimeSpan.FromSeconds(10));
    Check(observed.HasExited && !pin.CanRead,"owned worker exit observed and model file released");
    using var writable=File.OpenWrite(pinPath);
}finally{File.Delete(pinPath);}
foreach(bool cancelCaller in new[]{true,false}){
    using var stopScan=new CancellationTokenSource();
    var probe=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -Command Start-Sleep -Seconds 30"){
        UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})!;
    using var observedScan=Process.GetProcessById(probe.Id);
    var scan=ModelRetirement.Discover(probe,stopScan.Token,TimeSpan.FromMilliseconds(cancelCaller?5500:150));
    if(cancelCaller)stopScan.Cancel();
    var elapsedScan=Stopwatch.StartNew();
    bool stopped=false;
    try{await scan.WaitAsync(TimeSpan.FromSeconds(8));}catch(OperationCanceledException){stopped=true;}
    Check(stopped && observedScan.HasExited,"device scan retired on "+(cancelCaller?"caller cancellation":"deadline"));
    Console.WriteLine($"SCAN cancelCaller={cancelCaller} exit_observed_ms={elapsedScan.Elapsed.TotalMilliseconds:F1}");
}
var okProbe=Process.Start(new ProcessStartInfo("cmd.exe","/d /c echo Vulkan0: fixture"){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})!;
var found=await ModelRetirement.Discover(okProbe,default,TimeSpan.FromSeconds(5));
Check(found.Contains("Vulkan0: fixture"),"healthy device discovery still returns output");
Console.WriteLine($"Verified {passed} P0-16 checks.");
