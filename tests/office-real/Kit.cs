using DrewOrbit;

/// <summary>The three programs that the checks work with, and the few things that no sentence can do.</summary>
sealed class Kit
{
    internal required IWord Word;internal required ISlide Slides;internal required ISheets Sheets;internal required FakeExplorer Folders;
    internal required Func<string,bool> Has;internal required Action Small,Quit,Chart;internal required Action<int> HideRow;internal required Func<string,string> Version;
    internal static Kit StandIns(string root)
    {
        var word=new FakeWord();var show=new FakePowerPoint{Growing=true};var sheet=new FakeSheets();
        return new(){Word=word,Slides=show,Sheets=sheet,Folders=new(root),Has=_=>true,Small=()=>{},Quit=()=>{},Version=_=>"stand-in",
            Chart=()=>sheet.Drawn=[new("Chart 1","Prices",false)],HideRow=r=>sheet.Folded.Add(r)};
    }
    static dynamic App(string name)=>OfficeCom.Running(name+".Application")??throw new InvalidOperationException(name+" isn’t running.");
    static T Again<T>(Func<T> look){for(int i=0;;i++)try{return look();}catch(Exception)when(i<20){Thread.Sleep(250);}}
    internal static Kit Real(string root)=>new(){
        Word=new WordApp(),Slides=new SlideApp(),Sheets=new ExcelApp(),Folders=new(root),Has=name=>OfficeCom.Installed(name+".Application"),
        Version=name=>(string)App(name).Version+" "+(string)App(name).Build.ToString(),
        // Small windows, and no boxes that wait for an answer.
        Small=()=>{
            if(OfficeCom.Running("Word.Application")!=null)Again(()=>{dynamic app=App("Word");app.DisplayAlerts=0;app.ActiveWindow.WindowState=2;return 0;});
            if(OfficeCom.Running("Excel.Application")!=null)Again(()=>{dynamic app=App("Excel");app.DisplayAlerts=false;app.ActiveWindow.WindowState=-4140;return 0;});
            if(OfficeCom.Running("PowerPoint.Application")!=null)Again(()=>{dynamic app=App("PowerPoint");app.DisplayAlerts=1;app.ActiveWindow.WindowState=2;return 0;});
        },
        Chart=()=>Again(()=>{dynamic sheet=App("Excel").ActiveSheet;dynamic chart=sheet.Shapes.AddChart2(201,51).Chart;chart.SetSourceData(sheet.Range("A1:B3"));chart.HasTitle=true;chart.ChartTitle.Text="Prices";return 0;}),
        HideRow=r=>Again(()=>{App("Excel").ActiveSheet.Rows[r].Hidden=true;return 0;}),
        Quit=()=>{
            // One document in each is this test's own. With more than that, somebody opened one meanwhile, and the program stays open.
            End("Word","winword",app=>(int)app.Documents.Count,app=>{app.DisplayAlerts=0;app.Quit(0);});
            End("Excel","excel",app=>(int)app.Workbooks.Count,app=>{app.DisplayAlerts=false;app.ActiveWorkbook.Saved=true;app.Quit();});
            End("PowerPoint","powerpnt",app=>(int)app.Presentations.Count,app=>{app.ActivePresentation.Saved=-1;app.Quit();});
            GC.Collect();GC.WaitForPendingFinalizers();
        }};
    /// <summary>The programs that were told to close. Only these may be ended when they don't.</summary>
    internal static readonly List<string> Closing=[],Left=[];
    static void End(string name,string process,Func<dynamic,int> many,Action<dynamic> quit)
    {
        if(OfficeCom.Running(name+".Application") is not {} app)return;
        if(Again(()=>many(app))>1){Left.Add(name);return;}
        Closing.Add(process);quit(app);
    }
}
