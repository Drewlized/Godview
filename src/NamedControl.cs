using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace DrewOrbit;
// Deciding which control a spoken or typed name means. Every rule here needs
// exact words. Anything less certain is left to a question or to the planner.
public static partial class Desktop {
    static string Composed(string s){
        if(Ascii.IsValid(s))return s;
        try{return s.Normalize();}catch(ArgumentException){return s;} // Unpaired surrogates.
    }
    static string Shown(Item item)=>item.Caption.Length>0?item.Caption:item.Label;
    static string Named(Item item)=>item.Full.Length>0?item.Full:item.Label;
    static bool Clickable(string kind)=>kind is "Button" or "TabItem" or "MenuItem" or "Edit" or "ComboBox" or "ListItem" or "TreeItem" or "Hyperlink" or "RadioButton" or "CheckBox";
    static bool Field(Item item)=>item.Kind is "Edit" or "ComboBox";

    // Words drops symbols, so "Zoom +" and "Zoom -" would read the same.
    // A dash between words is punctuation. One at the end or before a number is not.
    static readonly Regex mark=new(@"[+#%*=<>\u00D7\u00F7]|-(?!\s*[\p{L}\p{N}])|(?<![\p{L}\p{N}])-(?=\p{N})");
    static string Signs(string text)=>Regex.Replace(text,@"[\u2010-\u2015\u2212\uFE63\uFF0D]","-").Replace('\uFF0B','+');
    static string Marks(string text)=>string.Concat(mark.Matches(Signs(text)).Select(m=>m.Value));
    static bool SameMarks(string goal,string label){
        string asked=Marks(goal);
        if(asked.Length==0)return true; // Speech often leaves a symbol out.
        string actual=Marks(label);
        return asked==actual || actual.Length==0 && asked.All(c=>c=='-');
    }
    // One CJK character can be a whole word. One Latin letter is too little to act on.
    static bool TooShort(string name)=>name.Length==0 || name.Length==1 && name[0]<'\u2E80';
    static bool Spelled(string requested,string label)=>requested==ControlName(label) || requested==Words(label) || Aliases(label).Contains(requested);
    static bool ExactName(string requested,string label)=>Spelled(requested,label) || SameJoined(requested,label) ||
        Uncounted(label) is var bare && bare!=label && (Spelled(requested,bare) || SameJoined(requested,bare));
    // What an app hangs behind a name while it runs: "Cart (3)", "Inbox (12)", "Alerts 99+", "Updates, 4 new", "Chat ●", "Themes (new)".
    // The name with it is tried first, so "Report (2)" is still found by its number. "What's new" keeps its word: only a
    // "new" that is set apart is a mark.
    static readonly Regex Counted=new(@"(?:\s*[\(\[]\s*(?:\d{1,3}(?:[.,\u00a0 ]\d{3})*\+?(?: (?:new|unread|items?|notifications?|messages?|alerts?|updates?))?|new)\s*[\)\]]|\s*[,\u00b7\u2022|:\u2013-]\s*(?:\d{1,4}\+?(?: (?:new|unread|items?|notifications?|messages?|alerts?|updates?))?|new)|\s+\d{1,3}\+?(?: (?:new|unread|items?|notifications?|messages?|alerts?|updates?))?|\s*[\u2022\u25cf\u25c9\u2b24\ud83d\udd34]+)\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string Uncounted(string label)=>Counted.Replace(label,"",1) is var bare && bare.Any(char.IsLetter)?bare.TrimEnd():label;
    // Speech writes "login", "check out" and "whats new" where the screen says "Log in", "Checkout" and "What's new".
    // One missing or extra space, or an apostrophe, is the same name. Five letters or more, so "a b" is never "ab",
    // and "we at her" is never "Weather".
    static bool SameJoined(string requested,string label){
        // "PayNow" hides its risky word from the rules that read the label, so it must be found the careful way.
        if(LastingEffect(requested) && !LastingEffect(label))return false;
        string shown=ControlName(label.Replace("'","").Replace("\u2019",""));
        var (longer,shorter)=requested.Length>=shown.Length?(requested,shown):(shown,requested);
        if(shorter.Length<5 || longer.Length>shorter.Length+1)return false;
        if(longer==shorter)return true;
        for(int i=0;i<longer.Length;i++)if(longer[i]==' ' && longer.Remove(i,1)==shorter)return true;
        return false;
    }
    // The request names this control in the words speech uses for it: "okay", "login", "privacy and security".
    // A risky word in the spoken name must be readable on the control too. "PayNow" and "De&lete" hide theirs,
    // so they are not named this way and keep their question. Words after the name are not part of it.
    static bool SaidName(string goal,string label){
        string asked=DirectLabel(goal);
        if(asked.Length==0)asked=LiteralName(goal);
        return asked.Length>0 && ExactName(asked,label) && (!LastingEffect(asked) || LastingEffect(label));
    }
    static IEnumerable<string> Aliases(string label){
        if(Marks(label).Length>0)yield return Words(mark.Replace(Signs(label),m=>m.Value switch{"+"=>" plus ","-"=>" minus ",_=>m.Value}));
        if(label.Contains('&'))yield return Words(label.Replace("&","")); // An access key left in the name.
        if(label.Contains('&'))yield return ControlName(label.Replace("&"," and ")); // Speech says "and" for "&".
        // Speech writes the word out. Only the whole name counts, so "Okay, got it" is still found by its first word.
        if(Words(label) is "ok" or "okay")yield return Words(label)=="ok"?"okay":"ok";
        // East Asian menus print the access key after the name.
        var bare=Regex.Replace(label,@"(?<=[\u2E80-\uD7FF\uF900-\uFAFF])\s*\(&?[A-Za-z0-9]\)","");
        if(bare!=label)yield return Words(bare);
    }
    // True when the request itself says what kind of control the name belongs to.
    static bool AskedFor(string goal,string label,string role)=>Regex.IsMatch(Words(goal),
        @"(?:^| )(?:"+Regex.Escape(label)+@" (?:"+role+@")|(?:"+role+@") (?:named|called|labelled|labeled|that says|that reads|with the (?:name|label)|for) "+Regex.Escape(label)+@")(?: |$)");
    static bool RoleFits(Item item,string goal,string label){
        string own=Words(Named(item)); // A button can be called "New tab".
        if(AskedFor(goal,label,"tab") && !own.EndsWith(" tab",StringComparison.Ordinal))
            return item.Kind is "TabItem" or "RadioButton" or "ListItem" or "Hyperlink";
        if(AskedFor(goal,label,"check box|checkbox") && !Regex.IsMatch(own,@" check ?box$"))
            return item.Kind=="CheckBox" || item.Element.TryGetCurrentPattern(TogglePattern.Pattern,out _);
        if(AskedFor(goal,label,"text box|text field|edit field") && !Regex.IsMatch(own,@" (?:box|field)$"))return Field(item);
        return true;
    }

    // A request that is nothing but one visible name, such as "Terms and conditions" or "Not interested".
    // The words that normally mark a second step or a refusal are allowed only as the whole name of one control.
    static string LiteralName(string goal){
        var m=Regex.Match(Words(Actions.CommandText(goal)),@"^(?:click|press|tap|hit|select|choose|pick)(?: on)? (?:the )?(.+?)(?: button| link| tab)?$");
        return m.Success && Regex.IsMatch(m.Groups[1].Value,@"\b(?:and|or|before|after|then|except|not|don t|without|instead)\b")?m.Groups[1].Value:"";
    }
    static string LiteralTarget(View view,string goal){
        string name=LiteralName(goal);
        if(name.Length==0)return "";
        var found=view.Items.Where(i=>Clickable(i.Kind) && ExactName(name,Named(i)) && SameMarks(goal,Named(i))).Take(4).ToArray();
        // "Log in or sign up" beside "Login or sign up": take the one written the way the request was heard.
        if(found.Length>1 && found.Where(i=>Spelled(name,Named(i))).ToArray() is {Length:>0} spelled)found=spelled;
        return found.Length==1 && Unchanged(found[0])?Choose(view,goal,found[0],null):"";
    }
    static string Choose(View view,string goal,Item item,Item? reference){
        view.Named=item;view.NamedGoal=goal;view.Reference=reference;
        view.RankedPeers=Array.Empty<Item>();
        return (view.Items.IndexOf(item)+1).ToString();
    }

    // The caption a person reads for a field: beside it first, otherwise above it.
    static Item? CaptionOf(View view,Item field,Item[] captions){
        double unit=Math.Max(96,view.Dpi)/96d;
        var f=field.Rect;
        Item? best=null;
        double near=double.MaxValue;
        foreach(bool row in new[]{true,false}){
            foreach(var caption in captions){
                var c=caption.Rect;
                bool mirrored=Regex.IsMatch(caption.Label,@"[\u0590-\u08FF\uFB1D-\uFEFC]");
                double gap;
                if(row){
                    if(Math.Min(f.Bottom,c.Bottom)-Math.Max(f.Top,c.Top)<Math.Min(f.Height,c.Height)/2)continue;
                    gap=mirrored?c.Left-f.Right:f.Left-c.Right;
                    if(gap>240*unit)continue;
                }else{
                    if(Math.Abs(mirrored?c.Right-f.Right:c.Left-f.Left)>24*unit)continue;
                    gap=f.Top-c.Bottom;
                    if(gap>Math.Max(12*unit,c.Height))continue;
                }
                if(gap<-3 || gap>=near)continue;
                near=gap;best=caption;
            }
            if(best!=null)break;
        }
        return best;
    }
    static bool FieldTarget(View view,string goal,string label,Item[] exact,out string id,out string why){
        id=why="";
        var suffix=Regex.Match(label,@"^(.{2,}?) (?:text |edit |entry |input )?(?:field|box|input)$");
        bool asked=suffix.Success || AskedFor(goal,label,"text box|text field|edit field");
        if(suffix.Success && exact.Length>0)return false; // "Search box" is the whole name.
        string name=suffix.Success?suffix.Groups[1].Value:label;
        var fields=view.Items.Where(Field).ToArray();
        if(fields.Length==0)return false;
        var named=fields.Where(f=>f.Label.Length>0 && LabelScore(name,Named(f))==4).ToArray();
        // Text drawn inside a button or list row names that control, not a field.
        var captions=view.Captions.Where(c=>!view.Items.Any(i=>i.Kind!="Document" && i.Rect.Contains(c.Rect))).ToArray();
        var wanted=captions.Where(c=>Words(c.Label)==name).ToArray();
        var beside=wanted.Length==0?[]:fields.Select(f=>(Field:f,Caption:CaptionOf(view,f,captions)))
            .Where(p=>p.Caption!=null && wanted.Contains(p.Caption)).ToArray();
        if(beside.Length>1 && named.Length!=1){
            if(Settle(view,goal,beside.Select(b=>b.Field).ToArray(),out why) is {} chosen)beside=beside.Where(b=>ReferenceEquals(b.Field,chosen)).ToArray();
            else return true;
        }
        if(beside.Length==1){
            var (field,caption)=beside[0];
            // Inherited names can belong to a neighbouring field. Trust the visible
            // caption only when the other field visibly has a different one.
            var other=named.Where(n=>!ReferenceEquals(n,field)).ToArray();
            if(other.Length>0 && !(other.Length==1 && CaptionOf(view,other[0],captions) is {} seen && Words(seen.Label)!=name)){
                if(Settle(view,goal,[field,..other],out why) is not {} chosen)return true;
                if(!ReferenceEquals(chosen,field)){
                    id=Unchanged(chosen)?Choose(view,goal,chosen,null):"";
                    if(id=="")why="That field changed before I could use it.";
                    return true;
                }
            }
            if(field.Label.Length==0 || !ExactName(name,field.Label))field.Caption=caption!.Label;
            id=Choose(view,goal,field,caption);
            if(!ReferenceStable(view,field) || !Unchanged(field)){id="";why="That field changed before I could use it.";}
            return true;
        }
        if(!asked)return false;
        if(named.Length==0)named=fields.Where(f=>LabelScore(name,Named(f))>0).ToArray();
        if(named.Length==0)return false;
        if(named.Length>1 && Settle(view,goal,named,out why) is {} best)named=[best];
        if(named.Length>1)return true;
        if(!Unchanged(named[0]))why="That field changed before I could use it.";
        else id=Choose(view,goal,named[0],null);
        return true;
    }

    // "Edit in the Shipping group" or "Rename in the Beta row".
    static IEnumerable<(string Name,string Place,bool Row)> Places(string label){
        foreach(Match m in Regex.Matches(label,@" (?:in|inside|within|under|for|from|on) (?:the |my )?")){
            var place=Regex.Match(label[(m.Index+m.Length)..],@"^(.{2,}?)(?: (?:(row|line|entry)|group|section|panel|pane|area|box|card|folder|list|menu))?$");
            if(m.Index>0 && place.Success)
                yield return (ControlName(label[..m.Index]),place.Groups[1].Value,place.Groups[2].Success);
        }
    }
    static Item? Container(View view,Item item,string place){
        var cache=new CacheRequest();
        cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.BoundingRectangleProperty);
        cache.Add(AutomationElement.ControlTypeProperty);cache.Add(AutomationElement.NativeWindowHandleProperty);
        var node=item.Element;
        for(int depth=0;depth<24;depth++){
            node=TreeWalker.ControlViewWalker.GetParent(node,cache);
            if(node==null || node.Cached.NativeWindowHandle==view.Window.ToInt64())return null;
            string name=Clean(node.Cached.Name??"",300);
            if(Words(name)==place)return new(node,node.Cached.ControlType.ProgrammaticName.Replace("ControlType.",""),name,node.Cached.BoundingRectangle);
        }
        return null;
    }
    static Item? RowLabel(View view,Item item,string place){
        var r=item.Rect;
        var row=view.Captions.Concat(view.Items.Where(i=>i.Cell)).Where(c=>Words(c.Label)==place && !ReferenceEquals(c,item) &&
            c.Rect.Top+c.Rect.Height/2>=r.Top && c.Rect.Top+c.Rect.Height/2<r.Bottom && !c.Rect.IntersectsWith(System.Windows.Rect.Inflate(r,-3,-3))).ToArray();
        // A cell and the text inside it are one label.
        return row.Length>0 && row.All(c=>row[0].Rect.IntersectsWith(c.Rect))?row[0]:null;
    }
    static bool PlacedTarget(View view,string goal,string label,out string id,out string why){
        id=why="";
        foreach(var (name,place,row) in Places(label)){
            var named=view.Items.Where(i=>(Clickable(i.Kind) || i.Cell) && LabelScore(name,Named(i))==4 && SameMarks(goal,Named(i))).Take(40).ToArray();
            var found=named.Select(i=>(Item:i,Place:row?RowLabel(view,i,place):Container(view,i,place)??RowLabel(view,i,place)))
                .Where(p=>p.Place!=null).ToArray();
            if(found.Length==0)continue;
            if(found.Length>1){
                if(Settle(view,goal,found.Select(f=>f.Item).ToArray(),out why) is not {} chosen)return true;
                found=found.Where(f=>ReferenceEquals(f.Item,chosen)).ToArray();
            }
            id=Choose(view,goal,found[0].Item,found[0].Place);
            if(!ReferenceStable(view,found[0].Item) || !Unchanged(found[0].Item)){id="";why="That part of the window changed. Please try again.";}
            return true;
        }
        return false;
    }

    // Table cells: the visible text may be the element's name, its value, or a
    // text element inside a selectable row.
    static bool CellTarget(View view,string goal,string label,out string id,out string why){
        id=why="";
        var found=new List<Item>();
        var time=Stopwatch.StartNew();
        foreach(var cell in view.Items.Where(i=>i.Cell).Take(400)){
            if(time.ElapsedMilliseconds>500)return false; // An unread cell could be a second match.
            string text=cell.Label;
            if(!cell.Selectable)text=Clean(Val(cell.Element));
            if(LabelScore(label,text)!=4 || !SameMarks(goal,text))continue;
            if(text!=cell.Label)cell.Caption=text;
            found.Add(cell);
        }
        foreach(var text in view.Captions.Where(c=>c.Cell && LabelScore(label,c.Label)==4 && SameMarks(goal,c.Label))){
            var row=TreeWalker.ControlViewWalker.GetParent(text.Element);
            var owner=row==null?null:view.Items.FirstOrDefault(i=>i.Selectable && i.Kind=="DataItem" && Automation.Compare(i.Element,row));
            if(owner==null)continue;
            owner.Caption=text.Label;
            found.Add(owner);
        }
        if(found.Count==0)return false;
        if(found.Count>1 && Settle(view,goal,found.ToArray(),out why) is {} best)found=[best];
        if(found.Count>1)return true;
        if(!found[0].Selectable)why="I found that cell, but the app gives me no way to select it.";
        else if(!Unchanged(found[0]))why="That cell changed before I could use it.";
        else id=Choose(view,goal,found[0],null);
        return true;
    }

    // A list row and the only button inside it can share a name. Clicking the
    // middle of either is not the same, so take the inner, specific control.
    static Item[] Innermost(Item[] matches)=>matches.Length<2?matches:matches.Where(outer=>
        outer.Kind is not ("ListItem" or "DataItem") || !matches.Any(inner=>{
            if(inner.Kind is not ("Button" or "Hyperlink") || !outer.Rect.Contains(inner.Rect))return false;
            var node=inner.Element;
            for(int i=0;i<6 && node!=null;i++){
                node=TreeWalker.ControlViewWalker.GetParent(node);
                if(node!=null && Automation.Compare(node,outer.Element))return true;
            }
            return false;
        })).ToArray();

    // A position such as "left" depends on every control with that name. Record
    // where they all are, so one that appears later cannot change the meaning.
    static System.Windows.Rect[] Twins(IntPtr h,Item[] matches){
        Condition Any(AutomationProperty property,object[] values)=>values.Length==1?new PropertyCondition(property,values[0]):
            new OrCondition(values.Select(v=>(Condition)new PropertyCondition(property,v)).ToArray());
        var cache=new CacheRequest();
        cache.Add(AutomationElement.BoundingRectangleProperty);
        using(cache.Activate())
            return AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(
                new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsEnabledProperty,true),
                Any(AutomationElement.NameProperty,matches.Select(i=>(object)(i.Element.Cached.Name??"")).Distinct().ToArray()),
                Any(AutomationElement.ControlTypeProperty,matches.Select(i=>(object)i.Element.Cached.ControlType).Distinct().ToArray())))
                .Cast<AutomationElement>().Select(e=>e.Cached.BoundingRectangle).OrderBy(r=>r.Top).ThenBy(r=>r.Left).ToArray();
    }

    // An open menu is a separate, captionless window. UI Automation lists it under
    // the app window that owns it, but the window at that point is the menu.
    // Qt programs such as OBS open a menu without saying whose it is. The process is compared below.
    static bool LooseMenu(IntPtr h,IntPtr top)=>GetAncestor(top,3)==top && AutomationClass(top).Contains("QWindowPopup",StringComparison.Ordinal) && GetForegroundWindow() is var front && (front==h || front==top);
    // The programs of Windows that are shown in a frame open their menus as windows of the program itself, not of the frame.
    static bool HostedPopup(IntPtr h,IntPtr top){
        if(h==IntPtr.Zero || top==IntPtr.Zero || top==h || !IsWindowVisible(top))return false;
        var name=new StringBuilder(120);GetClassName(top,name,name.Capacity);
        if(name.ToString()!="Xaml_WindowedPopupClass")return false;
        name.Clear();GetClassName(h,name,name.Capacity);
        if(name.ToString()!="ApplicationFrameWindow")return false;
        var inner=FindWindowEx(h,IntPtr.Zero,"Windows.UI.Core.CoreWindow",null);
        if(inner==IntPtr.Zero)return false;
        GetWindowThreadProcessId(inner,out uint shown);
        GetWindowThreadProcessId(top,out uint pid);
        return pid==shown && FramedProgram(ProcessName(pid));
    }
    static bool PopupOf(IntPtr h,IntPtr top){
        if(HostedPopup(h,top))return true;
        if(top==IntPtr.Zero || top==h || !IsWindowVisible(top) || GetAncestor(top,3)!=h && FastDesk.OwnerOf(top)!=h && !QtMenu(top) && !LooseMenu(h,top) || (NativeStyle(top,-16)&0x00C00000)==0x00C00000)return false;
        GetWindowThreadProcessId(h,out uint owner);
        GetWindowThreadProcessId(top,out uint pid);
        return pid==owner;
    }
    // Programs made with Qt, such as OBS, open menus that Windows does not list under any window.
    [GeneratedRegex(@"^Qt\d+QWindowPopup")] private static partial Regex QtPopup();
    static bool QtMenu(IntPtr top){
        var name=new StringBuilder(120);GetClassName(top,name,name.Capacity);
        return GetAncestor(top,3)==top && QtPopup().IsMatch(name.ToString());
    }
    // An older menu is a window of its own. Read through the program's window, its items are called hidden.
    static List<AutomationElement> ClassicMenuItems(IntPtr h,CacheRequest cache){
        var menus=new List<IntPtr>();var items=new List<AutomationElement>();
        EnumWindows((w,_)=>{if(AutomationClass(w)=="#32768" && PopupOf(h,w))menus.Add(w);return menus.Count<6;},IntPtr.Zero);
        if(menus.Count==0)return items;
        try{
            using(cache.Activate())
                foreach(var w in menus)
                    foreach(AutomationElement a in AutomationElement.FromHandle(w).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem),
                        new PropertyCondition(AutomationElement.IsOffscreenProperty,false),new PropertyCondition(AutomationElement.IsEnabledProperty,true))))items.Add(a);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
        return items;
    }
    // Receives still has to confirm that the point reaches this exact control.
    static bool OwnsPoint(IntPtr h,Item item,Point point){
        var top=TopAt(point);
        if(top==h)return true;
        if(item.Kind!="MenuItem"){
            // The end of File Explorer's toolbar opens as a small window with buttons in it.
            GetWindowThreadProcessId(h,out uint pid);
            // So does the find bar of Edge, with its field.
            // Firefox's own menu holds buttons, and the lists of Windows 11's programs open in a window of their own.
            string program=ProcessName(pid),kind=AutomationClass(top);
            if(!(item.Kind=="Button" && (program=="explorer" || program=="firefox" && kind=="MozillaDropShadowWindowClass") || item.Kind=="Edit" && program=="msedge" ||
                 item.Kind=="ListItem" && program is "photos" or "mspaint" or "notepad" or "snippingtool" && kind is "Microsoft.UI.Content.PopupWindowSiteBridge" or "Xaml_WindowedPopupClass"))return false;
        }
        return PopupOf(h,top);
    }

    // Some WinForms tab strips list their tabs only when read from the end.
    static IEnumerable<AutomationElement> Children(TreeWalker walker,AutomationElement parent,bool strip,CacheRequest cache){
        bool tabs=false;
        for(var a=walker.GetFirstChild(parent,cache);a!=null;a=walker.GetNextSibling(a,cache)){
            tabs|=a.Cached.ControlType==ControlType.TabItem;
            yield return a;
        }
        if(!strip || tabs)yield break;
        var back=new List<AutomationElement>();
        for(var a=walker.GetLastChild(parent,cache);a!=null && back.Count<100 && a.Cached.ControlType==ControlType.TabItem;a=walker.GetPreviousSibling(a,cache))back.Insert(0,a);
        foreach(var a in back)yield return a;
    }
}
