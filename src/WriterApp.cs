using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.CSharp.RuntimeBinder;
using static DrewOrbit.LibreOffice;

namespace DrewOrbit;

/// <summary>
/// LibreOffice Writer behind the same jobs as Word. Writer has no positions that count through a document, so this
/// numbers the text itself, the way Word does: a paragraph ends in \r, a table cell or row in \a, a page break is \f.
/// Every method must run on an STA thread.
/// </summary>
internal sealed class WriterApp:IWord
{
    public string Program=>"LibreOffice Writer";
    const string Moved="The document changed while I was working, so I stopped.";
    public string? Missing()=>!Installed?"LibreOffice isn’t installed on this PC.":WindowsOf(Writer).Length>0?null:"LibreOffice Writer isn’t open. Open the document first, then ask again.";
    public WordView[] Open()=>Calls.Do(()=>{
        var all=Docs("com.sun.star.text.TextDocument",Writer);
        return all.Select(d=>{dynamic doc=d.Doc;return new WordView(d.Window,(string)Name(doc),(string)Path(doc),Yes((object?)doc.isReadonly()),Tracking:Yes((object?)Get(doc,"RecordChanges")));}).ToArray();
    });
    static dynamic Doc(WordView view)=>Docs("com.sun.star.text.TextDocument",Writer).Select(d=>d.Doc).FirstOrDefault(d=>((string)Key((dynamic)d)).Equals(view.Key,StringComparison.OrdinalIgnoreCase))??throw new InvalidOperationException("That document is no longer open.");

    // ---- Reading
    /// <summary>One paragraph. Text holds what stands before its mark. Break: a page break comes first and has a position of its own.</summary>
    sealed record Line(int Start,string Text,object Of,bool Break,bool Cell,int Level,string Style)
    {
        internal int First=>Start+(Break?1:0);
        /// <summary>The position behind the mark.</summary>
        internal int End=>First+Text.Length+1;
    }
    sealed record Grid(int Start,int End,object Of);
    sealed record Map(string Text,Line[] Lines,Grid[] Tables,(int At,object Field)[] Notes);
    sealed class Reader
    {
        internal readonly StringBuilder All=new();internal readonly List<Line> Lines=[];internal readonly List<Grid> Tables=[];internal readonly List<(int,object)> Notes=[];
        bool gone;
        internal void Paragraph(dynamic p,bool cell)
        {
            int start=All.Length;bool top=!cell && (int)Whole(Get(p,"BreakType")) is 4 or 6;
            if(top)All.Append('\f');
            var text=new StringBuilder();
            foreach(object part in Each(p)){
                dynamic portion=part;string kind=LibreOffice.Text(Get(portion,"TextPortionType"));
                if(kind=="Text"){string s=LibreOffice.Text((object?)portion.getString()).Replace('\n','\v');text.Append(gone?new string(WordText.Blank,s.Length):s);continue;}
                // Text that is marked as deleted is still in the document, but nobody means it.
                if(kind=="Redline"){if(Get(portion,"RedlineType") as string=="Delete" && !Yes(Get(portion,"IsCollapsed")))gone=Yes(Get(portion,"IsStart"));continue;}
                if(kind=="Annotation")Notes.Add((All.Length+text.Length,Get(portion,"TextField")!));
                if(kind is "Bookmark" or "SoftPageBreak")continue;
                // A field, a footnote mark or a picture in the line has one position, whatever it shows.
                dynamic whole=p.getText();
                if(Whole((object?)whole.compareRegionStarts(portion.getStart(),portion.getEnd()))!=0)text.Append(WordText.Blank);
            }
            All.Append(text).Append(cell?'\a':'\r');
            Lines.Add(new(start,text.ToString(),p,top,cell,Whole(Get(p,"OutlineLevel")),LibreOffice.Text(Get(p,"ParaStyleName"))));
        }
        internal void Table(dynamic table)
        {
            int start=All.Length;string row="";
            foreach(string name in List((object?)table.getCellNames()).OfType<string>()){
                string now=new(name.SkipWhile(char.IsLetter).TakeWhile(char.IsDigit).ToArray());
                if(row!="" && now!=row)All.Append('\a');
                row=now;
                var inside=Each((object)table.getCellByName(name)).ToArray();
                for(int i=0;i<inside.Length;i++){
                    if(!Has((dynamic)inside[i],"com.sun.star.text.Paragraph")){All.Append(WordText.Blank);continue;}
                    Paragraph((dynamic)inside[i],true);
                    if(i<inside.Length-1)All[^1]='\r';
                }
            }
            All.Append('\a');
            Tables.Add(new(start,All.Length,table));
        }
    }
    // The last look, so that many small changes don't read the whole document each time.
    (string Key,Map Map)? last;
    static Map Read(dynamic doc)
    {
        var reader=new Reader();
        foreach(object part in Each(doc.getText())){
            dynamic one=part;
            if(Has(one,"com.sun.star.text.Paragraph"))reader.Paragraph(one,false);
            else if(Has(one,"com.sun.star.text.TextTable"))reader.Table(one);
            else reader.All.Append(WordText.Blank);
        }
        return new(reader.All.ToString(),reader.Lines.ToArray(),reader.Tables.ToArray(),reader.Notes.ToArray());
    }
    Map Now(WordView view)=>last is {} l && l.Key==view.Key?l.Map:Fresh(view);
    Map Fresh(WordView view){var map=Read(Doc(view));last=(view.Key,map);return map;}
    public WordText Look(WordView view)=>Calls.Do(()=>{
        dynamic doc=Doc(view);var map=Fresh(view);
        return new WordText(map.Text,map.Lines.Where(l=>l.Level>0).Select(l=>new WordHead(l.First,l.End,l.Level)).ToArray(),map.Tables.Select(t=>(t.Start,t.End)).ToArray(),Elsewhere(doc));
    });
    /// <summary>The page styles that a page has. "In use" leaves out the one that a document begins with, and the ones that follow another.</summary>
    static object[] Pages(object of)
    {
        dynamic doc=of,styles=doc.getStyleFamilies().getByName("PageStyles");int count=Whole((object?)styles.getCount());
        var all=new Dictionary<string,object>();var todo=new Stack<string>();
        foreach(object p in Each((object)doc.getText())){if(Has((dynamic)p,"com.sun.star.text.Paragraph"))todo.Push(LibreOffice.Text((object?)Get((dynamic)p,"PageStyleName")));break;}
        for(int i=0;i<count;i++){dynamic style=styles.getByIndex(i);if(Yes((object?)style.isInUse()))todo.Push(LibreOffice.Text((object?)style.getName()));}
        if(todo.Count==0)todo.Push("Standard");
        while(todo.TryPop(out var name)){
            if(name=="" || all.ContainsKey(name) || !Yes((object?)styles.hasByName(name)))continue;
            dynamic style=all[name]=(object)styles.getByName(name);
            todo.Push(LibreOffice.Text((object?)Get(style,"FollowStyle")));
        }
        return all.Values.ToArray();
    }
    /// <summary>The header and footer texts of the page styles that are in use, with the setting that shows each.</summary>
    static IEnumerable<(object Style,string Kind,object Text)> Edges(object of,bool top,bool bottom)
    {
        dynamic doc=of;
        foreach(object page in Pages(of)){
            dynamic style=page;
            foreach(string kind in new[]{top?"Header":"",bottom?"Footer":""}.Where(k=>k!="")){
                if(!Yes(Get(style,kind+"IsOn")))continue;
                yield return ((object)style,kind,Get(style,kind+"Text")!);
                if(!Yes(Get(style,kind+"IsShared")))yield return ((object)style,kind,Get(style,kind+"TextLeft")!);
                if(!Yes(Get(style,"FirstIsShared")))yield return ((object)style,kind,Get(style,kind+"TextFirst")!);
            }
        }
    }
    static string Elsewhere(dynamic doc)
    {
        var found=new StringBuilder();
        foreach(var (_,_,text) in Edges((object)doc,true,true))found.Append(LibreOffice.Text((object?)((dynamic)text).getString())).Append('\r');
        foreach(object notes in new object[]{doc.getFootnotes(),doc.getEndnotes()}){
            dynamic all=notes;int count=Whole((object?)all.getCount());
            for(int i=0;i<count && i<500;i++)found.Append(LibreOffice.Text((object?)all.getByIndex(i).getString())).Append('\r');
        }
        dynamic frames=doc.getTextFrames();
        foreach(string name in List((object?)frames.getElementNames()).OfType<string>().Take(200))found.Append(LibreOffice.Text((object?)frames.getByName(name).getString())).Append('\r');
        return found.ToString().Replace('\n','\r');
    }

    // ---- Positions
    /// <summary>The place of a position in the document: its paragraph, and how far to go from its beginning.</summary>
    static (Line Line,int By) Place(Map map,int at)
    {
        int i=Array.FindLastIndex(map.Lines,l=>l.Start<=at);
        if(i<0 || at>=map.Lines[i].End)throw new InvalidOperationException("I can’t reach that place in the document.");
        return (map.Lines[i],Math.Max(0,at-map.Lines[i].First));
    }
    static void Right(dynamic cursor,int by,bool mark)
    {
        for(;by>0;by-=30000)if(!Yes((object?)cursor.goRight((short)Math.Min(by,30000),mark)))throw new InvalidOperationException(Moved);
    }
    static dynamic At(Line line,int by){dynamic start=((dynamic)line.Of).getStart();dynamic cursor=start.getText().createTextCursorByRange(start);Right(cursor,by,false);return cursor;}
    /// <summary>A cursor over some letters. The mark at the end of the last paragraph is left out, because it isn't text here.</summary>
    static dynamic Range(Map map,int start,int end)
    {
        var (from,by)=Place(map,start);dynamic cursor=At(from,by);
        if(end<=from.End){Right(cursor,Math.Min(end,from.End-1)-Math.Max(start,from.First),true);return cursor;}
        var (to,far)=Place(map,end-1);
        if(from.Cell || to.Cell)throw new InvalidOperationException("I can’t work across cells of a table at once.");
        cursor.gotoRange(At(to,map.Text[end-1]=='\r'?to.Text.Length:far+1),true);
        return cursor;
    }
    /// <summary>The same letters as before are still there.</summary>
    static void Sure(dynamic cursor,string old)
    {
        // A field shows its own text, so only its place can be compared.
        if(old.Contains(WordText.Blank) || LibreOffice.Text((object?)cursor.getString()).Replace("\r\n","\r").Replace('\n','\v')==old.Replace('\r','\v') || LibreOffice.Text((object?)cursor.getString()).Replace("\r\n","\n").Replace('\n','\r')==old.Replace('\v','\r'))return;
        throw new InvalidOperationException(Moved);
    }
    /// <summary>After a change inside one paragraph the others only move, so the document isn't read again.</summary>
    void Shift(WordView view,Map map,int start,int end,string text)
    {
        int by=text.Length-(end-start),i=Array.FindIndex(map.Lines,l=>start>=l.First && end<l.End);
        last=null;
        if(i<0 || text.IndexOfAny(['\r','\a','\f'])>=0)return;
        var line=map.Lines[i];int a=start-line.First;
        var lines=map.Lines.Select((l,n)=>n<i?l:n==i?l with{Text=l.Text[..a]+text+l.Text[(end-line.First)..]}:l with{Start=l.Start+by}).ToArray();
        last=(view.Key,new(map.Text[..start]+text+map.Text[end..],lines,map.Tables.Select(t=>t with{Start=t.Start>start?t.Start+by:t.Start,End=t.End>start?t.End+by:t.End}).ToArray(),map.Notes.Select(n=>(n.At>start?n.At+by:n.At,n.Field)).ToArray()));
    }
    public int Cursor(WordView view)=>Calls.Do(()=>{
        dynamic at=Doc(view).getCurrentController().getViewCursor().getStart();var map=Fresh(view);dynamic body=at.getText();
        foreach(var line in map.Lines){
            dynamic start=((dynamic)line.Of).getStart();
            // Another text, such as a cell or a footnote, can't be compared with this one.
            try{if(Whole((object?)body.compareRegionStarts(start,at))<0 || Whole((object?)body.compareRegionStarts(((dynamic)line.Of).getEnd(),at))>0)continue;}
            catch(Exception e)when(e is COMException or RuntimeBinderException){continue;}
            dynamic cursor=body.createTextCursorByRange(start);
            for(int by=0;by<=line.Text.Length;by++){
                if(Whole((object?)body.compareRegionStarts(cursor,at))==0)return line.First+by;
                if(by<line.Text.Length)Right(cursor,1,false);
            }
        }
        return -1;
    });

    static string Styled(int style)=>style switch{-1=>"Standard",-63=>"Title",-75=>"Subtitle",-181=>"Quotations",<0 and >=-10=>"Heading "+(-1-style),_=>throw new InvalidOperationException("LibreOffice has no such style.")};
    static readonly string[] Margins=["ParaLeftMargin","ParaRightMargin","ParaFirstLineIndent","ParaTopMargin","ParaBottomMargin"];
    static WordShape Shape(object of)
    {
        dynamic range=of;double? N(string name)=>Num(range,name);
        // Headings are in an outline of their own, which is no list. A list from the toolbar has rules without a name.
        bool list=(Get(range,"NumberingStyleName") as string) is {Length:>0} style?style is not ("Outline" or "No List"):Get(range,"NumberingRules")!=null;
        double?[] letters=[N("CharHeight"),N("CharWeight"),N("CharPosture"),N("CharUnderline"),N("CharColor")];
        return new(LibreOffice.Text((object?)Get(range,"ParaStyleName")),list,[N("ParaAdjust"),..Margins.Select(N)],Get(range,"CharFontName") as string,letters);
    }
    public WordShape Shape(WordView view,int start,int end)=>Calls.Do(()=>Shape((object)Range(Now(view),start,end)));
    public bool Even(WordView view,int start,int end)=>Calls.Do(()=>{
        dynamic range=Range(Now(view),start,end);
        var names=new[]{"CharFontName","CharHeight","CharWeight","CharPosture","CharUnderline","CharColor","CharStrikeout","CharEscapement","CharCaseMap","CharBackColor","CharHidden"};
        if(names.Any(n=>Get(range,n)==null) || Get(range,"HyperLinkURL") is not "")return false;
        // A bookmark or a field inside would be lost.
        foreach(object p in Each(range))foreach(object part in Each((dynamic)p))if(LibreOffice.Text(Get((dynamic)part,"TextPortionType"))!="Text")return false;
        return true;
    });

    // ---- Changing. One change in each Do, because a call that is turned away is made again.
    public void Style(WordView view,int start,int end,int style)=>Calls.Do(()=>{((dynamic)Place(Now(view),start).Line.Of).setPropertyValue("ParaStyleName",Styled(style));last=null;});
    public void Reshape(WordView view,int start,int end,WordShape shape)
    {
        const string half="Part of the old formatting is back.";
        Calls.Do(()=>{Range(Now(view),start,end).setPropertyValue("ParaStyleName",shape.Style);});
        Calls.Then(half,()=>{
            dynamic range=Range(Now(view),start,end);var now=Shape((object)range);
            if(now.List && !shape.List)range.setPropertyValue("NumberingStyleName","");
            if(now.Paragraph[0]!=shape.Paragraph[0])range.setPropertyValue("ParaAdjust",(int)shape.Paragraph[0]!.Value);
            for(int i=0;i<Margins.Length;i++)if(now.Paragraph[i+1]!=shape.Paragraph[i+1])range.setPropertyValue(Margins[i],(int)shape.Paragraph[i+1]!.Value);
            if(now.Font!=shape.Font)range.setPropertyValue("CharFontName",shape.Font!);
            if(now.Letters[0]!=shape.Letters[0])range.setPropertyValue("CharHeight",(float)shape.Letters[0]!.Value);
            if(now.Letters[1]!=shape.Letters[1])range.setPropertyValue("CharWeight",(float)shape.Letters[1]!.Value);
            if(now.Letters[2]!=shape.Letters[2])range.setPropertyValue("CharPosture",(int)shape.Letters[2]!.Value);
            if(now.Letters[3]!=shape.Letters[3])range.setPropertyValue("CharUnderline",(short)shape.Letters[3]!.Value);
            if(now.Letters[4]!=shape.Letters[4])range.setPropertyValue("CharColor",(int)shape.Letters[4]!.Value);
            return 0;
        });
        last=null;
    }
    public void Put(WordView view,int start,int end,string old,string text)=>Calls.Do(()=>{
        var map=Now(view);
        if(map.Text[start..end]!=old)throw new InvalidOperationException(Moved);
        dynamic range=Range(map,start,end);
        Sure(range,old);
        range.setString(text.Replace('\v','\n'));
        if(view.Tracking)last=null;else Shift(view,map,start,end,text);
    });
    public void Insert(WordView view,int at,string text)=>Calls.Do(()=>{
        var map=Now(view);var (line,by)=Place(map,at);dynamic cursor=At(line,by);
        last=null;
        cursor.getText().insertString(cursor,text.Replace('\v','\n'),false);
    });
    public void Fresh(WordView view,int start,int end,int style,string list)
    {
        var lines=Calls.Do(()=>Now(view).Lines.Where(l=>l.Start<end && l.End>start).ToArray());
        foreach(var line in lines)Calls.Do(()=>{
            dynamic p=line.Of,cursor=At(line,0);
            cursor.gotoEndOfParagraph(true);
            cursor.setAllPropertiesToDefault();
            p.setPropertyValue("ParaStyleName",Styled(style));
            if(list!=""){
                p.setPropertyValue("NumberingStyleName",list=="bullets"?"List 1":"Numbering 123");
                if(ReferenceEquals(line,lines[0]) && list!="bullets"){p.setPropertyValue("ParaIsNumberingRestart",true);p.setPropertyValue("NumberingStartValue",(short)1);}
            }
        });
        last=null;
    }
    public void Table(WordView view,int at,int rows,int cols)=>Calls.Do(()=>{
        var (line,by)=Place(Now(view),at);dynamic cursor=At(line,by),table=Doc(view).createInstance("com.sun.star.text.TextTable");
        table.initialize(rows,cols);last=null;
        cursor.getText().insertTextContent(cursor,table,false);
        made=(view.Key,at,(object)table);
    });
    /// <summary>The table that was just added, so that filling it does not begin with a look at every empty cell.</summary>
    (string Key,int At,object Of)? made;
    public void Fill(WordView view,int at,string[][] cells,bool titled)=>Calls.Do(()=>{
        dynamic table=made is {} m && m.Key==view.Key && m.At==at?m.Of:(Fresh(view).Tables.FirstOrDefault(t=>t.Start==at)??throw new InvalidOperationException(Moved)).Of;last=null;made=null;
        for(int r=0;r<cells.Length;r++)for(int c=0;c<cells[r].Length;c++)if(cells[r][c]!="" || titled && r==0){
            dynamic cell=table.getCellByPosition(c,r);
            if(cells[r][c]!="")cell.setString(cells[r][c]);
            if(titled && r==0){dynamic all=cell.createTextCursor();all.gotoStart(false);all.gotoEnd(true);all.setPropertyValue("CharWeight",150f);}
        }
    });
    public void Picture(WordView view,int at,string path,string alt)=>Calls.Do(()=>{
        dynamic doc=Doc(view);var (line,by)=Place(Now(view),at);dynamic cursor=At(line,by);
        var (graphic,wide,high)=LibreOffice.Picture(path);
        dynamic style=doc.getStyleFamilies().getByName("PageStyles").getByName(LibreOffice.Text((object?)Get((dynamic)line.Of,"PageStyleName")) is {Length:>0} name?name:"Standard");
        int room=Whole((object?)Get(style,"Width"))-Whole((object?)Get(style,"LeftMargin"))-Whole((object?)Get(style,"RightMargin"));
        if(room>0 && wide>room){high=(int)((long)high*room/wide);wide=room;}
        dynamic picture=doc.createInstance("com.sun.star.text.TextGraphicObject");
        // 1 is in the line, like a letter.
        picture.setPropertyValue("AnchorType",1);picture.setPropertyValue("Graphic",graphic);
        picture.setPropertyValue("Width",wide);picture.setPropertyValue("Height",high);picture.setPropertyValue("Description",alt);
        last=null;
        cursor.getText().insertTextContent(cursor,picture,false);
    });
    public void Break(WordView view,int at)
    {
        var (line,by)=Calls.Do(()=>Place(Now(view),at));bool changed=by>0;
        // 0 is a new paragraph, and 4 is a page break before one.
        if(changed)Calls.Do(()=>{dynamic cursor=At(line,by);cursor.getText().insertControlCharacter(cursor,(short)0,false);});
        last=null;
        void Set()=>((dynamic)Place(Fresh(view),changed?at+1:at).Line.Of).setPropertyValue("BreakType",4);
        if(changed)Calls.Then("There is a new paragraph, but no page break.",()=>{Set();return 0;});else Calls.Do(Set);
        last=null;
    }
    public void Remove(WordView view,int start,int end)
    {
        var map=Calls.Do(()=>Now(view));bool changed=false;last=null;
        void Step(Action act){if(changed)Calls.Then("Part of it is deleted.",()=>{act();return 0;});else Calls.Do(act);changed=true;}
        // From the end to the beginning, so what comes before keeps its place.
        foreach(var line in map.Lines.Where(l=>l.Break && l.Start>=start && l.Start<end))Step(()=>((dynamic)line.Of).setPropertyValue("BreakType",0));
        foreach(var table in map.Tables.Where(t=>t.Start>=start && t.End<=end))Step(()=>((dynamic)table.Of).dispose());
        var body=map.Lines.Where(l=>!map.Tables.Any(t=>l.Start>=t.Start && l.Start<t.End) && l.End>start && l.Start<end).ToArray();
        // Whole paragraphs go as a whole, so the ones beside them keep their look.
        if(body.Length>0 && start<=body[0].First){
            foreach(var line in body.Where(l=>l.End<=end).Reverse())Step(()=>((dynamic)line.Of).dispose());
            if(body[^1].End>end && end>body[^1].First)Step(()=>{dynamic cursor=At(body[^1],0);Right(cursor,end-body[^1].First,true);cursor.setString("");});
        }
        else if(body.Length>0){
            // What is left of the last paragraph joins the first one. Its place is looked up, because a table may have been between them.
            var to=map.Lines.First(l=>!map.Tables.Any(t=>l.Start>=t.Start && l.Start<t.End) && l.Start<=end && end<l.End);
            Step(()=>{
                dynamic cursor=At(body[0],start-body[0].First);
                cursor.gotoRange(At(to,Math.Max(0,end-to.First)),true);
                cursor.setString("");
            });
        }
    }

    // ---- Looks
    public (int Start,int End)? Title(WordView view)=>Calls.Do<(int,int)?>(()=>Array.Find(Fresh(view).Lines,l=>l.Style=="Title") is {} t?(t.First,t.End):null);
    public TextLook Letters(WordView view,int start,int end)=>Calls.Do(()=>{
        var map=Now(view);
        // A mark has no look of its own here, and cells are looked at one by one.
        var parts=map.Lines.Where(l=>l.End>start && l.First<end && l.Text!="").Select(l=>(Start:Math.Max(start,l.First),End:Math.Min(end,l.End-1))).Where(p=>p.End>p.Start).ToArray();
        if(parts.Length==0)return LibreOffice.Look(((dynamic)Place(map,start).Line.Of).getStart());
        TextLook? all=null;
        foreach(var (from,to) in parts){
            TextLook one=LibreOffice.Look(Range(map,from,to));
            all=all==null?one:all.And(one);
            if(all==new TextLook())break;
        }
        return all!;
    });
    public void Dress(WordView view,int start,int end,TextLook look)
    {
        var map=Calls.Do(()=>Now(view));bool changed=false;
        foreach(var line in map.Lines.Where(l=>l.End>start && l.First<end)){
            int from=Math.Max(start,line.First),to=Math.Min(end,line.End-1);
            void Set()=>LibreOffice.Dress(to>from?Range(map,from,to):((dynamic)line.Of).getStart(),look);
            if(changed)Calls.Then("Part of the look changed.",()=>{Set();return 0;});else Calls.Do(Set);
            changed=true;
        }
    }
    static bool PageNumber(dynamic text)
    {
        foreach(object p in Each(text))
            if(Has((dynamic)p,"com.sun.star.text.Paragraph"))
                foreach(object part in Each((dynamic)p))
                    if(LibreOffice.Text(Get((dynamic)part,"TextPortionType"))=="TextField" && Has((dynamic)Get((dynamic)part,"TextField")!,"com.sun.star.text.textfield.PageNumber"))return true;
        return false;
    }
    public bool Numbered(WordView view)=>Calls.Do(()=>{foreach(var (_,_,text) in Edges((object)Doc(view),true,true))if(PageNumber(text))return true;return false;});
    // What was added, for the way back: the number, and the header or footer that wasn't there before.
    readonly List<(string Key,object Style,string Kind,object Field,object? Added)> numbers=[];
    readonly List<(string Key,object Style,string Kind)> shown=[];
    public void Number(WordView view,bool top,int align)
    {
        string kind=top?"Header":"Footer";bool changed=false;
        void Step(Action act){if(changed)Calls.Then("Some pages have a number now.",()=>{act();return 0;});else Calls.Do(act);changed=true;}
        numbers.RemoveAll(n=>n.Key==view.Key);shown.RemoveAll(n=>n.Key==view.Key);
        var off=Calls.Do(()=>Pages((object)Doc(view)).Where(s=>!Yes((object?)Get((dynamic)s,kind+"IsOn"))).ToArray());
        foreach(object style in off)Step(()=>{((dynamic)style).setPropertyValue(kind+"IsOn",true);shown.Add((view.Key,style,kind));});
        foreach(var (style,_,text) in Calls.Do(()=>Edges((object)Doc(view),top,!top).ToArray()))Step(()=>{
            dynamic edge=text,doc=Doc(view),cursor=edge.createTextCursor();
            cursor.gotoEnd(false);
            bool own=LibreOffice.Text((object?)edge.getString())!="";
            if(own)edge.insertControlCharacter(cursor,(short)0,false);
            dynamic field=doc.createInstance("com.sun.star.text.textfield.PageNumber");
            // 4 is 1, 2, 3 and SubType 1 is the page itself, not the one before or after.
            field.setPropertyValue("NumberingType",(short)4);field.setPropertyValue("SubType",1);
            edge.insertTextContent(cursor,field,false);
            cursor.setPropertyValue("ParaAdjust",align switch{0=>0,2=>1,_=>3});
            numbers.Add((view.Key,style,kind,(object)field,own?text:null));
        });
    }
    public void Unnumber(WordView view)=>Calls.Do(()=>{
        foreach(var n in numbers.Where(n=>n.Key==view.Key).ToArray()){
            dynamic field=n.Field,spot=field.getAnchor(),text=spot.getText();
            dynamic cursor=text.createTextCursorByRange(spot.getStart());
            text.removeTextContent(field);
            // The paragraph that was made for the number goes too, if nothing else is in it.
            cursor.gotoStartOfParagraph(false);cursor.gotoEndOfParagraph(true);
            if(n.Added!=null && LibreOffice.Text((object?)cursor.getString())==""){cursor.collapseToStart();if(Yes((object?)cursor.goLeft((short)1,true)))cursor.setString("");}
        }
        foreach(var s in shown.Where(s=>s.Key==view.Key))
            if(LibreOffice.Text((object?)((dynamic)Get((dynamic)s.Style,s.Kind+"Text")!).getString())=="")((dynamic)s.Style).setPropertyValue(s.Kind+"IsOn",false);
        numbers.RemoveAll(n=>n.Key==view.Key);shown.RemoveAll(n=>n.Key==view.Key);
    });

    // ---- Showing
    static dynamic Seen(WordView view)=>Doc(view).getCurrentController().getViewCursor();
    public void Go(WordView view,int start,int end)=>Calls.Do(()=>{dynamic cursor=Seen(view);cursor.gotoRange(Range(Now(view),start,end),false);});
    public void GoPage(WordView view,int page)=>Calls.Do(()=>{dynamic cursor=Seen(view);if(!Yes((object?)cursor.jumpToPage((short)page)))cursor.jumpToLastPage();});
    public int Page(WordView view)=>Calls.Do(()=>Whole((object?)Seen(view).getPage()));
    public (int Words,int Pages) Size(WordView view)=>Calls.Do(()=>{dynamic doc=Doc(view);return ((int)Whole(Get(doc,"WordCount")),(int)Whole(Get(doc.getCurrentController(),"PageCount")));});

    // ---- Comments and tracked changes
    static string Note(object of,string what)=>Get((dynamic)of,what) as string??"";
    public WordNote[] Notes(WordView view)=>Calls.Do(()=>Fresh(view).Notes.Select((n,i)=>{
        string on=LibreOffice.Text((object?)((dynamic)n.Field).getAnchor().getString());
        return new WordNote(i+1,Note(n.Field,"Author"),Note(n.Field,"Content"),on,n.At,Yes(Get((dynamic)n.Field,"Resolved")));
    }).ToArray());
    object Find(WordView view,WordNote note)=>Fresh(view).Notes is var all && note.Index<=all.Length && Note(all[note.Index-1].Field,"Content")==note.Text && Note(all[note.Index-1].Field,"Author")==note.Author?all[note.Index-1].Field:throw new InvalidOperationException("The comments changed, so I left them alone.");
    public void AddNote(WordView view,int start,int end,string text)=>Calls.Do(()=>{
        dynamic cursor=Range(Now(view),start,end),note=Doc(view).createInstance("com.sun.star.text.textfield.Annotation");
        note.setPropertyValue("Content",text);last=null;
        cursor.getText().insertTextContent(cursor,note,true);
    });
    static void Drop(object field){dynamic note=field;note.getAnchor().getText().removeTextContent(note);}
    public void DropNote(WordView view,WordNote note)=>Calls.Do(()=>{Drop(Find(view,note));last=null;});
    public void DropNotes(WordView view)=>Calls.Do(()=>{foreach(var (_,field) in Fresh(view).Notes.Reverse())Drop(field);last=null;});
    public void Resolve(WordView view,WordNote note,bool done)=>Calls.Do(()=>{((dynamic)Find(view,note)).setPropertyValue("Resolved",done);});
    public void Track(WordView view,bool on)=>Calls.Do(()=>{Doc(view).setPropertyValue("RecordChanges",on);});
    public int Changes(WordView view)=>Calls.Do(()=>((IEnumerable<object>)Each(Doc(view).getRedlines())).Count());
    public void Settle(WordView view,bool accept)=>Calls.Do(()=>{Order(Doc(view),accept?"AcceptAllTrackedChanges":"RejectAllTrackedChanges");last=null;});

    // ---- Files
    public void Save(WordView view)=>Calls.Do(()=>{LibreOffice.Save(Doc(view));});
    public string? Stamp(string path)=>LibreOffice.Stamp(path);
    public void Pdf(WordView view,string path)=>Calls.Do(()=>{LibreOffice.Pdf(Doc(view),"writer_pdf_Export",path,true);});
    public string New()=>LibreOffice.New("swriter");
    public void Group(WordView view,string? name)
    {
        try{dynamic undo=Doc(view).getUndoManager();if(name!=null)undo.enterUndoContext(name);else undo.leaveUndoContext();}
        catch(Exception e)when(e is COMException or RuntimeBinderException or InvalidOperationException){/* Then every change is a step of its own. */}
        if(name==null)last=null;
    }
}
