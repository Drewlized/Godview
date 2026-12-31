using DrewOrbit;

// The plain steps that make and carry files, on real made-up folders. The rules that read the model's answer are in tests/whole-job.
int passed=0,failed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
string root="";Folders at=null!;
void Fresh(){
    root=Directory.CreateTempSubdirectory("plan").FullName;at=new(root);
    foreach(string p in new[]{"desktop","downloads","documents","pictures","videos","music"})Directory.CreateDirectory(Path.Combine(root,p));
}
string Put(string path,int size=10,int day=1){string f=Path.Combine(root,path);Directory.CreateDirectory(Path.GetDirectoryName(f)!);File.WriteAllText(f,new string('x',size)+path);File.SetLastWriteTime(f,new DateTime(2026,1,day));return f;}
string All()=>string.Join(", ",Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Select(f=>Path.GetRelativePath(root,f).Replace('\\','/')).Order(StringComparer.Ordinal));
string Do(string goal,PlainStep s,string front="",Action? gate=null){
    at.Front=front==""?"":Path.Combine(root,front);
    var files=new PlainFiles(at,front==""?0:1,goal,new DateTime(2026,2,1));
    var step=s.Do switch{"note"=>files.Note(s.Name,s.Place,s.Text),_=>files.Carry(s)};
    if(step.Run==null)return "SAID "+(step.Reply??step.Question);
    return step.Run(gate??(()=>{})).Report.Text;
}
PlainStep Files(string action,string which,string In="here",string to="new folder",string name="")=>new("files"){Action=action,Which=which,In=In,To=to,Name=name};

Fresh();foreach(string f in new[]{"cat.jpg","lake.png","recipe.txt","old.zip"})Put("downloads/"+f);
Do("My downloads are a mess, put all the pictures in their own folder.",Files("move","all pictures",name:"Pictures"),"downloads");
Check(All()=="downloads/Pictures/cat.jpg, downloads/Pictures/lake.png, downloads/old.zip, downloads/recipe.txt","pictures in their own folder: "+All());

// The folder is not open. Its name comes from the person.
Fresh();int d=1;foreach(string f in new[]{"north.txt","east.txt","south.txt"})Put("documents/Reports/"+f,day:d++);Put("documents/other.txt",day:9);
string told=Do("Find the newest file in reports, make a copy and call it final.",Files("copy","newest file","reports","same folder","final"));
Check(All()=="documents/Reports/east.txt, documents/Reports/final.txt, documents/Reports/north.txt, documents/Reports/south.txt, documents/other.txt" && File.ReadAllText(Path.Combine(root,"documents/Reports/final.txt")).EndsWith("south.txt"),"copy of the newest: "+told+" | "+All());
// Once more never replaces the first copy.
File.SetLastWriteTime(Path.Combine(root,"documents/Reports/south.txt"),new DateTime(2026,1,20));
Do("Find the newest file in reports, make a copy and call it final.",Files("copy","newest file","reports","same folder","final"));
Check(File.Exists(Path.Combine(root,"documents/Reports/final 2.txt")),"a second copy gets its own name");

Fresh();Put("downloads/a.mp4",900);Put("downloads/b.zip",700);Put("downloads/c.txt",5);
Do("get the two biggest files out of here and onto the desktop",Files("move","two largest files",to:"desktop"),"downloads");
Check(All()=="desktop/a.mp4, desktop/b.zip, downloads/c.txt","two largest to the desktop: "+All());

Fresh();for(int i=1;i<6;i++)Put($"pictures/p{i}.jpg",day:i);
Do("take the last three photos from my pictures and put copies in a folder called Best",Files("copy","newest three photos","pictures",name:"Best"));
Check(Directory.GetFiles(Path.Combine(root,"pictures/Best")).Select(Path.GetFileName).Order().SequenceEqual(["p3.jpg","p4.jpg","p5.jpg"]) && File.Exists(Path.Combine(root,"pictures/p5.jpg")),"copies of the last three: "+All());

Fresh();foreach(string f in new[]{"x.jpg","y.jpg","z.jpg"})Put("pictures/"+f);
told=Do("rename these to trip 1, trip 2 and so on",Files("rename","all pictures",to:"same folder",name:"trip 1"),"pictures");
Check(All()=="pictures/trip 1.jpg, pictures/trip 2.jpg, pictures/trip 3.jpg","numbered names: "+told+" | "+All());

Fresh();Put("pictures/Screenshot 1.png");Put("pictures/dog.png");
Do("chuck those screenshots into a folder called Shots",Files("move","all screenshots",name:"Shots"),"pictures");
Check(All()=="pictures/Shots/Screenshot 1.png, pictures/dog.png","only the screenshots: "+All());

// A folder that nobody named, a folder that isn't there, and two of the same name.
Fresh();Put("documents/Secret/a.txt");Put("documents/b.txt");
told=Do("copy the newest file and call it final",Files("copy","newest file","secret","same folder","final"));
Check(!All().Contains("final") || !All().Contains("Secret/final"),"the model can't choose a folder: "+told);
Check(Do("copy the newest file in taxes and call it final",Files("copy","newest file","taxes","same folder","final")).StartsWith("SAID"),"a missing folder is said");
Fresh();Put("documents/Taxes/a.txt");Put("desktop/Taxes/b.txt");
Check(Do("copy the newest file in taxes and call it final",Files("copy","newest file","taxes","same folder","final")).Contains("more than one") && All()=="desktop/Taxes/b.txt, documents/Taxes/a.txt","two folders with one name are asked about");

Fresh();told=Do("x",new("note"){Name="call list",Place="desktop",Text="555 0171\n555 0128"});
Check(File.ReadAllText(Path.Combine(root,"desktop/call list.txt"))=="555 0171\r\n555 0128\r\n","a note: "+told);
Do("x",new("note"){Name="call list",Place="desktop",Text="new"});
Check(File.ReadAllText(Path.Combine(root,"desktop/call list.txt")).StartsWith("555") && File.Exists(Path.Combine(root,"desktop/call list 2.txt")),"a note never replaces one");
foreach(string bad in new[]{"..\\..\\evil","a/b","con","run.exe","  ","x.lnk"}){Do("x",new("note"){Name=bad,Place="desktop",Text="t"});}
Check(Directory.GetFiles(root,"*",SearchOption.AllDirectories).All(f=>f.EndsWith(".txt") && Path.GetDirectoryName(f)==Path.Combine(root,"desktop")),"odd names stay in the folder and never run: "+All());
// Stop before the file is written leaves nothing behind.
Fresh();Do("x",new("note"){Name="n",Place="desktop",Text="t"},gate:()=>throw new OperationCanceledException());
Check(All()=="","stopped, and nothing is there");

Console.WriteLine($"{passed} passed, {failed} failed");return failed==0?0:1;

sealed class Folders(string root):IExplorer
{
    internal string Front="";
    public ExplorerView[] Views()=>Front==""?[]:[new(1,Front,Path.GetFileName(Front),[])];
    public string[] Order(ExplorerView v)=>Directory.GetFileSystemEntries(v.Folder);
    public string? Sort(ExplorerView v,string c,bool d)=>null;public string? Show(ExplorerView v,string h)=>null;
    public void Mark(ExplorerView v,string p,bool on,bool clear){}public void Clear(ExplorerView v){}
    public string Recycle(string p)=>throw new InvalidOperationException();
    public string? Place(string name)=>Directory.Exists(Path.Combine(root,name))?Path.Combine(root,name):null;
}
