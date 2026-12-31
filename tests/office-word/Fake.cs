using DrewOrbit;

/// <summary>One position in the document. The mark at the end of a paragraph carries its style, as in Word.</summary>
sealed class Spot
{
    internal char C;internal double Size=11;internal long Color=-1;internal string Font="Calibri";internal bool Italic,Line;internal int Align;internal string Style="Normal";internal bool Bold,List,Gone,Marked,New;internal int Table;
    internal Spot Copy()=>(Spot)MemberwiseClone();
}
/// <summary>A small document that behaves like Word where the jobs depend on it.</summary>
sealed class FakeDoc(nint window,string name,string path)
{
    internal nint Window=window;internal string Name=name,Path=path,Closed="",Elsewhere="",Numbers="";
    internal bool ReadOnly,Limited,Final,Tracking,Saved;internal int Cursor,Changes,Page=1,Pages=3;
    internal List<Spot> Body=[];internal List<WordNote> Notes=[];internal (int,int) Selected;
    internal string Text=>string.Concat(Body.Select(s=>s.Gone?WordText.Blank:s.C));
    internal FakeDoc Add(string text,string style="Normal",bool bold=false,bool list=false){foreach(char c in text+"\r")Body.Add(new(){C=c,Style=style,Bold=bold,List=list});return this;}
    internal int At(string text)=>Text.IndexOf(text,StringComparison.Ordinal);
    /// <summary>What a person types, with the look of the letter before it.</summary>
    internal void Type(int at,string text){foreach(char c in text)Body.Insert(at++,new(){C=c,Style=Mark(at-1).Style});}
    internal Spot Mark(int at){while(at<Body.Count-1 && Body[at].C is not ('\r' or '\a'))at++;return Body[at];}
    internal string StyleOf(string text)=>Mark(At(text)).Style;
}
sealed class FakeWord:IWord
{
    internal List<FakeDoc> Docs=[];internal string? Absent;internal List<string> Log=[],Groups=[];internal Dictionary<string,string> Files=[];
    /// <summary>Throws the plain error of a busy Word from this change on.</summary>
    internal int BusyAfter=int.MaxValue;internal bool BusyLook;internal bool Stubborn,TwoMarks;internal Action? Before;
    int changes,open,stamps;
    FakeDoc Of(WordView v)=>Docs.FirstOrDefault(d=>d.Window==v.Window && (d.Path==""?d.Name:d.Path)==v.Key)??throw new InvalidOperationException("That document is no longer open.");
    FakeDoc Change(WordView v,string what)
    {
        if(++changes>BusyAfter)throw new InvalidOperationException("Word is busy.");
        Log.Add(what);var d=Of(v);if(d.Limited)throw new InvalidOperationException("Word didn’t allow that here.");d.Saved=false;return d;
    }
    internal void Reset(){changes=0;BusyAfter=int.MaxValue;BusyLook=false;Log.Clear();}
    public string? Missing()=>Absent??(Docs.Count==0?"Word isn’t open.":null);
    public WordView[] Open(){var act=Before;Before=null;act?.Invoke();return Docs.Select(d=>new WordView(d.Window,d.Closed!=""?"":d.Name,d.Path,d.ReadOnly,d.Limited,d.Final,d.Tracking,d.Closed)).ToArray();}
    public WordText Look(WordView v)
    {
        if(BusyLook && changes>0)throw new InvalidOperationException("Word is busy.");
        var d=Of(v);string text=d.Text;var heads=new List<WordHead>();var tables=new List<(int,int)>();
        for(int at=0;at<text.Length;){int end=text.IndexOfAny(['\r','\a'],at);end=end<0?text.Length:end+1;if(d.Body[end-1].Style.StartsWith("Heading "))heads.Add(new(at,end,d.Body[end-1].Style[8]-'0'));at=end;}
        foreach(var t in d.Body.Select((s,i)=>(s,i)).Where(x=>x.s.Table>0).GroupBy(x=>x.s.Table))tables.Add((t.First().i,t.Last().i+1));
        return new(text,heads.ToArray(),tables.ToArray(),d.Elsewhere);
    }
    public int Cursor(WordView v)=>Of(v).Cursor;
    public WordShape Shape(WordView v,int start,int end)
    {
        var d=Of(v);var part=d.Body[start..end];var mark=d.Mark(start);bool mixed=part.Select(s=>s.Bold).Distinct().Count()>1;
        return new(mark.Style,mark.List,[0],"Font",[mixed?null:part[0].Bold?1:0]);
    }
    static string Named(int style)=>style switch{-1=>"Normal",-63=>"Title",-75=>"Subtitle",-181=>"Quote",_=>"Heading "+(-1-style)};
    public void Style(WordView v,int start,int end,int style)=>Change(v,"style").Mark(start).Style=Named(style);
    public void Reshape(WordView v,int start,int end,WordShape s){var d=Change(v,"reshape");d.Mark(start).Style=s.Style;d.Mark(start).List=false;for(int i=start;i<end;i++)d.Body[i].Bold=s.Letters[0]==1;}
    static T? Same<T>(IEnumerable<T> all)where T:struct=>all.Distinct().ToArray() is [var one]?one:null;
    public (int Start,int End)? Title(WordView v){var d=Of(v);int at=d.Body.FindIndex(s=>s.Style=="Title");if(at<0)return null;at=Math.Max(0,d.Text.LastIndexOf('\r',Math.Max(0,at-1))+1);return (at,d.Text.IndexOf('\r',at)+1);}
    public TextLook Letters(WordView v,int start,int end){var p=Of(v).Body[start..end];return new(Same(p.Select(s=>s.Bold)),Same(p.Select(s=>s.Italic)),Same(p.Select(s=>s.Line)),Same(p.Select(s=>s.Size)),Same(p.Select(s=>s.Color)),p.Select(s=>s.Font).Distinct().ToArray() is [var f]?f:null,Same(p.Select(s=>s.Align)));}
    public void Dress(WordView v,int start,int end,TextLook n)
    {
        var d=Change(v,"dress");
        foreach(var s in d.Body[start..end]){s.Bold=n.Bold??s.Bold;s.Italic=n.Italic??s.Italic;s.Line=n.Underline??s.Line;s.Size=n.Size??s.Size;s.Color=n.Color??s.Color;s.Font=n.Font??s.Font;s.Align=n.Align??s.Align;}
    }
    public bool Numbered(WordView v)=>Of(v).Numbers!="";
    public void Number(WordView v,bool top,int align)=>Change(v,"number").Numbers=(top?"top":"bottom")+align;
    public void Unnumber(WordView v)=>Change(v,"unnumber").Numbers="";
    public bool Even(WordView v,int start,int end)=>Of(v).Body[start..end].Select(s=>(s.Bold,s.Marked)).Distinct().Count()==1 && !Of(v).Body[start].Marked;
    public void Put(WordView v,int start,int end,string old,string text)
    {
        var d=Of(v);if(d.Text[start..end]!=old)throw new InvalidOperationException("The document changed while I was working, so I stopped.");
        Change(v,"put");var look=d.Body[start].Copy();
        if(d.Tracking){for(int i=start;i<end;i++)d.Body[i].Gone=true;d.Changes+=2;start=end;}else d.Body.RemoveRange(start,end-start);
        if(!Stubborn)foreach(char c in text){var s=look.Copy();s.Gone=false;s.New=d.Tracking;s.C=c;d.Body.Insert(start++,s);}
    }
    public void Insert(WordView v,int at,string text)
    {
        var d=Change(v,"insert");var look=d.Mark(at).Copy();
        foreach(char c in text){var s=look.Copy();s.C=c;d.Body.Insert(at++,s);}
        if(d.Tracking)d.Changes++;
    }
    public void Fresh(WordView v,int start,int end,int style,string list){var d=Change(v,"fresh "+list);for(int i=start;i<end;i++){d.Body[i].Style=Named(style);d.Body[i].Bold=false;d.Body[i].List=list!="";}}
    public void Table(WordView v,int at,int rows,int cols){var d=Change(v,"table");int id=d.Body.Max(s=>s.Table)+1;for(int i=0;i<rows*(cols+1);i++)d.Body.Insert(at,new(){C='\a',Table=id});}
    public void Break(WordView v,int at){var d=Change(v,"break");var look=d.Mark(at).Copy();foreach(char c in TwoMarks?"\f\r":"\f"){var s=look.Copy();s.C=c;d.Body.Insert(at++,s);}}
    public void Remove(WordView v,int start,int end){var d=Change(v,"remove");if(end>=d.Body.Count)throw new InvalidOperationException("the last mark can't go");if(d.Tracking){for(int i=start;i<end;i++)d.Body[i].Gone=true;d.Changes++;}else d.Body.RemoveRange(start,end-start);}
    public void Go(WordView v,int start,int end){var d=Of(v);d.Selected=(start,end);d.Cursor=start;}
    public void GoPage(WordView v,int page)=>Of(v).Page=Math.Min(page,Of(v).Pages);
    public int Page(WordView v)=>Of(v).Page;
    public (int Words,int Pages) Size(WordView v)=>(Of(v).Text.Split([' ','\r','\a','\f'],StringSplitOptions.RemoveEmptyEntries).Length,Of(v).Pages);
    public WordNote[] Notes(WordView v)=>Of(v).Notes.Select((n,i)=>n with{Index=i+1}).ToArray();
    public void AddNote(WordView v,int start,int end,string text){var d=Change(v,"note");d.Notes.Add(new(0,"Drew",text,d.Text[start..end],start,false));}
    public void DropNote(WordView v,WordNote n)=>Change(v,"drop note").Notes.RemoveAt(n.Index-1);
    public void DropNotes(WordView v)=>Change(v,"drop notes").Notes.Clear();
    public void Resolve(WordView v,WordNote n,bool done){var d=Change(v,"resolve");d.Notes[n.Index-1]=d.Notes[n.Index-1] with{Done=done};}
    public void Track(WordView v,bool on)=>Change(v,"track").Tracking=on;
    public int Changes(WordView v)=>Of(v).Changes;
    public void Settle(WordView v,bool accept){var d=Change(v,"settle");d.Changes=0;d.Body.RemoveAll(s=>accept?s.Gone:s.New);d.Body.ForEach(s=>s.Gone=s.New=false);}
    public void Save(WordView v){Log.Add("save");Of(v).Saved=true;}
    static bool Real(string path)=>Directory.Exists(Path.GetDirectoryName(path));
    public string? Stamp(string path)=>Files.GetValueOrDefault(path)??(Real(path) && File.Exists(path)?File.ReadAllText(path):null);
    public void Pdf(WordView v,string path){Log.Add("pdf");if(Stubborn)return;if(Real(path))File.WriteAllText(path,"%PDF made "+ ++stamps);else Files[path]="made "+ ++stamps;}
    public void Fill(WordView v,int at,string[][] cells,bool titled)
    {
        var d=Change(v,"fill");
        foreach(var row in cells){foreach(string cell in row){foreach(char c in cell)d.Body.Insert(at,new(){C=c,Table=d.Body[at++].Table,Bold=titled && row==cells[0]});at++;}at++;}
    }
    internal List<string> Pictures=[];
    public void Picture(WordView v,int at,string path,string alt){var d=Change(v,"picture");Pictures.Add(File.ReadAllText(path)+"|"+alt);var s=d.Mark(at).Copy();s.C='/';d.Body.Insert(at,s);}
    public string New(){Log.Add("new");Docs.Add(new FakeDoc(90,"Document9","").Add(""));return "Document9";}
    public void Group(WordView v,string? name){if(name!=null){open++;Groups.Add(name);}else open--;}
    internal bool GroupsClosed=>open==0;
}
