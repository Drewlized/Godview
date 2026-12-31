using DrewOrbit;

/// <summary>The sentences. What a program answers is written down too, so that the stand-ins can be made to match it.</summary>
sealed class RealChecks(Kit kit,Action<bool,string> check,Action<string> say,string root)
{
    JobChange[] changes=[];
    static string Plain(string s)=>s.Replace('\r','/').Replace('\a','|').Replace('\v','^').Replace(WordText.Blank,'_');
    void Same(string? got,string want,string name)=>check(got==want,$"{name}\n   got  {got}\n   want {want}");
    static T Wait<T>(Func<T?> look,string what) where T:class
    {
        for(int i=0;i<60;i++){try{if(look() is {} found)return found;}catch(InvalidOperationException)when(i<59){}Thread.Sleep(250);}
        throw new InvalidOperationException("Never seen: "+what);
    }
    /// <summary>Plans and does each part of one sentence. Questions get a yes, and are part of the answer.</summary>
    string Do(string text,FrontApp front,nint window)
    {
        var request=DirectRequest.Read(text,front,DateTime.Now)??throw new Exception("not read: "+text);
        IOfficeJobs? across=request.Office is [AcrossJob,..]?new AcrossJobs(kit.Folders,kit.Sheets,Jobs,front,window):null;
        var said=new List<string>();var all=new List<JobChange>();
        IEnumerable<Func<DirectStep>> steps=request.Office.Length>0?request.Office.Select(o=>(Func<DirectStep>)(()=>(across??Jobs(front,window)).Prepare(o))):request.Sheets.Select(s=>(Func<DirectStep>)(()=>new ExcelJobs(kit.Sheets,window).Prepare(s)));
        foreach(var plan in steps){
            var step=plan();
            while(step.Question!=null){said.Add(step.Question);if(step.Yes is {} yes)step=yes();else step=step with{Question=null};}
            if(step.Run==null){said.Add(step.Reply??"nothing");break;}
            var (report,_)=step.Run(()=>{});all.AddRange(report.Changes);said.Add(report.Text);if(!report.Complete)break;
        }
        changes=all.ToArray();string told=string.Join(" | ",said);say("     “"+text+"” · "+told);return told;
    }
    IOfficeJobs Jobs(FrontApp app,nint window)=>app==FrontApp.Word?new WordJobs(kit.Word,window):new SlideJobs(kit.Slides,window);
    string Back(){string all="";foreach(var c in changes.Reverse()){string? why=c.Undo!=null?c.Undo.Back==null?"no way back: "+c.Undo.Why:c.Undo.Back():c.Kind is "cells" or "clear" or "sort"?ExcelJobs.PutBack(kit.Sheets,c):null;if(why!=null)all+=why+". ";}return changes.Length==0?"nothing to undo":all==""?"back":all;}

    nint letter,deck;
    WordView Letter=>Wait(()=>kit.Word.Open().FirstOrDefault(v=>v.Window==letter),"the document");
    DeckView Deck=>Wait(()=>kit.Slides.Open().FirstOrDefault(v=>v.Window==deck),"the presentation");
    string Text=>Plain(kit.Word.Look(Letter).Text);
    string Pages=>string.Join(" / ",Deck.Slides.Select(s=>string.Join("+",kit.Slides.Look(Deck.Key,s.Id).Pieces.Select(p=>Plain(p.Text)))));
    const string Start="My plan/The cat sat. Cats sleep./Budget/End/";
    void NewLetter()
    {
        string name=kit.Word.New();letter=Wait(()=>kit.Word.Open().FirstOrDefault(v=>v.Name==name),"the new document").Window;kit.Small();
        say("     a new document is “"+Plain(kit.Word.Look(Letter).Text)+"”");
        kit.Word.Insert(Letter,0,"My plan\rThe cat sat. Cats sleep.\rBudget\rEnd");
        var v=Letter;string text=kit.Word.Look(v).Text;int at=text.IndexOf("Budget",StringComparison.Ordinal);kit.Word.Style(v,at,at+7,-2);
    }
    void NewDeck()
    {
        string name=kit.Slides.New();deck=Wait(()=>kit.Slides.Open().FirstOrDefault(v=>v.Name==name),"the new presentation").Window;kit.Small();
        say($"     a new presentation has {Deck.Slides.Length} slides: {Pages} · layouts: "+(Deck.Slides.Length==0?"":string.Join(", ",kit.Slides.Layouts(Deck.Key,Deck.Slides[0].Id).Select(l=>l.Name+"["+string.Join(",",l.Kinds)+"]"))));
    }
    internal void Word()
    {
        const FrontApp W=FrontApp.Word;NewLetter();say("     Word "+kit.Version("Word"));Same(Text,Start,"Word: the text is read");
        void Undone(string what){Same(Back(),"back","Word: undo "+what);Same(Text,Start,"Word: as before "+what);}
        Do("replace every cat with dog",W,letter);Same(Text,"My plan/The dog sat. Cats sleep./Budget/End/","Word: replace");Undone("replace");
        var v=Letter;int cat=kit.Word.Look(v).Text.IndexOf("cat",StringComparison.Ordinal);var was=kit.Word.Letters(v,cat,cat+3);
        Do("make the word cat bold red",W,letter);var now=kit.Word.Letters(Letter,cat,cat+3);check(now is {Bold:true,Color:0xC00000},$"Word: bold and red: {now}, was {was}");Undone("the look");check(kit.Word.Letters(Letter,cat,cat+3)==was,"Word: the old look is back");
        Do("add a paragraph under Budget saying New here",W,letter);Same(Text,"My plan/The cat sat. Cats sleep./Budget/New here/End/","Word: under a heading");Undone("a paragraph");
        Do("add a bullet list at the end with eggs, milk and bread",W,letter);Same(Text,Start+"eggs/milk/bread/","Word: a list");Undone("a list");
        string told=Do("add a table with 2 rows and 3 columns at the end",W,letter);check(Text.Contains("||||||||"),"Word: a table: "+Text+" "+told);Undone("a table");
        Do("add a comment on “End” saying Nice",W,letter);check(kit.Word.Notes(Letter) is [{Text:"Nice"}],"Word: a comment");Undone("a comment");
        Do("add page numbers",W,letter);check(kit.Word.Numbered(Letter),"Word: page numbers");Same(Back(),"back","Word: undo page numbers");check(!kit.Word.Numbered(Letter),"Word: the numbers are gone");
        check(Do("save it",W,letter).Contains("never"),"Word: a new document is not saved anywhere by itself");
        Do("save it as a PDF called Letter on my desktop",W,letter);check(Pdf("Letter"),"Word: a PDF");
    }
    bool Pdf(string name)=>File.Exists(Path.Combine(root,"Desktop",name+".pdf")) && File.ReadAllText(Path.Combine(root,"Desktop",name+".pdf")).StartsWith("%PDF");
    internal void Slides()
    {
        const FrontApp P=FrontApp.PowerPoint;NewDeck();say("     PowerPoint "+kit.Version("PowerPoint"));string start=Pages;var ids=Deck.Slides.Select(s=>s.Id).ToArray();
        void Undone(string what,string want){Same(Back(),"back","PowerPoint: undo "+what);Same(Pages,want,"PowerPoint: as before "+what);}
        Do("add a slide called Goals with bullet points grow, hire and save",P,deck);check(Pages.Contains("Goals+grow/hire/save"),"PowerPoint: a slide with points: "+Pages);Undone("a slide",start);check(Deck.Slides.Select(s=>s.Id).SequenceEqual(ids),"PowerPoint: the same slides");
        Do("add a slide called Goals with bullet points grow, hire and save",P,deck);string goals=Pages;int n=Array.FindIndex(Deck.Slides,s=>s.Title=="Goals")+1;
        Do($"replace every hire with train",P,deck);check(Pages.Contains("grow/train/save"),"PowerPoint: replace: "+Pages);Undone("replace",goals);
        Do($"make the title on slide {n} bold and red",P,deck);var slide=Deck.Slides[n-1];string title=kit.Slides.Look(Deck.Key,slide.Id).Pieces.First(p=>p.Kind=="title").Key;var look=kit.Slides.Letters(Deck.Key,slide.Id,title,0,5);check(look is {Bold:true,Color:0xC00000},"PowerPoint: bold and red: "+look);Undone("the look",goals);
        Do("add slide numbers",P,deck);check(Deck.Slides.All(s=>kit.Slides.Numbered(Deck.Key,s.Id)!=false),"PowerPoint: slide numbers: "+string.Join(",",Deck.Slides.Select(s=>kit.Slides.Numbered(Deck.Key,s.Id))));Undone("slide numbers",goals);
        Do("save it as a PDF called Show on my desktop",P,deck);check(Pdf("Show"),"PowerPoint: a PDF");
    }
    SheetView Sheet=>Wait(()=>kit.Sheets.Open().FirstOrDefault(),"the workbook");
    internal void Excel()
    {
        const FrontApp X=FrontApp.Excel;kit.Sheets.New();var v=Sheet;kit.Small();say("     Excel "+kit.Version("Excel"));
        string[][] rows=[["Item","Price"],["Pen","2"],["Desk","150"]];
        for(int r=0;r<3;r++)for(int c=0;c<2;c++)kit.Sheets.Put(Sheet,new(r+1,c+1,r+1,c+1),new(r>0 && c==1?"number":"text",rows[r][c]));
        var area=new Area(1,1,3,2);string Cells()=>string.Join("/",kit.Sheets.Texts(Sheet,area).Select(r=>string.Join("|",r)));
        const string start="Item|Price/Pen|2/Desk|150";Same(Cells(),start,"Excel: the cells are read");
        kit.Sheets.Go(Sheet,new(2,1,2,1));say($"     headers: {string.Join(",",Sheet.Headers)} · table: {Sheet.Region}");
        Do("sort by Price highest first",X,v.Window);Same(Cells(),"Item|Price/Desk|150/Pen|2","Excel: sort");Same(Back(),"back","Excel: undo sort");Same(Cells(),start,"Excel: as before the sort");
        check(Do("what is the total of Price",X,v.Window).Contains("152"),"Excel: a total");
        check(kit.Sheets.Showing(Sheet,area).SequenceEqual([true,true,true]),"Excel: all rows are showing");
        kit.Chart();var charts=kit.Sheets.Charts(Sheet);check(charts is [{Title:"Prices"}],"Excel: the chart is found: "+string.Join(";",charts.ToList()));
        string png=Path.Combine(root,"chart.png");kit.Sheets.Picture(Sheet,charts[0],png);check(new FileInfo(png).Length>0,"Excel: a picture of the chart, "+new FileInfo(png).Length+" bytes, in a small window");
        Do("save this sheet as a PDF called Sheet on my desktop",X,v.Window);check(Pdf("Sheet"),"Excel: a PDF");
    }
    internal void Across()
    {
        const FrontApp X=FrontApp.Excel;nint sheet=Sheet.Window;string slides=Pages;
        void Undone(string what){Same(Back(),"back","Across: undo "+what);Same(Text,Start,"Across: the document is as before "+what);Same(Pages,slides,"Across: the slides are as before "+what);}
        const string cells="Item|Price||Pen|2||Desk|150||";
        Do("put this Excel table in my Word document",X,sheet);check(Text.Contains(cells),"Across: the table is in the document: "+Text);Undone("the table");
        Do("put this table in my Word document under the heading Budget",X,sheet);check(Text.Contains("Budget/"+cells),"Across: under a heading: "+Text);Undone("the table under a heading");
        Do("put this chart in my Word document",X,sheet);check(Text!=Start && Text.Length<=Start.Length+3,"Across: the chart is in the document: "+Text);Undone("the chart");
        Do("make a slide from this chart",X,sheet);check(Deck.Slides.Any(s=>s.Title=="Prices"),"Across: a slide with the chart: "+Pages);Undone("the slide");
        Do("make a slide called Prices from this table",X,sheet);check(Pages.Contains("Desk") && Pages.Contains("150"),"Across: a slide with the table: "+Pages);Undone("the table slide");
        kit.HideRow(2);var shown=kit.Sheets.Showing(Sheet,new(1,1,3,2));check(shown.SequenceEqual([true,false,true]),"Across: a hidden row is seen: "+string.Join(",",shown));
        string told=Do("put this table in my Word document, save it as a PDF called All on my desktop and open the folder",X,sheet);check(Text.Contains("Desk|150||") && !Text.Contains("Pen") && Pdf("All") && told.Contains("only the rows that are showing"),"Across: three parts, without the hidden row: "+Text);
        changes=changes.Where(c=>c.Undo!=null).ToArray();Undone("three parts");
    }
}
