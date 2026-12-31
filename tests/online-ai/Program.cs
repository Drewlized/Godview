using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;

// Usage: online-ai <built app folder>
// What goes to the online AI and what stays on this PC. Both sides are stand-ins: no key, no internet, no model, no money.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string folder=Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(n=>Path.Combine(folder,n)).First(File.Exists));
const BindingFlags any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
// Only Windows can say how long the PC slept. Here it never did.
if(!OperatingSystem.IsWindows())app.GetType("DrewOrbit.EngineRest",true)!.GetField("AsleepMs",any)!.SetValue(null,(Func<long>)(()=>0));
string data=Directory.CreateTempSubdirectory("online-ai").FullName;
app.GetType("DrewOrbit.AppPaths",true)!.GetMethod("UseIsolatedLocalDataRoot",any)!.Invoke(null,[data]);
Type T(string name)=>app.GetType("DrewOrbit."+name,true)!;
var brainType=T("Brain");var remoteType=T("Remote");var brain=Activator.CreateInstance(brainType,true)!;
void Set(string field,object? value)=>brainType.GetField(field,any)!.SetValue(brain,value);
const string secret="sk-test-0123456789";
object Remote(bool windows,string model="gpt-6.1-terra",string provider="OpenAI",bool talks=true)=>Activator.CreateInstance(remoteType,provider,model,true,windows,secret,talks)!;
var online=new Line("online");var local=new Line("local");
remoteType.GetField("Wire",any)!.SetValue(null,(Func<HttpMessageHandler>)(()=>new Pass(online)));
List<nint> judged=[],hidden=[];
void Start(object? remote,bool? share){
    online.Seen.Clear();local.Seen.Clear();online.Status=HttpStatusCode.OK;
    Set("client",new HttpClient(new Pass(local)){BaseAddress=new("http://local.test/")});Set("startup",Task.CompletedTask);Set("process",Process.GetCurrentProcess());
    brainType.GetProperty("ActiveModel",any)!.SetValue(brain,"8B");brainType.GetProperty("Model",any)!.SetValue(brain,"8B");
    brainType.GetMethod("Use",any)!.Invoke(brain,[remote]);
    Set("MayShare",share==null?null:(Func<nint,bool,CancellationToken,Task<bool>>)((h,_,_)=>{judged.Add(h);return Task.FromResult(share.Value && !hidden.Contains(h));}));
}
async Task<string?> Run(string name,params object?[] given){
    var m=brainType.GetMethods(any).Single(x=>x.Name==name);
    var all=m.GetParameters().Select((p,i)=>i<given.Length?given[i]:p.HasDefaultValue?p.DefaultValue:default(CancellationToken)).ToArray();
    try{return await (Task<string>)m.Invoke(brain,all)!;}catch(Exception e){return e.GetType().Name+": "+e.Message;}
}
object? Seen(nint window=1)=>brainType.GetMethod("Judge",any)!.Invoke(brain,[window,false,CancellationToken.None]);
Action<string> quiet=_=>{};string picture=Convert.ToBase64String([255,216,255,217]);
Task<string?> Talk(string q="Tell me about Paris")=>Run("Ask",q,null,quiet);
Task<string?> Look()=>Run("Ask","What is in this window?",picture,quiet,CancellationToken.None,Seen());
Task<string?> Plan()=>Run("Plan","Return JSON.","Window: Secret letter",null);

Start(null,true);
var first=await Talk();if(first!="local")Console.WriteLine("  saw "+first);
Check(first=="local" && online.Seen.Count==0,"off: everything stays on this PC");
Start(Remote(false),true);
Check(await Talk()=="online" && local.Seen.Count==0,"on: talk goes to the chosen model");
Check(online.Seen[0].Host=="api.openai.com" && online.Seen[0].Key=="Bearer "+secret && !online.Seen[0].Body.Contains(secret),"the key is only in the header, only to that service");
using(var body=JsonDocument.Parse(online.Seen[0].Body)){
    var b=body.RootElement;
    Check(b.GetProperty("model").GetString()=="gpt-6.1-terra" && b.GetProperty("reasoning_effort").GetString()=="none" && !b.GetProperty("store").GetBoolean() && b.TryGetProperty("max_completion_tokens",out _) && !b.TryGetProperty("max_tokens",out _),"Terra gets the settings it knows");
}
CancellationTokenSource request=new();
string about="Open the letter";
Task<string?> Help()=>Run("Help","Return JSON.","Window: Secret letter",picture,request.Token,about,Seen());
Start(Remote(false),true);
Check(await Look()=="local" && online.Seen.Count==0,"without the second switch a picture stays here");
Check(await Help()==null && online.Seen.Count==0,"without the second switch a stuck step stays here");
foreach(bool? share in new bool?[]{false,null}){
    Start(Remote(true),share);
    Check(await Look()=="local" && await Help()==null && online.Seen.Count==0,$"a window that {(share==null?"nobody can judge":"is private")} stays here");
}
Start(Remote(true,talks:false),true);
Check(await Talk()=="local" && await Look()=="local" && online.Seen.Count==0,"without the first switch questions stay here");
Check(await Help()=="online" && online.Seen.Count==1 && online.Seen[0].Body.Contains("json_object") && online.Seen[0].Body.Contains("\"reasoning_effort\":\"low\""),"a stuck step is asked with a little thinking");
await Help();await Help();
Check(await Help()==null && online.Seen.Count==3,"at most three for one request");
request=new();Check(await Help()=="online","the next request has its own three");
Start(Remote(true),true);
Check(await Look()=="online" && local.Seen.Count==0,"with both switches a question about the window goes out");
Check(await Plan()=="local","the AI on this PC plans first");
Start(Remote(true),true);
Check(await Run("Route","Sort it.","Window: Secret letter")=="local" && online.Seen.Count==0,"sorting a request stays here");
Check(await Run("Short","Which one?",null,"root ::= [0-9]+",4)=="local" && online.Seen.Count==0,"picking a button stays here");
foreach(var status in new[]{HttpStatusCode.Unauthorized,HttpStatusCode.TooManyRequests,HttpStatusCode.InternalServerError}){
    Start(Remote(true),true);online.Status=status;
    Check(await Talk()=="local" && online.Seen.Count==1,$"after {(int)status} this PC answers, and it is asked only once");
    Check((string?)brainType.GetField("CloudNotice",any)!.GetValue(brain)=="Unavailable","and the window says so");
}
Start(Remote(true),false);
await Look();await Talk("And now?");
Check(!online.Seen[^1].Body.Contains("What is in this window"),"what this PC saw isn't told to the online AI later");
Start(Remote(false),true);
await Talk("My first question");online.Status=HttpStatusCode.InternalServerError;await Talk("My second question");
Check(local.Seen[^1].Body.Contains("My first question"),"this PC knows what was said before when it takes over");
string? Effort(string m,bool plan)=>(string?)remoteType.GetMethod("Effort",any)!.Invoke(null,[m,plan]);
Check(Effort("gpt-6.1-terra",true)=="low" && Effort("gpt-6.1-sol",false)=="low" && Effort("gpt-4.1",false)==null,"only models that know it get the setting");
var budget=T("OnlineBudget");
double Spent(){var b=budget.GetMethod("Read",any)!.Invoke(null,null)!;return (double)b.GetType().GetProperty("Spent")!.GetValue(b)!;}
double before=Spent();Start(Remote(false),true);await Talk();
Check(Math.Abs(Spent()-before-(1000*1+200*5)/1e6)<1e-9,"the cost is reckoned from what the service says was used");
online.Status=HttpStatusCode.Unauthorized;before=Spent();await Talk();Check(Spent()==before,"a refused question costs nothing");
budget.GetMethod("SetLimit",any)!.Invoke(null,[0.0001]);Start(Remote(true),true);
Check(await Talk()=="local" && await Help()==null && online.Seen.Count==0,"after the monthly limit everything stays here");
budget.GetField("Today",any)!.SetValue(null,(Func<DateTime>)(()=>DateTime.Now.AddMonths(1)));
Check(await Talk()=="online" && Spent()<.01,"a new month begins at zero");
Check(Directory.GetFiles(data,"*",SearchOption.AllDirectories).All(f=>!File.ReadAllText(f).Contains(secret)),"no file holds the key");
bool Stuck(string json,string[] steps,bool? changed,bool missing=false)=>(bool)T("Operator").GetMethod("StuckOn",any)!.Invoke(null,[json,steps.ToList(),changed,(Func<string,string,bool>)((_,_)=>missing),(Func<string,string>)(v=>"Click "+v)])!;
const string click="{\"action\":\"click\",\"value\":\"4\"}";
Check(!Stuck(click,[],null) && !Stuck(click,["Click 3"],true) && !Stuck("{\"action\":\"done\"}",["Click 3"],false),"a plain next step isn't stuck");
Check(Stuck("{\"action\":\"stop\",\"value\":\"no\"}",[],null) && Stuck("nonsense",[],null) && Stuck(click,[],null,true) && Stuck(click,["Click 4"],true) && Stuck(click,["Click 3"],false),"nothing fits, not in the list, the same again, or nothing changed: stuck");
budget.GetMethod("SetLimit",any)!.Invoke(null,[5d]);
// A password in the question or the request.
foreach(string words in new[]{"My password is hunter2horse. Is that strong?","my pin is 4471, is it easy to guess","Is sk-proj-abcdefghijklmnop1234 a valid key?","my card number is 4111 1111 1111 1111"}){
    Start(Remote(true),true);about=words;
    Check(await Talk(words)=="local" && await Run("Ask",words,picture,quiet,CancellationToken.None,Seen())=="local" && await Run("InspectDisplays","Screens.\nUser question: "+words,picture,quiet,CancellationToken.None,words,Seen())=="local" && await Help()==null && online.Seen.Count==0,"stays here: "+words);
    await Talk("And now?");Check(online.Seen.Count==1 && !online.Seen[0].Body.Contains(words[^12..]),"and it isn't told later either");
}
about="Open the letter";
Start(Remote(true),true);
Check(await Talk("How do I pick a strong password?")=="online" && await Run("InspectDisplays","Order 12345678 on screen.\nUser question: What is this?",picture,quiet,CancellationToken.None,"What is this?",Seen())=="online","an ordinary question still goes out");
// The window in the picture counts, not the one in front later.
Start(Remote(true),true);hidden=[7];var secretView=Seen(7);var plainView=Seen(1);
Check(await Run("Ask","What is this?",picture,quiet,CancellationToken.None,secretView)=="local" && online.Seen.Count==0,"a private window in the picture stays here");
hidden=[];Check(await Run("Ask","What is this?",picture,quiet,CancellationToken.None,secretView)=="local" && online.Seen.Count==0,"also when it is no longer private at sending");
hidden=[1];Check(await Run("Ask","What is this?",picture,quiet,CancellationToken.None,plainView)=="local" && online.Seen.Count==0,"a window that became private before sending stays here");
hidden=[];judged.Clear();Check(await Run("Ask","What is this?",picture,quiet,CancellationToken.None,Seen(5))=="online" && judged.SequenceEqual([5,5]),"judged when the picture is taken and again before sending");
Check(await Run("Ask","What is this?",picture,quiet)=="local","a picture nobody judged stays here");
// What the helper gets of a job over several windows.
var job=Activator.CreateInstance(T("LongTask"),any|BindingFlags.CreateInstance|BindingFlags.OptionalParamBinding,null,[Type.Missing],null)!;
void On(nint window,string did){T("LongTask").GetMethod("Shown",any)!.Invoke(job,["Target: x",window]);T("LongTask").GetMethod("Did",any)!.Invoke(job,["type",did]);}
On(1,"Type “salary 5100”");On(2,"Click “New”");
var log=(List<string>)T("LongTask").GetMethod("LogOf",any)!.Invoke(job,[(nint)2])!;
Check(log.Count==2 && log[0]=="1 earlier step in other windows, done." && log[1]=="Click “New”","steps in other windows are only counted");
Check(!((string)T("Operator").GetMethod("OnlyThis",any)!.Invoke(null,["Target: Note\r\nOpen windows: Bank | Diary\r\n1 Button Save"])!).Contains("Bank"),"the titles of other windows are left out");
// A spending file that can't be read.
string ledger=Directory.GetFiles(data,"online-spending.json",SearchOption.AllDirectories).Single();
foreach(string broken in new[]{"{\"Month\":\"20","","null","{\"Limit\":5}","{\"Month\":\"2026-12\",\"Limit\":5}"}){
    File.WriteAllText(ledger,broken);budget.GetField("book",any)!.SetValue(null,null);Start(Remote(true),true);
    Check(await Talk()=="local" && await Help()==null && online.Seen.Count==0 && File.ReadAllText(ledger)==broken,"nothing costs money after a damaged file: "+broken);
    Check((string?)brainType.GetField("CloudNotice",any)!.GetValue(brain)=="set your monthly limit again","and it says what to do");
}
budget.GetMethod("SetLimit",any)!.Invoke(null,[1d]);Check(await Talk()=="online","with a new limit it goes on");
File.Delete(ledger);budget.GetField("book",any)!.SetValue(null,null);Check(await Talk()=="online","without a file it begins as new");
string old=Path.Combine(Path.GetDirectoryName(ledger)!,"provider.dat");File.WriteAllText(old,"x");
remoteType.GetMethod("Forget",any)!.Invoke(null,["OpenAI"]);Check(!File.Exists(old),"the key file of older versions goes too");
Directory.Delete(data,true);
Check(!Remote(true).ToString()!.Contains(secret),"the key is in no text about the connection");
Console.WriteLine($"{passed} passed, {failed} failed.");
Environment.Exit(failed==0?0:1);

sealed record Sent(string Host,string Key,string Body);
sealed class Line(string says){
    internal readonly List<Sent> Seen=[];internal HttpStatusCode Status=HttpStatusCode.OK;
    internal HttpResponseMessage Answer()=>Status!=HttpStatusCode.OK?new(Status):new(Status){Content=new StringContent(
        "data: "+JsonSerializer.Serialize(new{choices=new[]{new{delta=new{content=says},finish_reason=(string?)null}}})+"\n\ndata: {\"choices\":[{\"delta\":{},\"finish_reason\":\"stop\"}]}\n\ndata: {\"choices\":[],\"usage\":{\"prompt_tokens\":1000,\"completion_tokens\":200}}\n\ndata: [DONE]\n\n",Encoding.UTF8,"text/event-stream")};
}
sealed class Pass(Line line):HttpMessageHandler{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken t){
        lock(line.Seen)line.Seen.Add(new(r.RequestUri!.Host,r.Headers.Authorization?.ToString()??"",r.Content==null?"":r.Content.ReadAsStringAsync(t).Result));
        await Task.Yield();return line.Answer();
    }
}
