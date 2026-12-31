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
var brainType=T("Brain");
var brain=Activator.CreateInstance(brainType,true)!;
void Set(string field,object? value)=>brainType.GetField(field,Any)!.SetValue(brain,value);
// Stand in for a started engine. The process field is only read for its
// counters, and it is cleared before the brain could stop it.
// After a fault the brain lets its engine go, and after three in a row it rests. Each case here is a day of its own,
// so each begins with a healthy engine.
void Healthy(){
    Set("client",new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=server.Address});Set("startup",Task.CompletedTask);Set("process",Process.GetCurrentProcess());
    brainType.GetProperty("ActiveModel")!.SetValue(brain,"8B");
    var health=brainType.GetField("Health",Any)!.GetValue(brain)!;
    foreach(var (name,value) in new(string,object)[]{("failures",0),("rests",0),("until",default(DateTimeOffset))})health.GetType().GetField(name,Any)!.SetValue(health,value);
}
Healthy();

// Optional parameters keep their production defaults.
async Task<object?> Call(object? target,Type type,string name,params object?[] given){
    var method=type.GetMethods(Any).Single(m=>m.Name==name);
    var args=method.GetParameters().Select((p,i)=>i<given.Length?given[i]:p.DefaultValue).ToArray();
    var work=(Task)method.Invoke(target,args)!;
    await work;
    return work.GetType().GetProperty("Result")!.GetValue(work);
}
async Task<string> Outcome(Func<Task<object?>> run){
    Healthy();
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

// The router sees the names of the visible controls, so it often names one: "Cart", "Month". That is a job in this
// window. The name comes from the model, so the planner gets the person's words and not that name.
foreach(var (words,reply,want) in new[]{
    ("open my cart","{\"kind\":\"view\",\"value\":\"Cart\"}","Kind = control, Value =  }"),
    ("show me next month","{\"kind\":\"navigation\",\"value\":\"next month\"}","Kind = control, Value =  }"),
    ("open the settings menu","{\"kind\":\"view\",\"value\":\"settings\"}","Kind = view, Value = settings }"),
    ("I like the sports section","{\"kind\":\"view\",\"value\":\"sports\"}","Kind = chat"),
    ("why is the cart empty","{\"kind\":\"view\",\"value\":\"Cart\"}","Kind = chat"),
    ("don't open the cart","{\"kind\":\"view\",\"value\":\"Cart\"}","Kind = chat"),
    ("how do I get to the pricing page","{\"kind\":\"view\",\"value\":\"Pricing\"}","Kind = chat"),
    ("the month view is easier to read","{\"kind\":\"view\",\"value\":\"Month\"}","Kind = chat"),
    ("next month is my birthday","{\"kind\":\"view\",\"value\":\"next month\"}","Kind = chat"),
    ("the cart icon looks funny","{\"kind\":\"view\",\"value\":\"refresh\"}","Kind = chat"),
    ("my library is getting big","{\"kind\":\"view\",\"value\":\"library\"}","Kind = chat"),
    ("go to the opinion section","{\"kind\":\"view\",\"value\":\"refresh\"}","Kind = control, Value =  }"),
    ("month view please","{\"kind\":\"view\",\"value\":\"Month\"}","Kind = control, Value =  }"),
    ("refresh the page","{\"kind\":\"view\",\"value\":\"refresh\"}","Kind = view, Value = refresh }"),
    ("can you reload this","{\"kind\":\"navigation\",\"value\":\"reload\"}","Kind = view, Value = refresh }"),
    ("page down","{\"kind\":\"navigation\",\"value\":\"page down\"}","Kind = navigation, Value = page down }"),
    ("I can't hear what they are saying","{\"kind\":\"view\",\"value\":\"captions\"}","Kind = view, Value = captions }"),
    ("pon la siguiente","{\"kind\":\"view\",\"value\":\"next track\"}","Kind = view, Value = next track }"),
    ("this page is out of date, reload it","{\"kind\":\"view\",\"value\":\"refresh\"}","Kind = view, Value = refresh }"),
    // Only a remark. A reload would throw away what was typed into the page.
    ("this page is out of date","{\"kind\":\"view\",\"value\":\"refresh\"}","Kind = chat"),
    ("sort these by newest","{\"kind\":\"view\",\"value\":\"sort by\"}","Kind = control, Value =  }"),
    ("open the sort menu","{\"kind\":\"view\",\"value\":\"sort by\"}","Kind = view, Value = sort by }"),
    ("only show the ones with free shipping","{\"kind\":\"view\",\"value\":\"Sort by\"}","Kind = control, Value =  }"),
    ("show me the filters","{\"kind\":\"view\",\"value\":\"filters\"}","Kind = view, Value = filters }"),
    ("open my road trip playlist and shuffle it","{\"kind\":\"view\",\"value\":\"Library\"}","Kind = control, Value =  }"),
    ("go forward two months","{\"kind\":\"navigation\",\"value\":\"forward\"}","Kind = control, Value =  }"),
    ("go to page 12","{\"kind\":\"navigation\",\"value\":\"page down\"}","Kind = control, Value =  }"),
    ("go back","{\"kind\":\"navigation\",\"value\":\"back\"}","Kind = navigation, Value = back }"),
    ("search my mail for the electric bill","{\"kind\":\"search\",\"value\":\"electric bill\"}","Kind = control, Value =  }"),
    ("search the web for my mail provider","{\"kind\":\"search\",\"value\":\"mail provider\"}","Kind = search"),
    ("open the email from Sam Carter","{\"kind\":\"link\",\"value\":\"\"}","Kind = control, Value =  }"),
    ("open the orbit gallery","{\"kind\":\"site\",\"value\":\"Orbit Gallery\"}","Kind = chat"),
    ("make it warmer","{\"kind\":\"system\",\"value\":\"warmer\"}","Kind = chat"),
    ("open my cart","{\"kind\":\"view\",\"value\":\"\"}","Kind = chat")}){
    server.Reply(Text(reply),End("stop"),Done);
    saw=await Outcome(()=>Route(words));
    Check(saw.Contains(want),"route: \u201c"+words+"\u201d with "+reply,saw);
}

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

Console.WriteLine("-- remote provider path");
var remoteType=T("Remote");
var claude=Activator.CreateInstance(remoteType,"Claude","claude-sonnet-4-6",true,true,"placeholder",true)!;
string Message(string text,string reason)=>JsonSerializer.Serialize(new{content=new[]{new{type="text",text}},stop_reason=reason});
Task<object?> Claude(bool plan)=>remoteType.GetMethod("ClaudeReply",Any)!.GetParameters().Length>3
    ?Call(claude,remoteType,"ClaudeReply",new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=server.Address},Array.Empty<byte>(),default(CancellationToken),!plan)
    :Call(claude,remoteType,"ClaudeReply",new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=server.Address},Array.Empty<byte>(),default(CancellationToken));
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
        if(size!=null)await wire.ReadExactlyAsync(new byte[int.Parse(size.Split(':')[1])]);
        await Write(wire,$"HTTP/1.1 200 OK\r\nContent-Type: {(json?"application/json":"text/event-stream")}\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n");
        foreach(var part in parts)await Write(wire,$"{Encoding.UTF8.GetByteCount(part):x}\r\n{part}\r\n");
        if(hang){await wire.ReadAsync(one);left.TrySetResult();return;}
        if(!abort)await Write(wire,"0\r\n\r\n");
    }
    static async Task Write(NetworkStream wire,string text){await wire.WriteAsync(Encoding.UTF8.GetBytes(text));await wire.FlushAsync();}
    public void Dispose()=>listener.Stop();
}
