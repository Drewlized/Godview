using System.IO.Compression;
using DrewOrbit;

// Requests about the newest download, on made-up files in a temporary folder that is removed at the end.
// The folder windows are stand-ins, so this says nothing about Windows itself.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string root=Path.Combine(Path.GetTempPath(),"godview-downloads-"+Guid.NewGuid().ToString("N")[..8]);
string At(params string[] p)=>Path.Combine([root,..p]);
FakeExplorer world=null!;
HashSet<string> busy=[],web=[],marks=[];
ExplorerJobs.Writing=p=>busy.Contains(Path.GetFileName(p));ExplorerJobs.FromWeb=p=>web.Contains(Path.GetFileName(p));
ExplorerJobs.KeepMark=(from,to)=>marks.Add(Path.GetFileName(to));ExplorerJobs.Room=_=>1L<<40;
var start=DateTime.Now;
void Fresh()
{
    if(Directory.Exists(root))Directory.Delete(root,true);
    foreach(string f in new[]{"Downloads","Desktop","Documents","Pictures"})Directory.CreateDirectory(At(f));
    world=new(root);busy.Clear();web.Clear();marks.Clear();DownloadTalk.Turn();DownloadTalk.Turn();
}
// Linux gives a file no settable time of birth, so both times are the last change here.
string Put(string name,double minutes,string where="Downloads",int size=2000)
{
    string path=At(where,name);
    if(name.EndsWith(".zip") && size==2000)Zip(path,("photos/one.jpg","a"),("photos/two.jpg","bb"));else File.WriteAllBytes(path,new byte[size]);
    Age(path,minutes);return path;
}
void Age(string path,double minutes){File.SetLastWriteTime(path,DateTime.Now.AddMinutes(-minutes));File.SetCreationTime(path,DateTime.Now.AddMinutes(-minutes));}
void Zip(string path,params (string Name,string Text)[] entries){using var zip=ZipFile.Open(path,ZipArchiveMode.Create);foreach(var (n,t) in entries){var e=zip.CreateEntry(n);if(n.EndsWith('/'))continue;using var w=new StreamWriter(e.Open());w.Write(t);}}
/// Everything the request did and said, the way the app goes through it. A question gets the given answer.
(string Said,string Kind) Ask(string text,bool? yes=null,FrontApp front=FrontApp.Browser,int pick=-1)
{
    DownloadTalk.Turn();
    if(DirectRequest.Read(text,front,DateTime.Now) is not {Files:{Length:>0} files} r || files.Any(f=>f.Verb!=FileVerb.Download))return ("none","none");
    var jobs=new ExplorerJobs(world,front==FrontApp.Explorer?1:0);string said="";var kinds=new List<string>();
    foreach(var job in files){
        var step=jobs.Prepare(job);
        for(int i=0;i<4;i++){
            if(step.NotMine)return (said+"other","none");
            if(step.Choices is {} c){if(pick<0)return (said+step.Question,"choose");step=c[pick].Next();continue;}
            if(step.Question!=null){if(yes==null){kinds.Add("ask");return (said+step.Question,string.Join("+",kinds));}if(yes==false)return (said+"left","left");DownloadTalk.Turn();step=step.Yes?.Invoke()??step with{Question=null};continue;}
            break;
        }
        kinds.Add(job.By);
        if(step.Reply!=null){said+=step.Reply+" ";if(!step.Fine)break;continue;}
        var (report,_)=step.Run!(()=>{});
        if(report.Items.Any(i=>i.State!=JobState.Done))kinds.Add("failed");
        said+=report.Text+" ";
    }
    return (said.Trim(),string.Join("+",kinds));
}
bool Has(string where,string name)=>File.Exists(At(where,name)) || Directory.Exists(At(where,name));

void Words(string file)
{
    int right=0,all=0,wrong=0;
    foreach(string line in File.ReadLines(file).Where(l=>l.Contains('|'))){
        var p=line.Split('|');string want=p[1];all++;
        Fresh();Put("old notes.pdf",3000);
        string name=want.Contains("video")?"beach.mp4":want.Contains("pdf")?"bill.pdf":want.Contains("program")?"setup.exe":want.StartsWith("unzip") || p[0].Contains("unzip") || p[0].Contains("extract")?"trip.zip":"report.docx";
        Put(name,1);
        string before=string.Join("\n",Directory.GetFileSystemEntries(root,"*",SearchOption.AllDirectories).Order());
        var (said,kind)=Ask(p[0],want.StartsWith("ask")?true:null);
        string after=string.Join("\n",Directory.GetFileSystemEntries(root,"*",SearchOption.AllDirectories).Order());
        string to=want.Contains(' ')?want.Split(' ')[^1]:"";string place=to switch{"desktop"=>"Desktop","documents"=>"Documents","pictures"=>"Pictures","Trips"=>Path.Combine("Downloads","Trips"),_=>"Downloads"};
        string first=want.Split(' ','+')[0];
        bool opened=world.Did.Contains("file:"+name),anything=world.Did.Count>0 || before!=after;
        bool ok=first switch{
            "none"=>kind=="none" && !anything,"open"=>opened && before==after && kind=="open",
            "refuse"=>!opened && world.Did.Contains("open:Downloads") && before==after && said.Contains("don’t start"),
            "show"=>!opened && world.Did.Contains("open:Downloads") && before==after && said.Contains(name),
            "where"=>!anything && said.Contains(name) && said.Contains("Downloads"),"done"=>!anything && said.Contains(name),
            "move" or "ask"=>Has(place,name) && !Has("Downloads",name),"copy"=>Has(place,name) && Has("Downloads",name),
            "unzip"=>Has(Path.Combine(place,"photos"),"two.jpg") && Has("Downloads",name) && (!want.Contains("+open") || world.Did.Contains("open:photos")),_=>false};
        if(ok){right++;continue;}
        if(anything)wrong++;
        Console.WriteLine($"  {(anything?"WRONG":"miss ")} {p[0]} | want {want} | {kind} | {said}");
    }
    Console.WriteLine($"{Path.GetFileName(file)}: {right} of {all} right, {wrong} wrong actions");
    Check(right==all,Path.GetFileName(file));
}
try{
    if(args.Contains("--held")){Words(args[Array.IndexOf(args,"--held")+1]);return failed;}
    Words(args.Length>0 && File.Exists(args[0])?args[0]:Path.Combine("tests","downloads","open.txt"));

    // A program is never started, whatever it calls itself, and the newest one is not passed over for an older document.
    foreach(string bad in new[]{"setup.exe","invoice.pdf.exe","tool.ps1","go.bat","link.lnk","page.html","macro.js","x.scr","disk.iso","book\u202Efdp.exe","noending","a.reg"}){
        Fresh();Put("bill.pdf",10);Put(bad,1);
        foreach(string said in new[]{"open what I just downloaded","run the file I just downloaded","open my last download"}){
            var got=Ask(said);
            Check(!world.Did.Any(d=>d.StartsWith("file:")) && world.Did.Contains("open:Downloads"),$"never started: {bad}: {said}: {got.Said}");
        }
    }
    // Half there.
    Fresh();Put("bill.pdf",30);Put("film.mp4.crdownload",5,size:3_000_000);busy.Add("film.mp4.crdownload");
    var half=Ask("is my download finished");Check(half.Said.Contains("film.mp4” is still downloading, 2.9 MB so far"),half.Said);
    half=Ask("open it");Check(!world.Did.Any() && half.Said.Contains("still downloading"),"open it while half: "+half.Said);
    half=Ask("open what I just downloaded");Check(half.Kind=="ask" && half.Said.Contains("bill.pdf") && half.Said.Contains("still downloading"),"names both: "+half.Said);
    half=Ask("put my last download on the desktop",false);Check(!Has("Desktop","bill.pdf") && !Has("Desktop","film.mp4.crdownload"),"nothing moved");
    half=Ask("open what I just downloaded",true);Check(world.Did.Contains("file:bill.pdf"),"yes opens the finished one: "+half.Said);
    Check(Ask("is it finished").Said.Contains("bill.pdf”"),"it is the opened one now");
    busy.Clear();half=Ask("is my download done");Check(half.Said.Contains("bill.pdf") || half.Said.Contains("stopped before"),"stopped: "+half.Said);
    Fresh();Put("film.mp4.part",2);half=Ask("is my download done");Check(half.Said.Contains("“film.mp4” stopped before it was done"),"stopped alone: "+half.Said);
    Fresh();Put("Unconfirmed 48211.crdownload",2);busy.Add("Unconfirmed 48211.crdownload");half=Ask("is it done downloading");Check(half.Said.Contains("without a name yet is still"),"unnamed: "+half.Said);
    Fresh();Put("vacation.part",2);busy.Add("vacation.part");Check(Ask("is the download done").Said.Contains("“vacation”"),"a real name of eight letters");
    Fresh();Put("clip.mp4",0,size:0);Put("aB3xYz_9.mp4.part",0);busy.Add("aB3xYz_9.mp4.part");Check(Ask("is the download done").Said.Contains("“clip.mp4” is still"),"Firefox: the name is on the empty file");
    // It gets its real name between two requests.
    Fresh();string crd=Put("film.mp4.crdownload",1);busy.Add("film.mp4.crdownload");Ask("is my download done");File.Move(crd,At("Downloads","film.mp4"));
    Check(Ask("open it").Kind=="open" && world.Did.Contains("file:film.mp4"),"it is the same download after it got its name");
    // "It" lasts for one request.
    Fresh();Put("bill.pdf",1);Ask("where did my download go");DownloadTalk.Turn();Check(Ask("open it").Kind=="none","another request in between ends it");
    Fresh();Put("bill.pdf",1);Ask("where did my download go");Check(Ask("put it on the desktop").Kind=="move" && Has("Desktop","bill.pdf"),"it goes to the desktop without a question");
    Check(Ask("open it").Kind=="open","and is found there");
    Fresh();Put("bill.pdf",1);foreach(string s in new[]{"send it to Dave","put it in the queue","move it to the trash","play the video","watch this video","put this on repeat"}){Ask("where did my download go");Check(Ask(s).Kind=="none" && Has("Downloads","bill.pdf"),"after a download, still something else: "+s);}
    Directory.CreateDirectory(At("Downloads","Papers"));Ask("where did my download go");Check(Ask("put it in papers").Kind=="move" && Has("Downloads/Papers","bill.pdf"),"a folder that is there");
    Fresh();Put("bill.pdf",1);foreach(string s in new[]{"copy this to the desktop","where is this video saved"})Check(Ask(s).Kind=="none","this is what is in front: "+s);
    Fresh();Put("bill.pdf",1);Check(Ask("move my last download to the Taxes folder").Kind=="ask" && Has("Downloads","bill.pdf"),"a folder that isn’t there is asked about");
    // Nothing fresh: the words mean something else.
    Fresh();Put("bill.pdf",60);foreach(string s in new[]{"where did it go","is it finished","put it on the desktop"})Check(Ask(s).Kind=="none" && !world.Did.Any(),"nothing fresh: "+s);
    Fresh();Check(Ask("open what I just downloaded").Said.Contains("I see no download"),"empty folder");
    Fresh();Put("bill.pdf",60*24*5);Check(Ask("open what I just downloaded").Kind=="ask","an old one is asked about");Check(Ask("open my last download").Kind=="open","the last one is the last one");
    // Another file is selected in the folder in front.
    Fresh();Put("bill.pdf",1);string other=Put("other.pdf",500);world.Windows.Add(new(1,At("Downloads"),"Downloads",[other]));
    Ask("where did my download go");Check(Ask("put it on the desktop",null,FrontApp.Explorer).Kind=="ask","two could be meant");
    DownloadTalk.Turn();Check(Ask("put it on the desktop",null,FrontApp.Explorer).Kind=="none","in File Explorer it is the selected one");
    // Names and kinds.
    Fresh();Put("zoom setup.exe",5);Put("cat.png",1);Check(Ask("where is the zoom installer I just downloaded").Said.Contains("zoom setup"),"by a word of its name");
    Check(Ask("open the zebra file I just downloaded").Said.Contains("I see no download with “zebra”"),"no other one instead");
    Check(Ask("open the PDF I just downloaded").Said.Contains("I see no download that is a PDF"),"no other kind instead");
    Fresh();Put("a.jpg",1);Put("b.jpg",1.01);Check(Ask("open what I just downloaded").Kind=="choose","two at once");Check(Ask("open what I just downloaded",pick:1).Kind=="open" && world.Did.Contains("file:b.jpg"),"the chosen one");
    Fresh();Put("bill.pdf",50);Put("saved.pdf",1,"Desktop");Check(Ask("where did my download go").Said.Contains("bill.pdf"),"an unmarked file elsewhere isn’t one");web.Add("saved.pdf");Check(Ask("where did my download go").Said.Contains("“saved.pdf” is in “Desktop”"),"saved on the desktop");
    // Never over another file.
    Fresh();Put("bill.pdf",1);Put("bill.pdf",9,"Desktop",77);Ask("move my last download to the desktop");Check(new FileInfo(At("Desktop","bill.pdf")).Length==77 && Has("Downloads","bill.pdf"),"no file is replaced");
    // What the second review found: no folder called "trash" or "Dave", no other kind, and "save it" in an Office program is its document.
    foreach(string to in new[]{"move what I just downloaded to the trash","move what I just downloaded to the recycle bin","send what I just downloaded to Dave","put my last download in the bin","throw the file I just downloaded in the garbage","send my latest download to my boss"}){
        Fresh();Put("bill.pdf",1);var got=Ask(to,true);Check(got.Kind=="none" && Has("Downloads","bill.pdf") && Directory.GetDirectories(At("Downloads")).Length==0,to+": "+got.Said);
    }
    Fresh();Put("bill.pdf",1);Directory.CreateDirectory(At("Documents","Taxes"));Check(Ask("move what I just downloaded to Taxes").Kind=="move" && Has("Documents/Taxes","bill.pdf"),"a folder that exists");
    Fresh();Put("bill.pdf",1);Check(Ask("move what I just downloaded to the taxes folder",true).Kind.Contains("move") && !Has("Downloads","bill.pdf"),"the word folder");
    Fresh();Put("bill.pdf",1);Check(Ask("save that picture to my desktop",true).Kind=="none" && Has("Downloads","bill.pdf"),"a picture is no PDF");
    foreach(var office in new[]{FrontApp.Word,FrontApp.Excel,FrontApp.PowerPoint})foreach(bool talk in new[]{false,true})foreach(string say in new[]{"save it to Documents","save the document to Documents","save this to my desktop"}){
        Fresh();Put("bill.docx",1);if(talk)Ask("where is my last download");Check(Ask(say,true,office).Kind=="none" && Has("Downloads","bill.docx"),say+" in "+office+(talk?" after a download":""));
    }
    Fresh();Zip(At("Downloads","pc.zip"),("Foo.{20D04FE0-3AEA-1069-A2D8-08002B30309D}/a.txt","x"));var odd=Ask("unzip it");Check(odd.Said.Contains("can’t use") && Directory.GetDirectories(At("Downloads")).Length==0,"a folder that opens as something else: "+odd.Said);
    // Zip files.
    foreach(var (entry,why) in new[]{("../evil.txt","outside"),("/evil.txt","outside"),("a/../../evil.txt","outside"),("..\\evil.txt","outside"),("C:\\evil.txt","can’t use"),("a:b.txt","can’t use"),("nul.txt","can’t use")}){
        Fresh();Zip(At("Downloads","bad.zip"),("ok.txt","x"),(entry,"y"));var got=Ask("unzip it");
        Check(got.Said.Contains(why) && Directory.GetFileSystemEntries(root,"*",SearchOption.AllDirectories).Length==5,"refused "+entry+": "+got.Said);
    }
    Fresh();Zip(At("Downloads","many.zip"),("a.txt","x"),("b/c.exe","y"),("empty/",""));var un=Ask("unzip it");
    Check(Has("Downloads/many","a.txt") && Has("Downloads/many/b","c.exe") && Has("Downloads/many","empty") && marks.SetEquals(["a.txt","c.exe"]) && !world.Did.Any(),"unzipped, marked, nothing started: "+un.Said);
    DownloadTalk.Turn();Ask("unzip it");Check(Has("Downloads","many (2)"),"a second time beside the first");
    Fresh();File.WriteAllText(At("Downloads","fake.zip"),"not a zip");Check(Ask("unzip it").Said.Contains("damaged"),"not a real zip");
    Fresh();Zip(At("Downloads","cut.zip"),("a.txt",new string('x',500_000)));using(var f=File.OpenWrite(At("Downloads","cut.zip"))){f.Position=60;f.Write(Enumerable.Repeat((byte)0xA7,40).ToArray());}
    un=Ask("unzip it");Check(un.Said.Contains("damaged") && Directory.GetDirectories(At("Downloads")).Length==0,"a damaged one leaves nothing: "+un.Said);
    Fresh();Put("trip.zip",1);ExplorerJobs.Room=_=>5;Check(Ask("unzip it").Said.Contains("room"),"no room");ExplorerJobs.Room=_=>1L<<40;
    Fresh();Put("trip.rar",1);Check(Ask("unzip what I just downloaded").Said.Contains("only unzip .zip"),"rar: "+Ask("unzip what I just downloaded").Said);
    // Stop in the middle.
    Fresh();Zip(At("Downloads","stop.zip"),("a.txt","x"),("b.txt","y"));int n=0;
    var halt=new ExplorerJobs(world,0).Prepare(new(FileVerb.Download){By="unzip",Items=new("newest")}).Run!(()=>{if(++n==3)throw new OperationCanceledException();});
    Check(halt.Report.Stopped && halt.Stop!=null && Directory.GetDirectories(At("Downloads")).Length==0,"stop leaves nothing: "+halt.Report.Text);
}finally{if(Directory.Exists(root))Directory.Delete(root,true);}
Console.WriteLine($"{passed} passed, {failed} failed");
return failed;
namespace DrewOrbit{static class DirectTurns{internal static Func<string,string?>? StampOf=null;}}
