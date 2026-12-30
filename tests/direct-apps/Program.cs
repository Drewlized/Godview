using DrewOrbit;

// Requests, plans and results for File Explorer. Files are real, in a temporary folder that is removed
// at the end. The folder windows, and the Recycle Bin are stand-ins, so this says nothing about Windows itself.
int failed=0,passed=0;
void Check(bool ok,string name){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+name);}}
void Same(string? got,string want,string name)=>Check(got==want,$"{name}\n   got  {got}\n   want {want}");
var now=new DateTime(2026,12,30,16,0,0);

if(args is ["--phrases",..]){
    // Lists which lines of other test files these readers would take.
    foreach(string line in args.Skip(1).SelectMany(File.ReadLines).SelectMany(l=>l.Split('\t').SelectMany(p=>p.Split("||"))).Select(l=>l.Trim().TrimEnd('.')).Where(l=>l.Contains(' ')).Distinct())
        foreach(var front in Enum.GetValues<FrontApp>())
            if(DirectRequest.Read(line,front,now) is {} r)Console.WriteLine($"{front}\t{line}\t{string.Join("+",r.Files.Select(f=>f.Verb.ToString()))}");
    return 0;
}
string Said(string text,FrontApp front=FrontApp.Explorer)
{
    if(DirectRequest.Read(text,front,now) is not {} r)return "none";
    return string.Join(" + ",r.Files.Select(f=>f.Verb+(f.Items is {} i?" "+Set(i):"")+(f.Names.Length>0?" ["+string.Join("|",f.Names)+"]":"")+(f.By!=""?" by "+f.By+(f.Down?" down":""):"")+(f.Dest!=""?" to "+f.Dest:"")+(f.Place!=""?" in "+f.Place:"")));
}
string Set(FileSet i)=>i.Which+(i.Name!=""?" "+i.Name:"")+(i.Kind!=""?" "+i.Kind:"")+(i.Terms.Length>0?" ~"+string.Join(",",i.Terms):"")+(i.Prefix!=""?" ^"+i.Prefix:"")+(i.From!=null?" from "+i.From?.ToString("yyyy-MM-dd"):"")+(i.To!=null?" to "+i.To?.ToString("yyyy-MM-dd"):"")+
    (i.Over!=null?" >"+i.Over:"")+(i.Under!=null?" <"+i.Under:"")+(i.Order!=""?$" {i.Order} {i.Take}":"")+(i.Exactly>0?" ="+i.Exactly:"")+(i.One?" one":"")+(i.Except!=null?" except("+Set(i.Except)+")":"")+(i.Place!=""?" @"+i.Place:"");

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
    ("select the newest files","none")})Same(Said(text),want,text);
foreach(string text in new[]{"sort by date","select everything","delete this","move these to Documents","delete these files","make a folder called X","select all PDFs","rename this file to X","show as list"})Same(Said(text,FrontApp.Browser) is var s && text.StartsWith("make")?"none":s,"none","in a browser: "+text);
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
Same(Said("sort by date in File Explorer",FrontApp.Browser),"Sort by date down","File Explorer by name");
Check(ExplorerRequest.BadName("a/b")!=null && ExplorerRequest.BadName("con")!=null && ExplorerRequest.BadName("..")!=null && ExplorerRequest.BadName("Taxes 2026")==null && ExplorerRequest.BadName("x\u202Etxt")!=null,"names that Windows can't use");

// ---- File jobs on real files
string root=Path.Combine(Path.GetTempPath(),"direct-apps-"+Guid.NewGuid().ToString("N"));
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
    Check(done.Changes.Length==2 && done.Changes[0]==new JobChange("move",Path.Combine(down,"a.pdf"),Path.Combine(docs,"a.pdf")),"moves are recorded");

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

// ---- The conversation, with the shipped DirectTurn.cs in a stand-in window
await Conversation.Run(Check,()=>{string dir=Path.Combine(Path.GetTempPath(),"direct-talk-"+Guid.NewGuid().ToString("N"));foreach(string d in new[]{"Downloads","Documents","Desktop"})Directory.CreateDirectory(Path.Combine(dir,d));return dir;});

Console.WriteLine($"{passed} checks passed, {failed} failed.");
return failed==0?0:1;
