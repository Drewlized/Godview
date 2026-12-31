using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace DrewOrbit;

internal enum SheetKey{Last,Delete,Undo,Redo,Fill}
/// <summary>A sheet that is open on a page in the browser. It has no way in for other programs, so this is what a person can do there.</summary>
internal interface ISheetPage
{
    nint Window{get;}
    string Book{get;}
    /// <summary>The address of the file and its sheet, without anything else.</summary>
    string Key{get;}
    /// <summary>What the box beside the formula says: "B2" or "A1:C5".</summary>
    string At{get;}
    /// <summary>Selects these cells and waits until the page says so. False when they aren't there.</summary>
    bool Go(string cells);
    /// <summary>The selected cells as the page copies them, in HTML.</summary>
    string Copy();
    void Paste(string text);
    void Press(SheetKey key);
    /// <summary>What the line above the sheet shows for the cell with the cursor.</summary>
    string Bar();
    /// <summary>Holds the person's own clipboard, and gives it back at the end.</summary>
    IDisposable Hold();
}

/// <summary>
/// Google Sheets in the browser, for the same jobs as Excel. It reads by copying, writes by pasting, and undoes with the page's own
/// undo, which also brings back formulas and looks. Each change is read back.
/// </summary>
internal sealed class GoogleSheet(Func<string?,ISheetPage?> find):ISheets
{
    internal const int Largest=200000;
    static readonly Regex Address=new(@"^(?:https://)?docs\.google\.com/spreadsheets/(?:u/\d+/)?d/(?<file>[\w-]{20,})/edit\b[^#]*(?:#(?:.*&)?gid=(?<sheet>\d+))?",RegexOptions.CultureInvariant);
    /// <summary>The file and the sheet in an address, or "" when it is no open sheet.</summary>
    internal static string KeyOf(string address)=>Address.Match(address) is {Success:true} m?$"https://docs.google.com/spreadsheets/d/{m.Groups["file"].Value}#gid={(m.Groups["sheet"].Success?m.Groups["sheet"].Value:"0")}":"";
    internal static bool Mine(string book)=>book.StartsWith("https://docs.google.com/spreadsheets/d/",StringComparison.Ordinal);
    public string Program=>"Google Sheets";
    public string? Missing()=>!Here(null)?"The sheet isn’t in front in your browser. Open it there, then ask again.":null;
    public string? Instead(SheetVerb verb)=>verb switch{
        SheetVerb.Save=>"Google Sheets saves every change by itself.",
        // These need the page's own menus, and other parts of GODVIEW can use those.
        SheetVerb.Sort or SheetVerb.Filter or SheetVerb.Unfilter or SheetVerb.Table or SheetVerb.Sheets or SheetVerb.New=>"",_=>null};

    static InvalidOperationException No(string why)=>new(why);
    /// <summary>Works on the page, and puts the cursor and the clipboard back.</summary>
    T On<T>(string? key,Func<ISheetPage,T> work,bool back=true)
    {
        if(together!=null){
            Here(key);
            if(open==null)throw No("that sheet is no longer open in the browser");
            if(key==null || open.Key==key){if(!back)together.Stay=true;return work(open);}
        }
        var page=find(key)??throw No("that sheet is no longer open in the browser");
        using var held=page.Hold();string was=page.At;
        try{return work(page);}
        finally{if(back && was!="")try{if(page.At!=was)page.Go(was);}catch(Exception e)when(e is InvalidOperationException or OperationCanceledException){/* The person has the page now. */}}
    }
    // Going back to the person's cell and giving back their clipboard takes longer than the work, so for one job it happens once.
    Group? together;ISheetPage? open;
    sealed class Group(Action end):IDisposable
    {
        IDisposable? held;ISheetPage? page;string was="";internal bool Stay;
        internal void Take(ISheetPage one){page=one;held=one.Hold();was=one.At;}
        public void Dispose()
        {
            end();
            try{if(page!=null && !Stay && was!="" && page.At!=was)page.Go(was);}catch(Exception e)when(e is InvalidOperationException or OperationCanceledException){/* The person has the page now. */}finally{held?.Dispose();}
        }
    }
    public IDisposable? Together()=>together!=null?null:together=new(()=>{together=null;open=null;});
    bool Here(string? key)
    {
        if(open!=null && (key==null || open.Key==key))return true;
        var page=find(key);
        if(page!=null && together!=null && open==null){open=page;together.Take(page);}
        return page!=null;
    }
    static void Go(ISheetPage page,Area area){if(!page.Go(area.ToString()))throw No($"{area} isn’t on this sheet");}

    // ---- Reading
    sealed record Copied(string[][] Cells,bool Merged);
    static string Plain(string html)=>WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html,@"<br\s*/?>","\n",RegexOptions.IgnoreCase),"<[^>]*>","")).Replace("\u00a0"," ");
    /// <summary>The cells in what the page copied. One cell comes without a table.</summary>
    static Copied Parse(string html)
    {
        html=Regex.Replace(html,@"^.*?<!--StartFragment-->|<!--EndFragment-->.*$|<style\b.*?</style>|<meta\b[^>]*>","",RegexOptions.Singleline|RegexOptions.IgnoreCase);
        if(!Regex.IsMatch(html,@"<table\b",RegexOptions.IgnoreCase))return new([[Plain(html).TrimEnd('\r','\n')]],false);
        var rows=new List<List<string?>>();bool merged=false;int at=0;
        foreach(Match row in Regex.Matches(html,@"<tr\b[^>]*>(.*?)</tr>",RegexOptions.Singleline|RegexOptions.IgnoreCase)){
            while(rows.Count<=at)rows.Add([]);
            int col=0;
            foreach(Match cell in Regex.Matches(row.Groups[1].Value,@"<t[dh]\b([^>]*)>(.*?)</t[dh]>",RegexOptions.Singleline|RegexOptions.IgnoreCase)){
                int Span(string name)=>Regex.Match(cell.Groups[1].Value,name+"\\s*=\\s*\"?(\\d+)",RegexOptions.IgnoreCase) is {Success:true} m?Math.Clamp(int.Parse(m.Groups[1].Value),1,1000):1;
                int wide=Span("colspan"),high=Span("rowspan");merged|=wide>1 || high>1;
                while(col<rows[at].Count && rows[at][col]!=null)col++;
                for(int r=0;r<high;r++){
                    while(rows.Count<=at+r)rows.Add([]);
                    for(int c=0;c<wide;c++){while(rows[at+r].Count<=col+c)rows[at+r].Add(null);rows[at+r][col+c]=r==0 && c==0?Plain(cell.Groups[2].Value):"";}
                }
                col+=wide;
            }
            at++;
        }
        return new(rows.Select(r=>r.Select(c=>c??"").ToArray()).ToArray(),merged);
    }
    static Copied Look(ISheetPage page,Area area)
    {
        Go(page,area);
        var got=Parse(page.Copy());
        // Rows that a filter hides are left out of a copy, and then nobody can tell which row is which.
        if(got.Cells.Length!=area.Rows || got.Cells.Any(r=>r.Length!=area.Cols))throw No("some rows or columns here are hidden, so I can’t tell the cells apart. Clear the filter first");
        return got;
    }
    static string[][] Cells(ISheetPage page,Area area)
    {
        var cells=Look(page,area).Cells;
        // The formula is only in the line above the sheet, one cell at a time. The first one stands for its block.
        if(cells[0][0]!="" || area.Count==1){Go(page,area with{Row2=area.Row1,Col2=area.Col1});if(page.Bar() is {} bar && bar.StartsWith('='))cells[0][0]=bar;}
        return cells;
    }
    static Area? Parsed(string at)=>Area.Parse(at.Contains('!')?at[(at.LastIndexOf('!')+1)..]:at);

    public SheetView[] Open()=>!Here(null)?[]:[On(null,See)];
    public SheetView? Find(string book,string sheet)=>!Here(book)?null:On(book,See);
    static SheetView See(ISheetPage page)
    {
        var chosen=Parsed(page.At);
        page.Press(SheetKey.Last);
        var last=Parsed(page.At)??throw No("I can’t see how large this sheet is");
        Area grid=new(1,1,last.Row2,last.Col2);
        if(grid.Count>Largest)throw No($"this sheet has {grid.Count:N0} cells, which is too large for me to read here");
        var cells=Look(page,grid).Cells;
        bool Has(int r,int c)=>cells[r-1][c-1]!="";
        int row=0,col=0;for(int r=1;r<=grid.Row2;r++)for(int c=1;c<=grid.Col2;c++)if(Has(r,c)){row=Math.Max(row,r);col=Math.Max(col,c);}
        Area used=row==0?new(1,1,1,1):new(1,1,row,col);
        Area active=chosen is {} s?new(s.Row1,s.Col1,s.Row1,s.Col1):new(1,1,1,1),region=active;
        // As far as cells with something in them touch each other.
        for(bool more=true;more;){
            more=false;
            foreach(var next in new[]{region with{Row1=region.Row1-1},region with{Col1=region.Col1-1},region with{Row2=region.Row2+1},region with{Col2=region.Col2+1}}){
                if(next.Row1<1 || next.Col1<1 || next.Row2>grid.Row2 || next.Col2>grid.Col2)continue;
                bool filled=false;
                for(int r=next.Row1;r<=next.Row2 && !filled;r++)for(int c=next.Col1;c<=next.Col2 && !filled;c++)filled=!region.Has(r,c) && Has(r,c);
                if(filled){region=next;more=true;}
            }
        }
        // An empty edge, such as the cell under a list where the cursor waits, is no part of the list.
        bool Blank(Area a){for(int r=a.Row1;r<=a.Row2;r++)for(int c=a.Col1;c<=a.Col2;c++)if(Has(r,c))return false;return true;}
        while(region.Rows>1 && Blank(region with{Row2=region.Row1}))region=region with{Row1=region.Row1+1};
        while(region.Rows>1 && Blank(region with{Row1=region.Row2}))region=region with{Row2=region.Row2-1};
        while(region.Cols>1 && Blank(region with{Col2=region.Col1}))region=region with{Col1=region.Col1+1};
        while(region.Cols>1 && Blank(region with{Col1=region.Col2}))region=region with{Col2=region.Col2-1};
        if(region.Count<2)region=used;
        object?[][] top=Enumerable.Range(region.Row1,Math.Min(2,region.Rows)).Select(r=>Enumerable.Range(region.Col1,Math.Min(region.Cols,200)).Select(c=>cells[r-1][c-1] is var t && t==""?null:Number(t,'.') is {} n?n:(object?)t).ToArray()).ToArray();
        string[] headers=ExcelJobs.Titled(top)?top[0].Select(v=>v?.ToString()??"").ToArray():[];
        return new(page.Window,page.Book,page.Key,"Sheet",active,chosen,region,false,headers,used);
    }
    public string[][] Texts(SheetView view,Area area)=>On(view.Key,p=>Look(p,area).Cells);
    public string[][] Formulas(SheetView view,Area area)=>On(view.Key,p=>Cells(p,area));
    public string? Blocked(SheetView view,Area area)=>On(view.Key,p=>Look(p,area).Merged?"Some of those cells are merged. Unmerge them first.":null);
    public bool BreaksRule(SheetView view,Area area)=>false;

    // ---- Changing
    static string Cell(string text)
    {
        text=Regex.Replace(text,@"[\t\r\n]+"," ");
        return text.Contains('"')?"\""+text.Replace("\"","\"\"")+"\"":text;
    }
    static bool Alike(string[][] a,string[][] b)=>a.Length==b.Length && a.Zip(b).All(p=>p.First.SequenceEqual(p.Second));
    public void Put(SheetView view,Area area,Entry entry)=>On(view.Key,page=>{
        if(entry.Kind=="formula" && area.Cols>1)throw No("I can put a formula into one column at a time here");
        string said=entry.Kind switch{
            // Every language of Google Sheets reads a date in this order.
            "date"=>DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
            // The apostrophe keeps it as it is. It isn't shown.
            "text"=>ExcelJobs.Stored(entry.Text,entry.Text,false),_=>entry.Text};
        var before=Cells(page,area);
        Go(page,area);
        page.Paste(string.Join("\n",Enumerable.Range(0,area.Rows).Select(r=>string.Join("\t",Enumerable.Range(0,area.Cols).Select(_=>Cell(entry.Kind=="formula"?ExcelJobs.Shift(said,r):said))))));
        string[][] after;
        // From here on it may be there. The check that comes next tells what is true, and keeps the old cells.
        try{after=Cells(page,area);}catch(InvalidOperationException){return 0;}
        if(Alike(before,after) && before[0][0]!=entry.Text && before[0][0]!=said && entry.Kind!="date")throw No("Google Sheets didn’t take it. You may only be allowed to look at this sheet");
        string? wrong=null;
        if(entry.Kind=="number"){Go(page,area with{Row2=area.Row1,Col2=area.Col1});string bar=page.Bar();if(bar!="" && bar.Replace(',','.').TrimEnd('%',' ')!=entry.Text.TrimEnd('%',' '))wrong="this sheet writes numbers in another way";}
        else if(entry.Kind=="formula" && Look(page,area with{Row2=area.Row1}).Cells[0][0].StartsWith("#ERROR",StringComparison.Ordinal))wrong="this sheet doesn’t understand that formula";
        if(wrong==null)return 0;
        page.Press(SheetKey.Undo);
        throw No(Alike(Cells(page,area),before)?wrong+", so I put the old content back":wrong+". Press Ctrl+Z in the sheet to take it back");
    });
    public void Clear(SheetView view,Area area)=>On(view.Key,p=>{Go(p,area);p.Press(SheetKey.Delete);return 0;});
    public void CopyDown(SheetView view,Area from,Area all)=>On(view.Key,p=>{Go(p,all);p.Press(SheetKey.Fill);return 0;});
    /// <summary>Only with the page's own undo, one step, and only when that brings back exactly these cells.</summary>
    public void PutBack(SheetView view,Area area,string[][] formulas)=>On(view.Key,page=>{
        // When nothing changed here, the page's undo would take back something of the person's own.
        if(Alike(Cells(page,area),formulas))return 0;
        page.Press(SheetKey.Undo);
        // The step may have been the person's own on another sheet, or have brought back hidden rows. Then the cells can't even be read.
        try{if(Alike(Cells(page,area),formulas))return 0;}catch(InvalidOperationException){}
        page.Press(SheetKey.Redo);
        throw No("something else was changed there since then, or the page was loaded again. Use Ctrl+Z in the sheet");
    });
    public void Go(SheetView view,Area area)=>On(view.Key,p=>{Go(p,area);return 0;},false);

    // ---- Counting
    /// <summary>The number that a cell shows, or null: "$1,250.50", "(30)", "20%". Dot is the sign before the decimals.</summary>
    internal static double? Number(string shown,char dot)
    {
        string s=Regex.Replace(shown.Trim(),@"^(?:[A-Z]{3}|\p{Sc})\s?|\s?(?:[A-Z]{3}|\p{Sc})$","");
        s=Regex.Replace(s,@"^(-?)\p{Sc}\s?","$1").Replace("\u2212","-");
        bool below=s.StartsWith('(') && s.EndsWith(')'),part=s.EndsWith('%');
        s=s.Trim('(',')').TrimEnd('%').Trim();
        string group=dot=='.'?",":@"\.";
        if(!Regex.IsMatch(s,$@"^[-+]?(?:\d{{1,3}}(?:(?:{group}|[ '’])\d{{3}})+|\d+)?(?:{Regex.Escape(dot.ToString())}\d+)?(?:E[-+]?\d+)?$",RegexOptions.IgnoreCase) || !s.Any(char.IsDigit))return null;
        s=Regex.Replace(s,dot=='.'?"[, '’]":@"[. '’]","").Replace(dot,'.');
        return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)?(below?-n:n)/(part?100:1):null;
    }
    public string Stat(SheetView view,string function,Area area)
    {
        var shown=Texts(view,area).SelectMany(r=>r).Where(t=>t!="").ToArray();
        if(function=="COUNTA")return shown.Length.ToString(CultureInfo.InvariantCulture);
        // "1,5" can only be a decimal comma. Without such a cell the dot is the sign.
        bool Decimal(char c)=>shown.Any(t=>Regex.IsMatch(t,$@"\d{Regex.Escape(c.ToString())}(?:\d{{1,2}}|\d{{4,}})(?!\d)") && !Regex.IsMatch(t,@"[A-Za-z:/]{2}|\d[.,/:-]\d+[.,/:-]\d") || Regex.IsMatch(t,c==','?@"\d\.\d{3},\d":@"\d,\d{3}\.\d"));
        char dot=Decimal(',') && !Decimal('.')?',':'.';
        var all=shown.Select(t=>Number(t,dot)).OfType<double>().ToArray();
        if(all.Length==0)throw No("there are no numbers in those cells");
        Array.Sort(all);
        double n=function switch{"SUM"=>all.Sum(),"AVERAGE"=>all.Average(),"MAX"=>all[^1],"MIN"=>all[0],"MEDIAN"=>(all[(all.Length-1)/2]+all[all.Length/2])/2,_=>throw No("I can’t work that out here")};
        return Math.Round(n,6).ToString("0.######",CultureInfo.InvariantCulture);
    }

    // ---- What the page keeps in its own menus. Instead() leaves these to other parts.
    static InvalidOperationException Menu=>No("I can’t do that directly in Google Sheets yet");
    public void Sort(SheetView view,int column,bool down)=>throw Menu;
    public void MakeTable(SheetView view,Area area,bool headers)=>throw Menu;
    public int AddColumn(SheetView view,string name)=>throw Menu;
    public int AddRow(SheetView view)=>throw Menu;
    public int Filter(SheetView view,int column,string criterion)=>throw Menu;
    public void Unfilter(SheetView view)=>throw Menu;
    public string[] Names(SheetView view)=>throw Menu;
    public void Activate(SheetView view,string sheet)=>throw Menu;
    public void Save(SheetView view)=>throw Menu;
    public string New()=>throw Menu;
}
