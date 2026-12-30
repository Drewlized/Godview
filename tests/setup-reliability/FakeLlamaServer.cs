using System.Net;
using System.Net.Sockets;
using System.Text;

// Stands in for llama-server.exe. It loads no model and only answers /health.
if(args.Contains("--list-devices")){Console.WriteLine("Available devices:");return 0;}
int port=int.Parse(args[Array.IndexOf(args,"--port")+1]);
string control=Environment.GetEnvironmentVariable("GODVIEW_FAKE_SERVER")??"";
string mode=control.Length>0&&File.Exists(Path.Combine(control,"mode"))?File.ReadAllText(Path.Combine(control,"mode")):"";
if(control.Length>0)File.AppendAllText(Path.Combine(control,"launches"),port+"\n");
if(mode=="exit")return 1;
if(mode=="port-taken"){
    // Let the test process take this port first, as another program could.
    File.Delete(Path.Combine(control,"mode"));
    File.WriteAllText(Path.Combine(control,"port.tmp"),port.ToString());
    File.Move(Path.Combine(control,"port.tmp"),Path.Combine(control,"port"));
    for(int i=0;i<200&&!File.Exists(Path.Combine(control,"held"));i++)Thread.Sleep(25);
}
var listener=new TcpListener(IPAddress.Loopback,port){ExclusiveAddressUse=true};
try{listener.Start();}
catch(SocketException){Thread.Sleep(800);return 1;}
while(true){
    using var peer=listener.AcceptTcpClient();
    try{
        var stream=peer.GetStream();
        stream.ReadTimeout=2000;
        _=stream.Read(new byte[8192]);
        stream.Write(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}"));
    }catch(IOException){}
}
