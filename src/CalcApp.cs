using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using static DrewOrbit.LibreOffice;

namespace DrewOrbit;

/// <summary>
/// The spreadsheet that is open in LibreOffice Calc, for the same jobs as Excel. Every method must run on an STA thread.
/// Only New makes a spreadsheet, and only Save saves. Nothing here starts LibreOffice, except New.
/// </summary>
internal sealed class CalcApp:ISheets
{
    const string Kind="com.sun.star.sheet.SpreadsheetDocument";
    // What clearing takes: numbers, dates, text and formulas. Notes and looks stay.
    const int Filled=1|2|4|16;
    public string Program=>"LibreOffice Calc";
    public string? Missing()=>!Installed?"LibreOffice isn’t installed on this PC, so I can’t do that directly.":
        WindowsOf(Calc).Length>0?null:"LibreOffice Calc isn’t open. Open the spreadsheet first, then ask again.";

    static bool Is(object? of,string service)=>of!=null && (bool)Has((dynamic)of,service);
    static dynamic Doc(SheetView view)=>Docs(Kind,Calc).Where(d=>view.Window==0 || d.Window==view.Window).Select(d=>d.Doc).FirstOrDefault(d=>((string)Key((dynamic)d)).Equals(view.Key,StringComparison.OrdinalIgnoreCase))
        ??throw new InvalidOperationException("that spreadsheet is no longer open");
    static dynamic Sheet(SheetView view)
    {
        dynamic all=Doc(view).getSheets();
        return Yes((object?)all.hasByName(view.Sheet))?all.getByName(view.Sheet):throw new InvalidOperationException("that sheet is gone");
    }
    static dynamic Range(dynamic sheet,Area a)=>sheet.getCellRangeByPosition(a.Col1-1,a.Row1-1,a.Col2-1,a.Row2-1);
    static dynamic Range(SheetView view,Area a)=>Range(Sheet(view),a);
    static Area Of(dynamic at)=>new(Whole((object?)at.StartRow)+1,Whole((object?)at.StartColumn)+1,Whole((object?)at.EndRow)+1,Whole((object?)at.EndColumn)+1);
    static Area[] All(object? of)=>List(of).Select(o=>(Area)Of((dynamic)o)).ToArray();
    static object?[][] Rows(object? got)=>List(got).Select(r=>List(r).Select(v=>v is string {Length:0}?null:v is int or short or float?Convert.ToDouble(v):v).ToArray()).ToArray();

    public SheetView[] Open()=>Calls.Do(()=>Docs(Kind,Calc).Where(d=>d.Window!=0).Select(d=>See(d.Window,d.Doc,null)).ToArray());
    public SheetView? Find(string book,string sheet)=>Calls.Do(()=>{
        foreach(var (_,one) in Docs(Kind,Calc)){
            dynamic doc=one;
            if(((string)Key(doc)).Equals(book,StringComparison.OrdinalIgnoreCase) && Yes((object?)doc.getSheets().hasByName(sheet)))return See(0,one,sheet);
        }
        return (SheetView?)null;
    });
    static SheetView See(nint window,object of,string? name)
    {
        dynamic doc=of;
        dynamic control=doc.getCurrentController(),shown=control.getActiveSheet();
        string title=Text((object?)shown.getName());bool front=name==null || name==title;
        dynamic sheet=front?shown:doc.getSheets().getByName(name!);
        dynamic end=sheet.createCursor();end.gotoEndOfUsedArea(false);Area last=Of(end.getRangeAddress());
        dynamic start=sheet.createCursor();start.gotoStartOfUsedArea(false);Area first=Of(start.getRangeAddress());
        Area used=new(first.Row1,first.Col1,last.Row2,last.Col2);
        Area? chosen=used;Area active=used with{Row2=used.Row1,Col2=used.Col1};
        if(front){
            object? picked=(object?)control.getSelection();chosen=null;
            // Several blocks are a list of ranges. A chart or a picture is neither.
            if(Is(picked,"com.sun.star.sheet.SheetCellRange"))chosen=Of(((dynamic)picked!).getRangeAddress());
            else if(Is(picked,"com.sun.star.sheet.SheetCellRanges")){Area[] blocks=All((object?)((dynamic)picked!).getRangeAddresses());if(blocks.Length==1)chosen=blocks[0];}
            active=Cursor(Text((object?)control.getViewData()))??(chosen is {} c?c with{Row2=c.Row1,Col2=c.Col1}:active);
        }
        object? table=front?Table((object)doc,(object)sheet,active):null;Area region=used;
        if(table!=null)region=Of(((dynamic)table).getDataArea());
        else if(front){
            dynamic around=sheet.createCursorByRange(Range(sheet,active));around.collapseToCurrentRegion();
            Area block=Of(around.getRangeAddress());
            if(block.Count>1)region=block;
        }
        int wide=Math.Min(region.Cols,200);
        object?[][] top=Rows((object?)Range(sheet,region with{Row2=Math.Min(region.Row2,region.Row1+1),Col2=region.Col1+wide-1}).getDataArray());
        bool titled=table!=null && Yes(Get(table,"ContainsHeader"));
        string[] headers=titled || ExcelJobs.Titled(top)?top[0].Select(v=>v?.ToString()??"").ToArray():[];
        bool[] seen=Seen((object)sheet,region);bool filtered=false;
        // A person can hide a row too. Only a filter marks it as filtered.
        if(Array.IndexOf(seen,false) is >=0 and var hidden)filtered=Yes(Get(Range(sheet,region).getRows().getByIndex(hidden),"IsFiltered"));
        return new(window,Name(doc),Path(doc),front?title:name!,active,chosen,region,table!=null,headers,used,filtered,Yes((object?)doc.isReadonly()));
    }
    /// <summary>The cell with the cursor, from the view settings: "100/60/0;0;tw:309;1/4/0/…". It is not always the first one of the selection.</summary>
    internal static Area? Cursor(string settings)
    {
        var parts=settings.Split(';');
        if(parts.Length<4 || !int.TryParse(parts[1],out int sheet) || sheet<0 || parts.Length<=3+sheet)return null;
        var at=parts[3+sheet].Split('/','+');
        return at.Length>1 && int.TryParse(at[0],out int col) && int.TryParse(at[1],out int row) && col>=0 && row>=0?new(row+1,col+1,row+1,col+1):null;
    }
    /// <summary>The named data range around a cell. It is what Calc has for a table.</summary>
    static object? Table(object of,object on,Area cell)
    {
        dynamic doc=of,sheet=on;
        dynamic all=doc.getPropertyValue("DatabaseRanges");int here=Whole((object?)sheet.getRangeAddress().Sheet);
        foreach(string name in List((object?)all.getElementNames()).OfType<string>()){
            dynamic one=all.getByName(name);dynamic area=one.getDataArea();
            if(Whole((object?)area.Sheet)==here && ((Area)Of(area)).Has(cell.Row1,cell.Col1))return one;
        }
        return null;
    }
    static bool[] Seen(object of,Area area)
    {
        dynamic sheet=of;
        var seen=new bool[area.Rows];
        foreach(Area a in All((object?)Range(sheet,area).queryVisibleCells().getRangeAddresses()))
            for(int r=Math.Max(a.Row1,area.Row1);r<=Math.Min(a.Row2,area.Row2);r++)seen[r-area.Row1]=true;
        return seen;
    }

    public string? Blocked(SheetView view,Area area)=>Calls.Do(()=>{
        if(Yes((object?)Doc(view).isReadonly()))return "This spreadsheet is open as read-only, so I left it alone.";
        dynamic sheet=Sheet(view),cells=Range(sheet,area);
        if(Yes((object?)sheet.isProtected())){
            // Nothing comes back when only some of the cells are locked.
            object? guard=Get(cells,"CellProtection");
            if(guard==null || Yes((object?)((dynamic)guard).IsLocked))return "This sheet is protected, so I left the cells alone.";
        }
        if(Yes((object?)cells.getIsMerged()))return "Some of those cells are merged. Unmerge them first.";
        if(List((object?)cells.getFormulaArray()).Any(r=>List(r).Any(f=>f is string s && s.StartsWith("{=",StringComparison.Ordinal))))return "Those cells are part of an array formula, which can only be changed as a whole.";
        return (string?)null;
    });
    public string[][] Texts(SheetView view,Area area)=>Calls.Do(()=>{
        dynamic cells=Range(view,area);
        return Enumerable.Range(0,area.Rows).Select(r=>Enumerable.Range(0,area.Cols).Select(c=>Text((object?)cells.getCellByPosition(c,r).getString())).ToArray()).ToArray();
    });
    public string[][] Formulas(SheetView view,Area area)=>Calls.Do(()=>{
        dynamic cells=Range(view,area);
        var formulas=List((object?)cells.getFormulaArray());var values=Rows((object?)cells.getDataArray());
        return formulas.Select((row,r)=>List(row).Select((f,c)=>{
            string text=f as string??"";
            // Calc's own words, letter for letter, so that an undo gives back the same formula.
            if(text.StartsWith('='))return text;
            // Dates and percent come as they look. The number behind it is exact.
            return values[r][c] is double n?n.ToString("R",CultureInfo.InvariantCulture):ExcelJobs.Stored(values[r][c],text,false);
        }).ToArray()).ToArray();
    });
    /// <summary>Changes a formula everywhere except inside quotes.</summary>
    static string Outside(string formula,Func<string,string> change)=>Regex.Replace(formula,"(?<kept>\"(?:[^\"]|\"\")*\"|'(?:[^']|'')*')|[^\"']+|[\"']",m=>m.Groups["kept"].Success?m.Value:change(m.Value));
    public string Spelled(string formula)=>formula.StartsWith('=')?Outside(formula,s=>s.Replace(';',',')):formula;
    // LibreOffice takes spoken formulas with semicolons, and a dot after the name of a sheet.
    static string Theirs(string cell)=>cell.StartsWith('=')?Outside(cell,s=>s.Replace(',',';').Replace('!','.')):cell;
    /// <summary>The same formula for another cell. What has a $ stays.</summary>
    internal static string Move(string formula,int rows,int cols)=>rows==0 && cols==0?formula:Outside(formula,s=>Regex.Replace(s,@"(?<![A-Za-z0-9_.$])(\$?)([A-Za-z]{1,3})(\$?)(\d{1,7})(?![A-Za-z0-9_(])",m=>{
        int col=0;foreach(char c in m.Groups[2].Value.ToUpperInvariant())col=col*26+c-'A'+1;
        return m.Groups[1].Value+(m.Groups[1].Length>0?m.Groups[2].Value:Area.Letters(col+cols))+m.Groups[3].Value+(m.Groups[3].Length>0?m.Groups[4].Value:(int.Parse(m.Groups[4].Value)+rows).ToString());
    }));
    static object[] Grid(Area area,Func<int,int,object> cell)=>Enumerable.Range(0,area.Rows).Select(r=>(object)Enumerable.Range(0,area.Cols).Select(c=>cell(r,c)).ToArray()).ToArray();
    public void Put(SheetView view,Area area,Entry entry)=>Calls.Do(()=>{
        dynamic doc=Doc(view),cells=Range(view,area);
        switch(entry.Kind){
            case "number":double n=double.Parse(entry.Text,CultureInfo.InvariantCulture);cells.setDataArray(Grid(area,(_,_)=>n));break;
            case "text":cells.setDataArray(Grid(area,(_,_)=>entry.Text));break;
            case "date":{
                dynamic zero=doc.getPropertyValue("NullDate");
                double day=(DateTime.Today-new DateTime(Whole((object?)zero.Year),Whole((object?)zero.Month),Whole((object?)zero.Day))).TotalDays;
                dynamic formats=doc.getNumberFormats();
                // 2 is a date. A cell that already shows dates keeps its own form.
                bool dated=Get(cells,"NumberFormat") is {} now && (Whole(Get(formats.getByKey(Whole((object?)now)),"Type"))&2)!=0;
                cells.setDataArray(Grid(area,(_,_)=>day));
                if(!dated)cells.setPropertyValue("NumberFormat",Whole((object?)formats.getStandardFormat((short)2,doc.getPropertyValue("CharLocale"))));
                break;
            }
            case "formula":cells.setFormulaArray(Grid(area,(r,c)=>Theirs(Move(entry.Text,r,c))));break;
            // Read in the person's own regional format, as if it was typed.
            default:for(int r=0;r<area.Rows;r++)for(int c=0;c<area.Cols;c++)cells.getCellByPosition(c,r).setPropertyValue("FormulaLocal",entry.Text);break;
        }
    });
    public void PutBack(SheetView view,Area area,string[][] formulas)=>Calls.Do(()=>{
        dynamic cells=Range(view,area);
        // All at once it would read "'007" as a number again, so text goes in as text afterwards.
        cells.setFormulaArray(Grid(area,(r,c)=>formulas[r][c].StartsWith('\'')?"":formulas[r][c]));
        for(int r=0;r<area.Rows;r++)for(int c=0;c<area.Cols;c++)if(formulas[r][c].StartsWith('\''))cells.getCellByPosition(c,r).setString(formulas[r][c][1..]);
    });
    static IEnumerable<object> Alike(object cells){dynamic blocks=((dynamic)cells).getCellFormatRanges();for(int i=0,n=Whole((object?)blocks.getCount());i<n;i++)yield return (object)blocks.getByIndex(i);}
    public SheetLook[] Looks(SheetView view,Area area)=>Calls.Do(()=>Alike((object)Range(view,area)).Select(o=>new SheetLook(((Area)Of(((dynamic)o).getRangeAddress())).ToString(),Whole(Get((dynamic)o,"NumberFormat")))).ToArray());
    public void Dress(SheetView view,SheetLook[] looks)=>Calls.Do(()=>{
        if(looks.Length==0)return;
        dynamic sheet=Sheet(view);
        // For a mixed range it tells only the look of the first cell, so each one is simply set.
        foreach(var one in looks)Range(sheet,Area.Parse(one.At)!.Value).setPropertyValue("NumberFormat",one.Form);
    });
    // Each block of cells with the same look has one rule.
    public bool BreaksRule(SheetView view,Area area)=>Calls.Do(()=>Alike((object)Range(view,area)).Any(Breaks));
    static bool Breaks(object block)
    {
        // Calc checks its rules only when a person types, and has no question for it. The plain kinds are checked here.
        dynamic cells=block;
        if(Get(cells,"Validation") is not {} found)return false;
        dynamic rule=found;int type=Whole(Get(rule,"Type"));
        // Without its error message a rule only advises.
        if(type is not (1 or 2 or 5 or 6) || !Yes(Get(rule,"ShowErrorMessage")))return false;
        string a=Text((object?)rule.getFormula1()),b=Text((object?)rule.getFormula2());int how=Whole((object?)rule.getOperator());
        foreach(object?[] row in Rows((object?)cells.getDataArray()))foreach(object? value in row){
            if(value==null)continue;
            if(type==6){
                // A list of fixed words. One that points at other cells is left to Calc.
                var allowed=Regex.Matches(a,"\"((?:[^\"]|\"\")*)\"").Select(m=>m.Groups[1].Value.Replace("\"\"","\"")).ToArray();
                if(allowed.Length>0 && !allowed.Contains(Convert.ToString(value,CultureInfo.InvariantCulture),StringComparer.OrdinalIgnoreCase))return true;
                continue;
            }
            if(type is 1 or 2 && value is not double || type==1 && value is double w && w!=Math.Floor(w))return true;
            double n=type==5?Convert.ToString(value,CultureInfo.CurrentCulture)!.Length:(double)value;
            if(!double.TryParse(a,NumberStyles.Float,CultureInfo.InvariantCulture,out double low))continue;
            bool two=double.TryParse(b,NumberStyles.Float,CultureInfo.InvariantCulture,out double high);
            if(how switch{1=>n!=low,2=>n==low,3=>n<=low,4=>n<low,5=>n>=low,6=>n>low,7=>two && (n<low || n>high),8=>two && n>=low && n<=high,_=>false})return true;
        }
        return false;
    }
    public void Clear(SheetView view,Area area)=>Calls.Do(()=>{Range(view,area).clearContents(Filled);});
    public void CopyDown(SheetView view,Area from,Area all)=>Calls.Do(()=>{
        dynamic sheet=Sheet(view);int have=from.Rows;
        // What is there is copied below itself, twice as much each time.
        while(have<all.Rows){
            int more=Math.Min(have,all.Rows-have);
            sheet.copyRange(sheet.getCellByPosition(all.Col1-1,all.Row1-1+have).getCellAddress(),Range(sheet,all with{Row2=all.Row1+more-1}).getRangeAddress());
            have+=more;
        }
    });
    public string Stat(SheetView view,string function,Area area)
    {
        object? got=null;
        try{got=Calls.Do(()=>(object?)Manager().createInstance("com.sun.star.sheet.FunctionAccess").callFunction(function,new object[]{(object)Range(view,area)}));}catch(InvalidOperationException e)when(e.Message.Contains("allow")){}
        return got is int or double or float?Convert.ToDouble(got).ToString("#,##0.######",CultureInfo.CurrentCulture):throw new InvalidOperationException("LibreOffice Calc can’t work that out, because some of those cells have an error or no numbers.");
    }
    static object Several(string type,params object[] all){dynamic list=Manager().Bridge_GetValueObject();list.Set("[]"+type,all);return (object)list;}
    public void Sort(SheetView view,int column,bool down)=>Calls.Do(()=>{
        dynamic field=Manager().Bridge_GetStruct("com.sun.star.table.TableSortField");
        field.Field=column-view.Region.Col1;field.IsAscending=!down;field.IsCaseSensitive=false;
        Range(view,view.Region).sort(Settings(("SortFields",Several("com.sun.star.table.TableSortField",(object)field)),("ContainsHeader",view.HasHeaders),("IsSortColumns",false),("BindFormatsToContent",true)));
    });
    public void MakeTable(SheetView view,Area area,bool headers)=>Calls.Do(()=>{
        dynamic doc=Doc(view),all=doc.getPropertyValue("DatabaseRanges");
        int n=1;while(Yes((object?)all.hasByName("Table"+n)))n++;
        all.addNewByName("Table"+n,Range(view,area).getRangeAddress());
        dynamic made=all.getByName("Table"+n);
        made.setPropertyValue("ContainsHeader",headers);made.setPropertyValue("AutoFilter",headers);
    });
    /// <summary>Makes the data range one column or row bigger. Cells that are in the way stay, and it stops.</summary>
    static int Grow(SheetView view,bool across,string what)
    {
        dynamic doc=Doc(view),sheet=Sheet(view);
        if(Table((object)doc,(object)sheet,view.Region) is not {} found)throw new InvalidOperationException("the table changed");
        dynamic table=found,area=table.getDataArea();Area was=Of(area);
        var room=across?was with{Col1=was.Col2+1,Col2=was.Col2+1}:was with{Row1=was.Row2+1,Row2=was.Row2+1};
        if(Rows((object?)Range(sheet,room).getDataArray()).Any(r=>r.Any(v=>v!=null)))throw new InvalidOperationException($"the cells {room}, where the new {what} would go, aren’t empty");
        if(across)area.EndColumn=was.Col2;else area.EndRow=was.Row2;
        table.setDataArea(area);
        return across?room.Col1:room.Row1;
    }
    public int AddColumn(SheetView view,string name)
    {
        int column=Calls.Do(()=>Grow(view,true,"column"));
        return Calls.Then("The table has room for the new column, but it has no name yet.",()=>{Sheet(view).getCellByPosition(column-1,view.Region.Row1-1).setString(name);return column;});
    }
    public int AddRow(SheetView view)=>Calls.Do(()=>Grow(view,false,"row"));
    public int Filter(SheetView view,int column,string criterion)
    {
        Calls.Do(()=>{
            var m=Regex.Match(criterion,"^(<>|>=|<=|=|>|<)?(.*)$",RegexOptions.Singleline);string test=m.Groups[1].Value,value=m.Groups[2].Value;
            // "=*north*" and "=north*" are Excel's way to say contains and starts with. A ~ keeps a star as it is. Calc has its own words for both.
            bool ends=Regex.IsMatch(value,@"(?<!~)(?:~~)*\*$"),both=ends && value.StartsWith('*');
            if(ends)value=value[(both?1:0)..^1];
            value=Regex.Replace(value,"~([~*?])","$1");
            dynamic range=Range(view,view.Region),how=range.createFilterDescriptor(true),field=Manager().Bridge_GetStruct("com.sun.star.sheet.TableFilterField2");
            field.Field=column-view.Region.Col1;
            bool number=!ends && double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out _);
            field.Operator=both?12:ends?14:test switch{"<>"=>3,">"=>4,">="=>5,"<"=>6,"<="=>7,_=>2};
            field.IsNumeric=number;
            if(number)field.NumericValue=double.Parse(value,CultureInfo.InvariantCulture);else field.StringValue=value;
            how.setPropertyValue("ContainsHeader",true);how.setPropertyValue("UseRegularExpressions",false);
            how.setFilterFields2(new object[]{(object)field});
            range.filter(how);
        });
        return Calls.Then("The filter is on, but I couldn’t count the rows.",()=>Seen((object)Sheet(view),view.Data).Count(s=>s));
    }
    public void Unfilter(SheetView view)=>Calls.Do(()=>{dynamic range=Range(view,view.Region);range.filter(range.createFilterDescriptor(true));});
    public void Go(SheetView view,Area area)=>Calls.Do(()=>{
        dynamic control=Doc(view).getCurrentController();
        if(Text((object?)control.getActiveSheet().getName())!=view.Sheet)throw new InvalidOperationException("another sheet is in front now");
        control.select(Range(view,area));
    });
    public string[] Names(SheetView view)=>Calls.Do(()=>{
        dynamic all=Doc(view).getSheets();
        return List((object?)all.getElementNames()).OfType<string>().Where(n=>Yes(Get(all.getByName(n),"IsVisible"))).ToArray();
    });
    public void Activate(SheetView view,string name)=>Calls.Do(()=>{dynamic doc=Doc(view);doc.getCurrentController().setActiveSheet(doc.getSheets().getByName(name));});
    public void Save(SheetView view)=>Calls.Do(()=>{LibreOffice.Save(Doc(view));});
    public string New()=>LibreOffice.New("scalc");
    public bool[] Showing(SheetView view,Area area)=>Calls.Do(()=>Seen((object)Sheet(view),area));

    static IEnumerable<object> Shapes(object all){dynamic of=all;int n=Whole((object?)of.getCount());for(int i=0;i<n;i++)yield return (object)of.getByIndex(i);}
    // A chart and its frame on the sheet have the same inner name.
    static string Frame(object shape){try{return Text(Get((dynamic)shape,"PersistName"));}catch(COMException){return "";}}
    public SheetChart[] Charts(SheetView view)=>Calls.Do(()=>{
        string chosen="";
        object? picked=view.Window==0?null:(object?)Doc(view).getCurrentController().getSelection();
        if(Is(picked,"com.sun.star.drawing.ShapeCollection")){var all=Shapes(picked!).ToArray();if(all.Length==1)chosen=Frame(all[0]);}
        dynamic charts=Sheet(view).getCharts();
        return List((object?)charts.getElementNames()).OfType<string>().Select(name=>{
            dynamic chart=charts.getByName(name).getEmbeddedObject();
            return new SheetChart(name,Yes(Get(chart,"HasMainTitle"))?Text((object?)Get(chart.getTitle(),"String")):"",name==chosen);
        }).ToArray();
    });
    public void Picture(SheetView view,SheetChart chart,string path)
    {
        Calls.Do(()=>{
            object frame=Shapes((object)Sheet(view).getDrawPage()).FirstOrDefault(s=>Frame(s)==chart.Name)??throw new InvalidOperationException("That chart is gone.");
            dynamic filter=Manager().createInstance("com.sun.star.drawing.GraphicExportFilter");
            filter.setSourceDocument(frame);
            filter.filter(Settings(("URL",Url(path)),("MediaType","image/png")));
        });
        if(!File.Exists(path) || new FileInfo(path).Length<100)throw new InvalidOperationException("LibreOffice Calc didn’t give me a picture of the chart.");
    }
    public string? Stamp(string path)=>LibreOffice.Stamp(path);
    public void Pdf(SheetView view,string path,bool replace)=>Calls.Do(()=>{
        // Without this every sheet of the file would be in it.
        dynamic only=Manager().Bridge_GetStruct("com.sun.star.beans.PropertyValue");only.Name="Selection";only.Value=(object)Range(view,view.Used);
        LibreOffice.Pdf(Doc(view),"calc_pdf_Export",path,replace,("FilterData",Several("com.sun.star.beans.PropertyValue",(object)only)));
    });
}
