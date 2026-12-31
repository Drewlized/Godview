using System.Diagnostics;
using System.IO;
using System.Text.Json;

// Where the time of a slow job goes: .NET's own sampler writes down what the program computes, every millisecond.
static partial class Program{
    static readonly string trace=Path.Combine(Path.GetTempPath(),"godview.nettrace");
    static void Traced(ProcessStartInfo how){
        how.Environment["DOTNET_EnableEventPipe"]="1";how.Environment["DOTNET_EventPipeOutputPath"]=trace;how.Environment["DOTNET_EventPipeOutputStreaming"]="1";
        how.Environment["DOTNET_EventPipeCircularMB"]="1024";how.Environment["DOTNET_EventPipeConfig"]="Microsoft-DotNETCore-SampleProfiler:0:5,Microsoft-Windows-DotNETRuntime:0x18:5";
    }
    static void WhereTimeWent(string tool){
        var how=new ProcessStartInfo(tool,$"convert \"{trace}\" --format Speedscope -o \"{trace}.json\""){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
        using(var p=Process.Start(how)!){string s=p.StandardOutput.ReadToEnd()+p.StandardError.ReadToEnd();p.WaitForExit();if(p.ExitCode!=0)Say("  "+s);}
        string file=Directory.GetFiles(Path.GetTempPath(),"godview*.speedscope.json").FirstOrDefault()??trace+".json";
        Say($"  trace {new FileInfo(trace).Length>>20} MB");Threads(file);
    }
    internal static void Threads(string file){
        using var doc=JsonDocument.Parse(File.ReadAllBytes(file));
        var names=doc.RootElement.GetProperty("shared").GetProperty("frames").EnumerateArray().Select(f=>f.GetProperty("name").GetString()??"").ToArray();
        // Threads that wait are left out: a frame counts only while nothing below it waits.
        bool Rests(string n)=>n.Contains("Wait") || n.Contains("GetMessage") || n.Contains("Sleep") || n.Contains("PortableThreadPool") || n.Contains("UNMANAGED_CODE_TIME") && false;
        var busy=new List<(double All,string Text)>();
        foreach(var one in doc.RootElement.GetProperty("profiles").EnumerateArray()){
            var stack=new List<int>();var inside=new Dictionary<int,double>();var alone=new Dictionary<string,double>();double at=0,all=0;
            foreach(var e in one.GetProperty("events").EnumerateArray()){
                double now=e.GetProperty("at").GetDouble();
                if(now>at && stack.Count>0 && !stack.Any(i=>Rests(names[i]))){
                    double ms=now-at;all+=ms;foreach(int i in stack.Distinct())inside[i]=inside.GetValueOrDefault(i)+ms;
                    string leaf=names[stack.LastOrDefault(i=>!names[i].Contains("_TIME"),stack[^1])];alone[leaf]=alone.GetValueOrDefault(leaf)+ms;
                }
                at=now;int f=e.GetProperty("frame").GetInt32();
                if(e.GetProperty("type").GetString()=="O")stack.Add(f);else if(stack.LastIndexOf(f) is >=0 and var k)stack.RemoveAt(k);
            }
            string Short(string n)=>n.Length>150?n[..150]:n;
            busy.Add((all,$"  thread {one.GetProperty("name").GetString()} busy {all:F0} ms\n"+string.Concat(inside.Where(x=>names[x.Key].Contains("DrewOrbit")).OrderByDescending(x=>x.Value).Take(45).Select(x=>$"    in {x.Value,7:F0} {Short(names[x.Key])}\n"))+
                string.Concat(alone.OrderByDescending(x=>x.Value).Take(15).Select(x=>$"    at {x.Value,7:F0} {Short(x.Key)}\n"))));
        }
        foreach(var (_,text) in busy.OrderByDescending(b=>b.All).Take(5))Say(text);
    }
}
