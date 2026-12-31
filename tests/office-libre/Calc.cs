using DrewOrbit;

/// <summary>The sheet jobs in real LibreOffice Calc: the same words as in Excel, each with its undo.</summary>
static class CalcChecks
{
    static CalcApp calc=null!;static nint front;static JobChange[] changes=[];
    static dynamic Doc=>LibreOffice.Docs("com.sun.star.sheet.SpreadsheetDocument",LibreOffice.Calc).First().Doc;
    static dynamic Sheet=>Doc.getCurrentController().getActiveSheet();
    static SheetView View=>calc.Open().First(v=>v.Window==front);
    // A file with two windows is in the list twice, and the second time it is closed already.
    static void Close(){foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents()).ToArray())try{((dynamic)one).setModified(false);((dynamic)one).close(true);}catch(System.Runtime.InteropServices.COMException){}}
    static object At(int row,int col)=>(object)Sheet.getCellByPosition(col-1,row-1);
    static string Shown(int row,int col)=>(string)((dynamic)At(row,col)).getString();
    static string Inside(int row,int col)=>(string)((dynamic)At(row,col)).getFormula();
    static string All(){var v=View;return string.Join(" / ",calc.Formulas(v,v.Used).Select(r=>string.Join("|",r)));}
    static void Pick(string cells){var a=Area.Parse(cells)!.Value;Doc.getCurrentController().select(Sheet.getCellRangeByPosition(a.Col1-1,a.Row1-1,a.Col2-1,a.Row2-1));}
    static void Fresh()
    {
        Close();calc=new();calc.New();
        foreach(var (r,c,v) in new (int,int,object)[]{(1,1,"Item"),(1,2,"Price"),(1,3,"Shop"),(2,1,"Pen"),(2,2,2.5),(2,3,"North"),(3,1,"Desk"),(3,2,150.0),(3,3,"South"),(4,1,"Lamp"),(4,2,30.0),(4,3,"North")})
            if(v is double d)((dynamic)At(r,c)).setValue(d);else ((dynamic)At(r,c)).setString((string)v);
        Pick("A2");Doc.setModified(false);front=calc.Open()[0].Window;changes=[];
    }
    static string Do(string text)
    {
        var jobs=DirectRequest.Read(text,FrontApp.Excel,DateTime.Now)??throw new Exception("not read: "+text);
        if(jobs.Sheets.Length==0)throw new Exception("not for a sheet: "+text);
        var said=new List<string>();var all=new List<JobChange>();
        foreach(var job in jobs.Sheets){
            var step=new ExcelJobs(calc,front).Prepare(job);
            while(step.Question!=null){said.Add(step.Question);if(step.Yes is {} yes)step=yes();else step=step with{Question=null};}
            if(step.Run==null){said.Add(step.Reply??"nothing");break;}
            var (report,_)=step.Run(()=>{});all.AddRange(report.Changes);said.Add(report.Text);if(!report.Complete)break;
        }
        changes=all.ToArray();return string.Join(" | ",said);
    }
    static string Back(){foreach(var c in changes.Reverse())if(ExcelJobs.PutBack(calc,c) is {} why)return why;return changes.Length==0?"nothing to undo":"back";}

    internal static void Run(Action<bool,string> check,Action<string?,string,string> same,string root)
    {
        const string start="Item|Price|Shop / Pen|2.5|North / Desk|150|South / Lamp|30|North";
        void Undone(string what){same(Back(),"back","undo of "+what);same(All(),start,"as before "+what);}
        Fresh();var v=View;check(v is {HasHeaders:true,IsTable:false,Filtered:false,ReadOnly:false,Path:""} && v.Region==Area.Parse("A1:C4") && v.Used==Area.Parse("A1:C4") && v.Active==Area.Parse("A2") && v.Selection==Area.Parse("A2"),"what is open: "+v);
        same(string.Join(",",v.Headers),"Item,Price,Shop","the headers");same(All(),start,"all of it");
        Pick("B3:C4");v=View;check(v.Selection==Area.Parse("B3:C4") && v.Active.Count==1,"a block is selected: "+v.Selection+" cursor "+v.Active);Pick("A2");
        // Reading
        check(Do("what is in B3").Contains("150"),"read a cell");check(Do("what is the sum of Price").Contains("182.5"),"sum: "+Do("what is the sum of Price"));check(Do("what is the average of B2 to B4").Contains("60.83"),"average: "+Do("what is the average of B2 to B4"));
        check(Do("what is the highest value in Price").Contains("150"),"highest");check(Do("what sheets are there").Contains("1 sheet"),"the sheets: "+Do("what sheets are there"));
        // Writing
        string said=Do("put 25 in B3");same(Shown(3,2),"25","a number: "+said);check(said.Contains("already"),"asks before it replaces: "+said);Undone("a number");
        said=Do("put 007 in E1");same(Shown(1,5),"007","a leading zero stays: "+said);same(Back(),"back","undo of a code");same(All(),start,"as before a code");
        Do("put hello world in E2");same(Shown(2,5),"hello world","words");Back();
        Do("put 20% in E2");check(Inside(2,5)=="20%" || (double)((dynamic)At(2,5)).getValue()==.2,"percent: "+Inside(2,5));Back();
        Do("put today's date in E2");same(((double)((dynamic)At(2,5)).getValue()).ToString(),DateTime.Today.ToOADate().ToString(),"today");check(Shown(2,5).Contains('/') || Shown(2,5).Contains('.') || Shown(2,5).Contains('-'),"and it looks like a date: "+Shown(2,5));Back();
        // Text that looks like something else comes back as text.
        ((dynamic)At(6,1)).setString("007");((dynamic)At(6,2)).setString("=not a formula");((dynamic)At(6,3)).setFormula("=IF(B2>1;\"a;b\";0)");string odd=All();Do("clear A6 to C6");check(Shown(6,1)=="" && Shown(6,3)=="","cleared");same(Back(),"back","undo of a clear");same(All(),odd,"text, code and formula are the same again");
        check(calc.Spelled(calc.Formulas(View,Area.Parse("C6")!.Value)[0][0])=="=IF(B2>1,\"a;b\",0)","a formula is read with commas, words in it stay: "+calc.Formulas(View,Area.Parse("C6")!.Value)[0][0]);same(Shown(6,3),"a;b","and it still works");
        // Formulas
        Fresh();said=Do("put the sum of the Price column in B6");same(Shown(6,2),"182.5","a sum: "+said);check(Inside(6,2)=="=SUM(B2:B4)","as a formula: "+Inside(6,2));Back();same(All(),start,"and gone");
        said=Do("add a column called Tax with Price times 0.2");check(Shown(1,4)=="Tax" && Shown(2,4)=="0.5" && Shown(4,4)=="6" && Inside(4,4).Contains("B4"),"a column of formulas: "+said+" "+All());Undone("a column");
        ((dynamic)At(2,4)).setFormula("=B2*2");said=Do("fill D2 down");check(Shown(3,4)=="300" && Shown(4,4)=="60","fill down: "+said+" "+All());same(Back(),"back","undo of fill down");check(Shown(3,4)=="" && Shown(2,4)=="5","only what was filled is gone");
        Fresh();said=Do("add a row with Chair, 45, West");check(Shown(5,1)=="Chair" && (double)((dynamic)At(5,2)).getValue()==45,"a row: "+said+" "+All());Undone("a row");
        // Order and filter
        said=Do("sort by Price highest first");same(All(),"Item|Price|Shop / Desk|150|South / Lamp|30|North / Pen|2.5|North","sorted: "+said);Undone("a sort");
        said=Do("sort by Item");same(All(),"Item|Price|Shop / Desk|150|South / Lamp|30|North / Pen|2.5|North","sorted by words: "+said);Undone("a sort by words");
        said=Do("show only rows where Shop is North");check(said.Contains("Showing 2 of 3") && View.Filtered && calc.Showing(View,Area.Parse("A1:C4")!.Value).SequenceEqual([true,true,false,true]),"filter: "+said);
        said=Do("clear the filter");check(!View.Filtered && calc.Showing(View,Area.Parse("A1:C4")!.Value).All(s=>s),"filter off: "+said);
        said=Do("show only rows where Price is over 20");check(said.Contains("Showing 2 of 3"),"filter by a number: "+said);Do("clear the filter");
        said=Do("show only rows where Shop contains ort");check(said.Contains("Showing 2 of 3"),"filter by a part: "+said);Do("clear the filter");
        said=Do("show only rows where Item starts with La");check(said.Contains("Showing 1 of 3"),"filter by the beginning: "+said);Do("clear the filter");
        ((dynamic)At(4,3)).setString("5*");said=Do("show only rows where Shop contains 5*");check(said.Contains("Showing 1 of 3"),"a star is a star: "+said);Do("clear the filter");((dynamic)At(4,3)).setString("North");
        // A row that a person hid is no filter.
        Sheet.getRows().getByIndex(2).setPropertyValue("IsVisible",false);v=View;check(!v.Filtered && !calc.Showing(v,v.Region)[2],"a hidden row is not a filter");Sheet.getRows().getByIndex(2).setPropertyValue("IsVisible",true);
        // Tables
        said=Do("make this a table");v=View;check(v.IsTable && v.Region==Area.Parse("A1:C4") && v.HasHeaders,"a table: "+said+" "+v);
        said=Do("add a row with Chair, 45, West");v=View;check(v.Region==Area.Parse("A1:C5") && Shown(5,1)=="Chair","the table grows by a row: "+said+" "+v.Region);
        said=Do("add a column called Note");v=View;check(v.Region==Area.Parse("A1:D5") && Shown(1,4)=="Note","and by a column: "+said+" "+v.Region);
        // Refusals
        Fresh();Sheet.getCellRangeByPosition(0,5,1,5).merge(true);check(Do("put 5 in A6").Contains("merged"),"merged cells are left alone");
        Fresh();Sheet.protect("");check(Do("put 5 in A6").Contains("protected"),"a protected sheet too");Sheet.unprotect("");
        Fresh();Sheet.getCellRangeByPosition(4,0,4,2).setArrayFormula("=B2:B4*2");check(Do("put 5 in E1").Contains("array"),"and an array formula: "+Inside(1,5));
        Fresh();dynamic rule=((dynamic)At(6,2)).getPropertyValue("Validation");rule.setPropertyValue("Type",1);rule.setPropertyValue("ShowErrorMessage",true);rule.setOperator(7);rule.setFormula1("1");rule.setFormula2("10");((dynamic)At(6,2)).setPropertyValue("Validation",rule);
        said=Do("put 50 in B6");check(Shown(6,2)=="" && said.Contains("rule"),"a rule on the cell: "+said);Do("put 5 in B6");same(Shown(6,2),"5","and what it allows");
        // The rule belongs to one of several cells, and one without its message only advises.
        Fresh();((dynamic)At(3,2)).setPropertyValue("Validation",rule);said=Do("put 50 in B2 to B4");same(All(),start,"a rule on one of three cells: "+said);check(said.Contains("rule"),"and it says so: "+said);
        rule.setPropertyValue("ShowErrorMessage",false);((dynamic)At(3,2)).setPropertyValue("Validation",rule);Do("put 50 in B3");same(Shown(3,2),"50","a rule that only advises");rule.setPropertyValue("ShowErrorMessage",true);
        // Broken and unusual formulas survive an undo letter for letter, also when nobody named them.
        foreach(string f in new[]{"=#REF!.A1+1","=SUM(#REF!)","=SUM(B2:B4!A2:C2)","=IF(B2>1;\"a,b!c\";0)","=SUM({1;2|3;4})"}){
            Fresh();((dynamic)At(3,2)).setFormula(f);string kept=Inside(3,2);Do("sort by Item");same(Back(),"back","undo of a sort around "+f);same(Inside(3,2),kept,"the formula is the same: "+f);
            Do("put 5 in B3");same(Back(),"back","undo over "+f);same(Inside(3,2),kept,"and again: "+f);
        }
        // The look of a number comes back with it.
        Fresh();foreach(string typed in new[]{"today's date","20%","$20","9:30"}){Do($"put {typed} in B2");same(Back(),"back","undo of "+typed);same(Shown(2,2),"2.5","it looks as before "+typed);}
        dynamic euro=Doc.getNumberFormats();int form=(int)euro.addNew("0.00\" kg\"",Doc.getPropertyValue("CharLocale"));((dynamic)At(2,2)).setPropertyValue("NumberFormat",form);string looks=Shown(2,2);
        Do("sort by Price highest first");same(Shown(4,2),looks,"a sort takes the look along");Back();same(Shown(2,2),looks,"and undo brings it back");same(Shown(4,2),"30","to the right cell");
        Do("put 20% in B2 to B4");Back();same(Shown(2,2)+" "+Shown(3,2)+" "+Shown(4,2),looks+" 150 30","each cell its own look");
        // Undo leaves later work alone.
        Fresh();Do("put 25 in B3");((dynamic)At(3,2)).setValue(26.0);same(Back(),"the cells changed since then","a later change stays");same(Shown(3,2),"26","as the person left it");
        // A second window of the same file, which is what a running slide show is too.
        Fresh();LibreOffice.Order(Doc,"NewWindow");Thread.Sleep(500);v=calc.Open().Single();check(v.Window!=0 && v.Region==Area.Parse("A1:C4"),"one file with two windows is one file: "+v.Window);
        // Sheets, going there, and files
        Fresh();
        Doc.getSheets().insertNewByName("Plan B",(short)1);check(Do("go to the sheet plan b").Contains("in front") && View.Sheet=="Plan B","another sheet");check(calc.Find(View.Key,"Sheet1") is {Window:0,Sheet:"Sheet1"},"a sheet behind is found");Do("go to the sheet Sheet1");
        said=Do("go to B4");check(View.Active==Area.Parse("B4"),"go to a cell: "+said+" "+View.Active);
        check(Do("save this workbook").Contains("never been saved"),"nowhere to save yet");
        string path=Path.Combine(root,"Budget.ods");Doc.storeAsURL(new Uri(path).AbsoluteUri,Array.Empty<object>());front=calc.Open()[0].Window;Do("put 99 in B3");check(File.Exists(path) && (bool)Doc.isModified(),"a change isn't saved by itself");said=Do("save this workbook");check(!(bool)Doc.isModified() && View.Path==path && View.Book=="Budget.ods","saved: "+said+" "+View.Path);
        // A chart and a PDF, for other programs
        void Chart(){
        dynamic size=LibreOffice.Manager().Bridge_GetStruct("com.sun.star.awt.Rectangle");size.X=8000;size.Y=500;size.Width=8000;size.Height=6000;
        Sheet.getCharts().addNewByName("Prices",size,new object[]{(object)Sheet.getCellRangeByPosition(0,0,1,3).getRangeAddress()},true,true);
        dynamic chart=Sheet.getCharts().getByName("Prices").getEmbeddedObject();chart.setPropertyValue("HasMainTitle",true);chart.getTitle().setPropertyValue("String","Prices by item");}
        Fresh();Chart();
        var charts=calc.Charts(View);check(charts is [{Title:"Prices by item",Chosen:false}],"the chart: "+string.Join(",",charts.Select(c=>c.ToString())));
        if(charts.Length==1){string png=Path.Combine(root,"chart.png");calc.Picture(View,charts[0],png);byte[] b=File.ReadAllBytes(png);check(b.Length>1000 && b[1]=='P' && b[2]=='N',"its picture: "+b.Length);
            Doc.getCurrentController().select(Sheet.getDrawPage().getByIndex(0));check(calc.Charts(View) is [{Chosen:true}],"a clicked chart");Pick("A2");}
        string pdf=Path.Combine(root,"sheet.pdf");calc.Pdf(View,pdf,false);check(File.ReadAllText(pdf).StartsWith("%PDF"),"a PDF");
        AcrossChecks.FromCalc(check,same,root,()=>{Fresh();Chart();Pick("A2");},()=>calc.Open()[0].Window);
        // A long list, and how long it takes.
        Fresh();Sheet.getCellRangeByPosition(0,1,2,2000).setDataArray(Enumerable.Range(1,2000).Select(i=>(object)new object[]{"Row "+i,(double)(i*7%2003),i%2==0?"North":"South"}).ToArray());
        var clock=System.Diagnostics.Stopwatch.StartNew();said=Do("sort by Price");check(said.StartsWith("Sorted 2,000 rows"),"2,000 rows: "+said);long sort=clock.ElapsedMilliseconds;said=Do("add a column called Tax with Price times 0.2");check(said.Contains("2,000") && Shown(2001,4)!="","2,000 formulas: "+said);Console.WriteLine($"2,000 rows: sort {sort} ms, a column {clock.ElapsedMilliseconds-sort} ms");
        Close();
    }
}
