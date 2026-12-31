using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DrewOrbit;

/// <summary>
/// The LibreOffice that is open on this PC, through its own Automation bridge. It joins the running copy.
/// Every method must run on an STA thread. Only New may start it.
/// </summary>
internal static class LibreOffice
{
    const string Id="com.sun.star.ServiceManager";
    internal static readonly OfficeCom Calls=new("LibreOffice","LibreOffice is busy, or a box is open in it. Close the box, then ask again.");
    /// <summary>Tests give their own way in, and their own windows.</summary>
    internal static Func<object>? Entry=null;
    internal static Func<(nint Window,string Title)[]>? Shown=null;
    internal static bool Installed=>Entry!=null || OfficeCom.Installed(Id);
    static (nint Window,string Title)[] Windows()=>Shown?.Invoke()??Desktop.WindowsOf("soffice.bin").Concat(Desktop.WindowsOf("soffice")).Select(h=>(h,Desktop.Name(h))).ToArray();
    /// <summary>"Letter.odt — LibreOffice Writer". The part at the end is the same in every language.</summary>
    internal static bool Writer(string title)=>title.EndsWith("LibreOffice Writer",StringComparison.Ordinal);
    internal static bool Impress(string title)=>title.EndsWith("LibreOffice Impress",StringComparison.Ordinal);
    internal static bool Calc(string title)=>title.EndsWith("LibreOffice Calc",StringComparison.Ordinal);
    /// <summary>A running slide show has a window of its own, such as "Presenting: Talk.odp". The first word changes with the language, the name doesn't.</summary>
    internal static bool Presenting(string title)=>title!="" && Windows().Any(w=>Impress(w.Title) && w.Title!=title && Named(w.Title) is {Length:>0} name && title.EndsWith(name,StringComparison.Ordinal));
    static string Named(string title)=>title.LastIndexOf(" LibreOffice ",StringComparison.Ordinal) is >1 and var at?title[..(at-1)].TrimEnd():"";
    /// <summary>The window of the running show of a document with this title, or 0 when that isn't clear.</summary>
    internal static nint ShowOf(string name)
    {
        var all=Windows();
        // "Presenting: My Talk.odp" also ends with "Talk.odp", so a longer name that is open comes first.
        var longer=all.Select(w=>Named(w.Title)).Where(n=>n.Length>name.Length && n.EndsWith(name,StringComparison.Ordinal)).ToArray();
        return name=="" || all.Where(w=>Named(w.Title)=="" && w.Title!=name && w.Title.EndsWith(name,StringComparison.Ordinal) && !longer.Any(n=>w.Title.EndsWith(n,StringComparison.Ordinal))).ToArray() is not [var only]?0:only.Window;
    }
    internal static nint[] WindowsOf(Func<string,bool> kind)=>Windows().Where(w=>kind(w.Title)).Select(w=>w.Window).ToArray();
    internal static dynamic Manager()=>Entry?.Invoke()??LibreLink.Wrap(Activator.CreateInstance(Type.GetTypeFromProgID(Id,true)!))!;
    internal static dynamic Desk()=>Manager().createInstance("com.sun.star.frame.Desktop");

    internal static string Text(object? v)=>v as string??"";
    internal static int Whole(object? v)=>v==null?0:Convert.ToInt32(v);
    internal static bool Yes(object? v)=>v is bool b && b;
    /// <summary>Null when a property isn't there, or isn't the same everywhere in a selection.</summary>
    internal static object? Get(dynamic of,string name){object? v=of.getPropertyValue(name);return v is DBNull?null:v;}
    internal static double? Num(dynamic of,string name)=>Get(of,name) is {} v?Convert.ToDouble(v):null;
    internal static bool Has(dynamic of,string service)=>Yes((object?)of.supportsService(service));
    internal static IEnumerable<object> Each(dynamic of)
    {
        dynamic all=of.createEnumeration();
        while(Yes((object?)all.hasMoreElements()))yield return (object)all.nextElement();
    }
    internal static object[] List(object? of)=>of is IEnumerable all and not string?all.Cast<object>().ToArray():[];
    internal static object[] Settings(params (string Name,object Value)[] all)
    {
        dynamic manager=Manager();
        return all.Select(a=>{dynamic one=manager.Bridge_GetStruct("com.sun.star.beans.PropertyValue");one.Name=a.Name;one.Value=a.Value;return (object)one;}).ToArray();
    }
    internal static string Url(string path)=>new Uri(path).AbsoluteUri;
    /// <summary>An address on this PC as a path. Anything else, such as a server, stays an address.</summary>
    internal static string PathOf(string url)=>url=="" || !Uri.TryCreate(url,UriKind.Absolute,out var at)?url:at.IsFile?at.LocalPath:url;

    /// <summary>The open documents of one kind, each with its window. The window is 0 when two of them have the same title.</summary>
    internal static List<(nint Window,object Doc)> Docs(string service,Func<string,bool> kind)
    {
        var windows=Windows().Where(w=>kind(w.Title)).ToArray();var found=new List<(string Title,object Doc)>();var known=new HashSet<string>();
        foreach(object one in Each(Desk().getComponents())){
            dynamic doc=one;
            // Help and the Basic editor are in this list too.
            if(!Yes((object?)Try(()=>doc.supportsService(service))))continue;
            // A document with two windows is in the list twice. A running slide show is such a second window.
            if(Text((object?)Try(()=>doc.getPropertyValue("RuntimeUID"))) is {Length:>0} id && !known.Add(id))continue;
            string title=Text(Try(()=>doc.getCurrentController().getFrame().getTitle()));
            // While a slide show runs, the document answers with the show, with nothing, or with "Talk : 2", which no window has.
            if(!windows.Any(w=>w.Title==title) && Text((object?)Try(()=>doc.getTitle())) is {Length:>0} name && windows.Where(w=>Named(w.Title)==name).ToArray() is [var behind])title=behind.Title;
            if(title!="")found.Add((title,one));
        }
        return found.Select(f=>(found.Count(o=>o.Title==f.Title)==1 && windows.Where(w=>w.Title==f.Title).ToArray() is [var only]?only.Window:0,f.Doc)).ToList();
    }
    static object? Try(Func<object?> look){try{return look();}catch(Exception e)when(e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){return null;}}
    internal static string Path(dynamic doc)=>PathOf(Text((object?)doc.getURL()));
    internal static string Name(dynamic doc){string path=Path(doc);return path==""?Text((object?)doc.getTitle()):path[(path.LastIndexOfAny(['\\','/'])+1)..];}
    internal static string Key(dynamic doc){string path=Path(doc);return path==""?Text((object?)doc.getTitle()):path;}
    internal static void Order(dynamic doc,string command)=>
        Manager().createInstance("com.sun.star.frame.DispatchHelper").executeDispatch(doc.getCurrentController().getFrame(),".uno:"+command,"",0,Array.Empty<object>());
    internal static void Save(dynamic doc)
    {
        doc.store();
        if(Yes((object?)doc.isModified()))throw new InvalidOperationException("LibreOffice didn’t confirm that it saved.");
    }
    /// <summary>Made beside the real place first, so a failure can't spoil the old PDF.</summary>
    internal static void Pdf(dynamic doc,string filter,string path,bool replace,params (string Name,object Value)[] more)
    {
        string made=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"godview-"+Guid.NewGuid().ToString("N")+".pdf");
        try{
            doc.storeToURL(Url(made),Settings([("FilterName",filter),..more]));
            if(!File.Exists(made) || new FileInfo(made).Length==0)throw new InvalidOperationException("LibreOffice didn’t make a PDF.");
            File.Move(made,path,replace);
        }
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){throw new InvalidOperationException("I couldn’t put the PDF in that folder. It may be open in another program, or the folder may be protected.");}
        finally{try{File.Delete(made);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){}}
    }
    /// <summary>A picture from a file, and its size in hundredths of a millimeter.</summary>
    internal static (object Graphic,int Wide,int High) Picture(string path)
    {
        // By its address it gives nothing back for a file on this PC (24.2). As an open file it works.
        dynamic file=Manager().createInstance("com.sun.star.ucb.SimpleFileAccess").openFileRead(Url(path));object? graphic;
        try{graphic=Manager().createInstance("com.sun.star.graphic.GraphicProvider").queryGraphic(Settings(("InputStream",(object)file)));}
        finally{file.closeInput();}
        if(graphic==null)throw new InvalidOperationException("LibreOffice couldn’t read the picture.");
        dynamic size=Get((dynamic)graphic,"Size100thMM")!;int wide=Whole((object?)size.Width),high=Whole((object?)size.Height);
        if(wide<=0 || high<=0){
            // Without a size on paper, 96 dots are an inch.
            size=Get((dynamic)graphic,"SizePixel")!;wide=(int)(Whole((object?)size.Width)*2540L/96);high=(int)(Whole((object?)size.Height)*2540L/96);
        }
        return wide>0 && high>0?(graphic,wide,high):throw new InvalidOperationException("LibreOffice couldn’t read the picture.");
    }
    internal static string New(string kind)=>Calls.Do(()=>{
        dynamic made=Desk().loadComponentFromURL("private:factory/"+kind,"_blank",0,Array.Empty<object>());
        return Name(made);
    });
    internal static string? Stamp(string path)
    {
        try{var file=new FileInfo(path);return file.Exists?$"{file.LastWriteTimeUtc.Ticks}/{file.Length}":null;}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){throw new InvalidOperationException("Windows didn’t let me look in that folder.");}
    }

    // ---- Looks. The same properties in both programs.
    internal static TextLook Look(dynamic range)
    {
        double? weight=Num(range,"CharWeight"),align=Num(range,"ParaAdjust"),posture=Num(range,"CharPosture"),line=Num(range,"CharUnderline");
        // 100 is the normal weight and 150 is bold. Left, right, both and center are 0 to 3. A line under each word counts too.
        return new(weight is {} w?w>=150:(bool?)null,posture is {} p?p!=0:(bool?)null,line is {} u?u!=0:(bool?)null,Num(range,"CharHeight"),(long?)(double?)Num(range,"CharColor"),
            Get(range,"CharFontName") as string is {Length:>0} f?f:null,align switch{0 or 5=>(int?)0,3=>1,1=>2,2 or 4=>3,_=>null});
    }
    internal static void Dress(dynamic range,TextLook look)
    {
        if(look.Font!=null)range.setPropertyValue("CharFontName",look.Font);
        if(look.Size!=null)range.setPropertyValue("CharHeight",(float)look.Size.Value);
        if(look.Bold!=null)range.setPropertyValue("CharWeight",look.Bold==true?150f:100f);
        if(look.Italic!=null)range.setPropertyValue("CharPosture",look.Italic==true?2:0);
        if(look.Underline!=null)range.setPropertyValue("CharUnderline",(short)(look.Underline==true?1:0));
        if(look.Color!=null)range.setPropertyValue("CharColor",(int)look.Color.Value);
        if(look.Align!=null)range.setPropertyValue("ParaAdjust",look.Align switch{1=>3,2=>1,3=>2,_=>0});
    }
}
