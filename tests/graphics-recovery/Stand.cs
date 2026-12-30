using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;

namespace DrewOrbit;

// Stand-ins for the parts of Godview that need Windows, a graphics card or model files.
static class GraphicsGuard{
    internal static readonly FakeTimeProvider Clock=new(DateTimeOffset.UtcNow);
    internal static readonly GraphicsPause Pause=new(Clock);
    internal static event Action? Changed{add=>Pause.Changed+=value;remove=>Pause.Changed-=value;}
    internal static Task Started=>Task.CompletedTask;
    internal static bool Paused=>Pause.Paused;
    internal static string Notice=>Pause.Reason+", so I'm leaving the card alone.";
    internal static string AskAgain=>Notice+" Please ask again.";
    internal static void EngineLost()=>Pause.Report(GraphicsSign.EngineLost);
}
static class AdapterBudget{
    internal static int? Free=16000;
    internal static int? HeadroomMiB(string _)=>Free;
    internal static int? Limit(int? a,int? b)=>b;
    internal static bool NeedsFit(long bytes,int? a,int? b)=>b is not int free || (bytes>>20)>free-3072;
}
static class ModelStore{internal static string EngineRuntimeDirectory="";}
static class ModelSafety{
    internal const string Qwen4="Qwen4",Qwen4Cpu="Qwen4-CPU";
    internal const long Q4Bytes=1;
    internal static bool IsQwen4(string m)=>m is Qwen4 or Qwen4Cpu;
    internal static string Suffix(string m)=>m;
    internal static string[] Required(string s)=>[s];
    internal static bool Present(string s)=>true;
    internal static async Task<VerifiedModelFiles?> VerifyAndPin(string s,CancellationToken ct,Action<long>? p){await Task.Yield();return new(s);}
}
sealed class VerifiedModelFiles(string name):IDisposable{
    internal string ModelPath=>name;internal string ProjectorPath=>"vision";
    internal long TotalBytes=>name=="27B"?14L<<30:3L<<30;
    internal bool ShardsTogether=>true;
    internal VerifiedModelFiles Transfer()=>this;
    public void Dispose(){}
}
static class ModelRetirement{
    internal static async Task<string> Discover(Process p,CancellationToken ct,TimeSpan t){var s=await p.StandardOutput.ReadToEndAsync(ct);await p.WaitForExitAsync(ct);return s;}
    internal static bool Stuck; // Killed, but Windows never reports the end.
    internal static async Task<bool> Within(Task ending,int ms)=>await Task.WhenAny(ending,Task.Delay(ms))==ending;
    internal static async Task Stop(Process p,VerifiedModelFiles? pins){if(Stuck){p.Kill();await Task.Delay(-1);}if(!p.HasExited)p.Kill();await p.WaitForExitAsync();}
}
static class EngineJob{internal static bool Bind(Process p)=>true;}
static class PortOwner{internal static bool IsOther(int a,int b,DateTime c)=>false;}
sealed class PortTakenException:IOException;
sealed class ReplyMemory{internal Task<string> Read(bool a,bool b,bool c,CancellationToken t)=>Task.FromResult("");}
public sealed class Remote{
    public bool Vision,AllowWindow;public string Provider="",Model="";
    internal static string Failure(int s)=>"HTTP "+s;
    internal Task<string> Send(List<object> m,bool p,Action<string>? r,CancellationToken t)=>throw new NotSupportedException();
}

// This program, started under the name of the engine. What it should do is in a file.
// The one number of the fast planner that Brain needs. Nothing calls that planner here.
static class FastPlanning{internal const int ModelTokens=1;}
static class Engine{
    internal static string Dir="";
    static string Log=>Path.Combine(Dir,"log");
    internal static string[] Started=>File.Exists(Log)?File.ReadAllLines(Log):[];
    internal static void Behave(string how)=>File.WriteAllText(Path.Combine(Dir,"how"),how);
    internal static int Run(string[] args){
        Dir=Environment.GetEnvironmentVariable("STAND_DIR")!;
        string How()=>File.ReadAllText(Path.Combine(Dir,"how"));
        if(args.Contains("--list-devices")){File.AppendAllText(Log,"scan\n");Console.WriteLine("  Vulkan0: NVIDIA Test (16000 MiB, 16000 MiB free)");return 0;}
        string card=args[Array.IndexOf(args,"-dev")+1],model=args[Array.IndexOf(args,"-m")+1];
        File.AppendAllText(Log,$"{model} {card} {(args.Contains("99")?"full":"other")} [{Environment.GetEnvironmentVariable("GGML_VK_VISIBLE_DEVICES")}]\n");
        File.WriteAllText(Path.Combine(Dir,"slots"),args[Array.IndexOf(args,"-np")+1]);
        // A second engine alive at the same time is what must never happen.
        FileStream? alone=null;
        try{alone=new FileStream(Path.Combine(Dir,"alive"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException){File.AppendAllText(Log,"OVERLAP\n");}
        if(How()=="fail to load")return 3;
        Thread.Sleep(200);
        // Not HttpListener: on Linux it can crash when a connection arrives while it starts.
        var http=new System.Net.Sockets.TcpListener(IPAddress.Loopback,int.Parse(args[Array.IndexOf(args,"--port")+1]));http.Start();
        var open=new List<System.Net.Sockets.TcpClient>();
        while(true){
            var c=http.AcceptTcpClient();string? path=Request(c.GetStream(),out string sent);string reply="{}";int status=200;
            if(path==null){c.Dispose();continue;}
            if(path=="/props")reply=$"{{\"is_sleeping\":{(How()=="resting"?"true":"false")}}}";
            if(path.EndsWith("completions")){
                using(var body=JsonDocument.Parse(sent))File.WriteAllText(Path.Combine(Dir,"slot"),body.RootElement.GetProperty("id_slot").ToString());
                if(How()=="die")Environment.Exit(134);
                if(How()=="hang"){open.Add(c);continue;}
                if(How()=="refuse"){status=400;}
                if(How()=="compute error"){status=500;reply="{\"error\":{\"code\":500,\"message\":\"Compute error.\"}}";}
                else if(How()=="late compute error")reply="data: {\"choices\":[{\"delta\":{\"content\":\"Hel\"}}]}\n\ndata: {\"error\":{\"message\":\"Compute error.\"}}\n\n";
                else reply="data: {\"choices\":[{\"delta\":{\"content\":\"Hello.\"},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n";
            }
            var bytes=Encoding.UTF8.GetBytes($"HTTP/1.1 {status} Reply\r\nContent-Length: {Encoding.UTF8.GetByteCount(reply)}\r\nConnection: close\r\n\r\n{reply}");
            try{c.GetStream().Write(bytes);}catch(IOException){} // The caller gave up.
            c.Dispose();
        }
    }
    // Reads one whole request and returns its path and body, or null when the caller left.
    static string? Request(Stream stream,out string sent){
        sent="";
        var all=new MemoryStream();var part=new byte[65536];
        try{
            while(true){
                int n=stream.Read(part);if(n==0)return null;
                all.Write(part,0,n);
                string text=Encoding.Latin1.GetString(all.GetBuffer(),0,(int)all.Length);
                int head=text.IndexOf("\r\n\r\n",StringComparison.Ordinal);if(head<0)continue;
                string top=text[..head],body=text[(head+4)..];
                var length=System.Text.RegularExpressions.Regex.Match(top,@"(?i)\ncontent-length: *(\d+)");
                if(length.Success?body.Length<int.Parse(length.Groups[1].Value):top.Contains("chunked",StringComparison.OrdinalIgnoreCase) && !body.EndsWith("0\r\n\r\n",StringComparison.Ordinal))continue;
                sent=length.Success?body:Joined(body);
                return top.Split(' ')[1].Split('?')[0];
            }
        }catch(IOException){return null;}
    }
    // The parts of a body that was sent in chunks.
    static string Joined(string body){
        var all=new StringBuilder();
        for(int at=0;;){
            int end=body.IndexOf("\r\n",at,StringComparison.Ordinal);if(end<0)break;
            int size=Convert.ToInt32(body[at..end].Split(';')[0].Trim(),16);if(size==0)break;
            all.Append(body,end+2,size);at=end+2+size+2;
        }
        return all.ToString();
    }
}
