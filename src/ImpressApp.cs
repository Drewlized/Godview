using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CSharp.RuntimeBinder;
using static DrewOrbit.LibreOffice;

namespace DrewOrbit;

/// <summary>LibreOffice Impress behind the same jobs as PowerPoint. Every method must run on an STA thread.</summary>
internal sealed class ImpressApp:ISlide
{
    const string Kind="com.sun.star.presentation.PresentationDocument";
    public string Program=>"LibreOffice Impress";
    public bool Installed=>LibreOffice.Installed;
    public string? Missing()=>!Installed?"LibreOffice isn’t installed on this PC.":WindowsOf(Impress).Length>0?null:"LibreOffice Impress isn’t open. Open the presentation first, then ask again.";
    // A running show has a window of its own, with another title.
    public bool Ours(nint window)=>window!=0 && (WindowsOf(Impress).Contains(window) || Desktop.WindowsOf("soffice.bin").Contains(window));
    public nint[] Protected()=>[];
    static dynamic? Seek(string key)=>Docs(Kind,Impress).Select(d=>d.Doc).FirstOrDefault(d=>((string)Key((dynamic)d)).Equals(key,StringComparison.OrdinalIgnoreCase));
    static dynamic Deck(string key)=>Seek(key)??throw new InvalidOperationException("That presentation is no longer open.");
    static object[] Pages(object doc)
    {
        dynamic pages=((dynamic)doc).getDrawPages();
        return Enumerable.Range(0,(int)Whole((object?)pages.getCount())).Select(i=>(object)pages.getByIndex(i)).ToArray();
    }

    // ---- Which slide is which
    // Impress gives slides no number that stays. So each one gets an id here, and is known again by what is on it.
    // Copies are told apart by their order only, and then nothing is lost when two of them change places.
    readonly Dictionary<string,List<(int Id,string Sign)>> known=new(StringComparer.OrdinalIgnoreCase);
    static int next=1;
    static string Sign(object page){dynamic p=page;string name=LibreOffice.Text((object?)p.getName());return (Regex.IsMatch(name,@"^page\d+$")?"":name)+"|"+Whole((object?)p.getCount())+"|"+Title(page);}
    int[] Ids(string key,object[] pages)
    {
        var signs=pages.Select(Sign).ToArray();var was=known.TryGetValue(key,out var old)?old.ToList():[];var ids=new int[pages.Length];
        // The same place and the same look, then the same look elsewhere, then the same place with other words.
        for(int i=0;i<pages.Length;i++)if(i<was.Count && was[i].Sign==signs[i]){ids[i]=was[i].Id;was[i]=(0,"");}
        for(int i=0;i<pages.Length;i++)if(ids[i]==0 && was.FindIndex(w=>w.Id!=0 && w.Sign==signs[i]) is >=0 and var at){ids[i]=was[at].Id;was[at]=(0,"");}
        if(was.Count==pages.Length)for(int i=0;i<pages.Length;i++)if(ids[i]==0 && was[i].Id!=0){ids[i]=was[i].Id;was[i]=(0,"");}
        for(int i=0;i<pages.Length;i++)if(ids[i]==0)ids[i]=next++;
        known[key]=ids.Select((id,i)=>(id,signs[i])).ToList();
        return ids;
    }
    (object Doc,object[] Pages,int[] Ids) All(string key){object doc=Deck(key);var pages=Pages(doc);return (doc,pages,Ids(key,pages));}
    dynamic Page(string key,int id){var (_,pages,ids)=All(key);int at=Array.IndexOf(ids,id);return at<0?throw new InvalidOperationException("That slide is no longer there."):pages[at];}

    public DeckView[] Open()=>Calls.Do(()=>Docs(Kind,Impress).Select(d=>See(d.Doc,d.Window)).ToArray());
    public DeckView? Find(string key)=>Calls.Do(()=>Docs(Kind,Impress).Where(d=>((string)Key((dynamic)d.Doc)).Equals(key,StringComparison.OrdinalIgnoreCase)).Select(d=>See(d.Doc,d.Window)).FirstOrDefault());
    DeckView See(object of,nint window)
    {
        dynamic doc=of;var pages=Pages(of);var ids=Ids((string)Key(doc),pages);
        var slides=pages.Select((p,i)=>new SlideInfo(ids[i],i+1,Title(p),!Yes((object?)Get((dynamic)p,"Visible")))).ToArray();
        int current=0;
        if(Try(()=>doc.getCurrentController().getCurrentPage()) is {} seen){int n=Whole((object?)Get((dynamic)seen,"Number"));if(n>=1 && n<=ids.Length)current=ids[n-1];}
        var show=Show(of);int showing=0;
        if(show!=null){int at=Whole((object?)Try(()=>((dynamic)show).getCurrentSlideIndex()));if(at>=0 && at<ids.Length)showing=ids[at];}
        // Its window has a title that ends with the name of the document. When that isn't clear, -1 only says that there is a show.
        nint on=show==null?0:ShowOf(LibreOffice.Text((object?)Try(()=>doc.getTitle())));
        return new(window,(string)Name(doc),(string)Path(doc),slides,current,[],show==null?0:on!=0 && on!=window?on:-1,showing,Yes((object?)doc.isReadonly()));
    }
    static object? Try(Func<object?> look){try{return look();}catch(Exception e)when(e is COMException or RuntimeBinderException){return null;}}
    static object? Show(object doc){dynamic show=((dynamic)doc).getPresentation();return Yes((object?)show.isRunning())?(object?)show.getController():null;}
    static string Line(string s)=>Regex.Replace(s,@"\s+"," ").Trim();
    static string Title(object page)
    {
        foreach(var (_,shape) in Shapes(page,""))if(Part(shape)=="title")return Line(LibreOffice.Text((object?)((dynamic)shape).getString()));
        return "";
    }

    // ---- What is on a slide
    /// <summary>All shapes with a key: the place in the list, and for a group the places inside it.</summary>
    static IEnumerable<(string Key,object Shape)> Shapes(object of,string before)
    {
        dynamic all=of;int count=Whole((object?)all.getCount());
        for(int i=0;i<count;i++){
            object shape=all.getByIndex(i);
            if(Type(shape)=="GroupShape")foreach(var inner in Shapes(shape,before+i+"."))yield return inner;
            else yield return (before+i,shape);
        }
    }
    static string Type(object shape)=>LibreOffice.Text((object?)((dynamic)shape).getShapeType()).Split('.')[^1];
    static string Part(object shape)=>Type(shape) switch{"TitleTextShape"=>"title","OutlinerShape" or "SubtitleShape"=>"body",_=>"other"};
    static bool Fills(string type)=>type is "DateTimeShape" or "SlideNumberShape" or "FooterShape" or "HeaderShape";
    /// <summary>Paragraphs end in \r, and a new line inside one is \v.</summary>
    static string Said(object of)
    {
        string all=LibreOffice.Text((object?)((dynamic)of).getString());
        return !all.Contains('\n')?all:string.Join('\r',Each((object)of).Select(p=>LibreOffice.Text((object?)((dynamic)p).getString()).Replace('\n','\v')));
    }
    static void Say(object of,string text)
    {
        dynamic shape=of;
        if(!text.Contains('\v')){shape.setString(text.Replace('\r','\n'));return;}
        shape.setString("");dynamic cursor=shape.createTextCursor();
        foreach(string part in Regex.Split(text,"([\r\v])"))
            if(part=="\r")shape.insertControlCharacter(cursor,(short)0,false);
            else if(part=="\v")shape.insertControlCharacter(cursor,(short)1,false);
            else if(part!="")shape.insertString(cursor,part,false);
    }
    static IEnumerable<(string Key,object Cell)> Cells(string key,object shape)
    {
        dynamic model=Get((dynamic)shape,"Model")!,rows=model.getRows(),cols=model.getColumns();
        int high=Whole((object?)rows.getCount()),wide=Whole((object?)cols.getCount());
        for(int r=0;r<high;r++)for(int c=0;c<wide;c++){object cell=model.getCellByPosition(c,r);if(!Yes((object?)((dynamic)cell).isMerged()))yield return ($"{key}:{r}:{c}",cell);}
    }
    static IEnumerable<(string Key,string Kind,object Text)> Texts(object page)
    {
        foreach(var (key,shape) in Shapes(page,"")){
            string type=Type(shape);
            if(type=="TableShape")foreach(var (at,cell) in Cells(key,shape))yield return (at,"other",cell);
            else if(!Fills(type) && Has((dynamic)shape,"com.sun.star.drawing.Text"))yield return (key,Part(shape),shape);
        }
    }
    public (SlidePiece[] Pieces,bool Opaque) Look(string deck,int id)=>Calls.Do(()=>{
        object page=Page(deck,id);
        // Charts and other programs' objects can't be read.
        return (Texts(page).Select(t=>new SlidePiece(t.Key,t.Kind,Said(t.Text))).ToArray(),Shapes(page,"").Any(s=>Type(s.Shape) is "OLE2Shape" or "ChartShape"));
    });
    object? Of(string deck,int id,string piece)
    {
        object page=Page(deck,id);
        if(piece=="notes")return Shapes((object)((dynamic)page).getNotesPage(),"").Where(s=>Type(s.Shape)=="NotesShape").Select(s=>s.Shape).FirstOrDefault();
        return Texts(page).Where(t=>t.Key==piece).Select(t=>t.Text).FirstOrDefault();
    }
    object Sure(string deck,int id,string piece)=>Of(deck,id,piece)??throw new InvalidOperationException("That text is no longer there.");
    public string? Text(string deck,int id,string piece)=>Calls.Do(()=>Of(deck,id,piece) is {} text?Said(text):null);
    public string Mark(string deck,int id)=>Calls.Do(()=>{
        dynamic page=Page(deck,id);var all=new StringBuilder();
        all.Append(Whole((object?)Get(page,"Layout"))).Append('|').Append(Yes((object?)Get(page,"Visible")));
        foreach(var (key,shape) in Shapes((object)page,"")){dynamic at=((dynamic)shape).getPosition(),size=((dynamic)shape).getSize();all.Append($"\n{key} {Type(shape)} {(object?)at.X} {(object?)at.Y} {(object?)size.Width} {(object?)size.Height}");}
        foreach(var (key,_,text) in Texts((object)page))all.Append('\n').Append(key).Append('=').Append(Said(text));
        foreach(var (_,shape) in Shapes((object)page.getNotesPage(),""))if(Type(shape)=="NotesShape")all.Append("\nnotes ").Append(Said(shape));
        return all.ToString();
    });

    // ---- Changes
    // Impress has fixed layouts instead of a list in the file. The numbers are its own: title slide, title and text, only a title, empty.
    static readonly (string Name,int[] Kinds,short Layout)[] Plans=[("Title Slide",[3,4],0),("Title and Content",[1,7],1),("Title Only",[1],19),("Blank",[],20)];
    public (string Name,int[] Kinds)[] Layouts(string deck,int near)=>Plans.Select(p=>(p.Name,p.Kinds)).ToArray();
    void Keep(string deck,int index,int id){known[deck].Insert(Math.Min(index,known[deck].Count),(id,"new"));}
    public int Add(string deck,int index,int near,int layout)
    {
        var (doc,pages,_)=Calls.Do(()=>All(deck));int id=next++;
        object master=Calls.Do(()=>(object)((dynamic)(near==0?pages.LastOrDefault()??throw new InvalidOperationException("This presentation has no slides."):Page(deck,near))).getMasterPage());
        // A new slide always comes behind another one.
        Calls.Do(()=>{((dynamic)doc).getDrawPages().insertNewByIndex(Math.Max(0,index-1));});
        Keep(deck,Math.Max(1,index),id);
        return Calls.Then("The new slide is there, but I couldn’t go on.",()=>{
            dynamic page=Page(deck,id);
            page.setMasterPage(master);page.setPropertyValue("Layout",Plans[layout].Layout);
            // What it holds now is how it is known.
            All(deck);
            if(index==0)Shift(deck,id,0);
            return id;
        });
    }
    public int Duplicate(string deck,int id)
    {
        int made=next++;
        Calls.Do(()=>{
            object page=Page(deck,id);int at=known[deck].FindIndex(k=>k.Id==id);
            ((dynamic)Deck(deck)).duplicate(page);
            known[deck].Insert(at+1,(made,known[deck][at].Sign));
        });
        return made;
    }
    public void Delete(string deck,int id)=>Calls.Do(()=>{object page=Page(deck,id);((dynamic)Deck(deck)).getDrawPages().remove(page);known[deck].RemoveAll(k=>k.Id==id);});
    /// <summary>Impress can only move the slide in view, one step or all the way. The view goes back afterwards.</summary>
    void Shift(string deck,int id,int index)
    {
        var (doc,pages,ids)=All(deck);int at=Array.IndexOf(ids,id);
        if(at<0)throw new InvalidOperationException("That slide is no longer there.");
        dynamic view=((dynamic)doc).getCurrentController();
        int seen=Whole((object?)Get(view.getCurrentPage(),"Number"));int back=seen>=1 && seen<=ids.Length?ids[seen-1]:0;
        view.setCurrentPage(pages[at]);
        // First and last are one step each, so a long way has the shorter choice.
        void Step(string command,int to){Order((dynamic)doc,command);var list=known[deck];var one=list[at];list.RemoveAt(at);list.Insert(to,one);at=to;}
        if(index<at-index)Step("MovePageFirst",0);else if(pages.Length-1-index<index-at)Step("MovePageLast",pages.Length-1);
        for(int n=0;at!=index && n<2000;n++)Step(at>index?"MovePageUp":"MovePageDown",at>index?at-1:at+1);
        var now=Pages(doc);
        if(back!=0 && back!=id)view.setCurrentPage(now[known[deck].FindIndex(k=>k.Id==back)]);
        if(Sign(now[index])!=known[deck][index].Sign)throw new InvalidOperationException("LibreOffice Impress didn’t move it.");
    }
    public void Move(string deck,int id,int index)=>Calls.Do(()=>{Shift(deck,id,index);});
    public void Hide(string deck,int id,bool hidden)=>Calls.Do(()=>{Page(deck,id).setPropertyValue("Visible",!hidden);});
    public void SetText(string deck,int id,string piece,string text)=>Calls.Do(()=>{Say(Sure(deck,id,piece),text);});
    /// <summary>A cursor over some letters of one text.</summary>
    static dynamic Range(object of,int start,int length)
    {
        dynamic cursor=((dynamic)of).createTextCursor();cursor.gotoStart(false);
        if(start>0)cursor.goRight((short)start,false);
        if(length>0)cursor.goRight((short)length,true);
        return cursor;
    }
    public void Change(string deck,int id,string piece,Swap swap)=>Calls.Do(()=>{
        object of=Sure(deck,id,piece);string all=Said(of);
        if(swap.Start+swap.Old.Length>all.Length || all.Substring(swap.Start,swap.Old.Length)!=swap.Old || swap.Old=="" && swap.Start!=all.Length)throw new InvalidOperationException("The text changed while I was working on it.");
        if(all.Length>32000)throw new InvalidOperationException("That text is too long for me to change parts of it.");
        dynamic cursor=Range(of,swap.Start,swap.Old.Length);
        if(LibreOffice.Text((object?)cursor.getString())!=swap.Old.Replace('\r','\n').Replace('\v','\n'))throw new InvalidOperationException("I couldn’t mark exactly those words, so I left them.");
        cursor.setString(swap.Now.Replace('\r','\n'));
    });
    static object Point(int x,int y){dynamic at=Manager().Bridge_GetStruct("com.sun.star.awt.Point");at.X=x;at.Y=y;return at;}
    static object Size(int width,int height){dynamic size=Manager().Bridge_GetStruct("com.sun.star.awt.Size");size.Width=width;size.Height=height;return size;}
    public string AddBox(string deck,int id)
    {
        object made=Calls.Do(()=>{
            dynamic page=Page(deck,id);int wide=Whole((object?)Get(page,"Width")),high=Whole((object?)Get(page,"Height")),top=high*45/100;
            // The first height where nothing is in the way, from below upwards. Otherwise the middle.
            var taken=Shapes((object)page,"").Select(s=>(Top:(int)Whole((object?)((dynamic)s.Shape).getPosition().Y),High:(int)Whole((object?)((dynamic)s.Shape).getSize().Height))).Where(t=>t.High<high*95/100).ToArray();
            for(int y=high*84/100;y>high/20;y-=400)if(taken.All(t=>t.Top+t.High<=y || t.Top>=y+1400)){top=y;break;}
            dynamic box=Deck(deck).createInstance("com.sun.star.drawing.TextShape");
            box.setPosition(Point(wide/10,top));box.setSize(Size(wide*8/10,1400));
            page.add(box);
            return (object)box;
        });
        return Calls.Then("An empty text box was added.",()=>{_=made;dynamic page=Page(deck,id);return ((int)Whole((object?)page.getCount())-1).ToString();});
    }
    public void DeleteBox(string deck,int id,string piece)=>Calls.Do(()=>{
        dynamic page=Page(deck,id);
        foreach(var (key,shape) in Shapes((object)page,""))if(key==piece){page.remove(shape);return;}
        throw new InvalidOperationException("That text box is no longer there.");
    });

    (object Page,int Wide,int High) Room(string deck,int id){dynamic page=Page(deck,id);return ((object)page,Whole((object?)Get(page,"Width")),Whole((object?)Get(page,"Height")));}
    string LastKey(string deck,int id){dynamic page=Page(deck,id);return ((int)Whole((object?)page.getCount())-1).ToString();}
    public string AddTable(string deck,int id,string[][] cells,bool titled)
    {
        int rows=cells.Length,cols=cells[0].Length;
        object made=Calls.Do(()=>{
            var (on,wide,high)=Room(deck,id);dynamic table=Deck(deck).createInstance("com.sun.star.drawing.TableShape");
            table.setPosition(Point(wide*8/100,high*24/100));table.setSize(Size(wide*84/100,Math.Min(high*68/100,rows*high*7/100)));
            ((dynamic)on).add(table);
            return (object)table;
        });
        return Calls.Then("The table is on the slide, but not everything is in it.",()=>{
            dynamic model=Get((dynamic)made,"Model")!;
            if(rows>1)model.getRows().insertByIndex(1,rows-1);
            if(cols>1)model.getColumns().insertByIndex(1,cols-1);
            for(int r=0;r<rows;r++)for(int c=0;c<cols;c++){
                dynamic cell=model.getCellByPosition(c,r);cell.setString(cells[r][c]);
                cell.setPropertyValue("CharHeight",rows<=6?18f:rows<=10?14f:11f);
                if(titled && r==0)cell.setPropertyValue("CharWeight",150f);
            }
            return LastKey(deck,id);
        });
    }
    public string AddPicture(string deck,int id,string path,string alt)
    {
        Calls.Do(()=>{
            var (graphic,across,down)=LibreOffice.Picture(path);var (on,wide,high)=Room(deck,id);
            double fit=Math.Min(wide*0.84/across,high*0.68/down);int w=(int)(across*fit),h=(int)(down*fit);
            dynamic picture=Deck(deck).createInstance("com.sun.star.drawing.GraphicObjectShape");
            picture.setPosition(Point((wide-w)/2,high*24/100+(high*68/100-h)/2));picture.setSize(Size(w,h));
            picture.setPropertyValue("Graphic",graphic);picture.setPropertyValue("Description",alt);
            ((dynamic)on).add(picture);
        });
        return Calls.Then("The picture is on the slide.",()=>LastKey(deck,id));
    }

    // ---- Looks
    public TextLook Letters(string deck,int id,string piece,int start,int length)=>Calls.Do(()=>{
        object of=Sure(deck,id,piece);string all=Said(of);TextLook? look=null;
        // A mark between two paragraphs has no look, and one cursor over several paragraphs gives only the first one's.
        foreach(var (from,many) in Parts(all,start,length)){
            TextLook one=LibreOffice.Look((object)Range(of,from,many));
            look=look==null?one:look.And(one);
        }
        return look??LibreOffice.Look((object)Range(of,start,0));
    });
    static IEnumerable<(int Start,int Length)> Parts(string all,int start,int length)
    {
        for(int at=start,end=start+length;at<end;){int stop=all.IndexOf('\r',at);if(stop<0 || stop>end)stop=end;if(stop>at)yield return (at,stop-at);at=stop+1;}
    }
    public void Dress(string deck,int id,string piece,int start,int length,TextLook look)
    {
        bool changed=false;
        foreach(var (from,many) in Calls.Do(()=>Parts(Said(Sure(deck,id,piece)),start,length).ToArray())){
            void Set()=>LibreOffice.Dress((object)Range(Sure(deck,id,piece),from,many),look);
            if(changed)Calls.Then("Part of the look changed.",()=>{Set();return 0;});else Calls.Do(Set);
            changed=true;
        }
    }
    public bool? Numbered(string deck,int id)=>Calls.Do<bool?>(()=>{
        dynamic page=Page(deck,id);
        bool on=Yes((object?)Get(page,"IsPageNumberVisible"));
        return on || Shapes((object)page.getMasterPage(),"").Any(s=>Type(s.Shape)=="SlideNumberShape")?on:null;
    });
    public void Number(string deck,int id,bool on)=>Calls.Do(()=>{Page(deck,id).setPropertyValue("IsPageNumberVisible",on);});

    // ---- Showing
    public void Go(DeckView view,int id)=>Calls.Do(()=>{object page=Page(view.Key,id);Deck(view.Key).getCurrentController().setCurrentPage(page);});
    static object Running(string deck)=>Show((object)Deck(deck))??throw new InvalidOperationException("The slide show is no longer running.");
    public void StartShow(string deck,int id)
    {
        bool running=Calls.Do(()=>Show((object)Deck(deck))!=null);
        if(!running)Calls.Do(()=>{Deck(deck).getPresentation().start();});
        // It takes a moment until the show is there.
        for(int n=0;n<40 && Calls.Do(()=>Show((object)Deck(deck))==null);n++)System.Threading.Thread.Sleep(100);
        if(id!=0)Calls.Then("The slide show is running, but not from the slide you asked for.",()=>{var (_,_,ids)=All(deck);((dynamic)Running(deck)).gotoSlideIndex(Array.IndexOf(ids,id));return 0;});
        // LibreOffice starts at the slide that is open. "Start the slide show" means from the beginning.
        else if(!running)Calls.Then("The slide show is running, but maybe not from the first slide.",()=>{((dynamic)Running(deck)).gotoSlideIndex(0);return 0;});
    }
    public void StepShow(string deck,bool forward)=>Calls.Do(()=>{dynamic show=Running(deck);if(forward)show.gotoNextEffect();else show.gotoPreviousEffect();});
    public void EndShow(string deck)=>Calls.Do(()=>{Deck(deck).getPresentation().end();});

    // ---- Files
    public void Save(string deck)=>Calls.Do(()=>{LibreOffice.Save(Deck(deck));});
    public string? FileMark(string path)=>LibreOffice.Stamp(path);
    public void Pdf(string deck,string path,bool replace)=>Calls.Do(()=>{LibreOffice.Pdf(Deck(deck),"impress_pdf_Export",path,replace);});
    public string New()=>LibreOffice.New("simpress");
}
