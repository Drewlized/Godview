using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DrewOrbit;

// The same made-up requests to every AI model that is already on this PC. No window, no sound, no screen reading.
//   dotnet run -c Release --project tests/ai-speed
//   --models DIR   the folder "engine" with the models and the runtime, if it isn't found by itself
//   --only 2B,4B   only these          --large   also 27B and Qwen4, which need most of the memory
//   --beside       also while Godview is open. It is never closed, and the numbers are slower then.
string? Option(string name){int i=Array.IndexOf(args,name);return i>=0 && i+1<args.Length?args[i+1]:null;}
bool Has(string name)=>args.Contains(name);
string exe=OperatingSystem.IsWindows()?"llama-server.exe":"llama-server";
string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
string? engine=Option("--models")??new[]{Path.Combine(local,"Godview","Models","engine"),Path.Combine(local,"Drew Orbit","Models","engine")}.FirstOrDefault(Directory.Exists);
if(engine==null){Console.WriteLine("No models found. Give their folder with --models.");return 2;}
string? runtime=new[]{Path.Combine(engine,"runtime-b13805"),engine}.FirstOrDefault(d=>File.Exists(Path.Combine(d,exe)));
if(runtime==null){Console.WriteLine("The AI engine is not in the models folder.");return 2;}
bool open=Process.GetProcessesByName("Godview").Length+Process.GetProcessesByName("DrewOrbit").Length+Process.GetProcessesByName("llama-server").Length>0;
if(open && !Has("--beside")){Console.WriteLine("Godview or another AI engine is open. Quit it first for fair numbers, or add --beside. Nothing was started.");return 2;}

const string Q4="Qwen4-35B-A3B/";
(string Name,string Model,string Vision,int Slots,bool Large)[] known=[
    ("2B","model-2B.gguf","vision-2B.gguf",5,false),("4B","model-4B.gguf","vision-4B.gguf",5,false),("8B","model.gguf","vision.gguf",5,false),
    ("27B","model-27B.gguf","vision-27B.gguf",2,true),("Qwen4",Q4+"Qwen4-35B-A3B-UD-Q4_K_M-00001-of-00002.gguf",Q4+"mmproj-F16.gguf",2,true)];
var only=Option("--only")?.Split(',');
var chosen=known.Where(m=>File.Exists(Path.Combine(engine,m.Model)) && File.Exists(Path.Combine(engine,m.Vision)) && (only==null?!m.Large || Has("--large"):only.Contains(m.Name))).ToArray();
if(chosen.Length==0){Console.WriteLine("None of the chosen models is on this PC. Nothing is downloaded.");return 2;}

string rules=Regex.Match(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"rules.txt")),"const string Rules=\"\"\"\\r?\\n(.*?)\\r?\\n\"\"\"",RegexOptions.Singleline).Groups[1].Value;
if(rules.Length<500){Console.WriteLine("Godview's own instructions were not found in the source.");return 2;}
var json=new JsonSerializerOptions{PropertyNameCaseInsensitive=true};
var cases=File.ReadLines(Path.Combine(AppContext.BaseDirectory,"cases.jsonl")).Select(l=>JsonSerializer.Deserialize<Case>(l,json)!).Where(c=>c.Mean!=null).ToArray();

// ---- one engine at a time, started like Godview starts it
async Task<(string Device,int Free)> Card(){
    using var p=Process.Start(new ProcessStartInfo(Path.Combine(runtime,exe),"--list-devices"){WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})!;
    var a=p.StandardOutput.ReadToEndAsync();var b=p.StandardError.ReadToEndAsync();
    if(!p.WaitForExit(15000)){p.Kill();return ("none",0);}
    var best=Regex.Matches(await a+"\n"+await b,@"(?m)^\s*(Vulkan\d+): ([^\r\n]+)").OrderByDescending(m=>m.Value.Contains("NVIDIA")).FirstOrDefault();
    return best==null?("none",0):(best.Groups[1].Value,int.TryParse(Regex.Match(best.Value,@"(\d+) MiB free").Groups[1].Value,out int free)?free:0);
}
var results=new List<object>();
using var whole=new CancellationTokenSource(TimeSpan.FromMinutes(20));
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;whole.Cancel();};
foreach(var m in chosen){
    var (device,free)=await Card();
    long size=(new FileInfo(Path.Combine(engine,m.Model)).Length+new FileInfo(Path.Combine(engine,m.Vision)).Length)>>20;
    // The small ones must fit with room to spare, so nothing else on the screen is disturbed.
    if(device!="none" && !m.Large && free<size+2500){Console.WriteLine($"{m.Name}: skipped, the graphics card has {free:N0} MB free and it needs about {size+2500:N0}.");continue;}
    string placement=m.Name switch{
        _ when device=="none"=>"-ngl 0 --no-mmproj-offload",
        "27B"=>"-ngl auto --fit on --fit-target 4096 --no-mmproj-offload --reasoning off -ub 128 -ctk q8_0 -ctv q8_0 -fa on",
        "Qwen4"=>"--load-mode mmap --lazy-mode on --reasoning off -ub 128 -ngl auto --fit on --fit-target 4800 -fa on",
        _=>"-ngl 99 -ub 128"};
    var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
    string extra=Option("--engine-options")??"-kvu --kv-unified-per-slot 11264 --no-cache-idle-slots --offline --no-slots --cache-ram 0";
    var info=new ProcessStartInfo(Path.Combine(runtime,exe),$"--host 127.0.0.1 --port {port} -m \"{Path.Combine(engine,m.Model)}\" --mmproj \"{Path.Combine(engine,m.Vision)}\" -c 12288 -np {m.Slots} {extra} -t 6 {placement} -dev {device} --no-webui --log-disable")
        {WorkingDirectory=runtime,UseShellExecute=false,CreateNoWindow=true};
    if(device=="none")info.Environment["GGML_VK_VISIBLE_DEVICES"]=",";
    string key=Guid.NewGuid().ToString("N");info.Environment["LLAMA_API_KEY"]=key;
    var clock=Stopwatch.StartNew();
    using var server=Process.Start(info)!;
    // Windows ends the engine when this program ends, however it ends.
    if(OperatingSystem.IsWindows() && !EngineJob.Bind(server)){server.Kill();Console.WriteLine("Windows would not tie the engine to this test, so nothing was measured.");return 2;}
    try{
        try{server.PriorityClass=ProcessPriorityClass.BelowNormal;}catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException){}
        using var http=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new($"http://127.0.0.1:{port}/"),Timeout=TimeSpan.FromSeconds(180)};
        http.DefaultRequestHeaders.Authorization=new("Bearer",key);
        while(true){
            if(server.HasExited || clock.Elapsed.TotalSeconds>150)throw new IOException("it did not start");
            try{using var r=await http.GetAsync("health",whole.Token);if(r.IsSuccessStatusCode)break;}catch(HttpRequestException){}
            await Task.Delay(100,whole.Token);
        }
        double load=clock.Elapsed.TotalSeconds;
        async Task<(string Text,double First,double All,int Words)> Ask(object body){
            var c=Stopwatch.StartNew();double first=0;var text=new StringBuilder();int parts=0;
            using var request=new HttpRequestMessage(HttpMethod.Post,"v1/chat/completions"){Content=JsonContent.Create(body)};
            using var reply=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,whole.Token);
            if(!reply.IsSuccessStatusCode)throw new IOException("the engine refused a request: "+(await reply.Content.ReadAsStringAsync())[..200]);
            using var lines=new StreamReader(await reply.Content.ReadAsStreamAsync(whole.Token));
            while(await lines.ReadLineAsync(whole.Token) is string line){
                if(!line.StartsWith("data: {"))continue;
                using var d=JsonDocument.Parse(line[6..]);
                if(d.RootElement.TryGetProperty("choices",out var cs) && cs.GetArrayLength()>0 && cs[0].GetProperty("delta").TryGetProperty("content",out var t) && t.GetString() is {Length:>0} s){if(first==0)first=c.Elapsed.TotalMilliseconds;text.Append(s);parts++;}
            }
            return (text.ToString(),first,c.Elapsed.TotalMilliseconds,parts);
        }
        object[] Say(string system,object user)=>[new{role="system",content=system},new{role="user",content=user}];
        // The first request after the start also warms up the card. It is not counted.
        await Ask(new{model="local",messages=Say("Answer with one word.","Say ready."),id_slot=1,temperature=0.0,max_tokens=5,stream=true});

        // 1. Which of two controls is meant? The answer is one letter or so.
        var pick=new List<double>();int right=0;
        foreach(var c in cases){
            var draft=FastPlanning.Draft(c.Say,c.Screen,[],_=>false);
            var said=new List<string>();double ms=0;
            foreach(var doubt in draft.Doubts){
                var a=await Ask(new{model="local",messages=Say(FastPlanning.Instructions,FastPlanning.Prompt(draft,doubt)),id_slot=0,temperature=0.0,max_tokens=FastPlanning.ModelTokens,stream=true,grammar=FastPlanning.Grammar});
                said.Add(a.Text);ms+=a.All;
            }
            pick.Add(ms);
            var (plan,_)=FastPlanning.Finish(c.Say,c.Screen,FastPlanning.Settle(draft,[..said]),[],_=>false);
            if(plan==null?c.Want==null:c.Want!=null && plan.Steps.Select(s=>s.Label).SequenceEqual(c.Want))right++;
        }
        // 2. The next step in a window with 60 controls, with Godview's own instructions.
        string[] things=["Apples","Pears","Plums","Cherries","Quinces","Figs","Grapes","Lemons","Melons","Dates","Limes","Peaches","Mangos","Olives","Kiwis","Berries","Nuts","Beans","Peas","Corn"];
        var steps=new List<double>();int stepRight=0;
        for(int i=0;i<10;i++){
            string goal=$"open the price list for {things[i*2].ToLowerInvariant()}";
            string controls=string.Join("\n",things.SelectMany((t,n)=>new[]{$"{n*3+1} Button {t} price list",$"{n*3+2} Button {t} orders",$"{n*3+3} CheckBox Show {t.ToLowerInvariant()}"}));
            var a=await Ask(new{model="local",messages=Say(rules,JsonSerializer.Serialize(new{userGoal=goal,currentView="Market stall\n"+controls,attemptedActions=Array.Empty<string>()})),id_slot=0,temperature=0.0,max_tokens=210,stream=true,response_format=new{type="json_object"}});
            steps.Add(a.All);
            try{using var d=JsonDocument.Parse(a.Text);if(d.RootElement.GetProperty("action").GetString()=="click" && d.RootElement.GetProperty("value").ToString()==(i*2*3+1).ToString())stepRight++;}catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException){}
        }
        // 3. A short answer: how soon the first word comes, and how fast the rest.
        var first=new List<double>();var pace=new List<double>();
        foreach(string q in new[]{"Why is the sky blue? Three sentences.","How do I keep a houseplant alive? Three sentences.","What is a leap year? Three sentences.","Why does bread rise? Three sentences.","What does a violin sound like? Three sentences."}){
            var a=await Ask(new{model="local",messages=Say("You are Godview. Answer briefly.",q),id_slot=1,temperature=0.0,max_tokens=160,stream=true});
            first.Add(a.First);if(a.Words>5)pace.Add((a.Words-1)/((a.All-a.First)/1000));
        }
        // 4. A picture that this program draws: which side is the large square on?
        var see=new List<double>();int seen=0;
        for(int i=0;i<4;i++){
            bool left=i is 0 or 3;string picture=Convert.ToBase64String(Drawn(left));
            var a=await Ask(new{model="local",messages=Say("Answer with one word: left or right.",new object[]{new{type="image_url",image_url=new{url="data:image/bmp;base64,"+picture}},new{type="text",text="On which side of the picture is the red square?"}}),id_slot=1,temperature=0.0,max_tokens=6,stream=true});
            see.Add(a.All);if(a.Text.Contains(left?"left":"right",StringComparison.OrdinalIgnoreCase))seen++;
        }
        Console.WriteLine($"{m.Name,-6} on {(device=="none"?"the processor":"the graphics card")}: ready after {load:F1} s · which one is meant {Middle(pick):F0} ms ({right} of {cases.Length} right) · next step {Middle(steps):F0} ms ({stepRight} of {steps.Count}) · first word {Middle(first):F0} ms, then {Middle(pace):F0} pieces a second · a picture {Middle(see):F0} ms ({seen} of {see.Count})");
        results.Add(new{model=m.Name,card=device!="none",loadSeconds=Math.Round(load,1),pickMs=pick.Select(x=>Math.Round(x)),pickRight=right,stepMs=steps.Select(x=>Math.Round(x)),stepRight,firstWordMs=first.Select(x=>Math.Round(x)),piecesPerSecond=pace.Select(x=>Math.Round(x)),pictureMs=see.Select(x=>Math.Round(x)),pictureRight=seen});
    }catch(OperationCanceledException){Console.WriteLine(whole.IsCancellationRequested?"Stopped.":m.Name+": a request took longer than three minutes.");if(whole.IsCancellationRequested)break;}
    catch(Exception e) when(e is IOException or HttpRequestException){Console.WriteLine(m.Name+": "+e.Message);}
    finally{if(!server.HasExited){server.Kill();server.WaitForExit(10000);}}
}
File.WriteAllText("ai-speed.json",JsonSerializer.Serialize(new{besideAnotherEngine=open,results},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("Every single time is in ai-speed.json. It holds no name of this PC.");
return results.Count==chosen.Length?0:1;

static double Middle(List<double> all){if(all.Count==0)return 0;var s=all.Order().ToArray();return s[s.Length/2];}
// 1024 by 576 like a small picture of a screen, in the simplest picture format.
static byte[] Drawn(bool left){
    const int w=1024,h=576;var b=new byte[54+w*h*3];var s=new BinaryWriter(new MemoryStream(b));
    s.Write((byte)'B');s.Write((byte)'M');s.Write(b.Length);s.Write(0);s.Write(54);s.Write(40);s.Write(w);s.Write(h);s.Write((short)1);s.Write((short)24);s.Write(0);s.Write(w*h*3);s.Write(2835);s.Write(2835);s.Write(0);s.Write(0);
    int from=left?120:w-120-260;
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=54+(y*w+x)*3;bool red=x>=from && x<from+260 && y>=150 && y<410;b[i]=b[i+1]=(byte)(red?20:240);b[i+2]=(byte)(red?210:240);}
    return b;
}

// The made-up windows of tests/fast-planner.
sealed record Case(string Id,string Say,string App,string Title,string[] See,string[]? Want,string? No,string[]? Mean){
    internal FastScreen Screen=>new(App,Title,See.Select(s=>new FastControl(s[(s.IndexOf(' ')+1)..],s[..s.IndexOf(' ')])).ToArray());
}
