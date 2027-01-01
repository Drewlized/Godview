using System.IO;
using System.Net;
using System.Net.Http;
using System.Diagnostics;

namespace DrewOrbit;
static class AppPaths{public static string Data(string _)=>throw new Exception("No provider files in this fixture");}
static partial class Brain{
    public static Task<string> Complete(HttpClient http,byte[] data,Action<string>? report,CancellationToken ct,string url,string provider,bool partial)
        =>throw new Exception("No streaming requests in this fixture");
}
sealed class Handler(Func<Task<HttpResponseMessage>> reply):HttpMessageHandler{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>reply();
}
sealed class Body(Func<Stream,Task> write):HttpContent{
    internal readonly TaskCompletionSource Closed=new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected override Task SerializeToStreamAsync(Stream stream,TransportContext? context)=>write(stream);
    protected override bool TryComputeLength(out long length){length=0;return false;}
    protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing)Closed.TrySetResult();}
}
class Program{
    static int count;
    static void Check(bool ok,string test){if(!ok)throw new Exception(test);count++;Console.WriteLine("PASS "+test);}
    static HttpClient Client(Func<Task<HttpResponseMessage>> reply)=>new(new Handler(reply)){BaseAddress=new Uri("https://fixture.invalid/")};
    static HttpResponseMessage Ok(HttpContent content)=>new(HttpStatusCode.OK){Content=content};
    static async Task Main(){
        const string json="""{"content":[{"type":"text","text":"Hi"},{"type":"text","text":" there"}],"stop_reason":"end_turn"}""";
        await ImageChecks.Run(Check);
        var claude=new Remote(Remote.Claude,"claude-test",false,false,"fixture");
        foreach(bool oldChoice in new[]{false,true}){
            string legacy=System.Text.Json.JsonSerializer.Serialize(new{claude.Provider,claude.Model,Vision=true,AllowWindow=oldChoice,claude.Secret});
            var restored=System.Text.Json.JsonSerializer.Deserialize<Remote>(legacy)!;
            Check(!restored.WindowChoicePending && restored.AllowWindow==oldChoice,"preserve legacy screen choice "+oldChoice);
        }
        var pending=claude with{Vision=true,WindowChoicePending=true};
        var saved=System.Text.Json.JsonSerializer.Serialize(pending);
        Check(System.Text.Json.JsonSerializer.Deserialize<Remote>(saved) is {WindowChoicePending:true,AllowWindow:false},"untouched connection stays undecided until a screen request");
        foreach(var provider in new[]{claude,new Remote(Remote.OpenAI,"gpt-test",false,false,"fixture")}){
            foreach(object item in new object[]{
                new{role="user",content="my password is sunflower"},
                new{role="assistant",content="OTP 598 123"},
                new{role="user",content=new[]{new{type="text",text="my pin is 2578"}}}
            }){
                bool blocked=false;
                try{provider.Payload([item],false);}catch(IOException e){blocked=e.Message=="Private text cannot be sent to a provider.";}
                Check(blocked,"reject private provider text before submission");
            }
            foreach(object image in new object[]{
                new{type="image_url",image_url=new{url="data:image/jpeg;base64,AA=="}},
                new{type="image",source=new{data="AA=="}},
                new{type="input_image",text="safe label"}
            }){
                bool blocked=false;
                try{provider.Payload([new{role="user",content=new[]{image}}],true);}catch(IOException){blocked=true;}
                Check(blocked,"refuse unverified pictures before serialization");
            }
            Check(provider.Payload([new{role="user",content="click the password box"}],false).Length>0,"allow a field navigation instruction");
        }
        using(var client=Client(()=>Task.FromResult(Ok(new StringContent(json)))))
            Check(await claude.ClaudeReply(client,[],default)=="Hi there","complete message");
        using(var client=Client(()=>Task.FromResult(Ok(new StringContent(json.Replace("end_turn","max_tokens")))))){
            bool denied=false;
            try{await claude.ClaudeReply(client,[],default);}catch(Brain.IncompleteReplyException){denied=true;}
            Check(denied && (await claude.ClaudeReply(client,[],default,true)).Contains("cut off"),"reject incomplete plans and label partial answers");
        }
        const string models="""{"data":[{"id":"org/sample:free","pricing":{"prompt":"0","completion":"0"},"architecture":{"input_modalities":["text","image"]}},{"id":"org/other:free","pricing":{"prompt":"0","completion":"1"}}]}""";
        using(var client=Client(()=>Task.FromResult(Ok(new StringContent(models)))))
            Check((await Remote.ReadCatalog(client,default)).SequenceEqual(new[]{(Remote.Auto,true),("org/sample:free",true)}),"free catalog filtering and vision");
        foreach(bool catalog in new[]{false,true}){
            string name=catalog?"catalog":"messages";
            Task Run(HttpClient http,CancellationToken ct)=>catalog?Remote.ReadCatalog(http,ct):claude.ClaudeReply(http,[],ct);
            foreach(bool before in new[]{true,false})
            foreach(bool byCaller in new[]{true,false}){
                var delivered=new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
                var reading=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var body=new Body(async _=>{reading.TrySetResult();await release.Task;throw new IOException("late failure");});
                using var client=Client(()=>delivered.Task);
                using var stop=new CancellationTokenSource();
                if(!byCaller)client.Timeout=TimeSpan.FromMilliseconds(120);
                if(!before)delivered.SetResult(Ok(body));
                var work=Run(client,stop.Token);
                if(!before)await reading.Task.WaitAsync(TimeSpan.FromSeconds(1));
                var timer=Stopwatch.StartNew();
                if(byCaller)stop.Cancel();
                bool canceled=false;
                try{await work.WaitAsync(TimeSpan.FromSeconds(1));}catch(OperationCanceledException){canceled=true;}
                finally{if(before)delivered.SetResult(Ok(body));release.TrySetResult();}
                timer.Stop();
                await body.Closed.Task.WaitAsync(TimeSpan.FromSeconds(1));
                Check(canceled,$"{name} {(byCaller?"stop":"deadline")} at {(before?"headers":"body")} released and disposed, {timer.Elapsed.TotalMilliseconds:F2} ms");
            }
            int limit=(catalog?16:4)*1024*1024;
            foreach(bool declared in new[]{true,false}){
                var piece=new byte[65536];int sent=0;
                HttpContent data=declared?new ByteArrayContent(new byte[limit+1]):new Body(async stream=>{
                    for(;sent<limit+2*piece.Length;sent+=piece.Length)await stream.WriteAsync(piece);
                });
                using var client=Client(()=>Task.FromResult(Ok(data)));
                bool rejected=false;
                try{await Run(client,default);}catch(HttpRequestException){rejected=true;}
                Check(rejected && sent<=limit,$"{name} oversized {(declared?"known":"chunked")} body stopped within budget");
            }
            bool touched=false;
            using(var client=Client(()=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests){
                Content=new Body(_=>{touched=true;return Task.CompletedTask;})}))){
                bool mapped=false;
                try{await Run(client,default);}catch(IOException e){mapped=e.Message.Contains("Rate limit");}
                Check(mapped && !touched,name+" status error skips body");
            }
        }
        Console.WriteLine($"Verified {count} nonstreaming provider checks.");
    }
}
