using System.Drawing;
using System.Text;
using System.Text.Json;
using DrewOrbit;

// bench ask MODEL-URL REQUESTS.txt      asks only for the plans. Requests are separated by lines that begin with =====
// bench PAGE CONTROLS SOUND RUNNER --speech DIR (--plan FILE | --model URL) [--record DIR]
if(args[0]=="ask"){
    using var asking=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};
    foreach(string part in ("\n"+File.ReadAllText(args[2])).Split("\n=====",StringSplitOptions.RemoveEmptyEntries)){
        int line=part.IndexOf('\n');Console.WriteLine("\n"+part[..line].Trim());
        Console.WriteLine(await Ask(asking,args[1],part[line..].Trim()) is {} p?p.Question("this window"):"no plan");
    }
    return 0;
}
// bench react PAGE CONTROLS SECONDS THE REQUEST        started by react.cjs
if(args[0]=="react"){
    var place=args[1].Split(',').Select(int.Parse).ToArray();var react=ReactAsk.Read(args[4])??throw new("No quick reaction: "+args[4]);
    using var see=new Screen(new(place[0],place[1],place[2],place[3]),args[2]){asked=args[2]};var from=System.Diagnostics.Stopwatch.StartNew();
    using var enough=new CancellationTokenSource(TimeSpan.FromSeconds(double.Parse(args[3])));
    var react1=new LiveLoop(LivePlan.For(react),see,new Quiet(),null,see,n=>ReactRules.Never(n,Desktop.LastingEffect),s=>Console.WriteLine($"{from.ElapsedMilliseconds,7} {s}"),keys:see){Hand=react.Kind==ReactKind.Find?new PageHand(see):null,Lasting=n=>ReactRules.Other(n,Desktop.LastingEffect)};
    Console.WriteLine("watching");
    var over=await react1.Run(enough.Token);
    Console.WriteLine($"END {over.Text} · {react1.Looks*1000/Math.Max(1,from.ElapsedMilliseconds)} looks a second, {react1.Presses} presses");return 0;
}
var at=args[0].Split(',').Select(int.Parse).ToArray();
string? Opt(string n){int i=Array.IndexOf(args,"--"+n);return i<0?null:args[i+1];}
using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};
string request=JsonDocument.Parse(await http.GetStringAsync(args[3]+"/request")).RootElement.GetProperty("request").GetString()!;
LivePlan? plan;
if(Opt("plan") is {} file)plan=LivePlan.Read(File.ReadAllText(file),request);
else plan=await Ask(http,Opt("model")!,request);
Console.WriteLine("plan "+JsonSerializer.Serialize(plan));
if(plan==null)return 3;
Console.WriteLine(plan.Question("Skydive-Arena"));
using var screen=new Screen(new(at[0],at[1],at[2],at[3]),args[1]);
using var speakers=new Speakers(args[2]);
using var hearing=new LiveHearing(Opt("speech")!);
var clock=System.Diagnostics.Stopwatch.StartNew();
var loop=new LiveLoop(plan,screen,speakers,hearing,screen,Desktop.LiveRisk,s=>Console.WriteLine($"{clock.ElapsedMilliseconds,7} {s}"),keys:screen);
var end=await loop.Run(CancellationToken.None);
Console.WriteLine($"{end.Text} looks {loop.Looks}, {loop.Looks*1000/Math.Max(1,clock.ElapsedMilliseconds)} a second, presses {loop.Presses}");
return 0;

static async Task<LivePlan?> Ask(HttpClient http,string url,string request){
    var body=JsonSerializer.Serialize(new{model="local",temperature=0.0,max_tokens=210,response_format=LivePlan.Format,
        messages=new object[]{new{role="system",content=LivePlan.Instructions},new{role="user",content=request}}});
    var watch=System.Diagnostics.Stopwatch.StartNew();
    var r=await http.PostAsync(url+"/v1/chat/completions",new StringContent(body,Encoding.UTF8,"application/json"));
    string answer=JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
    Console.WriteLine($"model took {watch.ElapsedMilliseconds} ms: {System.Text.RegularExpressions.Regex.Replace(answer,@"\s+"," ")}");
    return LivePlan.Read(answer,request);
}

sealed class Quiet:ILiveEars{public int Hear(float[] into,out long at){at=0;return 0;}}
sealed class PageHand(Screen screen):IGlideHand{public double Least=>6;public bool Presses=>false;public bool Move(double by)=>screen.Ask("scroll/"+(int)by)=="1";public void Dispose(){}}
