// The words a test copy may keep, and for how long. Needs a build with GodviewLocal=true:
// dotnet run --project tests/said-log -- <folder of the built test copy> <folder of an ordinary build>
using System.Reflection;using System.Runtime.Loader;using System.Text;
string folder=Path.GetFullPath(args[0]);int passed=0,failed=0;
void Is(bool ok,string what){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+what);}}
AssemblyLoadContext.Default.Resolving+=(c,n)=>{string f=Path.Combine(folder,n.Name+".dll");return File.Exists(f)?c.LoadFromAssemblyPath(f):null;};
var type=Assembly.LoadFrom(Path.Combine(folder,"Godview.dll")).GetType("DrewOrbit.SaidLog",true)!;
const BindingFlags All=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
object? Call(string name,object? on,params object[] with)=>type.GetMethod(name,All)!.Invoke(on,with);
string Safe(string text,bool hidden=false)=>(string)Call("Safe",null,text,hidden)!;
foreach(var plain in new[]{"Unpause the video.","Click to search.","open the second tab","scroll down","Click submit.","delete this file","send it","Stopped · I couldn’t verify a unique control for that step. I left it alone."})Is(Safe(plain)==plain,"kept: "+plain);
foreach(var secret in new[]{"type my password hunter two","my pin is one two three four","send it to someone@example.test","the code is 482913","call 555 010 0199","my bank account","one two three four five six"})Is(Safe(secret)=="(private)","left out: "+secret);
Is(Safe("open notepad",true)=="(private)","nothing is kept while the keyboard is in a password field");
Is(Safe("  ")=="(nothing)" && Safe("a\r\nb")=="a b" && Safe(new string('a',999)).Length<=241,"one short line");
bool Failed(string a)=>(bool)Call("Failed",null,a)!;
Is(Failed("Stopped · The window changed.") && Failed("Press “Send”?") && Failed("I couldn’t verify a unique search button."),"failures and questions count");
Is(!Failed("Paris is the capital of France.") && !Failed("The message says that dinner is at eight."),"an ordinary answer of the AI doesn't");
string work=Path.Combine(Path.GetTempPath(),"said-log-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);
try{
    Is(Call("Open",null,work)==null && Directory.GetFiles(work).Length==0,"off unless the file save-words.on is there");
    File.WriteAllText(Path.Combine(work,"save-words.on"),"");
    string file=Path.Combine(work,"said-words.log");
    string Old(double days,string words)=>(string)Call("Line",null,DateTime.Now.AddDays(-days),1,"request",words)!;
    File.WriteAllLines(file,[Old(8,"old words"),"no date","" ,Old(6.9,"recent words")]);
    var log=Call("Open",null,work)!;Call("Add",log,DateTime.Now,7,"request","new words");
    string text="";for(int i=0;i<60 && !(text.Contains("new words") && !text.Contains("old words"));i++){Thread.Sleep(100);try{text=File.ReadAllText(file);}catch(IOException){}}
    Is(text.Contains("new words") && text.Contains(" 7 request · "),"written with its time and number");
    Is(text.Contains("recent words") && !text.Contains("old words") && !text.Contains("no date"),"after seven days the words are gone");
    File.Delete(Path.Combine(work,"save-words.on"));File.WriteAllLines(file,[Old(8,"old words"),Old(6.9,"recent words")]);
    Is(Call("Open",null,work)==null,"off again without the file");
    text="old words";for(int i=0;i<60 && text.Contains("old words");i++){Thread.Sleep(100);try{text=File.ReadAllText(file);}catch(IOException){}}
    Is(text.Contains("recent words") && !text.Contains("old words"),"and the words still go after seven days");
}finally{Directory.Delete(work,true);}
if(args.Length>1){
    var bytes=File.ReadAllBytes(Path.Combine(args[1],"Godview.dll"));
    Is(bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes("said-words"))<0 && bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes("SaidLog"))<0,"an ordinary build has no part of it");
}
Console.WriteLine($"said-log: {passed} passed, {failed} failed");return failed==0?0:1;
