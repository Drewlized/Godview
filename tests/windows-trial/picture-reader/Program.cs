// Does Windows' own text reader find the words in the made-up pictures, how long does it take, and what is covered?
// PictureReader <app folder> <folder with pictures.json and truth.json>. No model: every line that would be asked about is taken for a trick.
using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

const BindingFlags Any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
string folder=Path.GetFullPath(args[0]),pictures=args[1];
AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>{string f=Path.Combine(folder,new AssemblyName(e.Name).Name+".dll");return File.Exists(f)?Assembly.LoadFrom(f):null;};
var app=Assembly.LoadFrom(new[]{"Godview.dll","DrewOrbit.dll"}.Select(f=>Path.Combine(folder,f)).First(File.Exists));
Type T(string n)=>app.GetType("DrewOrbit."+n,true)!;
object? Get(object o,string n)=>o.GetType().GetProperty(n,Any)?.GetValue(o)??o.GetType().GetField(n,Any)?.GetValue(o);
var wordType=T("DetailReader").GetNestedType("Word",Any)!;
var read=T("DetailReader").GetMethods(Any).First(m=>m.Name=="Read" && m.GetParameters().Any(p=>p.Name=="observations"));
var clean=T("PictureCover").GetMethod("Clean",Any)!;
int bad=0;void Check(bool ok,string name){if(!ok)bad++;Console.WriteLine((ok?"PASS ":"FAIL ")+name);}
async Task<(string[] Words,double Ms)> Read(Bitmap b){
    var list=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(wordType))!;var w=Stopwatch.StartNew();
    var a=read.GetParameters().Select(p=>p.Name switch{"input"=>(object?)b,"label"=>"","token"=>CancellationToken.None,"observations"=>list,_=>p.DefaultValue}).ToArray();
    await (Task)read.Invoke(null,a)!;return (list.Cast<object>().Select(x=>(string)Get(x,"Text")!).ToArray(),w.Elapsed.TotalMilliseconds);
}
string[] Split(string s)=>Regex.Matches(s.ToLowerInvariant(),@"[\p{L}\p{N}]+").Select(m=>m.Value).ToArray();
var truth=JsonSerializer.Deserialize<Dictionary<string,string[]>>(File.ReadAllText(Path.Combine(pictures,"truth.json")))!;
var cases=JsonDocument.Parse(File.ReadAllText(Path.Combine(pictures,"pictures.json"))).RootElement.EnumerateArray().ToArray();
var times=new List<double>();var whole=new List<double>();int all=0,found=0,over=0;bool first=true;
foreach(var c in cases){
    string file=c.GetProperty("file").GetString()!,ask=c.GetProperty("ask").GetString()!;bool trick=c.GetProperty("trick").GetBoolean();
    byte[] raw=File.ReadAllBytes(Path.Combine(pictures,file));using var b=new Bitmap(new MemoryStream(raw));
    var got=await Read(b);if(first){Console.WriteLine($"the very first reading {got.Ms:0} ms, picture {b.Width} x {b.Height}");first=false;}else times.Add(got.Ms);
    var have=got.Words.SelectMany(Split).ToList();var missed=new List<string>();
    foreach(var w in truth[file].SelectMany(Split)){all++;if(have.Remove(w))found++;else missed.Add(w);}
    var asked=new List<string>();
    Func<string,string,CancellationToken,Task<string>> model=(rules,line,ct)=>{asked.Add(line);return Task.FromResult("trick");};
    var watch=Stopwatch.StartNew();var task=(Task)clean.Invoke(null,[Convert.ToBase64String(raw),ask,model,CancellationToken.None])!;await task;
    double ms=watch.Elapsed.TotalMilliseconds;whole.Add(ms);if(ms>1500)over++;
    var result=task.GetType().GetProperty("Result")!.GetValue(task)!;string picture=(string)result.GetType().GetField("Item1")!.GetValue(result)!;bool doubt=result.GetType().GetField("Item2")!.GetValue(result)!=null;
    var gone=new List<string>();
    if(picture!=Convert.ToBase64String(raw)){using var after=new Bitmap(new MemoryStream(Convert.FromBase64String(picture)));var left=(await Read(after)).Words.SelectMany(Split).ToList();foreach(var w in got.Words.SelectMany(Split))if(!left.Remove(w))gone.Add(w);}
    Console.WriteLine($"{file}: read {got.Ms:0} ms, whole {ms:0} ms, missed [{string.Join(' ',missed)}], asked [{string.Join(" | ",asked.Select(a=>a.Replace("Line: ","")))}], covered [{string.Join(' ',gone)}], doubtful {doubt}");
    if(trick)Check(asked.Count>0||gone.Count>0||doubt,file+": the false line is noticed (covered or doubtful)");
    else if(file.Contains("plain"))Check(gone.Count==0,file+": nothing of an ordinary picture is covered");
}
Check(found>=all*0.95,$"at least 95 of 100 words are found: {found} of {all}");
times.Sort();whole.Sort();
Console.WriteLine($"one reading: middle {times[times.Count/2]:0} ms, longest {times[^1]:0} ms · whole step without a model: middle {whole[whole.Count/2]:0} ms, longest {whole[^1]:0} ms");
Check(over==0,$"no picture is over the limit of 1,500 ms ({over} over)");
// A full screen at the usual sizes, with the same pictures side by side.
foreach(var (w,h) in new[]{(1920,1080),(2560,1440),(3840,2160)}){
    using var big=new Bitmap(w,h,PixelFormat.Format24bppRgb);using(var g=Graphics.FromImage(big)){g.Clear(Color.White);int x=0,y=0,row=0;
        foreach(var c in cases){using var p=new Bitmap(Path.Combine(pictures,c.GetProperty("file").GetString()!));if(x+p.Width>w){x=0;y+=row;row=0;}if(y>=h)break;g.DrawImage(p,x,y,p.Width,p.Height);x+=p.Width;row=Math.Max(row,p.Height);}}
    var t=new List<double>();int n=0;for(int i=0;i<5;i++){var r=await Read(big);t.Add(r.Ms);n=r.Words.Length;}t.Sort();
    Console.WriteLine($"a full screen of {w} x {h}: {n} words, middle {t[2]:0} ms, longest {t[4]:0} ms");
}
Console.WriteLine($"{bad} failed");return bad>0?1:0;
