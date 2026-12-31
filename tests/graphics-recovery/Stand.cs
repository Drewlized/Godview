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
    internal static string Stopped=>Notice+" Until then I answer on the processor.";
    internal static void EngineLost()=>Pause.Report(GraphicsSign.EngineLost);
}
static class CardWatch{
    internal static readonly CardRoom Room=new(GraphicsGuard.Clock);
    internal static int Placings,Closings;
    internal static bool Aside=>Room.Aside;
    internal const string Notice="Another program needs the graphics card.";
    internal static event Action<CardNeed>? Changed;
    internal static int? Before=16000;
    internal static int? Free(string card)=>Before;
    internal static bool? Over;
    internal static void Placed(string card,long bytes,int? free){Placings++;Room.Placed(bytes,free);}
    internal static void Closed()=>Closings++;
    internal static void Leave()=>Room.Leave();
    internal static void Look(int? free){
        var need=Room.Look(free);bool back=Room.Return(free,Over);
        if(need!=CardNeed.None || back)Changed?.Invoke(need);
    }
}
static class AdapterBudget{
    internal static int? Free=16000;
    internal static int? HeadroomMiB(string _)=>Free;
    internal static int? Limit(int? a,int? b)=>b;
    internal static bool NeedsFit(long bytes,int? a,int? b)=>b is not int free || (bytes>>20)>free-3072;
}
static class ModelStore{internal static string EngineRuntimeDirectory="";internal static string EngineFile(string name)=>Path.Combine(EngineRuntimeDirectory,name);}
static class ModelSafety{
    internal const string Qwen4="Qwen4",Qwen4Cpu="Qwen4-CPU";
    internal const long Q4Bytes=1;
    internal static bool IsQwen4(string m)=>m is Qwen4 or Qwen4Cpu;
    internal static string Suffix(string m)=>m;
    internal static string[] Required(string s)=>[s];
    internal static bool Present(string s)=>true;
    internal static int Checks;
    internal static async Task<VerifiedModelFiles?> VerifyAndPin(string s,CancellationToken ct,Action<long>? p){
        Interlocked.Increment(ref Checks);await Task.Delay(CheckMs,ct);
        string path=ModelStore.EngineFile(s);
        if(!File.Exists(path))using(var made=new FileStream(path,FileMode.CreateNew)){
            // As long as a real model, without using the disk.
            if(OperatingSystem.IsWindows())DeviceIoControl(made.SafeFileHandle,0x900C4,0,0,0,0,out _,0);
            made.SetLength(s=="27B"?14L<<30:3L<<30);
        }
        return new([new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)]);
    }
    internal static int CheckMs;
    internal static FileStream? VerifyFileAndPin(string path,string hash,CancellationToken ct)=>File.ReadAllText(path)=="the lesson"?new(path,FileMode.Open,FileAccess.Read,FileShare.Read):null;
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle file,uint code,nint a,int b,nint c,int d,out int e,nint f);
}
static class ModelRetirement{
    internal static async Task<string> Discover(Process p,CancellationToken ct,TimeSpan t){var s=await p.StandardOutput.ReadToEndAsync(ct);await p.WaitForExitAsync(ct);return s;}
    internal static bool Stuck; // Killed, but Windows never reports the end.
    internal static async Task<bool> Within(Task ending,int ms)=>await Task.WhenAny(ending,Task.Delay(ms))==ending;
    internal static async Task Stop(Process p,VerifiedModelFiles? pins){if(Stuck){p.Kill();await Task.Delay(-1);}if(!p.HasExited)p.Kill();await p.WaitForExitAsync();p.Dispose();pins?.Dispose();}
}
static class EngineJob{internal static bool Bind(Process p)=>true;}
static class PortOwner{internal static bool IsOther(int a,int b,DateTime c)=>false;}
sealed class PortTakenException:IOException;
sealed class ReplyMemory{internal Task<string> Read(bool a,bool b,bool c,CancellationToken t)=>Task.FromResult("");}
static class OnlineBudget{internal static bool Room(Remote r)=>true;internal static string Why=>"";}static class OnlineShare{internal const long AfterMs=0;internal static bool Secret(string text)=>false;}
public sealed class Remote{
    public bool Vision,AllowWindow,Talks;public string Provider="",Model="";
    internal static string Failure(int s)=>"HTTP "+s;
    internal Task<string> Send(List<object> m,bool p,Action<string>? r,CancellationToken t)=>throw new NotSupportedException();
}

// This program, started under the name of the engine. What it should do is in a file.
static class Engine{
    internal static string Dir="";
    static string Log=>Path.Combine(Dir,"log");
    // Both programs use these files. On Windows one can't open a file while the other writes it.
    static T Shared<T>(Func<T> use){for(int i=0;;i++)try{return use();}catch(IOException)when(i<200){Thread.Sleep(5);}}
    static string Read(string name)=>File.Exists(Path.Combine(Dir,name))?Shared(()=>File.ReadAllText(Path.Combine(Dir,name))):"";
    static void Add(string name,string text)=>Shared(()=>{File.AppendAllText(Path.Combine(Dir,name),text);return 0;});
    internal static string[] Started=>File.Exists(Log)?Shared(()=>File.ReadAllLines(Log)):[];
    const string Once=", then ok"; // Only the first question fails.
    internal static string Lesson=>Read("lesson");
    /// <summary>What was sent since the last look.</summary>
    internal static string[] Bodies(){string all=Read("bodies");Shared(()=>{File.Delete(Path.Combine(Dir,"bodies"));return 0;});return all.Split('\n').Where(x=>x.Contains("messages")).ToArray();}
    internal static int Asked=>Read("asked").Length;
    /// <summary>The engine ends by itself, as after a fault.</summary>
    internal static void End(){using var engine=Process.GetProcessById(int.Parse(Read("pid")));engine.Kill();engine.WaitForExit();}
    internal static void Behave(string how)=>Shared(()=>{File.WriteAllText(Path.Combine(Dir,"how"),how);return 0;});
    internal static int Run(string[] args){
        Dir=Environment.GetEnvironmentVariable("STAND_DIR")!;
        string How()=>Read("how");
        if(args.Contains("--list-devices")){Add("log","scan\n");Console.WriteLine("  Vulkan0: NVIDIA Test (16000 MiB, 16000 MiB free)");return 0;}
        string card=args[Array.IndexOf(args,"-dev")+1],model=Path.GetFileName(args[Array.IndexOf(args,"-m")+1]);
        Add("log",$"{model} {card} {(args.Contains("99")?"full":"other")} [{Environment.GetEnvironmentVariable("GGML_VK_VISIBLE_DEVICES")}]\n");
        File.WriteAllText(Path.Combine(Dir,"slots"),args[Array.IndexOf(args,"-np")+1]);
        File.WriteAllText(Path.Combine(Dir,"pid"),Environment.ProcessId.ToString());
        // A second engine alive at the same time is what must never happen.
        FileStream? alone=null;
        try{alone=new FileStream(Path.Combine(Dir,"alive"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException){Add("log","OVERLAP\n");}
        File.WriteAllText(Path.Combine(Dir,"lesson"),args.Contains("--lora")?Path.GetFileName(args[Array.IndexOf(args,"--lora")+1]):"");
        if(How()=="fail to load" || How()=="refuse the lesson" && args.Contains("--lora"))return 3;
        Thread.Sleep(200);
        // Not HttpListener: on Linux it can crash when a connection arrives while it starts.
        var http=new System.Net.Sockets.TcpListener(IPAddress.Loopback,int.Parse(args[Array.IndexOf(args,"--port")+1]));http.Start();
        var open=new List<System.Net.Sockets.TcpClient>();
        while(true){
            var c=http.AcceptTcpClient();string? path=Request(c.GetStream());string reply="{}";int status=200;
            if(path==null){c.Dispose();continue;}
            if(path=="/props")reply=$"{{\"is_sleeping\":{(How()=="resting"?"true":"false")}}}";
            if(path.EndsWith("completions")){
                Add("asked","x");
                string how=How();
                if(how.EndsWith(Once)){how=how[..^Once.Length];Behave("ok");}
                if(how=="die")Environment.Exit(134);
                if(how=="hang"){open.Add(c);continue;}
                if(how=="slow")Thread.Sleep(900);
                if(how=="stall"){c.GetStream().Write(Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n\r\ndata: {\"choices\":[{\"delta\":{\"content\":\"Hello there, this is long.\"}}]}\n\n"));open.Add(c);continue;}
                if(how=="refuse"){status=400;}
                if(how=="compute error"){status=500;reply="{\"error\":{\"code\":500,\"message\":\"Compute error.\"}}";}
                else if(how=="late compute error")reply="data: {\"choices\":[{\"delta\":{\"content\":\"Hel\"}}]}\n\ndata: {\"error\":{\"message\":\"Compute error.\"}}\n\n";
                else if(how=="cut off")reply="data: {\"choices\":[{\"delta\":{\"content\":\"Hel\"},\"finish_reason\":\"length\"}]}\n\ndata: [DONE]\n\n";
                else reply="data: {\"choices\":[{\"delta\":{\"content\":\"Hello.\"},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n";
            }
            var bytes=Encoding.UTF8.GetBytes($"HTTP/1.1 {status} Reply\r\nContent-Length: {Encoding.UTF8.GetByteCount(reply)}\r\nConnection: close\r\n\r\n{reply}");
            try{c.GetStream().Write(bytes);}catch(IOException){} // The caller gave up.
            c.Dispose();
        }
    }
    // Reads one whole request and returns its path, or null when the caller left.
    static string? Request(Stream stream){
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
                if(System.Text.RegularExpressions.Regex.Match(body,"\"id_slot\":(\\d+)") is {Success:true} slot)File.WriteAllText(Path.Combine(Dir,"slot"),slot.Groups[1].Value);
                Add("bodies",body.ReplaceLineEndings(" ")+"\n");
                return top.Split(' ')[1].Split('?')[0];
            }
        }catch(IOException){return null;}
    }
}

static partial class SmallIcon{internal static bool Together=true;}
