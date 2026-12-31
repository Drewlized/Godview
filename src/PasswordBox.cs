using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>Whether the controls of a page are really there. A browser that nobody asked anything yet shows a page without controls, or no
/// page, and "no password box" means nothing then. Each frame of another website comes by itself, a moment later. Pure, so it can be tested.</summary>
internal static class PageControls
{
    /// <param name="Address">"" for a frame's outer part, and for a page that Chrome has only made room for.</param>
    /// <param name="Child">Anything at all is in it.</param>
    internal readonly record struct Doc(string Id,string Address,bool Child,Rectangle Box);
    /// <summary>What is not there yet, or "" when all of it is.</summary>
    /// <param name="places">Where the window shows a page. Two pages side by side are two places.</param>
    /// <param name="settled">A frame with an address and nothing in it: has it been like that for a while? Empty places for advertising are.</param>
    /// <param name="frames">False looks only at the pages themselves.</param>
    internal static string Missing(IReadOnlyList<Doc> docs,IReadOnlyList<Rectangle> places,Func<Doc,bool> settled,bool frames=true)
    {
        if(places.Count==0)return "no place for a page";
        foreach(var place in places)
            if(!docs.Any(d=>d.Address.Length>0 && d.Child && Size(Rectangle.Intersect(d.Box,place))>=Size(place)/4))return "page";
        if(frames)foreach(var d in docs)
            // No password box fits in a frame this small. Counters of visitors are.
            if(!d.Child && d.Box.Width>=40 && d.Box.Height>=12 && (d.Address.Length==0 || !settled(d)))return "frame";
        return "";
    }
    static double Size(Rectangle r)=>(double)r.Width*r.Height;
}

// The one place that says whether a window shows a password box. "Not ready", an error and no answer all count as yes.
public static partial class Desktop
{
    const long EmptyFrameMs=2000;
    static readonly Dictionary<string,long> emptyFrames=new();
    static volatile string pageKnown="";
    /// <summary>Browsers, and programs with a page of the same kind inside.</summary>
    static bool HoldsPage(IntPtr h)=>Browser(h) || PageApp(h) || AutomationClass(h)=="MozillaWindowClass";
    static List<Rectangle> PagePlaces(IntPtr h){
        List<Rectangle> pages=[],inside=[];
        EnumChildWindows(h,(child,_)=>{
            string kind=AutomationClass(child);
            // Nothing may be thrown in here, because Windows is the caller.
            if(kind.StartsWith("Chrome_",StringComparison.Ordinal) && IsWindowVisible(child) && GetWindowRect(child,out var r) && r.Right-r.Left>=120 && r.Bottom-r.Top>=50)
                (kind=="Chrome_RenderWidgetHostHWND"?pages:inside).Add(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));
            return true;
        },IntPtr.Zero);
        return pages.Count>0?pages:inside.Count>0?inside:[Bounds(h)];
    }
    static List<PageControls.Doc> PageDocs(IntPtr h,CancellationToken stop){
        var docs=new List<PageControls.Doc>();
        foreach(AutomationElement d in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,visibleDocument)){
            stop.ThrowIfCancellationRequested();
            var r=d.Current.BoundingRectangle;
            docs.Add(new(string.Join(".",d.GetRuntimeId()),AddressOf(d),TreeWalker.ControlViewWalker.GetFirstChild(d)!=null,
                r.IsEmpty || double.IsInfinity(r.Width)?Rectangle.Empty:new((int)r.Left,(int)r.Top,(int)r.Width,(int)r.Height)));
        }
        return docs;
    }
    // The page can still be loading, so an empty frame counts as empty only when it was that some time ago too.
    static bool EmptyForLong(IntPtr h,PageControls.Doc frame){
        string key=h+" "+frame.Id+" "+frame.Address;
        lock(emptyFrames){
            if(emptyFrames.TryGetValue(key,out long since))return Environment.TickCount64-since>=EmptyFrameMs;
            if(emptyFrames.Count>=300)emptyFrames.Clear();
            emptyFrames[key]=Environment.TickCount64;return false;
        }
    }
    /// <summary>Comes back when the controls of the page are there, and is cancelled when they don't come in time. Asking is what makes a
    /// browser build them. A page that wasn't seen like this before is looked at twice, because its frames come later.</summary>
    internal static void AwaitPage(IntPtr h,CancellationToken stop,bool frames=true){
        if(!HoldsPage(h))return;
        for(string last="";;){
            stop.ThrowIfCancellationRequested();
            IReadOnlyList<PageControls.Doc> docs;
            try{docs=PageDocs(h,stop);}catch(ElementNotAvailableException){docs=[];} // The page changed while it was read.
            if(PageControls.Missing(docs,PagePlaces(h),d=>EmptyForLong(h,d),frames).Length==0){
                if(!frames)return; // The page itself comes in one piece.
                string seen=h+" "+string.Join("|",docs.Select(d=>d.Id+" "+d.Address));
                if(seen==last || seen==pageKnown){pageKnown=seen;return;}
                last=seen;
            }else last="";
            if(stop.WaitHandle.WaitOne(150))stop.ThrowIfCancellationRequested();
        }
    }
    /// <summary>For a read of the whole window anyway. Only when a browser's page is missing in the answer is it waited for, and read once more.</summary>
    /// <param name="docs">The documents in an answer.</param>
    internal static T ReadWithPage<T>(IntPtr h,CancellationToken stop,Func<T> read,Func<T,IReadOnlyList<PageControls.Doc>> docs){
        var first=read();
        if(!Browser(h) || PageControls.Missing(docs(first),PagePlaces(h),_=>true,false).Length==0)return first;
        AwaitPage(h,stop,frames:false);
        return read();
    }
    /// <summary>A password box, also one that shows its password. False only when the controls are there and none of them is one.</summary>
    internal static bool ShowsPassword(IntPtr h,CancellationToken stop){
        try{
            AwaitPage(h,stop);
            var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
            cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.IsPasswordProperty);
            var root=AutomationElement.FromHandle(h);
            using(cache.Activate())
                return root.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                    new OrCondition(new PropertyCondition(AutomationElement.IsPasswordProperty,true),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))))
                    .Cast<AutomationElement>().Any(e=>e.Cached.IsPassword || ScreenSecrets.Name.IsMatch(e.Cached.Name??""));
        }catch(Exception e)when(e is not OutOfMemoryException){
            Debug.WriteLine(e.GetType().Name);return true;
        }
    }
}
