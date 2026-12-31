// Puts sentences through the built app's own sorting (Intent.Resolve), with a real engine or a stand-in for one.
// sorting-lesson <app folder> <desktop assemblies or -> <engine address> <0 or 1: engine has the lesson> <questions.jsonl> <answers.jsonl> [how many at once]
// sorting-lesson files <app folder> <desktop assemblies or -> <lesson file>       a good, a damaged and a missing file
// sorting-lesson start <app folder> <desktop assemblies or -> <lesson file>       Windows: the app starts its own engine
// A question is {"id","text","recent","window"}. Nothing on the computer is opened, pressed or read.
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
const BindingFlags Any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
if(args[0] is "files" or "start"){
    var tried=new App(args[1],args[2]=="-"?null:args[2]);var type=tried.T("SortingLesson");
    void Lesson(bool on,string file){type.GetField("On",Any)!.SetValue(null,on);type.GetField("Failed",Any)!.SetValue(null,false);Environment.SetEnvironmentVariable("ORBIT_SORTING_LESSON_FILE",file);}
    async Task<FileStream?> Take(string model){var t=(Task<FileStream?>)type.GetMethod("Take",Any)!.Invoke(null,[model,CancellationToken.None])!;return await t;}
    string good=Path.GetFullPath(args[3]),bad=Path.Combine(Path.GetTempPath(),"sorting-lesson-damaged.gguf");int wrong=0;
    void Is(string what,bool ok){Console.WriteLine((ok?"ok    ":"WRONG ")+what);if(!ok)wrong++;}
    var bytes=File.ReadAllBytes(good);bytes[bytes.Length/2]^=1;File.WriteAllBytes(bad,bytes);
    try{
        if(args[0]=="files"){
            Lesson(true,good);using(var held=await Take("4B")){Is("the right file is used",held!=null);
                if(OperatingSystem.IsWindows()){bool open=true;try{File.WriteAllBytes(good,[0]);}catch(IOException){open=false;}catch(UnauthorizedAccessException){open=false;}Is("nobody can change it meanwhile",!open);}}
            using(var other=await Take("8B"))Is("another model gets none",other==null);
            Lesson(true,bad);using(var d=await Take("4B"))Is("one changed bit: not used",d==null);
            Lesson(true,bad+".missing");using(var m=await Take("4B"))Is("a missing file: not used",m==null);
            Lesson(false,good);using(var off=await Take("4B"))Is("switched off: not used",off==null);
        }else{
            // Three times the app's own start, with the model that is installed for Godview. One sentence each.
            foreach(var (name,on,file,with) in new[]{("off",false,good,false),("damaged file",true,bad,false),("on",true,good,true)}){
                Lesson(on,file);
                using var own=(IDisposable)Activator.CreateInstance(tried.T("Brain"),BindingFlags.Instance|BindingFlags.Public,null,null,null)!;
                own.GetType().GetProperty("Profile",Any)!.SetValue(own,"Manual");own.GetType().GetProperty("Model",Any)!.SetValue(own,"4B");
                var clock=Stopwatch.StartNew();await (Task)own.GetType().GetMethod("Prepare",Any)!.Invoke(own,null)!;long ready=clock.ElapsedMilliseconds;
                var got=new List<string>();
                foreach(string text in new[]{"Open Paint, I meant Calculator","I really love how Paint looks these days","Search Google for cheap flights"}){clock.Restart();var (k,v)=await tried.Route(own,text,"","Start - Google Chrome");got.Add(k+(v==""?"":":"+v)+" "+clock.ElapsedMilliseconds+" ms");}
                bool loaded=own.GetType().GetField("lesson",Any)!.GetValue(own)!=null;
                Is($"{name}: engine ready after {ready} ms, lesson {(loaded?"in use":"not in use")}, {string.Join(" | ",got)}",loaded==with && got[0].StartsWith("app:Calculator") && got[1].StartsWith("chat") && got[2].StartsWith("search"));
            }
        }
    }finally{File.Delete(bad);}
    Console.WriteLine(wrong==0?"ALL OK":wrong+" WRONG");return wrong;
}
var app=new App(args[0],args[1]=="-"?null:args[1]);
bool taught=args[3]=="1";
app.T("SortingLesson").GetField("On",Any)!.SetValue(null,taught);
var brain=app.Brain(args[2],"4B");
// The engine was started with the file. The app sees that by the file it holds open.
if(taught)brain.GetType().GetField("lesson",Any)!.SetValue(brain,File.Open(typeof(App).Assembly.Location,FileMode.Open,FileAccess.Read,FileShare.ReadWrite));
var rows=File.ReadLines(args[4]).Where(l=>l.Length>0).Select(l=>JsonDocument.Parse(l).RootElement).ToArray();
using var output=new StreamWriter(args[5]){AutoFlush=true};
foreach(var row in rows){
    string S(string name)=>row.TryGetProperty(name,out var v)?v.GetString()??"":"";
    var clock=Stopwatch.StartNew();string kind,value;
    try{(kind,value)=await app.Route(brain,S("text"),S("recent"),S("window"));}
    catch(Exception e){(kind,value)=("error",(Environment.GetEnvironmentVariable("TRACE")=="1"?e.ToString():(e.InnerException??e).Message));}
    output.WriteLine(JsonSerializer.Serialize(new{id=S("id"),said=JsonSerializer.Serialize(new{kind,value}),ms=clock.ElapsedMilliseconds}));
}
return 0;
