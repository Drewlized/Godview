using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DrewOrbit;

/// <summary>
/// One sheet as it is now. Region is the table or block of data around the cursor. Headers holds its first row
/// when that row names the columns. Window is 0 when the sheet was looked up by name.
/// </summary>
internal sealed record SheetView(nint Window,string Book,string Path,string Sheet,Area Active,Area? Selection,Area Region,bool IsTable,string[] Headers,Area Used,bool Filtered=false,bool ReadOnly=false)
{
    internal bool HasHeaders=>Headers.Length>0;
    internal string Key=>Path==""?Book:Path;
    /// <summary>The rows below the headers.</summary>
    internal Area Data=>HasHeaders && Region.Rows>1?Region with{Row1=Region.Row1+1}:Region;
}
/// <summary>Excel did make the change, and then something after it failed. The message says what is true.</summary>
internal sealed class ChangedAnyway(string message):InvalidOperationException(message);
/// <summary>What goes in a cell. Kind is number, text, typed (as if typed), formula or date.</summary>
internal readonly record struct Entry(string Kind,string Text);
/// <summary>Everything the sheet jobs need from Excel. Tests replace it. Errors are InvalidOperationException in plain words.</summary>
internal interface ISheets
{
    /// <summary>The name of the program, for the answers.</summary>
    string Program=>"Excel";
    /// <summary>For a job this program does another way: what to say, or "" to leave it to other parts of the app. Null when it is done here.</summary>
    string? Instead(SheetVerb verb)=>null;
    /// <summary>Keeps the program at hand for several calls. What the person sees comes back only at the end.</summary>
    IDisposable? Together()=>null;
    /// <summary>Why there is nothing to work with, or null: not installed, not running, no workbook.</summary>
    string? Missing();
    SheetView[] Open();
    SheetView? Find(string book,string sheet);
    /// <summary>Why these cells can't be changed, or null: protected, merged, part of an array.</summary>
    string? Blocked(SheetView view,Area area);
    string[][] Texts(SheetView view,Area area);
    string[][] Formulas(SheetView view,Area area);
    void Put(SheetView view,Area area,Entry entry);
    void PutBack(SheetView view,Area area,string[][] formulas);
    /// <summary>How numbers look, as blocks of cells with the same form. Typing "20%" or a date changes that too.</summary>
    SheetLook[] Looks(SheetView view,Area area)=>[];
    void Dress(SheetView view,SheetLook[] looks){}
    /// <summary>A formula the way the program shows it.</summary>
    string Spelled(string formula)=>formula;
    /// <summary>True when a rule on the cells does not allow what is in them now.</summary>
    bool BreaksRule(SheetView view,Area area);
    void Clear(SheetView view,Area area);
    void CopyDown(SheetView view,Area from,Area all);
    string Stat(SheetView view,string function,Area area);
    void Sort(SheetView view,int column,bool down);
    void MakeTable(SheetView view,Area area,bool headers);
    int AddColumn(SheetView view,string name);
    int AddRow(SheetView view);
    /// <summary>Returns how many rows are still shown.</summary>
    int Filter(SheetView view,int column,string criterion);
    void Unfilter(SheetView view);
    void Go(SheetView view,Area area);
    string[] Names(SheetView view);
    void Activate(SheetView view,string sheet);
    void Save(SheetView view);
    string New();
    /// <summary>For each row, whether it is showing. A filter and a person can hide rows.</summary>
    bool[] Showing(SheetView view,Area area)=>Enumerable.Repeat(true,area.Rows).ToArray();
    SheetChart[] Charts(SheetView view)=>[];
    /// <summary>Writes a picture of one chart to a new file.</summary>
    void Picture(SheetView view,SheetChart chart,string path)=>throw new InvalidOperationException("I can’t make a picture of a chart here.");
    /// <summary>What tells one version of a file from another, or null when there is no such file.</summary>
    string? Stamp(string path)=>null;
    void Pdf(SheetView view,string path,bool replace)=>throw new InvalidOperationException("I can’t make a PDF here.");
}
/// <summary>One chart on a sheet. Chosen is the one that the person clicked.</summary>
internal sealed record SheetChart(string Name,string Title,bool Chosen);

/// <summary>
/// Plans and carries out jobs on the open sheet. It asks before replacing anything that is there, keeps the old
/// cells for a later undo, reads the result back, and saves only when saving was the request.
/// </summary>
internal sealed partial class ExcelJobs(ISheets excel,nint front)
{
    internal const int Most=20000,Block=500;
    internal static string Quote(string s,int most=60)
    {
        string plain=Regex.Replace(string.Concat(s.Select(c=>char.IsControl(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator?' ':c is '“' or '”' or '"'?'\'':c)),@"\s+"," ").Trim();
        return "“"+(plain.Length>most?plain[..most]+"…":plain)+"”";
    }
    /// <summary>The first row names the columns when it is all text and different from what is below it.</summary>
    internal static bool Titled(object?[][] top)
    {
        if(top.Length<2 || top[0].Any(v=>v is not string s || s.Trim()=="") || top[0].Distinct().Count()!=top[0].Length)return false;
        return top[1].Any(v=>v is not string) || top[0].All(v=>((string)v!).Length<=40) && !top[0].Zip(top[1]).Any(p=>Equals(p.First,p.Second));
    }
    static string Cells(long n)=>n==1?"1 cell":n.ToString("N0",CultureInfo.InvariantCulture)+" cells";
    static bool Empty(string s)=>s=="";

    internal DirectStep Prepare(SheetJob job)
    {
        using var all=excel.Together();
        return Whole(Ready(job));
    }
    DirectStep Whole(DirectStep step)=>step with{
        Run=step.Run is not {} run?null:gate=>{using var all=excel.Together();return run(gate);},
        Yes=step.Yes is not {} yes?null:()=>{using var all=excel.Together();return Whole(yes());}};
    DirectStep Ready(SheetJob job)
    {
        if(excel.Instead(job.Verb) is {} other)return other==""?DirectStep.Other:DirectStep.Say(other);
        // A new workbook needs Excel, but no open one.
        string? missing=excel.Missing();
        if(job.Verb==SheetVerb.New){
            if(missing!=null && missing.Contains("installed"))return DirectStep.Say(missing);
            return new(){Summary="Start a new workbook?",Button="Create",Run=gate=>Simple("make a new workbook",gate,"workbook",()=>excel.New(),name=>$"{Quote(name)} is open and empty. It isn’t saved yet.",name=>new("workbook",name,""))};
        }
        return Book(view=>On(job,view));
    }
    /// <summary>The workbook in front, the only one, or a question.</summary>
    DirectStep Book(Func<SheetView,DirectStep> then)
    {
        if(excel.Missing() is {} missing)return DirectStep.Say(missing);
        var views=excel.Open();
        if(views.FirstOrDefault(v=>v.Window==front) is {} here)return then(here);
        if(views.Length==1)return then(views[0]);
        if(views.Length==0)return DirectStep.Say($"I can’t reach a workbook in {excel.Program}."+(excel.Program=="Excel"?" If it opened in Protected View, choose Enable Editing first.":" If two have the same name, close one of them."));
        return new(){Question="Which workbook do you mean: "+string.Join(", ",views.Take(6).Select((v,i)=>$"{i+1}. {Quote(v.Book)}"))+"?",
            Choices=views.Take(6).Select(v=>(v.Book,(Func<DirectStep>)(()=>then(v)))).ToArray()};
    }
    DirectStep On(SheetJob job,SheetView view)=>job.Verb switch{
        SheetVerb.Read=>Read(job,view),SheetVerb.Formula=>Where(job.At!,view,a=>Formula(view,a)),SheetVerb.Stat=>Stat(job,view),
        SheetVerb.Write=>Write(job,view),SheetVerb.Column=>Column(job,view),SheetVerb.Clear=>Clear(job,view),SheetVerb.FillDown=>FillDown(job,view),
        SheetVerb.AddColumn=>AddColumn(job,view),SheetVerb.AddRow=>AddRow(job,view),SheetVerb.Table=>Table(job,view),
        SheetVerb.Sort=>Sort(job,view),SheetVerb.Filter=>Filter(job,view),SheetVerb.Unfilter=>Unfilter(view),
        SheetVerb.Go=>Where(job.At!,view,a=>new(){Summary=$"Go to {a}?",Run=gate=>Simple("go to "+a,gate,a.ToString(),()=>{excel.Go(view,a);return "";},_=>$"{a} is selected.")}),
        SheetVerb.Save=>Save(view),SheetVerb.Sheets=>Sheets(job,view),_=>Size(view)};

    (JobReport,Exception?) Simple(string asked,Action gate,string name,Func<string> act,Func<string,string> done,Func<string,JobChange>? change=null)
    {
        var run=new JobRun(asked,gate);string got="";
        if(run.Next(name))
            try{got=act();run.Done(name,change?.Invoke(got));}catch(ChangedAnyway e){run.Failed(name,e.Message,change?.Invoke(got));}catch(InvalidOperationException e){run.Failed(name,e.Message);}
        return (run.Report(r=>r.Stopped?"Stopped. Nothing was changed.":r.Failed>0?r.Items[0].Why:done(got)),run.Reason);
    }
    static Area Clip(Area a,Area to)=>new(Math.Max(a.Row1,to.Row1),Math.Max(a.Col1,to.Col1),Math.Min(a.Row2,to.Row2),Math.Min(a.Col2,to.Col2));
    static bool Real(Area a)=>a.Rows>0 && a.Cols>0;

    /// <summary>The columns whose header fits. An exact name wins over a part of one.</summary>
    static int[] Named(SheetView view,string name)
    {
        string want=FileRequest.Fold(name);string[] words=want.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var all=Enumerable.Range(0,view.Headers.Length).ToArray();
        var exact=all.Where(i=>FileRequest.Fold(view.Headers[i])==want && want!="").ToArray();
        if(exact.Length==0 && words.Length>0)exact=all.Where(i=>view.Headers[i]!="" && words.All(w=>FileRequest.Names(view.Headers[i],w))).ToArray();
        return exact.Select(i=>view.Region.Col1+i).ToArray();
    }
    static string Columns(SheetView view)=>view.HasHeaders?"The columns are "+string.Join(", ",view.Headers.Where(h=>h!="").Take(12).Select(h=>Quote(h,40)))+".":"The first row here doesn’t name the columns, so say a letter, such as “column B”.";
    /// <summary>Turns the words into real cells, or asks. A column means its data, without the header.</summary>
    DirectStep Where(Cells at,SheetView view,Func<Area,DirectStep> then,bool sure=true)
    {
        switch(at.Kind){
            case "cells":return then(at.Area);
            case "selection":
                if(view.Selection is not {} chosen)return DirectStep.Say("Several separate blocks are selected. Select one block, or say the cells, such as “B2 to B9”.");
                if(chosen.Count>Most)chosen=Clip(chosen,view.Used);
                return Real(chosen)?then(chosen):DirectStep.Say("The selected cells are empty.");
            case "table":return then(view.Region);
            case "row":return Clip(at.Area,view.Used) is var row && Real(row)?then(row):DirectStep.Say($"Row {at.Name} is empty.");
            case "column":{
                bool inside=at.Area.Col1>=view.Region.Col1 && at.Area.Col2<=view.Region.Col2;
                var column=Clip(at.Area,inside?view.Data:view.Used);
                return Real(column)?then(column):DirectStep.Say($"Column {at.Name} is empty.");
            }
            default:{
                int[] found=Named(view,at.Name);
                if(found.Length==1)return then(view.Data with{Col1=found[0],Col2=found[0]});
                if(found.Length==0)return sure?DirectStep.Say($"I found no column called {Quote(at.Name)}. {Columns(view)}"):DirectStep.Other;
                return new(){Question="Which column: "+string.Join(", ",found.Select((c,i)=>$"{i+1}. {Quote(view.Headers[c-view.Region.Col1],40)}"))+"?",
                    Choices=found.Select(c=>(view.Headers[c-view.Region.Col1],(Func<DirectStep>)(()=>then(view.Data with{Col1=c,Col2=c})))).ToArray()};
            }
        }
    }

    DirectStep Read(SheetJob job,SheetView view)=>Where(job.At!,view,area=>{
        if(area.Count==1){string one=excel.Texts(view,area)[0][0];return DirectStep.Answer(Empty(one)?$"{area} is empty.":$"{area} is {Quote(one,300)}.");}
        var part=Clip(area,view.Used);
        if(!Real(part))return DirectStep.Answer($"{area} is empty.");
        var shown=part with{Row2=Math.Min(part.Row2,part.Row1+Math.Max(1,40/part.Cols)-1),Col2=Math.Min(part.Col2,part.Col1+19)};
        var rows=excel.Texts(view,shown).Select((r,i)=>$"Row {shown.Row1+i}: {string.Join(", ",r.Select(t=>Empty(t)?"(empty)":Quote(t,40)))}");
        return DirectStep.Answer(string.Join("\n",rows)+(shown==part?"":$"\nThat is the first part of {part}."));
    });
    DirectStep Formula(SheetView view,Area area)
    {
        var cell=area with{Row2=area.Row1,Col2=area.Col1};
        string f=excel.Formulas(view,cell)[0][0];
        return DirectStep.Answer(f.StartsWith('=')?$"The formula in {cell} is {Quote(excel.Spelled(f),300)}.":Empty(f)?$"{cell} is empty.":$"{cell} has no formula. It is {Quote(excel.Texts(view,cell)[0][0],200)}.");
    }
    DirectStep Stat(SheetJob job,SheetView view)=>Where(job.At!,view,area=>{
        string said=job.Text switch{"SUM"=>"sum","AVERAGE"=>"average","MAX"=>"highest value","MIN"=>"lowest value","MEDIAN"=>"median",_=>"number of filled cells"};
        var part=Clip(area,view.Used);
        if(!Real(part))return DirectStep.Say($"{area} is empty.");
        return DirectStep.Answer($"The {said} of {(job.At!.Kind=="header"?Quote(job.At.Name,40)+" ("+area+")":area.ToString())} is {excel.Stat(view,job.Text,part)}."+(view.Filtered?" That includes rows the filter hides.":""));
    },job.At!.Kind!="header");
    DirectStep Size(SheetView view)=>DirectStep.Answer($"{(view.IsTable?"This table":"This data")} is {view.Region}: {view.Data.Rows:N0} rows{(view.HasHeaders?" below the headers":"")} and {view.Region.Cols:N0} columns. {Columns(view)}");
    DirectStep Sheets(SheetJob job,SheetView view)
    {
        string[] names=excel.Names(view);
        if(job.Text=="")return DirectStep.Answer($"{Quote(view.Book)} has {names.Length} sheet{(names.Length==1?"":"s")}: {string.Join(", ",names.Take(20).Select(n=>Quote(n,40)))}.");
        int? at=Array.FindIndex(names,n=>FileRequest.Fold(n)==FileRequest.Fold(job.Text)) is >=0 and var i?i:DirectStep.Pick(job.Text,names);
        if(at is not int found)return DirectStep.Say($"I found no sheet called {Quote(job.Text)}. The sheets are {string.Join(", ",names.Take(20).Select(n=>Quote(n,40)))}.");
        return new(){Summary=$"Go to the sheet {Quote(names[found])}?",Run=gate=>Simple("go to "+Quote(names[found]),gate,Quote(names[found]),()=>{excel.Activate(view,names[found]);return "";},_=>$"The sheet {Quote(names[found])} is in front.")};
    }

    /// <summary>What a spoken value becomes. Anything that could turn into a formula stays text.</summary>
    internal static Entry Value(string s)
    {
        if(s=="@today")return new("date","");
        string plain=Regex.Replace(s.Trim(),@"\s+percent$","%",RegexOptions.IgnoreCase);
        if(Regex.IsMatch(plain,@"^-?(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.\d+)?$") && !Regex.IsMatch(plain,@"^-?0\d"))return new("number",plain.Replace(",",""));
        if(ExcelRequest.Number(plain) is int spoken && !char.IsDigit(plain[0]))return new("number",spoken.ToString(CultureInfo.InvariantCulture));
        if(Regex.Match(plain,"^minus (.+)$",RegexOptions.IgnoreCase) is {Success:true} below && Value(below.Groups[1].Value) is {Kind:"number"} n)return new("number","-"+n.Text);
        if(Regex.IsMatch(plain,@"^-?\d+(?:\.\d+)?%$"))return new("typed",plain);
        // A leading zero is part of a code or a phone number.
        if(plain=="" || plain[0] is '=' or '+' or '-' or '@' or '\'' or '\t' || Regex.IsMatch(plain,@"^0\d"))return new("text",s);
        return new("typed",s);
    }
    /// <summary>
    /// The cell content to write back later. Text that looks like a number, date or formula keeps its apostrophe,
    /// or it would come back as something else.
    /// </summary>
    internal static string Stored(object? value,string formula,bool hasFormula)=>
        hasFormula || value is not string text?formula:text==""?"":Regex.IsMatch(text,@"^[=+\-@'(]|\d|^(?:true|false)$|^#",RegexOptions.IgnoreCase)?"'"+text:text;

    /// <summary>Builds the formula for one cell. Row is set when every row gets its own copy.</summary>
    (string? Formula,DirectStep? Ask) Build(SpokenFormula sum,SheetView view,int? row,Area target)
    {
        if(sum.Literal is {} written)return SpokenFormula.Refuse(written) is {} why?(null,DirectStep.Say(why)):(written,null);
        string f="=";bool inside=false;
        foreach(var (kind,text) in sum.Parts){
            if(kind=="text"){f+=text;inside=text.EndsWith('(');continue;}
            var at=ExcelRequest.At(text,true);
            if(at==null)return (null,DirectStep.Say($"I don’t know which cells {Quote(text)} means."));
            Area area=at.Area;
            if(at.Kind!="cells"){
                DirectStep? problem=null;Area? found=null;
                var step=Where(at,view,a=>{found=a;return DirectStep.Other;});
                if(found==null)problem=step.Choices!=null?DirectStep.Say($"More than one column fits {Quote(text)}. Say the whole name or its letter. {Columns(view)}"):step;
                if(problem!=null)return (null,problem);
                area=found!.Value;
            }
            if(inside || row==null){
                if(!inside && area.Count>1)return (null,DirectStep.Say($"{Quote(text)} is {Cells(area.Count)}. Say one cell, or “the sum of” it."));
                if(area.Row1<=target.Row2 && area.Row2>=target.Row1 && area.Col1<=target.Col2 && area.Col2>=target.Col1)return (null,DirectStep.Say($"{target} is part of {area}, so the formula would count itself. Pick a cell outside it."));
                f+=inside && row!=null?Fixed(area):area.ToString();
            }
            // A single cell in a column formula, such as a tax rate, stays the same in every row.
            else if(at.Kind=="cells")f+=Fixed(area);
            else{
                if(area.Cols!=1)return (null,DirectStep.Say("Use one column at a time in a formula."));
                if(area.Col1>=target.Col1 && area.Col1<=target.Col2)return (null,DirectStep.Say("A column can’t be calculated from itself."));
                f+=Area.Cell(row.Value,area.Col1);
            }
            inside=false;
        }
        return (f,null);
    }
    static string Fixed(Area a)=>Regex.Replace(a.ToString(),"([A-Z]+)([0-9]+)","$$$1$$$2");

    static string To(SheetView view,Area area)=>view.Sheet+"!"+area;
    /// <summary>
    /// Asks when something would be replaced. The yes counts only for what was there when it was asked.
    /// </summary>
    DirectStep Change(SheetView view,Area area,string asked,string summary,string button,Func<JobRun,string[][],string> act)
    {
        if(area.Count>Most)return DirectStep.Say($"{area} is {Cells(area.Count)}. I change up to {Most:N0} at a time, so the old ones can be kept.");
        if(excel.Blocked(view,area) is {} why)return DirectStep.Say(why);
        var before=excel.Formulas(view,area);
        int full=before.Sum(r=>r.Count(c=>!Empty(c)));
        string? question=null;
        if(full>0)question=area.Count==1?$"{area} already has {(before[0][0].StartsWith('=')?"the formula "+Quote(excel.Spelled(before[0][0])):Quote(excel.Texts(view,area)[0][0]))}. {summary}":
            $"{Cells(full)} in {area} already {(full==1?"has":"have")} something in {(full==1?"it":"them")}. {summary}";
        return new(){Question=question,Summary=summary,Button=button,Run=gate=>{
            var run=new JobRun(asked,gate);string text="";
            if(run.Next(area.ToString())){
                try{
                    if(!Alike(excel.Formulas(view,area),before))run.Skipped(area.ToString(),"the cells changed after I looked");
                    else text=act(run,before);
                }catch(InvalidOperationException e){run.Failed(area.ToString(),e.Message.TrimEnd('.'));}
            }
            return (run.Report(r=>Tell(r,text)),run.Reason);
        }};
    }
    static bool Alike(string[][] a,string[][] b)=>a.Length==b.Length && a.Zip(b).All(p=>p.First.SequenceEqual(p.Second));
    static string Tell(JobReport r,string done)
    {
        string text=r.Stopped?"Stopped. ":"";
        if(r.Done>0)text+=(done!=""?done:"Changed "+string.Join(", ",r.Items.Where(i=>i.State==JobState.Done).Take(5).Select(i=>i.Name))+(r.Done>5?$" and {r.Done-5} more":"")+".")+" ";
        // Excel can turn busy between a change and the check of it.
        else if(r.Changes.Length==0)text+="Nothing was changed. ";
        foreach(var group in r.Items.Where(i=>i.State!=JobState.Done).GroupBy(i=>i.Why))text+=$"{string.Join(", ",group.Take(5).Select(i=>i.Name))}{(group.Count()>5?$" and {group.Count()-5} more":"")}: {group.Key}. ";
        return text.Trim();
    }
    /// <summary>Puts one entry in, then looks at what is really there. A result that breaks a rule is taken back.</summary>
    bool Put(JobRun run,SheetView view,Area area,Entry entry,string[][] before,string kind="cells")
    {
        looks=excel.Looks(view,area);excel.Put(view,area,entry);
        return Checked(run,view,area,kind,before,after=>Judge(view,area,entry,after),"so I put the old content back");
    }
    string? Judge(SheetView view,Area area,Entry entry,string[][] after)
    {
        if(entry.Kind=="formula" && !after[0][0].StartsWith('='))return "the cell is set to show text, so the formula would not calculate";
        if(excel.BreaksRule(view,area))return "a rule on that cell doesn’t allow it";
        return entry.Text!="" && after.Any(r=>r.Any(Empty))?excel.Program+" didn’t take it":null;
    }
    // Read right before each change, because the change itself can give the cells another look.
    SheetLook[] looks=[];
    /// <summary>
    /// The cells are different from here on. Whatever goes wrong in the check, the report says that they changed
    /// and keeps the old ones.
    /// </summary>
    bool Checked(JobRun run,SheetView view,Area area,string kind,string[][] before,Func<string[][],string?> judge,string taken)
    {
        string name=area.ToString();
        var change=new JobChange(kind,view.Key,To(view,area),before){Looks=looks};
        try{
            var after=excel.Formulas(view,area);
            change=change with{After=after};
            if(judge(after) is {} wrong){excel.PutBack(view,area,before);excel.Dress(view,looks);run.Failed(name,wrong+", "+taken);return false;}
            run.Done(name,change);
            return true;
        }catch(InvalidOperationException e){run.Failed(name,"it did change, but I couldn’t check it. "+e.Message.TrimEnd('.'),change);return false;}
    }
    /// <summary>What a cell shows, for the reply. Null when Excel is too busy to say, which is no reason to call the job failed.</summary>
    string? Shown(SheetView view,Area cell){try{return excel.Texts(view,cell with{Row2=cell.Row1,Col2=cell.Col1})[0][0];}catch(InvalidOperationException){return null;}}
    static DirectStep HiddenRows=>DirectStep.Say("A filter hides some rows, and they would change too. Say “clear the filter” first.");
    static string[][] Slice(string[][] rows,Area all,Area part)=>rows.Skip(part.Row1-all.Row1).Take(part.Rows).Select(r=>r.Skip(part.Col1-all.Col1).Take(part.Cols).ToArray()).ToArray();
    static IEnumerable<Area> Blocks(Area a){int rows=Math.Max(1,Block/a.Cols);for(int r=a.Row1;r<=a.Row2;r+=rows)yield return a with{Row1=r,Row2=Math.Min(a.Row2,r+rows-1)};}
    string Result(SheetView view,Area area)
    {
        if(Shown(view,area) is not {} text)return "";
        return text.StartsWith('#') && !text.StartsWith("##")?$" It shows {Quote(text)}, so something in it doesn’t work out.":$" {(area.Count==1?"It shows":"The first one shows")} {Quote(text)}.";
    }

    DirectStep Write(SheetJob job,SheetView view)=>Where(job.At!,view,area=>{
        if(job.At!.Kind=="selection" && area.Count>1 && job.Values.Length<=1 && job.Sum==null)area=view.Selection!.Value;
        if(view.Filtered && area.Rows>1)return HiddenRows;
        if(job.Sum is {} sum){
            var (formula,ask)=Build(sum,view,null,area);
            if(ask!=null)return ask;
            string what=$"Put the formula {Quote(formula!,120)} in {area}?";
            return Change(view,area,$"put a formula in {area}",what,"Write",(run,before)=>Put(run,view,area,new("formula",formula!),before)?$"{area} now has {Quote(formula!,120)}."+Result(view,area):"");
        }
        if(job.Values.Length>1 && job.Values.Length!=area.Count)return DirectStep.Say($"That is {job.Values.Length} values for {Cells(area.Count)}. Say as many values as cells.");
        var entries=job.Values.Select(Value).ToArray();
        string said=entries.Length>1?$"{entries.Length} values":job.Values[0]=="@today"?"today’s date":Quote(job.Values[0]);
        return Change(view,area,$"put {said} in {area}",$"Put {said} in {area}?","Write",(run,before)=>{
            int n=0;
            if(entries.Length==1){
                foreach(var part in Blocks(area)){if(part.Row1!=area.Row1 && !run.Next(part.ToString()))continue;if(Put(run,view,part,entries[0],Slice(before,area,part)))n+=(int)part.Count;}
            }
            else for(int i=0;i<entries.Length;i++){
                int row=area.Row1+i/area.Cols,col=area.Col1+i%area.Cols;var cell=new Area(row,col,row,col);
                if(i>0 && !run.Next(cell.ToString()))continue;
                if(Put(run,view,cell,entries[i],Slice(before,area,cell)))n++;
            }
            return n==0?"":area.Count==1?Shown(view,area) is {} now?$"{area} is now {Quote(now)}.":$"{area} is changed.":$"Filled {Cells(n)} in {area}.";
        });
    });
    DirectStep Column(SheetJob job,SheetView view)
    {
        if(view.Filtered)return DirectStep.Say("A filter hides some rows. Say “clear the filter” first, so every row gets the formula.");
        if(view.Region.Count<2)return DirectStep.Say("Click in the table first, so I know which rows to fill.");
        DirectStep At(Area column)
        {
            if(column.Cols!=1)return DirectStep.Say("I fill one column at a time.");
            column=view.Data with{Col1=column.Col1,Col2=column.Col1};
            return FillFormula(view,column,job.Sum!);
        }
        // A column just outside the table is still that column, beside the same rows.
        return job.At!.Kind=="column"?At(job.At.Area):Where(job.At,view,At);
    }
    DirectStep FillFormula(SheetView view,Area column,SpokenFormula sum)
    {
        var (formula,ask)=Build(sum,view,column.Row1,column);
        if(ask!=null)return ask;
        return Change(view,column,$"fill {column} with a formula",$"Fill {column} with {Quote(formula!,120)}, adjusted for each row?","Fill",(run,before)=>Pour(run,view,column,formula!,before));
    }
    string Pour(JobRun run,SheetView view,Area column,string formula,string[][] before)
    {
        int n=0;Area first=column with{Row2=column.Row1};
        foreach(var part in Blocks(column)){
            if(part.Row1!=column.Row1 && !run.Next(part.ToString()))continue;
            // Excel moves the row numbers along when one formula goes into several rows.
            if(Put(run,view,part,new("formula",part.Row1==column.Row1?formula:Shift(formula,part.Row1-column.Row1)),Slice(before,column,part)))n+=part.Rows;
        }
        return n==0?"":$"Filled {Cells(n)} in {column} with {Quote(formula,120)}, adjusted for each row."+Result(view,first);
    }
    /// <summary>The same formula some rows further down. Text in quotes and $ rows stay.</summary>
    internal static string Shift(string formula,int rows)=>Regex.Replace(formula,"\"(?:[^\"]|\"\")*\"|(?<![A-Za-z0-9_.])(\\$?[A-Za-z]{1,3})(\\d{1,7})(?![A-Za-z0-9_(.])",
        m=>m.Groups[1].Success?m.Groups[1].Value+(int.Parse(m.Groups[2].Value)+rows):m.Value);

    DirectStep Clear(SheetJob job,SheetView view)=>Where(job.At!,view,area=>{
        area=Clip(area,view.Used);
        if(!Real(area) || excel.Formulas(view,area).All(r=>r.All(Empty)))return DirectStep.Answer("Those cells are already empty.");
        if(view.Filtered && area.Rows>1)return HiddenRows;
        string kept=job.At!.Kind is "column" or "header" && view.HasHeaders && area.Row1==view.Data.Row1?" The header stays.":"";
        return Change(view,area,"clear "+area,$"Clear {(area.Count==1?"it":area.ToString())}?{kept}","Clear",(run,before)=>{
            int n=0;
            foreach(var part in Blocks(area)){
                if(part.Row1!=area.Row1 && !run.Next(part.ToString()))continue;
                looks=excel.Looks(view,part);excel.Clear(view,part);
                if(Checked(run,view,part,"clear",Slice(before,area,part),after=>after.Any(r=>r.Any(c=>!Empty(c)))?excel.Program+" kept some of it":null,"so I put the rest back"))n+=(int)part.Count;
            }
            return n==0?"":$"Cleared {Cells(n)} in {area}."+kept;
        });
    });
    DirectStep FillDown(SheetJob job,SheetView view)=>Where(job.At!,view,area=>{
        if(view.Filtered)return DirectStep.Say("A filter hides some rows. Say “clear the filter” first, so every row gets the value.");
        var top=area with{Row2=area.Row1};
        if(excel.Formulas(view,top)[0].All(Empty))return DirectStep.Say($"{top} is empty, so there is nothing to fill down.");
        int end=job.End>0?job.End:area.Rows>1?area.Row2:view.Region.Row2;
        if(end<=top.Row1)return DirectStep.Say(job.End>0?$"Row {end} is not below {top}.":$"There are no more rows of data below {top}. Say how far, such as “down to row 20”.");
        var all=top with{Row2=end};var rest=all with{Row1=top.Row1+1};
        return Change(view,rest,$"fill {top} down to row {end}",$"Fill {top} down to row {end}?","Fill",(run,before)=>{
            int n=0;
            foreach(var part in Blocks(rest)){
                if(part.Row1!=rest.Row1 && !run.Next(part.ToString()))continue;
                // Each block continues from the row above it, which already has the formula.
                looks=excel.Looks(view,part);excel.CopyDown(view,top with{Row1=part.Row1-1,Row2=part.Row1-1},part with{Row1=part.Row1-1});
                if(Checked(run,view,part,"cells",Slice(before,rest,part),_=>null,""))n+=(int)part.Count;
                // The next block copies the row above it, so it needs this one.
                else break;
            }
            return n==0?"":$"Filled {Cells(n)} below {top}."+Result(view,rest with{Row1=rest.Row2});
        });
    });

    DirectStep AddColumn(SheetJob job,SheetView view)
    {
        if(view.Region.Count<2)return DirectStep.Say("Click in the table first, so I know where the column goes.");
        if(Named(view,job.Text).Any(c=>FileRequest.Fold(view.Headers[c-view.Region.Col1])==FileRequest.Fold(job.Text)))return DirectStep.Say($"There is already a column called {Quote(job.Text)}.");
        if(job.Sum!=null && view.Filtered)return DirectStep.Say("A filter hides some rows. Say “clear the filter” first, so every row gets the formula.");
        if(!view.HasHeaders)return DirectStep.Say("The first row here doesn’t name the columns, so a new name would land in the data. Add a header row first.");
        int col=view.Region.Col2+1;
        if(col>Area.MaxCol)return DirectStep.Say("There is no room for another column.");
        var room=view.Region with{Col1=col,Col2=col};var data=view.Data with{Col1=col,Col2=col};var head=room with{Row2=room.Row1};
        string? formula=null;
        if(job.Sum is {} sum){var (built,ask)=Build(sum,view,data.Row1,data);if(ask!=null)return ask;formula=built;}
        if(data.Count>Most)return DirectStep.Say($"That is {Cells(data.Count)}. I change up to {Most:N0} at a time.");
        // A real table makes room for itself. Plain cells do not, so what is there must not be written over.
        if(!view.IsTable && excel.Formulas(view,room).Any(r=>r.Any(c=>!Empty(c))))return DirectStep.Say($"Column {Area.Letters(col)}, right of the data, isn’t empty. Clear it or choose another place.");
        if(excel.Blocked(view,room) is {} why)return DirectStep.Say(why);
        string text=$"Add a column called {Quote(job.Text)}{(formula==null?"":" with "+Quote(formula,120)+" in each row")}?";
        return new(){Summary=text,Button="Add",Run=gate=>{
            var run=new JobRun("add a column called "+Quote(job.Text),gate);string said="";
            if(run.Next(Quote(job.Text)))try{
                if(view.IsTable){
                    int made=excel.AddColumn(view,job.Text);
                    if(made!=col)throw new InvalidOperationException(excel.Program+" put the column in another place, so I stopped. Please check it");
                    run.Done(Quote(job.Text),new("table-column",view.Key,To(view,room)));
                }
                else{
                    var blank=excel.Formulas(view,head);
                    if(!Empty(blank[0][0]))throw new InvalidOperationException("the cells changed after I looked");
                    if(!Put(run,view,head,new("text",job.Text),blank))goto end;
                }
                said=$"Added the column {Quote(job.Text)}.";
                if(formula!=null && run.Next(data.ToString()))said+=" "+Pour(run,view,data,formula,excel.Formulas(view,data));
            }catch(ChangedAnyway e){run.Failed(Quote(job.Text),e.Message.TrimEnd('.'),new("table-column",view.Key,To(view,room)));}
            catch(InvalidOperationException e){run.Failed(Quote(job.Text),e.Message.TrimEnd('.'));}
            end:
            return (run.Report(r=>Tell(r,said)),run.Reason);
        }};
    }
    DirectStep AddRow(SheetJob job,SheetView view)
    {
        if(view.Region.Count<2)return DirectStep.Say("Click in the table first, so I know where the row goes.");
        if(view.Filtered)return DirectStep.Say("A filter hides some rows. Say “clear the filter” first.");
        if(job.Values.Length>view.Region.Cols)return DirectStep.Say($"That is {job.Values.Length} values, and there are {view.Region.Cols} columns. {Columns(view)}");
        int next=view.Region.Row2+1;
        if(next>Area.MaxRow)return DirectStep.Say("There is no room for another row.");
        var room=view.Region with{Row1=next,Row2=next};
        if(!view.IsTable && excel.Formulas(view,room)[0].Any(c=>!Empty(c)))return DirectStep.Say($"Row {next}, below the data, isn’t empty.");
        if(excel.Blocked(view,room) is {} why)return DirectStep.Say(why);
        var pairs=job.Values.Select((v,i)=>(view.HasHeaders && view.Headers[i]!=""?view.Headers[i]+": ":"")+v);
        string text=$"Add a row with {string.Join(", ",pairs.Select(p=>Quote(p,40)))}?";
        return new(){Summary=text,Button="Add",Run=gate=>{
            var run=new JobRun("add a row",gate);string said="";
            if(run.Next("row "+next))try{
                int row=next;
                if(view.IsTable){row=excel.AddRow(view);run.Done("row "+row,new("table-row",view.Key,To(view,room with{Row1=row,Row2=row})));}
                for(int i=0;i<job.Values.Length;i++){
                    var cell=new Area(row,view.Region.Col1+i,row,view.Region.Col1+i);
                    if(i>0 && !run.Next(cell.ToString()))continue;
                    Put(run,view,cell,Value(job.Values[i]),excel.Formulas(view,cell));
                }
                said=$"Added row {row}: {string.Join(", ",excel.Texts(view,room with{Row1=row,Row2=row,Col2=room.Col1+job.Values.Length-1})[0].Select(t=>Quote(t,40)))}.";
            }catch(ChangedAnyway e){run.Failed("row "+next,e.Message.TrimEnd('.'),new("table-row",view.Key,To(view,room)));}
            catch(InvalidOperationException e){run.Failed("row "+next,e.Message.TrimEnd('.'));}
            return (run.Report(r=>Tell(r,said)),run.Reason);
        }};
    }
    DirectStep Table(SheetJob job,SheetView view)=>Where(job.At!,view,area=>{
        if(area.Count==1)area=view.Region;
        area=Clip(area,view.Used);
        if(!Real(area) || area.Count<2)return DirectStep.Say("Click in the data first, so I know what goes in the table.");
        if(view.IsTable && view.Region.Has(area.Row1,area.Col1))return DirectStep.Answer($"{view.Region} is already a table.");
        if(excel.Blocked(view,area) is {} why)return DirectStep.Say(why);
        bool headers=view.HasHeaders && area.Row1==view.Region.Row1;
        // Without headers Excel adds a row of its own and moves the data down.
        string text=$"Make {area} a table{(headers?"":", with a new header row on top")}?";
        return new(){Summary=text,Question=headers?null:text,Button="Make table",Run=gate=>Simple("make a table",gate,area.ToString(),()=>{excel.MakeTable(view,area,headers);return "";},_=>$"{area} is now a table.",_=>new("table",view.Key,To(view,area)))};
    });

    DirectStep Sort(SheetJob job,SheetView view)
    {
        if(view.Data.Rows<2)return DirectStep.Say("Click in the data first, so I know what to sort.");
        DirectStep By(Area column)
        {
            if(column.Cols!=1 || column.Col1<view.Region.Col1 || column.Col1>view.Region.Col2)return DirectStep.Say($"That column isn’t part of the data in {view.Region}.");
            if(excel.Blocked(view,view.Region) is {} why)return DirectStep.Say(why);
            bool down=job.Down??false,keep=view.Data.Count<=Most;
            string name=view.HasHeaders && view.Headers[column.Col1-view.Region.Col1] is {Length:>0} h?Quote(h,40):"column "+Area.Letters(column.Col1);
            string order=down?"highest or Z first":"lowest or A first",text=$"Sort {view.Data.Rows:N0} rows by {name}, {order}?";
            return new(){Summary=text,Question=keep?null:text+" There are too many cells to keep a copy of the old order.",Button="Sort",Run=gate=>{
                var run=new JobRun($"sort by {name}",gate);string area=view.Data.ToString();
                if(run.Next(area))try{
                    var before=keep?excel.Formulas(view,view.Data):null;
                    looks=keep?excel.Looks(view,view.Data):[];excel.Sort(view,column.Col1,down);
                    if(keep)Checked(run,view,view.Data,"sort",before!,_=>null,"");
                    else run.Done(area,new("sort",view.Key,To(view,view.Data)));
                }catch(InvalidOperationException e){run.Failed(area,e.Message.TrimEnd('.'));}
                return (run.Report(r=>Tell(r,view.Filtered?$"Sorted by {name}, {order}. Rows that the filter hides may have stayed where they were.":$"Sorted {view.Data.Rows:N0} rows by {name}, {order}. Each row stayed together.")),run.Reason);
            }};
        }
        return job.At!.Kind=="column"?By(new(view.Data.Row1,job.At.Area.Col1,view.Data.Row2,job.At.Area.Col2)):Where(job.At,view,By);
    }
    DirectStep Filter(SheetJob job,SheetView view)
    {
        if(!view.HasHeaders || view.Data.Rows<2)return job.At!.Kind=="column"?DirectStep.Say("Click in a list with headers first, so I know what to filter."):DirectStep.Other;
        DirectStep By(Area column)
        {
            if(column.Cols!=1 || column.Col1<view.Region.Col1 || column.Col1>view.Region.Col2)return DirectStep.Say($"That column isn’t part of the data in {view.Region}.");
            string value=job.Test is "*" or "^" or "=" or "<>"?Regex.Replace(job.Text,@"[~*?]","~$0"):job.Text;
            string criterion=job.Test switch{"*"=>"=*"+value+"*","^"=>"="+value+"*",_=>job.Test+value};
            string name=Quote(view.Headers[column.Col1-view.Region.Col1],40),test=job.Test switch{"="=>"is","<>"=>"is not",">"=>"is over","<"=>"is under",">="=>"is at least","<="=>"is at most","*"=>"contains",_=>"starts with"};
            string text=$"Show only rows where {name} {test} {Quote(job.Text)}?";
            return new(){Summary=text,Button="Filter",Run=gate=>Simple("filter by "+name,gate,view.Region.ToString(),()=>excel.Filter(view,column.Col1,criterion).ToString(CultureInfo.InvariantCulture),
                n=>$"Showing {n} of {view.Data.Rows:N0} rows, where {name} {test} {Quote(job.Text)}. The others are hidden, not deleted.",_=>new("filter",view.Key,To(view,view.Region)))};
        }
        return Where(job.At!,view,By,false);
    }
    DirectStep Unfilter(SheetView view)=>!view.Filtered?DirectStep.Answer("No filter is hiding rows on this sheet."):
        new(){Summary="Clear the filter?",Button="Clear",Run=gate=>Simple("clear the filter",gate,view.Region.ToString(),()=>{excel.Unfilter(view);return "";},_=>"The filter is off. All rows are showing.",_=>new("filter",view.Key,To(view,view.Region)))};
    DirectStep Save(SheetView view)
    {
        if(view.Path=="")return DirectStep.Say($"{Quote(view.Book)} has never been saved, so it needs a name and a place. Press Ctrl+S in {excel.Program} to choose them.");
        if(view.ReadOnly)return DirectStep.Say($"{Quote(view.Book)} is open as read-only, so I can’t save over it. Use Save As in {excel.Program}.");
        return new(){Summary=$"Save {Quote(view.Book)}?",Button="Save",Run=gate=>Simple("save "+Quote(view.Book),gate,Quote(view.Book),()=>{excel.Save(view);return "";},_=>$"Saved {Quote(view.Book)}.")};
    }

    /// <summary>Writes the old cells back, but only when nothing changed them since. Null when it worked.</summary>
    internal static string? PutBack(ISheets excel,JobChange change)
    {
        using var all=excel.Together();
        if(change.Kind is not ("cells" or "clear" or "sort") || change.Before is not {} before)return "I kept no copy of the old cells";
        if(change.After is not {} after)return excel.Program+" was busy right after that change, so I can’t tell my change from a later one";
        int at=change.To.LastIndexOf('!');
        if(at<1 || Area.Parse(change.To[(at+1)..]) is not {} area)return "I don’t know which cells they were";
        if(excel.Missing() is {} missing)return missing.TrimEnd('.');
        if(excel.Find(change.From,change.To[..at]) is not {} view)return "that workbook isn’t open";
        if(excel.Blocked(view,area) is {} why)return why.TrimEnd('.');
        if(!Alike(excel.Formulas(view,area),after))return "the cells changed since then";
        excel.PutBack(view,area,before);excel.Dress(view,change.Looks);
        return Alike(excel.Formulas(view,area),before)?null:excel.Program+" didn’t take the old cells back";
    }
}
