using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.CSharp.RuntimeBinder;

namespace DrewOrbit;

/// <summary>
/// The PowerPoint that is open on this PC, through its own object model. Every method must run on an STA thread.
/// Only New starts PowerPoint or makes a presentation, only Save saves, and only Pdf writes another file.
/// </summary>
internal sealed class SlideApp:ISlide
{
    const string Id="PowerPoint.Application";
    static readonly OfficeCom Com=new("PowerPoint","PowerPoint is busy, or a box is open in it. Close the box, then ask again.");
    // The comments beside "dynamic" name PowerPoint's type. A check outside the app builds this file against those types.
    // Yes and no are -1 and 0 in PowerPoint.
    const int Yes=-1,No=0;
    static T Do<T>(Func<T> work)=>Com.Do(work);
    static void Do(Action work)=>Com.Do(work);
    static bool Refused(COMException e)=>(uint)e.HResult is 0x80010001 or 0x8001010A or 0x800AC472 or 0x800706BA or 0x800706BE or 0x80010108;
    /// <summary>For a property that some views and versions don't have. A busy PowerPoint still counts as busy.</summary>
    static T Try<T>(Func<T> look,T otherwise){try{return look();}catch(COMException e)when(!Refused(e)){return otherwise;}catch(RuntimeBinderException){return otherwise;}}

    public bool Installed=>OfficeCom.Installed(Id);
    public bool Ours(nint window)=>window!=0 && Desktop.WindowsOf("powerpnt").Contains(window);
    public string? Missing()
    {
        if(!Installed)return "PowerPoint isn’t installed on this PC, so I can’t do that directly. I can only work this way with the PowerPoint desktop app.";
        if(Desktop.WindowsOf("powerpnt").Length==0)return "PowerPoint isn’t open. Open the presentation first, then ask again.";
        return Do(Running)==null?"PowerPoint is open, but it doesn’t let me in. If it runs as administrator, close it and start it the usual way.":null;
    }
    static object? Running()
    {
        if(OfficeCom.Running(Id) is {} app)return app;
        // PowerPoint is not on the list of running programs until it was in the background once.
        foreach(nint h in Desktop.WindowsOf("powerpnt"))
            if(Desktop.OfficeWindow(h,"MDIClient","mdiClass","paneClassDC") is {} found){dynamic/*DocumentWindow*/ window=(dynamic/*DocumentWindow*/)found;return (object)window.Application;}
        return null;
    }
    static dynamic/*Application*/ App()=>(dynamic/*Application*/)(Running()??throw new InvalidOperationException("PowerPoint was closed."));
    static string Key(object of){dynamic/*Presentation*/ deck=(dynamic/*Presentation*/)of;return (string)deck.Path==""?(string)deck.Name:(string)deck.FullName;}
    static dynamic/*Presentation*/? Seek(string key)
    {
        foreach(dynamic/*Presentation*/ deck in App().Presentations)if(Key((object)deck).Equals(key,StringComparison.OrdinalIgnoreCase))return deck;
        return null;
    }
    static dynamic/*Presentation*/ Deck(string key)=>Seek(key)??throw new InvalidOperationException("That presentation is no longer open.");
    static dynamic/*Slide*/ Slide(string key,int id)
    {
        dynamic/*Presentation*/ deck=Deck(key);
        try{return deck.Slides.FindBySlideID(id);}
        catch(COMException e)when(!Refused(e)){throw new InvalidOperationException("That slide is no longer there.");}
    }

    public nint[] Protected()=>Do(()=>{
        var found=new List<nint>();
        foreach(dynamic/*ProtectedViewWindow*/ window in App().ProtectedViewWindows)found.Add((nint)Try(()=>(int)window.HWND,0));
        return found.ToArray();
    });
    public DeckView[] Open()=>Do(()=>{
        dynamic/*Application*/ app=App();
        var all=new List<DeckView>();
        // Of several windows of one presentation, the one that was used last counts.
        nint active=0;
        foreach(dynamic/*DocumentWindow*/ window in app.Windows){
            nint h=Handle((object)window);
            if((int)window.Active!=No)active=h;
            all.Add(See((object)window.Presentation,(object)window,h));
        }
        // A show that was opened by itself has no window to edit in.
        foreach(dynamic/*SlideShowWindow*/ show in app.SlideShowWindows){
            string key=Key((object)show.Presentation);
            if(all.All(d=>d.Key!=key))all.Add(See((object)show.Presentation,null,0));
        }
        return all.GroupBy(d=>d.Key).Select(g=>g.FirstOrDefault(d=>d.Window==active)??g.First()).ToArray();
    });
    public DeckView? Find(string key)=>Do(()=>{
        dynamic/*Presentation*/? deck=Seek(key);
        if(deck==null)return null;
        dynamic/*DocumentWindow*/? window=(int)deck!.Windows.Count>0?deck!.Windows[1]:null;
        return See((object)deck!,(object?)window,window==null?0:Handle((object)window!));
    });
    static nint Handle(object of)
    {
        dynamic/*DocumentWindow*/ window=(dynamic/*DocumentWindow*/)of;
        int h=Try(()=>(int)window.HWND,0);
        if(h!=0)return h;
        // Without a handle, PowerPoint's caption is the only sign that is left.
        foreach(nint one in Desktop.WindowsOf("powerpnt"))
            if(Desktop.OfficeWindow(one,"MDIClient","mdiClass","paneClassDC") is {} found && (string)((dynamic/*DocumentWindow*/)found).Caption==(string)window.Caption)return one;
        return 0;
    }
    static DeckView See(object of,object? window,nint h)
    {
        dynamic/*Presentation*/ deck=(dynamic/*Presentation*/)of;
        var slides=new List<SlideInfo>();
        foreach(dynamic/*Slide*/ s in deck.Slides)slides.Add(new((int)s.SlideID,(int)s.SlideNumber,Title((object)s),(int)s.SlideShowTransition.Hidden!=No));
        int current=window==null?0:Current(window),showing=0;nint show=0;
        int[] selected=window==null?[]:Selected(window);
        string key=Key(of);
        foreach(dynamic/*SlideShowWindow*/ one in deck.Application.SlideShowWindows){
            if(Key((object)one.Presentation)!=key)continue;
            show=Try(()=>(int)one.HWND,0) is not 0 and var hwnd?hwnd:-1;
            // 5 is the black screen after the last slide.
            showing=(int)one.View.State==5?0:Try(()=>(int)one.View.Slide.SlideID,0);
        }
        return new(h,(string)deck.Name,(string)deck.Path==""?"":(string)deck.FullName,slides.ToArray(),current,selected,show,showing,(int)deck.ReadOnly!=No,Try(()=>(bool)deck.Final,false));
    }
    static string Line(string? s)=>System.Text.RegularExpressions.Regex.Replace(s??"",@"[\s\v]+"," ").Trim();
    static string Title(object of){dynamic/*Slide*/ s=(dynamic/*Slide*/)of;return (int)s.Shapes.HasTitle==No?"":Line(Try(()=>(string)s.Shapes.Title.TextFrame.TextRange.Text,""));}
    static int Current(object of)
    {
        dynamic/*DocumentWindow*/ window=(dynamic/*DocumentWindow*/)of;
        // 9 is the normal view, 1 a single slide, 3 the notes page. The others show no slide, or a layout.
        if((int)window.ViewType is 9 or 1 or 3 && Try(()=>(int)((dynamic/*Slide*/)window.View.Slide).SlideID,0) is not 0 and var id)return id;
        return Selected(of) is [var one]?one:0;
    }
    // 1 means that slides are selected, not something on them.
    static int[] Selected(object of)=>Try(()=>{
        dynamic/*DocumentWindow*/ window=(dynamic/*DocumentWindow*/)of;
        var ids=new List<int>();
        if((int)window.Selection.Type==1)foreach(dynamic/*Slide*/ s in window.Selection.SlideRange)ids.Add((int)s.SlideID);
        return ids.ToArray();
    },[]);

    // ---- What is on a slide
    static IEnumerable<object> Shapes(object slide)
    {
        foreach(dynamic/*Shape*/ shape in ((dynamic/*Slide*/)slide).Shapes){
            // 6 is a group. Its items come as one flat list, also from groups inside it.
            if((int)shape.Type==6)foreach(dynamic/*Shape*/ inner in shape.GroupItems)yield return (object)inner;
            else yield return (object)shape;
        }
    }
    /// <summary>14 is a placeholder. The numbers are PowerPoint's own for title, text, date and so on.</summary>
    static int Kind(object of){dynamic/*Shape*/ shape=(dynamic/*Shape*/)of;return (int)shape.Type==14?Try(()=>(int)shape.PlaceholderFormat.Type,0):0;}
    static string Said(object range)=>(string?)((dynamic/*TextRange*/)range).Text??"";
    static IEnumerable<(string Key,object Range)> Cells(object of)
    {
        dynamic/*Shape*/ shape=(dynamic/*Shape*/)of;dynamic/*Table*/ table=shape.Table;
        int rows=(int)table.Rows.Count,cols=(int)table.Columns.Count;var seen=new HashSet<string>();
        for(int r=1;r<=rows;r++)for(int c=1;c<=cols;c++){
            dynamic/*Cell*/ cell=table.Cell(r,c);
            // Merged cells all give the same text, at the same place.
            if(!seen.Add($"{(float)cell.Shape.Left:0} {(float)cell.Shape.Top:0}"))continue;
            yield return ($"{(int)shape.Id}:{r}:{c}",(object)cell.Shape.TextFrame.TextRange);
        }
    }
    public (SlidePiece[] Pieces,bool Opaque) Look(string deck,int id)=>Do(()=>{
        var found=new List<SlidePiece>();bool opaque=false;
        foreach(object one in Shapes((object)Slide(deck,id))){
            dynamic/*Shape*/ shape=(dynamic/*Shape*/)one;
            if((int)shape.HasTable!=No){foreach(var (key,range) in Cells((object)shape))found.Add(new(key,"other",Said(range)));continue;}
            if((int)shape.HasChart!=No || Try(()=>(int)shape.HasSmartArt!=No,false)){opaque=true;continue;}
            if((int)shape.HasTextFrame==No)continue;
            int kind=Kind((object)shape);
            // Slide number and date fill themselves in.
            if(kind is 13 or 16)continue;
            found.Add(new(((int)shape.Id).ToString(),kind is 1 or 3 or 5?"title":kind is 2 or 6 or 7 or 17?"body":"other",Said((object)shape.TextFrame.TextRange)));
        }
        return (found.ToArray(),opaque);
    });
    /// <summary>Null when it is gone. For notes, making is false while only looking, because PowerPoint adds a page for them.</summary>
    static dynamic/*TextRange*/? Range(string deck,int id,string piece)
    {
        dynamic/*Slide*/ slide=Slide(deck,id);
        if(piece=="notes"){
            foreach(dynamic/*Shape*/ shape in slide.NotesPage.Shapes)if(Kind((object)shape)==2 && (int)shape.HasTextFrame!=No)return shape.TextFrame.TextRange;
            return null;
        }
        string[] parts=piece.Split(':');
        foreach(object one in Shapes((object)slide)){
            dynamic/*Shape*/ shape=(dynamic/*Shape*/)one;
            if(((int)shape.Id).ToString()!=parts[0])continue;
            if(parts.Length==1)return (int)shape.HasTextFrame!=No?shape.TextFrame.TextRange:null;
            if((int)shape.HasTable==No || int.Parse(parts[1])>(int)shape.Table.Rows.Count || int.Parse(parts[2])>(int)shape.Table.Columns.Count)return null;
            return shape.Table.Cell(int.Parse(parts[1]),int.Parse(parts[2])).Shape.TextFrame.TextRange;
        }
        return null;
    }
    static dynamic/*TextRange*/ Sure(string deck,int id,string piece)=>Range(deck,id,piece)??throw new InvalidOperationException("That text is no longer there.");
    public string? Text(string deck,int id,string piece)=>Do(()=>{
        // Asking for the notes page would make one, so look first whether there is any.
        if(piece=="notes" && !HasNotes((object)Slide(deck,id)))return "";
        dynamic/*TextRange*/? range=Range(deck,id,piece);
        return range==null?null:Said((object)range!);
    });
    static bool HasNotes(object slide)=>Try(()=>(int)((dynamic/*Slide*/)slide).HasNotesPage!=No,true);
    public string Mark(string deck,int id)=>Do(()=>{
        dynamic/*Slide*/ slide=Slide(deck,id);
        var all=new StringBuilder();
        all.Append((string)slide.CustomLayout.Name).Append('|').Append((int)slide.Comments.Count).Append('|').Append((int)slide.SlideShowTransition.Hidden);
        foreach(object one in Shapes((object)slide)){
            dynamic/*Shape*/ shape=(dynamic/*Shape*/)one;
            all.Append($"\n{(int)shape.Id} {(int)shape.Type} {(float)shape.Left:0} {(float)shape.Top:0} {(float)shape.Width:0}|");
            if((int)shape.HasTable!=No)foreach(var (key,range) in Cells((object)shape))all.Append(key).Append('=').Append(Said(range)).Append('|');
            else if((int)shape.HasTextFrame!=No && Kind((object)shape) is not (13 or 16))all.Append(Said((object)shape.TextFrame.TextRange));
        }
        if(HasNotes((object)slide))foreach(dynamic/*Shape*/ shape in slide.NotesPage.Shapes)if(Kind((object)shape)==2 && (int)shape.HasTextFrame!=No)all.Append("\nnotes ").Append(Said((object)shape.TextFrame.TextRange));
        return all.ToString();
    });

    // ---- Changes. Each Do makes one, because a call that PowerPoint turned away is tried again.
    static dynamic/*CustomLayouts*/ LayoutsOf(string deck,int near)=>near==0?Deck(deck).SlideMaster.CustomLayouts:Slide(deck,near).CustomLayout.Design.SlideMaster.CustomLayouts;
    public (string Name,int[] Kinds)[] Layouts(string deck,int near)=>Do(()=>{
        var all=new List<(string,int[])>();
        foreach(dynamic/*CustomLayout*/ layout in LayoutsOf(deck,near)){
            var kinds=new List<int>();
            foreach(dynamic/*Shape*/ shape in layout.Shapes)if(Kind((object)shape) is not (0 or 13 or 14 or 15 or 16) and var kind)kinds.Add(kind);
            all.Add(((string)layout.Name,kinds.ToArray()));
        }
        return all.ToArray();
    });
    public int Add(string deck,int index,int near,int layout)
    {
        object made=Do(()=>{dynamic/*CustomLayout*/ chosen=LayoutsOf(deck,near)[layout+1];return (object)Deck(deck).Slides.AddSlide(index+1,chosen);});
        return Com.Then("The new slide is there, but I couldn’t go on.",()=>(int)((dynamic/*Slide*/)made).SlideID);
    }
    public int Duplicate(string deck,int id)
    {
        object made=Do(()=>{dynamic/*Slide*/ slide=Slide(deck,id);return (object)slide.Duplicate();});
        return Com.Then("The slide was duplicated, but I couldn’t check it.",()=>(int)((dynamic/*SlideRange*/)made)[1].SlideID);
    }
    public void Delete(string deck,int id)=>Do(()=>{Slide(deck,id).Delete();});
    public void Move(string deck,int id,int index)=>Do(()=>{Slide(deck,id).MoveTo(index+1);});
    public void Hide(string deck,int id,bool hidden)=>Do(()=>{Slide(deck,id).SlideShowTransition.Hidden=(dynamic/*MsoTriState*/)(hidden?Yes:No);});
    public void SetText(string deck,int id,string piece,string text)=>Do(()=>{Sure(deck,id,piece).Text=text;});
    public void Change(string deck,int id,string piece,Swap swap)=>Do(()=>{
        dynamic/*TextRange*/ range=Sure(deck,id,piece);string all=Said((object)range);
        if(swap.Start+swap.Old.Length>all.Length || all.Substring(swap.Start,swap.Old.Length)!=swap.Old || swap.Old=="" && swap.Start!=all.Length)throw new InvalidOperationException("The text changed while I was working on it.");
        if(swap.Old==""){range.InsertAfter(swap.Now);return;}
        dynamic/*TextRange*/ part=range.Characters(swap.Start+1,swap.Old.Length);
        // PowerPoint may count some signs in its own way. Then the wrong letters would go.
        if(Said((object)part)!=swap.Old)throw new InvalidOperationException("I couldn’t mark exactly those words, so I left them.");
        if(swap.Now=="")part.Delete();else part.Text=swap.Now;
    });
    public string AddBox(string deck,int id)
    {
        object made=Do(()=>{
            dynamic/*Slide*/ slide=Slide(deck,id);
            float wide=(float)Deck(deck).PageSetup.SlideWidth,high=(float)Deck(deck).PageSetup.SlideHeight,left=wide*0.1f,width=wide*0.8f,top=high*0.45f;
            // The first height where nothing is in the way, from below upwards. Otherwise the middle.
            var taken=new List<(float Top,float Bottom)>();
            foreach(object one in Shapes((object)slide)){dynamic/*Shape*/ shape=(dynamic/*Shape*/)one;if((float)shape.Height<high*0.95f)taken.Add(((float)shape.Top,(float)shape.Top+(float)shape.Height));}
            for(float y=high*0.84f;y>high*0.05f;y-=12)if(taken.All(t=>t.Bottom<=y || t.Top>=y+40)){top=y;break;}
            // 1 is text that runs from left to right.
            return (object)slide.Shapes.AddTextbox((dynamic/*MsoTextOrientation*/)1,left,top,width,40f);
        });
        return Com.Then("An empty text box was added.",()=>((int)((dynamic/*Shape*/)made).Id).ToString());
    }
    public void DeleteBox(string deck,int id,string piece)=>Do(()=>{
        foreach(object one in Shapes((object)Slide(deck,id))){dynamic/*Shape*/ shape=(dynamic/*Shape*/)one;if(((int)shape.Id).ToString()==piece){shape.Delete();return;}}
        throw new InvalidOperationException("That text box is no longer there.");
    });

    // ---- Showing
    static dynamic/*SlideShowWindow*/? ShowOf(string deck)
    {
        foreach(dynamic/*SlideShowWindow*/ show in App().SlideShowWindows)if(Key((object)show.Presentation).Equals(deck,StringComparison.OrdinalIgnoreCase))return show;
        return null;
    }
    static dynamic/*SlideShowView*/ ViewOf(string deck)=>(ShowOf(deck)??throw new InvalidOperationException("The slide show is no longer running.")).View;
    public void Go(DeckView view,int id)=>Do(()=>{
        int index=(int)Slide(view.Key,id).SlideIndex;
        foreach(dynamic/*DocumentWindow*/ window in Deck(view.Key).Windows)
            if(view.Window==0 || Handle((object)window)==view.Window){window.View.GotoSlide(index);return;}
        throw new InvalidOperationException("That window is no longer open.");
    });
    public void StartShow(string deck,int id)
    {
        bool runs=Do(()=>ShowOf(deck)!=null);
        if(!runs)Do(()=>{Deck(deck).SlideShowSettings.Run();});
        if(id==0)return;
        // Going there afterwards leaves the person's own show settings alone.
        void To(){int index=(int)Slide(deck,id).SlideIndex;ViewOf(deck).GotoSlide(index,(dynamic/*MsoTriState*/)Yes);}
        if(runs)Do(To);else Com.Then("The slide show is running, but not from the slide you asked for.",()=>{To();return 0;});
    }
    public void StepShow(string deck,bool forward)=>Do(()=>{dynamic/*SlideShowView*/ view=ViewOf(deck);if(forward)view.Next();else view.Previous();});
    public void EndShow(string deck)=>Do(()=>{ViewOf(deck).Exit();});

    // ---- Files
    public void Save(string deck)
    {
        Do(()=>{Deck(deck).Save();});
        if(!Com.Then("PowerPoint was told to save, but I couldn’t check it.",()=>(int)Deck(deck).Saved!=No))throw new InvalidOperationException("PowerPoint didn’t confirm that it saved.");
    }
    public string? FileMark(string path){var file=new FileInfo(path);return file.Exists?file.Length+" "+file.LastWriteTimeUtc.Ticks:null;}
    public void Pdf(string deck,string path,bool replace)
    {
        // A copy keeps the presentation's own name and place. It is made elsewhere first, so a failure can't spoil the old PDF.
        // ExportAsFixedFormat does not work this way, because its print range can't be left out.
        string folder=Path.Combine(Path.GetTempPath(),"slides-"+Guid.NewGuid().ToString("N")),made=Path.Combine(folder,"slides.pdf");
        try{
            Directory.CreateDirectory(folder);
            int saved=Do(()=>(int)Deck(deck).Saved);
            // 32 is PDF.
            Do(()=>{Deck(deck).SaveCopyAs(made,(dynamic/*PpSaveAsFileType*/)32,(dynamic/*MsoTriState*/)(-2));});
            if(Do(()=>(int)Deck(deck).Saved)!=saved)Do(()=>{Deck(deck).Saved=(dynamic/*MsoTriState*/)saved;});
            var start=new byte[4];
            using(var file=File.OpenRead(made))if(file.Read(start)!=4 || Encoding.ASCII.GetString(start)!="%PDF")throw new InvalidOperationException("PowerPoint didn’t make a PDF.");
            File.Move(made,path,replace);
        }
        catch(FileNotFoundException){throw new InvalidOperationException("PowerPoint didn’t make a PDF.");}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){throw new InvalidOperationException("I couldn’t put the PDF in that folder. It may be open in another program, or the folder may be protected.");}
        finally{try{Directory.Delete(folder,true);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
    }
    public string New()
    {
        object app=Do(()=>{
            if(Running() is {} runs)return runs;
            dynamic/*Application*/ fresh=(dynamic/*Application*/)Activator.CreateInstance(Type.GetTypeFromProgID(Id,true)!)!;
            fresh.Visible=(dynamic/*MsoTriState*/)Yes;
            return (object)fresh;
        });
        object made=Do(()=>(object)((dynamic/*Application*/)app).Presentations.Add((dynamic/*MsoTriState*/)Yes));
        const string done="The new presentation is open.";
        string name=Com.Then(done,()=>(string)((dynamic/*Presentation*/)made).Name);
        // As PowerPoint does itself: the first layout, which is the title slide.
        Com.Then(done+" It is still empty.",()=>{dynamic/*Presentation*/ deck=(dynamic/*Presentation*/)made;if((int)deck.Slides.Count==0)deck.Slides.AddSlide(1,deck.SlideMaster.CustomLayouts[1]);return 0;});
        return name;
    }
}
