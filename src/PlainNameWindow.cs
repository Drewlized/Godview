using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;
namespace DrewOrbit;
// Reads the window around a button for PlainNames.cs: what the button sits in, what touches it and
// everything else the last look found. Nothing here presses anything.
public static partial class Desktop{
    static PlainScene? PlainSceneOf(View view,Item item,string goal){
        var s=new PlainScene{Kind=item.Kind,Name=Shown(item),Goal=goal,Title=view.Title,Address=view.Page?.Address??"",Program=ProcessName(view.Pid),
            Secret=view.Secret,Whole=view.Whole,Busy=view.Items.Any(i=>i.Kind=="ProgressBar"),Dialog=view.DialogVisible || GetWindow(view.Window,4)!=IntPtr.Zero};
        // What it sits in, from the button up to the desktop. Windows gives each of them a name and an id.
        var cache=new CacheRequest();
        cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.AutomationIdProperty);cache.Add(AutomationElement.NativeWindowHandleProperty);
        var above=new List<AutomationElement>();
        for(var e=TreeWalker.RawViewWalker.GetParent(item.Element,cache);e!=null;e=TreeWalker.RawViewWalker.GetParent(e,cache)){
            if(above.Count>=150)return null;
            above.Add(e);
        }
        // The last one is the desktop. The window's own name is its title, which is read as the title.
        foreach(var e in above.Take(above.Count-1)){
            if((IntPtr)e.Cached.NativeWindowHandle!=view.Window && !string.IsNullOrWhiteSpace(e.Cached.Name))s.Around.Add(Clean(e.Cached.Name,300));
            if(!string.IsNullOrWhiteSpace(e.Cached.AutomationId))s.Ids.Add(Clean(e.Cached.AutomationId,120));
        }
        var own=item.Element.Current;
        s.Extra=Clean(own.HelpText+" "+own.ItemStatus,400);
        if(!string.IsNullOrWhiteSpace(own.AutomationId))s.Ids.Add(Clean(own.AutomationId,120));
        // What touches it: everything within about one button's height.
        var near=item.Rect;double reach=Math.Clamp(item.Rect.Height*1.25,24,160);near.Inflate(reach,reach);
        foreach(var c in view.Captions)(c.Rect.IntersectsWith(near)?s.Labels:s.Captions).Add(c.Label);
        foreach(var f in view.Frames)if(!f.Rect.Contains(item.Rect))(f.Rect.IntersectsWith(near)?s.Labels:s.Captions).Add(f.Name);
        foreach(var i in view.Items){
            string name=Named(i);
            if(ReferenceEquals(i,item) || name.Length==0)continue;
            bool touches=i.Rect.IntersectsWith(near) && !i.Rect.Contains(item.Rect);
            s.Names.Add(name);
            if(touches)s.Beside.Add(name);
            if(i.Kind is "Edit" or "ComboBox" or "Document" or "Spinner")s.Fields.Add(name);
            // What cannot be pressed shows words: a status bar, a column head, a cell. So does the entry
            // that is chosen in a list of pages or a row of tabs, which works as the heading of what is shown.
            else if(!Clickable(i.Kind) && i.Kind is not ("SplitButton" or "Slider" or "ScrollBar" or "Thumb") ||
                i.Kind is "TabItem" or "ListItem" or "TreeItem" && i.Element.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true)
                (touches?s.Labels:s.Captions).Add(name);
        }
        foreach(var u in view.Unusable)s.Names.Add(u.Label);
        s.Captions.AddRange(view.Below);
        // The look leaves out words that are scrolled or cut off, turned off, or inside a page that a program shows. All count too.
        if(!ReadRest(view,item,s))s.Whole=false;
        return s;
    }
    static bool ReadRest(View view,Item item,PlainScene s){
        var cache=new CacheRequest();cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ControlTypeProperty);
        cache.Add(AutomationElement.IsPasswordProperty);cache.Add(AutomationElement.BoundingRectangleProperty);
        using(cache.Activate()){
            var root=view.Page!=null?WebPage(view.Window):AutomationElement.FromHandle(view.Window);
            var rest=root.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.IsPasswordProperty,true),
                new NotCondition(new PropertyCondition(AutomationElement.NameProperty,""))));
            if(rest.Count>3000)return false;
            foreach(AutomationElement a in rest){
                var c=a.Cached;
                if(c.IsPassword)s.Secret=true;
                if(string.IsNullOrWhiteSpace(c.Name) || Automation.Compare(a,item.Element))continue;
                string kind=c.ControlType?.ProgrammaticName.Replace("ControlType.","")??"Group",name=Clean(c.Name,20000);
                if(kind is "Edit" or "ComboBox" or "Document" or "Spinner")s.RestFields.Add(name);
                // The words on the button itself are its name, not a second control.
                (Clickable(kind) || kind is "SplitButton" or "Slider" or "ScrollBar" or "Thumb"?s.RestNames:s.RestCaptions).Add(name);
            }
        }
        return true;
    }
    // A press that needs no question: the name is plain, and the window shows no risk.
    static bool PlainNamePress(View view,Item item,string goal){
        // The cheap checks come first. Reading around the button costs calls into the other app.
        if(item.Kind is "MenuItem" or "CheckBox" && item.Caption.Length==0 && item.Source==BorrowedName.From.Own)return PlainMenuPress(view,item.Element,goal);
        if(item.Kind!="Button" || item.Caption.Length>0 || item.Source!=BorrowedName.From.Own || !HarmlessName(item.Label) || !SaidWholeName(goal,item.Label))return false;
        return PlainSceneOf(view,item,goal) is {} scene && PlainPress(scene).Length==0;
    }
    /// <summary>For a caller that has only the handle: the last look must have been at that window.</summary>
    internal static bool PlainMenuPress(IntPtr owner,AutomationElement entry,string goal)=>current is {} view && view.Window==owner && PlainMenuPress(view,entry,goal);
    /// <summary>The same rule for an entry or a check mark in an open menu, a drop-down or a ribbon. Owner is a look at the
    /// window that the menu belongs to, because a menu alone shows nothing of a risk. False keeps the question.</summary>
    static bool PlainMenuPress(View owner,AutomationElement entry,string goal){
        if(!NamedAtOnce.On)return false;
        try{
            var now=entry.Current;
            string kind=now.ControlType==ControlType.MenuItem?"MenuItem":now.ControlType==ControlType.CheckBox?"CheckBox":"",label=Clean(now.Name,300);
            // On a web page anything can call itself a menu. There the question stays.
            if(kind.Length==0 || !now.IsEnabled || now.BoundingRectangle.IsEmpty || now.ProcessId!=owner.Pid || owner.Page!=null || string.IsNullOrWhiteSpace(owner.Title) ||
               !HarmlessName(label) || !SaidWholeName(goal,label))return false;
            var item=new Item(entry,kind,label,now.BoundingRectangle);
            if(PlainSceneOf(owner,item,goal) is not {} scene)return false;
            // Up to the window of the menu, or to the ribbon.
            AutomationElement? menu=null,ribbon=null;var root=AutomationElement.RootElement;
            for(var e=TreeWalker.RawViewWalker.GetParent(entry);e!=null && e!=root;e=TreeWalker.RawViewWalker.GetParent(e)){
                var c=e.Current;
                if(menu==null && c.ControlType==ControlType.Menu)menu=e;
                if(c.ClassName.Contains("Ribbon",StringComparison.OrdinalIgnoreCase) || c.Name=="Ribbon")ribbon=e;
            }
            // A check box in an ordinary dialog is not part of this.
            if(menu==null && ribbon==null)return false;
            // The other entries. One with the same words, or a price or a message among them, keeps the question.
            int same=0;
            if(menu!=null)foreach(AutomationElement other in menu.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem))){
                string name=Clean(other.Current.Name,300);
                if(ControlName(name)==ControlName(label)){same++;continue;}
                if(name.Length>0)scene.Names.Add(name);
            }
            if(same>1)return false;
            // The window itself can hold the entry too, when its look was taken while the menu was open.
            string own=ControlName(label);
            if(scene.Names.Count(n=>ControlName(n)==own) is int seen && seen>0){
                if(owner.Items.Count(i=>ControlName(Named(i))==own && i.Rect!=item.Rect)>0)return false;
                scene.Names.RemoveAll(n=>ControlName(n)==own);
            }
            scene.Kind="MenuItem";scene.Toggle=kind=="CheckBox" || entry.TryGetCurrentPattern(TogglePattern.Pattern,out _);
            scene.Opened.AddRange(OpenAbove(owner,menu==null?ribbon:null));
            return PlainPress(scene).Length==0;
        }catch(Exception e)when(e is ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException or TimeoutException){return false;}
    }
    // An entry that the older list lets through, in a menu that moves or makes something.
    static bool OlderMenuAsks(View view,Item item)=>item.Kind=="MenuItem" && view.Page==null && HarmlessControl(item.Kind,Shown(item)) && MenuWayAsks(OpenAbove(view,null));
    // What is open now in the windows of the program: "View", then "Sort by". In a ribbon it is the tab in front.
    static List<string> OpenAbove(View owner,AutomationElement? ribbon){
        var found=new List<string>();
        if(ribbon!=null){
            foreach(AutomationElement tab in ribbon.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem),
                new PropertyCondition(SelectionItemPattern.IsSelectedProperty,true))))found.Add(Clean(tab.Current.Name,300));
        }
        var open=new AndCondition(new PropertyCondition(ExpandCollapsePattern.ExpandCollapseStateProperty,ExpandCollapseState.Expanded),
            new OrCondition(new[]{ControlType.MenuItem,ControlType.Button,ControlType.SplitButton}.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray()));
        foreach(AutomationElement window in AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,(int)owner.Pid)))
            foreach(AutomationElement way in window.FindAll(TreeScope.Descendants,open))found.Add(Clean(way.Current.Name,300));
        return found;
    }
    // "Next" in a window that takes money or a password, signs in or installs.
    static bool PlainStepAsks(View view,Item item,string goal){
        if(item.Kind is not ("Button" or "Hyperlink") || ControlName(Shown(item)) is not ("next" or "next page"))return false;
        return PlainSceneOf(view,item,goal) is {} scene && StepAsks(scene);
    }
}
