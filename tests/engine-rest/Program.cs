using System.Net;
using DrewOrbit;

// No argument checks the rules. With the address of a running llama-server that
// was started with --sleep-idle-seconds 2, it checks the real engine as well.
static void Check(bool ok,string name){
    if(!ok)throw new Exception(name);
    Console.WriteLine("PASS "+name);
}
const long Small=2951255968,Large=14074000992; // 4B and 27B with their vision files.
Check(EngineRest.Room(Small,true,()=>8000,()=>0) && !EngineRest.Room(Small,true,()=>5800,()=>99999),"4B wakes on the card only with 3 GB to spare");
Check(!EngineRest.Room(Large,true,()=>15000,()=>99999),"27B stays asleep on a 16 GB card");
Check(!EngineRest.Room(Small,true,()=>null,()=>99999) && !EngineRest.Room(Small,false,()=>99999,()=>null),"unknown free memory means no");
Check(EngineRest.Room(Small,false,()=>0,()=>4900) && !EngineRest.Room(Small,false,()=>99999,()=>4800),"a model in normal memory needs 2 GB to spare");
Check(!EngineRest.Room(0,true,()=>99999,()=>99999),"an unknown size means no");

async Task<(bool woke,string[] calls,int asked)> Try(string props,bool room,HttpStatusCode code=HttpStatusCode.OK,Exception? error=null){
    var server=new Fake(props,code,error);int asked=0;
    using var http=new HttpClient(server){BaseAddress=new Uri("http://127.0.0.1:1/")};
    bool woke=await EngineRest.Wake(http,()=>{asked++;return room;},default);
    return (woke,server.Calls.ToArray(),asked);
}
var resting=await Try("{\"is_sleeping\":true}",true);
Check(resting.woke && resting.calls.SequenceEqual(["GET /props","POST /tokenize"]),"a resting model is woken once");
var tightNow=await Try("{\"is_sleeping\":true}",false);
Check(!tightNow.woke && tightNow.calls.Length==1,"too little free memory leaves it asleep");
var active=await Try("{\"is_sleeping\":false}",true);
Check(!active.woke && active.calls.Length==1 && active.asked==0,"an active model is left alone, without checking memory");
foreach(string odd in new[]{"{}","{\"is_sleeping\":\"true\"}","not json","[]"})
    Check(!(await Try(odd,true)).woke,"unexpected answer: "+odd);
Check(!(await Try("{}",true,HttpStatusCode.ServiceUnavailable)).woke,"a loading engine is left alone");
Check(!(await Try("{}",true,error:new HttpRequestException())).woke && !(await Try("{}",true,error:new ObjectDisposedException("client"))).woke,"a closed engine is not an error");

if(args.Length==1){
    using var http=new HttpClient{BaseAddress=new Uri(args[0])};
    async Task<bool> Asleep()=>(await http.GetStringAsync("props")).Contains("\"is_sleeping\":true");
    async Task Until(bool asleep,int seconds){
        for(int i=0;i<seconds*10;i++){if(await Asleep()==asleep)return;await Task.Delay(100);}
        throw new Exception("engine did not "+(asleep?"rest":"wake"));
    }
    await Until(true,15);
    Check(!await EngineRest.Wake(http,()=>false,default) && await Asleep(),"real engine: stays asleep without room");
    var clock=System.Diagnostics.Stopwatch.StartNew();
    Check(await EngineRest.Wake(http,()=>true,default) && !await Asleep(),$"real engine: wakes in {clock.ElapsedMilliseconds} ms");
    await Task.Delay(1200);
    Check(!await Asleep(),"real engine: stays awake after waking");
    Check(!await EngineRest.Wake(http,()=>throw new Exception("asked"),default),"real engine: an active model is left alone");
    await Until(true,6);
    Check(true,"real engine: rests again by itself");
    var two=await Task.WhenAll(EngineRest.Wake(http,()=>true,default),EngineRest.Wake(http,()=>true,default),
        Ask());
    Check(two.Any(x=>x) && !await Asleep(),"real engine: a question during waking is answered");
    async Task<bool> Ask(){
        using var body=new StringContent("{\"prompt\":\"Once\",\"n_predict\":4}",System.Text.Encoding.UTF8,"application/json");
        using var reply=await http.PostAsync("completion",body);
        reply.EnsureSuccessStatusCode();return true;
    }
}

sealed class Fake(string props,HttpStatusCode code,Exception? error):HttpMessageHandler{
    internal readonly List<string> Calls=new();
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
        Calls.Add(request.Method+" "+request.RequestUri!.AbsolutePath);
        if(error!=null)throw error;
        return Task.FromResult(new HttpResponseMessage(code){Content=new StringContent(request.RequestUri.AbsolutePath=="/props"?props:"{\"tokens\":[1]}")});
    }
}
