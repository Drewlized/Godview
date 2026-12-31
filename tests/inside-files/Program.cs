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
sealed record Case(string Id,string Text,string Picture,string[] Must,string[] Never,string Folder);
