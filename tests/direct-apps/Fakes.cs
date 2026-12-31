using System.Globalization;
using System.Text.RegularExpressions;
using DrewOrbit;

/// <summary>Folder windows over a real temporary folder. The bin is another temporary folder.</summary>
sealed class FakeExplorer(string root):IExplorer
{
    internal List<ExplorerView> Windows=[];
    internal List<string> Did=[];
    internal HashSet<string> Marked=new();
    internal string? NoBin;
    internal string[]? Shown;
    /// <summary>Fails the way the real one does, once a folder was made.</summary>
    internal string? Unclear;
    public ExplorerView[] Views()=>Unclear!=null && Directory.Exists(Path.Combine(Windows[0].Folder,"Taxes"))?throw new InvalidOperationException(Unclear):Windows.ToArray();
    public string[] Order(ExplorerView view)=>Shown??Directory.GetFileSystemEntries(view.Folder).Order().ToArray();
    public string? Sort(ExplorerView view,string column,bool down){Did.Add($"sort:{column}:{(down?"down":"up")}");return null;}
    public string? Show(ExplorerView view,string how){Did.Add("view:"+how);return null;}
    public void Mark(ExplorerView view,string path,bool on,bool clear){if(clear)Marked.Clear();if(on)Marked.Add(Path.GetFileName(path));else Marked.Remove(Path.GetFileName(path));}
    public void Clear(ExplorerView view)=>Marked.Clear();
    internal bool Nothing;public (string? Why,bool Nothing) Search(ExplorerView view,string words){Did.Add("search:"+Path.GetFileName(view.Folder)+":"+words);return (null,Nothing);}
    internal string From="";public string Searched(ExplorerView view)=>From;
    public string? Properties(ExplorerView view,string? path){Did.Add("properties:"+Path.GetFileName(path??view.Folder));return null;}
    internal string? Shy;
    public string? OpenFolder(string folder){Did.Add("open:"+Path.GetFileName(folder));return Shy;}
    public string? OpenFile(string path){Did.Add("file:"+Path.GetFileName(path));return Shy;}
    public string Recycle(string path)
    {
        if(NoBin!=null)throw new InvalidOperationException(NoBin);
        string to=Path.Combine(root,"bin",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        if(Directory.Exists(path))Directory.Move(path,to);else File.Move(path,to);
        return to;
    }
    public string? Place(string name)=>name is "desktop" or "documents" or "downloads" or "pictures"?Path.Combine(root,char.ToUpper(name[0])+name[1..]):null;
}

/// <summary>A small sheet in memory. It adjusts copied formulas and adds columns, and it calculates nothing else.</summary>
sealed class FakeSheets:ISheets
{
    internal Dictionary<(int Row,int Col),string> At=new();
    internal string? None,Block,Name="Budget.xlsx",Where=@"C:\Users\me\Budget.xlsx",Rule;
    internal Area Active=new(2,1,2,1);internal Area? Chosen=new(2,1,2,1);
    internal bool IsTable,TextCells,ReadOnly,Hidden;internal int Saves,Writes;internal string? Criterion;
    internal List<SheetView> Others=[];
    internal bool Shut;
    /// <summary>Excel turns every question away once something was changed.</summary>
    internal bool BusyAfter;
    T Free<T>(T got)=>BusyAfter && Writes>0?throw new InvalidOperationException("Excel is busy."):got;
    Area Block_()
    {
        int r=1,c=1;while(At.ContainsKey((r+1,1)))r++;while(At.ContainsKey((1,c+1)))c++;return new(1,1,r,c);
    }
    internal void Fill(params string[] rows){for(int r=0;r<rows.Length;r++){var cells=rows[r].Split('|');for(int c=0;c<cells.Length;c++)if(cells[c]!="")At[(r+1,c+1)]=cells[c];}}
    SheetView View()
    {
        var area=Block_();var used=At.Count==0?new Area(1,1,1,1):new Area(1,1,At.Keys.Max(k=>k.Row),At.Keys.Max(k=>k.Col));
        var top=Enumerable.Range(1,area.Cols).Select(c=>At.GetValueOrDefault((1,c),"")).ToArray();
        return new(1,Name!,Where!,"Sheet1",Active,Chosen,area,IsTable,top.All(t=>t!="" && !double.TryParse(t,out _))?top:[],used,Hidden,ReadOnly);
    }
    public string? Missing()=>None;
    internal List<SheetChart> Drawn=[];internal HashSet<int> Folded=[];internal bool NoPicture;internal List<string> Pictures=[];
    /// <summary>A real picture, for programs that look at it.</summary>
    internal byte[]? Drawing;
    public bool[] Showing(SheetView view,Area a)=>Enumerable.Range(a.Row1,a.Rows).Select(r=>!Folded.Contains(r)).ToArray();
    public SheetChart[] Charts(SheetView view)=>Drawn.ToArray();
    public void Picture(SheetView view,SheetChart chart,string path){if(NoPicture)throw new InvalidOperationException("Excel didn’t give me a picture.");if(Drawing!=null)File.WriteAllBytes(path,Drawing);else File.WriteAllText(path,chart.Name);Pictures.Add(path);}
    public string? Stamp(string path)=>File.Exists(path)?new FileInfo(path).Length+" "+File.GetLastWriteTimeUtc(path).Ticks:null;
    public void Pdf(SheetView view,string path,bool replace){if(File.Exists(path) && !replace)throw new InvalidOperationException("taken");File.WriteAllText(path,"%PDF sheet "+Guid.NewGuid());}
    public SheetView[] Open()=>Shut?[]:new[]{View()}.Concat(Others).ToArray();
    public SheetView? Find(string book,string sheet)=>book==Where && sheet=="Sheet1"?View():null;
    public string? Blocked(SheetView view,Area area)=>Block;
    string Get(int r,int c)=>At.GetValueOrDefault((r,c),"");
    static string[][] Grid(Area a,Func<int,int,string> get)=>Enumerable.Range(a.Row1,a.Rows).Select(r=>Enumerable.Range(a.Col1,a.Cols).Select(c=>get(r,c)).ToArray()).ToArray();
    public string[][] Texts(SheetView view,Area area)=>Free(Grid(area,(r,c)=>Get(r,c).TrimStart('\'')));
    public string[][] Formulas(SheetView view,Area area)=>Free(Grid(area,Get));
    static string Move(string f,int down)=>f.StartsWith('=')?ExcelJobs.Shift(f,down):f;
    void Set(int r,int c,string v){Writes++;if(v=="")At.Remove((r,c));else At[(r,c)]=v;}
    public void Put(SheetView view,Area a,Entry e)
    {
        for(int r=a.Row1;r<=a.Row2;r++)for(int c=a.Col1;c<=a.Col2;c++)
            Set(r,c,e.Kind=="date"?"46021":e.Kind=="text"?(Regex.IsMatch(e.Text,@"^[=+\-@']|\d")?"'":"")+e.Text:e.Kind=="formula"?(TextCells?"'":"")+Move(e.Text,r-a.Row1):e.Text);
    }
    public void PutBack(SheetView view,Area a,string[][] f){for(int r=0;r<a.Rows;r++)for(int c=0;c<a.Cols;c++)Set(a.Row1+r,a.Col1+c,f[r][c]);}
    public bool BreaksRule(SheetView view,Area area)=>Rule!=null && Formulas(view,area).Any(r=>r.Contains(Rule));
    public void Clear(SheetView view,Area a)=>PutBack(view,a,Grid(a,(_,_)=>""));
    public void CopyDown(SheetView view,Area from,Area all){for(int r=all.Row1+1;r<=all.Row2;r++)for(int c=from.Col1;c<=from.Col2;c++)Set(r,c,Move(Get(from.Row1,c),r-from.Row1));}
    public string Stat(SheetView view,string fn,Area a)
    {
        var all=Formulas(view,a).SelectMany(r=>r).ToArray();var n=all.Where(v=>double.TryParse(v,out _)).Select(v=>double.Parse(v,CultureInfo.InvariantCulture)).ToArray();
        return (fn switch{"SUM"=>n.Sum(),"AVERAGE"=>n.Average(),"MAX"=>n.Max(),"MIN"=>n.Min(),_=>all.Count(v=>v!="")}).ToString(CultureInfo.InvariantCulture);
    }
    public void Sort(SheetView view,int column,bool down)
    {
        var rows=Formulas(view,view.Data);
        object Key(string[] r)=>r[column-view.Region.Col1];
        var sorted=double.TryParse(rows[0][column-view.Region.Col1],out _)?rows.OrderBy(r=>double.Parse((string)Key(r))):rows.OrderBy(r=>(string)Key(r),StringComparer.OrdinalIgnoreCase);
        var list=sorted.ToArray();if(down)Array.Reverse(list);
        PutBack(view,view.Data,list);
    }
    public void MakeTable(SheetView view,Area area,bool headers)=>IsTable=true;
    public int AddColumn(SheetView view,string name){int c=view.Region.Col2+1;Set(1,c,name);return BusyAfter?throw new ChangedAnyway("The new column is there, but it has no name yet. Excel is busy."):c;}
    public int AddRow(SheetView view)=>view.Region.Row2+1;
    public int Filter(SheetView view,int column,string criterion){Criterion=criterion;Hidden=true;return BusyAfter?throw new ChangedAnyway("The filter is on, but I couldn’t count the rows. Excel is busy."):1;}
    public void Unfilter(SheetView view)=>Hidden=false;
    public void Go(SheetView view,Area area)=>Active=area;
    public string[] Names(SheetView view)=>["Sheet1","Old prices","Summary"];
    public void Activate(SheetView view,string sheet)=>Name=sheet;
    public void Save(SheetView view)=>Saves++;
    public string New()=>"Book2";
}
