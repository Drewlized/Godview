using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// Which of the documents in a browser window is the page. Chrome's own toolbar and side panels are small documents too, and they
/// come first. Reading one of them as the page left GODVIEW with a list without a single link of the page.
/// </summary>
internal static class PageRule
{
    internal static bool Website(string address)=>Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https";
    /// <summary>The number of the page, or -1. A website comes first, then a page of the browser that may be read, then the largest.</summary>
    internal static int Page(IReadOnlyList<(string Address,double Size)> documents,Func<string,bool>? readable=null)
    {
        int Of(Func<string,bool> kind)
        {
            var fits=Enumerable.Range(0,documents.Count).Where(i=>kind(documents[i].Address)).ToArray();
            if(fits.Length==0)return -1;
            // The first one is the page, and the ones after it can be parts of it. A small one before it is a panel beside it.
            double most=fits.Max(i=>documents[i].Size);
            return fits.First(i=>documents[i].Size>=most/4);
        }
        return Of(Website) is >=0 and var site?site:readable!=null && Of(readable) is >=0 and var own?own:Of(_=>true);
    }

    /// <summary>A list of names that can't be the page of a request: the browser's own buttons around it.</summary>
    internal static readonly Regex Frame=new(@"^(?:back|forward|reload|refresh|home|new tab|close|minimi[sz]e|maximi[sz]e|restore|search tabs?|close tab|bookmark this tab|extensions|chrome|settings and more|side panel|tab actions menu)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
}

public static partial class Desktop
{
    static readonly Condition visibleDocument=new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
        new PropertyCondition(AutomationElement.IsOffscreenProperty,false));
    static string AddressOf(AutomationElement document){try{return Val(document);}catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException){return "";}}
    /// <summary>The page that a browser window shows. The elements carry what the active cache asks for.</summary>
    static AutomationElement? VisiblePage(AutomationElement root)
    {
        var all=root.FindAll(TreeScope.Descendants,visibleDocument).Cast<AutomationElement>().Take(40).ToArray();
        if(all.Length<2)return all.FirstOrDefault();
        int at=PageRule.Page(all.Select(d=>{var r=d.Current.BoundingRectangle;return (AddressOf(d),r.IsEmpty?0:r.Width*r.Height);}).ToArray(),a=>ReadablePage(a));
        return at<0?null:all[at];
    }
    static volatile string emptyPage="";static long noPage;
    /// <summary>Until a browser is asked for the first time it shows other programs no page at all, and then it starts to answer. Looking
    /// presses nothing, so a mouse that moves meanwhile is no reason to go on without the page. A window that has none is not waited for again.</summary>
    static AutomationElement? ReadyPage(IntPtr window,AutomationElement root,CancellationToken ct)
    {
        var page=VisiblePage(root);
        for(int i=0;i<7 && (page==null || AddressOf(page).Length==0) && Interlocked.Read(ref noPage)!=window;i++){
            if(ct.WaitHandle.WaitOne(150))ct.ThrowIfCancellationRequested();
            page=VisiblePage(root);
        }
        Interlocked.Exchange(ref noPage,page==null || AddressOf(page).Length==0?window:0);
        return page;
    }
    /// <summary>Chrome shows a page first and fills in what is on it a moment later. A page that has nothing to press gets that moment, once.</summary>
    static bool StillEmpty(AutomationElement page,AutomationElementCollection found,int looks,CancellationToken ct)
    {
        foreach(AutomationElement a in found)if(Clickable(a.Cached.ControlType.ProgrammaticName.Replace("ControlType.","")))return false;
        string id;
        try{id=AddressOf(page)+" "+string.Join(".",page.GetRuntimeId());}catch(ElementNotAvailableException){return false;}
        if(id==emptyPage)return false;
        if(looks>=4){emptyPage=id;return false;}
        if(ct.WaitHandle.WaitOne(150))ct.ThrowIfCancellationRequested();
        return true;
    }
}
