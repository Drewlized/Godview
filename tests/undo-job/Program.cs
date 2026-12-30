using DrewOrbit;

// Real files in a temporary folder. Windows devices and the Recycle Bin are stand-ins.
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}

// .NET guesses a creation time on Linux, so the test asks the file system.
if(!OperatingSystem.IsWindows())UndoFiles.Identity=path=>{
    using var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("stat",["-c","%i %.W",path]){RedirectStandardOutput=true})!;
    string text=p.StandardOutput.ReadToEnd();p.WaitForExit();
    return "n"+text.Trim().Replace(' ','-');
};

// Words.
foreach(string s in new[]{"undo that","Undo that.","oops undo that","no wait, undo that please","can you undo that","undo it","reverse that","take that back","put it back","undo the last thing you did"})
    Check(UndoRequest.Read(s)==UndoAsk.That,"that: "+s);
foreach(string s in new[]{"undo the job","undo that whole job","undo your last task","undo everything","undo everything you just did","undo all of that","undo what you did","revert your changes","put everything back","put everything back how it was","put it back the way it was","could you undo the whole thing","undo the last job"})
    Check(UndoRequest.Read(s)==UndoAsk.Job,"job: "+s);
foreach(string s in new[]{"undo","press undo","control z","ctrl z","undo my typing","undo the typing","undo that in word","undo the last edit","undo closing the tab","don't undo that","do not undo everything","never undo that","how do I undo that","why did you undo that","undo that and close it","type undo that","search for undo that","say \"undo that\"","redo that","undo mute","bring everything back","put it back on the left screen","go back","unless you undo that","undo the dishes","should I undo that","yes","stop"})
    Check(UndoRequest.Read(s)==UndoAsk.No,"not a job: "+s);
Check(UndoRequest.Read("what can you undo")==UndoAsk.What,"what can you undo");

// Which meaning.
UndoChoice Pick(UndoAsk ask,bool job,bool last,double minutes,bool page=false)=>UndoRequest.Choose(ask,job,last,TimeSpan.FromMinutes(minutes),page);
Check(Pick(UndoAsk.That,true,true,1)==UndoChoice.Run,"straight after a job, undo that means the job");
Check(Pick(UndoAsk.That,false,false,0)==UndoChoice.NotMine,"without a job it stays with the app in front");
Check(Pick(UndoAsk.That,true,true,1,true)==UndoChoice.NotMine,"after a page change it still goes back a page");
Check(Pick(UndoAsk.That,true,false,1)==UndoChoice.Which && Pick(UndoAsk.That,true,true,5)==UndoChoice.Which,"after another request, or some minutes, it asks which one");
Check(Pick(UndoAsk.That,true,false,45)==UndoChoice.NotMine,"after half an hour it no longer means the job");
Check(Pick(UndoAsk.Job,true,true,1)==UndoChoice.Run && Pick(UndoAsk.Job,false,false,0)==UndoChoice.Nothing,"undo the job runs straight after the job");
Check(Pick(UndoAsk.Job,true,false,1)==UndoChoice.Ask && Pick(UndoAsk.Job,true,true,31)==UndoChoice.Ask && Pick(UndoAsk.Job,true,false,600)==UndoChoice.Ask,"an earlier job is named first");
Check(UndoRequest.Choose(UndoAsk.Job,true,false,TimeSpan.FromMinutes(5),false,true)==UndoChoice.Run,"but not twice");

// Files.
string root=Directory.CreateTempSubdirectory("undo-job-").FullName;string P(params string[] p)=>Path.Combine([root,..p]);
var bin=new List<string>();UndoFiles.Recycle=path=>{bin.Add(path);if(Directory.Exists(path))Directory.Delete(path,true);else File.Delete(path);};UndoFiles.HasBin=_=>true;
static Task Go()=>Task.CompletedTask;
void Move(string from,string to){if(Directory.Exists(from))Directory.Move(from,to);else File.Move(from,to);UndoLog.Add(new("move","moved "+Path.GetFileName(from),from,to,After:UndoLog.Stamp(to)));}
void Folder(string path){Directory.CreateDirectory(path);UndoLog.Add(new("folder","made "+Path.GetFileName(path),To:path,After:UndoLog.Stamp(path)));}
void Copy(string from,string to){File.Copy(from,to);UndoLog.Add(new("copy","copied "+Path.GetFileName(from),from,to,After:UndoLog.Stamp(to)));}
async Task<UndoResult> Undo(CancellationToken token=default,Func<Task>? checkpoint=null){var job=UndoLog.Newest().Job!;UndoLog.Undoing(job);return await UndoRequest.Run(job,job.Steps,checkpoint??Go,token);}
void Fresh(){Directory.Delete(root,true);Directory.CreateDirectory(root);UndoLog.Clear();bin.Clear();foreach(var n in new[]{"a","b","c"})File.WriteAllText(P(n+".txt"),n);}
string Tree()=>string.Join(" ",Directory.EnumerateFileSystemEntries(root,"*",SearchOption.AllDirectories).Select(x=>Path.GetRelativePath(root,x).Replace('\\','/')).Order(StringComparer.Ordinal));

Fresh();UndoLog.Begin("sort my files");
Folder(P("Taxes"));Move(P("a.txt"),P("Taxes","a.txt"));Move(P("b.txt"),P("Taxes","b.txt"));Move(P("Taxes"),P("Taxes 2026"));Copy(P("c.txt"),P("c copy.txt"));
var all=UndoLog.Newest();Check(all.Last && all.Job!.Steps.Length==5,"a job keeps its steps");
var asked=UndoRequest.Question(all.Job!.Steps);
Check(asked!=null && asked.Contains("Recycle Bin") && asked.Contains("1 new folder") && asked.EndsWith("Do you want that?"),"it asks before removing anything: "+asked);
var r=await Undo();
if(r.Left.Count>0)Console.WriteLine(string.Join("; ",r.Left.Select(x=>x.Step.Say+": "+x.Why))+" / "+Tree()+" / "+string.Join(",",bin));
Check(r.Done.Count==5 && r.Left.Count==0 && Tree()=="a.txt b.txt c.txt" && bin.SequenceEqual([P("c copy.txt")]),"a folder, two moves, a rename and a copy are undone newest first");
Check(File.ReadAllText(P("a.txt"))=="a" && UndoLog.Newest().Job==null,"contents are the same and the job is finished");

Fresh();UndoLog.Begin("move");Directory.CreateDirectory(P("X"));Move(P("a.txt"),P("X","a.txt"));Move(P("b.txt"),P("X","b.txt"));Move(P("c.txt"),P("X","c.txt"));
File.WriteAllText(P("a.txt"),"mine");File.AppendAllText(P("X","b.txt")," edited");
Check(UndoRequest.Question(UndoLog.Newest().Job!.Steps)==null,"moves need no question");
r=await Undo();
Check(File.ReadAllText(P("a.txt"))=="mine" && File.ReadAllText(P("X","a.txt"))=="a" && r.Left.Single().Why=="something new has its old name","a new file with the old name is never replaced");
Check(File.ReadAllText(P("b.txt"))=="b edited","a file edited since goes back with the edits");
Check(UndoRequest.Report(r,"").Contains("I left this alone: moved a.txt (something new has its old name)"),"the report names what was left");
File.Delete(P("a.txt"));Check((await Undo()).Done.Count==1 && File.ReadAllText(P("a.txt"))=="a","what was left can be tried again");

Fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("X"));Move(P("a.txt"),P("X","a.txt"));
File.Delete(P("X","a.txt"));Thread.Sleep(20);File.WriteAllText(P("X","a.txt"),"another");
r=await Undo();Check(r.Left.Single().Why=="something else is there now" && File.ReadAllText(P("X","a.txt"))=="another","a different file in its place stays");
Fresh();UndoLog.Begin("x");Folder(P("New"));Directory.Delete(P("New"));Directory.CreateDirectory(P("New"));
r=await Undo();Check(r.Left.Single().Why=="something else is there now" && Directory.Exists(P("New")),"a different folder in its place stays");
Fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("X"));Move(P("a.txt"),P("X","a.txt"));File.Move(P("X","a.txt"),P("elsewhere.txt"));
Check((await Undo()).Left.Single().Why.Contains("isn’t where I put it"),"a file moved on since is left there");
Fresh();Directory.CreateDirectory(P("Old"));File.Move(P("a.txt"),P("Old","a.txt"));UndoLog.Begin("x");Move(P("Old","a.txt"),P("a.txt"));Directory.Delete(P("Old"));
Check((await Undo()).Left.Single().Why=="its old folder is gone","a missing old folder is not guessed");

Fresh();UndoLog.Begin("x");Copy(P("a.txt"),P("copy.txt"));Folder(P("New"));File.AppendAllText(P("copy.txt"),"!");File.WriteAllText(P("New","mine.txt"),"");
r=await Undo();Check(r.Done.Count==0 && bin.Count==0 && File.Exists(P("copy.txt")) && File.Exists(P("New","mine.txt")),"a changed copy and a used folder are never removed");
Fresh();UndoLog.Begin("x");Copy(P("a.txt"),P("copy.txt"));UndoFiles.HasBin=_=>false;
Check((await Undo()).Left.Single().Why.Contains("no Recycle Bin") && File.Exists(P("copy.txt")),"nothing is deleted for good");UndoFiles.HasBin=_=>true;
Fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("D"));File.WriteAllText(P("D","1"),"1");UndoLog.Add(new("copy","copied D",null,P("D"),After:UndoLog.Stamp(P("D"))));File.WriteAllText(P("D","1"),"2222");
Check((await Undo()).Left.Count==1 && Directory.Exists(P("D")),"a copied folder with a changed file inside stays");
Fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("D"));File.WriteAllText(P("D","1"),"1");UndoLog.Add(new("copy","copied D",null,P("D"),After:UndoLog.Stamp(P("D"))));File.Move(P("D","1"),P("D","mine"));
Check((await Undo()).Left.Count==1 && File.Exists(P("D","mine")) && bin.Count==0,"a copied folder with a renamed file at its top stays");
Fresh();UndoLog.Begin("x");Copy(P("a.txt"),P("copy.txt"));var send=UndoFiles.Recycle;UndoFiles.Recycle=_=>throw new IOException("no",new Exception());
Check((await Undo()).Left.Single().Why=="the Recycle Bin didn’t take it" && File.Exists(P("copy.txt")),"a copy that the bin refuses stays");UndoFiles.Recycle=send;
Check(RecycleOnly.Allowed(0x80|0x2) && !RecycleOnly.Allowed(0x2) && !RecycleOnly.Allowed(0),"Windows is stopped before it erases for good");
{
    var identity=UndoFiles.Identity;UndoFiles.Identity=_=>"0";
    Fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("X"));Move(P("a.txt"),P("X","a.txt"));Copy(P("b.txt"),P("b2.txt"));Folder(P("New"));
    r=await Undo();Check(r.Left.Count==3 && File.Exists(P("X","a.txt")) && Directory.Exists(P("New")) && bin.Count==0,"on a drive without creation times everything is left alone: "+r.Left[^1].Why);
    // A drive without lasting numbers, where the new file even has the old one's time.
    UndoFiles.Identity=_=>"t5";
    Fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("X"));Move(P("a.txt"),P("X","a.txt"));File.Delete(P("X","a.txt"));File.WriteAllText(P("X","a.txt"),"another");
    r=await Undo();Check(r.Left.Single().Why=="I can’t tell if it is still the same one" && File.ReadAllText(P("X","a.txt"))=="another","there a different file with the same time stays");
    Fresh();UndoLog.Begin("x");Folder(P("New"));Move(P("a.txt"),P("New","a.txt"));Move(P("New"),P("Newer"));
    r=await Undo();Check(r.Done.Count==3 && Tree()=="a.txt b.txt c.txt","and untouched ones still go back");
    Fresh();UndoLog.Begin("x");Folder(P("New"));Move(P("New"),P("Newer"));File.WriteAllText(P("Newer","mine.txt"),"");
    r=await Undo();Check(File.Exists(P("Newer","mine.txt")) && r.Left.Count>0,"but not a folder that was used since");
    UndoFiles.Identity=identity;
}
Fresh();UndoLog.Begin("x");Copy(P("a.txt"),P("a2.txt"));
{
    var job=UndoLog.Newest().Job!;var told=job.Steps;Copy(P("b.txt"),P("b2.txt"));UndoLog.Undoing(job);
    r=await UndoRequest.Run(job,told,Go,default);
    Check(r.Done.Count==1 && !File.Exists(P("a2.txt")) && File.Exists(P("b2.txt")) && job.Steps.Length==1,"a step added after the question is not covered by the yes");
}

// Stop.
Fresh();UndoLog.Begin("x");Directory.CreateDirectory(P("X"));foreach(var n in "abc")Move(P(n+".txt"),P("X",n+".txt"));
using(var stop=new CancellationTokenSource()){
    int at=0;bool stopped=false;
    try{await Undo(stop.Token,()=>{if(++at==2)stop.Cancel();return Task.CompletedTask;});}catch(OperationCanceledException){stopped=true;}
    Check(stopped && Tree()=="X X/a.txt X/b.txt c.txt","stop works between two steps, and no step is left half way");
}
var rest=UndoLog.Newest();Check(rest.Last && rest.Job!.Steps.Length==2,"the rest is remembered");
await Undo();Check(Tree()=="X a.txt b.txt c.txt","undo the job carries on");

// The log.
UndoLog.Clear();UndoLog.Begin("one");UndoLog.Add(new("none","pressed Send"));
Check(UndoLog.Newest().Job==null && UndoRequest.Cannot(UndoLog.LastChange()!.Steps)=="I can’t put back: pressed Send.","a job with nothing to put back says so");
UndoLog.Add(new("none","replaced a file",Why:"the old one is gone"));UndoLog.Add(new("setting","muted",To:"mute"));
UndoLog.Ways["setting"]=(_,_)=>throw new InvalidOperationException("boom");
Check(UndoRequest.Plan(UndoLog.Newest().Job!.Steps)=="I’ll undo this: muted. I can’t put back: replaced a file (the old one is gone), pressed Send.","what can't be put back is said first");
r=await Undo();Check(r.Left.Single().Why=="something went wrong","a way that fails is reported, not hidden");
Check(!UndoLog.Newest().Job!.Steps[^1].ToString().Contains("mute"),"a step never prints its contents");
UndoLog.Clear();var both=new List<Task>();
foreach(var n in new[]{"first","second"})both.Add(Task.Run(async()=>{UndoLog.Begin(n);await Task.Delay(n=="first"?80:10);UndoLog.Add(new("copy",n));}));
await Task.WhenAll(both);Check(UndoLog.Newest().Job!.Steps.Length==1,"a late step joins its own job, not the newest one");
UndoLog.Clear();for(int i=0;i<25;i++){UndoLog.Begin("j"+i);UndoLog.Add(new("copy","c"));}
int kept=0;while(UndoLog.Newest().Job is {} j){kept++;foreach(var s in j.Steps)j.Remove(s);}Check(kept==UndoLog.Capacity,"only the last ten jobs are kept");
UndoLog.Begin("old");UndoLog.Add(new("copy","c"));var real=UndoLog.Clock;UndoLog.Clock=()=>real()+TimeSpan.FromHours(13);Check(UndoLog.Newest().Job==null,"jobs are forgotten after 12 hours");UndoLog.Clock=real;
UndoLog.Begin("a");UndoLog.Add(new("copy","c"));UndoLog.Begin("what time is it");Check(UndoLog.Newest() is {Last:false,Job:not null},"a question after a job is noticed");

// Typed text.
Check(UndoText.Blocked("Dear ","Anna","Dear Anna")==null && UndoText.Blocked("","hi","hi")==null && UndoText.Blocked("ab","b","abb")==null && UndoText.Blocked("say  now","hello","say hello now")==null,"typed words can be taken out");
Check(UndoText.Blocked("","hi","")!=null,"a sent message is not called undone");
Check(UndoText.Blocked("Dear ","Anna","Dear Anna!")!=null && UndoText.Blocked("Dear ","Anna","Dear Ann")!=null && UndoText.Blocked("old","new","new")!=null && UndoText.Blocked("abc","xy","axybd")!=null,"text changed since is left alone");

// Settings, with the real WindowsDevices.cs.
{
    var pc=new Pc();var work=new WindowsDevices(pc){Tick=1};
    UndoLog.Ways["setting"]=async(s,t)=>s.To is "wifi" or "bluetooth"?await work.RadioBack(s,t):work.BrightnessBack(s,t);
    UndoLog.Clear();UndoLog.Begin("s");await work.SetRadio(true,false,default);work.Brightness(new("brightness","set",80),5,default);
    Check(UndoLog.Newest().Job!.Steps.Length==2 && UndoRequest.Question(UndoLog.Newest().Job!.Steps)==null,"Wi-Fi and brightness are recorded");
    r=await Undo();Check(r.Done.Count==2 && pc.Wifi==RadioPower.On && pc.Light==40 && UndoLog.Newest().Job==null,"both go back, and undoing is not a new job");
    UndoLog.Begin("s");await work.SetRadio(true,true,default);Check(UndoLog.Newest().Job==null,"a setting that was already right records nothing");
    work.Brightness(new("brightness","set",80),5,default);pc.Light=55;Check((await Undo()).Left.Single().Why=="it changed since" && pc.Light==55,"a level you changed since stays");
    pc.Blue=RadioPower.Off;UndoLog.Clear();UndoLog.Begin("s");await work.SetRadio(false,true,default);
    Check(UndoRequest.Question(UndoLog.Newest().Job!.Steps)!.Contains("turns Bluetooth off"),"turning Bluetooth back off asks first");
}
#if DIRECT
await Direct.Run(Check,P,Fresh,Tree,()=>Undo());
#endif
Directory.Delete(root,true);
Console.WriteLine(passed+" checks passed.");

namespace DrewOrbit{
    // The parts of WindowsHardware.cs that WindowsDevices.cs needs.
    internal enum RadioPower{Unknown,On,Off,Disabled}
    internal enum PlayerState{Other,Playing,Paused,Stopped}
    internal interface IWindowsScreen:IDisposable{int? Read();bool Write(int percent);}
    internal interface IWindowsPlayer{string App{get;}PlayerState State{get;}bool Can(string action);Task<string> Title(CancellationToken token);Task<bool> Send(string action);}
    internal interface IWindowsHardware{Task<bool> AllowRadios(CancellationToken t);Task<RadioPower[]> Radios(bool wifi,CancellationToken t);Task<bool> SetRadio(bool wifi,bool on);IReadOnlyList<IWindowsScreen> Screens(string scope,IntPtr window,CancellationToken t);Task<IReadOnlyList<IWindowsPlayer>> Players(CancellationToken t);}
    internal sealed class Pc:IWindowsHardware{
        internal RadioPower Wifi=RadioPower.On,Blue=RadioPower.On;internal int Light=40;
        public Task<bool> AllowRadios(CancellationToken t)=>Task.FromResult(true);
        public Task<RadioPower[]> Radios(bool wifi,CancellationToken t)=>Task.FromResult(new[]{wifi?Wifi:Blue});
        public Task<bool> SetRadio(bool wifi,bool on){var p=on?RadioPower.On:RadioPower.Off;if(wifi)Wifi=p;else Blue=p;return Task.FromResult(true);}
        public IReadOnlyList<IWindowsScreen> Screens(string scope,IntPtr window,CancellationToken t)=>[new Screen(this)];
        public Task<IReadOnlyList<IWindowsPlayer>> Players(CancellationToken t)=>throw new NotSupportedException();
        sealed class Screen(Pc pc):IWindowsScreen{public int? Read()=>pc.Light;public bool Write(int p){pc.Light=p;return true;}public void Dispose(){}}
    }
}
