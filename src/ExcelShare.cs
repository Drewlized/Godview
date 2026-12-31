using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>What the sheet gives to other programs: its cells, a picture of a chart, names for files, and a PDF. It changes nothing in the workbook.</summary>
internal sealed partial class ExcelJobs
{
    const int MostCells=2000;
    static string Label(SheetView view)=>Regex.IsMatch(view.Sheet,@"^(?:sheet|tabelle|feuil|hoja|foglio|planilha)\d*$",RegexOptions.IgnoreCase)?Path.GetFileNameWithoutExtension(view.Book):view.Sheet;
    /// <summary>The cells as they look, without the rows that are hidden. Then gets them, and a name for them.</summary>
    internal DirectStep Give(Cells from,int rows,int cols,string where,Func<Sheetful,string,DirectStep> then)=>Book(view=>Where(from,view,area=>{
        area=Clip(area,view.Used);
        if(!Real(area))return DirectStep.Say("Those cells are empty.");
        if(area.Cols>cols)return DirectStep.Say($"That is {area.Cols:N0} columns, and {where} takes up to {cols}. Select the columns you need, then say “these cells”.");
        // Hidden rows may still bring a long list down to a short one, so they are looked at first.
        if(area.Rows>Most)return DirectStep.Say($"That is {area.Rows:N0} rows, and {where} takes up to {rows}. Select fewer rows, then say “these cells”.");
        bool[] shown=excel.Showing(view,area);int many=shown.Count(s=>s);
        if(many==0)return DirectStep.Say("All of those rows are hidden.");
        if(many>rows)return DirectStep.Say($"That is {many:N0} rows, and {where} takes up to {rows}. Select fewer rows or use a filter, then ask again.");
        // Each cell is a call to the other program, so a big table would keep both busy for minutes.
        if(many*area.Cols>MostCells)return DirectStep.Say($"That is {many*area.Cols:N0} cells, and {where} takes up to {MostCells:N0} at once. Select fewer rows or columns, then say “these cells”.");
        var cells=excel.Texts(view,area).Where((_,r)=>shown[r]).Select(r=>r.Select(Sheetful.Plain).ToArray()).ToArray();
        if(cells.All(r=>r.All(Empty)))return DirectStep.Say(from.Kind=="table"?$"There is no table at the cursor in {excel.Program}. Click in the table, then ask again.":"Those cells are empty.");
        bool titled=view.HasHeaders && area.Row1==view.Region.Row1 && shown[0] && many>1;
        string size=$"{Count(many,"row")} and {Count(area.Cols,"column")}";
        string what=$"the {(from.Kind=="table"?"table":"cells")} from {Quote(Label(view),40)} with {size}{(many<area.Rows?", only the rows that are showing,":"")}";
        return then(new(what,cells,titled),Label(view));
    }));
    static string Count(int n,string one)=>n==1?"1 "+one:$"{n:N0} {one}s";

    /// <summary>The chart that is clicked, the only one, the one with that name, or a question.</summary>
    internal DirectStep Chart(string name,Func<Drawing,string,DirectStep> then)=>Book(view=>{
        var all=excel.Charts(view);string want=FileRequest.Fold(name);
        if(all.Length==0)return DirectStep.Say($"There is no chart on the sheet {Quote(view.Sheet,40)}.");
        if(want!=""){
            all=all.Where(c=>want.Split(' ').All(w=>FileRequest.Has(c.Title==""?c.Name:c.Title,w))).ToArray();
            if(all.Length==0)return DirectStep.Say($"I found no chart called {Quote(name)} on the sheet {Quote(view.Sheet,40)}.");
        }
        string Said(SheetChart c)=>c.Title.Trim()==""?c.Name:Sheetful.Plain(c.Title);
        DirectStep Use(SheetChart c)=>then(new($"the chart {Quote(Said(c))}",$"Chart: {Said(c)}",()=>{
            string path=Path.Combine(Path.GetTempPath(),"godview-"+Guid.NewGuid().ToString("N")+".png");
            excel.Picture(view,c,path);
            return path;
        }),c.Title.Trim()==""?Label(view):Said(c));
        if(all.FirstOrDefault(c=>c.Chosen) is {} clicked)return Use(clicked);
        if(all.Length==1)return Use(all[0]);
        return new(){Question="Which chart do you mean: "+string.Join(", ",all.Take(6).Select((c,i)=>$"{i+1}. {Quote(Said(c))}"))+"?",Choices=all.Take(6).Select(c=>(Said(c),(Func<DirectStep>)(()=>Use(c)))).ToArray()};
    });
    /// <summary>"This" in Excel: the clicked chart, otherwise the selected cells.</summary>
    internal DirectStep This(Func<DirectStep> chart,Func<DirectStep> cells)=>Book(view=>excel.Charts(view).Any(c=>c.Chosen)?chart():cells());

    internal DirectStep Pdf(string folder,string name)=>Book(view=>{
        if(folder==""){
            if(view.Path=="")return DirectStep.Say($"{Quote(view.Book)} has never been saved, so it has no folder yet. Save it first, or say where the PDF should go, such as “on my desktop”.");
            if(view.Path.Contains("://"))return DirectStep.Say("This workbook is stored online, so I can’t put a PDF beside it. Say where it should go, such as “on my desktop”.");
            folder=view.Path[..view.Path.LastIndexOfAny(['\\','/'])];
        }
        return Office.PdfTo(folder,name!=""?name:view.Book,view.Key,excel.Program,excel.Stamp,(path,replace)=>excel.Pdf(view,path,replace));
    });

    /// <summary>
    /// New names for files, from the sheet. When a column holds the names the files have now, the names beside them are used.
    /// Otherwise they go in the order that File Explorer shows, and Ordered says so.
    /// </summary>
    internal DirectStep Names(Cells? from,string[] files,Func<(string File,string Name)[],bool,DirectStep> then)=>Book(view=>{
        var all=Clip(view.Region,view.Used);
        if(!Real(all) || all.Count==1 && view.Selection is not {Count:>1})return DirectStep.Say($"There are no names around the cursor in {excel.Program}. Click in the list of names, then ask again.");
        if(all.Rows>5000 || all.Cols>100)return DirectStep.Say("That table is too large for me to look through. Select the names, then say “the selected cells”.");
        DirectStep Column(Area area)
        {
            if(area.Cols>1)return DirectStep.Say("Those are several columns. Say which one holds the new names, such as “column B”.");
            if(area.Rows>5000)return DirectStep.Say("That is more than 5,000 cells. Select only the names.");
            bool[] shown=excel.Showing(view,area);
            string[] names=excel.Texts(view,area).Select(r=>r[0].Trim()).Where((_,i)=>shown[i]).ToArray();
            while(names.Length>0 && names[^1]=="")names=names[..^1];
            if(names.Contains(""))return DirectStep.Say("One of the names is empty, so I can’t tell which file gets which name. Nothing was changed.");
            if(names.Length!=files.Length)return DirectStep.Say($"There {(files.Length==1?"is 1 file":$"are {files.Length:N0} files")} and {Count(names.Length,"name")}, so I can’t tell which file gets which name. Nothing was changed.");
            return then(files.Zip(names).ToArray(),true);
        }
        bool[] rows=excel.Showing(view,view.Data);
        string[][] cells=excel.Texts(view,view.Data);
        // "Old name" and "new name" side by side leave no doubt.
        int[] holds=files.Length==0?[]:Enumerable.Range(0,all.Cols).Where(c=>files.All(f=>Row(f,c).Length==1)).ToArray();
        int[] Row(string file,int col)
        {
            string whole=Path.GetFileName(file),bare=Path.GetFileNameWithoutExtension(file);
            var exact=Enumerable.Range(0,cells.Length).Where(r=>rows[r] && cells[r][col].Trim().Equals(whole,StringComparison.OrdinalIgnoreCase)).ToArray();
            return exact.Length>0?exact:Enumerable.Range(0,cells.Length).Where(r=>rows[r] && cells[r][col].Trim().Equals(bare,StringComparison.OrdinalIgnoreCase)).ToArray();
        }
        DirectStep Beside(int old,int now)
        {
            var pairs=files.Select(f=>(File:f,Name:cells[Row(f,old)[0]][now].Trim())).ToArray();
            return pairs.Any(p=>p.Name=="")?DirectStep.Say($"There is no new name beside {Quote(Path.GetFileName(pairs.First(p=>p.Name=="").File))}. Nothing was changed."):then(pairs,false);
        }
        if(from==null && holds.Length==1){
            int old=holds[0];
            int[] others=Enumerable.Range(0,all.Cols).Where(c=>c!=old && files.All(f=>cells[Row(f,old)[0]][c].Trim()!="")).ToArray();
            int[] called=others.Where(c=>view.HasHeaders && Regex.IsMatch(view.Headers[c],@"\b(?:new|rename|to)\b",RegexOptions.IgnoreCase)).ToArray();
            if(called.Length==1)return Beside(old,called[0]);
            if(others.Length==1)return Beside(old,others[0]);
            if(others.Length>1)return Which(others.Select(c=>c+all.Col1).ToArray(),c=>Beside(old,c-all.Col1));
        }
        if(from!=null)return Where(from,view,area=>area.Cols==1 && holds.Length==1 && area.Col1-all.Col1 is >=0 and var c && c<all.Cols && c!=holds[0] && from.Kind!="selection"?Beside(holds[0],c):Column(Clip(area,view.Used)));
        if(view.Selection is {Cols:1,Rows:>1} chosen && Real(Clip(chosen,view.Used)))return Column(Clip(chosen,view.Used));
        if(view.HasHeaders){
            int[] named=Enumerable.Range(0,all.Cols).Where(c=>Regex.IsMatch(view.Headers[c],@"^(?:(?:new|file|the) )*(?:file)?names?$",RegexOptions.IgnoreCase)).ToArray();
            if(named.Length>1 && named.Where(c=>view.Headers[c].Contains("new",StringComparison.OrdinalIgnoreCase)).ToArray() is [var fresh])named=[fresh];
            if(named.Length==1)return Column(view.Data with{Col1=all.Col1+named[0],Col2=all.Col1+named[0]});
        }
        if(all.Cols==1)return Column(view.Data);
        return Which(Enumerable.Range(all.Col1,Math.Min(all.Cols,6)).ToArray(),c=>Column(view.Data with{Col1=c,Col2=c}));

        DirectStep Which(int[] columns,Func<int,DirectStep> use)
        {
            string Named(int c)=>view.HasHeaders && view.Headers[c-all.Col1]!=""?view.Headers[c-all.Col1]:"Column "+new Area(1,c,1,c).ToString().TrimEnd('1');
            return new(){Question="Which column holds the new names: "+string.Join(", ",columns.Take(6).Select((c,i)=>$"{i+1}. {Quote(Named(c),40)}"))+"?",
                Choices=columns.Take(6).Select(c=>(Named(c),(Func<DirectStep>)(()=>use(c)))).ToArray()};
        }
    });
}
