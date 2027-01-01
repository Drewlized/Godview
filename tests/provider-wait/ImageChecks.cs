using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace DrewOrbit;

static class ImageChecks{
    const string Frame="/9j/2Q==";
    const string UriPrefix="data:image/jpeg;base64,";
    static object Picture(string frame)=>new{type="image_url",image_url=new{url=UriPrefix+frame}};
    static List<object> Turn(string text="Describe the shapes.")=>[
        new{role="system",content="Use one sentence."},
        new{role="user",content=new object[]{Picture(Frame),new{type="text",text}}}
    ];

    internal static async Task Run(Action<bool,string> check){
        var claude=new Remote(Remote.Claude,"claude-test",true,true,"fixture");
        var open=new Remote(Remote.OpenAI,"gpt-test",true,true,"fixture");
        using(var body=JsonDocument.Parse(open.Payload(Turn(),false,new(Frame)))){
            var content=body.RootElement.GetProperty("messages")[1].GetProperty("content");
            check(content[0].GetProperty("image_url").GetProperty("url").GetString()==UriPrefix+Frame &&
                content[1].GetProperty("text").GetString()=="Describe the shapes.","OpenAI image and text blocks");
        }
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        using var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){
            BaseAddress=new Uri($"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/"),
            Timeout=TimeSpan.FromSeconds(4)
        };
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(6));
        async Task Denied(Remote remote,List<object> messages,Remote.ImagePermit? permission,string label){
            bool blocked=false;
            try{await remote.ClaudeReply(client,messages,limit.Token,true,permission);}
            catch(IOException){blocked=true;}
            check(blocked && !server.Pending(),label);
        }
        await Denied(claude,Turn(),null,"no picture without permission");
        await Denied(claude with{Vision=false},Turn(),new(Frame),"no image without vision");
        await Denied(claude with{AllowWindow=false},Turn(),new(Frame),"no image when sharing disabled");
        await Denied(claude,Turn(),new("/9j/AA=="),"refuse a changed frame");
        var failed=new Remote.ImagePermit(Frame);
        await Denied(claude,Turn("My PIN is 4783"),failed,"secret blocks even an authorized frame");
        await Denied(claude,Turn(),failed,"failed attempts consume permission");
        await Denied(claude,[new{role="assistant",content="prior"},..Turn()],new(Frame),"no history on image turns");
        await Denied(claude,[new{role="user",content=new[]{Picture(Frame),Picture(Frame)}}],new(Frame),"no second image");
        var permit=new Remote.ImagePermit(Frame);
        var result=claude.ClaudeReply(client,Turn(),limit.Token,true,permit);
        using(var peer=await server.AcceptTcpClientAsync(limit.Token)){
            var stream=peer.GetStream();
            using var reader=new StreamReader(stream,Encoding.ASCII,false,1024,true);
            int length=0;
            while(await reader.ReadLineAsync(limit.Token) is {Length:>0} line)
                if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))length=int.Parse(line[15..]);
            var payload=new char[length];
            if(await reader.ReadBlockAsync(payload.AsMemory(),limit.Token)!=length)throw new IOException("Incomplete fixture request.");
            using var body=JsonDocument.Parse(new string(payload));
            var messages=body.RootElement.GetProperty("messages");
            var parts=messages[0].GetProperty("content");
            var source=parts[0].GetProperty("source");
            check(messages.GetArrayLength()==1 && parts.GetArrayLength()==2 &&
                source.GetProperty("type").GetString()=="base64" && source.GetProperty("media_type").GetString()=="image/jpeg" &&
                source.GetProperty("data").GetString()==Frame && parts[1].GetProperty("type").GetString()=="text",
                "one Anthropic image with exact permitted bytes");
            const string json="""{"content":[{"type":"text","text":"ok"}],"stop_reason":"end_turn"}""";
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Length: {json.Length}\r\n\r\n{json}"),limit.Token);
        }
        check(await result=="ok","authorized loopback reply");
        await Denied(claude,Turn(),permit,"no replay");
    }
}
