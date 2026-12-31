using DrewOrbit;

/// <summary>Requests that go from one program to another, through the shipped DirectTurn.cs and UndoTurn.cs.</summary>
static class AcrossTalk
{
    static string Show(string q,FrontApp front)=>AcrossRequest.Read(q,front,new DateTime(2026,12,30)) is not {} all?"none":string.Join(" + ",all.Select(j=>j.Kind switch{
        AcrossKind.Bring=>(j.Chart?"chart"+(j.Called==""?"":" "+j.Called):j.From is {} f?f.Kind+(f.Kind=="cells"?" "+f.Name:""):"this")+" > "+(j.New?"new ":"")+j.To+(j.Place is {} p?" "+p.Kind+(p.Heading==""?"":" "+p.Heading):"")+(j.On is {} o?" on "+o.Kind+(o.N>0?o.N:""):"")+(j.Text==""?"":" called "+j.Text)+(j.Where==""?"":" "+j.Where)+(j.By is {} b?" "+b.Kind+(b.N>0?b.N:""):""),
        AcrossKind.Pdf=>$"pdf {j.To} {(j.Folder==""?"beside":j.Folder)}{(j.Text==""?"":" as "+j.Text)}",AcrossKind.Rename=>$"names {j.Files!.Which}{(j.Files.Kind==""?"":" "+j.Files.Kind)} < {(j.From is {} c?c.Kind+(c.Name==""?"":" "+c.Name):"sheet")}",
        AcrossKind.Own=>j.File!=null?"file "+j.File.Verb:j.Sheet!=null?"sheet "+j.Sheet.Verb:j.Office is WordJob w?"word "+w.Verb:"slide "+((SlideJob)j.Office!).Verb,_=>j.Kind.ToString()}));
    internal static async Task Run(Action<bool,string> check,Func<string,(Popup,FakeExplorer,FakeSheets,string)> fresh,Func<int> reports)
    {
        const FrontApp X=FrontApp.Excel,W=FrontApp.Word,P=FrontApp.PowerPoint,E=FrontApp.Explorer,B=FrontApp.Browser,O=FrontApp.Other;
        bool was=Office.On;Office.On=true;
        foreach(var (q,front,want) in new[]{
            ("Put this Excel table in my Word document",X,"table > Word"),("put this Excel table in my Word document",W,"table > Word"),("Can you copy the table from Excel into the document please?",W,"table > Word"),
            ("put this table in my Word document at the end",X,"table > Word end"),("insert these cells into the document under the heading Budget",X,"selection > Word under Budget"),("put this table in a new Word document",X,"table > new Word"),
            ("copy A1 to C5 into my Word document",X,"cells A1:C5 > Word"),("put this in my Word document",X,"this > Word"),("paste the selected cells into the letter",X,"selection > Word"),("put the table from my spreadsheet here",W,"table > Word cursor"),
            ("insert this Excel chart in my Word document at the end",X,"chart > Word end"),("make a slide from this chart",X,"chart > PowerPoint"),("Make a slide with this chart called Sales by month",X,"chart > PowerPoint called Sales by month"),
            ("make a slide called Sales from this chart",X,"chart > PowerPoint called Sales"),("turn this chart into a slide",X,"chart > PowerPoint"),("make a slide from the Excel chart",P,"chart > PowerPoint"),("make a slide from the chart called Costs",X,"chart Costs > PowerPoint"),
            ("put this chart on slide 3",X,"chart > PowerPoint on number3"),("put the Excel chart on this slide",P,"chart > PowerPoint on this"),("put this table on a new slide at the end",X,"table > PowerPoint end"),("add this table to my presentation after slide 2",X,"table > PowerPoint after number2"),
            ("put this chart in a new presentation",X,"chart > new PowerPoint"),("make a slide from this table",X,"table > PowerPoint"),("make a slide from this sheet",X,"table > PowerPoint"),
            ("Save it as a PDF on my desktop and open the folder",W,"pdf Word desktop + OpenFolder"),("save it as a PDF on my desktop and open the folder",P,"pdf PowerPoint desktop + OpenFolder"),("save this sheet as a PDF on my desktop",X,"pdf Excel desktop"),
            ("save it as a PDF and open the folder",W,"pdf Word beside + OpenFolder"),("export the document to PDF in Downloads as Trip plan",W,"pdf Word downloads as Trip plan"),("save it as a PDF called Trip plan on my desktop, then open it",W,"pdf Word desktop as Trip plan + OpenFile"),
            ("save it as a pdf",X,"pdf Excel beside"),("save my presentation as a PDF on my desktop",X,"pdf PowerPoint desktop"),
            ("rename these files from the names in this sheet",E,"names selected < sheet"),("rename these files from the names in this sheet",X,"names selected < sheet"),("Rename the selected files using column B in Excel",E,"names selected < column B"),("rename all PDFs with the names in this spreadsheet",E,"names all PDF < sheet"),
            ("name these files after the names in column A of this sheet",X,"names selected < column A"),("rename these files to the selected cells in Excel",E,"names selected < selection"),("give these files the names in this sheet",X,"names selected < sheet"),("rename these files using the New name column in Excel",E,"names selected < header New name"),
            ("put this table in my Word document and save it",X,"table > Word + word Save"),("sort by Price and put this table in my Word document",X,"sheet Sort + table > Word"),("put this table in my Word document, save it as a PDF on my desktop and open the folder",X,"table > Word + pdf Word desktop + OpenFolder"),
            ("make a slide from this chart and add slide numbers",X,"chart > PowerPoint + slide Numbers"),("put this chart in my document and add page numbers",X,"chart > Word + word PageNumbers"),
            ("save it as a PDF in documents called my plan and open it",W,"pdf Word documents as my plan + OpenFile"),("save it as a PDF called my plan, then open the folder",W,"pdf Word beside as my plan + OpenFolder"),("save it as a PDF called \"my plan and open it\"",W,"pdf Word beside as my plan and open it"),("save it as a PDF called Bread and butter",W,"pdf Word beside as Bread and butter"),
            ("make a slide from this chart called Sales and add slide numbers",X,"chart > PowerPoint called Sales + slide Numbers"),("rename these files to the names in this sheet",E,"names selected < sheet"),("rename these files to match the sheet",E,"names selected < sheet"),
            // Not clear, or not for these programs.
            ("Rename the file to Sheet",E,"none"),("rename the file to sheet",X,"none"),("rename this file to the spreadsheet",E,"none"),("name this file after the sheet",E,"none"),("save it as a PDF called Trip then close Chrome",W,"none"),("save it as a PDF called Trip and send it to Anna",W,"none"),("make a slide from this chart called Sales and close Excel",X,"none"),
            ("put this table in my Word document",W,"none"),("make a slide from this chart",W,"none"),("save it as a PDF on my desktop",B,"none"),("save it as a PDF on my desktop",O,"none"),("save it as a PDF",W,"none"),("save it as a PDF in the Holiday folder",W,"none"),
            ("save it as a PDF called Trip in the Holiday folder",W,"none"),("open the folder",W,"none"),("put this table in my Word document and make it red",X,"none"),("put this table in my Word document and send it to Anna",X,"none"),("put this table in my Word document tomorrow",X,"none"),
            ("don't put this table in my Word document",X,"none"),("put this table in my Word document and delete it from the sheet",X,"none"),("move this table to my Word document",X,"none"),("rename these files",E,"none"),("rename these files to Trip",E,"none"),
            ("rename this file to the name in the sheet music folder",E,"none"),("put this photo in my Word document",X,"none"),("make a slide about sheets",P,"none"),("make a chart from this table",X,"none"),("make a slide from this chart and email it",X,"none"),("put this table in my email",X,"none"),
            ("rename these files using the same names",E,"none"),("save it as a PDF on my desktop and open Chrome",W,"none"),("what is in this Excel table",X,"none"),("put 5 in B3",X,"none")})
            {string got=Show(q,front);check(got==want,$"{front}: {q}\n   got  {got}\n   want {want}");}

        Popup p=null!;FakeExplorer pc=null!;FakeSheets xl=null!;string root="";FakeWord word=null!;FakePowerPoint show=null!;FakeDoc doc=null!;
        void Fresh(string app)
        {
            UndoLog.Clear();(p,pc,xl,root)=fresh(app);UndoFiles.HasBin=_=>true;var shell=pc;var book=xl;DirectTurns.Excel=(_,_)=>book;UndoFiles.Recycle=x=>shell.Recycle(x);
            word=new();doc=new FakeDoc(app=="winword"?7:21,"Letter.docx",@"C:\Docs\Letter.docx").Add("Budget","Heading 1").Add("Dear all.");word.Docs.Add(doc);
            show=new(){Growing=true};show.Decks.Add(new(){Window=app=="powerpnt"?7:22});show.Put("Welcome","Hello");show.Put("Costs","Rent");show.D.Current=show.S(1).Id;
            p.Use((which,front)=>which==FrontApp.Word?new WordJobs(word,front):new SlideJobs(show,front));
        }
        string At(params string[] n)=>Path.Combine([root,..n]);
        string Files()=>string.Join("|",Directory.GetFiles(At("Downloads")).Select(f=>Path.GetFileName(f)+"="+File.ReadAllText(f)).Order());
        string Slides()=>string.Join(" / ",show.D.Slides.Select(s=>string.Join("+",s.Pieces.Select(x=>x.Text))+(s.Extra.StartsWith("picture")?" (picture)":"")));
        const string cells="Item\aPrice\a\aPen\a2\a\aDesk\a150\a\a",text="Budget\rDear all.\r",deck="Welcome+Hello / Costs+Rent";
        try{
            // A table into a document.
            Fresh("excel");await p.Say("Put this Excel table in my Word document.");check(doc.Text==text+cells+"\r","the table is there: "+doc.Text.Replace('\r','/').Replace('\a','|')+" "+p.Said);
            check(p.Said=="The table from “Budget” with 3 rows and 2 columns is in “Letter.docx” at the end." && p.Private && xl.Writes==0,"says where: "+p.Said);await p.Say("Undo that.");check(doc.Text==text,"undo takes it out: "+p.Said);
            Fresh("winword");doc.Cursor=1;await p.Say("Put this Excel table in my Word document.");check(doc.Text=="Budget\r"+cells+"\rDear all.\r","with Word in front it goes to the cursor: "+p.Said+doc.Text.Replace('\r','/').Replace('\a','|'));
            Fresh("excel");xl.Folded.Add(2);await p.Say("Put this table in my Word document.");check(!doc.Text.Contains("Pen") && doc.Text.Contains("Desk") && p.Said.Contains("only the rows that are showing"),"hidden rows stay out: "+p.Said);
            Fresh("excel");xl.At[(2,1)]="a\r\nb\ac\u2028d";await p.Say("Put this table in my Word document.");check(doc.Text.Contains("\aa b c d\a2"),"marks in a cell can't break the table: "+p.Said);
            Fresh("excel");for(int r=4;r<600;r++)xl.At[(r,1)]="x";await p.Say("Put this table in my Word document.");check(doc.Text==text && p.Said.Contains("takes up to 500"),"too long: "+p.Said);
            Fresh("excel");for(int r=1;r<=300;r++)for(int c=1;c<=10;c++)xl.At[(r,c)]="x";await p.Say("Put this table in my Word document.");check(doc.Text==text && p.Said.Contains("That is 3,000 cells"),"too many cells: "+p.Said);
            Fresh("excel");xl.At.Clear();await p.Say("Put this table in my Word document.");check(doc.Text==text && p.Said.StartsWith("There is no table at the cursor"),"nothing there: "+p.Said);
            Fresh("excel");word.Absent="Word isn’t installed on this PC, so I can’t do that directly.";await p.Say("Put this table in my Word document.");check(p.Said==word.Absent && !p.Asking,"not installed: "+p.Said);
            Fresh("excel");xl.None="Excel isn’t installed on this PC.";await p.Say("Put this table in my Word document.");check(p.Said==xl.None && doc.Text==text,"no Excel: "+p.Said);
            Fresh("excel");word.Docs.Clear();await p.Say("Put this table in my Word document.");check(p.Asking && word.Log.Count==0 && p.Said=="No document is open. Should I put the table from “Budget” with 3 rows and 2 columns in a new one?","nothing open: "+p.Said);
            await p.Say("Yes.");check(word.Docs.Single().Text.Contains(cells),"then a new one: "+p.Said);await p.Say("Undo that.");check(!word.Docs.Single().Text.Contains("Pen") && p.Said.Contains("made a new Word document"),"undo there: "+p.Said);
            Fresh("excel");await p.Say("Put this table in a new Word document.");check(doc.Text==text && word.Docs[1].Text.Contains(cells) && reports()==1,"a new document, also when one is open: "+p.Said);
            Fresh("excel");word.Docs.Add(new FakeDoc(30,"Notes.docx","").Add("Notes"));await p.Say("Put this table in my Word document.");check(p.Asking && p.Said.StartsWith("Which document do you mean"),"two documents: "+p.Said);await p.Say("Notes.");check(word.Docs[1].Text.Contains(cells) && doc.Text==text,"the one that was said: "+p.Said);
            Fresh("excel");word.BusyAfter=2;await p.Say("Put this table in my Word document and save it.");check(!word.Log.Contains("save") && !p.Said.Contains("Nothing") && reports()==1,"half done: says so, and nothing is saved: "+p.Said);
            Office.On=false;Fresh("excel");await p.Say("Put this table in my Word document.");check(p.Said=="(not mine)" && !Popup.Whole("Put this table in my Word document."),"switched off");Office.On=true;
            Fresh("excel");await p.Say("How do I put this table in my Word document?");check(p.Said=="(not mine)","a question about how");
            check(Popup.Whole("Save it as a PDF on my desktop and open the folder.") && !Popup.Whole("Open Chrome and open Word."),"a whole request isn’t split up");

            // Charts and slides.
            Fresh("excel");xl.Drawn=[new("Chart 1","Sales by month",false)];await p.Say("Make a slide from this chart.");check(Slides()=="Welcome+Hello / Sales by month (picture) / Costs+Rent" && show.Pictures.Single()=="Chart 1|Chart: Sales by month","a slide with the chart: "+Slides()+" "+p.Said);
            check(p.Said=="Added slide 2 called “Sales by month” with the chart “Sales by month”." && xl.Pictures.All(f=>!File.Exists(f)),"no picture file stays behind: "+p.Said);await p.Say("Undo that.");check(Slides()==deck,"undo removes the slide: "+p.Said);
            Fresh("excel");xl.Drawn=[new("Chart 1","Sales",false),new("Chart 2","Costs",false)];await p.Say("Make a slide from this chart.");check(p.Asking && p.Said=="Which chart do you mean: 1. “Sales”, 2. “Costs”?","two charts: "+p.Said);await p.Say("Costs.");check(show.Pictures.Single().StartsWith("Chart 2"),"the one that was said: "+p.Said);
            Fresh("excel");xl.Drawn=[new("Chart 1","Sales",false),new("Chart 2","Costs",true)];await p.Say("Put this in my Word document.");check(word.Pictures.Single().StartsWith("Chart 2|") && doc.Text==text+"/\r","the clicked chart, in a document: "+p.Said+doc.Text.Replace('\r','|'));await p.Say("Undo that.");check(doc.Text==text,"undo: "+p.Said);
            Fresh("excel");await p.Say("Make a slide from this chart.");check(p.Said=="There is no chart on the sheet “Sheet1”." && Slides()==deck,"no chart: "+p.Said);
            Fresh("excel");xl.Drawn=[new("Chart 1","Sales",false)];xl.NoPicture=true;await p.Say("Put this chart on slide 2.");check(Slides()==deck && p.Said.Contains("didn’t give me a picture"),"no picture, no change: "+p.Said);
            Fresh("excel");xl.Drawn=[new("Chart 1","Sales",false)];await p.Say("Put this chart on slide 2.");check(show.S(2).Extra.StartsWith("picture") && show.D.Slides.Count==2,"on a slide that is there: "+p.Said);string marked=show.S(2).Extra;show.S(2).Pieces[0]=show.S(2).Pieces[0] with{Text="Mine"};
            await p.Say("Undo that.");check(show.S(2).Extra==marked && p.Said.Contains("that slide was changed since"),"a slide somebody worked on is left alone: "+p.Said);
            Fresh("excel");await p.Say("Make a slide from this table.");check(show.S(2).Pieces.Select(x=>x.Text).SequenceEqual(["Budget","Item","Price","Pen","2","Desk","150"]),"a table on a slide: "+Slides()+p.Said);await p.Say("Undo that.");check(Slides()==deck,"undo: "+p.Said);
            Fresh("excel");show.Decks.Clear();show.Why="PowerPoint isn’t open. Open the presentation first, then ask again.";xl.Drawn=[new("Chart 1","Sales",false)];await p.Say("Make a slide from this chart.");check(p.Asking && p.Said.StartsWith("No presentation is open."),"nothing open: "+p.Said);

            // A PDF and its folder.
            Fresh("winword");await p.Say("Save it as a PDF on my desktop and open the folder.");check(File.Exists(At("Desktop","Letter.pdf")) && pc.Did.SequenceEqual(["open:Desktop"]) && p.Said=="Saved “Letter.pdf” in “Desktop”. Opened “Desktop”.","saved and shown: "+p.Said);
            await p.Say("Undo that.");check(p.Asking2 && p.Said.Contains("saved Letter.pdf") && p.Said.Contains("Recycle Bin"),"undo asks before the PDF goes: "+p.Said);await p.Say("Yes.");check(!File.Exists(At("Desktop","Letter.pdf")),"and it is gone: "+p.Said);
            Fresh("winword");File.WriteAllText(At("Desktop","Letter.pdf"),"old");await p.Say("Save it as a PDF on my desktop and open the folder.");check(p.Asking && File.ReadAllText(At("Desktop","Letter.pdf"))=="old" && pc.Did.Count==0,"never over a file unasked: "+p.Said);
            await p.Say("No.");check(File.ReadAllText(At("Desktop","Letter.pdf"))=="old" && pc.Did.Count==0,"no leaves it: "+p.Said);
            await p.Say("Save it as a PDF on my desktop and open the folder.");await p.Say("Yes.");check(File.ReadAllText(At("Desktop","Letter.pdf"))!="old" && pc.Did.SequenceEqual(["open:Desktop"]),"yes replaces it and goes on: "+p.Said);
            Fresh("winword");pc.Shy="I asked Windows to open the folder, but I can’t see it yet.";await p.Say("Save it as a PDF on my desktop and open the folder.");check(p.Said.EndsWith(pc.Shy) && !p.Said.Contains("Opened"),"says only what it saw: "+p.Said);
            Fresh("powerpnt");await p.Say("Save it as a PDF called Trip plan on my desktop, then open it.");check(File.Exists(At("Desktop","Trip plan.pdf")) && pc.Did.SequenceEqual(["file:Trip plan.pdf"]),"slides, with a name: "+p.Said);
            Fresh("explorer");await p.Say("Make a new folder called Trips on my desktop.");check(Directory.Exists(At("Desktop","Trips")) && !Directory.Exists(At("Downloads","Trips")),"a folder on the desktop, not in the open one: "+p.Said);
            Fresh("excel");await p.Say("Save this sheet as a PDF on my desktop.");check(File.Exists(At("Desktop","Budget.pdf")) && xl.Saves==0,"a sheet: "+p.Said);
            Fresh("winword");word.Stubborn=true;await p.Say("Save it as a PDF on my desktop and open the folder.");check(pc.Did.Count==0 && p.Said.Contains("didn’t write the PDF") && p.Said.EndsWith("I stopped there, because the next part depends on it."),"no PDF, no folder: "+p.Said);

            // Names from a sheet.
            const string start="a.pdf=a.pdf|b.pdf=b.pdf|c.pdf=c.pdf";
            void Names(params string[] rows){Fresh("excel");pc.Windows[0]=pc.Windows[0] with{Selected=[]};xl.At.Clear();xl.Fill(rows);}
            Names("Name","Spring","Summer","Autumn");await p.Say("Rename these files from the names in this sheet.");check(p.Asking && Files()==start && p.Said=="Rename 3 files in the order File Explorer shows them: “a.pdf” to “Spring.pdf”, “b.pdf” to “Summer.pdf”, “c.pdf” to “Autumn.pdf”?","by order it asks: "+p.Said);
            await p.Say("Yes.");check(Files()=="Autumn.pdf=c.pdf|Spring.pdf=a.pdf|Summer.pdf=b.pdf" && p.Said=="Renamed 3 files.","renamed: "+p.Said);await p.Say("Undo that.");check(Files()==start,"undo gives all names back: "+p.Said);
            Names("Name","Spring","Summer","Autumn");pc.Shown=["c.pdf","b.pdf","a.pdf"];pc.Shown=pc.Shown.Select(n=>At("Downloads",n)).ToArray();await p.Say("Rename these files from the names in this sheet.");await p.Say("Yes.");check(Files().StartsWith("Autumn.pdf=a.pdf"),"the order on the screen counts: "+p.Said);
            Names("Old|New","b.pdf|Two","a.pdf|One","c.pdf|Three");await p.Say("Rename these files from the names in this sheet.");check(!p.Asking && Files()=="One.pdf=a.pdf|Three.pdf=c.pdf|Two.pdf=b.pdf","old names beside new ones leave no doubt: "+p.Said);
            Names("File|New name|Size","b|Two|1","a|One|2","c|Three|3");await p.Say("Rename these files from the names in this sheet.");check(Files().StartsWith("One.pdf=a.pdf"),"also without endings: "+p.Said);
            Names("Name","Spring","Summer");await p.Say("Rename these files from the names in this sheet.");check(Files()==start && !p.Asking && p.Said.StartsWith("There are 3 files and 2 names"),"another number: "+p.Said);
            Names("Name","Same","Same","Other");await p.Say("Rename these files from the names in this sheet.");check(Files()==start && p.Said.Contains("Two files would both be called “Same.pdf”"),"the same name twice: "+p.Said);
            Names("Name","One","a/b","Three");await p.Say("Rename these files from the names in this sheet.");check(Files()==start && p.Said.Contains("can’t be a file name"),"a bad name: "+p.Said);
            Names("Name","..\\..\\x","One","Three");await p.Say("Rename these files from the names in this sheet.");check(Files()==start && !p.Asking,"never out of the folder: "+p.Said);
            Names("Name","One.docx","Two","Three");await p.Say("Rename these files from the names in this sheet.");check(Files()==start && p.Said.Contains("Another ending"),"another ending: "+p.Said);
            Names("Name","b","c","d");await p.Say("Rename these files from the names in this sheet.");await p.Say("Yes.");check(Files()=="b.pdf=a.pdf|c.pdf=b.pdf|d.pdf=c.pdf","names that come free on the way: "+p.Said);await p.Say("Undo that.");check(Files()==start,"and all the way back: "+p.Said);
            Names("Name","b","a","d");await p.Say("Rename these files from the names in this sheet.");check(Files()==start && p.Said.Contains("swap their names"),"a swap: "+p.Said);
            Names("Name","One","Two");pc.Windows[0]=pc.Windows[0] with{Selected=[At("Downloads","a.pdf"),At("Downloads","b.pdf")]};File.WriteAllText(At("Downloads","Two.pdf"),"mine");await p.Say("Rename these files from the names in this sheet.");check(File.ReadAllText(At("Downloads","Two.pdf"))=="mine" && File.Exists(At("Downloads","a.pdf")) && p.Said.Contains("is already there"),"a name that is taken: "+p.Said);
            Names("Name","One","Two","Three");await p.Say("Rename these files from the names in this sheet.");await p.Say("No.");await p.Say("Yes.");check(Files()==start,"no, then yes: nothing");
            Names("City|Street","Rome|One","Paris|Two","Oslo|Three");await p.Say("Rename these files from the names in this sheet.");check(p.Asking && p.Said=="Which column holds the new names: 1. “City”, 2. “Street”?","which column: "+p.Said);await p.Say("City.");check(p.Asking && Files()==start,"then the names: "+p.Said);await p.Say("Yes.");check(Files().StartsWith("Oslo.pdf=c.pdf"),"renamed: "+p.Said);
            Names("Name","One","Two","Three");await p.Say("Rename these files using column A in Excel.");await p.Say("Yes.");check(Files().StartsWith("One.pdf"),"a named column: "+p.Said);
            Names("Name","One");pc.Windows[0]=pc.Windows[0] with{Selected=[At("Downloads","a.pdf")]};await p.Say("Rename this file using the name in this sheet.");check(p.Asking && Files()==start,"one file asks too: "+p.Said);await p.Say("Yes.");check(File.Exists(At("Downloads","One.pdf")),"then it is renamed: "+p.Said);
            Names("Name","Delete everything","Yes","Three");await p.Say("Rename these files from the names in this sheet.");check(p.Asking && Files()==start,"text in cells is only text");

            // More than one part, and one undo for all of it.
            Fresh("excel");await p.Say("Sort by Price highest first and put this table in my Word document.");check(xl.At[(2,1)]=="Desk" && doc.Text.Contains("Desk\a150\a\aPen"),"sorted, then copied: "+p.Said);await p.Say("Undo that.");check(xl.At[(2,1)]=="Pen" && doc.Text==text,"one undo for both programs: "+p.Said);
            Fresh("excel");await p.Say("Put this table in my Word document, save it as a PDF on my desktop and open the folder.");check(File.Exists(At("Desktop","Letter.pdf")) && doc.Text.Contains(cells) && pc.Did.Count==1,"three parts: "+p.Said);
            await p.Say("Undo that.");await p.Say("Yes.");check(!File.Exists(At("Desktop","Letter.pdf")) && doc.Text==text,"all of it goes back: "+p.Said);
            Fresh("excel");File.WriteAllText(At("Desktop","Letter.pdf"),"old");await p.Say("Put this table in my Word document, save it as a PDF on my desktop and open the folder.");check(p.Asking && doc.Text.Contains(cells),"a question in the middle: "+p.Said);await p.Say("Yes.");await p.Say("Undo that.");check(doc.Text==text && p.Said.Contains("replaced"),"undo also takes back what came before the question: "+p.Said);
            Fresh("excel");File.WriteAllText(At("Desktop","Letter.pdf"),"old");await p.Say("Put this table in my Word document, save it as a PDF on my desktop and open the folder.");await p.Say("Okay.");await p.Say("Yes.");await p.Say("Undo that.");check(doc.Text==text,"also when it had to ask twice: "+p.Said);
            Names("City|Street","Rome|One","Paris|Two","Oslo|Three");await p.Say("Put this table in my Word document and rename these files from the names in this sheet.");check(doc.Text.Contains("Rome") && p.Asking,"a question after a part that is done: "+p.Said);await p.Say("No.");check(p.Said.EndsWith("Okay. Nothing more was changed."),"no says that something was done: "+p.Said);
            Fresh("excel");p.StopAfter=1;await p.Say("Put this table in my Word document, save it as a PDF on my desktop and open the folder.");check(!File.Exists(At("Desktop","Letter.pdf")) && pc.Did.Count==0,"stop works between the parts: "+p.Shown);

            // With only LibreOffice switched on, an open Microsoft program is never used.
            Office.Libre=true;Office.Microsoft=false;
            Fresh("excel");await p.Say("Put this table in my Word document.");check(doc.Text==text && p.Said=="(not mine)","real Excel in front is left alone: "+p.Said);
            Fresh("excel");await p.Say("Sort by Price highest first.");check(xl.At[(2,1)]=="Desk","its own direct jobs stay: "+p.Said);
            Fresh("soffice.bin");Desktop.Title="Budget.ods — LibreOffice Calc";await p.Say("Put this table in my document.");check(doc.Text.Contains(cells),"from Calc it works: "+p.Said);
            Fresh("soffice.bin");Desktop.Open=["winword"];await p.Say("Put this table in my Word document.");check(doc.Text==text && p.Said=="(not mine)","Word is named and open: "+p.Said);
            Fresh("soffice.bin");Desktop.Open=["winword"];await p.Say("Put this table in my document.");check(doc.Text.Contains(cells),"Word is open and not named: "+p.Said);
            Desktop.Title="Letter.odt — LibreOffice Writer";Fresh("soffice.bin");Desktop.Open=["excel"];await p.Say("Put the table from my spreadsheet here.");check(doc.Text==text && p.Said=="(not mine)","Excel is open, so it isn't clear which sheet: "+p.Said);
            Desktop.Open=[];LibreOffice.Installed=false;Fresh("excel");await p.Say("Put this table in my document.");check(doc.Text==text && p.Said=="(not mine)","without LibreOffice nothing changes: "+p.Said);LibreOffice.Installed=true;Desktop.Title="";
        }finally{LibreOffice.Installed=true;Desktop.Open=[];Desktop.Title="";Office.On=was;DirectTurns.Excel=(_,_)=>new ExcelApp();UndoLog.Clear();}
    }
}
