using DrewOrbit;

/// <summary>Tables, charts and PDFs that go from a sheet into real Writer documents and Impress presentations. Only the sheet and the folders are stand-ins.</summary>
static class AcrossChecks
{
    const string Png="iVBORw0KGgoAAAANSUhEUgAAACgAAAAUCAIAAABwJOjsAAAAJElEQVR4nGNQSDgwIIhh1OJRi0ctHrV41OJRi0ctHrV45FgMALpP6C5orM3QAAAAAElFTkSuQmCC";
    static WriterApp writer=null!;static ImpressApp impress=null!;static FakeSheets sheet=null!;static FakeExplorer shell=null!;static JobChange[] changes=[];internal static ISheets? Cells=null;
    static void Close(){foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents()).ToArray()){((dynamic)one).setModified(false);((dynamic)one).close(true);}}
    static void Fresh(string root)
    {
        Close();writer=new();impress=new();changes=[];
        foreach(string d in new[]{"Desktop","Downloads"}){string at=Path.Combine(root,d);if(Directory.Exists(at))Directory.Delete(at,true);Directory.CreateDirectory(at);}
        sheet=new(){Drawing=Convert.FromBase64String(Png),Drawn=[new("Chart 1","Sales by month",false)]};sheet.Fill("Item|Price","Pen|2","Desk|150");shell=new(root);
    }
    /// <summary>Does every step of a sentence, and says yes to each question.</summary>
    static string Do(string text,FrontApp front,nint window=0)
    {
        var steps=AcrossRequest.Read(text,front,DateTime.Now)??throw new Exception("not read: "+text);
        var jobs=new AcrossJobs(shell,Cells??sheet,(app,at)=>app==FrontApp.Word?new WordJobs(writer,at):new SlideJobs(impress,at),front,window);
        var said=new List<string>();var all=new List<JobChange>();
        foreach(var one in steps){
            var step=jobs.Prepare(one);
            while(step.Question!=null){said.Add(step.Question);if(step.Yes is {} yes)step=yes();else step=step with{Question=null};}
            if(step.Run==null){said.Add(step.Reply??"nothing");break;}
            var (report,_)=step.Run(()=>{});all.AddRange(report.Changes);said.Add(report.Text);if(!report.Complete)break;
        }
        changes=all.ToArray();return string.Join(" | ",said);
    }
    static string Back(){string all="";foreach(var c in changes.Reverse().Where(c=>c.Undo!=null))if(c.Undo!.Back is not {} back)all+="no way back: "+c.Undo.Why;else if(back() is {} why)all+=why;return all==""?"back":all;}
    static string Text(){var v=writer.Open()[0];return writer.Look(v).Text.Replace('\r','/').Replace('\a','|');}
    static DeckView Deck=>impress.Open()[0];
    static string Slides()=>string.Join(" / ",Deck.Slides.Select(s=>string.Join("+",impress.Look(Deck.Key,s.Id).Pieces.Select(p=>p.Text.Replace('\r',',')))));
    static dynamic Letter=>LibreOffice.Docs("com.sun.star.text.TextDocument",LibreOffice.Writer).First().Doc;
    static dynamic Show=>LibreOffice.Docs("com.sun.star.presentation.PresentationDocument",LibreOffice.Impress).First().Doc;
    static string[] Kinds(int slide){dynamic page=Show.getDrawPages().getByIndex(slide-1);return Enumerable.Range(0,(int)page.getCount()).Select(i=>(string)page.getByIndex(i).getShapeType()).ToArray();}

    internal static void Run(Action<bool,string> check,Action<string?,string,string> same,string root)
    {
        const string cells="Item|Price||Pen|2||Desk|150||";
        void Write(){writer.New();dynamic text=Letter.getText();text.setString("Dear all.");Letter.setModified(false);}
        void Slide(){impress.New();dynamic page=Show.getDrawPages().getByIndex(0);page.getByIndex(0).setString("Welcome");Show.setModified(false);}
        // A document
        Fresh(root);Write();string before=Text();string said=Do("put this Excel table in my Word document",FrontApp.Excel);same(Text(),before+cells+"/","table: "+said);check(said.StartsWith("The table from “Budget” with 3 rows and 2 columns is in"),"says so: "+said);
        same(Back(),"back","undo of the table");same(Text(),before,"as before the table");
        sheet.At[(2,1)]="Üb;\"er\", <b> 5 %\tx";Do("put this table in my Word document",FrontApp.Excel);check(Text().Contains("Üb;\"er\", <b> 5 % x|2"),"odd letters: "+Text());Back();same(Text(),before,"and back");
        said=Do("put this chart in my Word document",FrontApp.Excel);check((int)Letter.getGraphicObjects().getCount()==1,"a picture is there: "+said);
        if((int)Letter.getGraphicObjects().getCount()==1){dynamic g=Letter.getGraphicObjects().getByIndex(0);double wide=(int)g.getPropertyValue("Width"),high=(int)g.getPropertyValue("Height");check(Math.Abs(wide/high-2)<.05 && wide>500,$"its shape is kept: {wide}x{high}");same((string)g.getPropertyValue("Title")+(string)g.getPropertyValue("Description"),"Chart: Sales by month","words for people who can’t see it");}
        check(sheet.Pictures.All(p=>!File.Exists(p)),"no picture file stays");same(Back(),"back","undo of the picture");check((int)Letter.getGraphicObjects().getCount()==0 && Text()==before,"gone: "+Text());
        // The picture must be inside the document, not a link to a file that is gone.
        Do("put this chart in my Word document",FrontApp.Excel);string odt=Path.Combine(root,"kept.odt");Letter.storeToURL(new Uri(odt).AbsoluteUri,Array.Empty<object>());using(var zip=System.IO.Compression.ZipFile.OpenRead(odt))check(zip.Entries.Any(e=>e.FullName.StartsWith("Pictures/") && e.Length>0),"the picture is part of the document");
        Fresh(root);said=Do("put this table in my Word document",FrontApp.Excel);check(said.StartsWith("No document is open.") && Text().Contains(cells),"no document: asks, then makes one: "+said);
        Fresh(root);for(int r=4;r<=300;r++){sheet.At[(r,1)]="Row "+r;sheet.At[(r,2)]=""+r;}Write();var clock=System.Diagnostics.Stopwatch.StartNew();said=Do("put this table in my Word document",FrontApp.Excel);check(Text().Contains("Row 300|300||"),"300 rows: "+said);Console.WriteLine($"300 rows took {clock.ElapsedMilliseconds} ms");
        // Slides
        Fresh(root);Slide();string deck=Slides();var ids=Deck.Slides.Select(s=>s.Id).ToArray();said=Do("make a slide from this chart",FrontApp.Excel);check(Deck.Slides.Length==2 && Slides().EndsWith("/ Sales by month+"),"a slide: "+Slides()+" "+said);
        check(Kinds(2).Count(k=>k.EndsWith("GraphicObjectShape"))==1,"with a picture: "+string.Join(",",Kinds(2)));same(Back(),"back","undo of the slide");check(Slides()==deck && Deck.Slides.Select(s=>s.Id).SequenceEqual(ids),"as before: "+Slides());
        said=Do("make a slide called Prices from this table",FrontApp.Excel);check(Kinds(2).Count(k=>k.EndsWith("TableShape"))==1 && Slides().Contains("Prices"),"a table on a slide: "+said+Slides());
        if(Kinds(2).ToList().FindIndex(k=>k.EndsWith("TableShape")) is >=0 and var n){dynamic model=Show.getDrawPages().getByIndex(1).getByIndex(n).getPropertyValue("Model");same((string)model.getCellByPosition(0,2).getString()+"|"+(string)model.getCellByPosition(1,2).getString()+$" {(int)model.getRows().getCount()}x{(int)model.getColumns().getCount()}","Desk|150 3x2","its cells");}
        same(Back(),"back","undo of the table slide");same(Slides(),deck,"as before the table slide");
        said=Do("put this chart on slide 1",FrontApp.Excel);check(Kinds(1).Any(k=>k.EndsWith("GraphicObjectShape")) && Deck.Slides.Length==1,"on a slide that is there: "+said);same(Back(),"back","undo there");check(!Kinds(1).Any(k=>k.EndsWith("GraphicObjectShape")) && Slides()==deck,"gone again: "+Slides());
        Fresh(root);said=Do("put this chart in a new presentation",FrontApp.Excel);check(Deck.Slides.Any(s=>s.Title=="Sales by month"),"a new presentation: "+said+Slides());
        // PDF, and the whole of one sentence
        Fresh(root);Write();nint window=writer.Open()[0].Window;string pdf=Path.Combine(root,"Desktop","Trip.pdf");said=Do("save it as a PDF called Trip on my desktop and open the folder",FrontApp.Word,window);check(File.Exists(pdf) && File.ReadAllText(pdf).StartsWith("%PDF") && shell.Did.SequenceEqual(["open:Desktop"]),"a PDF: "+said);
        File.WriteAllText(pdf,"old");said=Do("save it as a PDF called Trip on my desktop",FrontApp.Word,window);check(said.Contains("Trip.pdf") && said.Contains("?") && File.ReadAllText(pdf).StartsWith("%PDF"),"asks first, then replaces: "+said);
        Fresh(root);Slide();said=Do("save it as a PDF called Show on my desktop",FrontApp.PowerPoint,Deck.Window);check(File.Exists(Path.Combine(root,"Desktop","Show.pdf")),"slides as a PDF: "+said);
        Fresh(root);Write();before=Text();said=Do("put this table in my Word document, save it as a PDF called All on my desktop and open the folder",FrontApp.Excel);check(Text().Contains(cells) && File.Exists(Path.Combine(root,"Desktop","All.pdf")) && shell.Did.Count==1,"three parts: "+said);same(Back(),"back","undo of the document part");same(Text(),before,"as before");
        Close();
    }
    /// <summary>The same with the sheet in real Calc, so nothing but the folders is a stand-in.</summary>
    internal static void FromCalc(Action<bool,string> check,Action<string?,string,string> same,string root,Action sheetful,Func<nint> calc)
    {
        const string cells="Item|Price|Shop||Pen|2.5|North||Desk|150|South||Lamp|30|North||";
        void New(){Fresh(root);sheetful();}
        try{
            Cells=new CalcApp();
            New();writer.New();dynamic text=Letter.getText();text.setString("Dear all.");string before=Text();
            string said=Do("put this table in my Word document",FrontApp.Excel,calc());check(Text().Contains(cells),"Calc to Writer: "+said+" "+Text());same(Back(),"back","undo of it");same(Text(),before,"as before");
            said=Do("put A1 to B2 in my Word document",FrontApp.Excel,calc());check(Text().Contains("Item|Price||Pen|2.5||"),"some cells: "+said);Back();
            said=Do("put this table in my Word document, save it as a PDF called All on my desktop and open the folder",FrontApp.Excel,calc());
            check(Text().Contains(cells) && File.Exists(Path.Combine(root,"Desktop","All.pdf")) && shell.Did.Contains("open:Desktop"),"one whole sentence from Calc: "+said);same(Back(),"back","undo of the document part");
            said=Do("put this chart in my Word document",FrontApp.Excel,calc());check((int)Letter.getGraphicObjects().getCount()==1 && said.Contains("Prices by item"),"a chart from Calc: "+said);Back();
            New();said=Do("make a slide from this chart",FrontApp.Excel,calc());check(said.Contains("Prices by item") && impress.Open().Length==1 && Slides().Contains("Prices by item"),"a slide from it: "+said);
            New();said=Do("make a slide called Costs from this table",FrontApp.Excel,calc());check(Slides().Contains("Costs"),"a slide from the table: "+said);
            New();said=Do("save this sheet as a PDF called Sheet on my desktop",FrontApp.Excel,calc());check(File.Exists(Path.Combine(root,"Desktop","Sheet.pdf")),"the sheet as a PDF: "+said);
        }finally{Cells=null;Close();}
    }
}
