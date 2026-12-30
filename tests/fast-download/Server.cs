using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using DrewOrbit;

// A real socket server that can break, slow down, refuse and lie.
sealed class Server:IDisposable{
    readonly TcpListener listener=new(IPAddress.Loopback,0);
    internal byte[] File=[];
    internal bool Ranges=true;
    internal int BytesPerSecond; // For each connection. 0 is as fast as it goes.
    internal int Most,Open,Requests,Redirects;
    internal readonly List<long> Starts=[];
    // Gets the request's number and its first byte. Returns what to do, or null to answer normally.
    internal Func<int,long,string?>? Mood;
    internal int Port=>((IPEndPoint)listener.LocalEndpoint).Port;
    internal Server(){listener.Start();_=Accept();}
    internal void Reset(byte[] file){File=file;Ranges=true;BytesPerSecond=0;Mood=null;lock(Starts){Most=Requests=Redirects=0;Starts.Clear();}}
    async Task Accept(){try{while(true){var c=await listener.AcceptTcpClientAsync();_=Serve(c);}}catch(Exception){}}
    async Task Serve(TcpClient client){
        using(client)try{
            var s=client.GetStream();
            while(true){
                var head=new StringBuilder();var one=new byte[1];
                while(!head.ToString().EndsWith("\r\n\r\n")){if(await s.ReadAsync(one)==0)return;head.Append((char)one[0]);}
                string text=head.ToString();
                Task Head(string status,params string[] more)=>s.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\n"+string.Concat(more.Select(h=>h+"\r\n"))+"\r\n")).AsTask();
                if(text.StartsWith("GET /moved")){Interlocked.Increment(ref Redirects);await Head("302 Found","Location: https://fixture.invalid/signed","Content-Length: 0");continue;}
                string? range=text.Split("\r\n").FirstOrDefault(l=>l.StartsWith("Range:",StringComparison.OrdinalIgnoreCase));
                long from=0,to=File.Length-1;
                if(range!=null){var p=range.Split('=')[1].Split('-');from=long.Parse(p[0]);if(p[1]!="")to=long.Parse(p[1]);}
                int number;lock(Starts){number=++Requests;Starts.Add(from);Most=Math.Max(Most,++Open);}
                try{
                    string? mood=Mood?.Invoke(number,from);
                    if(mood is "403" or "404" or "500"){await Head(mood+" No","Content-Length: 0");continue;}
                    if(mood=="429"){await Head("429 Slow down","Retry-After: 1","Content-Length: 0");continue;}
                    if(mood=="hang"){await Task.Delay(30000);return;}
                    if(mood=="page"){await Head("200 OK","Content-Type: text/html","Content-Length: 4");await s.WriteAsync("sign"u8.ToArray());continue;}
                    if(mood=="wrong range"){await Head("206 Partial Content","Content-Length: 10","Content-Range: bytes 5-14/"+File.Length);await s.WriteAsync(new byte[10]);return;}
                    if(!Ranges || range==null){from=0;to=File.Length-1;await Head("200 OK","Content-Length: "+File.Length);}
                    else await Head("206 Partial Content","Content-Length: "+(to-from+1),$"Content-Range: bytes {from}-{to}/{File.Length}");
                    long end=mood=="cut"?from+(to-from+1)/3:to+1;
                    for(long at=from;at<end;){
                        int n=(int)Math.Min(64*1024,end-at);
                        await s.WriteAsync(File.AsMemory((int)at,n));at+=n;
                        if(BytesPerSecond>0)await Task.Delay((int)(n*1000L/BytesPerSecond));
                    }
                    if(mood=="cut")return;
                }finally{lock(Starts)Open--;}
            }
        }catch(Exception){}
    }
    // The client only accepts https, and that stays so here. Its transport brings the requests to this server.
    internal HttpClient Client()=>new(new Route(Port));
    internal void Attach(){
        var client=(HttpClient)typeof(ModelInstaller).GetField("Http",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
        typeof(HttpMessageInvoker).GetField("_handler",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(client,new Route(Port));
    }
    sealed class Route(int port):DelegatingHandler(new SocketsHttpHandler{UseProxy=false,AllowAutoRedirect=false}){
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
            while(true){
                var pinned=request.RequestUri!;
                request.RequestUri=new Uri($"http://127.0.0.1:{port}{pinned.AbsolutePath}");
                var response=await base.SendAsync(request,token);
                request.RequestUri=pinned;
                if(response.StatusCode!=HttpStatusCode.Found)return response;
                request.RequestUri=response.Headers.Location!;response.Dispose();
            }
        }
    }
    public void Dispose()=>listener.Stop();
}
