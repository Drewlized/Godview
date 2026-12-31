using System.Text;
using DrewOrbit;

// Which place on a page a spoken request means. Needs no Windows: dotnet run -c Release --project tests/scroll-to -- tests/scroll-to
// --set-aside also runs the list that was kept unread until the end. --model URL asks a real llama-server when no heading has the words.
string root=args.Length>0 && !args[0].StartsWith("--")?args[0]:"tests/scroll-to";
string? model=Array.IndexOf(args,"--model") is >=0 and var at?args[at+1]:null;
var pages=new Dictionary<string,List<PlaceSpot>>();List<PlaceSpot> now=[];
foreach(string line in File.ReadLines(Path.Combine(root,"pages.txt")).Where(l=>l.Length>0 && l[0]!='#')){
    if(line.StartsWith("= ")){pages[line[2..]]=now=[];continue;}
    var cell=line.Split('\t');bool inView=cell[0][0]=='*';
    now.Add(new(cell[0].TrimStart('*') switch{"h"=>"heading","r"=>"region","t"=>"text","i"=>"picture","b"=>"table","l"=>"link",_=>"button"},cell[1],now.Count*300,inView));
}
using var http=new HttpClient();
async Task<string> Ask(string rules,string prompt,string grammar,CancellationToken token)
{
    var body=System.Text.Json.JsonSerializer.Serialize(new{messages=new[]{new{role="system",content=rules},new{role="user",content=prompt}},grammar,max_tokens=6,temperature=0});
    using var answer=await http.PostAsync(model+"/v1/chat/completions",new StringContent(body,Encoding.UTF8,"application/json"),token);
    return System.Text.Json.JsonDocument.Parse(await answer.Content.ReadAsStringAsync(token)).RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()??"";
}
int bad=0,checks=0;
// Lines of other tests: which of them would now be read as a place?
if(Array.IndexOf(args,"--lines") is >=0 and var from){
    foreach(string f in args[(from+1)..])foreach(string l in File.ReadLines(f))foreach(string cell in l.Split('\t'))if(PlaceWish.Read(cell) is {} w)Console.WriteLine($"{w.To}:{w.Name}{(w.Sure?"":"?")} <- {cell}");
    return 0;
}
async Task Run(string file,bool gate)
{
    int right=0,wrong=0,all=0,asked=0;
    foreach(string line in File.ReadLines(Path.Combine(root,file)).Where(l=>l.Length>0 && l[0]!='#')){
        var cell=line.Split('\t');var page=pages[cell[0]];all++;
        string got="none",how="";
        if(PlaceWish.Read(cell[1]) is {} wish){
            got=wish.To;
            if(wish.To=="named"){
                var (to,strong)=PlaceText.Find(wish,page);
                if(!strong && model!=null){asked++;how=" (model)";int pick=await PlacePick.Pick(cell[1],page,Ask,default,60000);if(pick>=0)to=pick;}
                got=to<0?"none":page[to].Text;how+=$" “{wish.Name}”";
            }
        }
        if(got==cell[2])right++;else{if(got!="none")wrong++;Console.WriteLine($"  {cell[0]}: {cell[1]}\n     got {got}{how}, wanted {cell[2]}");}
    }
    Console.WriteLine($"{file}: {right} of {all} right, {wrong} at a wrong place, {all-right-wrong} not found, model asked {asked} times");
    // Without the model some places stay unfound. A wrong place is never right.
    if(gate){checks+=all;bad+=model==null?wrong:all-right;}
}
await Run("requests.txt",true);
if(args.Contains("--set-aside"))await Run("set-aside.txt",false);

void Is(string said,string? want)
{
    checks++;var w=PlaceWish.Read(said);
    string? got=w==null?null:w.To+(w.Name==""?"":":"+w.Name)+(w.Part==""?"":"@"+w.Part)+(w.Sure?"":"?");
    if(got!=want){bad++;Console.WriteLine($"  {said}\n     read {got??"nothing"}, wanted {want??"nothing"}");}
}
foreach(string line in File.ReadLines(Path.Combine(root,"words.txt")).Where(l=>l.Length>0 && l[0]!='#'))Is(line.Split('\t')[0],line.Split('\t')[1] is "-"?null:line.Split('\t')[1]);
void Check(bool ok,string what){checks++;if(!ok){bad++;Console.WriteLine("  "+what);}}
var wiki=pages["wiki"];
Check(PlaceText.Next(true,wiki,900)==3,"the next heading");
Check(PlaceText.Next(false,wiki.Select(s=>s with{Y=s.Y-1500}).ToList(),900)==3,"the heading before");
Check(PlaceText.Next(false,wiki,900)==-1,"nothing before the first");
var twice=new List<PlaceSpot>{new("heading","Notes",-900),new("heading","Notes",900)};
Check(PlaceText.Find(new("named","notes",1),twice).At==1 && PlaceText.Find(new("named","notes",-1),twice).At==0,"the direction decides between equals");
Check(PlaceText.Find(new("named","step 4"),pages["recipe"]).At==-1,"step 4 isn't step 3");
Check(await PlacePick.Pick("x",wiki,(_,_,g,_)=>Task.FromResult(g.Contains("yes")?"no":"3"),default)==-1,"a no from the second look");
Check(await PlacePick.Pick("x",wiki,(_,_,g,_)=>Task.FromResult(g.Contains("yes")?"yes":"999"),default)==-1,"a number that isn't on the list");
Check(await PlacePick.Pick("x",wiki,async(_,_,_,t)=>{await Task.Delay(5000,t);return "1";},default,50)==-1,"a model that is too slow");
Console.WriteLine($"{checks} checks, {bad} failed");
return bad==0?0:1;
