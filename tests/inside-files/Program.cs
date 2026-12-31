using System.Net.Http.Json;
using System.Text.Json;
using DrewOrbit;

// How good are the names and folders? Made-up files, GODVIEW's own questions and rules, and a real model that already runs.
//   dotnet run -c Release --project tests/inside-files -- http://127.0.0.1:8122 [folder with pictures] [first letters of the ids]
// A name is right when it has every word in "must" and none of the words in "never".
if(args.Length==0){Console.WriteLine("Give the address of a running llama-server.");return 2;}
using var http=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new(args[0]),Timeout=TimeSpan.FromMinutes(5)};
string? key=Environment.GetEnvironmentVariable("LLAMA_API_KEY");if(key!=null)http.DefaultRequestHeaders.Authorization=new("Bearer",key);
int asked=0;
async Task<string> Ask(string rules,string question,string? picture,string grammar,int tokens,CancellationToken token)
{
    asked++;
    object user=picture==null?question:new object[]{new{type="image_url",image_url=new{url="data:image/jpeg;base64,"+picture}},new{type="text",text=question}};
    object[] messages=rules==""?[new{role="user",content=user}]:[new{role="system",content=rules},new{role="user",content=user}];
    using var r=await http.PostAsync("v1/chat/completions",JsonContent.Create(new{messages,temperature=0.0,max_tokens=tokens,grammar}),token);
    r.EnsureSuccessStatusCode();
    using var d=JsonDocument.Parse(await r.Content.ReadAsStringAsync(token));
    return d.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()??"";
}
var options=new JsonSerializerOptions{PropertyNameCaseInsensitive=true};
if(args.Length>1 && args[1]=="bills")return await Bills(args.Length>2?args[2]:"");
int names=0,folders=0,all=0,invented=0,places=0;
foreach(string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"files.jsonl"))){
    var f=JsonSerializer.Deserialize<Case>(line,options)!;
    if(args.Length>2 && !f.Id.StartsWith(args[2]))continue;
    string? picture=null;
    if(f.Picture!=""){if(args.Length<2 || !File.Exists(Path.Combine(args[1],f.Picture)))continue;picture=Convert.ToBase64String(File.ReadAllBytes(Path.Combine(args[1],f.Picture)));}
    var file=new InsideText(f.Text,picture);all++;asked=0;
    var clock=System.Diagnostics.Stopwatch.StartNew();
    var (name,why)=await InsideNaming.Name(file,Ask,default);double took=clock.Elapsed.TotalSeconds;
    var (folder,_)=await InsideKinds.Folder(file,Ask,default);
    string low=" "+FileRequest.Fold(name)+" ";
    bool never=f.Never.Any(w=>low.Contains(" "+w+" ")),good=!never && (f.Must.Length==0?name=="":f.Must.All(w=>w.Split('|').Any(x=>low.Contains(" "+x+" "))));
    bool place=f.Folder.Split('|').Contains(folder);
    if(good)names++;if(never || f.Must.Length==0 && name!="")invented++;if(place)folders++;else if(folder!="")places++;
    Console.WriteLine($"{(good?"ok  ":name==""?"none":"BAD ")} {(place?"ok  ":folder==""?"none":"BAD ")} {f.Id,-5} {took,4:F1}s  \"{name}\"{(why==""?"":" ("+why+")")}  [{folder}]");
}
Console.WriteLine($"Names: {names} of {all} right, {invented} with something wrong in them. Folders: {folders} of {all} right, {places} in a wrong one.");
return 0;

// The date, the sender and the total of receipts and invoices: dotnet run ... -- http://127.0.0.1:8122 bills [h]
// "73.30|" may also stay empty. What is wrong counts apart from what is empty, because a wrong amount spoils a sum.
async Task<int> Bills(string start)
{
    int all=0;int[] right=new int[4],wrong=new int[4];double time=0;
    foreach(string line in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"bills.jsonl"))){
        var b=JsonSerializer.Deserialize<BillCase>(line,options)!;if(!b.Id.StartsWith(start))continue;
        all++;asked=0;var clock=System.Diagnostics.Stopwatch.StartNew();
        var p=await InsidePaper.Read(new(b.Text),Ask,false,default);double took=clock.Elapsed.TotalSeconds;time+=took;
        string low=" "+FileRequest.Fold(p.From)+" ",amount=p.Amount?.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)??"";
        bool from=b.From==""?p.From=="":b.From.Split(' ').All(w=>low.Contains(" "+w+" "));
        void Mark(int i,bool good,bool empty){if(good)right[i]++;else if(!empty)wrong[i]++;}
        Mark(0,from,p.From=="");Mark(1,b.Total.Split('|').Contains(amount),amount=="");Mark(2,b.Date.Split('|').Contains(p.Date),p.Date=="");Mark(3,p.Currency==b.Currency || p.Amount==null,p.Currency=="");
        bool ok=from && b.Total.Split('|').Contains(amount) && b.Date.Split('|').Contains(p.Date);
        Console.WriteLine($"{(ok?"ok  ":"look")} {b.Id} {took,4:F1}s {asked} asked  {p.Date,-10} | {p.From} | {amount} {p.Currency} {(p.Why==""?"":"("+p.Why+")")}");
    }
    Console.WriteLine($"{all} papers. Sender {right[0]} right, {wrong[0]} wrong. Total {right[1]} right, {wrong[1]} wrong. Date {right[2]} right, {wrong[2]} wrong. Currency {right[3]} right, {wrong[3]} wrong. {time/all:F1} s each.");
    return 0;
}
sealed record BillCase(string Id,string Text,string From,string Total,string Date,string Currency);
sealed record Case(string Id,string Text,string Picture,string[] Must,string[] Never,string Folder);
