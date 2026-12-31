using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>
/// A web page is longer than the window. What was asked for can stand further down or up, and then the list of what is in view
/// doesn't have it. This looks through the names of the whole page and only brings one of them into view. It presses nothing:
/// the window is read again afterwards, and every check of an ordinary click follows.
/// </summary>
public static partial class Desktop
{
    /// <summary>What fits the words and is out of view. Best: how well the best one fits, 9 for exactly the name that was said.</summary>
    internal sealed record Further(PickControl.Thing[] Things,AutomationElement[] At,AutomationElement[][] Same,int Best,long Spent);
    /// <summary>All the time the search may take, the look at others of the same name included. Then the request goes on as before.</summary>
    const int FurtherMs=1500;
    // Not kept in a field: then the rules above can be tried on a computer without Windows' own files.
    static ControlType[] furtherKinds=>[ControlType.Hyperlink,ControlType.Button,ControlType.CheckBox,ControlType.RadioButton,ControlType.TabItem,ControlType.ComboBox];

    /// <summary>How well a name fits what was said: 9 for the name itself, otherwise the number of telling words in both.</summary>
    internal static int NameFits(string goal,string name)
    {
        string said=DirectLabel(goal) is {Length:>0} label?label:NamedView(goal);
        // "Next page" is the link "Next", "the previous comic" is "< Prev".
        var turn=turning;
        if(turn==null || turn.Item1!=goal)turning=turn=Tuple.Create(goal,HereFirst.Read(goal));
        return said.Length>1 && ExactName(said,name) || turn.Item2 is {} wish && (wish.Turn!="" || wish.Name!=said) && HereFirst.Fits(wish,"Hyperlink",name)==2?9:PickShares(goal,name);
    }
    static volatile Tuple<string,HereFirst.Wish?>? turning;
    /// <summary>The page is only searched when it has something that fits better than what is in view, or when nothing in view was right.</summary>
    internal static bool FurtherFirst(int further,int inView)=>further>=2 && further>inView;

    /// <summary>The search with its time limit. A browser that is still answering is left alone, so "stop" and the limit always count.</summary>
    internal static async Task<Further?> FindFurther(IntPtr h,string goal,CancellationToken token)
    {
        try{return await Task.Run(()=>OutOfView(h,goal,token),token).WaitAsync(TimeSpan.FromMilliseconds(FurtherMs),token);}
        catch(TimeoutException){return null;}
    }
    internal static Further? OutOfView(IntPtr h,string goal,CancellationToken token)
    {
        var clock=Stopwatch.StartNew();
        if(!Browser(h) && !PageApp(h))return null;
        try{
            var root=AutomationElement.FromHandle(h);
            var page=VisiblePage(root)??root;
            var facts=new CacheRequest();
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty})facts.Add(p);
            var wanted=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,true),new PropertyCondition(AutomationElement.IsEnabledProperty,true),
                new PropertyCondition(AutomationElement.IsPasswordProperty,false),new OrCondition(furtherKinds.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray()));
            AutomationElementCollection all;
            using(facts.Activate())all=page.FindAll(TreeScope.Descendants,wanted);
            token.ThrowIfCancellationRequested();
            double top=page.Current.BoundingRectangle.Top;
            var fits=new Dictionary<string,int>();
            var hits=new List<(AutomationElement At,string Name,string Kind,int Fit)>();
            foreach(AutomationElement a in all){
                token.ThrowIfCancellationRequested();
                if(clock.ElapsedMilliseconds>FurtherMs)return null;
                string name=Clean(a.Cached.Name??"",72);
                if(name.Length<2 || Sensitive(name))continue;
                if(!fits.TryGetValue(name,out int fit))fits[name]=fit=NameFits(goal,name);
                if(fit>0)hits.Add((a,name,a.Cached.ControlType.ProgrammaticName.Replace("ControlType.",""),fit));
            }
            if(hits.Count==0)return null;
            var things=new List<PickControl.Thing>();var at=new List<AutomationElement>();var same=new List<AutomationElement[]>();
            foreach(var g in hits.GroupBy(x=>(x.Kind,x.Name)).OrderByDescending(g=>g.First().Fit).Take(PickControl.Part)){
                var first=g.First();
                things.Add(new(things.Count+1,first.Name,first.Kind,first.At.Cached.BoundingRectangle.Bottom<=top?"further up":"further down"));
                at.Add(first.At);same.Add(hits.Where(x=>string.Equals(x.Name,first.Name,StringComparison.OrdinalIgnoreCase)).Take(25).Select(x=>x.At).ToArray());
            }
            return new([..things],[..at],[..same],hits.Max(x=>x.Fit),clock.ElapsedMilliseconds);
        }
        catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
    }
    // The same link in the text, in a table and at the end of an article is one link.
    static bool OnePlace(IEnumerable<AutomationElement> same,CancellationToken token=default)
    {
        var all=same.Take(25).ToArray();
        if(all.Length>24 || all.Any(a=>a.Current.ControlType!=ControlType.Hyperlink))return false;
        string where="";
        foreach(var a in all){
            token.ThrowIfCancellationRequested();
            string to=Val(a);
            if(to.Length==0 || where!="" && to!=where)return false;
            where=to;
        }
        return where!="";
    }
    /// <summary>Whether the page has more than one thing of that name: in view, out of view or of another kind. Then one question comes
    /// before the press. Links that all lead to the same place are one thing. No answer in time counts as more than one.</summary>
    internal static async Task<bool> Several(IntPtr h,Further further,PickControl.Thing thing,CancellationToken token)
    {
        bool Look(CancellationToken end)
        {
            try{
                var all=further.Same[thing.Id-1].ToList();
                var view=RequireView(h);
                foreach(var i in view.Items.Take(view.InPage>0?view.InPage:view.Items.Count))
                    if(Clickable(i.Kind) && string.Equals(Clean(Shown(i),72),thing.Name,StringComparison.OrdinalIgnoreCase) && !all.Any(a=>Automation.Compare(a,i.Element)))all.Add(i.Element);
                return all.Count>1 && !OnePlace(all,end);
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return true;}
        }
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);
        int left=(int)Math.Max(100,FurtherMs-further.Spent);
        limit.CancelAfter(left);
        try{return await Task.Run(()=>Look(limit.Token),limit.Token).WaitAsync(limit.Token);}
        catch(OperationCanceledException)when(!token.IsCancellationRequested){return true;}
    }
    /// <summary>Scrolls until it is in view and stands still. False when that doesn't work or it is no longer the same.</summary>
    static bool BringIn(IntPtr h,AutomationElement a,string name,CancellationToken token)
    {
        try{
            if(GetForegroundWindow()!=h || Clean(a.Current.Name??"",72)!=name || !a.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var p))return false;
            token.ThrowIfCancellationRequested();RequireFocus(h);
            ((ScrollItemPattern)p).ScrollIntoView();
            var last=System.Windows.Rect.Empty;
            for(int i=0;i<25;i++){
                if(token.WaitHandle.WaitOne(60))token.ThrowIfCancellationRequested();
                var c=a.Current;
                // Some pages glide there. A place read on the way would be wrong at the press.
                if(!c.IsOffscreen && c.BoundingRectangle==last)return true;
                last=c.IsOffscreen?System.Windows.Rect.Empty:c.BoundingRectangle;
            }
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException && e is not InputTakeoverException){}
        return false;
    }
    /// <summary>Brings it into view and reads the window again. The number it has in the new list, or 0.</summary>
    internal static int Reach(IntPtr h,string goal,Further further,PickControl.Thing thing,out SeenControls seen,CancellationToken token)
    {
        seen=SeenControls.None;
        var at=further.At[thing.Id-1];
        if(!BringIn(h,at,thing.Name,token))return 0;
        InspectFor(h,goal,out seen,token);
        var view=RequireView(h);
        return view.Items.FindIndex(i=>i.Kind==thing.Kind && Clean(Shown(i),72)==thing.Name && Automation.Compare(i.Element,at))+1;
    }
}
