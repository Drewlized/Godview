using DrewOrbit;

static class WriterChecks
{
    static WriterApp app=null!;static JobChange[] changes=[];static nint front;
    static dynamic Doc=>LibreOffice.Docs("com.sun.star.text.TextDocument",LibreOffice.Writer).First(d=>d.Window==front).Doc;
    static WordView View=>app.Open().First(v=>v.Window==front);
    static string Text=>app.Look(View).Text;
    static DirectStep Plan(string text)=>new WordJobs(app,front).Prepare(DirectRequest.Read(text,FrontApp.Word,DateTime.Now) is {Office:[var job,..]}?job:throw new Exception("not read: "+text));
    static string Finish(DirectStep s){if(s.Run==null)return (s.Reply??"")+(s.Question??"");var (report,_)=s.Run(()=>{});changes=report.Changes.ToArray();return report.Text;}
    static string Do(string text)=>Finish(Plan(text));
    static string Yes(DirectStep s)=>Finish(s with{Question=null});
    static string Back()=>changes is [{Undo:{} u}]?u.Back==null?"no way back: "+u.Why:u.Back()??"back":"no single change";
    static string Show(string s)=>s.Replace('\r','/').Replace('\a','#').Replace('\f','^').Replace('\v','|').Replace(WordText.Blank,'_');
    static void Fresh()
    {
        foreach(object one in LibreOffice.Each((object)LibreOffice.Desk().getComponents()).ToArray()){((dynamic)one).setModified(false);((dynamic)one).close(true);}
        app=new();string name=app.New();front=app.Open().First(v=>v.Name==name).Window;
        dynamic doc=Doc,text=doc.getText(),cursor=text.createTextCursor();
        foreach(var (line,style) in new[]{("My Plan","Title"),("The cat sat. Cats sleep.","Standard"),("Budget","Heading 1"),("We need 100 for the cat.","Standard"),("Costs","Heading 2"),("CAT food is dear.","Standard"),("End","Heading 1"),("Thank you.","Standard")}){
            cursor.gotoEnd(false);cursor.setPropertyValue("ParaStyleName",style);
            text.insertString(cursor,line+(line=="Thank you."?"":"\r"),false);
        }
        doc.setModified(false);
    }
    const string Start="My Plan/The cat sat. Cats sleep./Budget/We need 100 for the cat./Costs/CAT food is dear./End/Thank you./";
    static TextLook Look(string words){string t=Text;int at=t.IndexOf(words,StringComparison.Ordinal);return app.Letters(View,at,at+words.Length);}
    static string Shape(string words){string t=Text;int at=t.IndexOf(words,StringComparison.Ordinal);var s=app.Shape(View,at,at+words.Length);return s.Style+(s.List?" list":"");}

    internal static void Run(Action<bool,string> check,Action<string?,string,string> same,string root)
    {
        void Undone(string name,string want=Start){same(Back(),"back","undo "+name);same(Show(Text),want,"as before "+name);}
        Fresh();same(Show(Text),Start,"reads the text");
        check(app.Look(View).Heads is [{Level:1},{Level:2},{Level:1}],"headings: "+string.Join(",",app.Look(View).Heads));
        var before=(Look("My Plan"),Look("The cat"),Shape("We need"));

        same(Do("replace every cat with dog"),"Replaced “cat” with “dog” in 3 places.","replace");same(Show(Text),"My Plan/The dog sat. Cats sleep./Budget/We need 100 for the dog./Costs/DOG food is dear./End/Thank you./","replaced");Undone("replace");
        same(Do("replace every 100 with 2,500"),"Replaced “100” with “2,500” in 1 place.","numbers");Undone("numbers");

        check(Do("make the title bold and bigger").StartsWith("The title “My Plan” is now bold and bigger ("),"bold and bigger");check(Look("My Plan") is {Bold:true} t && t.Size>before.Item1.Size,"in the program: "+Look("My Plan")+" was "+before.Item1);check(Look("The cat")==before.Item2,"nothing else");
        same(Back(),"back","undo a look");check(Look("My Plan")==before.Item1,"the old look: "+Look("My Plan")+" was "+before.Item1);
        Do("make the word cat bold red");check(Look("cat sat").Bold==null && Look("cat") is {Bold:true,Color:0xC00000},"one word: "+Look("cat"));Do("make the text bigger");check(Look("cat") is {Bold:true,Color:0xC00000} && Look("cat").Size>before.Item2.Size,"bigger keeps the rest");
        same(Back(),"back","undo all sizes");check(Look("Budget").Size>Look("The ").Size && Look("The ")==before.Item2,"each size back");
        Do("make all headings blue");check(Look("Budget").Color==0x0070C0 && Look("Costs").Color==0x0070C0 && Look("We need").Color==before.Item2.Color,"headings");same(Back(),"back","undo headings");
        Do("center the title");check(Look("My Plan").Align==1,"centered");Do("change the font of the document to Georgia");check(Look("We need").Font=="Georgia","font");Do("make the word budget underlined and italic");check(Look("Budget") is {Underline:true,Italic:true},"underlined");

        Fresh();same(Do("add page numbers"),$"“{View.Name}” has page numbers at the bottom, in the middle.","page numbers");check(app.Numbered(View),"there");same(Do("add page numbers"),$"“{View.Name}” already has page numbers.","only once");
        same(Back(),"back","undo page numbers");check(!app.Numbered(View) && !(bool)Doc.getStyleFamilies().getByName("PageStyles").getByName("Standard").getPropertyValue("FooterIsOn"),"the footer is gone too");
        dynamic page=Doc.getStyleFamilies().getByName("PageStyles").getByName("Standard");page.setPropertyValue("HeaderIsOn",true);page.getPropertyValue("HeaderText").setString("Our firm");
        Do("put page numbers at the top right");check(((string)page.getPropertyValue("HeaderText").getString()).StartsWith("Our firm") && app.Numbered(View),"beside an old header");same(Back(),"back","undo in a header");same((string)page.getPropertyValue("HeaderText").getString(),"Our firm","the header stays");

        Fresh();foreach(var (said,want) in new[]{
            ("add a paragraph at the end saying Bye now",Start+"Bye now/"),("add a paragraph at the start saying Hello",  "Hello/"+Start),
            ("add a paragraph under Budget saying New here","My Plan/The cat sat. Cats sleep./Budget/New here/We need 100 for the cat./Costs/CAT food is dear./End/Thank you./"),
            ("add a heading called Risks at the end",Start+"Risks/"),
            ("add a bullet list at the end with eggs, milk and bread",Start+"eggs/milk/bread/"),("add a numbered list at the end with one egg and two milks",Start+"one egg/two milks/"),
            ("add a table with 2 rows and 3 columns at the end",Start+"########/"),("add a table with 2 rows and 2 columns under Budget","My Plan/The cat sat. Cats sleep./Budget/######/We need 100 for the cat./Costs/CAT food is dear./End/Thank you./")}){
            string told=Do(said),now=Show(Text);same(now,want,said+": "+told);
            if(said.Contains("Bye"))same(Shape("Bye now"),"Standard",said);if(said.Contains("Risks"))same(Shape("Risks"),"Heading 1","a real heading");if(said.Contains("eggs") || said.Contains("one egg"))check(Shape(said.Contains("eggs")?"milk":"one egg").EndsWith(" list"),"a real list: "+Shape("milk"));
            if(said.Contains("New here"))same(Shape("New here")+Shape("Budget"),"StandardHeading 1","styles stay");
            Undone(said);same(Shape("Thank you")+Shape("We need")+Shape("Budget"),"StandardStandardHeading 1","styles after undo of "+said);
        }
        Do("put a page break at the end");same(Show(Text),Start[..^1]+"/^/","page break");Undone("page break");
        dynamic view=Doc.getCurrentController().getViewCursor();view.gotoStart(false);check(app.Cursor(View)==0,"cursor at the start");view.goRight((short)13,false);same(app.Cursor(View).ToString(),"13","cursor");
        same(Do("insert a page break here"),"There is a page break at the cursor now.","in a line");same(Show(Text),Start[..13]+"/^"+Start[13..],"split");Undone("page break in a line");

        Do("make the paragraph starting with Thank you a heading");same(Shape("Thank you"),"Heading 1","style");Undone("style");same(Shape("Thank you"),"Standard","old style");
        same(Do("how many words are there"),$"“{View.Name}” has 22 words on 1 page.","size");check(Do("go to the heading Costs").Contains("Costs") && app.Cursor(View)==Text.IndexOf("Costs"),"go to: "+app.Cursor(View));

        same(Do("add a comment on “Thank you” saying Nice!"),"The comment “Nice!” is on “Thank you”.","comment");check(app.Notes(View) is [{Text:"Nice!",On:"Thank you"}],"there: "+string.Join(";",app.Notes(View).ToList()));Undone("comment");
        Do("add a comment on “cat sat” saying Check this");same(Do("replace every sleep with nap"),"Replaced “sleep” with “nap” in 1 place.","behind a comment in the same line");check(Show(Text).Contains("Cats nap./"),"the right word: "+Show(Text));Undone("behind a comment",Show(Text).Replace("nap","sleep"));Yes(Plan("delete all comments"));same(Show(Text),Start,"without the comment");
        Do("add a comment on “Thank you” saying Nice!");Do("resolve all comments");check(app.Notes(View)[0].Done,"resolved");check(Plan("delete all comments").Question!=null,"asks");Yes(Plan("delete all comments"));check(app.Notes(View).Length==0,"deleted");

        same(Do("turn on track changes"),"Track Changes is on.","track");check(Do("replace every cat with dog").Contains("tracked changes"),"tracked");check(app.Changes(View)>0,"changes: "+app.Changes(View));check(Show(Text).Replace("_","").StartsWith("My Plan/The dog sat."),"new words: "+Show(Text));
        var step=Plan("reject all changes");check(step.Question!=null,"asks");Yes(step);same(Show(Text),Start,"rejected");Do("turn off track changes");

        step=Plan("delete the Budget section");check(step.Question!.StartsWith("Delete the heading “Budget” and everything under it"),"asks: "+step.Question);Yes(step);same(Show(Text),"My Plan/The cat sat. Cats sleep./End/Thank you./","deleted");same(Shape("End")+Shape("The cat"),"Heading 1Standard","neighbours keep their style");
        Doc.getUndoManager().undo();same(Show(Text),Start,"one Ctrl+Z brings all of it back");

        // Things that have a place but no words of their own, before the words that change.
        Fresh();Do("add a table with 2 rows and 2 columns under Budget");
        dynamic doc=Doc,table=doc.getTextTables().getByIndex(0);table.getCellByName("A1").insertString(table.getCellByName("A1").getStart(),"cat one\rtwo cat",false);table.getCellByName("B2").setString("a cat");
        dynamic at=doc.getText().createTextCursorByRange(doc.getText().getStart());at.gotoNextParagraph(false);at.goRight((short)4,false);
        dynamic field=doc.createInstance("com.sun.star.text.textfield.PageNumber"),note=doc.createInstance("com.sun.star.text.Footnote");doc.getText().insertTextContent(at,field,false);doc.getText().insertTextContent(at,note,false);note.setString("A cat below.");
        string hard="My Plan/The __cat sat. Cats sleep./Budget/cat one/two cat####a cat##/We need 100 for the cat./Costs/CAT food is dear./End/Thank you./";
        same(Show(Text),hard,"a table, a field and a footnote");check(app.Look(View).Elsewhere.Contains("A cat below."),"the footnote is elsewhere");
        string answer=Do("replace every cat with dog");check(answer.StartsWith("Replaced “cat” with “dog” in 6 places.") && answer.Contains("footer, note or text box"),"in cells too: "+answer);same(Show(Text),hard.Replace("cat","dog").Replace("CAT","DOG"),"each at its place");Undone("replace around them",hard);
        Do("make the word cat bold");check(app.Letters(View,Text.IndexOf("\aa cat")+3,Text.IndexOf("\aa cat")+6).Bold==true && app.Letters(View,Text.IndexOf("a cat\a"),Text.IndexOf("a cat\a")+1).Bold==false,"looks in a cell");same(Back(),"back","undo in a cell");
        check(Plan("delete the Budget section").Question!.Contains("1 table"),"counts the table");Yes(Plan("delete the Budget section"));same(Show(Text),"My Plan/The __cat sat. Cats sleep./End/Thank you./","the table goes too");

        Fresh();
        // Files
        same(Do("save the document"),$"“{View.Name}” has never been saved. Press Ctrl+S in LibreOffice Writer and choose where to keep it.","never saved");
        string file=Path.Combine(root,"A letter & more.odt");Doc.storeAsURL(LibreOffice.Url(file),LibreOffice.Settings());front=app.Open().First(v=>v.Name=="A letter & more.odt").Window;
        same(View.Path,file,"path");Do("replace every cat with dog");same(Do("save the document"),"Saved “A letter & more.odt”.","save");check(!(bool)Doc.isModified(),"saved");
        step=Plan("save this as a PDF");check(step.Question==null,"no question");same(Finish(step),"Saved “A letter & more.pdf” beside the document.","pdf");string pdf=Path.ChangeExtension(file,".pdf");check(File.Exists(pdf) && File.ReadAllText(pdf).StartsWith("%PDF"),"a PDF");
        step=Plan("save this as a PDF");check(step.Question!=null,"asks before it replaces");check((string)LibreOffice.Path(Doc)==file,"the document is still the document");
        // The person types while something is planned.
        step=Plan("replace every dog with cat");Doc.getText().insertString(Doc.getText().getStart(),"X",false);check(Finish(step).Contains("changed after I looked"),"changed in between");
        Fresh();Do("replace every cat with dog");Doc.getText().insertString(Doc.getText().getEnd()," More.",false);same(Back(),"back","typed elsewhere since");same(Show(Text),Start[..^1]+" More./","typed words stay");
        app=new();LibreOffice.Docs("com.sun.star.text.TextDocument",LibreOffice.Writer).ForEach(d=>{((dynamic)d.Doc).setModified(false);((dynamic)d.Doc).close(true);});check(Do("save the document").Contains("isn’t open"),"none open");
    }
}
