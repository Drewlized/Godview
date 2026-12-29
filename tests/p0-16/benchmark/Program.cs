using DrewOrbit;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

if(args.Contains("--self-test")){SelfTest();int schedulerChecks=ResourceBudgetScheduler.SelfTest();Console.WriteLine($"PASS {schedulerChecks} deterministic resource-scheduler checks; no devices or models were used.");return;}
string Required(string key){int i=Array.IndexOf(args,key);if(i<0||i+1>=args.Length)throw new ArgumentException($"Missing {key}.");return args[i+1];}
bool Flag(string key)=>args.Contains(key,StringComparer.OrdinalIgnoreCase);
string model=Required("--model");
if(model is not ("2B" or "4B" or "8B" or "27B"))throw new ArgumentException("Supported model names: 2B, 4B, 8B, 27B.");
string engineDir=Path.GetFullPath(Required("--engine-dir"));
string manifestPath=Path.GetFullPath(Required("--manifest"));
string suffix=model switch{"2B"=>"-2B","4B"=>"-4B","27B"=>"-27B",_=>""};
string[] names=ModelSafety.Required(suffix);
if(Flag("--execute")){if(!Flag("--confirm-idle"))throw new InvalidOperationException("Inference requires --confirm-idle after verifying the personal Godview app and other inference workload are not active.");if(Value("--output") is not string outPath)throw new ArgumentException("Inference mode requires --output for privacy-safe measurements.");if(File.Exists(Path.GetFullPath(outPath)))throw new IOException("Output file already exists; choose a new path.");EnsureIdle();}
var verificationClock=Stopwatch.StartNew();
var trusted=File.ReadLines(manifestPath).Select(line=>line.Split(' ',StringSplitOptions.RemoveEmptyEntries)).Where(p=>p.Length>=2 && p[0].Length==64).ToDictionary(p=>p[1],p=>p[0],StringComparer.Ordinal);
var assets=new List<(string Name,string Path,string Hash)>();
foreach(string name in names){if(!trusted.TryGetValue(name,out string? hash))throw new InvalidDataException($"No pinned hash for required asset '{name}'.");string path=Path.GetFullPath(Path.Combine(engineDir,name));if(!File.Exists(path))throw new FileNotFoundException($"Required local model asset is absent: {name}");if(!ModelSafety.VerifyFile(path,hash,CancellationToken.None))throw new InvalidDataException($"Production verifier rejected required asset: {name}");assets.Add((name,path,hash));}
double assetVerificationMs=verificationClock.Elapsed.TotalMilliseconds;
string engine=Path.Combine(engineDir,"llama-server.exe");if(!File.Exists(engine))throw new FileNotFoundException("llama-server.exe was not found in the selected engine directory.");
var versionClock=Stopwatch.StartNew();string version=RunCapture(engine,"--version");double engineVersionQueryMs=versionClock.Elapsed.TotalMilliseconds;
var summary=new {schema=1,model,engineVersion=version.Trim(),engineVersionQueryMs,assetVerificationMs,engineSha256=FileSha256(engine),modelAssets=assets.Select(x=>new{name=x.Name,sha256=x.Hash,bytes=new FileInfo(x.Path).Length}),verifiedWith="ModelSafety.VerifyFile",cpu=CpuName(),availableMemoryBytes=GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,os=RuntimeInformation.OSDescription,architecture=RuntimeInformation.ProcessArchitecture.ToString(),processorCount=Environment.ProcessorCount,mode=Flag("--execute")?"execution":"verification-only",createdUtc=DateTimeOffset.UtcNow};
if(!Flag("--execute")){Console.WriteLine(JsonSerializer.Serialize(summary));return;}
int repetitions=int.TryParse(Value("--repetitions"),out int rep)?Math.Clamp(rep,1,20):3;
int requests=int.TryParse(Value("--requests-per-launch"),out int req)?Math.Clamp(req,1,30):5;
int threads=int.TryParse(Value("--threads"),out int th)?Math.Clamp(th,1,Environment.ProcessorCount):6;
int cacheRamMiB=int.TryParse(Value("--cache-ram"),out int cache)?cache:0;if(cacheRamMiB is <0 or >65536)throw new ArgumentOutOfRangeException("--cache-ram","Choose a bounded cache size from 0 to 65536 MiB.");
bool cacheIdleSlots=Flag("--cache-idle-slots");if(cacheIdleSlots&&cacheRamMiB==0)throw new ArgumentException("--cache-idle-slots requires a nonzero --cache-ram.");
string promptMode=Value("--prompt-mode")??"rotate";if(promptMode is not ("rotate" or "repeat"))throw new ArgumentException("Prompt mode must be rotate or repeat.");
string backend=Value("--backend")??"Vulkan";if(backend is not ("Vulkan" or "CPU"))throw new ArgumentException("Backend must be Vulkan or CPU.");
string device=backend=="CPU"?"none":Value("--device")??"Vulkan0";
var images=Values("--image").Select(Path.GetFullPath).ToArray();
if(images.Any(p=>!File.Exists(p)))throw new FileNotFoundException("An image fixture does not exist.");
string output=Path.GetFullPath(Required("--output"));Directory.CreateDirectory(Path.GetDirectoryName(output)!);
var starts=new List<double>();var firsts=new List<double>();var totals=new List<double>();var firstRequestPerProcess=new List<double>();var laterRequestsSameProcess=new List<double>();var speeds=new List<double>();var records=new List<object>();
string? gpuBefore=GpuSnapshot();
for(int launch=1;launch<=repetitions;launch++){
    int port=FreePort();string key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));var launchClock=Stopwatch.StartNew();
    var info=new ProcessStartInfo(engine){WorkingDirectory=engineDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    Add(info,"--host","127.0.0.1","--port",port.ToString(),"-m",assets[0].Path,"--mmproj",assets[^1].Path,"-c","12288","-np","2","-kvu","--kv-unified-per-slot","11264","--offline","-t",threads.ToString());
    if(device=="none")Add(info,"-ngl","0","--no-mmproj-offload");else if(model=="27B")Add(info,"-ngl","auto","--fit","on","--fit-target","1600","--reasoning","off","-ub","256","-ctk","q8_0","-ctv","q8_0","-fa","on");else Add(info,"-ngl","99","-ub","128");
    Add(info,"-dev",device,"--no-webui","--metrics","--sleep-idle-seconds","180","--cache-ram",cacheRamMiB.ToString(),cacheIdleSlots?"--cache-idle-slots":"--no-cache-idle-slots");
    info.Environment["LLAMA_API_KEY"]=key;
    using var server=Process.Start(info)??throw new IOException("Could not start the selected local inference engine.");
    try{server.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
    server.OutputDataReceived+=(_,_)=>{};server.ErrorDataReceived+=(_,_)=>{};server.BeginOutputReadLine();server.BeginErrorReadLine();
    try{
        using var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){BaseAddress=new Uri($"http://127.0.0.1:{port}/"),Timeout=Timeout.InfiniteTimeSpan};
        http.DefaultRequestHeaders.Authorization=new("Bearer",key);
        bool ready=false;
        while(launchClock.Elapsed<TimeSpan.FromSeconds(model=="27B"?180:120) && !server.HasExited){try{using var tick=new CancellationTokenSource(TimeSpan.FromMilliseconds(400));using var h=await http.GetAsync("health",tick.Token);if(h.IsSuccessStatusCode){ready=true;break;}}catch(HttpRequestException){}catch(OperationCanceledException){}}
        if(!ready)throw new IOException(server.HasExited?$"Engine exited with code {server.ExitCode} before readiness.":"Engine did not become healthy within the model startup limit.");
        double startupMs=launchClock.Elapsed.TotalMilliseconds;long readyWorkingSetBytes=server.WorkingSet64;starts.Add(startupMs);
        for(int request=1;request<=requests;request++){
            var metricsBefore=await Metrics(http);var cpuBefore=Cpu(server);long memoryBefore=server.WorkingSet64;
            var payloadClock=Stopwatch.StartNew();byte[] payload=BuildPayload(images,request,promptMode);double payloadBuildMs=payloadClock.Elapsed.TotalMilliseconds;
            var clock=Stopwatch.StartNew();double? first=null;int chunks=0,characters=0;bool done=false;
            using var message=new HttpRequestMessage(HttpMethod.Post,"v1/chat/completions"){Content=new ByteArrayContent(payload)};message.Content.Headers.ContentType=new("application/json");
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(100));using var response=await http.SendAsync(message,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            if(!response.IsSuccessStatusCode)throw new IOException($"Inference request failed with HTTP {(int)response.StatusCode}.");
            using var reader=new StreamReader(await response.Content.ReadAsStreamAsync(timeout.Token));
            while(await reader.ReadLineAsync(timeout.Token) is string line){if(!line.StartsWith("data: ",StringComparison.Ordinal))continue;if(line.Trim()=="data: [DONE]"){done=true;break;}using var doc=JsonDocument.Parse(line.AsMemory(6));if(doc.RootElement.TryGetProperty("choices",out var choices)&&choices.GetArrayLength()>0&&choices[0].TryGetProperty("delta",out var delta)&&delta.TryGetProperty("content",out var content)&&content.ValueKind==JsonValueKind.String){string piece=content.GetString()??"";if(piece.Length>0){first??=clock.Elapsed.TotalMilliseconds;chunks++;characters+=piece.Length;}}}
            if(!done)throw new IOException("Inference stream ended without its completion marker.");
            double totalMs=clock.Elapsed.TotalMilliseconds;firsts.Add(first??totalMs);totals.Add(totalMs);if(request==1)firstRequestPerProcess.Add(totalMs);else laterRequestsSameProcess.Add(totalMs);
            var metricsAfter=await Metrics(http);double? tps=Rate(metricsBefore,"llamacpp:tokens_predicted_total","llamacpp:tokens_predicted_seconds_total",metricsAfter);if(tps is double speed)speeds.Add(speed);
            var sample=new {launch,request,model,backend,device,threads,cacheRamMiB,cacheIdleSlots,promptMode,launchToReadyMs=startupMs,readyWorkingSetBytes,payloadBuildMs,timeToFirstContentMs=first,totalResponseMs=totalMs,streamChunks=chunks,outputCharacters=characters,generatedTokensPerSecond=tps,serverCpuMs=Cpu(server) is TimeSpan cpuAfter && cpuBefore is TimeSpan cpuStart?(double?)Math.Max(0,(cpuAfter-cpuStart).TotalMilliseconds):null,serverWorkingSetBeforeBytes=memoryBefore,serverWorkingSetAfterBytes=server.WorkingSet64,promptAndImagesPayloadBytes=payload.Length,metricsAreProcessGlobal= true};records.Add(sample);
        }
    }finally{try{if(!server.HasExited)server.Kill(true);}catch{}try{await server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));}catch{}}
}
string? gpuAfter=GpuSnapshot();var report=new {summary,backend,device,threads,cacheRamMiB,cacheIdleSlots,promptMode,launches=repetitions,requestsPerLaunch=requests,images=images.Select(p=>new{sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))),bytes=new FileInfo(p).Length}),gpuSnapshotBefore=gpuBefore,gpuSnapshotAfter=gpuAfter,gpuSnapshotsAreSystemWide=true,osFileCacheState="uncontrolled",newProcessStartupFirstLaunchMs=starts.Count>0?starts[0]:(double?)null,subsequentNewProcessStartups=Stats(starts.Skip(1).ToList()),firstRequestInProcess=Stats(firstRequestPerProcess),laterRequestsSameProcess=Stats(laterRequestsSameProcess),timeToFirstContent=Stats(firsts),totalResponse=Stats(totals),generatedTokensPerSecond=Stats(speeds),samples=records,rawPromptsAndResponsesRetained=false};using(var resultFile=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){using var writer=new StreamWriter(resultFile);writer.Write(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));}Console.WriteLine($"Wrote privacy-safe measurements for {records.Count} requests to {output}");

string? Value(string key){int i=Array.IndexOf(args,key);return i>=0&&i+1<args.Length?args[i+1]:null;}
string[] Values(string key){var result=new List<string>();for(int i=0;i<args.Length-1;i++)if(args[i]==key)result.Add(args[i+1]);return result.ToArray();}
static void EnsureIdle(){foreach(string name in new[]{"DrewOrbit","Godview","llama-server"})foreach(var p in Process.GetProcessesByName(name)){using(p)if(!p.HasExited)throw new InvalidOperationException($"Refusing inference because process '{name}' is active.");}}
static void Add(ProcessStartInfo info,params string[] values){foreach(string value in values)info.ArgumentList.Add(value);}
static int FreePort(){using var l=new TcpListener(IPAddress.Loopback,0);l.Start();return ((IPEndPoint)l.LocalEndpoint).Port;}
static string FileSha256(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
static string CpuName(){if(!OperatingSystem.IsWindows())return "unknown";try{return Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",null)?.ToString()??"unknown";}catch{return "unknown";}}
static string RunCapture(string exe,string argument){using var p=Process.Start(new ProcessStartInfo(exe,argument){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})??throw new IOException("Could not query engine version.");string stdout=p.StandardOutput.ReadToEnd();string stderr=p.StandardError.ReadToEnd();p.WaitForExit();if(p.ExitCode!=0)throw new IOException("Engine version query failed.");return stdout+stderr;}
static byte[] BuildPayload(string[] images,int request,string promptMode){string[] prompts=["Answer with exactly the result: 41 + 1.","Reply with exactly the word READY.","In one sentence, describe a safe way to confirm a file's checksum."];string prompt=prompts[promptMode=="repeat"?0:(request-1)%prompts.Length];object content;if(images.Length==0)content=prompt;else{var parts=new List<object>();foreach(string image in images)parts.Add(new{type="image_url",image_url=new{url="data:image/"+Path.GetExtension(image).TrimStart('.')+";base64,"+Convert.ToBase64String(File.ReadAllBytes(image))}});parts.Add(new{type="text",text=prompt});content=parts;}var body=new{model="local",messages=new[]{new{role="user",content}},temperature=0,max_tokens=96,stream=true};return JsonSerializer.SerializeToUtf8Bytes(body);}
static async Task<Dictionary<string,double>> Metrics(HttpClient http){try{using var r=await http.GetAsync("metrics");if(!r.IsSuccessStatusCode)return new();string text=await r.Content.ReadAsStringAsync();var result=new Dictionary<string,double>(StringComparer.Ordinal);foreach(string line in text.Split('\n')){if(line.Length==0||line[0]=='#')continue;var p=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);if(p.Length>=2&&double.TryParse(p[^1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value))result[p[0]]=value;}return result;}catch{return new();}}
static double? Rate(Dictionary<string,double> before,string count,string seconds,Dictionary<string,double> after){if(!before.TryGetValue(count,out double a)||!before.TryGetValue(seconds,out double b)||!after.TryGetValue(count,out double c)||!after.TryGetValue(seconds,out double d)||!double.IsFinite(a)||!double.IsFinite(b)||!double.IsFinite(c)||!double.IsFinite(d)||a<0||b<0||c<a||d<=b)return null;double rate=(c-a)/(d-b);return double.IsFinite(rate)?rate:null;}
static TimeSpan? Cpu(Process p){try{return p.HasExited?null:p.TotalProcessorTime;}catch{return null;}}
static string? GpuSnapshot(){try{using var p=Process.Start(new ProcessStartInfo("nvidia-smi","--query-gpu=name,driver_version,memory.total,memory.used,utilization.gpu --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true});if(p==null)return null;string result=p.StandardOutput.ReadToEnd().Trim();p.WaitForExit();return p.ExitCode==0?result:null;}catch{return null;}}
static PercentileSummary Stats(List<double> values){var sorted=values.Order().ToArray();double? Q(double q){if(sorted.Length==0)return null;double pos=(sorted.Length-1)*q;int lo=(int)pos,hi=Math.Min(lo+1,sorted.Length-1);return sorted[lo]+(sorted[hi]-sorted[lo])*(pos-lo);}return new(sorted.Length,Q(.50),sorted.Length>=20?Q(.95):null,sorted.Length>=100?Q(.99):null,sorted);}
static void SelfTest(){var stats=Stats(Enumerable.Range(1,100).Select(x=>(double)x).ToList());if(stats.Count!=100||stats.P50!=50.5||stats.P99!=99.01)throw new Exception("Percentile self-test failed.");var before=new Dictionary<string,double>{{"count",10},{"seconds",2}};var after=new Dictionary<string,double>{{"count",25},{"seconds",5}};if(Rate(before,"count","seconds",after)!=5)throw new Exception("Metric-rate self-test failed.");if(Rate(before,"count","seconds",new Dictionary<string,double>{{"count",2},{"seconds",5}})!=null)throw new Exception("Counter-reset self-test failed.");if(Rate(before,"count","seconds",new Dictionary<string,double>{{"count",double.NaN},{"seconds",5}})!=null)throw new Exception("Nonfinite-metric self-test failed.");if(Rate(before,"count","seconds",new Dictionary<string,double>{{"count",15},{"seconds",double.PositiveInfinity}})!=null)throw new Exception("Invalid-duration self-test failed.");Console.WriteLine("PASS benchmark percentile and metric-rate self-tests; no models or engine were loaded.");}
record PercentileSummary(int Count,double? P50,double? P95,double? P99,double[] Samples);
