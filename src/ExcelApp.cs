using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.CSharp.RuntimeBinder;

namespace DrewOrbit;

public static partial class Desktop
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="FindWindowExW")] static extern IntPtr PartOf(IntPtr parent,IntPtr after,string type,string? title);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint what,ref Guid kind,[MarshalAs(UnmanagedType.IDispatch)] out object? found);
    /// <summary>Excel's own Window object for a window, so the right workbook is used when several copies of Excel run.</summary>
    internal static object? ExcelWindow(IntPtr h)
    {
        IntPtr grid=PartOf(PartOf(h,0,"XLDESK",null),0,"EXCEL7",null);
        Guid dispatch=new("00020400-0000-0000-C000-000000000046");
        return grid!=0 && AccessibleObjectFromWindow(grid,0xFFFFFFF0,ref dispatch,out object? found)==0?found:null;
    }
}

/// <summary>
/// The Excel that is open on this PC, through its own object model. Every method must run on an STA thread.
/// Only New starts Excel or makes a workbook, and only Save saves.
/// </summary>
internal sealed class ExcelApp:ISheets
{
    const string Busy="Excel is busy, or a cell is still being edited. Press Enter or Esc in Excel, then ask again.";
    static readonly object None=Type.Missing;
    // The comments beside "dynamic" name Excel's type. A check outside the app builds this file against those types.
    static T Do<T>(Func<T> work)
    {
        for(int i=0;;i++)
            try{return work();}
            // Excel turns calls away while a cell is edited or a box is open. A call that was turned away did nothing.
            catch(COMException e)when((uint)e.HResult is 0x80010001 or 0x8001010A or 0x800AC472){if(i>=12)throw new InvalidOperationException(Busy);Thread.Sleep(150);}
            catch(COMException e)when((uint)e.HResult is 0x800706BA or 0x800706BE or 0x80010108){throw new InvalidOperationException("Excel was closed.");}
            catch(COMException){throw new InvalidOperationException("Excel didn’t allow that here.");}
            catch(RuntimeBinderException){throw new InvalidOperationException("This version of Excel can’t do that.");}
    }
    static void Do(Action work)=>Do(()=>{work();return 0;});
    /// <summary>For what comes after a change. A failure here must not sound as if nothing happened, and must not repeat the change.</summary>
    static T Then<T>(string done,Func<T> work){try{return Do(work);}catch(InvalidOperationException e){throw new ChangedAnyway(done+" "+e.Message);}}
    static bool Installed=>Type.GetTypeFromProgID("Excel.Application")!=null;
    public string? Missing()
    {
        if(!Installed)return "Excel isn’t installed on this PC, so I can’t do that directly. I can only work this way with the Excel desktop app.";
        return Desktop.WindowsOf("excel").Length>0?null:"Excel isn’t open. Open the workbook first, then ask again.";
    }

    static (dynamic/*Window*/ Window,dynamic/*Workbook*/ Book)? Reach(nint h)
    {
        if(Desktop.ExcelWindow(h) is not {} found)return null;
        dynamic/*Window*/ window=(dynamic/*Window*/)found;
        return (window,(dynamic/*Workbook*/)window.Parent);
    }
    public SheetView[] Open()=>Desktop.WindowsOf("excel").Select(h=>Do(()=>{
        if(Reach(h) is not {} at)return null;
        try{dynamic/*Worksheet*/ sheet=(dynamic/*Worksheet*/)at.Window.ActiveSheet;return See(h,at.Window,at.Book,sheet);}
        // A chart sheet has no cells.
        catch(Exception e)when(e is RuntimeBinderException or InvalidCastException){return null;}
    })).OfType<SheetView>().ToArray();
    public SheetView? Find(string book,string sheet)=>Do(()=>{
        foreach(nint h in Desktop.WindowsOf("excel")){
            if(Reach(h) is not {} at || !Key((object)at.Book).Equals(book,StringComparison.OrdinalIgnoreCase))continue;
            foreach(dynamic/*Worksheet*/ one in at.Book.Worksheets)if((string)one.Name==sheet)return See(0,at.Window,at.Book,one);
        }
        return (SheetView?)null;
    });
    static string Key(object of){dynamic/*Workbook*/ book=(dynamic/*Workbook*/)of;return (string)book.Path==""?(string)book.Name:(string)book.FullName;}
    static Area Of(dynamic/*Range*/ r)=>new((int)r.Row,(int)r.Column,(int)r.Row+(int)r.Rows.Count-1,(int)r.Column+(int)r.Columns.Count-1);
    static SheetView See(nint h,dynamic/*Window*/ window,dynamic/*Workbook*/ book,dynamic/*Worksheet*/ sheet)
    {
        bool front=(string)((dynamic/*Worksheet*/)window.ActiveSheet).Name==(string)sheet.Name;
        dynamic/*Range*/ used=sheet.UsedRange,active=front?window.ActiveCell:used,region=used;
        // RangeSelection is the cells, also while a chart or picture is selected.
        dynamic/*Range*/ chosen=front?window.RangeSelection:used;
        dynamic/*ListObject*/? table=front?active.ListObject:null;
        if(table==null && front && (long)active.CurrentRegion.CountLarge>1)region=active.CurrentRegion;
        else if(table==null && (int)sheet.ListObjects.Count==1)table=sheet.ListObjects[1];
        bool titled=table!=null && (bool)table!.ShowHeaders,filtered=sheet.FilterMode;
        if(table!=null){
            // The totals row is not data.
            region=table!.Range;filtered|=table!.AutoFilter!=null && (bool)table!.AutoFilter.FilterMode;
        }
        Area all=Of(region);
        if(table!=null && (bool)table!.ShowTotals && all.Rows>1)all=all with{Row2=all.Row2-1};
        int wide=Math.Min(all.Cols,200);
        object?[][] top=Values(sheet,all with{Row2=Math.Min(all.Row2,all.Row1+1),Col2=all.Col1+wide-1});
        string[] headers=titled || Titled(top)?top[0].Select(v=>v?.ToString()??"").ToArray():[];
        string path=(string)book.Path==""?"":(string)book.FullName;
        return new(h,(string)book.Name,path,(string)sheet.Name,Of(active),(int)chosen.Areas.Count==1?Of(chosen):null,all,table!=null,headers,Of(used),filtered,(bool)book.ReadOnly);
    }
    /// <summary>The first row names the columns when it is all text and different from what is below it.</summary>
    internal static bool Titled(object?[][] top)
    {
        if(top.Length<2 || top[0].Any(v=>v is not string s || s.Trim()=="") || top[0].Distinct().Count()!=top[0].Length)return false;
        return top[1].Any(v=>v is not string) || top[0].All(v=>((string)v!).Length<=40) && !top[0].Zip(top[1]).Any(p=>Equals(p.First,p.Second));
    }
    static dynamic/*Range*/ Range(dynamic/*Worksheet*/ sheet,Area a)=>sheet.Range[a.ToString(),None];
    // One cell comes back as a value, several as a table that counts from 1.
    static object?[][] Rows(object? got,Area a)=>got is object?[,] many?Enumerable.Range(1,a.Rows).Select(r=>Enumerable.Range(1,a.Cols).Select(c=>many[r,c]).ToArray()).ToArray():[[got]];
    static object?[][] Values(dynamic/*Worksheet*/ sheet,Area a)=>Rows((object?)Range(sheet,a).Value2,a);
    static dynamic/*Worksheet*/ Sheet(SheetView view)
    {
        foreach(nint h in Desktop.WindowsOf("excel")){
            if(view.Window!=0 && h!=view.Window || Reach(h) is not {} at || !Key((object)at.Book).Equals(view.Key,StringComparison.OrdinalIgnoreCase))continue;
            foreach(dynamic/*Worksheet*/ one in at.Book.Worksheets)if((string)one.Name==view.Sheet)return one;
        }
        throw new InvalidOperationException("that workbook or sheet is no longer open");
    }
    static (dynamic/*Window*/ Window,dynamic/*Workbook*/ Book) At(SheetView view)=>Reach(view.Window)??throw new InvalidOperationException("that workbook is no longer open");
    static dynamic/*Range*/ Range(SheetView view,Area a)=>Range(Sheet(view),a);

    public string? Blocked(SheetView view,Area area)=>Do(()=>{
        dynamic/*Worksheet*/ sheet=Sheet(view);dynamic/*Range*/ cells=Range(sheet,area);
        // These answer true, false, or nothing when only some of the cells are.
        if(sheet.ProtectContents && !Equals((object?)cells.Locked,false))return "This sheet is protected, so I left the cells alone.";
        if(!Equals((object?)cells.MergeCells,false))return "Some of those cells are merged. Unmerge them first.";
        if(!Equals((object?)cells.HasArray,false))return "Those cells are part of an array formula, which can only be changed as a whole.";
        try{if(!Equals((object?)((dynamic)cells).HasSpill,false))return "A formula fills some of those cells by itself, so I left them alone.";}
        catch(RuntimeBinderException){/* Older Excel has no such formulas. */}
        return (string?)null;
    });
    public string[][] Texts(SheetView view,Area area)=>Do(()=>{
        dynamic/*Range*/ cells=Range(view,area);
        var rows=new string[area.Rows][];
        for(int r=0;r<area.Rows;r++){
            rows[r]=new string[area.Cols];
            for(int c=0;c<area.Cols;c++){
                dynamic/*Range*/ cell=(dynamic/*Range*/)cells.Cells[r+1,c+1];
                string text=(string)cell.Text;
                // A narrow column shows only ###.
                rows[r][c]=text.StartsWith("##")?((object?)cell.Value2)?.ToString()??"":text;
            }
        }
        return rows;
    });
    public string[][] Formulas(SheetView view,Area area)=>Do(()=>{
        dynamic/*Range*/ cells=Range(view,area);
        var formulas=Rows((object?)cells.Formula,area);var values=Rows((object?)cells.Value2,area);
        return formulas.Select((row,r)=>row.Select((f,c)=>{
            string text=f as string??Convert.ToString(f,System.Globalization.CultureInfo.InvariantCulture)??"";
            // Text such as '=x also reads as "=x", but then its value is the same words.
            bool formula=text.StartsWith('=') && !text.Equals(values[r][c] as string,StringComparison.Ordinal);
            return ExcelJobs.Stored(values[r][c],text,formula);
        }).ToArray()).ToArray();
    });
    public void Put(SheetView view,Area area,Entry entry)=>Do(()=>{
        dynamic/*Range*/ cells=Range(view,area);
        switch(entry.Kind){
            case "number":cells.Value2=double.Parse(entry.Text,System.Globalization.CultureInfo.InvariantCulture);break;
            case "date":((dynamic)cells).Value=DateTime.Today;break;
            case "formula":
                // The newer property keeps Excel from adding @ signs. Older versions only know Formula.
                try{((dynamic)cells).Formula2=entry.Text;}catch(RuntimeBinderException){cells.Formula=entry.Text;}
                break;
            case "text":cells.Formula="'"+entry.Text;break;
            // Read in the person's own regional format, as if it was typed.
            default:cells.FormulaLocal=entry.Text;break;
        }
    });
    public void PutBack(SheetView view,Area area,string[][] formulas)=>Do(()=>{
        var grid=new object[area.Rows,area.Cols];
        for(int r=0;r<area.Rows;r++)for(int c=0;c<area.Cols;c++)grid[r,c]=formulas[r][c];
        Range(view,area).Formula=grid;
    });
    public bool BreaksRule(SheetView view,Area area)=>Do(()=>{
        // Excel checks its rules only when a person types, so ask afterwards.
        try{return !(bool)Range(view,area).Validation.Value;}
        catch(COMException){return false;}
    });
    public void Clear(SheetView view,Area area)=>Do(()=>{Range(view,area).ClearContents();});
    public void CopyDown(SheetView view,Area from,Area all)=>Do(()=>{
        dynamic/*Worksheet*/ sheet=Sheet(view);
        Range(sheet,from).AutoFill(Range(sheet,all),(dynamic/*XlAutoFillType*/)1);
    });
    public string Stat(SheetView view,string function,Area area)=>Do(()=>{
        dynamic/*Worksheet*/ sheet=Sheet(view);
        object? got=sheet.Evaluate($"{function}({area})");
        // An error comes back as a number that Excel uses for errors.
        return got is double n?n.ToString("#,##0.######",System.Globalization.CultureInfo.CurrentCulture):throw new InvalidOperationException("Excel can’t work that out, because some of those cells have an error or no numbers.");
    });
    static dynamic/*ListObject*/? List(dynamic/*Worksheet*/ sheet,SheetView view)=>view.IsTable?Range(sheet,view.Region with{Row2=view.Region.Row1,Col2=view.Region.Col1}).ListObject??throw new InvalidOperationException("the table changed"):null;
    public void Sort(SheetView view,int column,bool down)=>Do(()=>{
        dynamic/*Worksheet*/ sheet=Sheet(view);dynamic/*ListObject*/? list=List(sheet,view);
        dynamic/*Sort*/ sort=list!=null?list!.Sort:sheet.Sort;
        sort.SortFields.Clear();
        sort.SortFields.Add(Range(sheet,view.Data with{Col1=column,Col2=column}),(dynamic/*XlSortOn*/)0,(dynamic/*XlSortOrder*/)(down?2:1),None,None);
        if(list==null)sort.SetRange(Range(sheet,view.Region));
        sort.Header=(dynamic/*XlYesNoGuess*/)(view.HasHeaders?1:2);
        sort.MatchCase=false;
        sort.Apply();
    });
    public void MakeTable(SheetView view,Area area,bool headers)=>Do(()=>{
        dynamic/*Worksheet*/ sheet=Sheet(view);
        sheet.ListObjects.Add((dynamic/*XlListObjectSourceType*/)1,Range(sheet,area),None,(dynamic/*XlYesNoGuess*/)(headers?1:2),None);
    });
    public int AddColumn(SheetView view,string name)
    {
        // Two calls. Excel may turn the second away, and trying both again would add another column.
        object made=Do(()=>{dynamic/*ListObject*/ list=List(Sheet(view),view)!;return (object)list.ListColumns.Add(None);});
        return Then("The new column is there, but it has no name yet.",()=>{dynamic/*ListColumn*/ column=(dynamic/*ListColumn*/)made;column.Name=name;return (int)column.Range.Column;});
    }
    public int AddRow(SheetView view)
    {
        object made=Do(()=>{dynamic/*ListObject*/ list=List(Sheet(view),view)!;return (object)list.ListRows.Add(None);});
        return Then("The new row is there, but it is still empty.",()=>(int)((dynamic/*ListRow*/)made).Range.Row);
    }
    public int Filter(SheetView view,int column,string criterion)
    {
        Do(()=>{Range(view,view.Region).AutoFilter(column-view.Region.Col1+1,criterion,(dynamic/*XlAutoFilterOperator*/)1,None,true);});
        // 103 counts filled cells that are showing. The filtered column has a value in every row that fits.
        const string done="The filter is on, but I couldn’t count the rows.";
        return Then(done,()=>(object?)Sheet(view).Evaluate($"SUBTOTAL(103,{view.Data with{Col1=column,Col2=column}})")) is double n?(int)n:throw new ChangedAnyway(done);
    }
    public void Unfilter(SheetView view)=>Do(()=>{
        dynamic/*Worksheet*/ sheet=Sheet(view);dynamic/*ListObject*/? list=List(sheet,view);
        if(list!=null && list!.AutoFilter!=null && (bool)list!.AutoFilter.FilterMode)list!.AutoFilter.ShowAllData();
        else if(sheet.FilterMode)sheet.ShowAllData();
    });
    public void Go(SheetView view,Area area)=>Do(()=>{
        var at=At(view);
        dynamic/*Worksheet*/ active=(dynamic/*Worksheet*/)at.Window.ActiveSheet;
        if((string)active.Name!=view.Sheet)throw new InvalidOperationException("another sheet is in front now");
        at.Window.Application.Goto(Range(view,area),None);
    });
    public string[] Names(SheetView view)=>Do(()=>{
        var names=new List<string>();
        foreach(dynamic/*Worksheet*/ one in At(view).Book.Worksheets)if((int)one.Visible==-1)names.Add((string)one.Name);
        return names.ToArray();
    });
    public void Activate(SheetView view,string name)=>Do(()=>{
        foreach(dynamic/*Worksheet*/ one in At(view).Book.Worksheets)if((string)one.Name==name){one.Activate();return;}
        throw new InvalidOperationException("that sheet is gone");
    });
    public void Save(SheetView view)=>Do(()=>{
        dynamic/*Workbook*/ book=At(view).Book;
        if(!Key((object)book).Equals(view.Key,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("another workbook is in that window now");
        book.Save();
        if(!(bool)book.Saved)throw new InvalidOperationException("Excel didn’t confirm that it saved.");
    });
    public bool[] Showing(SheetView view,Area area)=>Do(()=>{
        dynamic/*Worksheet*/ sheet=Sheet(view);
        return Enumerable.Range(area.Row1,area.Rows).Select(r=>!Equals((object?)((dynamic/*Range*/)sheet.Rows[r,None]).Hidden,true)).ToArray();
    });
    static IEnumerable<object> ChartsOn(object sheet)
    {
        dynamic/*ChartObjects*/ all=(dynamic/*ChartObjects*/)((dynamic/*Worksheet*/)sheet).ChartObjects(None);
        for(int i=1;i<=(int)all.Count;i++)yield return (object)all.Item(i);
    }
    public SheetChart[] Charts(SheetView view)=>Do(()=>{
        // The chart that is clicked has the same name as its frame on this sheet.
        string chosen="";
        if(view.Window!=0 && Reach(view.Window) is {} at && at.Window.ActiveChart is {} active && ((dynamic)active).Parent is {} frame)
            try{chosen=(string)((dynamic)frame).Name;}catch(RuntimeBinderException){/* A chart sheet has no frame. */}
        return ChartsOn((object)Sheet(view)).Select(o=>{
            dynamic/*ChartObject*/ one=(dynamic/*ChartObject*/)o;
            return new SheetChart((string)one.Name,(bool)one.Chart.HasTitle?(string)one.Chart.ChartTitle.Text:"",(string)one.Name==chosen);
        }).ToArray();
    });
    public void Picture(SheetView view,SheetChart chart,string path)
    {
        Do(()=>{
            object found=ChartsOn((object)Sheet(view)).FirstOrDefault(o=>(string)((dynamic/*ChartObject*/)o).Name==chart.Name)??throw new InvalidOperationException("That chart is gone.");
            ((dynamic/*ChartObject*/)found).Chart.Export(path,"PNG",false);
        });
        // Excel gives an empty file for a chart that it has not drawn yet.
        if(!System.IO.File.Exists(path) || new System.IO.FileInfo(path).Length<100)throw new InvalidOperationException("Excel didn’t give me a picture of the chart. Scroll to the chart so that it is showing, then ask again.");
    }
    public string? Stamp(string path){var file=new System.IO.FileInfo(path);return file.Exists?file.Length+" "+file.LastWriteTimeUtc.Ticks:null;}
    public void Pdf(SheetView view,string path,bool replace)
    {
        // Made elsewhere first, so a failure can't spoil the old PDF.
        string made=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"godview-"+Guid.NewGuid().ToString("N")+".pdf");
        try{
            Do(()=>{Sheet(view).ExportAsFixedFormat((dynamic/*XlFixedFormatType*/)0,made,(dynamic/*XlFixedFormatQuality*/)0,true,false,None,None,false,None);});
            System.IO.File.Move(made,path,replace);
        }
        catch(System.IO.FileNotFoundException){throw new InvalidOperationException("Excel didn’t make a PDF.");}
        catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){throw new InvalidOperationException("I couldn’t put the PDF in that folder. It may be open in another program, or the folder may be protected.");}
        finally{try{System.IO.File.Delete(made);}catch(Exception e)when(e is System.IO.IOException or UnauthorizedAccessException){}}
    }
    public string New()
    {
        object made=Do(()=>{
            dynamic/*Application*/? app=null;
            foreach(nint h in Desktop.WindowsOf("excel"))if(Reach(h) is {} at){app=at.Window.Application;break;}
            if(app==null){
                app=(dynamic/*Application*/)Activator.CreateInstance(Type.GetTypeFromProgID("Excel.Application",true)!)!;
                app.Visible=true;
                // Without this Excel would close when Godview lets go of it.
                app.UserControl=true;
            }
            return (object)app.Workbooks.Add(None);
        });
        return Then("The new workbook is open.",()=>(string)((dynamic/*Workbook*/)made).Name);
    }
}
