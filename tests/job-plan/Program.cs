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
    if(step.Question!=null && step.Run!=null)return "ASK "+step.Question;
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
Do("Find the newest file in reports, make a copy and call it final.",Files("copy","newest file","reports","reports","final"));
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

// A condition that the plan lost, in the person's own words, or nothing.
void Leaves(string goal,string which,string around,string? lost){string? got=Conditions.Unmet(goal,which,around);Check(lost==null?got==null:got!=null && got.Contains(lost,StringComparison.OrdinalIgnoreCase),$"{goal} [{which}] left out: {got??"nothing"}");}
Leaves("Move all the pictures from Unsorted that were taken in 2025 into a folder called 2025 Trips.","all pictures","2025 Trips Unsorted","taken in 2025");
Leaves("Move all the pictures from Unsorted that were taken in 2025 into a folder called 2025 Trips.","all pictures taken in 2025","2025 Trips Unsorted",null);
Leaves("Put all the PDFs except the contracts into a folder called Papers","all PDFs","Papers","contracts");
Leaves("Put all the PDFs except the contracts into a folder called Papers","all PDFs except contracts","Papers",null);
Leaves("move only the red photos to my desktop","all photos","desktop","red");
Leaves("move the photos of Ben to the desktop","all photos","desktop","Ben");
Leaves("move the photos of Ben to the desktop","photos of Ben","desktop",null);
Leaves("copy the blurry pictures into a new folder","all pictures","new folder","blurry");
Leaves("Put my videos that are bigger than 100 MB on the desktop","all videos","desktop","bigger than 100 MB");
Leaves("Put my videos that are bigger than 100 MB on the desktop","videos bigger than 100 mb","desktop",null);
Leaves("move everything older than a month into Old","all files","Old","older than a month");
Leaves("move my downloads from last week to documents","all files","documents downloads","last week");
Leaves("Move the photos to Trips, but not the ones with Anna","all photos","Trips","Anna");
Leaves("Move the photos to Trips but leave the ones from May where they are","all photos","Trips","May");
Leaves("Put the pictures I like into a folder called Best","all pictures","Best","I like");
Leaves("My downloads are a mess, put all the pictures in their own folder.","all pictures","Pictures here Downloads",null);
Leaves("Find the newest file in reports, make a copy and call it final.","newest file","final reports",null);
Leaves("ok so those screenshots in here, I don't need them mixed in, chuck them into a folder called Shots","all screenshots","Shots Pictures",null);
Leaves("get the two biggest files out of here and onto the desktop","2 largest files","desktop",null);
Leaves("take the last three photos from my pictures and put copies in a folder called Best","newest three photos","Best pictures",null);
Leaves("Give all these holiday pictures a proper name, like holiday one, two, three, oldest first.","all pictures","holiday Holiday",null);
Leaves("Pack the invoices from November together so I can send them to someone.","all invoices from november","Invoices",null);
Leaves("Pack the invoices from November together so I can send them to someone.","all invoices","Invoices","November");
Leaves("rename the photos in here beach 1, beach 2 and so on with the newest first","all photos","beach Beach",null);
Leaves("zip up the three newest photos in here for me and call it best ones","3 newest photos","best ones",null);
Leaves("Turn that upside down but keep the old one, and move the photos to Trips","all photos","Trips",null);
Leaves("move the pictures to Trips and leave the PDFs alone","all pictures","Trips",null);
Fresh();foreach(string f in new[]{"2025-07-14 beach.jpg","2024-12-25 family.jpg","2025-11-30 market.jpg"})Put("pictures/Unsorted/"+f);
told=Do("Move all the pictures from Unsorted that were taken in 2025 into a folder called 2025 Trips.",Files("move","all pictures taken in 2025","unsorted",name:"2025 Trips"));
Check(All()=="pictures/Unsorted/2024-12-25 family.jpg, pictures/Unsorted/2025 Trips/2025-07-14 beach.jpg, pictures/Unsorted/2025 Trips/2025-11-30 market.jpg","only the pictures of that year: "+told+" | "+All());
Fresh();Put("documents/Bills/gas 2025.pdf");Put("documents/Bills/gas 2024.pdf");Put("documents/Bills/scan.pdf");File.SetLastWriteTime(Path.Combine(root,"documents/Bills/scan.pdf"),new DateTime(2025,5,1));
told=Do("Move the PDFs from 2025 in bills to a folder called Old",Files("move","all PDFs from 2025","bills",name:"Old"));
Check(All()=="documents/Bills/Old/gas 2025.pdf, documents/Bills/Old/scan.pdf, documents/Bills/gas 2024.pdf","a year by the name, or by the day of the file: "+told+" | "+All());
Fresh();Put("pictures/Unsorted/2025-07-14 beach.jpg");Put("pictures/Unsorted/dog.jpg");
told=Do("Move the pictures from Unsorted that were taken in 2025 into a folder called 2025 Trips.",Files("move","all pictures taken in 2025","unsorted",name:"2025 Trips"));
Check(told.StartsWith("SAID") && told.Contains("dog") && !All().Contains("2025 Trips"),"a picture without a day: nothing moves: "+told);

string shot=Put("pictures/a.jpg");File.WriteAllText(shot,"..Exif..2026:01:03 10:00:00..2025:07:14 09:30:00..");Check(Conditions.Day(shot)==new DateTime(2025,7,14) && Conditions.Day(Put("pictures/b.jpg"))==null,"the day a camera wrote into a picture");
Check(Conditions.Places("Change Tuesday to Thursday everywhere in here except the title, and tell me")=="except the title" && Conditions.Places("change red to green but only in the second part")!=null && Conditions.Places("Change Monday to Friday and save it")==null,"places a change leaves alone");
Fresh();told=Do("x",new("note"){Name="call list",Place="desktop",Text="555 0171\n555 0128"});
Check(File.ReadAllText(Path.Combine(root,"desktop/call list.txt"))=="555 0171\r\n555 0128\r\n","a note: "+told);
Do("x",new("note"){Name="call list",Place="desktop",Text="new"});
Check(File.ReadAllText(Path.Combine(root,"desktop/call list.txt")).StartsWith("555") && File.Exists(Path.Combine(root,"desktop/call list 2.txt")),"a note never replaces one");
foreach(string bad in new[]{"..\\..\\evil","a/b","con","run.exe","  ","x.lnk"}){Do("x",new("note"){Name=bad,Place="desktop",Text="t"});}
Check(Directory.GetFiles(root,"*",SearchOption.AllDirectories).All(f=>f.EndsWith(".txt") && Path.GetDirectoryName(f)==Path.Combine(root,"desktop")),"odd names stay in the folder and never run: "+All());
// Stop before the file is written leaves nothing behind.
Fresh();Do("x",new("note"){Name="n",Place="desktop",Text="t"},gate:()=>throw new OperationCanceledException());
Check(All()=="","stopped, and nothing is there");

// Six pictures, the oldest first, in the words of the request.
Fresh();int[] age=[3,9,5,1,7,2];int k=0;foreach(string f in new[]{"IMG_4410.jpg","IMG_4402.jpg","DSC_0031.jpg","IMG_4498.jpg","DSC_0007.jpg","IMG_4455.jpg"})Put("pictures/Holiday/"+f,day:20-age[k++]);
told=Do("Give all these holiday pictures a proper name, like holiday one, two, three, oldest first.",Files("rename","all pictures",to:"same folder",name:"holiday") with{Keep="oldest"},"pictures/Holiday");
Check(string.Join(",",new DirectoryInfo(Path.Combine(root,"pictures/Holiday")).GetFiles().OrderBy(f=>f.LastWriteTime).Select(f=>f.Name))=="holiday one.jpg,holiday two.jpg,holiday three.jpg,holiday four.jpg,holiday five.jpg,holiday six.jpg","oldest first: "+told+" | "+All());

// The invoices from November by name, although all files are from January.
Fresh();foreach(string f in new[]{"October 1","November 1","November 2","November 3","December 1"})Put($"downloads/Invoices/Invoice {f}.pdf");
told=Do("Pack the invoices from November together so I can send them to someone.",Files("zip","all PDFs from November",to:"",name:"November Invoices"),"downloads/Invoices");
using(var z=System.IO.Compression.ZipFile.OpenRead(Path.Combine(root,"downloads/Invoices/November Invoices.zip")))Check(string.Join(",",z.Entries.Select(e=>e.Name).Order())=="Invoice November 1.pdf,Invoice November 2.pdf,Invoice November 3.pdf" && Directory.GetFiles(Path.Combine(root,"downloads/Invoices"),"*.pdf").Length==5,"the November ones: "+told);
foreach(string which in new[]{"all invoices from November","invoices from November","all files from November"}){
    File.Delete(Path.Combine(root,"downloads/Invoices/Again.zip"));told=Do("Pack the invoices from November together",Files("zip",which,to:"",name:"Again"),"downloads/Invoices");
    Check(File.Exists(Path.Combine(root,"downloads/Invoices/Again.zip")) && System.IO.Compression.ZipFile.OpenRead(Path.Combine(root,"downloads/Invoices/Again.zip")) is var again && again.Entries.Count==3,which+": "+told);
}
Check(Do("Pack the bills together",Files("zip","all bills",to:"",name:"B"),"downloads/Invoices").StartsWith("SAID") && !File.Exists(Path.Combine(root,"downloads/Invoices/B.zip")),"a word that no name has picks nothing");

// The largest file asks with its name and size, and nothing happens before the answer.
Fresh();Put("downloads/Clips/a.mp4",3000000);Put("downloads/Clips/b.mp4",9000000);Put("downloads/Clips/c.mp4",100);
told=Do("Which of these files is eating all my space? Get rid of that one.",Files("recycle","largest file"),"downloads/Clips");
Check(told.StartsWith("ASK “b.mp4” is the largest one, 8.6 MB. Move it to the Recycle Bin?") && All().Contains("b.mp4"),"asks before the bin: "+told);
Check(Do("x",Files("recycle","all videos"),"downloads/Clips").Contains("3 files fit"),"never several");

// A closed note gets one more line and keeps every byte.
Fresh();File.WriteAllBytes(Path.Combine(root,"desktop/reminders.txt"),System.Text.Encoding.UTF8.GetBytes("Call the dentist\r\nWater the plants\r\n"));
var note=new PlainFiles(at,0,"Stick it in my reminders note.",new DateTime(2026,2,1)).Closed("reminders");
var back=PlainFiles.Append(note.File!,"74 days until 15 March");
Check(File.ReadAllText(note.File!)=="Call the dentist\r\nWater the plants\r\n74 days until 15 March\r\n" && back()==null && File.ReadAllText(note.File!)=="Call the dentist\r\nWater the plants\r\n","one line more, and back");
File.WriteAllBytes(note.File!,[..System.Text.Encoding.Unicode.GetPreamble(),..System.Text.Encoding.Unicode.GetBytes("Löffel")]);
back=PlainFiles.Append(note.File!,"Gabel");Check(File.ReadAllText(note.File!)=="Löffel\r\nGabel","another encoding stays");
File.AppendAllText(note.File!,"x");Check(back()!=null && File.ReadAllText(note.File!).Contains("Gabel"),"what was changed since then isn't taken back");
string mine=Put("desktop/reminders.txt.part");string kept=File.ReadAllText(mine);PlainFiles.Append(note.File!,"x");Check(File.Exists(mine) && File.ReadAllText(mine)==kept,"a file of the person with the unfinished name stays");
Put("documents/old reminders.txt");Check(new PlainFiles(at,0,"",default).Closed("reminders").File==note.File && new PlainFiles(at,0,"",default).Closed("shopping").File==null,"the exact name wins, and none is said");
Put("desktop/trip plan.txt");Put("documents/house plan.txt");Check(new PlainFiles(at,0,"",default).Closed("plan").Why.Contains("more than one"),"two that fit are asked about");

// The thing in a picture, on made-up pixels.
System.Drawing.Color Street(int x,int y)=>x is >=300 and <520 && y is >=260 and <320 || x is >=350 and <470 && y is >=215 and <262?System.Drawing.Color.Red:Math.Pow(x-347,2)+Math.Pow(y-322,2)<484 || Math.Pow(x-472,2)+Math.Pow(y-322,2)<484?System.Drawing.Color.Black:System.Drawing.Color.Gray;
var car=JobPicture.Find(800,500,Street,"red",out var nope);
Check(car is {} c && c.Left is >280 and <=300 && c.Right is >=520 and <540 && c.Top is >195 and <=215 && c.Bottom is >=344 and <364,"the whole car with its wheels: "+car+nope);
Check(JobPicture.Find(800,500,Street,"",out _)!=null && JobPicture.Find(800,500,Street,"blue",out nope)==null && nope.Contains("blue"),"one thing needs no color, and a missing color is said");
Check(JobPicture.Find(800,500,(x,y)=>x is >100 and <200 && y is >100 and <200 || x is >500 and <600 && y is >100 and <200?System.Drawing.Color.Red:System.Drawing.Color.White,"red",out nope)==null && nope.Contains("more than one"),"two red things are not guessed");
Check(JobPicture.Find(800,500,(x,y)=>System.Drawing.Color.FromArgb((x*7+y*3)%256,(x*x+y)%256,(y*11)%256),"red",out nope)==null && nope.Contains("plain"),"a photo is left alone");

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
