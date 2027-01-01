using System.Collections;
using System.Diagnostics;
using System.Net;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
using DrewOrbit;

// Drives the built application's own Brain, Intent, Operator, MoodIntent and
// Remote code against a loopback server that replays llama-server streams.
// No model, runtime, GPU, provider key or user profile is used.
const BindingFlags Any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
var app=typeof(Desktop).Assembly;
Type T(string name)=>app.GetType("DrewOrbit."+name,true)!;
var profile=Path.Combine(Path.GetTempPath(),"godview-truncated-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(profile);
T("AppPaths").GetMethod("UseIsolatedLocalDataRoot",Any)!.Invoke(null,[profile]);

int passed=0,failed=0;
void Check(bool ok,string name,string saw){
    Console.WriteLine((ok?"PASS ":"FAIL ")+name+(ok?"":"\n     saw: "+saw));
    if(ok)passed++;else failed++;
}

using var server=new Loopback();
using var http=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=server.Address};
var brainType=T("Brain");
var brain=Activator.CreateInstance(brainType,true)!;
void Set(string field,object? value)=>brainType.GetField(field,Any)!.SetValue(brain,value);
// Stand in for a started engine. The process field is only read for its
// counters, and it is cleared before the brain could stop it.
Set("client",http);Set("startup",Task.CompletedTask);Set("process",Process.GetCurrentProcess());
brainType.GetProperty("ActiveModel")!.SetValue(brain,"8B");

// Optional parameters keep their production defaults.
async Task<object?> Call(object? target,Type type,string name,params object?[] given){
    var method=type.GetMethods(Any).Single(m=>m.Name==name);
    var args=method.GetParameters().Select((p,i)=>i<given.Length?given[i]:p.DefaultValue).ToArray();
    var work=(Task)method.Invoke(target,args)!;
    await work;
    return work.GetType().GetProperty("Result")!.GetValue(work);
}
async Task<string> Outcome(Func<Task<object?>> run){
    try{return "returned: "+await run();}
    catch(Exception e){return e.GetType().Name+": "+e.Message;}
}
int History()=>((ICollection)brainType.GetField("history",Any)!.GetValue(brain)!).Count;
void Forget()=>((IList)brainType.GetField("history",Any)!.GetValue(brain)!).Clear();
Task<object?> Chat(CancellationToken token=default,Action<string>? stream=null)=>Call(brain,brainType,"Ask","Tell me about Paris",null,stream??(_=>{}),token);
Task<object?> Route(string words)=>Call(null,T("Intent"),"Resolve",brain,words,"","",default(CancellationToken));
Task<object?> Step()=>Call(null,T("Operator"),"PlanStep",brain,"archive the report","","1 Button Archive\n2 Button Delete",null,new List<string>(),default(CancellationToken));
Task<object?> Cards()=>Call(brain,brainType,"LocalCards","Pick","the red car","AAAA",default(CancellationToken));
Task<object?> Mood()=>Call(null,T("MoodIntent"),"Resolve",brain,"kick in the angry look",false,default(CancellationToken));

static string Text(string s)=>"data: "+JsonSerializer.Serialize(new{choices=new[]{new{finish_reason=(string?)null,index=0,delta=new{content=s}}}})+"\n\n";
static string End(string reason)=>"data: "+JsonSerializer.Serialize(new{choices=new[]{new{finish_reason=reason,index=0,delta=new{}}},timings=new{predicted_n=4,predicted_ms=20}})+"\n\n";
const string Done="data: [DONE]\n\n";
const string Failure="data: {\"error\":{\"code\":500,\"message\":\"context failure\",\"type\":\"server_error\"}}\n\n";
const string Action="{\"action\":\"click\",\"value\":\"1\",\"x\":0,\"y\":0}";
const string Search="{\"kind\":\"search\",\"value\":\"winter tires\"}";
bool Rejected(string saw)=>saw.StartsWith("IncompleteReplyException") && saw.Contains("cut off");

Console.WriteLine("-- complete replies still work");
server.Reply(Text("Paris is "),Text("in France."),End("stop"),Done);
var saw=await Outcome(()=>Chat());
Check(saw=="returned: Paris is in France."&&History()==1,"chat: finish_reason=stop is returned unchanged and remembered",saw);
Forget();
server.Reply(Text(Action),End("stop"),Done);
saw=await Outcome(Step);
Check(saw=="returned: "+Action,"plan: a complete step is returned",saw);
// Dropping just the compact middle event changes a valid target 12 into another valid target 2.
server.Reply(Text("{\"action\":\"click\",\"value\":\""),Text("1").Replace("data: ","data:"),
    Text("2\",\"x\":0,\"y\":0}"),"data:{\"choices\":[{\"finish_reason\":\"stop\"}]}\n\n",Done);
saw=await Outcome(Step);
Check(saw=="returned: "+Action.Replace("\"1\"","\"12\""),"plan: compact target fragment survives a standalone finish",saw);
// Some engines send one more empty piece after the end.
foreach(var extra in new[]{Text(""),"data: {\"choices\":[{\"delta\":{},\"finish_reason\":\"length\"}]}\n\n","data: {\"choices\":[{\"delta\":null}]}\n\n"}){
    server.Reply(Text(Action),End("stop"),extra,Done);
    saw=await Outcome(Step);
    Check(saw=="returned: "+Action,"plan: an empty piece after the end is ignored",saw);
}
server.Reply(Text(Action),End("stop"),Text("2"),Done);
saw=await Outcome(Step);
Check(!saw.StartsWith("returned"),"plan: more text after the end is refused",saw);
server.Reply(Text(Action),End("tool_calls"),Done);
saw=await Outcome(Step);
Check(saw=="returned: "+Action,"plan: finish_reason=tool_calls is a legitimate stop",saw);
server.Reply(Text(Search),End("stop"),Done);
saw=await Outcome(()=>Route("search the web for winter tires"));
Check(saw.Contains("Kind = search")&&saw.Contains("winter tires"),"route: a complete search is accepted",saw);

Console.WriteLine("-- finish_reason=length followed by [DONE]");
server.Reply(Text("Paris is the capital of Fra"),End("length"),Done);
saw=await Outcome(()=>Chat());
Check(saw.StartsWith("returned: Paris is the capital of Fra")&&saw.Contains("cut off"),"chat: a length-limited answer is shown and marked as cut off",saw);
var remembered=string.Join("|",((IEnumerable)brainType.GetField("history",Any)!.GetValue(brain)!).Cast<object>());
Check(remembered.Contains("capital of Fra")&&!remembered.Contains("cut off"),"chat: the marker is not fed back to the model as its own words",remembered);
Forget();
var painted=new List<string>();
server.Reply(Text("Paris is the capital of Fra"),End("length"),Done);
await Outcome(()=>Chat(default,painted.Add));
Check(painted.LastOrDefault()?.Contains("cut off")==true,"chat: the last text sent to the window carries the marker",painted.LastOrDefault()??"nothing");
Forget();
server.Reply(Text(Action),End("length"),Done);
saw=await Outcome(Step);
Check(Rejected(saw),"plan: a length-limited step is rejected even when its JSON parses",saw);
server.Reply(Text("{\"action\":\"type\",\"value\":\"Dear"),End("length"),Done);
saw=await Outcome(Step);
Check(Rejected(saw),"plan: a half-written step is rejected with the reason",saw);
server.Reply(Text(Search+" "),End("length"),Done);
saw=await Outcome(()=>Route("search the web for winter tires"));
Check(Rejected(saw),"route: a length-limited search never becomes an intent",saw);
server.Reply(Text("{\"kind\":\"art\",\"value\":\"a castle on"),End("length"),Done);
saw=await Outcome(()=>Route("draw a castle on a hill at dawn"));
Check(Rejected(saw),"image request: a half-written prompt is rejected with the reason",saw);
server.Reply(Text("{\"index\":1,\"title\":\"Red car\"}"),End("length"),Done);
saw=await Outcome(Cards);
Check(Rejected(saw),"thumbnail choice: a length-limited choice is rejected",saw);
server.Reply(Text("{\"choice\":\"on\"}"),End("length"),Done);
saw=await Outcome(Mood);
Check(saw=="returned: Clarify","mood: a length-limited choice asks instead of switching",saw);

Console.WriteLine("-- streams without a normal ending");
foreach(var (name,parts,abort) in new (string,string[],bool)[]{
    ("closed with no final record",[Text(Action)],false),
    ("connection dropped mid-stream",[Text(Action)],true),
    ("[DONE] with no finish_reason",[Text(Action),Done],false),
    ("error object after content",[Text(Action),Failure],false),
    ("error object then [DONE]",[Text(Action),Failure,Done],false),
    ("error with choices, as routers send it",[Text(Action),"data: {\"error\":{\"code\":502,\"message\":\"upstream\"},\"choices\":[{\"index\":0,\"delta\":{\"content\":\"\"},\"finish_reason\":\"error\"}]}\n\n",Done],false),
    ("content_filter",[Text(Action),End("content_filter"),Done],false),
    ("malformed record",[Text(Action),"data: {\"choices\":[{\"del\n\n"],false)}){
    server.Reply(parts,abort);
    saw=await Outcome(Step);
    Check(!saw.StartsWith("returned")&&!saw.StartsWith("KeyNotFound"),"plan: "+name+" is rejected",saw);
}
server.Reply([Text("Paris is"),Failure],false);
saw=await Outcome(()=>Chat());
Check(saw.StartsWith("IOException")&&saw.Contains("error")&&History()==0,"chat: a server error mid-reply is reported and not remembered",saw);
server.Reply([Text("Paris is")],true);
saw=await Outcome(()=>Chat());
Check(!saw.StartsWith("returned")&&History()==0,"chat: a dropped connection is not remembered as an answer",saw);
using(var stop=new CancellationTokenSource()){
    server.Hang(Text("Paris is"));
    saw=await Outcome(()=>Chat(stop.Token,_=>stop.Cancel()));
    Check(saw.Contains("Canceled")&&History()==0,"chat: cancelling mid-stream returns no answer",saw);
    Check(await server.Left.WaitAsync(TimeSpan.FromSeconds(5)).ContinueWith(t=>t.IsCompletedSuccessfully),"chat: cancelling closes the connection so the server can stop","still connected");
}

Console.WriteLine("-- local prompt and incremental delivery");
Forget();
const string page="page with Password field, 2027-01-01, 20261231, password: ";
const string fake="SyntheticValueQ41";
server.Reply(Text("Page received."),End("stop"),Done);
var request=server.CaptureNext();
saw=await Outcome(()=>Call(brain,brainType,"Ask",page+fake,null,(Action<string>)(_=>{}),default(CancellationToken)));
bool redacted=false;
if(request.IsCompletedSuccessfully){
    using var payload=JsonDocument.Parse(await request);
    var user=payload.RootElement.GetProperty("messages").EnumerateArray().Last();
    redacted=user.GetProperty("role").GetString()=="user" &&
        user.GetProperty("content").GetString()==page+"[private]" &&
        !payload.RootElement.GetRawText().Contains(fake,StringComparison.Ordinal);
}
Check(redacted && saw=="returned: Page received.","local request keeps the field label and dates and replaces only the password value",saw);
Forget();

// The next SSE event waits for the previous complete-word preview. The final
// event cannot rescue a missing preview, even on a slow machine.
var firstWord=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var nextWords=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var previews=new System.Collections.Concurrent.ConcurrentQueue<string>();
server.Reply(Text("Paris is"),Text(" in Fra"),Text("nce."),End("stop"),Done);
server.PauseAfter(firstWord.Task,nextWords.Task);
saw=await Outcome(()=>Chat(stream:text=>{
    previews.Enqueue(text);
    if(text=="Paris")firstWord.TrySetResult();
    if(text=="Paris is in")nextWords.TrySetResult();
}));
Check(!server.PreviewTimeout && previews.Take(2).SequenceEqual(new[]{"Paris","Paris is in"}) &&
    previews.LastOrDefault()=="Paris is in France." && saw=="returned: Paris is in France.",
    "local stream delivers complete words before the final reply",string.Join(" | ",previews)+" / "+saw);
Forget();

Console.WriteLine("-- remote provider path");
var remoteType=T("Remote");
var claude=Activator.CreateInstance(remoteType,"Claude","claude-sonnet-4-6",true,true,"placeholder")!;
string Message(string text,string reason)=>JsonSerializer.Serialize(new{content=new[]{new{type="text",text}},stop_reason=reason});
Task<object?> Claude(bool plan)=>Call(claude,remoteType,"ClaudeReply",http,
    new List<object>{new {role="user",content="Tell me about Paris"}},default(CancellationToken),!plan);
server.Json(Message("Paris is in France.","end_turn"));
saw=await Outcome(()=>Claude(false));
Check(saw=="returned: Paris is in France.","Messages API: end_turn is complete",saw);
server.Json(Message(Action,"tool_use"));
saw=await Outcome(()=>Claude(true));
Check(saw=="returned: "+Action,"Messages API: tool_use is a legitimate stop",saw);
server.Json(Message("Paris is the capital of Fra","max_tokens"));
saw=await Outcome(()=>Claude(false));
Check(saw.StartsWith("returned: Paris is the capital of Fra")&&saw.Contains("cut off"),"Messages API: a max_tokens answer is marked as cut off",saw);
server.Json(Message(Action,"max_tokens"));
saw=await Outcome(()=>Claude(true));
Check(Rejected(saw),"Messages API: a max_tokens step is rejected",saw);

Set("process",null);Set("client",null);
((IDisposable)brain).Dispose();
try{Directory.Delete(profile,true);}catch(IOException){}
Console.WriteLine($"{passed} passed, {failed} failed.");
return failed==0?0:1;

// One queued response per request. Raw sockets allow an unclean disconnect.
sealed class Loopback:IDisposable
{
    readonly TcpListener listener=new(IPAddress.Loopback,0);
    string[] parts=[];
    TaskCompletionSource<byte[]>? capture;
    Task[] pauses=[];
    internal bool PreviewTimeout {get;private set;}
    internal Task<byte[]> CaptureNext()=>(capture=new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
    internal void PauseAfter(params Task[] signals){pauses=signals;PreviewTimeout=false;}
    bool abort,hang,json;
    TaskCompletionSource left=new();
    internal Uri Address {get;}
    internal Task Left=>left.Task;
    internal Loopback(){
        listener.Start();
        Address=new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/");
        _=Serve();
    }
    internal void Reply(params string[] parts)=>Reply(parts,false);
    internal void Reply(string[] parts,bool abort){this.parts=parts;this.abort=abort;hang=json=false;}
    internal void Hang(params string[] parts){this.parts=parts;hang=true;json=abort=false;left=new(TaskCreationOptions.RunContinuationsAsynchronously);}
    internal void Json(string body){parts=[body];json=true;hang=abort=false;}
    async Task Serve(){
        while(true){
            TcpClient connection;
            try{connection=await listener.AcceptTcpClientAsync();}catch(Exception){return;}
            using(connection)try{await Answer(connection.GetStream());}catch(IOException){left.TrySetResult();}
        }
    }
    async Task Answer(NetworkStream wire){
        var head=new StringBuilder();
        var one=new byte[1];
        while(!head.ToString().EndsWith("\r\n\r\n")){
            if(await wire.ReadAsync(one)==0)return;
            head.Append((char)one[0]);
        }
        var size=head.ToString().Split("\r\n").FirstOrDefault(l=>l.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase));
        var body=size==null?Array.Empty<byte>():new byte[int.Parse(size.Split(':')[1])];
        if(body.Length>0)await wire.ReadExactlyAsync(body);
        var pending=capture;capture=null;
        pending?.TrySetResult(body);
        var gates=pauses;pauses=[];
        await Write(wire,$"HTTP/1.1 200 OK\r\nContent-Type: {(json?"application/json":"text/event-stream")}\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n");
        int index=0;
        foreach(var part in parts){
            await Write(wire,$"{Encoding.UTF8.GetByteCount(part):x}\r\n{part}\r\n");
            if(index<gates.Length){
                try{await gates[index].WaitAsync(TimeSpan.FromSeconds(3));}
                catch(TimeoutException){PreviewTimeout=true;}
                // Give the 42 ms progress coalescer a separate frame.
                await Task.Delay(100);
            }
            index++;
        }
        if(hang){await wire.ReadAsync(one);left.TrySetResult();return;}
        if(!abort)await Write(wire,"0\r\n\r\n");
    }
    static async Task Write(NetworkStream wire,string text){await wire.WriteAsync(Encoding.UTF8.GetBytes(text));await wire.FlushAsync();}
    public void Dispose()=>listener.Stop();
}
