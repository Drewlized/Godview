using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using DrewOrbit;

// A real loopback socket server. Each request can be answered by a scripted
// reply; the default serves the payload file and honours Range like the pinned hosts.
internal sealed class Loopback:IDisposable
{
    internal sealed record Request(string Name,long Offset);
    internal delegate Task Reply(Stream output,byte[] file,long offset);
    readonly TcpListener listener=new(IPAddress.Loopback,0);
    readonly string payload;
    readonly List<Request> requests=[];
    readonly Queue<Reply> scripted=new();
    internal int Port=>((IPEndPoint)listener.LocalEndpoint).Port;

    internal Loopback(string payload){this.payload=payload;listener.Start();_=Accept();}
    internal Request[] Take(){lock(requests){var all=requests.ToArray();requests.Clear();return all;}}
    internal void Next(params Reply[] replies){lock(requests){scripted.Clear();foreach(var reply in replies)scripted.Enqueue(reply);}}

    async Task Accept(){
        try{while(true){var peer=await listener.AcceptTcpClientAsync();_=Serve(peer);}}
        catch(Exception e) when(e is ObjectDisposedException or SocketException){}
    }
    async Task Serve(TcpClient peer){
        using(peer)try{
            var stream=peer.GetStream();
            var head=new StringBuilder();
            var one=new byte[1];
            while(!head.ToString().EndsWith("\r\n\r\n")){
                if(await stream.ReadAsync(one)==0)return;
                head.Append((char)one[0]);
            }
            string[] lines=head.ToString().Split("\r\n");
            string name=Uri.UnescapeDataString(lines[0].Split(' ')[1].TrimStart('/'));
            string? range=lines.FirstOrDefault(l=>l.StartsWith("Range:",StringComparison.OrdinalIgnoreCase));
            long offset=range==null?0:long.Parse(range.Split('=')[1].Split('-')[0]);
            Reply reply;
            lock(requests){requests.Add(new(name,offset));reply=scripted.Count>0?scripted.Dequeue():Normal;}
            string path=Path.Combine(payload,name.Replace('/',Path.DirectorySeparatorChar));
            await reply(stream,File.Exists(path)?await File.ReadAllBytesAsync(path):[],offset);
            await stream.FlushAsync();
        }catch(Exception e) when(e is IOException or SocketException or ObjectDisposedException){}
    }

    internal static Task Head(Stream s,string status,params string[] headers)=>
        s.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nConnection: close\r\n"+string.Concat(headers.Select(h=>h+"\r\n"))+"\r\n")).AsTask();
    internal static async Task Normal(Stream s,byte[] file,long offset){
        if(offset>0)await Head(s,"206 Partial Content","Content-Length: "+(file.Length-offset),$"Content-Range: bytes {offset}-{file.Length-1}/{file.Length}");
        else await Head(s,"200 OK","Content-Length: "+file.Length);
        await s.WriteAsync(file.AsMemory((int)offset));
    }
    internal static async Task IgnoreRange(Stream s,byte[] file,long offset){
        await Head(s,"200 OK","Content-Length: "+file.Length);
        await s.WriteAsync(file);
    }
    // Send part of the body, then either hold the connection open or drop it.
    internal static Reply Stop(int bytes,Task? hold=null)=>async (s,file,offset)=>{
        await Head(s,"200 OK","Content-Length: "+file.Length);
        await s.WriteAsync(file.AsMemory(0,bytes));
        await s.FlushAsync();
        if(hold!=null)await hold;
    };
    internal static Reply Chunked(string type,byte[] body)=>async (s,_,_)=>{
        await Head(s,"200 OK","Content-Type: "+type,"Transfer-Encoding: chunked");
        await s.WriteAsync(Encoding.ASCII.GetBytes(body.Length.ToString("x")+"\r\n"));
        await s.WriteAsync(body);
        await s.WriteAsync("\r\n0\r\n\r\n"u8.ToArray());
    };

    // Production accepts only https:// records and that stays true here. The
    // one HttpClient gets a transport that carries those requests to this server.
    internal static void Attach(int port){
        var client=(HttpClient)typeof(ModelInstaller).GetField("Http",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
        typeof(HttpMessageInvoker).GetField("_handler",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(client,new Route(port));
    }
    sealed class Route(int port):DelegatingHandler(new SocketsHttpHandler{UseProxy=false}){
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
            var pinned=request.RequestUri!;
            if(pinned.Host!="fixture.invalid")throw new InvalidOperationException("The fixture never leaves this computer: "+pinned);
            request.RequestUri=new Uri($"http://127.0.0.1:{port}{pinned.AbsolutePath}");
            var response=await base.SendAsync(request,token);
            request.RequestUri=pinned;
            return response;
        }
    }
    public void Dispose()=>listener.Stop();
}
