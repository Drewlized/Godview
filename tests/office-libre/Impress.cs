using DrewOrbit;

static class ImpressChecks
{
    static ImpressApp app=null!;static SlideJobs jobs=null!;static JobChange[] changes=[];static nint front;static DeckView? was;
    static dynamic Doc=>LibreOffice.Docs("com.sun.star.presentation.PresentationDocument",LibreOffice.Impress).First(d=>d.Window==front).Doc;
    static DeckView View=>app.Open().First(v=>v.Window==front);
    static DirectStep Plan(string text)=>jobs.Prepare(DirectRequest.Read(text,FrontApp.PowerPoint,DateTime.Now) is {Office:[var job,..]}?job:throw new Exception("not read: "+text));
    static string Finish(DirectStep s){if(s.Run==null)return (s.Reply??"")+(s.Question??"");var (report,_)=s.Run(()=>{});changes=report.Changes.ToArray();return report.Text;}
    static string Do(string text)=>Finish(Plan(text));
    static string Yes(DirectStep s)=>Finish(s with{Question=null});
    static string Back(){string all="";foreach(var c in changes.Reverse())if(c.Undo?.Back is not {} back)return "no way back: "+c.Undo?.Why;else if(back() is {} why)all+=why;return changes.Length==0?"nothing":all==""?"back":all;}
    /// <summary>Every slide with its texts.</summary>
    static string Show()=>string.Join(" / ",View.Slides.Select(s=>string.Join("+",app.Look(View.Key,s.Id).Pieces.Select(p=>p.Text.Replace('\r',',').Replace('\v','|')))+(s.Hidden?" (hidden)":"")));
    static int Id(int n)=>View.Slides[n-1].Id;
    static string Piece(int n,string kind)=>app.Look(View.Key,Id(n)).Pieces.First(p=>p.Kind==kind).Key;
    static TextLook Look(int n,string kind,int from=0,int many=0)=>app.Letters(View.Key,Id(n),Piece(n,kind),from,many>0?many:app.Text(View.Key,Id(n),Piece(n,kind))!.Length);
    static void Fresh()
    {
        foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents()).ToArray()){((dynamic)one).setModified(false);((dynamic)one).close(true);}
        app=new();string name=app.New();front=app.Open().First(v=>v.Name==name).Window;jobs=new(app,front);
        dynamic doc=Doc,pages=doc.getDrawPages();pages.getByIndex(0).getByIndex(0).setString("Welcome");
        foreach(var (title,body) in new[]{("Budget","Rent\nFood"),("Pricing","Cat food\ncategory\nCATS and cat"),("Thanks","")}){
            pages.insertNewByIndex((int)pages.getCount()-1);dynamic page=pages.getByIndex((int)pages.getCount()-1);page.setPropertyValue("Layout",(short)1);
            page.getByIndex(0).setString(title);if(body!="")page.getByIndex(1).setString(body);
        }
        doc.getCurrentController().setCurrentPage(pages.getByIndex(1));doc.setModified(false);was=View;
    }
    const string Start="Welcome+ / Budget+Rent,Food / Pricing+Cat food,category,CATS and cat / Thanks+";
    internal static void Run(Action<bool,string> check,Action<string?,string,string> same,string root)
    {
        void Undone(string name){same(Back(),"back","undo "+name);same(Show(),Start,"as before "+name);check(View.Slides.Select(s=>s.Id).SequenceEqual(was!.Slides.Select(s=>s.Id)),"the same slides after undo of "+name);}
        Fresh();same(Show(),Start,"reads the slides");same(Do("which slide is this"),"This is slide 2 of 4, “Budget”.","where");same(Do("how many slides are there"),$"“{View.Name}” has 4 slides.","count");

        check(Do("make the title bold and bigger").StartsWith("The title of slide 2 is now bold and bigger ("),"bold and bigger");check(Look(2,"title") is {Bold:true} && Look(3,"title").Bold==false && Look(2,"title").Size>Look(3,"title").Size,"in the program: "+Look(2,"title"));Undone("a look");check(Look(2,"title")==Look(3,"title"),"the old look: "+Look(2,"title"));
        same(Do("make all titles blue"),"The titles are now blue.","all titles");check(Look(4,"title").Color==0x0070C0 && Look(3,"body").Color!=0x0070C0,"blue");Undone("all titles");
        Do("make the points on slide 3 bigger and red");check(Look(3,"body",0,3).Color==0xC00000 && Look(3,"body",10,3).Size>Look(2,"body").Size,"points: "+Look(3,"body"));Undone("points");
        Do("make the word category bold on slide 3");
        app.Dress(View.Key,Id(3),Piece(3,"body"),0,3,new(Bold:true));check(Look(3,"body",0,3).Bold==true && Look(3,"body",4,4).Bold==false && Look(3,"body",9,8).Bold==true && Look(3,"body",18,4).Bold==false,"one word only");app.Dress(View.Key,Id(3),Piece(3,"body"),0,3,new(Bold:false));

        same(Do("replace every cat with dog"),"Replaced “cat” with “dog” in 2 places on 1 slide. It is also part of longer words in 2 places, and I left those.","replace");same(Show(),Start.Replace("Cat food","Dog food").Replace("and cat","and dog"),"replaced");Undone("replace");
        same(Do("change the title to Money"),"The title of slide 2 is now “Money”.","title");Undone("title");
        Do("add a bullet saying Water");same(Show(),Start.Replace("Rent,Food","Rent,Food,Water"),"point");Undone("a point");
        same(Do("add slide numbers"),"4 slides show their numbers now.","numbers");check(View.Slides.All(s=>app.Numbered(View.Key,s.Id)==true),"there");same(Do("add slide numbers"),"The slides already show their numbers.","already");Undone("numbers");check(View.Slides.All(s=>app.Numbered(View.Key,s.Id)==false),"gone");

        same(Do("add a slide called Goals with bullet points grow, hire and save"),"Added slide 3 called “Goals” with 3 points.","a slide");same(Show(),Start.Replace(" / Pricing"," / Goals+grow,hire,save / Pricing"),"with its text");check(View.Current==Id(3),"in view");Undone("a slide");
        var step=Plan("add a slide with these three points at the end");same(step.Question,"What are the points? Say them with a short pause or “and” between them.","asks for them");Finish(step.Named!("one, two and three"));same(Show(),Start+" / +one,two,three","the points");Undone("the points");
        foreach(var (said,want) in new[]{("add a slide at the beginning called First","First+ / "+Start),("add a blank slide at the end",Start+" / "),("add a title only slide called Break after slide 1",Start.Replace(" / Budget"," / Break / Budget"))}){string told=Do(said);same(Show(),want,said+": "+told);Undone(said);}
        Do("duplicate slide 3");same(Show(),Start.Replace(" / Thanks"," / Pricing+Cat food,category,CATS and cat / Thanks"),"copy");Undone("copy");
        Do("go to slide 2");
        foreach(var (said,want) in new[]{("move slide 1 to the end","2,3,4,1"),("move slide 4 to position 2","1,4,2,3"),("move slide 3 to the beginning","3,1,2,4"),("move this slide down","1,3,2,4")}){
            var ids=View.Slides.Select(s=>s.Id).ToList();Do(said);same(string.Join(",",View.Slides.Select(s=>ids.IndexOf(s.Id)+1)),want,said+": "+Show());Undone(said);}
        check(View.Slides.First(s=>s.Id==View.Current).Title=="Budget","the slide in view stays");
        same(Do("hide slide 3"),"Slide 3 is hidden in the show.","hide");check(View.Slides[2].Hidden,"hidden");Undone("hiding");

        same(Do("set the notes of slide 2 to Speak slowly"),"The notes of slide 2 now say “Speak slowly”.","notes");same(Do("read the notes of slide 2"),"The notes of slide 2 say “Speak slowly”.","read");Undone("notes");
        Do("add a text box saying Draft only");same(Show(),Start.Replace("Rent,Food","Rent,Food+Draft only"),"a box");Undone("a box");
        Do("go to slide 4");check(View.Current==Id(4),"go to");Do("go to slide 2");

        step=Plan("delete slide 3");same(step.Question,"Delete slide 3, “Pricing”?","asks");same(Show(),Start,"nothing yet");Yes(step);same(Show(),"Welcome+ / Budget+Rent,Food / Thanks+","deleted");check(Id(3)==was!.Slides[3].Id,"the others are still the same");
        // The person changes things by hand in between.
        Fresh();step=Plan("delete slide 3");Doc.getDrawPages().remove(Doc.getDrawPages().getByIndex(0));Yes(step);same(Show(),"Budget+Rent,Food / Thanks+","the slide that was shown goes, not the third one");
        Fresh();Do("change the title to Money");Doc.getDrawPages().getByIndex(1).getByIndex(0).setString("Mine");same(Back(),"that text was changed since","never over the person's own words");same(Show(),Start.Replace("Budget","Mine"),"it stays");
        // A new line inside a point, and a table.
        Fresh();dynamic body=Doc.getDrawPages().getByIndex(2).getByIndex(1),cursor=body.createTextCursor();cursor.gotoEnd(false);body.insertControlCharacter(cursor,(short)1,false);body.insertString(cursor,"more cat",false);
        string lines=Start.Replace("CATS and cat","CATS and cat|more cat");same(Show(),lines,"a new line inside a point");Do("replace every cat with dog");same(Show(),lines.Replace("Cat food","Dog food").Replace(" cat"," dog"),"in both lines");same(Back(),"back","undo there");same(Show(),lines,"the line is still one point");
        dynamic page=Doc.getDrawPages().getByIndex(3),table=Doc.createInstance("com.sun.star.drawing.TableShape");page.add(table);dynamic model=table.getPropertyValue("Model");model.getColumns().insertByIndex(0,1);model.getCellByPosition(1,0).setString("a cat");
        check(Show().EndsWith("Thanks+++a cat"),"a table: "+Show());Do("replace every cat with dog");check(Show().EndsWith("+a dog"),"in a cell");same(Back(),"back","undo in a cell");check(Show().EndsWith("+a cat"),"back in the cell");

        Fresh();string file=Path.Combine(root,"My talk & more.odp");check(Do("save the presentation").Contains("never been saved") && Do("save as PDF").Contains("never been saved"),"never saved");
        Doc.storeAsURL(LibreOffice.Url(file),LibreOffice.Settings());front=app.Open().First(v=>v.Name=="My talk & more.odp").Window;jobs=new(app,front);same(View.Path,file,"path");
        Do("change the title to Money");same(Do("save the presentation"),"Saved “My talk & more.odp”.","save");string pdf=Path.ChangeExtension(file,".pdf");
        string saved=Do("save as PDF");check(File.Exists(pdf) && File.ReadAllText(pdf).StartsWith("%PDF"),"pdf: "+saved);step=Plan("save as PDF");check(step.Question!=null,"asks before it replaces");same((string)LibreOffice.Path(Doc),file,"the presentation is still itself");

        // A show needs a screen, so only on Windows.
        if(!OperatingSystem.IsWindows())return;
        Fresh();string Windows()=>string.Join(" · ",global::Windows.All().Select(w=>w.Item2));
        string started=Do("start the slide show");string Tell(Func<object?> look){try{return look()?.ToString()??"nothing";}catch(Exception e){return e.GetType().Name+" "+e.Message;}}
        Console.WriteLine("the show: "+started+" Windows: "+Windows());foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents())){dynamic d=one;Console.WriteLine("     document: "+Tell(()=>d.getTitle())+" · view: "+Tell(()=>d.getCurrentController())+" · frame: "+Tell(()=>d.getCurrentController().getFrame())+" · title: "+Tell(()=>d.getCurrentController().getFrame().getTitle())+" · running: "+Tell(()=>d.getPresentation().isRunning()));}
        check(View.Show!=0,"the show runs: "+started);
        int First()=>(int)Doc.getPresentation().getController().getCurrentSlideIndex();check(First()==0,"from the first slide: "+First());
        nint own=View.Show,normal=front;check(own>0 && own!=normal && app.Ours(own) && LibreOffice.Presenting(global::Windows.All().First(w=>w.Item1==own).Item2),"the window of the show is known: "+own);check(View.Window==normal,"and so is the one behind it");front=own;jobs=new(app,own);
        string next=Finish(jobs.Prepare(DirectRequest.Read("next slide",FrontApp.PowerPoint,DateTime.Now)!.Office[0]));front=normal;for(int i=0;i<20 && First()!=1;i++)Thread.Sleep(100);check(First()==1,"next slide: "+next);
        jobs=new(app,own);string back=Finish(jobs.Prepare(DirectRequest.Read("go to slide 1",FrontApp.PowerPoint,DateTime.Now)!.Office[0]));for(int i=0;i<20 && First()!=0;i++)Thread.Sleep(100);check(First()==0,"back to the first: "+back);
        jobs=new(app,normal);string ended=Do("end the slide show");for(int i=0;i<30 && View.Show!=0;i++)Thread.Sleep(100);check(View.Show==0,"the show ends: "+ended);
        string later=Do("start the slide show from slide 3");check(View.Show!=0 && First()==2,"from slide 3: "+later);Do("end the slide show");
    }
}
