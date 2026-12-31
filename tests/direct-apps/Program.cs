using DrewOrbit;

// Requests, plans and results for File Explorer and Excel. Files are real, in a temporary folder that is removed
// at the end. The folder windows, the Recycle Bin and Excel are stand-ins, so this says nothing about Windows itself.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
void Same(string? got,string want,string name)=>Check(got==want,$"{name}\n   got  {got}\n   want {want}");
var now=new DateTime(2026,12,30,16,0,0);

if(args is ["--phrases",..]){
    Office.On=true;
    // Lists which lines of other test files these readers would take.
    foreach(string line in args.Skip(1).SelectMany(File.ReadLines).SelectMany(l=>l.Split('\t').SelectMany(p=>p.Split("||"))).Select(l=>l.Trim().TrimEnd('.')).Where(l=>l.Contains(' ')).Distinct())
        foreach(var front in Enum.GetValues<FrontApp>())
            if(DirectRequest.Read(line,front,now) is {} r)Console.WriteLine($"{front}\t{line}\t{string.Join("+",r.Files.Select(f=>f.Verb.ToString()).Concat(r.Sheets.Select(s=>s.Verb.ToString())).Concat(r.Office.Select(o=>o.App.ToString())))}");
    return 0;
}
string Said(string text,FrontApp front=FrontApp.Explorer)
{
    if(DirectRequest.Read(text,front,now) is not {} r)return "none";
    return string.Join(" + ",r.Files.Select(f=>f.Verb+(f.Items is {} i?" "+Set(i):"")+(f.Names.Length>0?" ["+string.Join("|",f.Names)+"]":"")+(f.By!=""?" by "+f.By+(f.Down?" down":""):"")+(f.Dest!=""?" to "+f.Dest:"")+(f.Place!=""?" in "+f.Place:"")).Concat(r.Sheets.Select(Sheet)));
}
string Set(FileSet i)=>i.Which+(i.Name!=""?" "+i.Name:"")+(i.Kind!=""?" "+i.Kind:"")+(i.Terms.Length>0?" ~"+string.Join(",",i.Terms):"")+(i.Prefix!=""?" ^"+i.Prefix:"")+(i.From!=null?" from "+i.From?.ToString("yyyy-MM-dd"):"")+(i.To!=null?" to "+i.To?.ToString("yyyy-MM-dd"):"")+
    (i.Over!=null?" >"+i.Over:"")+(i.Under!=null?" <"+i.Under:"")+(i.Order!=""?$" {i.Order} {i.Take}":"")+(i.Exactly>0?" ="+i.Exactly:"")+(i.One?" one":"")+(i.Except!=null?" except("+Set(i.Except)+")":"")+(i.Place!=""?" @"+i.Place:"");
string Sheet(SheetJob j)=>j.Verb+(j.At is {} a?" "+(a.Kind=="cells"?a.Area.ToString():a.Kind+(a.Name!=""?":"+a.Name:"")):"")+(j.Values.Length>0?" ["+string.Join("|",j.Values)+"]":"")+(j.Text!=""?" "+j.Text:"")+(j.Sum is {} s?" ="+(s.Literal??string.Concat(s.Parts.Select(p=>p.Kind=="cells"?"{"+p.Text+"}":p.Text))):"")+(j.Verb==SheetVerb.Filter?" "+j.Test:"")+(j.Down is {} d?d?" down":" up":"")+(j.End>0?" end "+j.End:"");

// ---- File Explorer: what the words mean
foreach(var (text,want) in new[]{
    ("sort by date","Sort by date down"),("sort these files by name","Sort by name"),("sort by size smallest first","Sort by size"),("arrange everything by type","Sort by type"),("show the newest first","Sort by date down"),
    ("sort by date modified, oldest first","Sort by date"),("sort alphabetically","Sort by name"),("sort by name z to a","Sort by name down"),
    ("show as large icons","View by large icons"),("switch to details view","View by details"),
    ("select all PDFs","Select all PDF"),("select everything","Select all"),("select all","none"),("select the first three files","Select all first 3"),("select everything except the folders","Select all except(all folder)"),
    ("select all pictures from last week","Select all picture from 2026-12-20 to 2026-12-28"),("select the 5 largest files","Select all largest 5"),("select files older than 30 days","Select all to 2026-11-30"),
    ("select files larger than 100 MB","Select all >104857600"),("select report.docx","Select named report.docx one"),("invert the selection","Invert"),("select nothing","Deselect"),
    ("select all files with invoice in the name","Select all ~invoice"),("select all files starting with IMG","Select all ^img"),
    ("what is selected","Count selected"),("how many PDFs are there","Count all PDF"),("how many files are selected","Count selected"),("how big are these files","Count selected by size"),("how many files are on my desktop","Count all @desktop"),
    ("make a folder called Taxes 2026","Create [Taxes 2026]"),("create a new folder on my desktop called Cats and Dogs","Create [Cats and Dogs] in desktop"),("make folders called One, Two and Three","Create [One|Two|Three]"),
    ("make a Receipts folder in documents","Create [Receipts] in documents"),("make a new folder","Create"),("create a folder named Trips in my documents","Create [Trips] in documents"),
    ("move these to Documents","Move selected to documents"),("move the selected files to the Invoices folder","Move selected to Invoices"),("copy these files to a new folder called Backup","Copy selected to @new:Backup"),
    ("move all screenshots on my desktop to a folder called Screenshots","Move all picture ~screenshot @desktop to @new:Screenshots"),("move the files in downloads to documents","Move all @downloads to documents"),
    ("put all the PDFs in the Papers folder","Move all PDF to Papers"),("move everything except the videos to Old","Move all except(all video) to Old"),("copy report.docx to my desktop","Copy named report.docx one to desktop"),
    ("move the newest file to pictures","Move all newest 1 to pictures"),("move these to the other window","Move selected to @other"),("move the insurance PDFs to Archive","Move all PDF ~insurance to Archive"),
    ("make a folder called Trip and move these into it","Create [Trip] + Move selected to @made"),("select all PDFs and then move them to Papers","Select all PDF + Move selected to Papers"),
    ("rename this file to Final version","Rename selected one [Final version]"),("rename notes.txt to ideas","Rename named notes.txt one [ideas]"),("rename this folder to Old","none"),
    ("delete these files","Recycle selected"),("move all zip files to the recycle bin","Recycle all zip file"),("delete this","Recycle selected"),("permanently delete these files","none"),
    // Not about files, conditional, for later, or a negation.
    ("put this on the left","none"),("move this window to the other monitor","none"),("copy this text to the clipboard","none"),("don't delete these files","none"),("delete these files tomorrow","none"),("move these if they are old","none"),
    ("copy the second link","none"),("close this folder","none"),("open the invoices folder","none"),("select the second tab","none"),("move these to Documents in ten minutes","none"),("delete everything but not the PDFs","Recycle all except(all PDF)"),
    ("search for pancakes","Search [pancakes]"),("look for pancakes","Search [pancakes]"),("search for pancakes in this folder","Search [pancakes]"),("search this folder for my taxes 2025","Search [my taxes 2025]"),("find pancakes here","Search [pancakes]"),
    ("search for files called pancakes","Search [pancakes]"),("search for anything with waffle","Search [waffle]"),("search for \"how to bake\"","Search [how to bake]"),("please search for pancakes.","Search [pancakes]"),
    ("search for pancakes on google","none"),("search google for pancakes","none"),("search the web for pancakes","none"),("search for pancakes online","none"),("search for cats on youtube","none"),("search for how to make pancakes","none"),
    ("search for pancakes and open the first one","none"),("search for pancakes in downloads","none"),("search for the PDF I downloaded yesterday","none"),("search for it","none"),("find pancakes","none"),("search for pancakes tomorrow","none"),("don't search for pancakes","none"),
    ("open this folder's properties","Properties by folder"),("show this folders properties","Properties by folder"),("show the properties of this folder","Properties by folder"),("open the properties","Properties"),("show properties","Properties"),
    ("show me the properties of report.pdf","Properties named report.pdf one"),("open this file's properties","Properties selected one"),("open the properties for the selected file","Properties selected one"),("open the printer's properties","none"),
    ("select the newest files","none")})Same(Said(text),want,text);
foreach(string text in new[]{"look for something with a long battery life","look for all items with a discount","search for anything with chocolate","search here for budget","search this window for budget","find budget here","search for everything with nuts"})Same(Said(text,FrontApp.Browser),"none","in a browser: "+text);
foreach(string text in new[]{"search this folder for budget","search for files called budget","find budget in this folder"})Same(Said(text,FrontApp.Browser),"Search [budget]","a folder is named: "+text);
foreach(string text in new[]{"search for the calculator app","search for settings"})Same(Said(text),"none","for Start: "+text);
foreach(string text in new[]{"search for pancakes","open the properties","sort by date","select everything","delete this","move these to Documents","delete these files","make a folder called X","select all PDFs","rename this file to X","show as list"})Same(Said(text,FrontApp.Browser) is var s && text.StartsWith("make")?"none":s,"none","in a browser: "+text);
Same(Said("make a folder called Trips on my desktop",FrontApp.Browser),"Create [Trips] in desktop","a named place needs no window");
Same(Said("move the selected files to Documents",FrontApp.Other),"Move selected to documents","selected files are clear from any app");
foreach(var (text,want) in new[]{
    ("Make a new folder called Invoices in Downloads, move the three PDFs into it and name them Invoice 1, Invoice 2 and Invoice 3","Create [Invoices] in downloads + Move all PDF =3 to @made + Name selected [Invoice 1|Invoice 2|Invoice 3]"),
    ("name these Front, Back and Side","Name selected [Front|Back|Side]"),("rename them to One and Two","Name selected [One|Two]"),("name it Trip","none"),
    ("Put all the photos in this folder in a zip file and name it Beach photos","Zip all picture [Beach photos]"),("zip these files","Zip selected"),("compress all PDFs into a zip called Papers.zip","Zip all PDF [Papers]"),
    ("put the selected files in a zip file","Zip selected"),("zip these and email them to Sam","none"),("don't zip these files","none"),("zip up my jacket","none"),("what is a zip file","none"),
    ("select the three PDFs","Select all PDF =3"),("move the 2 pictures to Trip","Move all picture =2 to Trip"),
})Same(Said(text),want,"files: "+text);
Same(Said("Make a folder called X in Downloads and move the PDFs into it",FrontApp.Browser),"Create [X] in downloads + Move all PDF to @made","a folder in a named place says that files are meant");
Same(Said("move the PDFs into it",FrontApp.Browser),"none","alone it may be about the page");
foreach(var (text,want) in new[]{
    ("Make folders called Photos and Papers in Downloads, put the pictures in Photos and the PDFs in Papers","Create [Photos|Papers] in downloads + Move all picture to Photos + Move all PDF to Papers"),
    ("Make a folder called Best on my desktop, copy the two newest photos into it and open it","Create [Best] in desktop + Copy all picture newest 2 to @made + Open to @made"),
    ("move the PDFs to Papers and the photos to Trip","Move all PDF to Papers + Move all picture to Trip"),
    ("move the PDFs to Papers and the rest to Trip","none"),("make a folder called Trip and open Chrome","none"),("open it","none"),("make folders called A and B and open it","none"),
    ("move the PDFs to Black and White","Move all PDF to Black and White"),("move the photos and the PDFs to Trip","none"),
})Same(Said(text),want,"several folders: "+text);
Same(Said("sort by date in File Explorer",FrontApp.Browser),"Sort by date down","File Explorer by name");
Check(ExplorerRequest.BadName("a/b")!=null && ExplorerRequest.BadName("con")!=null && ExplorerRequest.BadName("..")!=null && ExplorerRequest.BadName("Taxes 2026")==null && ExplorerRequest.BadName("x\u202Etxt")!=null,"names that Windows can't use");

// ---- File jobs on real files
string root=Path.Combine(AppContext.BaseDirectory,"direct-apps-"+Guid.NewGuid().ToString("N"));
string down=Path.Combine(root,"Downloads"),docs=Path.Combine(root,"Documents"),desk=Path.Combine(root,"Desktop");
string F(params string[] parts){string p=Path.Combine([root,..parts]);Directory.CreateDirectory(Path.GetDirectoryName(p)!);File.WriteAllText(p,string.Join("/",parts));return p;}
FakeExplorer pc=new(root);
void Fresh(params string[] selected)
{
    if(Directory.Exists(root))Directory.Delete(root,true);
    foreach(string d in new[]{down,docs,desk,Path.Combine(root,"Pictures"),Path.Combine(docs,"Invoices")})Directory.CreateDirectory(d);
    foreach(string f in new[]{"a.pdf","b.pdf","c.pdf","photo.jpg","notes.txt"})F("Downloads",f);
    F("Downloads","Trip","one.jpg");F("Downloads","Trip","deep","two.jpg");
    pc=new(root);pc.Windows.Add(new(7,down,"Downloads",selected.Select(s=>Path.Combine(down,s)).ToArray()));
}
int checks=0;
DirectStep Plan(string text,ExplorerJobs? jobs=null,int step=0)=>(jobs??new(pc,7)).Prepare(DirectRequest.Read(text,FrontApp.Explorer,now)!.Files[step]);
JobReport Go(DirectStep step,int stopAfter=int.MaxValue){checks=0;Check(step.Run!=null,"a step to run: "+step.Reply+step.Question);return step.Run!(()=>{if(++checks>stopAfter)throw new OperationCanceledException();}).Report;}
string Names(string folder)=>string.Join(",",Directory.GetFileSystemEntries(folder).Select(p=>Path.GetFileName(p)!).Order(StringComparer.Ordinal));
try{
    // One sentence, three jobs, and the files of the second are the ones that get the names.
    Fresh();
    string whole="Make a new folder called Invoices in Downloads, move the three PDFs into it and name them Invoice 1, Invoice 2 and Invoice 3";
    foreach(nint front in new nint[]{7,99}){
        Fresh();if(front==99)pc.Windows.Clear();
        ExplorerJobs all=new(pc,front);for(int i=0;i<3;i++){var step=Plan(whole,all,i);Check(step.Question==null,"no question in "+whole+": "+step.Question);Check(Go(step).Complete,"step "+i+" is complete");}
        Same(Names(Path.Combine(down,"Invoices")),"Invoice 1.pdf,Invoice 2.pdf,Invoice 3.pdf","the whole job with window "+front);
        Same(File.ReadAllText(Path.Combine(down,"Invoices","Invoice 1.pdf")),"Downloads/a.pdf","in the order of the folder");
        Same(Names(down),"Invoices,Trip,notes.txt,photo.jpg","the rest stays");
    }
    // Two new folders, and "Photos" is the new one, not the main Pictures folder.
    foreach(nint front in new nint[]{7,99}){
        const string sort="Make folders called Photos and Papers in Downloads, put the pictures in Photos and the PDFs in Papers";
        Fresh();if(front==99)pc.Windows.Clear();
        ExplorerJobs all=new(pc,front);for(int i=0;i<3;i++){var step=Plan(sort,all,i);Check(step.Question==null,"no question: "+step.Question);Check(Go(step).Complete,"sorted, step "+i);}
        Same(Names(Path.Combine(down,"Photos"))+" "+Names(Path.Combine(down,"Papers"))+" "+Names(down)+" "+Names(Path.Combine(root,"Pictures")),"photo.jpg a.pdf,b.pdf,c.pdf Papers,Photos,Trip,notes.txt ","each in its folder");
    }
    {const string best="Make a folder called Best on my desktop, copy the newest photo into it and open it";
        Fresh();ExplorerJobs all=new(pc,7);for(int i=0;i<3;i++)Check(Go(Plan(best,all,i)).Complete,"best, step "+i);
        Same(Names(Path.Combine(desk,"Best"))+" "+string.Join(",",pc.Did),"photo.jpg open:Best","made, filled and opened");Check(File.Exists(Path.Combine(down,"photo.jpg")),"a copy leaves the photo");}
    Fresh();File.Delete(Path.Combine(down,"c.pdf"));{ExplorerJobs two=new(pc,7);Go(Plan(whole,two,0));var ask=Plan(whole,two,1);Check(ask.Question?.StartsWith("I found 2, not 3")==true && ask.Yes!=null,"another number is a question: "+ask.Question);
        Go(ask.Yes!());Check(Plan(whole,two,2).Reply?.Contains("2 files and 3 names")==true,"names and files must match");Same(Names(Path.Combine(down,"Invoices")),"a.pdf,b.pdf","so nothing is renamed");}
    Fresh("a.pdf","b.pdf");Check(Plan("name these b and c").Reply?.Contains("already there")==true,"a name in use is refused before anything changes");Check(Plan("name these x and x").Reply!=null,"the same name twice");Same(Names(down),"Trip,a.pdf,b.pdf,c.pdf,notes.txt,photo.jpg","nothing changed");
    Check(Go(Plan("name these Front and Back"),1) is {Done:1,Stopped:true} half && half.Changes.Length==1,"stop between two names");
    // A zip file is new, holds what was asked, and leaves the files where they are.
    Fresh();var zipped=Go(Plan("Put all PDFs in a zip file and name it Papers"));Check(zipped.Complete,"zip: "+zipped.Text);
    using(var made=System.IO.Compression.ZipFile.OpenRead(Path.Combine(down,"Papers.zip")))Same(string.Join(",",made.Entries.Select(e=>e.FullName)),"a.pdf,b.pdf,c.pdf","what is in the zip file");
    Check(File.Exists(Path.Combine(down,"a.pdf")) && Plan("Put all PDFs in a zip file and name it Papers").Reply?.Contains("don’t replace")==true,"an existing zip file is not replaced");
    Fresh("Trip");Go(Plan("zip this folder"));using(var made=System.IO.Compression.ZipFile.OpenRead(Path.Combine(down,"Trip.zip")))Same(string.Join(",",made.Entries.Select(e=>e.FullName).Order(StringComparer.Ordinal)),"Trip/deep/two.jpg,Trip/one.jpg","a folder keeps its shape");
    Fresh();Go(Plan("zip all PDFs as Papers"),2);Same(Names(down),"Trip,a.pdf,b.pdf,c.pdf,notes.txt,photo.jpg","stop leaves no half zip file");
    Fresh("a.pdf","b.pdf");
    var plan=Plan("move these to Documents");Check(plan.Question==null,"moving the selected files needs no question");
    var done=Go(plan);
    Same(done.Text,"Moved “a.pdf”, “b.pdf” to “Documents”.","moved text");Check(done is{Done:2,Complete:true} && Names(docs)=="Invoices,a.pdf,b.pdf" && Names(down)=="Trip,c.pdf,notes.txt,photo.jpg","both moved");
    Check(done.Changes.Length==2 && done.Changes[0] with{Stamp=null}==new JobChange("move",Path.Combine(down,"a.pdf"),Path.Combine(docs,"a.pdf")),"moves are recorded");

    // One file and one folder that were pointed at.
    Fresh();string one=Path.Combine(down,"c.pdf"),bills=Path.Combine(docs,"Invoices");
    plan=new ExplorerJobs(pc,7).Pointed(new(one,bills,false,false));Check(plan.Question==null,"two clear places need no question");
    Same(Go(plan).Text,"Moved “c.pdf” to “Invoices”.","pointed move");Check(File.Exists(Path.Combine(bills,"c.pdf")) && !File.Exists(one),"the pointed file moved");
    Fresh();plan=new ExplorerJobs(pc,7).Pointed(new(one,bills,false,true));Same(plan.Question,$"Move “c.pdf” to “Invoices” in “{Path.GetFileName(docs)}”?","an unclear place asks, and says in which folder it is");Check(File.Exists(one),"nothing moves before the answer");
    Fresh();Go(new ExplorerJobs(pc,7).Pointed(new(one,bills,true,false)));Check(File.Exists(one) && File.Exists(Path.Combine(bills,"c.pdf")),"a pointed copy");
    Fresh();File.WriteAllText(Path.Combine(bills,"c.pdf"),"mine");done=Go(new ExplorerJobs(pc,7).Pointed(new(one,bills,false,false)));Check(File.ReadAllText(Path.Combine(bills,"c.pdf"))=="mine" && File.Exists(one),"a pointed move never replaces a file");
    Check(new ExplorerJobs(pc,7).Pointed(new(Path.Combine(down,"gone.pdf"),bills,false,false)).Run==null,"a file that is gone");
    Fresh();done=Go(new ExplorerJobs(pc,7).Pointed(new(docs,down,false,false)));Check(Directory.Exists(docs),"a main folder stays: "+done.Text);
    Same(ExplorerJobs.Shown("report",["/x/report.docx","/x/other.txt"]),"/x/report.docx","Windows can hide the ending");Check(ExplorerJobs.Shown("report",["/x/report.docx","/x/report.pdf"])==null,"two files with one name");Same(ExplorerJobs.Shown("report.pdf",["/x/report.docx","/x/report.pdf"]),"/x/report.pdf","the ending tells");

    // Never over another file.
    Fresh("a.pdf","b.pdf");string mine=F("Documents","a.pdf");
    plan=Plan("move these to Documents");done=Go(plan);
    Same(done.Text,"Moved “b.pdf” to “Documents”. Skipped “a.pdf”: that name is already there.","taken name");Check(File.ReadAllText(mine)=="Documents/a.pdf" && File.Exists(Path.Combine(down,"a.pdf")),"the other file is untouched");
    var both=plan.After!(done)!;Check(both.Question!.Contains("keep both"),"offers to keep both");
    done=Go(both);Check(Names(docs)=="Invoices,a (2).pdf,a.pdf,b.pdf" && File.ReadAllText(mine)=="Documents/a.pdf","keeps both");

    // Stop between items, and the report says how far it got.
    Fresh("a.pdf","b.pdf","c.pdf");var stopped=Plan("move these to Documents").Run!(new Action(()=>{if(++checks>1)throw new OperationCanceledException();}) is var gate?Reset(gate):gate);
    Action Reset(Action g){checks=0;return g;}
    Check(stopped.Report is{Stopped:true,Done:1,Skipped:2,Complete:false} && stopped.Stop is OperationCanceledException && Names(down)=="Trip,b.pdf,c.pdf,notes.txt,photo.jpg","stop after one");
    Same(stopped.Report.Text,"Stopped. Moved “a.pdf” to “Documents”. Skipped “b.pdf”, “c.pdf”: stopped before this one.","stopped text");

    // A folder is copied whole or not at all.
    Fresh("Trip");done=Go(Plan("copy these to Documents"));Check(File.Exists(Path.Combine(docs,"Trip","deep","two.jpg")) && Directory.Exists(Path.Combine(down,"Trip")) && done.Changes.Single().Kind=="copy","folder copied");
    Fresh("Trip");done=Go(Plan("copy these to Documents"),2);Check(done.Stopped && Names(docs)=="Invoices","a stopped folder copy leaves nothing behind");
    Fresh("Trip");done=Go(new ExplorerJobs(pc,7).Prepare(DirectRequest.Read("move these to a new folder called Trip",FrontApp.Explorer,now)!.Files[0]));Check(done.Done==0 && Directory.Exists(Path.Combine(down,"Trip","deep")),"a folder never goes inside itself");

    // New folders, with the next part of the request using them.
    Fresh("a.pdf","photo.jpg");var chain=new ExplorerJobs(pc,7);const string both2="make a folder called Trip 2027 and move these into it";
    Go(Plan(both2,chain));done=Go(Plan(both2,chain,1));Check(Names(Path.Combine(down,"Trip 2027"))=="a.pdf,photo.jpg","made and filled");
    Fresh();done=Go(Plan("move all PDFs to a folder called Papers"));Same(done.Text,"Moved “a.pdf”, “b.pdf”, “c.pdf” to “Papers”, which is new.","new folder text");Check(done.Changes[0].Kind=="create-folder" && done.Changes.Length==4,"the new folder is recorded first");
    Fresh();plan=Plan("move all PDFs to the Papers folder");Check(plan.Question=="I found no folder called “Papers”. Should I make it in “Downloads”?","asks before inventing a folder");done=Go(plan.Yes!());Check(Names(Path.Combine(down,"Papers"))=="a.pdf,b.pdf,c.pdf","yes makes it");
    Fresh("a.pdf");done=Go(Plan("move these to Invoices"));Check(File.Exists(Path.Combine(docs,"Invoices","a.pdf")),"finds an existing folder in Documents");
    Fresh();plan=Plan("make a folder called Trip");done=Go(plan);Same(done.Text,"Nothing was made. Skipped “Trip”: it is already there.","folder that exists");
    Fresh();plan=Plan("make a new folder");Check(plan.Question=="What should I call the new folder?","asks for a name");Go(plan.Named!("Taxes"));Check(Directory.Exists(Path.Combine(down,"Taxes")),"named by the answer");
    Check(plan.Named!("../../x").Reply!.Contains("can’t use that"),"a name can't leave the folder");

    // Search and properties.
    Fresh();done=Go(Plan("search for pancakes"));Same(done.Text,"Searched “Downloads” for “pancakes”.","search text");Check(pc.Did.SequenceEqual(["search:Downloads:pancakes"]) && done.Changes.Length==0,"searches in the folder in front");
    Fresh();pc.Nothing=true;done=Go(Plan("search for bitcoin price"));Same(done.Text,"Searched “Downloads” for “bitcoin price” and found nothing so far. Say “on Google” to search the web.","a search without a result names the way to the web");pc.Nothing=false;
    Fresh();pc.Windows[0]=pc.Windows[0] with{Folder="",Title="“pancakes” in Downloads"};pc.From=down;Go(Plan("search for waffles"));Check(pc.Did.SequenceEqual(["search:Downloads:waffles"]),"a second search is in the same folder");
    pc.Did.Clear();Go(Plan("open this folder's properties"));Check(pc.Did.SequenceEqual(["properties:Downloads"]),"while results show, this folder is the one that was searched");
    pc.From="";Check(Plan("search for waffles").Reply!.Contains("ordinary folder"),"This PC says what to do");
    Fresh();done=Go(Plan("open this folder's properties"));Same(done.Text,"Here are the properties of “Downloads”.","properties text");Check(pc.Did.SequenceEqual(["properties:Downloads"]),"the folder itself");
    Fresh("Trip");Go(Plan("open this folder's properties"));Check(pc.Did.SequenceEqual(["properties:Trip"]),"one selected folder is this folder");
    Fresh("a.pdf");Go(Plan("open this folder's properties"));Go(Plan("open this file's properties"));Go(Plan("show the properties of notes.txt"));Check(pc.Did.SequenceEqual(["properties:Downloads","properties:a.pdf","properties:notes.txt"]),"a file, by selection and by name");
    Fresh("a.pdf","b.pdf");Same(Plan("open the properties").Reply,"2 items are selected. Select only one.","two selected");

    // Rename.
    Fresh("notes.txt");done=Go(Plan("rename this file to Ideas"));Check(File.Exists(Path.Combine(down,"Ideas.txt")) && done.Changes.Single().Kind=="rename","keeps the ending");
    Fresh("notes.txt");Check(Plan("rename this file to notes.pdf").Reply!.Contains("doesn’t convert"),"another ending is refused");
    Fresh("a.pdf");done=Go(Plan("rename this file to b"));Check(done.Done==0 && File.ReadAllText(Path.Combine(down,"b.pdf"))=="Downloads/b.pdf","never over another file");

    // The Recycle Bin always asks, and the yes is for those files only.
    Fresh("a.pdf","b.pdf");plan=Plan("delete these files");Same(plan.Question,"Move 2 files to the Recycle Bin: “a.pdf”, “b.pdf”?","deleting asks");
    File.WriteAllText(Path.Combine(down,"b.pdf"),"something newer and longer");done=Go(plan);
    Check(done is{Done:1,Skipped:1} && File.Exists(Path.Combine(down,"b.pdf")) && done.Changes.Single() is{Kind:"recycle",To.Length:>0},"a changed file stays");
    Fresh("a.pdf");pc.NoBin="this drive has no Recycle Bin for it, and I don’t delete for good";done=Go(Plan("delete these files"));Check(done.Failed==1 && File.Exists(Path.Combine(down,"a.pdf")),"no Recycle Bin, no deleting");
    Fresh();Check(Plan("delete everything in documents").Question!.Contains("“Invoices”"),"a whole folder is listed first");
    Check(new ExplorerJobs(pc,7).Prepare(new(FileVerb.Recycle){Items=new("selected")}).Reply!.StartsWith("Nothing is selected"),"nothing selected, nothing done");
    Fresh();pc.Windows[0]=pc.Windows[0] with{Selected=[docs]};done=Go(Plan("delete these files"));Check(done.Done==0 && Directory.Exists(docs) && done.Text.Contains("main folders"),"a main folder is never deleted");
    done=Go(Plan("move these to pictures"));Check(done.Done==0 && Directory.Exists(docs),"or moved");

    // Descriptions.
    Fresh();File.SetLastWriteTime(Path.Combine(down,"a.pdf"),now.AddDays(-90));File.SetLastWriteTime(Path.Combine(down,"b.pdf"),now.AddDays(-1));File.SetLastWriteTime(Path.Combine(down,"c.pdf"),now.AddDays(-2));
    string Pick(string text){pc.Marked.Clear();var s=Plan(text);if(s.Run==null)return s.Reply??s.Question!;Go(s);return string.Join(",",pc.Marked.Order(StringComparer.Ordinal));}
    Same(Pick("select all PDFs"),"a.pdf,b.pdf,c.pdf","all PDFs");Same(Pick("select PDFs older than 30 days"),"a.pdf","older");Same(Pick("select PDFs from yesterday"),"b.pdf","yesterday");Same(Pick("select the newest PDF"),"b.pdf","newest");
    Same(Pick("select all PDFs except a.pdf"),"b.pdf,c.pdf","except");Same(Pick("select everything except the folders"),"a.pdf,b.pdf,c.pdf,notes.txt,photo.jpg","no folders");
    pc.Shown=new[]{"c.pdf","Trip","a.pdf","b.pdf"}.Select(n=>Path.Combine(down,n)).ToArray();Same(Pick("select the first two files"),"Trip,c.pdf","first two as shown");Same(Pick("select the last file"),"b.pdf","last as shown");
    Check(Pick("select the PDF").Contains("Which one?"),"one of three asks");Check(Pick("select all spreadsheets").StartsWith("Nothing in"),"no match changes nothing");
    pc.Windows[0]=pc.Windows[0] with{Selected=[Path.Combine(down,"a.pdf")]};pc.Marked.Clear();Go(Plan("invert the selection"));Same(string.Join(",",pc.Marked.Order(StringComparer.Ordinal)),"Trip,b.pdf,c.pdf,notes.txt,photo.jpg","inverted");
    Check(Plan("how many PDFs are there").Reply!.StartsWith("3 files fit in “Downloads”"),"counting: "+Plan("how many PDFs are there").Reply);
    Check(Plan("what is selected").Reply!.StartsWith("1 file is selected, "),"what is selected: "+Plan("what is selected").Reply);

    // Which window.
    Fresh("a.pdf");pc.Windows.Add(new(8,docs,"Documents",[Path.Combine(docs,"x")]));var other=new ExplorerJobs(pc,99);
    plan=other.Prepare(DirectRequest.Read("delete the selected files",FrontApp.Other,now)!.Files[0]);Check(plan.Question!.StartsWith("Which folder do you mean: 1. “Downloads”, 2. “Documents”") && plan.Run==null,"two folders with a selection: asks which");
    Check(plan.Choices![0].Next().Question!.Contains("“a.pdf”"),"the choice goes on with the request");
    pc.Windows[1]=pc.Windows[1] with{Selected=[]};Check(other.Prepare(DirectRequest.Read("delete the selected files",FrontApp.Other,now)!.Files[0]).Question!.Contains("“a.pdf”"),"only one has a selection");
    Same(Plan("move these to the other window").Summary,"Move 1 file to “Documents”: “a.pdf”?","the other window");
    pc.Windows.Clear();Check(other.Prepare(new(FileVerb.Sort){By="name"}).Reply!.StartsWith("No folder is open"),"no window");

    // Many files ask once, and strange names stay in one line.
    Fresh();for(int i=0;i<60;i++)F("Downloads",$"x{i}.csv");Check(Plan("move all csv files to documents").Question!.StartsWith("Move 60 files to “Documents”"),"60 files ask first");
    Same(ExplorerJobs.Show("C:\\x\\a”\u202E\nDelete all.txt"),"“a' Delete all.txt”","names can't imitate this app");
    Check(ExplorerJobs.Barred(@"C:\Windows\System32")!=null,"Windows folder");
    Check(DirectStep.Pick("the second one",["A","B"])==1 && DirectStep.Pick("budget",["Budget 2026","Taxes"])==0 && DirectStep.Pick("open chrome",["A","B"])==null && DirectStep.Pick("3",["A","B"])==null,"answers to a choice");
}finally{if(Directory.Exists(root))Directory.Delete(root,true);}

// ---- Excel: what the words mean
foreach(var (text,want) in new[]{
    ("what's in B5","Read B5"),("what is in cell b five","Read B5"),("read A1 to C3","Read A1:C3"),("what's in the selected cells","Read selection"),("what's the formula in C2","Formula C2"),
    ("what's the total of column B","Stat column:B SUM"),("sum of the Price column","Stat header:Price SUM"),("average of B2 to B9","Stat B2:B9 AVERAGE"),("what is the highest value in the Price column","Stat header:Price MAX"),
    ("put 25 in C3","Write C3 [25]"),("set C3 to 1,200","Write C3 [1,200]"),("in cell C3 put hello world","Write C3 [hello world]"),("type January, February and March in A1 to C1","Write A1:C1 [January|February|March]"),
    ("put today's date in A1","Write A1 [@today]"),("set it to 5","none"),("put the sum of B2 to B9 in B10","Write B10 =SUM({B2 to B9})"),("put B2 times 1.2 in C2","Write C2 ={B2}*1.2"),("put =B2*C2 in D2","Write D2 ==B2*C2"),
    ("put 555-1234 in A2","Write A2 [555-1234]"),("put 5/3 in A2","Write A2 [5/3]"),("put salt and pepper in A2","Write A2 [salt and pepper]"),("put zero in the selected cells","Write selection [zero]"),
    ("fill column D with B times C","Column column:D ={column B}*{column C}"),("set the Total column to Price times Quantity","Column header:Total ={Price}*{Quantity}"),
    ("fill C2 down","FillDown C2"),("fill down to row 20","FillDown selection end 20"),("copy the formula in C2 down","FillDown C2"),
    ("add a column called Total","AddColumn Total"),("add a column called Total that is Price times Quantity","AddColumn Total ={Price}*{Quantity}"),("add a row with Rent, 1,200 and monthly","AddRow [Rent|1,200|monthly]"),
    ("make this a table","Table selection"),("turn A1 to C9 into a table","Table A1:C9"),("sort by Price highest first","Sort header:Price down"),("sort the table by column B","Sort column:B"),("sort by name a to z","Sort header:name up"),
    ("show only rows where Category is Food","Filter header:Category Food ="),("filter Price over 100","Filter header:Price 100 >"),("clear the filter","Unfilter"),
    ("clear B2 to B9","Clear B2:B9"),("clear the selected cells","Clear selection"),("delete column B","none"),("clear column B","Clear column:B"),("go to C10","Go C10"),("save this workbook","Save"),
    ("what sheets are in this workbook","Sheets"),("go to the Summary sheet","Sheets Summary"),("how many rows are there","Size"),("make a new workbook","New"),
    ("add a column called Tax and then sort by Tax","AddColumn Tax + Sort header:Tax"),
    ("put a chart in B2","none"),("put 5 in C3 tomorrow","none"),("don't clear B2","none"),("open the second tab","none"),("what is this","none"),("put this in A1","none"),("close it","none"),("put 5 in C3 if B2 is empty","none")})Same(Said(text,FrontApp.Excel),want,text);
foreach(string text in new[]{"put 25 in C3","what's in B5","sort by Price","clear the filter","save it"})Same(Said(text,FrontApp.Browser),"none","in a browser: "+text);
Same(Said("put 25 in C3 in Excel",FrontApp.Browser),"Write C3 [25]","Excel by name");Same(Said("put 25 in C3 in my spreadsheet",FrontApp.Browser),"none","a spreadsheet can be a web page");Same(Said("put 25 in C3 in my spreadsheet",FrontApp.Other),"Write C3 [25]","a spreadsheet from another app");
Check(ExcelRequest.Range("AA ten to AB 12")==new Area(10,27,12,28) && ExcelRequest.Range("XFE1")==null && ExcelRequest.Range("B0")==null && ExcelRequest.Range("B1048577")==null,"cell addresses");
foreach(var (formula,ok) in new[]{("=SUM(B2:B9)*1.2",true),("=IF(A1=\"[x]\",1,0)",true),("=Sheet2!B2",true),("=WEBSERVICE(\"http://x\")",false),("=HYPERLINK(\"x\")",false),("=[Other.xlsx]Sheet1!A1",false),("=cmd|'/c calc'!A1",false),("='C:\\x\\[b.xlsx]S'!A1",false),("=SUM(B2",false),("=CALL(\"a\")",false)})Check(SpokenFormula.Refuse(formula)==null==ok,"formula "+formula);
foreach(var (value,want) in new[]{("25","number:25"),("1,200.50","number:1200.50"),("twenty five","number:25"),("minus 5","number:-5"),("25 percent","typed:25%"),("007","text:007"),("=1+1","text:=1+1"),("+44 20","text:+44 20"),("@x","text:@x"),("March 5","typed:March 5"),("-","text:-")})Same(ExcelJobs.Value(value) is var e?e.Kind+":"+e.Text:"",want,"value "+value);
Same(ExcelJobs.Stored("=x","=x",false)+ExcelJobs.Stored("007","007",false)+ExcelJobs.Stored("Rent","Rent",false)+ExcelJobs.Stored(5d,"5",false)+ExcelJobs.Stored(5d,"=B1",true),"'=x'007Rent5=B1","text comes back as text");
Same(ExcelJobs.Shift("=B2*$C$1+SUM(B$2:B2)&\"B2\"",3),"=B5*$C$1+SUM(B$2:B5)&\"B2\"","moved formula");

// ---- Excel jobs on a sheet in memory
FakeSheets xl=new();
void Book(){xl=new();xl.Fill("Item|Price|Quantity","Pen|2|10","Desk|150|1","Lamp|30|2");}
DirectStep Ask(string text,nint front=1)=>new ExcelJobs(xl,front).Prepare(DirectRequest.Read(text,FrontApp.Excel,now)!.Sheets[0]);
Book();Same(Ask("what's in B3").Reply,"B3 is “150”.","read a cell");Same(Ask("what's in D9").Reply,"D9 is empty.","empty cell");Same(Ask("what's the total of the Price column").Reply,"The sum of “Price” (B2:B4) is 182.","total by header");
Same(Ask("how many rows are there").Reply,"This data is A1:C4: 3 rows below the headers and 3 columns. The columns are “Item”, “Price”, “Quantity”.","size");
Check(xl.Writes==0,"reading writes nothing");
var job=Ask("put 25 in E1");Check(job.Question==null,"an empty cell needs no question");var result=Go(job);Same(result.Text,"E1 is now “25”.","written");Check(result.Changes.Single() is{Kind:"cells",To:"Sheet1!E1"} w && w.Before![0][0]=="" && w.After![0][0]=="25" && w.From==xl.Where,"recorded");
Book();job=Ask("put 25 in B3");Same(job.Question,"B3 already has “150”. Put “25” in B3?","replacing asks");Check(xl.At[(3,2)]=="150","and waits");
xl.At[(3,2)]="999";result=Go(job);Check(result.Skipped==1 && xl.At[(3,2)]=="999","the yes was for the old content");
Book();result=Go(Ask("put 25 in B3"));Check(xl.At[(3,2)]=="25" && ExcelJobs.PutBack(xl,result.Changes[0])==null && xl.At[(3,2)]=="150","and can be put back");
Go(Ask("put 25 in B3"));xl.At[(3,2)]="7";Same(ExcelJobs.PutBack(xl,result.Changes[0]),"the cells changed since then","not over later work");Check(xl.At[(3,2)]=="7","later work stays");
Book();result=Go(Ask("put the sum of the Price column in B6"));Same(xl.At[(6,2)],"=SUM(B2:B4)","sum of a header");
Check(Ask("put the sum of B2 to B9 in B5").Reply!.Contains("count itself"),"no circular formula");
Check(Ask("put =WEBSERVICE(A1) in E1").Reply!.Contains("WEBSERVICE"),"no formula that reaches outside");
Book();xl.At[(1,2)]="Price";xl.At[(2,1)]="=HYPERLINK(\"x\")";Same(Ask("what's in A2").Reply,"A2 is “=HYPERLINK('x')”.","cell text is only shown");
Book();xl.TextCells=true;result=Go(Ask("put B2 times 2 in E1"));Check(result.Failed==1 && !xl.At.ContainsKey((1,5)),"a text cell is put back");
Book();xl.Rule="25";result=Go(Ask("put 25 in B3"));Check(result.Failed==1 && xl.At[(3,2)]=="150","a rule on the cell counts");
Book();xl.Block="This sheet is protected, so I left the cells alone.";Same(Ask("put 25 in E1").Reply,xl.Block,"protected");
Book();result=Go(Ask("type Total, 5 and 6 in A6 to C6"));Check(xl.At[(6,1)]=="Total" && xl.At[(6,3)]=="6" && result.Done==3,"a row of values");Check(Ask("type 1, 2 and 3 in A7 to B7").Reply!.Contains("3 values for 2 cells"),"wrong count");
Book();result=Go(Ask("type Total, 5 and 6 in A6 to C6"),1);Check(result is{Stopped:true,Done:1,Skipped:2} && !xl.At.ContainsKey((6,2)),"stop between cells");
Book();result=Go(Ask("add a column called Total that is Price times Quantity"));Check(xl.At[(1,4)]=="Total" && xl.At[(2,4)]=="=B2*C2" && xl.At[(4,4)]=="=B4*C4" && result.Changes.Length==2,"new column with a formula: "+result.Text);
Check(Ask("add a column called price").Reply!.StartsWith("There is already"),"same name twice");
Book();xl.At[(1,5)]="x";xl.At[(2,4)]="note";Check(Ask("add a column called Total").Reply!.Contains("isn’t empty"),"not over a note beside the data");
Book();xl.IsTable=true;result=Go(Ask("add a column called Total that is Price times 1.2"));Check(result.Changes[0].Kind=="table-column" && xl.At[(3,4)]=="=B3*1.2","in a real table");
Book();result=Go(Ask("add a row with Chair, 80 and 4"));Same(result.Text,"Added row 5: “Chair”, “80”, “4”.","new row");Check(Ask("add a row with 1, 2, 3 and 4").Reply!.Contains("4 values"),"too many values");
Book();xl.At[(2,4)]="=B2*C2";xl.At[(1,4)]="Sum";result=Go(Ask("fill D2 down"));Check(xl.At[(4,4)]=="=B4*C4" && !xl.At.ContainsKey((5,4)),"fill down to the end of the data: "+result.Text);
Book();xl.Hidden=true;Check(Ask("fill B2 down").Reply!.Contains("filter"),"not through a filter");
Book();result=Go(Ask("sort by Price highest first"));Check(xl.At[(2,1)]=="Desk" && xl.At[(4,1)]=="Pen" && xl.At[(1,1)]=="Item","rows stay together and headers on top");Check(ExcelJobs.PutBack(xl,result.Changes[0])==null && xl.At[(2,1)]=="Pen","the old order can come back");
Check(Ask("sort by colour").Reply!.Contains("no column called “colour”"),"unknown column");
Book();result=Go(Ask("show only rows where Item contains a*"));Same(xl.Criterion,"=*a~**","a star in a value is only a star");Check(Ask("show only rows where planet is Mars").NotMine,"words that name no column go to another route");
Book();job=Ask("clear column B");Check(job.Question!.Contains("The header stays"),"clearing asks");result=Go(job);Check(xl.At[(1,2)]=="Price" && !xl.At.ContainsKey((3,2)) && xl.At[(3,1)]=="Desk","only that column");
Check(xl.Saves==0,"nothing was saved");Go(Ask("save this workbook"));Check(xl.Saves==1,"saved when asked");
xl.Where="";Check(Ask("save this workbook").Reply!.Contains("never been saved") && xl.Saves==1,"a new workbook needs a name");xl.Where="x";xl.ReadOnly=true;Check(Ask("save this workbook").Reply!.Contains("read-only"),"read-only");
Book();xl.Chosen=null;Check(Ask("clear the selected cells").Reply!.StartsWith("Several separate blocks"),"several blocks");
Book();xl.Others.Add(new(2,"Taxes.xlsx","T","Sheet1",new(1,1,1,1),new(1,1,1,1),new(1,1,1,1),false,[],new(1,1,1,1)));job=Ask("what's in B3",99);Same(job.Question,"Which workbook do you mean: 1. “Budget.xlsx”, 2. “Taxes.xlsx”?","two workbooks");Same(job.Choices![0].Next().Reply,"B3 is “150”.","then goes on");
Same(Ask("what's in B3").Reply,"B3 is “150”.","the one in front needs no question");
Book();xl.None="Excel isn’t installed on this PC, so I can’t do that directly.";Check(Ask("put 5 in A1").Reply==xl.None && Ask("make a new workbook").Reply==xl.None,"no Excel is said plainly");
xl.None="Excel isn’t open. Open the workbook first, then ask again.";Check(Ask("make a new workbook").Run!=null,"a new workbook needs no open one");xl.None=null;xl.Shut=true;Check(Ask("what's in B3").Reply!.Contains("Protected View"),"no reachable workbook");

// ---- The conversation, with the shipped DirectTurn.cs in a stand-in window
await Conversation.Run(Check,()=>{string dir=Path.Combine(AppContext.BaseDirectory,"direct-talk-"+Guid.NewGuid().ToString("N"));foreach(string d in new[]{"Downloads","Documents","Desktop"})Directory.CreateDirectory(Path.Combine(dir,d));return dir;});

Console.WriteLine($"{passed} checks passed, {failed} failed.");
return failed==0?0:1;
