using DrewOrbit;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

if(ProcessTestFixture.TryHandle(args))return;
if(args.Contains("--self-test")){SelfTest();int schedulerChecks=ResourceBudgetScheduler.SelfTest();Console.WriteLine($"PASS {schedulerChecks} deterministic resource-scheduler checks; no devices or models were used.");int processChecks=await ProcessSelfTest();Console.WriteLine($"PASS {processChecks} bounded-process and hardware-telemetry checks; no inference was started.");return;}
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
var versionClock=Stopwatch.StartNew();string version=await RunCapture(engine,"--version");double engineVersionQueryMs=versionClock.Elapsed.TotalMilliseconds;
var summary=new {schema=2,model,engineVersion=version.Trim(),engineVersionQueryMs,assetVerificationMs,engineSha256=FileSha256(engine),modelAssets=assets.Select(x=>new{name=x.Name,sha256=x.Hash,bytes=new FileInfo(x.Path).Length}),verifiedWith="ModelSafety.VerifyFile",cpu=CpuName(),availableMemoryBytes=GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,os=RuntimeInformation.OSDescription,architecture=RuntimeInformation.ProcessArchitecture.ToString(),processorCount=Environment.ProcessorCount,mode=Flag("--execute")?"execution":"verification-only",createdUtc=DateTimeOffset.UtcNow};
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
var imageExpected=Values("--image-expected");if(images.Length!=imageExpected.Length)throw new ArgumentException("Provide one independently authored --image-expected label for each --image fixture.");if(imageExpected.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>128))throw new ArgumentException("Visual fixture contracts must be nonempty labels of at most 128 characters.");
string output=Path.GetFullPath(Required("--output"));Directory.CreateDirectory(Path.GetDirectoryName(output)!);
var starts=new List<double>();var firsts=new List<double>();var totals=new List<double>();var correctTotals=new List<double>();var firstRequestPerProcess=new List<double>();var laterRequestsSameProcess=new List<double>();var speeds=new List<double>();var records=new List<object>();var responseStatuses=new Dictionary<string,int>(StringComparer.Ordinal);int correctResponseCount=0;
var gpuBeforeClock=Stopwatch.StartNew();string? gpuBefore=await GpuSnapshot();double gpuBeforeMs=gpuBeforeClock.Elapsed.TotalMilliseconds;
for(int launch=1;launch<=repetitions;launch++){
    int port=FreePort();string key=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));string backendGenerationId=Guid.NewGuid().ToString("N");var launchClock=Stopwatch.StartNew();
    var info=new ProcessStartInfo(engine){WorkingDirectory=engineDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    Add(info,"--host","127.0.0.1","--port",port.ToString(),"-m",assets[0].Path,"--mmproj",assets[^1].Path,"-c","12288","-np","2","-kvu","--kv-unified-per-slot","11264","--offline","-t",threads.ToString());
    if(device=="none")Add(info,"-ngl","0","--no-mmproj-offload");else if(model=="27B")Add(info,"-ngl","auto","--fit","on","--fit-target","1600","--reasoning","off","-ub","256","-ctk","q8_0","-ctv","q8_0","-fa","on");else Add(info,"-ngl","99","-ub","128");
    Add(info,"-dev",device,"--no-webui","--metrics","--sleep-idle-seconds","180","--cache-ram",cacheRamMiB.ToString(),cacheIdleSlots?"--cache-idle-slots":"--no-cache-idle-slots");
    info.Environment["LLAMA_API_KEY"]=key;
    using var containedServer=ContainedProcess.Start(info,65_536);var server=containedServer.Process;
    try{server.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
    try{
        using var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){BaseAddress=new Uri($"http://127.0.0.1:{port}/"),Timeout=Timeout.InfiniteTimeSpan};
        http.DefaultRequestHeaders.Authorization=new("Bearer",key);
        bool ready=false;
        while(launchClock.Elapsed<TimeSpan.FromSeconds(model=="27B"?180:120) && !server.HasExited){try{using var tick=new CancellationTokenSource(TimeSpan.FromMilliseconds(400));using var h=await http.GetAsync("health",tick.Token);if(h.IsSuccessStatusCode){ready=true;break;}}catch(HttpRequestException){}catch(OperationCanceledException){}}
        if(!ready)throw new IOException(server.HasExited?$"Engine exited with code {server.ExitCode} before readiness.":"Engine did not become healthy within the model startup limit.");
        double startupMs=launchClock.Elapsed.TotalMilliseconds;long readyWorkingSetBytes=server.WorkingSet64;starts.Add(startupMs);
        for(int request=1;request<=requests;request++){
            var metricsBeforeClock=Stopwatch.StartNew();var metricsBefore=await Metrics(http,backendGenerationId);double metricsBeforeMs=metricsBeforeClock.Elapsed.TotalMilliseconds;var cpuBefore=Cpu(server);long memoryBefore=server.WorkingSet64;
            var payloadClock=Stopwatch.StartNew();var prepared=BuildPayload(images,imageExpected,request,promptMode);byte[] payload=prepared.Payload;double payloadBuildMs=payloadClock.Elapsed.TotalMilliseconds;
            var clock=Stopwatch.StartNew();StreamMeasurement? measurement=null;string responseStatus="TransportError";int? httpStatus=null;bool clientTimedOut=false,backendTerminationConfirmed=false;
            using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(100)))
            {
                try
                {
                    using var message=new HttpRequestMessage(HttpMethod.Post,"v1/chat/completions"){Content=new ByteArrayContent(payload)};message.Content.Headers.ContentType=new("application/json");
                    using var response=await http.SendAsync(message,HttpCompletionOption.ResponseHeadersRead,timeout.Token);httpStatus=(int)response.StatusCode;
                    if(!response.IsSuccessStatusCode)responseStatus="HttpError";
                    else
                    {
                        using var reader=new StreamReader(await response.Content.ReadAsStreamAsync(timeout.Token));var lines=new List<string>(32);long streamCharacters=0;bool oversized=false;
                        while(await reader.ReadLineAsync(timeout.Token) is string line){streamCharacters+=line.Length;if(line.Length>1_000_000||streamCharacters>1_000_000){oversized=true;continue;}if(!oversized)lines.Add(line);}
                        measurement=oversized?new("OversizedResponse",null,0,0,"",null):BenchmarkResponses.Parse(lines,prepared.Contract.Expected,()=>clock.Elapsed.TotalMilliseconds);responseStatus=measurement.Status;
                    }
                }
                catch(OperationCanceledException)when(timeout.IsCancellationRequested){responseStatus="TimedOut";clientTimedOut=true;}
                catch(HttpRequestException){responseStatus=server.HasExited?"BackendExited":"TransportError";}
                catch(IOException){responseStatus=server.HasExited?"BackendExited":"TransportError";}
            }
            if(clientTimedOut){backendTerminationConfirmed=await containedServer.TerminateTreeAsync(TimeSpan.FromSeconds(5));if(!backendTerminationConfirmed)throw new ProcessTreeCleanupException(server.Id,false,"The client request timed out and the inference server process tree could not be confirmed stopped.");responseStatus="TimedOutBackendStopped";}
            if(server.HasExited&&!backendTerminationConfirmed)responseStatus="BackendExited";
            double totalMs=clock.Elapsed.TotalMilliseconds;double? first=measurement?.FirstContentMs;int chunks=measurement?.Chunks??0,characters=measurement?.OutputCharacters??0;
            totals.Add(totalMs);if(first is double firstValue)firsts.Add(firstValue);if(responseStatus=="Correct"){correctResponseCount++;correctTotals.Add(totalMs);}responseStatuses[responseStatus]=responseStatuses.GetValueOrDefault(responseStatus)+1;
            if(request==1)firstRequestPerProcess.Add(totalMs);else laterRequestsSameProcess.Add(totalMs);
            var metricsAfterClock=Stopwatch.StartNew();var metricsAfter=backendTerminationConfirmed?new MetricSnapshot(backendGenerationId,new()):await Metrics(http,backendGenerationId);double metricsAfterMs=metricsAfterClock.Elapsed.TotalMilliseconds;double? tps=Rate(metricsBefore,"llamacpp:tokens_predicted_total","llamacpp:tokens_predicted_seconds_total",metricsAfter);if(tps is double speed)speeds.Add(speed);
            var sample=new {launch,request,model,backend,device,threads,cacheRamMiB,cacheIdleSlots,promptMode,launchToReadyMs=startupMs,readyWorkingSetBytes,payloadBuildMs,responseStatus,responseContractId=prepared.Contract.Id,responseKind=prepared.Contract.Kind,httpStatus,timeToFirstContentMs=first,totalResponseMs=totalMs,streamChunks=chunks,outputCharacters=characters,finishReason=measurement?.FinishReason,backendTerminationConfirmed,processAggregateTokensPerSecond=tps,backendMetricsBeforeMs=metricsBeforeMs,backendMetricsAfterMs=metricsAfterMs,metricRateAttributableToSingleRequest=false,metricsScope="server-process aggregate; concurrent requests may contribute",backendGenerationId,backendProcessId=server.Id,serverCpuMs=Cpu(server) is TimeSpan cpuAfter && cpuBefore is TimeSpan cpuStart?(double?)Math.Max(0,(cpuAfter-cpuStart).TotalMilliseconds):null,serverWorkingSetBeforeBytes=memoryBefore,serverWorkingSetAfterBytes=WorkingSet(server),promptAndImagesPayloadBytes=payload.Length,metricsAreProcessGlobal=true};records.Add(sample);
            if(backendTerminationConfirmed||server.HasExited)break;
        }
    }finally{uint? activeBeforeStop=containedServer.ActiveProcessCount;bool cleanupConfirmed=await containedServer.TerminateTreeAsync(TimeSpan.FromSeconds(5));if(!cleanupConfirmed)throw new ProcessTreeCleanupException(server.Id,false,$"Inference server process-tree cleanup was not confirmed; active count before stop was {activeBeforeStop?.ToString()??"unavailable"}.");}
}
var gpuAfterClock=Stopwatch.StartNew();string? gpuAfter=await GpuSnapshot();double gpuAfterMs=gpuAfterClock.Elapsed.TotalMilliseconds;var report=new {summary,backend,device,threads,cacheRamMiB,cacheIdleSlots,promptMode,launches=repetitions,requestsPerLaunch=requests,visualFixtureContracts=images.Select((p,i)=>new{sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))),bytes=new FileInfo(p).Length,contractId=$"visual-fixture-{i+1}"}),responseStatuses,correctResponseCount,failedOrIncorrectResponseCount=records.Count-correctResponseCount,gpuSnapshotBefore=gpuBefore,gpuSnapshotAfter=gpuAfter,gpuSnapshotBeforeMs=gpuBeforeMs,gpuSnapshotAfterMs=gpuAfterMs,gpuSnapshotsAreSystemWide=true,osFileCacheState="uncontrolled",newProcessStartupFirstLaunchMs=starts.Count>0?starts[0]:(double?)null,subsequentNewProcessStartups=Stats(starts.Skip(1).ToList()),firstRequestInProcess=Stats(firstRequestPerProcess),laterRequestsSameProcess=Stats(laterRequestsSameProcess),firstContentSampleCount=firsts.Count,timeToFirstUsableContent=Stats(firsts),totalResponseAllAttempts=Stats(totals),totalResponseCorrectOnly=Stats(correctTotals),processAggregateTokensPerSecond=Stats(speeds),samples=records,rawPromptsAndResponsesRetained=false};using(var resultFile=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read)){using var writer=new StreamWriter(resultFile);writer.Write(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));}Console.WriteLine($"Wrote privacy-safe measurements for {records.Count} requests to {output}");

string? Value(string key){int i=Array.IndexOf(args,key);return i>=0&&i+1<args.Length?args[i+1]:null;}
string[] Values(string key){var result=new List<string>();for(int i=0;i<args.Length-1;i++)if(args[i]==key)result.Add(args[i+1]);return result.ToArray();}
static void EnsureIdle(){foreach(string name in new[]{"DrewOrbit","Godview","llama-server"})foreach(var p in Process.GetProcessesByName(name)){using(p)if(!p.HasExited)throw new InvalidOperationException($"Refusing inference because process '{name}' is active.");}}
static void Add(ProcessStartInfo info,params string[] values){foreach(string value in values)info.ArgumentList.Add(value);}
static int FreePort(){using var l=new TcpListener(IPAddress.Loopback,0);l.Start();return ((IPEndPoint)l.LocalEndpoint).Port;}
static string FileSha256(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
static string CpuName(){if(!OperatingSystem.IsWindows())return "unknown";try{return Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",null)?.ToString()??"unknown";}catch{return "unknown";}}
static async Task<string> RunCapture(string exe,string argument){var info=new ProcessStartInfo(exe);info.ArgumentList.Add(argument);ProcessCapture capture=await BoundedProcess.RunAsync(info,TimeSpan.FromSeconds(5),maxCaptureChars:65536);if(capture.ExitCode!=0||capture.StdoutTruncated||capture.StderrTruncated)throw new IOException("Engine version query failed or exceeded its output limit.");return capture.Stdout+capture.Stderr;}
static (byte[] Payload,ExpectedResponseContract Contract) BuildPayload(string[] images,string[] expectedImageLabels,int request,string promptMode){ExpectedResponseContract contract=images.Length==0?BenchmarkResponses.ForText(request,promptMode):BenchmarkResponses.ForImage(request,expectedImageLabels);object content;if(images.Length==0)content=contract.Prompt;else{int index=(request-1)%images.Length;string image=images[index];var parts=new object[]{new{type="image_url",image_url=new{url="data:image/"+Path.GetExtension(image).TrimStart('.')+";base64,"+Convert.ToBase64String(File.ReadAllBytes(image))}},new{type="text",text=contract.Prompt}};content=parts;}var body=new{model="local",messages=new[]{new{role="user",content}},temperature=0,max_tokens=96,stream=true};return(JsonSerializer.SerializeToUtf8Bytes(body),contract);}
static async Task<MetricSnapshot> Metrics(HttpClient http,string generation){try{using var timeout=new CancellationTokenSource(TimeSpan.FromMilliseconds(500));using var r=await http.GetAsync("metrics",timeout.Token);if(!r.IsSuccessStatusCode)return new(generation,new());string text=await r.Content.ReadAsStringAsync(timeout.Token);var result=new Dictionary<string,double>(StringComparer.Ordinal);foreach(string line in text.Split('\n')){if(line.Length==0||line[0]=='#')continue;var p=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);if(p.Length>=2&&double.TryParse(p[^1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value))result[p[0]]=value;}return new(generation,result);}catch{return new(generation,new());}}
static double? Rate(MetricSnapshot before,string count,string seconds,MetricSnapshot after){if(before.Generation!=after.Generation)return null;var aValues=before.Values;var afterValues=after.Values;if(!aValues.TryGetValue(count,out double a)||!aValues.TryGetValue(seconds,out double b)||!afterValues.TryGetValue(count,out double c)||!afterValues.TryGetValue(seconds,out double d)||!double.IsFinite(a)||!double.IsFinite(b)||!double.IsFinite(c)||!double.IsFinite(d)||a<0||b<0||c<a||d<=b||c>=9007199254740992d||a>=9007199254740992d||Math.Truncate(a)!=a||Math.Truncate(c)!=c)return null;double elapsed=d-b;if(elapsed<0.001)return null;double rate=(c-a)/elapsed;return double.IsFinite(rate)?rate:null;}
static TimeSpan? Cpu(Process p){try{return p.HasExited?null:p.TotalProcessorTime;}catch{return null;}}
static long? WorkingSet(Process p){try{return p.HasExited?null:p.WorkingSet64;}catch{return null;}}
static async Task<string?> GpuSnapshot(){var info=new ProcessStartInfo("nvidia-smi");Add(info,"--query-gpu=name,driver_version,memory.total,memory.used,utilization.gpu","--format=csv,noheader,nounits");try{ProcessCapture capture=await BoundedProcess.RunAsync(info,TimeSpan.FromSeconds(3),maxCaptureChars:16384);return capture.ExitCode==0&&!capture.StdoutTruncated&&TryParseGpuSnapshot(capture.Stdout,out string normalized)?normalized:null;}catch{return null;}}
static bool TryParseGpuSnapshot(string output,out string normalized){normalized="";var rows=new List<string>();foreach(string line in output.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries)){string[] fields=line.Split(',').Select(x=>x.Trim()).ToArray();if(fields.Length!=5||fields[0].Length==0||fields[1].Length==0||!long.TryParse(fields[2],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out long total)||!long.TryParse(fields[3],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out long used)||!double.TryParse(fields[4],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double utilization)||total<=0||used<0||used>total||!double.IsFinite(utilization)||utilization<0||utilization>100)return false;rows.Add($"{fields[0]}, {fields[1]}, {total}, {used}, {utilization.ToString(System.Globalization.CultureInfo.InvariantCulture)}");}if(rows.Count==0)return false;normalized=string.Join(Environment.NewLine,rows);return true;}
static async Task<int> ProcessSelfTest()
{
    if(!OperatingSystem.IsWindows()){Console.WriteLine("SKIP Windows Job Object process checks outside Windows.");return 0;}
    int passed=0;void Check(bool ok,string name){if(!ok)throw new Exception("FAIL process self-test: "+name);Console.WriteLine("PASS process "+name);passed++;}
    int ReadPid(string? output,string key="childPid"){var match=Regex.Match(output??"",Regex.Escape(key)+@"=(\d+)");return match.Success?int.Parse(match.Groups[1].Value):0;}
    var flood=new ProcessStartInfo("pwsh");Add(flood,"-NoLogo","-NoProfile","-Command","[Console]::Out.Write('O' * 200000); [Console]::Error.Write('E' * 200000)");ProcessCapture captured=await BoundedProcess.RunAsync(flood,TimeSpan.FromSeconds(10),maxCaptureChars:250000);
    Check(captured.ExitCode==0&&captured.Stdout.Length==200000&&captured.Stderr.Length==200000&&!captured.StdoutTruncated&&!captured.StderrTruncated&&captured.ProcessTreeTerminationConfirmed,"drains simultaneously saturated stdout and stderr");
    var capped=new ProcessStartInfo("pwsh");Add(capped,"-NoLogo","-NoProfile","-Command","[Console]::Out.Write('O' * 1000); [Console]::Error.Write('E' * 1000)");var cap=await BoundedProcess.RunAsync(capped,TimeSpan.FromSeconds(10),maxCaptureChars:64);
    Check(cap.Stdout.Length==64&&cap.Stderr.Length==64&&cap.StdoutTruncated&&cap.StderrTruncated,"caps oversized output while continuing to drain both pipes");
    var valid="RTX 5080, 621.47, 16303, 2900, 20";Check(TryParseGpuSnapshot(valid,out _)&&!TryParseGpuSnapshot("bad telemetry",out _)&&!TryParseGpuSnapshot("GPU, 1.0, 100, 101, 5",out _)&&!TryParseGpuSnapshot("GPU, 1.0, 100, 5, NaN",out _)&&!TryParseGpuSnapshot("",out _),"accepts valid GPU rows and rejects malformed or contradictory data");
    var hang=new ProcessStartInfo("pwsh");Add(hang,"-NoLogo","-NoProfile","-Command","Start-Sleep -Seconds 30");var timer=Stopwatch.StartNew();
    try{await BoundedProcess.RunAsync(hang,TimeSpan.FromMilliseconds(300));throw new Exception("Expected subprocess deadline.");}
    catch(TimeoutException error){int pid=(int)error.Data["ProcessId"]!;await Task.Delay(50);Check(timer.Elapsed<TimeSpan.FromSeconds(5)&&!ProcessRunning(pid)&&Equals(error.Data["ProcessTreeTerminationConfirmed"],true),"deadline confirms Job Object tree termination and reaps the root");}
    using(var canceled=new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
    {
        var sleeper=new ProcessStartInfo("pwsh");Add(sleeper,"-NoLogo","-NoProfile","-Command","Start-Sleep -Seconds 30");
        try{await BoundedProcess.RunAsync(sleeper,TimeSpan.FromSeconds(10),canceled.Token);throw new Exception("Expected subprocess cancellation.");}
        catch(OperationCanceledException error){int pid=(int)error.Data["ProcessId"]!;await Task.Delay(50);Check(error.CancellationToken==canceled.Token&&!ProcessRunning(pid)&&Equals(error.Data["ProcessTreeTerminationConfirmed"],true),"cancellation confirms tree termination while output drains");}
    }
    try{await BoundedProcess.RunAsync(ProcessTestFixture.Start("--self-test-child-parent-exits"),TimeSpan.FromSeconds(10));Check(false,"parent-exits-first fixture is rejected");}
    catch(ProcessTreeCleanupException error){int child=ReadPid(error.CapturedStdout?.Text);await Task.Delay(50);Check(error.TerminationConfirmed&&child>0&&!ProcessRunning(child)&&error.CapturedStdout?.Text.Contains("descendant-ready",StringComparison.Ordinal)==true,"parent exit with a pipe-holding descendant is contained and reported as an invalid capture");}
    try{await BoundedProcess.RunAsync(ProcessTestFixture.Start("--self-test-child-parent-two"),TimeSpan.FromSeconds(10));Check(false,"partially exited descendant fixture is rejected");}
    catch(ProcessTreeCleanupException error){int longChild=ReadPid(error.CapturedStdout?.Text,"longChildPid"),shortChild=ReadPid(error.CapturedStdout?.Text,"shortChildPid");await Task.Delay(50);Check(error.TerminationConfirmed&&longChild>0&&shortChild>0&&!ProcessRunning(longChild)&&!ProcessRunning(shortChild),"remaining descendant termination is confirmed after a sibling exits");}
    using(var canceledTree=new CancellationTokenSource(TimeSpan.FromMilliseconds(500)))
    {
        try{await BoundedProcess.RunAsync(ProcessTestFixture.Start("--self-test-child-parent-waits"),TimeSpan.FromSeconds(10),canceledTree.Token);throw new Exception("Expected descendant-tree cancellation.");}
        catch(OperationCanceledException error){var output=error.Data["CapturedStdout"] as CapturedText;int child=ReadPid(output?.Text);await Task.Delay(50);Check(Equals(error.Data["ProcessTreeTerminationConfirmed"],true)&&child>0&&!ProcessRunning(child),"cancellation reaps an owned child while parent and pipes are active");}
    }
    try{await BoundedProcess.RunAsync(ProcessTestFixture.Start("--self-test-child-parent-waits"),TimeSpan.FromMilliseconds(400),maxCaptureChars:4096,terminateOverride:_=>false,cleanupTimeout:TimeSpan.FromSeconds(1));throw new Exception("Expected injected job-termination denial.");}
    catch(ProcessTreeCleanupException error){int child=ReadPid(error.CapturedStdout?.Text);await Task.Delay(100);Check(!error.TerminationConfirmed&&child>0&&!ProcessRunning(child),"injected termination denial is reported unconfirmed and kill-on-close contains the descendants");}
    var expiration=Stopwatch.StartNew();
    try{await BoundedProcess.RunAsync(ProcessTestFixture.Start("--self-test-child-parent-waits"),TimeSpan.FromMilliseconds(400),maxCaptureChars:4096,terminateOverride:_=>true,cleanupTimeout:TimeSpan.FromMilliseconds(150));throw new Exception("Expected cleanup deadline.");}
    catch(ProcessTreeCleanupException error){int child=ReadPid(error.CapturedStdout?.Text);await Task.Delay(100);Check(expiration.Elapsed<TimeSpan.FromSeconds(3)&&!error.TerminationConfirmed&&child>0&&!ProcessRunning(child),"cleanup deadline is explicit and kill-on-close retires the owned tree");}
    var crash=new ProcessStartInfo("pwsh");Add(crash,"-NoLogo","-NoProfile","-Command","[Environment]::Exit(23)");var crashed=await BoundedProcess.RunAsync(crash,TimeSpan.FromSeconds(5));Check(crashed.ExitCode==23&&crashed.ProcessTreeTerminationConfirmed,"unexpected nonzero subprocess exit is retained with confirmed tree completion");
    bool repeated=true;for(int i=0;i<3;i++){var cycle=new ProcessStartInfo("pwsh");Add(cycle,"-NoLogo","-NoProfile","-Command","Start-Sleep -Seconds 30");try{await BoundedProcess.RunAsync(cycle,TimeSpan.FromMilliseconds(120));repeated=false;}catch(TimeoutException error){int pid=(int)error.Data["ProcessId"]!;repeated&=Equals(error.Data["ProcessTreeTerminationConfirmed"],true)&&!ProcessRunning(pid);}}
    Check(repeated,"repeated timeout and restart cycles leave no contained root process");
    var unrelatedInfo=new ProcessStartInfo("pwsh");Add(unrelatedInfo,"-NoLogo","-NoProfile","-Command","Start-Sleep -Seconds 30");using(var unrelated=Process.Start(unrelatedInfo)??throw new IOException("Could not start isolated unrelated-process fixture."))
    {
        try{var shortRun=new ProcessStartInfo("pwsh");Add(shortRun,"-NoLogo","-NoProfile","-Command","Write-Output isolated");var result=await BoundedProcess.RunAsync(shortRun,TimeSpan.FromSeconds(5));Check(result.ExitCode==0&&!unrelated.HasExited,"contained cleanup leaves an unrelated process running");}
        finally{try{if(!unrelated.HasExited)unrelated.Kill();await unrelated.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));}catch{}}
    }
    try{await BoundedProcess.RunAsync(new ProcessStartInfo("godview-intentionally-missing-telemetry-tool.exe"),TimeSpan.FromSeconds(1));Check(false,"unavailable telemetry command is not accepted");}
    catch(System.ComponentModel.Win32Exception){Check(true,"unavailable telemetry command is handled as unavailable");}
    return passed;
}
static bool ProcessRunning(int id){try{using var process=Process.GetProcessById(id);return !process.HasExited;}catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}}
static PercentileSummary Stats(List<double> values){var sorted=values.Where(x=>double.IsFinite(x)&&x>=0).Order().ToArray();int invalid=values.Count-sorted.Length;double? Q(double q){if(sorted.Length==0)return null;double pos=(sorted.Length-1)*q;int lo=(int)pos,hi=Math.Min(lo+1,sorted.Length-1);return sorted[lo]+(sorted[hi]-sorted[lo])*(pos-lo);}return new(sorted.Length,invalid,Q(.50),sorted.Length>=20?Q(.95):null,sorted.Length>=100?Q(.99):null,sorted);}
static void SelfTest()
{
    void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    var stats=Stats(Enumerable.Range(1,100).Select(x=>(double)x).ToList());Check(stats.Count==100&&stats.InvalidCount==0&&stats.P50==50.5&&stats.P99==99.01,"Percentile self-test failed.");
    var filtered=Stats([1,2,3,double.NaN,double.PositiveInfinity,double.NegativeInfinity,-1]);Check(filtered.Count==3&&filtered.InvalidCount==4&&filtered.P50==2&&filtered.P95 is null&&filtered.P99 is null,"Invalid/insufficient percentile sample self-test failed.");Check(Stats([]).P50 is null,"Empty percentile population self-test failed.");
    MetricSnapshot Snapshot(string generation,double count,double seconds)=>new(generation,new(){{"count",count},{"seconds",seconds}});var before=Snapshot("server-a",10,2);
    Check(Rate(before,"count","seconds",Snapshot("server-a",25,5))==5,"Metric-rate self-test failed.");Check(Rate(before,"count","seconds",Snapshot("server-a",2,5)) is null,"Counter reset must invalidate a rate.");
    Check(Rate(before,"count","seconds",Snapshot("server-a",double.NaN,5)) is null&&Rate(before,"count","seconds",Snapshot("server-a",double.PositiveInfinity,5)) is null&&Rate(before,"count","seconds",Snapshot("server-a",25,double.NegativeInfinity)) is null,"NaN and infinite counters or timers must be rejected.");
    Check(Rate(Snapshot("server-a",-1,2),"count","seconds",Snapshot("server-a",1,5)) is null&&Rate(Snapshot("server-a",1,-1),"count","seconds",Snapshot("server-a",2,5)) is null,"Negative counters and timers must be rejected.");
    Check(Rate(before,"missing","seconds",Snapshot("server-a",25,5)) is null&&Rate(before,"count","missing",Snapshot("server-a",25,5)) is null&&Rate(before,"count","seconds",new MetricSnapshot("server-a",new(){{"count",25}})) is null,"Missing counters must invalidate a rate.");
    Check(Rate(before,"count","seconds",Snapshot("server-a",15,2)) is null&&Rate(before,"count","seconds",Snapshot("server-a",15,2.0005)) is null,"Zero and near-zero intervals must invalidate a rate.");
    Check(Rate(before,"count","seconds",Snapshot("server-b",25,5)) is null,"Backend-generation identity change must invalidate a rate.");
    Check(Rate(Snapshot("server-a",9007199254740992d,2),"count","seconds",Snapshot("server-a",9007199254741000d,5)) is null,"Counter precision limit must invalidate a rate.");
    Check(Rate(before,"count","seconds",Snapshot("server-a",115,5))==35,"Aggregate metric deltas are reported only as backend aggregate throughput.");
    Check(double.IsFinite(Rate(Snapshot("server-a",0,0),"count","seconds",Snapshot("server-a",9007199254740991d,0.001))??double.NaN),"Largest accepted rate boundary must remain finite.");
    double timestamp=8;var correct=BenchmarkResponses.Parse(["data: {\"choices\":[{\"delta\":{\"content\":\"42\"},\"finish_reason\":null}]}","data: {\"choices\":[{\"delta\":{},\"finish_reason\":\"stop\"}]}","data: [DONE]"],"42",()=>timestamp);
    Check(correct.Status=="Correct"&&correct.FirstContentMs==8&&correct.OutputCharacters==2,"Exact response contract validates usable streamed content.");
    var noContent=BenchmarkResponses.Parse(["data: {\"choices\":[{\"delta\":{\"content\":\"  \"},\"finish_reason\":null}]}","data: [DONE]"],"READY",()=>timestamp);
    Check(noContent.Status=="NoUsableContent"&&noContent.FirstContentMs is null,"Empty completed stream has no first-content sample.");
    Check(BenchmarkResponses.Parse(["data: {not-json}","data: [DONE]"],"42",()=>timestamp).Status=="MalformedResponse","Malformed stream is retained as an invalid category.");
    Check(BenchmarkResponses.Parse(["data: {\"choices\":[{\"delta\":{\"content\":\"42\"},\"finish_reason\":null}]}"],"42",()=>timestamp).Status=="Incomplete","Missing completion marker remains incomplete.");
    Check(BenchmarkResponses.Parse(["data: {\"choices\":[{\"delta\":{\"content\":\"41\"},\"finish_reason\":null}]}","data: [DONE]"],"42",()=>timestamp).Status=="IncorrectResponse","A completed but wrong answer is not successful.");
    Check(BenchmarkResponses.Parse(["data: {\"choices\":[{\"delta\":{\"content\":\"4\"},\"finish_reason\":\"length\"}]}","data: [DONE]"],"42",()=>timestamp).Status=="Truncated","Length-limited output is classified as truncated.");
    Check(BenchmarkResponses.Parse(["data: {\"choices\":[{\"delta\":{\"tool_calls\":[]},\"finish_reason\":null}]}","data: [DONE]"],"42",()=>timestamp).Status=="UnexpectedOutputFormat","Tool-call output is not accepted as a text answer.");
    Check(BenchmarkResponses.ForText(1,"rotate").Expected=="42"&&BenchmarkResponses.ForText(1,"repeat").Id=="math-42"&&BenchmarkResponses.ForText(2,"rotate").Expected=="READY","Text benchmark uses independently authored expected contracts.");
    var visualContract=BenchmarkResponses.ForImage(1,["blue circle"]);Check(visualContract.Kind=="visual-fixture"&&BenchmarkResponses.Parse(["data: {\"choices\":[{\"delta\":{\"content\":\"blue circle\"},\"finish_reason\":null}]}","data: [DONE]"],visualContract.Expected,()=>timestamp).Status=="Correct","Visual benchmark requires a matching externally authored fixture contract.");
    Console.WriteLine("PASS benchmark metric attribution, stream contract and percentile integrity self-tests; no models or engine were loaded.");
}
record MetricSnapshot(string Generation,Dictionary<string,double> Values);
record PercentileSummary(int Count,int InvalidCount,double? P50,double? P95,double? P99,double[] Samples);
