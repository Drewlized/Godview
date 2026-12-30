using DrewOrbit;


/// <summary>A small PowerPoint. Slides keep their id, pieces keep their key, and it refuses what the real one would.</summary>
sealed class FakeSlide
{
    internal int Id;internal string Layout="Title and Content";internal bool Hidden,Chart,NoNotes;internal string Notes="",Extra="";
    internal List<SlidePiece> Pieces=[];
    internal string Title{get=>Pieces.FirstOrDefault(p=>p.Kind=="title")?.Text??"";}
}
sealed class FakeDeck
{
    internal string Name="Plan.pptx",Path=@"C:\Docs\Plan.pptx";internal nint Window=7,Show;internal int Current,Showing,First=1;internal int[] Selected=[];internal bool ReadOnly,Final,Dirty;
    internal List<FakeSlide> Slides=[];
    internal string Key=>Path==""?Name:Path;
}
sealed class FakePowerPoint:ISlide
{
    internal List<FakeDeck> Decks=[];internal string? Why;internal List<nint> Shielded=[],Own=[7,8,9];internal Dictionary<string,string> Files=[];internal List<string> Calls=[];
    internal int FailAt=-1,Changes;internal string Fault="PowerPoint is busy.";
    int next=100;
    internal List<(string,int[])> Kinds=[("Title Slide",[3,4]),("Title and Content",[1,7]),("Section Header",[1,2]),("Two Content",[1,7,7]),("Title Only",[1]),("Blank",[])];
    internal FakeDeck D=>Decks[0];
    internal FakeSlide S(int n)=>D.Slides[n-1];
    internal FakeSlide Put(string? title,params string[] bodies)
    {
        var s=new FakeSlide{Id=next++};
        if(title!=null)s.Pieces.Add(new("2","title",title));
        for(int i=0;i<bodies.Length;i++)s.Pieces.Add(new((3+i).ToString(),"body",bodies[i]));
        D.Slides.Add(s);return s;
    }
    FakeDeck Deck(string k)=>Decks.FirstOrDefault(d=>d.Key==k)??throw new InvalidOperationException("That presentation is no longer open.");
    FakeSlide Slide(string k,int id)=>Deck(k).Slides.FirstOrDefault(s=>s.Id==id)??throw new InvalidOperationException("That slide is no longer there.");
    void Act(string call){if(Changes++==FailAt)throw new InvalidOperationException(Fault);Calls.Add(call);}
    public bool Installed=>Why?.Contains("installed")!=true;
    public string? Missing()=>Why;
    public bool Ours(nint w)=>Own.Contains(w);
    public nint[] Protected()=>Shielded.ToArray();
    DeckView See(FakeDeck d)=>new(d.Window,d.Name,d.Path,d.Slides.Select((s,i)=>new SlideInfo(s.Id,d.First+i,s.Title,s.Hidden)).ToArray(),d.Current,d.Selected,d.Show,d.Showing,d.ReadOnly,d.Final);
    public DeckView[] Open()=>Decks.Select(See).ToArray();
    public DeckView? Find(string k)=>Decks.FirstOrDefault(d=>d.Key==k) is {} d?See(d):null;
    public (SlidePiece[],bool) Look(string k,int id){var s=Slide(k,id);return (s.Pieces.ToArray(),s.Chart);}
    public string? Text(string k,int id,string p){var s=Slide(k,id);return p=="notes"?s.NoNotes?null:s.Notes:s.Pieces.FirstOrDefault(x=>x.Key==p)?.Text;}
    public string Mark(string k,int id){var s=Slide(k,id);return s.Layout+s.Hidden+s.Notes+s.Extra+string.Join("|",s.Pieces);}
    public (string Name,int[] Kinds)[] Layouts(string k,int near)=>Kinds.ToArray();
    void Write(FakeSlide s,string p,string text){if(p=="notes"){s.Notes=text;return;}int i=s.Pieces.FindIndex(x=>x.Key==p);if(i<0)throw new InvalidOperationException("That text is no longer there.");s.Pieces[i]=s.Pieces[i] with{Text=text};}
    public int Add(string k,int index,int near,int layout)
    {
        Act("add");var (name,kinds)=Kinds[layout];var s=new FakeSlide{Id=next++,Layout=name};int key=2;
        foreach(int kind in kinds)s.Pieces.Add(new((key++).ToString(),kind is 1 or 3?"title":kind is 2 or 7?"body":"other",""));
        Deck(k).Slides.Insert(index,s);return s.Id;
    }
    public int Duplicate(string k,int id){Act("duplicate");var s=Slide(k,id);var copy=new FakeSlide{Id=next++,Layout=s.Layout,Hidden=s.Hidden,Notes=s.Notes,Pieces=[..s.Pieces]};var d=Deck(k);d.Slides.Insert(d.Slides.IndexOf(s)+1,copy);return copy.Id;}
    public void Delete(string k,int id){Act("delete");Deck(k).Slides.Remove(Slide(k,id));}
    public void Move(string k,int id,int index){Act("move");var s=Slide(k,id);var d=Deck(k);d.Slides.Remove(s);d.Slides.Insert(index,s);}
    public void Hide(string k,int id,bool h){Act("hide");Slide(k,id).Hidden=h;}
    public void SetText(string k,int id,string p,string t){Act("text");Write(Slide(k,id),p,t);}
    public void Change(string k,int id,string p,Swap w)
    {
        Act("change");string all=Text(k,id,p)!;
        if(all.Substring(w.Start,w.Old.Length)!=w.Old || w.Old=="" && w.Start!=all.Length)throw new InvalidOperationException("The text changed while I was working on it.");
        Write(Slide(k,id),p,all[..w.Start]+w.Now+all[(w.Start+w.Old.Length)..]);
    }
    public string AddBox(string k,int id){Act("box");string key=(next++).ToString();Slide(k,id).Pieces.Add(new(key,"other",""));return key;}
    public void DeleteBox(string k,int id,string p){Act("unbox");var s=Slide(k,id);s.Pieces.RemoveAll(x=>x.Key==p || x.Key.StartsWith(p+":"));s.Extra=s.Extra.Replace("table "+p,"").Replace("picture "+p,"");}
    internal Dictionary<(int,string),TextLook[]> Shown=[];internal HashSet<int> Numbers=[];
    internal static readonly TextLook Plain=new(false,false,false,24,-1001,"Calibri",0);
    /// <summary>A look for each letter. A text that changed starts again as plain.</summary>
    internal TextLook[] LookOf(int id,string p){string text=Text(D.Key,id,p)!;if(!Shown.TryGetValue((id,p),out var l) || l.Length!=text.Length)Shown[(id,p)]=l=Enumerable.Repeat(Plain,text.Length).ToArray();return l;}
    static T? Same<T>(IEnumerable<T> all)where T:struct=>all.Distinct().ToArray() is [var one]?one:null;
    public TextLook Letters(string k,int id,string p,int start,int length)
    {
        var part=LookOf(id,p)[start..(start+length)];
        return new(Same(part.Select(l=>l.Bold!.Value)),Same(part.Select(l=>l.Italic!.Value)),Same(part.Select(l=>l.Underline!.Value)),Same(part.Select(l=>l.Size!.Value)),Same(part.Select(l=>l.Color!.Value)),part.Select(l=>l.Font).Distinct().ToArray() is [var f]?f:null,Same(part.Select(l=>l.Align!.Value)));
    }
    public void Dress(string k,int id,string p,int start,int length,TextLook n)
    {
        Act("dress");var all=LookOf(id,p);
        for(int i=start;i<start+length;i++){var o=all[i];all[i]=new(n.Bold??o.Bold,n.Italic??o.Italic,n.Underline??o.Underline,n.Size??o.Size,n.Color??o.Color,n.Font??o.Font,n.Align??o.Align);}
    }
    public bool? Numbered(string k,int id)=>Slide(k,id).Layout=="Blank"?null:Numbers.Contains(id);
    public void Number(string k,int id,bool on){Act("number");if(on)Numbers.Add(id);else Numbers.Remove(id);}
    public void Go(DeckView d,int id){Slide(d.Key,id);Deck(d.Key).Current=id;}
    public void StartShow(string k,int id){Act("show");var d=Deck(k);d.Show=9;d.Showing=id==0?d.Slides.First(s=>!s.Hidden).Id:id;}
    public void StepShow(string k,bool f){Act("step");var d=Deck(k);int i=d.Slides.FindIndex(s=>s.Id==d.Showing)+(f?1:-1);if(i<0)i=0;d.Showing=i<d.Slides.Count?d.Slides[i].Id:0;}
    public void EndShow(string k){Act("end");Deck(k).Show=0;}
    public void Save(string k){Act("save");Deck(k).Dirty=false;}
    static bool Real(string path)=>Directory.Exists(Path.GetDirectoryName(path));
    public string? FileMark(string p)=>Files.GetValueOrDefault(p)??(Real(p) && File.Exists(p)?File.ReadAllText(p):null);
    public void Pdf(string k,string p,bool r){Act("pdf");if(FileMark(p)!=null && !r)throw new InvalidOperationException("taken");if(Real(p))File.WriteAllText(p,"%PDF slides "+Guid.NewGuid());else Files[p]="new";}
    public string AddTable(string k,int id,string[][] cells,bool titled)
    {
        Act("table");string key=(next++).ToString();var s=Slide(k,id);
        for(int r=0;r<cells.Length;r++)for(int c=0;c<cells[r].Length;c++)s.Pieces.Add(new($"{key}:{r+1}:{c+1}","other",cells[r][c]));
        s.Extra+="table "+key;return key;
    }
    internal List<string> Pictures=[];
    public string AddPicture(string k,int id,string path,string alt){Act("picture");string key=(next++).ToString();Slide(k,id).Extra+="picture "+key;Pictures.Add(File.ReadAllText(path)+"|"+alt);return key;}
    public string New(){Act("new");if(Growing)Decks.Add(new(){Name="Presentation1",Path="",Window=70});return "Presentation1";}
    /// <summary>A new presentation is really there afterwards.</summary>
    internal bool Growing;
}
