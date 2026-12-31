using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DrewOrbit;

public static partial class Desktop
{
    /// <summary>Word's document windows. Its boxes are windows too, and they are left out.</summary>
    internal static IntPtr[] WordWindows()=>WindowsOf("winword").Where(h=>AutomationClass(h)=="OpusApp").ToArray();
}

/// <summary>
/// The Word that is open on this PC, through its own object model. Every method must run on an STA thread.
/// Only New starts Word or makes a document, and only Save saves.
/// </summary>
internal sealed class WordApp:IWord
{
    static readonly OfficeCom Com=new("Word","Word is busy, or a box is open in it. Close the box, then ask again.");
    static readonly object None=Type.Missing;
    const double Mixed=9999999;
    const int Calls=4000,Revisions=3000;
    public string? Missing()
    {
        if(!OfficeCom.Installed("Word.Application"))return "Word isn’t installed on this PC, so I can’t do that directly. I can only work this way with the Word desktop app or LibreOffice Writer.";
        return Desktop.WordWindows().Length>0?null:"Word isn’t open. Open the document first, then ask again.";
    }

    // The comments beside "dynamic" name Word's type. A check outside the app builds this file against those types.
    static dynamic/*Window*/? Reach(nint h)=>Desktop.OfficeWindow(h,"_WwF","_WwB","_WwG") is {} found?(dynamic/*Window*/)found:null;
    static string Key(object of){dynamic/*Document*/ doc=(dynamic/*Document*/)of;return (string)doc.Path==""?(string)doc.Name:(string)doc.FullName;}
    const string Shut="I can’t reach the document in that Word window. If it opened in Protected View, choose Enable Editing first.";
    public WordView[] Open()=>Desktop.WordWindows().Select(h=>{
        try{return Com.Do(()=>{
            dynamic/*Window*/? window=Reach(h);
            if(window==null)return new WordView(h,"","",Closed:Shut);
            dynamic/*Document*/ doc=window!.Document;
            // -1 is no protection.
            return new WordView(h,(string)doc.Name,(string)doc.Path==""?"":(string)doc.FullName,(bool)doc.ReadOnly,(int)doc.ProtectionType!=-1,(bool)doc.Final,(bool)doc.TrackRevisions);
        });}
        // Protected View has a window without a document that may be used.
        catch(InvalidOperationException e){return new WordView(h,"","",Closed:e.Message.Contains("busy")?e.Message:Shut);}
    }).ToArray();
    static dynamic/*Window*/ Window(WordView view)
    {
        dynamic/*Window*/? window=Reach(view.Window);
        if(window==null || !Key((object)window!.Document).Equals(view.Key,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("That document is no longer open.");
        return window!;
    }
    static dynamic/*Document*/ Doc(WordView view)=>Window(view).Document;

    // ---- Reading
    /// <summary>The text of a range as Word gives it, with one character for each position where that is possible.</summary>
    static string? Chars(dynamic/*Document*/ doc,int start,int end)
    {
        dynamic/*Range*/ range=doc.Range(start,end);
        if((int)range.Start!=start || (int)range.End!=end)return null;
        dynamic/*TextRetrievalMode*/ mode=range.TextRetrievalMode;
        mode.IncludeHiddenText=true;mode.IncludeFieldCodes=true;
        // The end of a cell is two characters at one position.
        string text=((string?)range.Text??"").Replace("\r\a","\a");
        return text.Length==end-start?text:null;
    }
    /// <summary>
    /// Fills in the text by position. Some things, such as the edges of a form field, have a position and no text.
    /// Halving the range finds them, and they stay Blank.
    /// </summary>
    static void Read(dynamic/*Document*/ doc,int start,int end,char[] into,ref int calls)
    {
        if(++calls>Calls)throw new InvalidOperationException("This document has too many special parts for me to work in it safely.");
        if(Chars(doc,start,end) is string text){text.CopyTo(0,into,start,text.Length);return;}
        if(end-start<=1)return;
        int half=start+(end-start)/2;
        Read(doc,start,half,into,ref calls);Read(doc,half,end,into,ref calls);
    }
    public WordText Look(WordView view)=>Com.Do(()=>{
        dynamic/*Document*/ doc=Doc(view);
        int length=(int)doc.Content.End,calls=0;
        var body=new char[length];Array.Fill(body,WordText.Blank);
        if(length>0)Read(doc,0,length,body,ref calls);
        // Text that is marked as deleted is still in the document, but nobody means it.
        dynamic/*Revisions*/ changes=doc.Revisions;
        if((int)changes.Count>Revisions)throw new InvalidOperationException("This document has too many tracked changes for me to look through. Accept or reject some first.");
        foreach(dynamic/*Revision*/ one in changes){
            // Deleted text, and text that was moved away.
            if((int)one.Type is not (2 or 14))continue;
            dynamic/*Range*/ gone=one.Range;int from=(int)gone.Start,to=Math.Min((int)gone.End,length);
            if((int)gone.StoryType==1 && to>from)Array.Fill(body,WordText.Blank,from,to-from);
        }
        string text=new(body);
        var tables=new List<(int,int)>();
        foreach(dynamic/*Table*/ table in doc.Tables)tables.Add(((int)table.Range.Start,(int)table.Range.End));
        return new WordText(text,Heads(doc,text),tables.ToArray(),Elsewhere(doc));
    });
    static WordHead[] Heads(dynamic/*Document*/ doc,string text)
    {
        var heads=new List<WordHead>();
        for(int level=1;level<=9;level++){
            dynamic/*Range*/ range=doc.Content;dynamic/*Find*/ find=range.Find;
            find.ClearFormatting();
            find.Text="";find.Forward=true;find.Format=true;find.Wrap=(dynamic/*WdFindWrap*/)0;
            ((dynamic)find).Style=(object)doc.Styles[(dynamic/*WdBuiltinStyle*/)(-1-level)];
            for(int from=0;from<text.Length && (bool)find.Execute();){
                int start=(int)range.Start,end=(int)range.End;
                if(end<=from)break;
                // One hit can hold several headings. A part of a paragraph only borrows the look.
                for(int at=start;at<end;){
                    int stop=text.IndexOfAny(['\r','\a'],at);stop=stop<0?text.Length:stop+1;
                    if(stop<=end+1 && (at==0 || text[at-1] is '\r' or '\a' or '\f'))heads.Add(new(at,stop,level));
                    at=stop;
                }
                from=Math.Max(end,from+1);
                range.SetRange(from,text.Length);
            }
        }
        return heads.DistinctBy(h=>h.Start).OrderBy(h=>h.Start).ToArray();
    }
    static string Elsewhere(dynamic/*Document*/ doc)
    {
        var found=new StringBuilder();int parts=0;
        foreach(dynamic/*Range*/ story in doc.StoryRanges){
            // 1 is the body and 4 the comments. From 12 on they are only separators.
            if((int)story.StoryType is 1 or 4 or >11)continue;
            for(dynamic/*Range*/? part=story;part!=null && parts++<200;part=part!.NextStoryRange)found.Append((string?)part!.Text).Append('\r');
        }
        return found.ToString();
    }
    public int Cursor(WordView view)=>Com.Do(()=>{dynamic/*Selection*/ at=Window(view).Selection;return (int)at.StoryType==1?(int)at.Start:-1;});

    static double? Value(double v)=>v==Mixed?null:v;
    static WordShape Shape(dynamic/*Document*/ doc,int start,int end)
    {
        dynamic/*Range*/ range=doc.Range(start,end);dynamic/*Paragraph*/ first=range.Paragraphs[1];
        dynamic/*ParagraphFormat*/ p=range.ParagraphFormat;dynamic/*Font*/ f=range.Font;
        dynamic/*Style*/ style=(dynamic/*Style*/)((dynamic)first).Style;
        string font=(string?)f.Name??"";
        return new((string)style.NameLocal,(int)range.ListFormat.ListType!=0,
            [Value((double)p.Alignment),Value((double)p.LeftIndent),Value((double)p.RightIndent),Value((double)p.FirstLineIndent),Value((double)p.SpaceBefore),Value((double)p.SpaceAfter),Value((double)p.LineSpacingRule),Value((double)p.LineSpacing),Value((double)p.KeepWithNext),Value((double)p.KeepTogether),Value((double)p.PageBreakBefore)],
            font==""?null:font,[Value((double)f.Size),Value((double)f.Bold),Value((double)f.Italic),Value((double)f.Underline),Value((double)f.Color)]);
    }
    public WordShape Shape(WordView view,int start,int end)=>Com.Do(()=>Shape(Doc(view),start,end));
    public bool Even(WordView view,int start,int end)=>Com.Do(()=>{
        dynamic/*Range*/ range=Doc(view).Range(start,end);dynamic/*Font*/ f=range.Font;
        return (int)range.Bookmarks.Count==0 && (string?)f.Name is {Length:>0} &&
            new[]{(double)f.Size,(double)f.Bold,(double)f.Italic,(double)f.Underline,(double)f.Color,(double)f.StrikeThrough,(double)f.Superscript,(double)f.Subscript,(double)f.SmallCaps,(double)f.AllCaps,(double)f.Hidden,(double)range.HighlightColorIndex}.All(v=>v!=Mixed);
    });

    // ---- Changing. One change in each Do, because a call that is turned away is made again.
    public void Style(WordView view,int start,int end,int style)=>Com.Do(()=>{((dynamic)Doc(view).Range(start,end).Paragraphs[1]).Style=style;});
    public void Reshape(WordView view,int start,int end,WordShape shape)
    {
        const string half="Part of the old formatting is back.";
        Com.Do(()=>{((dynamic)Doc(view).Range(start,end).Paragraphs[1]).Style=shape.Style;});
        if(Com.Then(half,()=>(int)Doc(view).Range(start,end).ListFormat.ListType)!=0)Com.Then(half,()=>{Doc(view).Range(start,end).ListFormat.RemoveNumbers();return 0;});
        var now=Com.Then(half,()=>Shape(Doc(view),start,end));
        void Paragraph(int i,Action<dynamic/*ParagraphFormat*/,float> set){if(now.Paragraph[i]!=shape.Paragraph[i])Com.Then(half,()=>{set(Doc(view).Range(start,end).ParagraphFormat,(float)shape.Paragraph[i]!.Value);return 0;});}
        Paragraph(0,(p,v)=>p.Alignment=(dynamic/*WdParagraphAlignment*/)(int)v);Paragraph(1,(p,v)=>p.LeftIndent=v);Paragraph(2,(p,v)=>p.RightIndent=v);Paragraph(3,(p,v)=>p.FirstLineIndent=v);
        Paragraph(4,(p,v)=>p.SpaceBefore=v);Paragraph(5,(p,v)=>p.SpaceAfter=v);
        // Single, one and a half, and double come with their own spacing. The others need the number first, then the rule.
        if(shape.Paragraph[6] is >2)Paragraph(7,(p,v)=>p.LineSpacing=v);
        if(now.Paragraph[6]!=shape.Paragraph[6] || now.Paragraph[7]!=shape.Paragraph[7])Com.Then(half,()=>{Doc(view).Range(start,end).ParagraphFormat.LineSpacingRule=(dynamic/*WdLineSpacing*/)(int)shape.Paragraph[6]!.Value;return 0;});
        Paragraph(8,(p,v)=>p.KeepWithNext=(int)v);Paragraph(9,(p,v)=>p.KeepTogether=(int)v);Paragraph(10,(p,v)=>p.PageBreakBefore=(int)v);
        void Letters(bool differs,Action<dynamic/*Font*/> set){if(differs)Com.Then(half,()=>{set(Doc(view).Range(start,end).Font);return 0;});}
        Letters(now.Font!=shape.Font,f=>f.Name=shape.Font!);
        Letters(now.Letters[0]!=shape.Letters[0],f=>f.Size=(float)shape.Letters[0]!.Value);Letters(now.Letters[1]!=shape.Letters[1],f=>f.Bold=(int)shape.Letters[1]!.Value);Letters(now.Letters[2]!=shape.Letters[2],f=>f.Italic=(int)shape.Letters[2]!.Value);
        Letters(now.Letters[3]!=shape.Letters[3],f=>f.Underline=(dynamic/*WdUnderline*/)(int)shape.Letters[3]!.Value);Letters(now.Letters[4]!=shape.Letters[4],f=>f.Color=(dynamic/*WdColor*/)(int)shape.Letters[4]!.Value);
    }
    public void Put(WordView view,int start,int end,string old,string text)=>Com.Do(()=>{
        dynamic/*Document*/ doc=Doc(view);
        if(Chars(doc,start,end) is not string now || now!=old)throw new InvalidOperationException("The document changed while I was working, so I stopped.");
        doc.Range(start,end).Text=text;
    });
    public void Insert(WordView view,int at,string text)=>Com.Do(()=>{Doc(view).Range(at,at).InsertBefore(text);});
    public void Fresh(WordView view,int start,int end,int style,string list)
    {
        if(Com.Do(()=>(int)Doc(view).Range(start,end).ListFormat.ListType)!=0)Com.Do(()=>{Doc(view).Range(start,end).ListFormat.RemoveNumbers();});
        Com.Do(()=>{((dynamic)Doc(view).Range(start,end)).Style=style;});
        Com.Do(()=>{Doc(view).Range(start,end).ParagraphFormat.Reset();});
        Com.Do(()=>{Doc(view).Range(start,end).Font.Reset();});
        if(list=="")return;
        // Gallery 1 has bullets and 2 has numbers. A new list starts at 1.
        Com.Do(()=>{
            dynamic/*Document*/ doc=Doc(view);
            dynamic/*ListTemplate*/ template=doc.Application.ListGalleries[(dynamic/*WdListGalleryType*/)(list=="bullets"?1:2)].ListTemplates[1];
            doc.Range(start,end).ListFormat.ApplyListTemplate(template,false,0,2);
        });
        if(Com.Do(()=>(int)Doc(view).Range(start,end).ListFormat.ListType)==0)throw new InvalidOperationException("Word didn’t make it a list.");
    }
    // 1 is the behavior with borders, and 0 keeps the columns at a fixed width.
    public void Table(WordView view,int at,int rows,int cols)=>Com.Do(()=>{dynamic/*Document*/ doc=Doc(view);doc.Tables.Add(doc.Range(at,at),rows,cols,1,0);});
    public void Fill(WordView view,int at,string[][] cells,bool titled)
    {
        // Writing the same words again is no harm, so each row may be tried again.
        for(int r=0;r<cells.Length;r++){
            int row=r+1;string[] line=cells[r];
            Com.Do(()=>{dynamic/*Table*/ table=Doc(view).Range(at,at).Tables[1];for(int c=0;c<line.Length;c++)if(line[c]!="")table.Cell(row,c+1).Range.Text=line[c];});
        }
        if(titled)Com.Do(()=>{dynamic/*Table*/ table=Doc(view).Range(at,at).Tables[1];table.Rows[1].Range.Font.Bold=1;});
    }
    public void Picture(WordView view,int at,string path,string alt)
    {
        object made=Com.Do(()=>{dynamic/*Document*/ doc=Doc(view);return (object)doc.InlineShapes.AddPicture(path,false,true,doc.Range(at,at));});
        Com.Then("The picture is in the document, but it may be too wide.",()=>{
            dynamic/*InlineShape*/ shape=(dynamic/*InlineShape*/)made;dynamic/*PageSetup*/ page=shape.Range.PageSetup;
            float room=(float)page.PageWidth-(float)page.LeftMargin-(float)page.RightMargin,wide=(float)shape.Width,high=(float)shape.Height;
            if(room>0 && wide>room){shape.Width=room;shape.Height=high*room/wide;}
            shape.AlternativeText=alt;
            return 0;
        });
    }
    // 7 is a page break.
    public void Break(WordView view,int at)=>Com.Do(()=>{Doc(view).Range(at,at).InsertBreak(7);});
    public void Remove(WordView view,int start,int end)
    {
        // Deleting text only empties a table, so tables go first.
        int[] tables=Com.Do(()=>{
            var inside=new List<int>();
            foreach(dynamic/*Table*/ table in Doc(view).Tables)if((int)table.Range.Start>=start && (int)table.Range.End<=end)inside.Add((int)table.Range.Start);
            return inside.OrderDescending().ToArray();
        });
        bool changed=false;
        void Step(Action act){if(changed)Com.Then("Part of it is deleted.",()=>{act();return 0;});else Com.Do(act);changed=true;}
        int Length()=>Com.Do(()=>(int)Doc(view).Content.End);
        foreach(int at in tables){
            int before=Length();
            Step(()=>Doc(view).Range(at,at).Tables[1].Delete());
            end-=before-Length();
        }
        if(end>start)Step(()=>Doc(view).Range(start,end).Delete(None,None));
    }

    // ---- Looks
    // Word counts blue first in a color, and gives theme colors as other negative numbers.
    static long? Rgb(double c)=>c==Mixed?null:c==-16777216?-1:c>=0?(((long)c&0xFF)<<16)|((long)c&0xFF00)|(((long)c>>16)&0xFF):(long)c;
    static int Bgr(long c)=>c==-1?-16777216:c>=0?(int)(((c&0xFF)<<16)|(c&0xFF00)|((c>>16)&0xFF)):(int)c;
    static bool? Yes(double v)=>v==Mixed?null:v!=0;
    public (int Start,int End)? Title(WordView view)=>Com.Do<(int,int)?>(()=>{
        dynamic/*Document*/ doc=Doc(view);dynamic/*Range*/ range=doc.Content;dynamic/*Find*/ find=range.Find;
        find.ClearFormatting();find.Text="";find.Forward=true;find.Format=true;find.Wrap=(dynamic/*WdFindWrap*/)0;
        ((dynamic)find).Style=(object)doc.Styles[(dynamic/*WdBuiltinStyle*/)(-63)];
        if(!(bool)find.Execute())return null;
        dynamic/*Range*/ first=range.Paragraphs[1].Range;
        return ((int)first.Start,(int)first.End);
    });
    public TextLook Letters(WordView view,int start,int end)=>Com.Do(()=>{
        dynamic/*Range*/ range=Doc(view).Range(start,end);dynamic/*Font*/ f=range.Font;
        string? font=(string?)f.Name;double align=(double)range.ParagraphFormat.Alignment;
        return new TextLook(Yes((double)f.Bold),Yes((double)f.Italic),Yes((double)f.Underline),Value((double)f.Size),Rgb((double)f.Color),string.IsNullOrEmpty(font)?null:font,align is >=0 and <=3?(int)align:null);
    });
    public void Dress(WordView view,int start,int end,TextLook look)
    {
        bool changed=false;
        void Set(bool wanted,Action<dynamic/*Range*/> act){
            if(!wanted)return;
            if(changed)Com.Then("Part of the look changed.",()=>{act(Doc(view).Range(start,end));return 0;});else Com.Do(()=>{act(Doc(view).Range(start,end));});
            changed=true;
        }
        Set(look.Font!=null,r=>r.Font.Name=look.Font!);Set(look.Size!=null,r=>r.Font.Size=(float)look.Size!.Value);
        Set(look.Bold!=null,r=>r.Font.Bold=look.Bold==true?1:0);Set(look.Italic!=null,r=>r.Font.Italic=look.Italic==true?1:0);
        Set(look.Underline!=null,r=>r.Font.Underline=(dynamic/*WdUnderline*/)(look.Underline==true?1:0));
        Set(look.Color!=null,r=>r.Font.Color=(dynamic/*WdColor*/)Bgr(look.Color!.Value));
        Set(look.Align!=null,r=>r.ParagraphFormat.Alignment=(dynamic/*WdParagraphAlignment*/)look.Align!.Value);
    }
    /// <summary>The headers and footers that are really shown: first page, even pages and the others.</summary>
    static IEnumerable<object> Edges(dynamic/*Document*/ doc,bool top,bool bottom)
    {
        foreach(dynamic/*Section*/ section in doc.Sections)
            foreach(int kind in new[]{1,2,3}){
                if(top && (dynamic/*HeaderFooter*/)section.Headers[(dynamic/*WdHeaderFooterIndex*/)kind] is var head && (bool)head.Exists)yield return (object)head;
                if(bottom && (dynamic/*HeaderFooter*/)section.Footers[(dynamic/*WdHeaderFooterIndex*/)kind] is var foot && (bool)foot.Exists)yield return (object)foot;
            }
    }
    public bool Numbered(WordView view)=>Com.Do(()=>{
        foreach(object one in Edges(Doc(view),true,true)){
            dynamic/*HeaderFooter*/ edge=(dynamic/*HeaderFooter*/)one;
            if((int)edge.PageNumbers.Count>0)return true;
            // 33 is the field that shows the page.
            foreach(dynamic/*Field*/ field in edge.Range.Fields)if((int)field.Type==33)return true;
        }
        return false;
    });
    public void Number(WordView view,bool top,int align)
    {
        object[] edges=Com.Do(()=>Edges(Doc(view),top,!top).ToArray());bool changed=false;
        foreach(object one in edges){
            void Add(){dynamic/*HeaderFooter*/ edge=(dynamic/*HeaderFooter*/)one;if((int)edge.PageNumbers.Count==0)edge.PageNumbers.Add((dynamic/*WdPageNumberAlignment*/)align,true);}
            if(changed)Com.Then("Some pages have a number now.",()=>{Add();return 0;});else Com.Do(Add);
            changed=true;
        }
    }
    public void Unnumber(WordView view)=>Com.Do(()=>{
        foreach(object one in Edges(Doc(view),true,true)){
            dynamic/*HeaderFooter*/ edge=(dynamic/*HeaderFooter*/)one;
            for(int i=(int)edge.PageNumbers.Count;i>0;i--)edge.PageNumbers[i].Delete();
        }
    });

    // ---- Showing
    public void Go(WordView view,int start,int end)=>Com.Do(()=>{
        dynamic/*Window*/ window=Window(view);
        dynamic/*Range*/ range=window.Document.Range(start,end);
        range.Select();window.ScrollIntoView(range,true);
    });
    // The first 1 is a page, the second counts from the first page.
    public void GoPage(WordView view,int page)=>Com.Do(()=>{Window(view).Selection.GoTo(1,1,page,None);});
    // 3 is the page where the selection ends.
    public int Page(WordView view)=>Com.Do(()=>(int)Window(view).Selection.Information[(dynamic/*WdInformation*/)3]);
    // 0 is words, 2 is pages.
    public (int Words,int Pages) Size(WordView view)=>Com.Do(()=>{dynamic/*Document*/ doc=Doc(view);return ((int)doc.ComputeStatistics((dynamic/*WdStatistic*/)0,false),(int)doc.ComputeStatistics((dynamic/*WdStatistic*/)2,false));});

    // ---- Comments and tracked changes
    public WordNote[] Notes(WordView view)=>Com.Do(()=>{
        var notes=new List<WordNote>();int i=0;
        foreach(dynamic/*Comment*/ one in Doc(view).Comments){
            i++;
            if(one.Ancestor!=null)continue;
            notes.Add(new(i,(string?)one.Author??"",(string?)one.Range.Text??"",(string?)one.Scope.Text??"",(int)one.Scope.Start,(bool)one.Done,(int)one.Replies.Count));
        }
        return notes.ToArray();
    });
    public void AddNote(WordView view,int start,int end,string text)=>Com.Do(()=>{dynamic/*Document*/ doc=Doc(view);doc.Comments.Add(doc.Range(start,end),text);});
    static dynamic/*Comment*/ Note(WordView view,WordNote note)
    {
        dynamic/*Comments*/ all=Doc(view).Comments;
        if(note.Index<=(int)all.Count){dynamic/*Comment*/ one=all[note.Index];if(((string?)one.Range.Text??"")==note.Text && ((string?)one.Author??"")==note.Author)return one;}
        throw new InvalidOperationException("The comments changed, so I left them alone.");
    }
    public void DropNote(WordView view,WordNote note)=>Com.Do(()=>{Note(view,note).DeleteRecursively();});
    public void DropNotes(WordView view)=>Com.Do(()=>{Doc(view).DeleteAllComments();});
    public void Resolve(WordView view,WordNote note,bool done)=>Com.Do(()=>{Note(view,note).Done=done;});
    public void Track(WordView view,bool on)=>Com.Do(()=>{Doc(view).TrackRevisions=on;});
    public int Changes(WordView view)=>Com.Do(()=>(int)Doc(view).Revisions.Count);
    public void Settle(WordView view,bool accept)=>Com.Do(()=>{dynamic/*Document*/ doc=Doc(view);if(accept)doc.AcceptAllRevisions();else doc.RejectAllRevisions();});

    // ---- Files
    public void Save(WordView view)=>Com.Do(()=>{
        dynamic/*Document*/ doc=Doc(view);
        doc.Save();
        if(!(bool)doc.Saved)throw new InvalidOperationException("Word didn’t confirm that it saved.");
    });
    public string? Stamp(string path)
    {
        try{var file=new FileInfo(path);return file.Exists?$"{file.LastWriteTimeUtc.Ticks}/{file.Length}":null;}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){throw new InvalidOperationException("Windows didn’t let me look in that folder.");}
    }
    // 17 is PDF. The zeros are print quality, the whole document, no markup and no bookmarks.
    public void Pdf(WordView view,string path)=>Com.Do(()=>{
        Doc(view).ExportAsFixedFormat(path,(dynamic/*WdExportFormat*/)17,false,(dynamic/*WdExportOptimizeFor*/)0,(dynamic/*WdExportRange*/)0,1,1,(dynamic/*WdExportItem*/)0,true,true,(dynamic/*WdExportCreateBookmarks*/)0,true,true,false,None);
    });
    public string New()
    {
        object made=Com.Do(()=>{
            dynamic/*Application*/? app=null;
            foreach(nint h in Desktop.WordWindows())if(Reach(h) is {} window){app=((dynamic/*Window*/)window).Application;break;}
            app??=OfficeCom.Running("Word.Application") is {} running?(dynamic/*Application*/)running:(dynamic/*Application*/)Activator.CreateInstance(Type.GetTypeFromProgID("Word.Application",true)!)!;
            app!.Visible=true;
            return (object)app.Documents.Add(None,None,None,None);
        });
        return Com.Then("The new document is open.",()=>(string)((dynamic/*Document*/)made).Name);
    }
    public void Group(WordView view,string? name)
    {
        // It only makes Ctrl+Z nicer, so no job fails over it.
        try{Com.Do(()=>{
            dynamic/*UndoRecord*/ record=Doc(view).Application.UndoRecord;
            if(name!=null && !(bool)record.IsRecordingCustomRecord)record.StartCustomRecord(name.Length>64?name[..64]:name);
            else if(name==null && (bool)record.IsRecordingCustomRecord)record.EndCustomRecord();
        });}catch(InvalidOperationException){}
    }
}
