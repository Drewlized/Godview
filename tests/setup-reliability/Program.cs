using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DrewOrbit;
using Scope=DrewOrbit.LocalModelSetup.Scope;

const int MiB=1024*1024;
string payload=Path.GetFullPath(args[0]);
if(args.Length>1){
    // A second copy of the app: same data folder, separate process.
    AppPaths.UseIsolatedLocalDataRoot(args[1]);
    Loopback.Attach(int.Parse(args[2]));
    Console.WriteLine("READY");
    Console.ReadLine();
    try{await new LocalModelSetup("Manual","2B",Scope.Profile).Install(_=>{},default);Console.WriteLine("INSTALLED");return 0;}
    catch(Exception e){Console.WriteLine(e.GetType().Name+": "+e.Message);return 1;}
}

using var server=new Loopback(payload);
Loopback.Attach(server.Port);
var sandbox=Directory.CreateTempSubdirectory("godview-setup-");
string root="";
int passed=0,failed=0;

async Task Case(string name,Func<Task> body){
    root=Path.Combine(sandbox.FullName,Guid.NewGuid().ToString("N")[..8]);
    Directory.CreateDirectory(root);
    AppPaths.UseIsolatedLocalDataRoot(root);
    server.Next();server.Take();
    try{await body().WaitAsync(TimeSpan.FromSeconds(60));passed++;Console.WriteLine("PASS "+name);}
    catch(Exception e){failed++;Console.WriteLine("FAIL "+name+"\n     "+e.GetType().Name+": "+e.Message.Replace(root,"<data>"));}
    finally{server.Next();}
}
void Expect(bool condition,string what){if(!condition)throw new Exception(what);}
async Task<Exception> Fails(Func<Task> work){
    try{await work();}catch(Exception e){return e;}
    throw new Exception("expected a failure");
}
byte[] Payload(string name)=>File.ReadAllBytes(Path.Combine(payload,name.Replace('/',Path.DirectorySeparatorChar)));
string Engine(string name)=>Path.Combine(ModelStore.ManagedEngineRoot,name.Replace('/',Path.DirectorySeparatorChar));
void Put(string path,byte[] bytes){Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllBytes(path,bytes);}
void PutAll(string suffix){foreach(var name in ModelSafety.Required(suffix))Put(Engine(name),Payload(name));}
Task Setup(string model="2B",Scope scope=Scope.Model,CancellationToken token=default,Action<string>? status=null)=>
    new LocalModelSetup("Manual",model,scope).Install(status??(_=>{}),token);
async Task Complete(string suffix){
    Expect(await ModelSafety.Verify(suffix),"the installed set must verify");
    Expect(!Directory.EnumerateFiles(ModelStore.Root,"*",SearchOption.AllDirectories).Any(f=>f.EndsWith(".partial")||f.EndsWith(".lock")),"no partial or lock file may remain");
}
async Task Until(Func<bool> ready,string what){
    for(int i=0;i<800;i++){if(ready())return;await Task.Delay(25);}
    throw new TimeoutException(what);
}
long Length(string path)=>File.Exists(path)?new FileInfo(path).Length:-1;
string Fetched()=>string.Join("|",server.Take().Select(r=>r.Name+(r.Offset>0?"@"+r.Offset:"")));

await Case("cold setup installs runtime, model and projector, then the engine starts",async()=>{
    await Setup("2B",Scope.Profile);
    await Complete("-2B");
    Expect(ModelInstaller.ManagedRuntimePresent(),"runtime missing");
    Expect(Fetched()=="runtime.zip|model-2B.gguf|vision-2B.gguf","unexpected transfers");
    using var brain=new Brain{Model="2B"};
    await brain.Prepare();
    Expect(brain.Ready,"engine not ready");
    await Setup("2B",Scope.Profile);
    Expect(Fetched()=="","verified files must be reused, also while the engine holds them");
});
await Case("cancel between runtime and weights, then resume without repeating the runtime",async()=>{
    using var cancel=new CancellationTokenSource();
    await Fails(()=>Setup("2B",Scope.Profile,cancel.Token,s=>{if(s.StartsWith("2/2"))cancel.Cancel();}));
    Expect(Fetched()=="runtime.zip","weights must not start after cancel");
    await Setup("2B",Scope.Profile);
    await Complete("-2B");
    Expect(Fetched()=="model-2B.gguf|vision-2B.gguf","runtime was fetched twice");
});
await Case("cancel during a transfer, then resume from the partial file",async()=>{
    using var cancel=new CancellationTokenSource();
    var hold=new TaskCompletionSource();
    server.Next(Loopback.Stop(MiB,hold.Task));
    var work=Setup(token:cancel.Token);
    await Until(()=>Length(Engine("model-2B.gguf.partial"))==MiB,"partial not written");
    cancel.Cancel();
    Expect(await Fails(()=>work) is OperationCanceledException,"cancel must surface as cancel");
    hold.SetResult();
    server.Take();
    await Setup();
    await Complete("-2B");
    Expect(Fetched()==$"model-2B.gguf@{MiB}|vision-2B.gguf","did not resume with a range");
});
await Case("cancel while checking a finished partial keeps it, so resume needs no transfer",async()=>{
    Put(Engine("model-2B.gguf.partial"),Payload("model-2B.gguf"));
    Put(Engine("vision-2B.gguf"),Payload("vision-2B.gguf"));
    using var cancel=new CancellationTokenSource();
    await Fails(()=>Setup(token:cancel.Token,status:s=>{if(s.Contains("Verifying"))cancel.Cancel();}));
    await Setup();
    await Complete("-2B");
    Expect(Fetched()=="","finished partial was discarded");
});
await Case("dropped connection keeps its bytes for the next attempt",async()=>{
    server.Next(Loopback.Stop(MiB));
    await Fails(()=>Setup());
    server.Take();
    await Setup();
    await Complete("-2B");
    Expect(Fetched()==$"model-2B.gguf@{MiB}|vision-2B.gguf","dropped transfer did not resume");
});
await Case("server that ignores Range restarts the file cleanly",async()=>{
    Put(Engine("model-2B.gguf.partial"),Payload("model-2B.gguf")[..MiB]);
    server.Next(Loopback.IgnoreRange);
    await Setup();
    await Complete("-2B");
});
await Case("server answering 416 restarts the file cleanly",async()=>{
    Put(Engine("model-2B.gguf.partial"),Payload("model-2B.gguf")[..MiB]);
    server.Next((s,_,_)=>Loopback.Head(s,"416 Range Not Satisfiable","Content-Length: 0"));
    await Setup();
    await Complete("-2B");
});
await Case("partial from different content is refused and removed, then retry succeeds",async()=>{
    Put(Engine("model-2B.gguf.partial"),Payload("model-4B.gguf")[..MiB]);
    Expect(await Fails(()=>Setup()) is InvalidDataException,"mixed content must fail verification");
    Expect(Length(Engine("model-2B.gguf"))<0&&Length(Engine("model-2B.gguf.partial"))<0,"mixed content kept");
    await Setup();
    await Complete("-2B");
});
await Case("oversized and same-size damaged partials are replaced",async()=>{
    Put(Engine("model-2B.gguf.partial"),new byte[Payload("model-2B.gguf").Length+9]);
    Put(Engine("vision-2B.gguf.partial"),new byte[Payload("vision-2B.gguf").Length]);
    await Setup();
    await Complete("-2B");
});
await Case("web page answered in place of the file leaves the partial download intact",async()=>{
    Put(Engine("model-2B.gguf.partial"),Payload("model-2B.gguf")[..MiB]);
    server.Next(Loopback.Chunked("text/html; charset=utf-8",Encoding.UTF8.GetBytes("<html>Sign in to this network</html>")));
    await Fails(()=>Setup());
    long kept=Length(Engine("model-2B.gguf.partial"));
    Expect(kept==MiB,$"a {MiB} byte partial became {kept} bytes");
    server.Take();
    await Setup();
    await Complete("-2B");
    Expect(Fetched()==$"model-2B.gguf@{MiB}|vision-2B.gguf","did not resume");
});
foreach(var (name,size) in new[]{("short",40),("oversized",4*MiB)})
await Case(name+" foreign body without a length is not resumed as model data",async()=>{
    server.Next(Loopback.Chunked("application/octet-stream",new byte[size]));
    await Fails(()=>Setup());
    server.Take();
    await Setup();
    await Complete("-2B");
    Expect(Fetched()=="model-2B.gguf|vision-2B.gguf","resumed after foreign bytes");
});
await Case("low disk space is reported before any transfer and keeps the partial",async()=>{
    string path=Path.Combine(root,"large.gguf");
    Put(path+".partial",new byte[10]);
    var error=await Fails(()=>ModelInstaller.InstallRemoteFileAsync("large","large",new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace+1024L*MiB,
        new string('0',64),"https://fixture.invalid/large",path,null,default));
    Expect(error is IOException&&error.Message.StartsWith("Free at least"),error.Message);
    Expect(Fetched()==""&&Length(path+".partial")==10,"space check came too late");
});
await Case("space held by a partial counts when the server restarts the file",async()=>{
    // The file fits once the old partial is overwritten, but not beside it.
    string path=Path.Combine(root,"large.gguf");
    using(var partial=File.Create(path+".partial"))partial.SetLength(512L*MiB);
    long bytes=new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace+(256-32)*(long)MiB;
    // Asked for a part first, then for the whole file.
    Loopback.Reply whole=async (s,_,_)=>{await Loopback.Head(s,"200 OK","Content-Length: "+bytes);await s.WriteAsync(new byte[100]);};
    server.Next(whole,whole);
    var error=await Fails(()=>ModelInstaller.InstallRemoteFileAsync("large","large",bytes,new string('0',64),"https://fixture.invalid/large",path,null,default));
    Expect(!error.Message.StartsWith("Free at least"),"refused: "+error.Message);
    Expect(Length(path+".partial")==100,"restart did not reuse the space");
});
await Case("same-size damaged model is found and only that file is replaced",async()=>{
    PutAll("-2B");
    var bytes=Payload("model-2B.gguf");bytes[^1]^=1;Put(Engine("model-2B.gguf"),bytes);
    Expect(ModelSafety.Present("model-2B.gguf")&&!await ModelSafety.Verify("-2B"),"damage not detected");
    await Setup();
    await Complete("-2B");
    Expect(Fetched()=="model-2B.gguf","unexpected transfers");
});
await Case("projector of another model, or none, is replaced",async()=>{
    PutAll("-2B");
    Put(Engine("vision-2B.gguf"),Payload("vision-4B.gguf"));
    Expect(!await ModelSafety.Verify("-2B"),"wrong projector accepted");
    await Setup();
    await Complete("-2B");
    File.Delete(Engine("vision-2B.gguf"));
    Expect(!await ModelSafety.Verify("-2B"),"missing projector accepted");
    await Setup();
    await Complete("-2B");
    Expect(Fetched()=="vision-2B.gguf|vision-2B.gguf","unexpected transfers");
});
await Case("same-size shard from another model is found and replaced",async()=>{
    PutAll(ModelSafety.Q4Suffix);
    Put(Engine(ModelSafety.Q4Second),Payload(ModelSafety.Q4First));
    Expect(ModelSafety.Present(ModelSafety.Q4Second)&&!await ModelSafety.Verify(ModelSafety.Q4Suffix),"mixed shards accepted");
    await Setup("Qwen4");
    await Complete(ModelSafety.Q4Suffix);
    Expect(Fetched()==ModelSafety.Q4Second,"unexpected transfers");
});
await Case("lock files left by a power loss do not block setup",async()=>{
    foreach(var name in ModelSafety.Required("-2B"))Put(Engine(name+".download.lock"),[1]);
    await Setup();
    await Complete("-2B");
});
await Case("cancel during runtime extraction keeps the verified archive",async()=>{
    using var cancel=new CancellationTokenSource();
    await Fails(()=>Setup("2B",Scope.Runtime,cancel.Token,s=>{if(s.Contains("Extracting"))cancel.Cancel();}));
    Expect(!ModelInstaller.ManagedRuntimePresent()&&!Directory.EnumerateDirectories(ModelStore.ManagedEngineRoot,"*.install-*").Any(),"stage left behind");
    server.Take();
    await Setup("2B",Scope.Runtime);
    Expect(ModelInstaller.ManagedRuntimePresent(),"runtime missing");
    string again=Fetched();
    Expect(again=="","downloaded again: "+again);
    Expect(!Directory.EnumerateFiles(Path.Combine(ModelStore.Root,"Downloads")).Any(),"archive must go after success");
});

async Task Copies(Action prepare,string expected){
    var hold=new TaskCompletionSource();
    prepare();
    server.Next(async (s,file,offset)=>{await Loopback.Head(s,"200 OK","Content-Length: "+file.Length);await s.WriteAsync(file.AsMemory(0,1000));await s.FlushAsync();await hold.Task;await s.WriteAsync(file.AsMemory(1000));});
    var copies=Enumerable.Range(0,2).Select(_=>Process.Start(new ProcessStartInfo(Environment.ProcessPath!,[payload,root,server.Port.ToString()]){
        UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true})!).ToArray();
    try{
        foreach(var copy in copies)Expect(await copy.StandardOutput.ReadLineAsync()=="READY","copy did not start");
        foreach(var copy in copies)copy.StandardInput.WriteLine();
        await Task.Delay(1500);
        hold.SetResult();
        var results=await Task.WhenAll(copies.Select(c=>c.StandardOutput.ReadToEndAsync()));
        Expect(results.All(r=>r.Trim()=="INSTALLED"),string.Join(" / ",results.Select(r=>r.Trim())));
    }finally{foreach(var copy in copies){if(!copy.HasExited)copy.Kill();copy.Dispose();}}
    await Complete("-2B");
    Expect(ModelInstaller.ManagedRuntimePresent(),"runtime missing");
    string fetched=Fetched();
    Expect(fetched==expected,"transfers: "+fetched);
    Expect(!Directory.EnumerateDirectories(ModelStore.ManagedEngineRoot,"*.previous-*").Any(),"the second copy replaced a good runtime");
}
await Case("two copies installing the runtime at once both finish",()=>Copies(()=>PutAll("-2B"),"runtime.zip"));
await Case("two copies installing model files at once both finish",async()=>{
    await Setup("2B",Scope.Runtime);
    await Copies(()=>server.Take(),"model-2B.gguf|vision-2B.gguf");
});
await Case("cancel works while another copy holds the download",async()=>{
    string file=Engine("model-2B.gguf.download.lock");
    Put(file,[]);
    using var other=new FileStream(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
    using var cancel=new CancellationTokenSource(1000);
    var error=await Fails(()=>Setup(token:cancel.Token));
    Expect(error is OperationCanceledException,error.GetType().Name+": "+error.Message);
    Expect(Fetched()=="","must not download beside another copy");
});

string control=Path.Combine(sandbox.FullName,"control");
Environment.SetEnvironmentVariable("GODVIEW_FAKE_SERVER",control);
async Task Engines(string mode,Func<Brain,Task> body){
    if(Directory.Exists(control))Directory.Delete(control,true);
    Directory.CreateDirectory(control);
    await Setup("2B",Scope.Profile);
    File.WriteAllText(Path.Combine(control,"mode"),mode);
    using var brain=new Brain{Model="2B"};
    await body(brain);
}
int Launches()=>File.ReadAllLines(Path.Combine(control,"launches")).Length;
await Case("engine that exits during start fails quickly, once, and can be retried",()=>Engines("exit",async brain=>{
    var clock=Stopwatch.StartNew();
    var error=await Fails(brain.Prepare);
    Expect(error is IOException&&brain.Failed&&!brain.Ready&&clock.Elapsed.TotalSeconds<10,"slow or wrong failure: "+error.Message);
    Expect(Launches()==1,"a broken engine must not be relaunched on its own");
    File.Delete(Path.Combine(control,"mode"));
    await brain.Prepare();
    Expect(brain.Ready,"retry failed");
}));
foreach(bool answers in new[]{false,true})
await Case(answers?"program that takes the port and answers /health is not mistaken for the engine":"port taken before the engine binds it is replaced",()=>Engines("port-taken",async brain=>{
    var work=brain.Prepare();
    await Until(()=>File.Exists(Path.Combine(control,"port"))||work.IsCompleted,"no launch");
    var other=new TcpListener(IPAddress.Loopback,int.Parse(File.ReadAllText(Path.Combine(control,"port"))));
    other.Start();
    int seen=0;
    _=Task.Run(async()=>{try{while(true){using var peer=await other.AcceptTcpClientAsync();
        if(!answers)continue;
        Interlocked.Increment(ref seen);
        var stream=peer.GetStream();_=await stream.ReadAsync(new byte[8192]);
        await stream.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}"u8.ToArray());}}catch(Exception){}});
    File.WriteAllText(Path.Combine(control,"held"),"");
    try{
        await work;
        Expect(Launches()==2,$"reported ready after {seen} answer(s) from the other program");
        await Task.Delay(1000);
        Expect(brain.Ready,"engine did not stay ready");
    }finally{other.Stop();}
}));

try{sandbox.Delete(true);}catch(IOException){}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed==0?0:1;
