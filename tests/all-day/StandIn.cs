using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace AllDay;

// Plays llama-server. Same start, port, health check, streamed answers and kept connections as the real
// one, but no model: every answer is made up. A file named "how" in the folder STAND_DIR says how to behave.
internal static class StandIn{
    internal static string Dir="";
    internal static void Behave(string how){
        for(int i=0;;i++)try{File.WriteAllText(Path.Combine(Dir,"how"),how);return;}catch(IOException)when(i<50){Thread.Sleep(5);}
    }
    static string How(){
        for(int i=0;;i++)try{return File.ReadAllText(Path.Combine(Dir,"how"));}catch(IOException)when(i<50){Thread.Sleep(5);}
    }
    internal static int Run(string[] args){
        Dir=Environment.GetEnvironmentVariable("STAND_DIR")??throw new InvalidOperationException("STAND_DIR is not set.");
        if(args.Contains("--list-devices")){Console.WriteLine("  Vulkan0: NVIDIA Test (16000 MiB, 16000 MiB free)");return 0;}
        if(How()=="fail to load")return 3;
        Thread.Sleep(80);
        var http=new TcpListener(IPAddress.Loopback,int.Parse(args[Array.IndexOf(args,"--port")+1]));http.Start();
        while(true){var c=http.AcceptTcpClient();new Thread(()=>Serve(c)){IsBackground=true}.Start();}
    }
    static void Serve(TcpClient c){
        using(c)try{
            c.NoDelay=true;var io=c.GetStream();var kept=new List<byte>();
            while(Request(io,kept) is var (path,body)){
                string how=How();
                if(path=="/props"){Send(io,$"{{\"is_sleeping\":{(how=="resting"?"true":"false")}}}");continue;}
                if(!path.EndsWith("completions")){Send(io,"{}");continue;}
                if(body.Contains("\"role\":\"user\",\"content\":\"\"}],\"id_slot\"")){Send(io,"{}");continue;} // Rules read ahead. No request is behind them.
                // Only the graphics card fails. The processor answers the same question.
                if(how=="die"){Behave("ok");Environment.Exit(134);}
                if(how=="hang"){Thread.Sleep(-1);}
                if(how=="refuse"){Send(io,"{}",400);continue;}
                if(how=="compute error"){Behave("ok");Send(io,"{\"error\":{\"code\":500,\"message\":\"Compute error.\"}}",500);continue;}
                if(how=="resting")Behave("ok");
                Stream(io,Answer(body),how=="slow"?25:1);
            }
        }catch(Exception e)when(e is IOException or SocketException or ObjectDisposedException){} // The caller gave up.
    }
    // A picture is megabytes of letters, so look only at the ends of the request.
    static string[] Answer(string body){
        string tail=body.Length>6000?body[^6000..]:body;
        string asked=tail[Math.Max(0,tail.LastIndexOf("\"role\":\"user\"",StringComparison.Ordinal))..]; // Not the earlier turns.
        if(tail.Contains("json_schema"))return ["{\"kind\":\"chat\",\"value\":\"\"}"]; // The day's other requests are understood without a model.
        if(tail.Contains("json_object"))return ["{\"action\":\"done\",\"value\":\"","Finished.","\",\"x\":0,\"y\":0}"];
        int number=Math.Abs(body.Length*31+Environment.TickCount)%900+100;
        if(!asked.Contains("in detail"))return ["Here is"," the short"," answer, number "+number,"."];
        return Enumerable.Range(1,24).SelectMany(i=>new[]{$"Sentence {i} of answer {number} ","says something ","new about subject ",$"{i*number%977}. "}).ToArray();
    }
    static void Send(Stream io,string text,int status=200){
        byte[] body=Encoding.UTF8.GetBytes(text);
        io.Write(Encoding.ASCII.GetBytes($"HTTP/1.1 {status} Reply\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\n\r\n"));io.Write(body);
    }
    static void Stream(Stream io,string[] parts,int pause){
        io.Write("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n"u8);
        void Chunk(string s){var b=Encoding.UTF8.GetBytes(s);io.Write(Encoding.ASCII.GetBytes(b.Length.ToString("x")+"\r\n"));io.Write(b);io.Write("\r\n"u8);}
        foreach(string part in parts){
            Chunk("data: {\"choices\":[{\"delta\":{\"content\":"+JsonSerializer.Serialize(part)+"}}]}\n\n");
            if(parts.Length>8)Thread.Sleep(pause);
        }
        Chunk($"data: {{\"choices\":[{{\"delta\":{{}},\"finish_reason\":\"stop\"}}],\"timings\":{{\"predicted_n\":{parts.Length*3},\"predicted_ms\":{parts.Length*2}}}}}\n\n");
        Chunk("data: [DONE]\n\n");
        io.Write("0\r\n\r\n"u8);
    }
    // One whole request, or null when the caller left. A connection is used again for the next one.
    static (string Path,string Body)? Request(Stream io,List<byte> kept){
        var part=new byte[65536];
        while(true){
            var seen=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(kept);
            int head=seen.IndexOf("\r\n\r\n"u8);
            if(head>=0){
                string top=Encoding.Latin1.GetString(seen[..head]);
                var length=Regex.Match(top,@"(?i)\ncontent-length: *(\d+)");
                int size=length.Success?int.Parse(length.Groups[1].Value):0;
                if(kept.Count>=head+4+size){
                    string body=Encoding.UTF8.GetString(seen.Slice(head+4,size));
                    kept.RemoveRange(0,head+4+size);
                    return (top.Split(' ')[1].Split('?')[0],body);
                }
            }
            int n=io.Read(part);if(n==0)return null;
            kept.AddRange(part.AsSpan(0,n));
        }
    }
}
