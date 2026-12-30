using System.Diagnostics;
using System.Security.Cryptography;
using DrewOrbit;

const int MB=1024*1024;
if(args is ["real",var url,var size,var lines]){
    // Speed of a real server with this code: dotnet run -- real <https address> <bytes to fetch> <connections>
    string to=Path.GetTempFileName();using var http=new HttpClient();
    using var probe=new HttpRequestMessage(HttpMethod.Head,url);long whole=(await http.SendAsync(probe)).Content.Headers.ContentLength!.Value;
    using var enough=new CancellationTokenSource();long want=long.Parse(size);var watch=Stopwatch.StartNew();long got=0;
    try{await new FastTransfer(http,url,"real",whole){Connections=int.Parse(lines)}.Run(to,0,(done,_)=>{got=done;if(done>=want)enough.Cancel();},enough.Token);}catch(OperationCanceledException){}
    Console.WriteLine($"{lines} connections: {got/1e6/watch.Elapsed.TotalSeconds:0.0} MB/s over {got/1e6:0} MB");File.Delete(to);return 0;
}
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
string box=Directory.CreateTempSubdirectory("fast-download-").FullName;
byte[] file=new byte[60*MB+12345];new Random(4).NextBytes(file);
using var server=new Server();using var client=server.Client();
int count=0;
FastTransfer New(string path="moved")=>new(client,"https://fixture.invalid/"+path,"test",file.Length){Stall=TimeSpan.FromSeconds(1),LongestPause=TimeSpan.FromMilliseconds(50),Tries=5};
string Fresh(){server.Reset(file);return Path.Combine(box,"f"+ ++count);}
bool Same(string p)=>File.ReadAllBytes(p).AsSpan().SequenceEqual(file);
bool Prefix(string p){var b=File.ReadAllBytes(p);return b.AsSpan().SequenceEqual(file.AsSpan(0,b.Length));}
void Quiet(long _,bool __){}

string p=Fresh();
Check(await New().Run(p,0,Quiet,default) && Same(p) && server.Most is >3 and <=6,$"a file arrives whole over {server.Most} connections");
Check(server.Redirects<=1,"the redirect is followed once, not for every piece");

p=Fresh();File.WriteAllBytes(p,file[..(7*MB+3)]);
Check(await New().Run(p,7*MB+3,Quiet,default) && Same(p) && server.Starts.Min()==7*MB+3,"it continues from an existing partial file");

p=Fresh();server.Mood=(n,_)=>n%3==0?"cut":null;
Check(await New().Run(p,0,Quiet,default) && Same(p),"dropped connections continue where each one stopped");

p=Fresh();server.Mood=(n,_)=>n is 2 or 5?"hang":null;
var clock=Stopwatch.StartNew();
Check(await New().Run(p,0,Quiet,default) && Same(p) && clock.ElapsedMilliseconds<8000,"a silent connection is replaced");

p=Fresh();server.Mood=(n,_)=>n is 4 or 5?"403":null;
Check(await New().Run(p,0,Quiet,default) && Same(p) && server.Redirects>=2,"an expired address is asked for again");

p=Fresh();server.Mood=(n,_)=>n is >1 and <5?"429":null;server.BytesPerSecond=4*MB;
Check(await New().Run(p,0,Quiet,default) && Same(p),"a server that says slow down is obeyed");

p=Fresh();server.Ranges=false;
Check(!await New().Run(p,0,Quiet,default) && !File.Exists(p),"a server without parts leaves nothing behind");

p=Fresh();server.Mood=(_,_)=>"404";
Exception? e=null;try{await New().Run(p,0,Quiet,default);}catch(Exception x){e=x;}
Check(e is HttpRequestException && !File.Exists(p),"a missing file ends at once");

p=Fresh();server.Mood=(n,_)=>n>3?"wrong range":null;
e=null;try{await New().Run(p,0,Quiet,default);}catch(Exception x){e=x;}
Check(e is InvalidDataException && Prefix(p),"a wrong part is refused");

p=Fresh();server.Mood=(n,_)=>n>4?"500":null;
e=null;try{await New().Run(p,0,Quiet,default);}catch(Exception x){e=x;}
Check(e is HttpRequestException && Prefix(p) && new FileInfo(p).Length>=2*MB,"a server that stays away ends the transfer and keeps the beginning");
long kept=new FileInfo(p).Length;server.Mood=null;
Check(await New().Run(p,kept,Quiet,default) && Same(p),"and the next try completes it");

p=Fresh();server.BytesPerSecond=2*MB;long seen=0;
using(var stop=new CancellationTokenSource()){
    e=null;try{await New().Run(p,0,(d,_)=>{seen=d;if(d>30*MB)stop.Cancel();},stop.Token);}catch(OperationCanceledException x){e=x;}
    Check(e!=null && Prefix(p) && new FileInfo(p).Length>20*MB,$"stopping at {seen/MB} MB keeps a true beginning of {new FileInfo(p).Length/MB} MB");
}
await Task.Delay(300);int asked=server.Requests;await Task.Delay(700);
Check(server.Requests==asked,"nothing runs on after a stop");

p=Fresh();server.BytesPerSecond=3*MB;clock.Restart();await New().Run(p,0,Quiet,default);double six=clock.Elapsed.TotalSeconds;
p=Fresh();server.BytesPerSecond=3*MB;var one=New();one.Connections=1;clock.Restart();await one.Run(p,0,Quiet,default);double single=clock.Elapsed.TotalSeconds;
Check(six<single/3,$"where each connection is limited, six take {six:0.0} s and one takes {single:0.0} s");

p=Fresh();bool waited=false;server.Mood=(n,_)=>n>2 && clock.ElapsedMilliseconds<7000?"500":null;clock.Restart();
var patient=New();patient.Tries=1000;
Check(await patient.Run(p,0,(_,w)=>waited|=w,default) && Same(p) && waited,"a long break is shown, and the download continues by itself");

// The real installer: space, checksum, partial file and final name.
server.Attach();string sha=Convert.ToHexString(SHA256.HashData(file));
Task Install(string to,string hash,Action<ModelInstaller.Progress>? r=null,string url="https://fixture.invalid/moved")=>ModelInstaller.InstallRemoteFileAsync("m","m.gguf",file.Length,hash,url,to,r,default);
p=Fresh();var stages=new List<string>();await Install(p,sha,x=>stages.Add(x.Stage));
Check(Same(p) && !File.Exists(p+".partial") && server.Most>3 && stages.Contains("Downloading") && stages.Contains("Verifying"),"the installer downloads, checks and keeps the file");
p=Fresh();e=null;try{await Install(p,new string('0',64));}catch(Exception x){e=x;}
Check(e is InvalidDataException && !File.Exists(p) && !File.Exists(p+".partial"),"a wrong checksum is refused and removed");
p=Fresh();server.Ranges=false;await Install(p,sha);Check(Same(p),"a server without parts is still used, over one connection");
p=Fresh();server.Ranges=false;File.WriteAllBytes(p+".partial",file[..MB]);await Install(p,sha);Check(Same(p),"also with an existing partial file");
p=Fresh();server.Mood=(_,_)=>"page";File.WriteAllBytes(p+".partial",file[..MB]);e=null;try{await Install(p,sha);}catch(Exception x){e=x;}
Check(e!=null && e.Message.Contains("web page") && new FileInfo(p+".partial").Length==MB,"a sign-in page leaves the partial file alone");

// Models that are already on this PC.
string root=Path.Combine(box,"mine"),other=Path.Combine(box,"other"),user=Path.Combine(box,"user");
AppPaths.UseIsolatedLocalDataRoot(root);
var places=new ModelsElsewhere.Places([other],user,null);ModelsElsewhere.Look=()=>places;
string Mine()=>Path.Combine(ModelStore.ManagedEngineRoot,"m"+ ++count+".gguf");
void Put(string path,byte[] bytes){Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllBytes(path,bytes);}
p=Mine();server.Reset(file);string theirs=Path.Combine(other,"engine",Path.GetFileName(p));Put(theirs,file);Put(p+".partial",file[..MB]);await Install(p,sha);
Check(Same(p) && server.Requests==0 && !File.Exists(p+".partial"),"a model from another Godview copy is reused without a download");
File.Delete(theirs);Check(Same(p),"and stays when that copy is deleted");
p=Mine();var bad=(byte[])file.Clone();bad[^1]^=1;theirs=Path.Combine(other,"engine",Path.GetFileName(p));Put(theirs,bad);await Install(p,sha);
Check(Same(p) && server.Requests>0 && File.ReadAllBytes(theirs).AsSpan().SequenceEqual(bad),"a damaged one is left alone and the file is downloaded");
const string Hub="https://huggingface.co/Own/Name/resolve/abc/sub/File.gguf";
foreach(var (where,name) in new[]{(Path.Combine(user,".cache","huggingface","hub","models--Own--Name","blobs",sha.ToLowerInvariant()),"a Hugging Face download"),
    (Path.Combine(user,".cache","huggingface","hub","models--Own--Name","snapshots","abc","sub","File.gguf"),"a Hugging Face download without links"),
    (Path.Combine(user,".lmstudio","models","Own","Name","sub","File.gguf"),"LM Studio")}){
    p=Mine();server.Reset(file);Put(where,file);await Install(p,sha,url:Hub);
    Check(Same(p) && server.Requests==0,"found in "+name);File.Delete(where);
}
Check(!Directory.EnumerateFiles(root,"*.reuse-*",SearchOption.AllDirectories).Any(),"no trial names remain");

// Where Godview copies are looked for.
string apps=Path.Combine(box,"apps"),me=Path.Combine(apps,"Test 2","Godview");
foreach(var d in new[]{Path.Combine(me,"LocalProfile","Drew Orbit","Models","engine"),Path.Combine(apps,"Test 1","Godview","LocalProfile","Drew Orbit","Models","engine"),
    Path.Combine(apps,"Flat","LocalProfile","Drew Orbit","Models","voice"),Path.Combine(apps,"Unrelated","docs"),Path.Combine(box,"appdata","Drew Orbit","Models","engine")})Directory.CreateDirectory(d);
var found=ModelsElsewhere.Godviews(Path.Combine(me,"LocalProfile","Drew Orbit","Models"),Path.Combine(box,"appdata"),me+Path.DirectorySeparatorChar).Select(f=>Path.GetRelativePath(box,f)).ToArray();
Check(found.Length==3 && found[0].StartsWith("appdata") && found.Any(f=>f.Contains("Test 1")) && found.Any(f=>f.Contains("Flat")),"the installed app and copies beside this one are found, this one is not");

// What is shown.
var meter=new TransferMeter();for(int i=0;i<=20;i++)meter.Add(1_000_000_000L+i*4_000_000L,i*500);
Check(meter.Describe(1_080_000_000,14_074_000_992)=="1.08 of 14.07 GB · 8.0 MB/s · about 28 min left",meter.Describe(1_080_000_000,14_074_000_992));
meter.Add(5,11_000);Check(meter.Describe(5,31_227_265)=="0 of 31 MB","no speed is claimed before it is known");
Check(TransferMeter.Left(30)=="less than a minute left" && TransferMeter.Left(3900)=="about 1 h 5 min left" && TransferMeter.Left(7200)=="about 2 h left","time left is plain");
var lines2=new List<string>();
await new LocalModelSetup("Manual","4B",LocalModelSetup.Scope.Model).Run((step,report,ct)=>{
    report(new("model-4B.gguf",2_000_000_000,2_497_281_664));report(new("model-4B.gguf",0,2_497_281_664,"Verifying"));report(new("vision-4B.gguf",100_000_000,453_974_304));return Task.CompletedTask;},lines2.Add,default);
Check(lines2.Contains("1/1 · 4B · Downloading · 2.00 of 2.95 GB") && lines2[^1]=="1/1 · 4B · Downloading · 2.60 of 2.95 GB","both files of a model count as one");
Directory.Delete(box,true);
Console.WriteLine(passed+" checks passed.");return 0;
