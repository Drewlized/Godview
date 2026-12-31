using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

/// <summary>What came of a walk through menus. Ask holds the entry that needs a yes first; nothing was chosen then.</summary>
internal sealed record MenuAnswer(string Text,string Ask="",MenuThing? Thing=null);

/// <summary>
/// Goes from menu to menu and chooses one entry, in one go, so a menu that closes when the focus moves has no time to close.
/// It reads each menu after it opened and only takes an entry with the name the person said.
/// </summary>
public static partial class Desktop
{
    [DllImport("user32.dll",EntryPoint="GetMenuInfo")] static extern bool MenuFacts(nint menu,ref MenuData data);
    [StructLayout(LayoutKind.Sequential)] struct MenuData{public int Size,Mask,Style,Height;public nint Back;public int Help;public nint Extra;}

    /// <summary>Null when this window shows no such menu, so another route can try. Nothing was pressed then.</summary>
    internal static MenuAnswer? ChooseFromMenu(nint h,MenuRequest ask,string agreed,CancellationToken ct,Action guard,MenuThing? was=null)
    {
        if(agreed!="" && was?.Touched?.Invoke()==true)return new("You clicked or typed something since I asked, so I chose nothing. Please say it again.");
        // The clicks from here on are GODVIEW's own. While it works, the person's mouse is heard in another way.
        var answer=WalkMenu(h,ask,agreed,ct,guard,was==null?null:was with{Touched=null});
        // From here on, after GODVIEW's own keys and clicks. A yes counts only while nothing else could have been selected.
        return answer is {Ask:not "",Thing:{} thing}?answer with{Thing=thing with{Touched=new SinceAsked() is var since?()=>since.Touched:null}}:answer;
    }
    static MenuAnswer? WalkMenu(nint h,MenuRequest ask,string agreed,CancellationToken ct,Action guard,MenuThing? was)
    {
        uint pid=Check(h);
        if(IsIconic(h))return null;
        ask=ask with{App=ProcessName(pid)};
        if(ask.Point==null && ask.Near=="" && ClosedMenu(h,pid,ask,agreed,ct,guard,was) is {} quick)return quick;
        if(ask.Point==null && ask.Near=="" && !Browser(h) && !PageApp(h) && OlderMenu(h,pid,ask,agreed,ct,guard,was) is {} older)return older;
        // In own words a menu is only opened when it is known where such a command lives.
        if(ask.OwnWords && ask.Anywhere)return null;
        using var walk=new MenuTrip(h,pid,ask,agreed,ct,guard,was);
        if(ask.OwnWords && !walk.HasRoot())return null;
        var answer=walk.Run();
        // LibreOffice keeps back some entries, such as the ones with a dot, but tells them to the older reader once the menu was open.
        if(walk.Missed && ask.Point==null && !walk.OnPage && OlderMenu(h,pid,ask,agreed,ct,guard,was) is {} late)return late;
        // A refusal quotes the words that were looked for. In own words that was only an attempt.
        return ask.OwnWords && (walk.Missed || answer?.Text.Contains(MenuRequest.Own)==true)?null:answer;
    }
    /// <summary>Whether this window shows the first menu of the request. A quick look for a sentence that could also be two requests.</summary>
    internal static bool ShowsMenu(nint h,MenuRequest ask,CancellationToken ct)
    {
        try{
            uint pid=Check(h);
            if(ask.Point!=null || ask.Anywhere)return true;
            using var walk=new MenuTrip(h,pid,ask,"",ct,()=>{});
            // "Find a pizza from the lunch menu" speaks of a menu too. Without one here, the other ways have their turn.
            return walk.HasRoot(ask.Sure && !ask.Tab);
        }catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or ArgumentException or COMException && e is not InputTakeoverException){return false;}
    }
    /// <summary>Whether this window belongs to the program that the person named.</summary>
    internal static bool MenuIsIn(nint h,string program)
    {
        static string Tight(string s)=>s.Replace(" ","").ToLowerInvariant();
        string said=Tight(program) is "vscode"?"visualstudiocode":Tight(program),runs=Tight(RunsAs(h)),shown=Tight(EntryOwner(h));
        // Notepad isn't Notepad++.
        return said is "notepad" or "notepad++"?runs==said:shown.Contains(said,StringComparison.Ordinal) || runs.Contains(said,StringComparison.Ordinal);
    }
    internal static bool HarmlessMenuName(string label)=>HarmlessName(MenuRequest.Label(label)) && !MenuWayAsks([label]);
    /// <summary>It deletes, sends or lasts, or it was said in own words that don't quite fit. This one is always asked about.</summary>
    static bool MenuLasts(string label,MenuRequest? ask=null)=>
        ask?.OwnWords==true && EntryWords.Asks(ask.Steps[^1][1..],label) ||
        !MenuEffect.WindowFirst(label,ask?.Point==null?ask?.Steps[0]??"":"") && (LastingEffect(MenuRequest.Label(label)) || LastingEffect(label) || UnclearCommand("MenuItem",label)) || MenuCheck.Lasting(label);
    /// <summary>Whether an entry is asked about: when it lasts, when the model only guessed it, and when it could change something. What opens or shows goes at once.</summary>
    static bool MenuNeedsYes(string label,string agreed,MenuRequest? ask=null,string menu="")=>agreed!=label &&
        (MenuLasts(label,ask) || agreed!=MenuRequest.Way && ask!=null && (ask.Guessed || MenuAbove(label,ask,menu)!="" || !NamedAtOnce.Covers(label,ask) && MenuEffect.Changes(label,ask.Steps[..^1].Append(menu),ask.App)));
    /// <summary>The menu above this entry that does something to what is chosen in it: "History" under "Clear" is gone, "Downloads" under "Send to" gets a file. "" when there is none.</summary>
    static string MenuAbove(string label,MenuRequest ask,string menu="")
    {
        // Only what stands above it: on the way there the menu itself is still ahead. Alone, the first step is the entry.
        var above=ask.Steps[..^1].TakeWhile(s=>MenuRequest.Fits(s,label)<2);
        if(menu!="" && (ask.Steps.Length>1 || menu!=ask.Steps[0]) && MenuRequest.Fits(menu,label)<2)above=above.Append(menu);
        return above.Select(m=>m.TrimStart(MenuRequest.Own)).FirstOrDefault(m=>!m.StartsWith('@') && MenuActs(m))??"";
    }
    /// <summary>Whether the first menu could be a button that does something at once, such as "Merge" or "Order". It is only pressed when it says itself that it opens. The place of a real menu bar always opens.</summary>
    internal static bool MenuActsAtOnce(string kind,string name,bool page)
    {
        if(kind is "TabItem" or "ComboBox")return false;
        if(kind is not "Hyperlink" && (kind!="MenuItem" || page) && UnclearCommand("Button",name))return true;
        // A link with these names leads to a page. On a button "Order" and "Payment" can already be the order.
        string calm="account|profile|user|settings|security|privacy|billing|payments|orders|share"+(kind is "Button" or "SplitButton" || kind=="MenuItem" && page?"":"|payment|order");
        return LastingEffect(name) && !Regex.IsMatch(name,$"(?i)^(?:my )?(?:{calm})$");
    }
    static bool MenuActs(string menu)
    {
        string name=MenuRequest.Label(menu);
        if(name=="" || MenuEffect.OnlyShows(name))return false;
        // "New" and "Insert" keep the rule of their own entries. What they make goes away with one Undo or is asked about there.
        return LastingEffect(menu) || LastingEffect(name) || MenuEffect.Lasting(name) || menuDoes.IsMatch(name) || !Regex.IsMatch(name,"^(?:insert|new|create)$") && menuMoves.IsMatch(name);
    }
    /// <summary>The question before such an entry, or the reason why its yes no longer counts. Null when it can be chosen.</summary>
    static MenuAnswer? MenuHold(string entry,string shown,string agreed,MenuThing thing,MenuThing? was,string where="",string menu="",string title="",MenuRequest? ask=null,string next="")
    {
        bool lasts=MenuLasts(entry,ask);
        if(MenuCheck.Sound(entry,menu) && ask?.Guessed!=true && !(ask?.OwnWords==true && lasts))return null;
        // In a menu of the window itself. In the menu of a row or a file, "Share" is about that one.
        if(menu!="" && (MenuCheck.Whole(entry,thing.Name) || !lasts))thing=new("",MenuCheck.Window+menu+" "+title);
        // On the way to the entry that was said. One question is for both.
        if(!lasts && next!="" && MenuNeedsYes(entry,agreed,ask,menu))return new($"Choose “{shown}”, then “{next}”?",MenuRequest.Way,thing);
        if(MenuNeedsYes(entry,agreed,ask,menu))return new(MenuCheck.Question(shown,thing,where,lasts),entry,thing);
        return MenuNeedsYes(entry,"",ask,menu) && !MenuCheck.Same(was,thing)?new("That isn’t the same item as when I asked, so I chose nothing."):null;
    }
    static string MenuMark(AutomationElement a)
    {
        try{
            var c=a.Current;
            return (a.GetRuntimeId() is {Length:>0} id?string.Join(".",id):$"{c.ControlType.Id} {c.BoundingRectangle}")+" "+c.Name;
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return Guid.NewGuid().ToString();} // Never the same as anything.
    }
    /// <summary>The item itself, and when it is one of several selected ones, all of them.</summary>
    static MenuThing MenuSelected(AutomationElement item,Point? at=null)
    {
        string name="";
        try{
            name=Clean(item.Current.Name??"",60);
            AutomationElement[]? all=null;
            if(item.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var one)){
                if(((SelectionItemPattern)one).Current.IsSelected && ((SelectionItemPattern)one).Current.SelectionContainer is {} box && box.TryGetCurrentPattern(SelectionPattern.Pattern,out var held))all=((SelectionPattern)held).Current.GetSelection();
            }
            else if(item.TryGetCurrentPattern(SelectionPattern.Pattern,out var list))all=((SelectionPattern)list).Current.GetSelection();
            if(all is {Length:>0})return new(name=all.Length==1?Clean(all[0].Current.Name??"",60):name!="" && all.Any(a=>Automation.Compare(a,item))?name:Clean(all[0].Current.Name??"",60),
                string.Join("|",all.Take(300).Select(MenuMark).Order(StringComparer.Ordinal)),at,all.Length);
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
        return new(name,MenuMark(item),at);
    }
    /// <summary>What a command such as Edit, Delete works on: the selected items or words, or else what has the cursor.</summary>
    static MenuThing MenuLook(nint h,CancellationToken ct)
    {
        AutomationElement? at=null;
        for(int i=0;i<10;i++){
            try{if(AutomationElement.FocusedElement is {} f && InWindow(h,f)){at=f;break;}}catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
            if(ct.WaitHandle.WaitOne(50))ct.ThrowIfCancellationRequested();
        }
        if(at==null)return new("","nothing");
        try{
            if(at.Current.IsPassword)return new("","password");
            // The cursor is in a list, or in a part of one of its rows.
            var up=at;
            for(int i=0;i<4 && up!=null && InWindow(h,up);i++,up=TreeWalker.ControlViewWalker.GetParent(up))
                if(up.TryGetCurrentPattern(SelectionItemPattern.Pattern,out _) || up.TryGetCurrentPattern(SelectionPattern.Pattern,out _))return MenuSelected(up);
            if(at.TryGetCurrentPattern(TextPattern.Pattern,out var text)){
                string words=string.Join(" ",((TextPattern)text).GetSelection().Select(r=>r.GetText(2000)));
                return new(words.Trim()==""?"":Clean(words,40),MenuMark(at).Split(' ')[0]+" "+words);
            }
        }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
        return new("",MenuMark(at));
    }
    [DllImport("oleacc.dll",EntryPoint="AccessibleObjectFromPoint")] static extern int OlderAt(Point at,[MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible? found,[MarshalAs(UnmanagedType.Struct)] out object self);
    /// <summary>The tick of an entry as Windows' older reader tells it. Null when it doesn't answer for this very entry.</summary>
    static bool? OlderTick(Point at,string name)
    {
        var look=Task.Run<bool?>(()=>{
            try{
                if(OlderAt(at,out var on,out object self)!=0 || on==null)return null;
                var part=new OlderPart(on,self);
                return MenuRequest.Label(part.Name)==MenuRequest.Label(name) && part.Role is 12 or 44 or 45?(part.State&0x10)!=0:null;
            }catch(Exception e)when(e is COMException or InvalidCastException or ArgumentException){return null;}
        });
        return look.Wait(500)?look.Result:null;
    }

    // The menu of an ordinary Windows program can be read and used without opening it.
    static MenuAnswer? ClosedMenu(nint h,uint pid,MenuRequest ask,string agreed,CancellationToken ct,Action guard,MenuThing? was)
    {
        nint bar=MenuOf(h);
        if(bar==0 || ask.Steps[0].StartsWith('@'))return null;
        var facts=new MenuData{Size=Marshal.SizeOf<MenuData>(),Mask=0x10};
        // Such a program wants to know the place instead of the number, so its menu is opened the usual way.
        if(MenuFacts(bar,ref facts) && (facts.Style&0x08000000)!=0)return null;
        string Text(nint menu,int i){var b=new StringBuilder(260);return MenuText(menu,(uint)i,b,b.Capacity,0x400)>0?b.ToString():"";}
        void Wake(nint menu,int place)=>ButtonMessage(h,0x117,menu,place,2,400,out _);
        ButtonMessage(h,0x116,bar,0,2,400,out _);
        var found=new List<(nint Menu,int Place,uint Id,string Text,string Root)>();int read=0;
        void All(nint menu,string said,string root,int depth){
            for(int i=0,n=MenuCount(menu);i<n && read++<1500;i++){
                nint sub=SubMenu(menu,i);
                if(sub!=0){if(depth<4){Wake(sub,i);All(sub,said,root==""?Text(menu,i):root,depth+1);}}
                else if(MenuRequest.Fits(said,Text(menu,i))>=2)found.Add((menu,i,MenuId(menu,i),Text(menu,i),root));
            }
        }
        nint at=bar;string top="";
        if(!ask.Anywhere){
            for(int step=0;step<ask.Steps.Length-1;step++){
                var names=Enumerable.Range(0,MenuCount(at)).Select(i=>Text(at,i)).ToArray();
                int place=MenuRequest.Choose(ask.Steps[step],names,step>0);
                if(place<0 || SubMenu(at,place) is var next && next==0)return null;
                if(step==0)top=MenuRequest.Label(names[place]);
                Wake(next,place);at=next;
            }
            var last=Enumerable.Range(0,MenuCount(at)).Select(i=>Text(at,i)).ToArray();
            int leaf=MenuRequest.Choose(ask.Steps[^1],last);
            if(leaf>=0){
                // It only opens another menu, which has to be seen to be of use.
                if(SubMenu(at,leaf)!=0)return null;
                found.Add((at,leaf,MenuId(at,leaf),last[leaf],top));
            }
            else if(leaf==-1)All(at,ask.Steps[^1],top,1);
            else return null;
        }
        else All(bar,ask.Steps[0],"",0);
        if(found.Count!=1 || found[0].Id is 0 or uint.MaxValue or >0xFFFF)return null;
        var (menu,at2,id,label,root2)=found[0];
        string shown="“"+Clean(label.Split('\t')[0].Replace("&",""),60).TrimEnd('.','…')+"”";root2=MenuRequest.Label(root2);
        uint state=MenuState(menu,(uint)at2,0x400);
        if(state==uint.MaxValue || MenuId(menu,at2)!=id)return null;
        string app=AppLabel(ProcessName(pid),Name(h),pid);
        if((state&3)!=0)return new($"{shown} is turned off in {app} right now.");
        if(ask.On is bool on && (state&8)!=0==on)return new($"{shown} is already {(on?"on":"off")}.");
        string plain=label.Split('\t')[0];
        Focus(h);guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(MenuNeedsYes(plain,"",ask,root2) && MenuHold(plain,shown.Trim('“','”'),agreed,MenuLook(h,ct),was,ask.Guessed?$" in the {MenuTitle(root2)} menu":$" in {app}",root2==""?ask.Steps[0]:root2,Name(h),ask) is {} held)return held;
        if(Check(h)!=pid || MenuId(menu,at2)!=id || Text(menu,at2)!=label)throw Error("That menu changed. I chose nothing.");
        if(!PostCommand(h,0x111,(nint)id,0))throw Error("Windows blocked that menu entry.");
        return new(ask.On is bool now?$"{shown} is {(now?"on":"off")} now.":$"Chose {shown}{(root2==""?"":$" in the {MenuTitle(root2)} menu")}."+MenuTrip.After(h,pid,ct,Regex.IsMatch(plain,@"(?:\u2026|\.{2,})\s*$")));
    }
    static string MenuTitle(string root)=>root.Length>0?char.ToUpperInvariant(root[0])+root[1..]:root;

    internal static Action<string>? MenuTrace{set=>MenuTrip.Trace=value;}
    sealed partial class MenuTrip:IDisposable
    {
        sealed record Part(AutomationElement Element,string Kind,string Name,System.Windows.Rect Rect,bool Enabled,string Id,nint Window);
        readonly nint h;readonly uint pid;readonly MenuRequest ask;readonly string agreed;readonly CancellationToken ct;readonly Action guard;readonly MenuThing? was;
        MenuThing thing=new("","nothing"); // What the entry would act on.
        readonly HashSet<nint> before;readonly bool page;
        readonly WindowsMouse wire;readonly IDisposable turn;IDisposable? ear;
        Point home;Point? hand;
        HashSet<nint> older=new();
        HashSet<string> known=new();Part[] first=[];
        Part[]? came; // What the last menu showed, so a slow program isn't asked twice.
        Part? root;bool opened,missing;
        internal bool Missed{get;private set;}
        internal bool OnPage=>page;
        readonly HashSet<string> tried=new();

        internal MenuTrip(nint h,uint pid,MenuRequest ask,string agreed,CancellationToken ct,Action guard,MenuThing? was=null)
        {
            this.was=was;this.h=h;this.pid=pid;this.ask=ask;this.agreed=agreed;this.ct=ct;this.guard=guard;
            page=Browser(h) || PageApp(h);
            before=WindowsOfProcess(pid).ToHashSet();
            wire=new(null);turn=OneMouse.Take();
        }
        // Also hears the person's own mouse, so a menu never fights with their hand.
        void Listen(){
            if(ear!=null)return;
            home=wire.Where()??throw new InputTakeoverException("I couldn’t check for a takeover. I stopped.");
            ear=wire.Listen(home);
        }
        void Ready(){
            ct.ThrowIfCancellationRequested();guard();
            if(wire.Taken()!=null || hand is {} at && !MouseGesture.Near(wire.Where(),at))throw new InputTakeoverException("You moved the mouse, so I stopped.",StopReason.YourInput);
            if(wire.Others(null))throw new InputTakeoverException("You pressed a key or button, so I stopped.",StopReason.HeldKey);
            nint front=GetForegroundWindow();
            // A menu can be the window in front while it is open.
            if(!Ours(front)){
                // The front is empty for a moment while one menu closes and the next opens.
                for(int i=0;i<8 && !Ours(front=GetForegroundWindow());i++)if(ct.WaitHandle.WaitOne(30))ct.ThrowIfCancellationRequested();
            }
            if(!Ours(front)){Trace?.Invoke($"menu front {AutomationClass(front)} · {(GetWindowThreadProcessId(front,out uint who)!=0 && who==pid?"same program":"another program")}");throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);}
        }
        // Everything this program put on the screen since the start.
        nint[] Popups()=>WindowsOfProcess(pid).Where(w=>w!=h && (!before.Contains(w) || MenuOf(h,w))).ToArray();
        bool Ours(nint w)=>w==h || w!=0 && GetWindowThreadProcessId(w,out uint owner)!=0 && owner==pid && (Popups().Contains(w) || MenuOf(h,w) || Regex.IsMatch(AutomationClass(w),"^#32768$|PopupWindowSiteBridge|Xaml_WindowedPopup|DropDown"));
        internal static Action<string>? Trace; // Only a test listens.

        static readonly ControlType[] pressable=[ControlType.MenuItem,ControlType.Button,ControlType.SplitButton,ControlType.TabItem,ControlType.ListItem,ControlType.CheckBox,ControlType.RadioButton,ControlType.ComboBox,ControlType.Hyperlink];
        static readonly ControlType[] words=[ControlType.Text,ControlType.Group,ControlType.Custom];
        static readonly ControlType[] things=[ControlType.TreeItem,ControlType.DataItem,ControlType.Image,ControlType.Document,ControlType.Edit,ControlType.Pane,ControlType.List,ControlType.DataGrid,ControlType.Tree];
        Part[] Read(nint window,IEnumerable<ControlType> kinds)
        {
            var cache=new CacheRequest();
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsEnabledProperty,AutomationElement.RuntimeIdProperty,AutomationElement.IsPasswordProperty})cache.Add(p);
            var list=new List<Part>();var frame=window==h?Rectangle.Empty:Area(window);
            try{
                var condition=new AndCondition(new OrCondition(kinds.Select(k=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,k)).ToArray()),
                    window==h?new PropertyCondition(AutomationElement.IsOffscreenProperty,false):Condition.TrueCondition);
                using(cache.Activate())
                    foreach(AutomationElement a in AutomationElement.FromHandle(window).FindAll(TreeScope.Subtree,condition)){
                        var c=a.Cached;
                        if(c.BoundingRectangle.IsEmpty || c.BoundingRectangle.Width<2 || c.IsPassword)continue;
                        // LibreOffice answers for a menu with everything in the whole program.
                        if(window!=h && frame.Width>0 && !frame.Contains((int)(c.BoundingRectangle.Left+c.BoundingRectangle.Width/2),(int)(c.BoundingRectangle.Top+c.BoundingRectangle.Height/2)))continue;
                        string id=a.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty) is int[] ids?string.Join(".",ids):"";
                        // Older programs give no number, so the place and name have to do.
                        if(id=="")id=$"{window} {c.ControlType.Id} {c.Name} {c.BoundingRectangle}";
                        list.Add(new(a,KindOf(c.ControlType),Clean(c.Name??"",200),c.BoundingRectangle,c.IsEnabled,id,window));
                    }
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or ArgumentException or COMException){}
            return list.ToArray();
        }
        IEnumerable<ControlType> Kinds=>page?pressable.Concat(words):pressable;

        internal bool HasRoot(bool patient=false){
            for(int i=0;;i++){
                first=Read(h,Kinds);
                // Two of them are a reason to ask, and that is this way's answer.
                if(Root(out string problem)!=null || problem!="" && patient)return true;
                // A page builds its names a moment after the first look.
                if(!patient || !page || i==5)break;
                if(ct.WaitHandle.WaitOne(250))ct.ThrowIfCancellationRequested();
            }
            return Groups().Length>2 || DrawnBar()!=null || patient && !page && (Desktop.MenuOf(h)!=0 || first.Any(p=>p.Kind=="TabItem") && Ribbon(first.Where(p=>p.Kind=="TabItem")));
        }

        // The button or name that opens the first menu.
        Part? Root(out string problem)
        {
            problem="";
            string said=ask.Steps[0];
            if(said==MenuRequest.Main){
                var main=first.Where(p=>p.Kind is "Button" or "MenuItem" or "SplitButton" && Regex.IsMatch(p.Name,@"(?i)^(?:chrome|firefox|brave|microsoft edge|settings and more\b.*|customi[sz]e and control .*|(?:open )?application menu|(?:open )?(?:main |app )?menu|menu|vivaldi|opera)$")).ToArray();
                return main.Length==0?null:main.OrderBy(p=>p.Rect.Top).First();
            }
            if(said==MenuRequest.More){
                var dots=first.Where(p=>p.Kind is "Button" or "MenuItem" or "SplitButton" or "Custom" or "Group" && Regex.IsMatch(p.Name,
                    @"(?i)^(?:[⋮⋯…]|\.{3}|more|(?:show |see |open )?more(?: options| actions| items)?|(?:open |show )?(?:options|actions|action menu|menu)|overflow(?: menu)?|kebab(?: menu)?|settings and more|(?:more|open|show)? ?(?:options|actions|menu) (?:for|of) .+|.+ (?:options|actions|menu))$")).ToArray();
                if(ask.Near!=""){
                    // Its own name says it, or it stands in the row of that name.
                    var owned=dots.Where(p=>MenuCheck.Owner(p.Name)!="").ToArray();
                    var named=MenuCheck.Named(ask.Near,owned.Select(p=>MenuCheck.Owner(p.Name)).ToArray(),out bool longer).Select(i=>owned[i]).ToArray();
                    Part Of(Part button,string name){thing=new(Clean(name,60),button.Id+" "+name);return button;}
                    string several=$"I see more than one “{ask.Near}” here. Say its whole name.";
                    // The same button can be told twice, one part inside the other.
                    if(!longer && named.Length>0){
                        var one=named.OrderBy(p=>p.Rect.Width*p.Rect.Height).First();
                        if(named.All(p=>p.Rect.Contains(one.Rect)))return Of(one,MenuCheck.Owner(one.Name));
                        problem=several;return null;
                    }
                    var seen=Read(h,pressable.Concat(words).Concat(things)).Where(p=>p.Name!="" && !dots.Contains(p)).ToArray();
                    var spots=MenuCheck.Named(ask.Near,seen.Select(p=>p.Name).ToArray(),out bool begins).Select(i=>seen[i]).OrderBy(p=>p.Rect.Width*p.Rect.Height).ToArray();
                    if(begins && named.Length>0){
                        if(named.Length>1){problem=several;return null;}
                        return Of(named[0],MenuCheck.Owner(named[0].Name));
                    }
                    dots=dots.Except(owned).ToArray();
                    if(spots.Length==0){problem=$"I can’t see “{ask.Near}” here.";return null;}
                    if(begins && spots.Select(p=>MenuRequest.Label(p.Name)).Distinct().Count()>1){problem=several;return null;}
                    // A picture and a title of the same name lead to the same button. Two rows of that name don't.
                    var buttons=spots.Select(s=>Closest(s.Rect,out string no) is {} b?(Button:b,No:""):(Button:(Part?)null,No:no)).ToArray();
                    if(buttons.Any(b=>b.Button==null)){problem=buttons.First(b=>b.Button==null).No;return null;}
                    if(buttons.Select(b=>b.Button!.Id).Distinct().Count()>1){problem=several;return null;}
                    return Of(buttons[0].Button!,spots[0].Name);
                    Part? Closest(System.Windows.Rect spot,out string no){
                    no="";
                    double Away(Part p){
                        double y=p.Rect.Top+p.Rect.Height/2,x=p.Rect.Left+p.Rect.Width/2;
                        double dy=y<spot.Top?spot.Top-y:y>spot.Bottom?y-spot.Bottom:0,dx=x<spot.Left?spot.Left-x:x>spot.Right?x-spot.Right:0;
                        return dy*6+dx;
                    }
                    var near=dots.OrderBy(Away).ToArray();
                    if(near.Length==0){no=$"I can’t see a menu button for “{ask.Near}”.";return null;}
                    // Two that are about as close can't be told apart.
                    if(near.Length>1 && Away(near[1])<Away(near[0])*1.3+4){no=$"I can’t tell which menu button belongs to “{ask.Near}”.";return null;}
                    return near[0];
                    }
                }
                if(dots.Length>1){
                    var plain=dots.Where(p=>Regex.IsMatch(p.Name,@"(?i)^(?:[⋮⋯…]|\.{3}|(?:show |see )?more(?: options)?|menu|settings and more)$")).ToArray();
                    if(plain.Length==1)return plain[0];
                    problem="I see more than one menu button. Say what it belongs to, like “the three dots next to” and the name.";return null;
                }
                return dots.FirstOrDefault();
            }
            int Rank(Part p)=>ask.Tab && p.Kind=="TabItem"?0:p.Kind=="MenuItem"?1:p.Kind=="ComboBox" || Opens(p)!=null?2:p.Kind=="TabItem"?3:p.Kind is "Button" or "SplitButton"?4:5;
            for(int need=3;need>=2;need--){
                var hits=first.Where(p=>!tried.Contains(p.Id) && Math.Max(MenuRequest.Fits(said,p.Name),MenuRequest.Fits(said,Regex.Replace(p.Name,@"(?i) (?:tab|menu|options|button)$","")))>=need).ToArray();
                // Without the word menu it has to be something that opens one.
                if(!ask.Sure)hits=hits.Where(p=>p.Kind is "MenuItem" or "Button" or "SplitButton" or "ComboBox" && Opens(p)!=null || p.Kind=="MenuItem" && Parent(p.Element)=="MenuBar").ToArray();
                if(hits.Length==0)continue;
                var best=hits.GroupBy(Rank).OrderBy(g=>g.Key).First().ToArray();
                if(best.Length>1){
                    // The same name around and inside one button.
                    best=best.OrderBy(p=>p.Rect.Width*p.Rect.Height).ToArray();
                    if(best.Skip(1).Any(p=>!p.Rect.Contains(best[0].Rect))){
                        // The menu bar is above everything else that is called the same.
                        var bar=best.Where(p=>p.Kind=="MenuItem" && Parent(p.Element) is "MenuBar" or "ToolBar").ToArray();
                        // The two halves of one button: the one with the arrow opens the menu.
                        if(bar.Length==0 && best.Length==2 && Rectangles(best[0].Rect,best[1].Rect))
                            return best.OrderBy(p=>p.Rect.Top+p.Rect.Left).Last();
                        if(bar.Length!=1){problem=$"I see more than one “{said}” here.";return null;}
                        return bar[0];
                    }
                }
                return best[0];
            }
            return null;
        }
        static bool Rectangles(System.Windows.Rect a,System.Windows.Rect b){a.Inflate(3,3);return a.IntersectsWith(b);}
        static string Parent(AutomationElement a){try{return TreeWalker.ControlViewWalker.GetParent(a) is {} p?KindOf(p.Current.ControlType):"";}catch(Exception e)when(e is ElementNotAvailableException or COMException){return "";}}
        static ExpandCollapsePattern? Opens(Part p)
        {
            try{return p.Element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var x) && ((ExpandCollapsePattern)x).Current.ExpandCollapseState!=ExpandCollapseState.LeafNode?(ExpandCollapsePattern)x:null;}
            catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
        }

        internal MenuAnswer? Run()
        {
            Focus(h);Listen();
            // A menu that is still open would hide the button of this one.
            for(int i=0;i<4 && WindowsOfProcess(pid).Any(w=>MenuOf(h,w));i++)Escape();
            LeaveBar();
            // Before a menu takes the focus away from it.
            if(ask.Point==null)thing=page?new("",MenuLook(h,ct).Mark):MenuLook(h,ct);
            try{return Go();}
            catch(Exception e)when(e is OperationCanceledException){CloseQuietly();throw;}
            catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException && e is not InputTakeoverException){Trace?.Invoke("menu error "+e.Message);Close();throw;}
        }
        MenuAnswer? Go()
        {
            if(ask.Anywhere)return Search();
            first=Read(h,Kinds);
            known=first.Select(p=>p.Id).ToHashSet();
            if(ask.Point!=null){
                if(!RightClick(out string why)){return new(why);}
            }else{
                root=Root(out string problem);
                // A page builds its names a moment after the first look.
                for(int i=0;root==null && page && ask.Sure && i<5;i++){
                    if(ct.WaitHandle.WaitOne(250))ct.ThrowIfCancellationRequested();
                    first=Read(h,Kinds);root=Root(out problem);
                }
                if(root==null && !page && ask.Sure && !ask.Tab)root=InRibbon();
                known=first.Select(p=>p.Id).ToHashSet();
                if(root==null && problem=="")root=InGroup();
                if(root==null && problem=="" && DrawnBar() is {} bar)return DrawnRoot(bar);
                if(root==null)return problem!="" && ask.Sure?new(problem):null;
                MenuAnswer? answer=null;
                for(int i=0;root!=null && i<3;i++){
                    if(!root.Enabled)return answer??new($"“{Shown(root)}” is turned off right now.");
                    if(MenuActsAtOnce(root.Kind,root.Name,page) && Opens(root)==null)return answer;
                    missing=false;
                    Open(root,ask.Steps[1]);
                    var now=Follow(1);
                    if(!missing)return now;
                    // These words can also be two requests, so another way may try.
                    if(!ask.Sure)return null;
                    answer??=now;
                    // The browser and the page can both have a button with that name.
                    if(!page)return answer;
                    tried.Add(root.Id);first=Read(h,Kinds);known=first.Select(p=>p.Id).ToHashSet();
                    root=Root(out _);
                }
                return answer;
            }
            return Follow(0);
        }
        // In a narrow window Paint folds a whole group, such as Image with Rotate in it, into one button of the same name.
        Part[] Groups()=>page || ask.Tab || ask.Steps[0].StartsWith('@') || ask.Steps.Length<2?[]:first.Where(p=>p.Kind=="Button" && p.Enabled && p.Name!="" && ParentName(p.Element)==p.Name && Parent(p.Element)=="Group").Take(8).ToArray();
        Part? InGroup()
        {
            foreach(var group in Groups()){
                Open(group,ask.Steps[0]);
                var fresh=came??Fresh();came=null;
                Trace?.Invoke($"menu group {group.Name}: {string.Join(", ",fresh.Take(30).Select(p=>p.Kind+" "+p.Name))}");
                bool several=false;
                if(fresh.Length>0 && Pick(ask.Steps[0],fresh,false,ref several) is {Enabled:true} hit && MenuRequest.Fits(ask.Steps[0],hit.Name)==3 && !MenuNeedsYes(hit.Name,"")){
                    known=known.Concat(fresh.Select(p=>p.Id)).ToHashSet();return hit;
                }
                Close();
            }
            return null;
        }
        // The button is on another tab of the ribbon. The tab that was open comes back when it isn't.
        Part? InRibbon()
        {
            var tabs=first.Where(p=>p.Kind=="TabItem").ToArray();
            if(tabs.Length<2)return null;
            if(!Ribbon(tabs))return null;
            var was=tabs.FirstOrDefault(p=>IsOn(p.Element,"RadioButton")==true || IsOn(p.Element,"TabItem")==true);
            Trace?.Invoke($"menu tabs {tabs.Length} · open: {was?.Name}");
            if(was==null)return null;
            foreach(var tab in tabs.Where(p=>p!=was).Append(was)){
                Ready();
                if(!tab.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s) || !Calm(((SelectionItemPattern)s).Select))continue;
                if(ct.WaitHandle.WaitOne(250))ct.ThrowIfCancellationRequested();
                first=Read(h,Kinds);
                Trace?.Invoke($"menu tab {tab.Name}: "+string.Join(", ",first.Where(p=>MenuRequest.Fits(ask.Steps[0],p.Name)>0).Select(p=>$"{p.Kind} {p.Name} {p.Rect} {Opens(p)!=null}")));
                if(tab!=was && Root(out _) is {} found)return found;
            }
            return null;
        }
        // Tabs that hold documents stay as they are. Paint and Office call the part with the buttons "Ribbon".
        bool Ribbon(IEnumerable<Part> tabs){
            if(tabs.Any(p=>Regex.IsMatch(ParentName(p.Element),"(?i)ribbon")))return true;
            try{return AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Ribbon"))!=null;}
            catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return false;}
        }
        static string ParentName(AutomationElement a){try{return TreeWalker.ControlViewWalker.GetParent(a)?.Current.Name??"";}catch(Exception e)when(e is ElementNotAvailableException or COMException){return "";}}
        MenuAnswer Follow(int step)
        {
            string inside=ask.Point!=null?"menu":$"{Title()} menu";int again=0;
            for(;;step++){
                string said=ask.Steps[step];bool last=step==ask.Steps.Length-1;
                var part=Find(said,last,out var seen,out bool several);
                Trace?.Invoke($"menu step {step} “{said}”: {(part==null?"-":part.Kind+" “"+part.Name+"”")} · windows {string.Join(",",Popups().Select(w=>AutomationClass(w)))} · {string.Join(", ",seen.Take(60).Select(p=>p.Kind+" "+p.Name))}");
                // Windows 11 keeps most entries of the right-click menu behind one more.
                if(part==null && ask.Point!=null && !several && seen.FirstOrDefault(p=>MenuRequest.Label(p.Name)=="show more options") is {} longer){
                    Open(longer,said);part=Find(said,last,out seen,out several);
                }
                if(part==null && !several && Deeper(said,seen) is {} hidden)part=hidden;
                // A program that is just starting shows an empty menu for a moment and takes it away again.
                if(part==null && seen.Length==0 && step==1 && !page && again==0 && root!=null && ask.Point==null && first.Any(p=>p.Kind=="MenuItem" && p.Name is not ("" or "System"))){
                    again++;Close();
                    if(ct.WaitHandle.WaitOne(400))ct.ThrowIfCancellationRequested();
                    Trace?.Invoke("menu empty, once more");
                    if(Opened() is {} filled)return filled;
                    Open(root,said);step--;continue;
                }
                if(part==null && !several && !page && seen.All(p=>p.Name=="") && Popups().Length>0 && (step<=1 || seen.Length==0))return DrawnFollow(step,older.ToArray());
                if(part==null && !several && step>0 && AutomationClass(h).StartsWith("SALFRAME",StringComparison.Ordinal)){Close();if(Opened() is {} filled)return filled;}
                if(part==null){
                    Close();missing=step<=1;Missed=!several;
                    string has=string.Join(", ",seen.Where(p=>p.Name!="").Select(Shown).Distinct().Take(6));
                    return new(several?$"I see more than one “{said}” in that menu, so I chose nothing.":
                        seen.Length==0?(ask.Point!=null?"I right-clicked, but no menu that I can read came up.":$"I tried to open the {inside}, but couldn’t read it."):
                        $"There’s no “{said}” in the {inside}. It has {has}{(seen.Length>6?" and more":"")}.");
                }
                if(!part.Enabled){Close();return new($"“{Shown(part)}” is turned off right now.");}
                // "Delete, then yes": what lasts and opens no further menu is the end of the way, and is asked about.
                bool cut=!last && MenuNeedsYes(part.Name,"",ask) && Opens(part)==null;
                // "Share, then copy link": a page opens the next menu under the mouse, and then nothing was pressed.
                if(cut){Open(part,ask.Steps[step+1],look:true);if(Next(ask.Steps[step+1]))continue;}
                if(!last && !cut){
                    var seenBefore=known.ToHashSet();
                    try{Open(part,ask.Steps[step+1]);}
                    // File Explorer builds its menu anew while it is open. The same entry is there again a moment later.
                    catch(InvalidOperationException) when(again<3 && Gone(part)){
                        // The menu can close because Windows is getting its list of programs, and that takes a moment.
                        if(Regex.IsMatch(MenuRequest.Label(part.Name),"^open with\\b"))for(int i=0;i<40 && Popups().Length==0;i++){
                            if(AppList() is var list and not 0)return PickApp(list,ask.Steps[step+1]);
                            if(ct.WaitHandle.WaitOne(100))ct.ThrowIfCancellationRequested();
                        }
                        again++;known=seenBefore;came=null;step--;
                        Trace?.Invoke($"menu again “{part.Name}”");
                        if(ct.WaitHandle.WaitOne(250))ct.ThrowIfCancellationRequested();
                        // It closed by itself. Once more from the start.
                        if(Popups().Length==0 && ask.Point!=null && step==-1 && again==1){
                            known=first.Select(p=>p.Id).ToHashSet();older=new();
                            if(!RightClick(out string why))return new(why);
                        }
                        continue;
                    }
                    catch(InputTakeoverException e) when(e.Cause==StopReason.NotInFront && Regex.IsMatch(MenuRequest.Label(part.Name),"^open with\\b") && AppList()!=0){
                        return PickApp(AppList(),ask.Steps[step+1]);
                    }
                    if(AppList() is var picker and not 0 && Regex.IsMatch(MenuRequest.Label(part.Name),"^open with\\b"))return PickApp(picker,ask.Steps[step+1]);
                    continue;
                }
                // "Find" can be inside "Find and edit".
                if(!cut && MenuRequest.Fits(said,part.Name)<2 && Opens(part)!=null){
                    Open(part,said);
                    if(Find(said,true,out _,out _) is {Enabled:true} inner)part=inner;
                }
                if(!cut && Switched(part) is {} left)return left;
                if(MenuHold(part.Name,Shown(part),agreed,thing,was,ask.Guessed?$" in the {Title()} menu":"",ask.Point==null && ask.Near==""?ask.Steps[0]:ask.Whole || ask.Background?ask.Point!:"",Name(h),ask,last?"":ask.Steps[^1]) is {} held){Close();return held;}
                var told=Choose(part,inside);
                if(!cut)return told;
                // After the yes it can still have opened a menu.
                for(int i=0;i<8;i++){
                    came=null;
                    if(Next(ask.Steps[step+1]))break;
                    if(ct.WaitHandle.WaitOne(80))ct.ThrowIfCancellationRequested();
                }
                if(came!=null)continue;
                return told.Text.StartsWith("Chose",StringComparison.Ordinal)?told with{Text=$"Chose “{Shown(part)}” and stopped there. The rest is yours."}:told;
            }
        }
        // The entry of the next step is there now. It is kept for the search that follows.
        bool Next(string said){bool several=false;var all=came??Fresh();if(Pick(said,all,false,ref several)==null)return false;came=all;return true;}
        // LibreOffice tells what is in a menu through Windows' older reader, but only after that menu was open once.
        MenuAnswer? Opened()=>AutomationClass(h).StartsWith("SALFRAME",StringComparison.Ordinal) && ask.Point==null?OlderMenu(h,pid,ask,agreed,ct,guard,was):null;
        static bool Gone(Part p){
            try{return p.Element.Current.BoundingRectangle.IsEmpty;}
            catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return true;}
        }
        // Windows asks in a window of its own which program opens a file, when none is set for that kind.
        static nint AppList(){
            nint front=GetForegroundWindow();
            return front!=0 && GetWindowThreadProcessId(front,out uint who)!=0 && StandardUser(who) && string.Equals(ProcessName(who),"openwith",StringComparison.OrdinalIgnoreCase)?front:0;
        }
        /// <summary>The program that was said, for this once. Which program always opens such files stays the person's choice.</summary>
        MenuAnswer PickApp(nint window,string said)
        {
            // These are its buttons and no programs. "Always" is the person's own choice.
            if(MenuRequest.Label(said) is "always" or "just once" or "close" or "ok" or "cancel")return new("Windows shows its list of programs. Say which one. The list is still open.");
            GetWindowThreadProcessId(window,out uint who);
            // The list and its frame can be two windows.
            Part[] Choices(nint main)=>WindowsOfProcess(who).Prepend(main).Distinct().SelectMany(w=>Read(w,[ControlType.ListItem,ControlType.RadioButton,ControlType.Button])).Concat(AroundFocus()).DistinctBy(p=>p.Id).ToArray();
            // On Windows 11 what is in the list belongs to a part that the window itself doesn't name. The cursor is in it, because the window is in front.
            Part[] AroundFocus(){
                var list=new List<Part>();
                try{
                    var top=AutomationElement.FocusedElement;
                    for(int i=0;i<12 && top!=null && TreeWalker.RawViewWalker.GetParent(top) is {} up && up!=AutomationElement.RootElement;i++)top=up;
                    if(top==null || GetForegroundWindow()!=window)return [];
                    foreach(AutomationElement a in top.FindAll(TreeScope.Descendants,Condition.TrueCondition)){
                        var c=a.Current;
                        if(Trace!=null && c.Name!="")Trace($"menu list part {KindOf(c.ControlType)} “{Clean(c.Name,60)}” {c.ClassName}");
                        if(c.ControlType==ControlType.ListItem || c.ControlType==ControlType.RadioButton || c.ControlType==ControlType.Button)
                            list.Add(new(a,KindOf(c.ControlType),Clean(c.Name??"",200),c.BoundingRectangle,c.IsEnabled,MenuMark(a),window));
                    }
                }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){}
                return list.ToArray();
            }
            void Still(){ct.ThrowIfCancellationRequested();guard();if(GetForegroundWindow()!=window || wire.Others(null))throw new InputTakeoverException(OtherWindow,StopReason.NotInFront);}
            Part[] all=[],hits=[];
            for(int i=0;i<60;i++){
                Still();
                all=Choices(window);
                hits=all.Where(p=>MenuRequest.Fits(said,p.Name)==3).ToArray();
                if(hits.Length>0)break;
                // Windows 11 can keep the names in its list to itself. Then they are read from the screen.
                if(i is 12 or 24 or 40 && !all.Any(p=>p.Kind is "ListItem" or "RadioButton" && p.Name!="") && PickDrawn(window,who,said,Still) is {} drawnApp)return drawnApp;
                if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
            }
            if(all.Length==0 && Trace!=null)foreach(var w in WindowsOfProcess(who))Trace($"menu programs {AutomationClass(w)} {Area(w)}: "+string.Join(", ",Read(w,[ControlType.ListItem,ControlType.Button,ControlType.Text,ControlType.Group,ControlType.Pane,ControlType.List,ControlType.Custom,ControlType.Window]).Take(40).Select(p=>p.Kind+" "+p.Name)));
            Trace?.Invoke("menu programs: "+string.Join(", ",all.Take(40).Select(p=>p.Kind+" "+p.Name)));
            var app=hits.OrderBy(p=>p.Rect.Width*p.Rect.Height).FirstOrDefault();
            if(app==null || hits.Any(p=>!p.Rect.Contains(app.Rect)))return new($"Windows shows its list of programs, but I can’t find “{said}” in it. The list is still open.");
            app=hits.FirstOrDefault(p=>p.Kind is "ListItem" or "RadioButton")??app;
            Still();
            if(!(app.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s) && Calm(((SelectionItemPattern)s).Select)) && !(app.Element.TryGetCurrentPattern(InvokePattern.Pattern,out var v) && Calm(((InvokePattern)v).Invoke)))
                return new($"I see “{app.Name}” in Windows’ list of programs, but it can’t be picked. The list is still open.");
            for(int i=0;i<12;i++){
                if(ct.WaitHandle.WaitOne(100))ct.ThrowIfCancellationRequested();
                if(!IsWindowVisible(window))break;
                Still();
                if(Choices(window).Where(p=>p.Kind=="Button" && p.Enabled && MenuRequest.Label(p.Name)=="just once").ToArray() is not [{} once] || !once.Element.TryGetCurrentPattern(InvokePattern.Pattern,out var go))continue;
                Calm(((InvokePattern)go).Invoke);
                return new($"Opened it with {app.Name}, just this once.");
            }
            return new(IsWindowVisible(window)?$"I picked “{app.Name}” in Windows’ list of programs. The list is still open.":$"Opened it with {app.Name}.");
        }
        bool guessed; // It showed no tick, and that is all that is known.
        // "Turn on" must never turn off. Null when the entry can be chosen.
        MenuAnswer? Switched(Part p)
        {
            if(ask.On is not bool on)return null;
            bool? now=IsOn(p.Element,p.Kind);
            if(now==null && !page){now=OlderTick(Middle(p),p.Name.Split('\t')[0]);guessed=now==false;}
            if(now==on || guessed && !on){Close();return new(guessed?$"“{Shown(p)}” shows no tick, so I left it alone.":$"“{Shown(p)}” is already {(on?"on":"off")}.");}
            if(now==null){Close();return new($"I see “{Shown(p)}”, but it doesn’t say whether it’s on, so I left it alone.");}
            return null;
        }
        string Title()=>root==null?"":ask.Steps[0]==MenuRequest.More?"options":ask.Steps[0]==MenuRequest.Main?"main":MenuTitle(MenuRequest.Label(root.Name));
        static string Shown(Part p)=>Regex.Replace(Clean(p.Name.Split('\t')[0],60),@"(?:\s+(?:(?:Ctrl|Alt|Shift)\s*\+\s*\S.*|F\d{1,2}))$|(?:…|\.{3})$","").Trim();

        // What came up since the menu was opened. Windows of their own first, then new parts of the program's window.
        // LibreOffice gives the entries of the first menu again for the one that it opened.
        static string Spot(Part p)=>$"at {p.Kind} {p.Name} {p.Rect}";
        // The words that come up beside a resting mouse are not a menu.
        static bool Tip(Part[] all)=>all.Length is 1 or 2 && all.All(p=>p.Kind=="Text");
        Part[] Fresh(){
            // A menu inside a menu has a window of its own, and only that one counts.
            var windows=Popups();var newest=windows.Where(w=>!older.Contains(w)).ToArray();
            var own=(newest.Length>0?newest:windows).Select(w=>Read(w,pressable.Concat(words))).Where(all=>!Tip(all)).SelectMany(all=>all).Where(p=>!known.Contains(p.Id) && !known.Contains(Spot(p))).ToArray();
            if(own.Any(p=>p.Name!=""))return own;
            var all=Read(h,Kinds);
            return all.Where(p=>!known.Contains(p.Id) && !known.Contains(Spot(p))).ToArray();
        }
        Part? Find(string said,bool last,out Part[] seen,out bool several)
        {
            seen=[];several=false;
            Part[] was=[];
            for(long end=Environment.TickCount64+2500;;){
                Ready();
                seen=came??Fresh();came=null;
                // A tab shows what was there before too, for example when it was open already.
                var from=seen.Length==0 && root?.Kind=="TabItem"?Read(h,pressable):seen;
                if(Pick(said,from,last,ref several) is {} part)return part;
                // It is there and the same for a while, so the entry isn't in it.
                bool still=seen.Length>0 && seen.Length==was.Length && Environment.TickCount64>end-1500;
                if(still || Environment.TickCount64>end)return null;
                was=seen;
                if(ct.WaitHandle.WaitOne(60))ct.ThrowIfCancellationRequested();
            }
        }
        static Part? Pick(string said,Part[] from,bool last,ref bool several)
        {
            several=false;
            for(int need=3;need>=1;need--){
                var hits=from.Where(p=>MenuRequest.Fits(said,p.Name)==need).ToArray();
                if(hits.Length==0)continue;
                // Words inside an entry have the entry's name.
                var real=hits.Where(p=>p.Kind is not ("Text" or "Group" or "Custom")).ToArray();
                if(real.Length>0)hits=real;
                var menu=hits.Where(p=>p.Kind=="MenuItem").ToArray();
                if(menu.Length>0)hits=menu;
                hits=hits.OrderBy(p=>p.Rect.Width*p.Rect.Height).ToArray();
                if(hits.Skip(1).All(p=>p.Rect.Contains(hits[0].Rect) || p.Rect==hits[0].Rect))return hits[0];
                // Paint has "Zoom in" in its View tab and once more at the slider below. The menu or tab was named, not the slider.
                if(need==3){
                    var near=hits.Where(p=>!BesideSlider(p.Element)).ToArray();
                    if(near.Length==1)return near[0];
                }
                several=true;return null;
            }
            return null;
        }
        static bool BesideSlider(AutomationElement a)
        {
            try{return TreeWalker.ControlViewWalker.GetParent(a)?.Current.ControlType is {} t && (t==ControlType.Slider || t==ControlType.StatusBar || t==ControlType.ScrollBar);}
            catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return false;}
        }
        // One level further: "Zoom in" can be in the menu Zoom of the menu View.
        Part? Deeper(string said,Part[] seen)
        {
            foreach(var p in seen.Where(p=>p.Kind=="MenuItem" && p.Enabled && (page || Opens(p)!=null)).Take(12)){
                var kept=known.ToHashSet();var windows=Popups().Length;
                foreach(var s in seen)known.Add(s.Id);
                try{Open(p,said,900,true);}catch(InvalidOperationException){known=kept;continue;} // Out of reach. The next one may do.
                bool several=false;
                var hit=Pick(said,Fresh(),true,ref several);
                Trace?.Invoke($"menu look in “{p.Name}”: {(hit==null?"-":hit.Name)}");
                if(hit!=null && MenuRequest.Fits(said,hit.Name)>=2)return hit;
                known=kept;
                if(Popups().Length>windows)Escape();
                else try{Opens(p)?.Collapse();}catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){}
            }
            return null;
        }
        /// <param name="look">Only to see what is inside. Then nothing is pressed.</param>
        void Open(Part p,string next,int wait=1300,bool look=false)
        {
            Ready();Listen();
            opened=true;came=null;
            var there=Popups();older=there.ToHashSet();
            // What is open now is not what this opens.
            void Remember(){foreach(var s in Popups().SelectMany(w=>Read(w,pressable.Concat(words)))){known.Add(s.Id);known.Add(Spot(s));}}
            if(p.Window!=h)Remember();
            bool Came(int ms){
                Part[] was=[];
                for(long end=Environment.TickCount64+ms;;){
                    Ready();
                    var fresh=Fresh();bool several=false;
                    if(Pick(next,fresh,false,ref several)!=null || several){came=fresh;return true;}
                    // Some programs draw their buttons anew when one is pressed. Only a page keeps its menus inside its own window.
                    bool menu=page || p.Kind is "TabItem" || Popups().Except(there).Any() || Unfolded(p);
                    if(menu && fresh.Length>1 && was.Length==fresh.Length)return true;
                    was=fresh;
                    if(Environment.TickCount64>end)return menu && fresh.Length>0;
                    if(ct.WaitHandle.WaitOne(60))ct.ThrowIfCancellationRequested();
                }
            }
            if(p.Kind=="TabItem"){
                if(IsOn(p.Element,"RadioButton")==true)return;
                if(p.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var tab)){Calm(((SelectionItemPattern)tab).Select);if(Came(wait))return;}
                Press(p,false);Came(wait);return;
            }
            // Windows 11 opens the menus inside its short menu under the mouse.
            bool hovered=p.Window!=h && Regex.IsMatch(AutomationClass(p.Window),"PopupWindowSiteBridge|Xaml_WindowedPopup") && Opens(p)!=null;
            if(hovered){Hover(p);if(Came(2500))return;}
            if(Opens(p) is {} fold){
                bool closed=true;
                try{closed=fold.Current.ExpandCollapseState!=ExpandCollapseState.Expanded;}catch(Exception e)when(e is ElementNotAvailableException or COMException){}
                if(closed && Calm(fold.Expand) && Came(700))return;
            }
            // What could change something is never pressed only to see whether it opens a menu.
            look|=p!=root && MenuNeedsYes(p.Name,"",ask);
            // Some menus only open under the mouse, and some only with a click.
            if(p.Window!=h || p.Kind=="MenuItem" && p!=root){
                if(!look && Opens(p)==null && p.Element.TryGetCurrentPattern(InvokePattern.Pattern,out var go) && Calm(((InvokePattern)go).Invoke) && Came(AutomationClass(p.Window).Contains("PopupWindowSiteBridge",StringComparison.Ordinal)?2500:900))return;
                if(!hovered){Hover(p);if(Came(look?450:900))return;}
            }
            if(look)return;
            if(p==root && Opens(p)==null && page==false && p.Kind=="Button" && p.Element.TryGetCurrentPattern(InvokePattern.Pattern,out var push) && Calm(((InvokePattern)push).Invoke) && Came(900))return;
            if(Unfolded(p)){Came(wait);return;} // Pressing it now would close it.
            Trace?.Invoke($"menu press {p.Kind} “{p.Name}” · windows {string.Join(",",Popups().Select(w=>AutomationClass(w)))}");
            Press(p,false);
            Came(wait);
        }
        static bool Unfolded(Part p){try{return Opens(p) is {} x && x.Current.ExpandCollapseState==ExpandCollapseState.Expanded;}catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){return false;}}
        /// <summary>Some programs only answer once the window that this opened is closed again. The menu goes on meanwhile.</summary>
        static bool Calm(Action act)=>Tried(act)==Did.Well;
        enum Did{Well,Off,Missing,Failed}
        static Did Tried(Action act)
        {
            var work=Task.Run(act);
            try{work.Wait(1500);return Did.Well;}
            catch(AggregateException e)when(e.InnerException is InvalidOperationException or ElementNotAvailableException or ElementNotEnabledException or COMException or NotSupportedException or System.ComponentModel.Win32Exception){
                return e.InnerException is ElementNotEnabledException?Did.Off:e.InnerException is NotSupportedException?Did.Missing:Did.Failed;
            }
        }
        Point Middle(Part p)
        {
            var r=p.Element.Current.BoundingRectangle;
            if(r.IsEmpty)throw Error("That entry is gone. I chose nothing.");
            return new((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2));
        }
        void Hover(Part p)
        {
            var to=Middle(p);Ready();Listen();
            if(!wire.Send(to,null,false))throw Error("Windows blocked that action.");
            hand=to;wire.Wait(40);
        }
        void Press(Part p,bool right,Point? place=null)
        {
            var to=place??Middle(p);Ready();Listen();
            // A menu that is still sliding open isn't under its own words yet.
            for(int i=0;place==null && p.Window!=h && i<8 && !(Ours(TopAt(to)) && ReceivesNow(p.Element,to));i++){
                if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();
                to=Middle(p);
            }
            nint top=TopAt(to);
            if(!Ours(top))throw Error(Covering(h,to));
            // The File button of Paint's ribbon answers for another part than itself, though nothing lies over it.
            if(place==null && !Settled(()=>ReceivesNow(p.Element,to),ct) && !(p==root && !page && top==h && p.Kind is "Button" or "SplitButton" && p.Rect.Height<60 && p.Rect.Width<200))throw Error(Covering(h,to));
            // A program can use the same part for another entry by now.
            if(place==null && p.Kind=="MenuItem" && p.Name!="" && Clean(p.Element.Current.Name??"",200)!=p.Name)throw Error("That menu changed. I chose nothing.");
            if(!wire.Send(to,null,false))throw Error("Windows blocked that action.");
            hand=to;wire.Wait(30);Ready();
            if(!wire.Send(null,true,right))throw Error("Windows blocked that action.");
            wire.Wait(35);wire.Send(null,false,right);wire.Wait(20);
        }
        MenuAnswer Choose(Part p,string inside)
        {
            Ready();
            string name=Shown(p);var done=Did.Missing;
            var a=p.Element;
            // A Qt program would not answer anybody until the window that this opens is closed again. A click has no such wait.
            if(AutomationClass(h).Contains("QWindow",StringComparison.Ordinal)){Press(p,false);done=Did.Well;}
            else if(p.Kind is "TabItem" or "ListItem" or "RadioButton" && a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s))done=Tried(((SelectionItemPattern)s).Select);
            else if(Opens(p)!=null && !a.TryGetCurrentPattern(InvokePattern.Pattern,out _)){Open(p,"");return Told($"Opened “{name}”.");}
            else if(a.TryGetCurrentPattern(InvokePattern.Pattern,out var i))done=Tried(((InvokePattern)i).Invoke);
            else if(a.TryGetCurrentPattern(TogglePattern.Pattern,out var t))done=Tried(((TogglePattern)t).Toggle);
            if(done==Did.Off){Close();return new($"“{name}” is turned off right now.");}
            // After an error it may have been carried out all the same, so it isn't chosen a second time.
            if(done==Did.Failed)return Told($"I chose “{name}”, but the program gave an error. Please check it.");
            if(done==Did.Missing)Press(p,false);
            // A list that opened for its choices stays open in some programs.
            if(root?.Kind=="ComboBox")try{Opens(root)?.Collapse();}catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){}
            string where=ask.Point==null?$" in the {inside}":"";
            return Told(ask.On is bool on?guessed?$"Chose “{name}”{where}. It showed no tick before, so it should be on now.":$"Turned “{name}” {(on?"on":"off")}.":$"Chose “{name}”{where}.",Regex.IsMatch(p.Name,@"(?:\u2026|\.{2,})(?:\s|$)"));
        }
        MenuAnswer Told(string text,bool dialog=false)=>new(text+After(h,pid,ct,dialog));
        /// <summary>The name of a window that the entry opened.</summary>
        internal static string After(nint h,uint pid,CancellationToken ct,bool dialog)
        {
            for(int i=0;i<(dialog?30:5);i++){
                nint front=GetForegroundWindow();
                if(front!=0 && front!=h && (NativeStyle(front,-16)&0x00C00000)==0x00C00000){
                    GetWindowThreadProcessId(front,out uint owner);
                    if(owner==pid && Clean(Name(front),60) is {Length:>1} title && title!=Clean(Name(h),60))return $" “{title}” is open.";
                }
                if(ct.WaitHandle.WaitOne(60))break;
            }
            return "";
        }
        // Escape only while a menu of this program is really open. Without one it means something else.
        void Escape(){Ready();SendEscape(ct);if(ct.WaitHandle.WaitOne(120))ct.ThrowIfCancellationRequested();}
        // After "stop": once, without looking at the stop, and only while this program is in front and the person's hand is still.
        void CloseQuietly()
        {
            if(!opened)return;
            try{
                for(int i=0;i<5 && Popups().Length>0 && Ours(GetForegroundWindow()) && wire.Taken()==null && !wire.Others(null) && (hand is not {} at || MouseGesture.Near(wire.Where(),at));i++){SendEscape(CancellationToken.None);Thread.Sleep(80);}
            }catch(Exception e)when(e is InvalidOperationException or OperationCanceledException or ElementNotAvailableException or COMException or InputTakeoverException){}
        }
        // After its list is closed, a menu bar keeps the focus until one more Esc. The file or word that was chosen is only seen again after that.
        void LeaveBar()
        {
            for(int i=0;i<2 && !page;i++){
                try{if(AutomationElement.FocusedElement is not {} f || f.Current.ProcessId!=pid || f.Current.ControlType!=ControlType.MenuItem && f.Current.ControlType!=ControlType.MenuBar && f.Current.ControlType!=ControlType.Menu)return;}
                catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return;}
                Escape();
            }
        }
        void Close()
        {
            if(!opened)return;
            try{
                for(int i=0;i<5 && Popups().Length>0;i++)Escape();
                LeaveBar();
                if(root!=null && Opens(root) is {} fold && fold.Current.ExpandCollapseState==ExpandCollapseState.Expanded)Calm(fold.Collapse);
                else if(page && Fresh().Length>0)Escape();
            }catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException && e is not InputTakeoverException){}
        }

        // "Click word count in the menus": one after the other, until one has it.
        MenuAnswer? Search()
        {
            first=Read(h,pressable);
            // The longest row of menu names. The System menu of the window is not one of them.
            var bar=first.Where(p=>p.Kind=="MenuItem" && p.Name is not ("" or "System")).GroupBy(p=>Math.Round(p.Rect.Top/4)).OrderByDescending(g=>g.Count()).FirstOrDefault()?.OrderBy(p=>p.Rect.Left).Take(16).ToArray()??[];
            if(bar.Length<2)bar=[];
            if(bar.Length==0)return null;
            if(AutomationClass(h).StartsWith("SAL",StringComparison.Ordinal))return new($"I couldn’t find one “{ask.Steps[0]}” in the menus that can be chosen now. Say which menu it is in.");
            long limit=Environment.TickCount64+20000;
            foreach(var menu in bar){
                if(Environment.TickCount64>limit)return new($"I looked in the menus for “{ask.Steps[0]}”, but this program answers too slowly. Say which menu it is in.");
                known=first.Select(p=>p.Id).ToHashSet();
                root=menu;
                Open(menu,ask.Steps[0],700);
                bool several=false;var seen=Fresh();
                var hit=Pick(ask.Steps[0],seen,true,ref several) is {} p && MenuRequest.Fits(ask.Steps[0],p.Name)>=2?p:null;
                Trace?.Invoke($"menu search {menu.Name}: {seen.Length} · {(hit==null?"-":hit.Name)}");
                if(hit==null){Close();continue;}
                if(!hit.Enabled){Close();return new($"“{Shown(hit)}” is turned off right now.");}
                if(Switched(hit) is {} left)return left;
                if(MenuHold(hit.Name,Shown(hit),agreed,thing,was,$" in the {Title()} menu",Title(),Name(h),ask) is {} held){Close();return held;}
                return Choose(hit,Title()+" menu");
            }
            return new($"I looked in all the menus, but there’s no “{ask.Steps[0]}”.");
        }

        // A menu window came up.
        bool Up(){
            for(int i=0;i<24;i++){if(Popups().Length>0)return true;if(ct.WaitHandle.WaitOne(50))ct.ThrowIfCancellationRequested();}
            return false;
        }
        bool RightClick(out string why)
        {
            why="";Listen();opened=true;
            if(ask.Point=="" || ask.Whole){
                if(ask.Point==""){
                    // After a yes it is still the item of the question, wherever the mouse is by now.
                    var here=was?.At ?? wire.Where()??home;
                    if(TopAt(here)!=h){why="Point at the item in the window in front, or say its name.";return false;}
                    var item=ItemAt(here);
                    Press(null!,true,here);
                    thing=item==null?new("","place "+here,here):Chosen(item,here);
                    return true;
                }
                var focus=AutomationElement.FocusedElement;
                if(focus!=null && InWindow(h,focus) && focus.Current.IsPassword){why="That’s a password box. I leave those to you.";return false;}
                if(focus!=null && InWindow(h,focus) && focus.Current.ControlType is var type && (type==ControlType.Edit || type==ControlType.Document || type==ControlType.Custom || type==ControlType.Pane || type==ControlType.Text || type==ControlType.Window)){
                    // The menu key opens the menu where the cursor is and keeps the marked words.
                    thing=MenuLook(h,ct);
                    Ready();RequireFocus(h);Send(Key(0x5D,1),Key(0x5D,3));
                    // Windows 11's Notepad doesn't always answer that key. A click with the mouse would unmark words, so only where none are.
                    if(page || Up() || thing.Name!="" || focus.Current.BoundingRectangle is not {IsEmpty:false} text)return true;
                    var seen=System.Windows.Rect.Intersect(text,new(Area(h).Left,Area(h).Top,Area(h).Width,Area(h).Height));
                    if(seen.IsEmpty || seen.Width<20 || seen.Height<10)return true;
                    var spot=new Point((int)(seen.Left+seen.Width/2),(int)(seen.Top+seen.Height/2));
                    if(TopAt(spot)!=h)return true;
                    Trace?.Invoke("menu key without an answer, so the mouse");
                    Press(null!,true,spot);
                    if(Up())thing=thing with{Mark="place "+text+" "+Name(h)};
                    return true;
                }
            }
            var all=Read(h,pressable.Concat(words).Concat(things));
            if(ask.Background){
                var place=all.Where(p=>p.Kind is "List" or "DataGrid" or "Tree" or "Document" or "Pane").OrderBy(p=>p.Kind is "List" or "DataGrid" or "Tree"?0:1).ThenByDescending(p=>p.Rect.Width*p.Rect.Height).FirstOrDefault();
                if(place==null){why="I couldn’t find an empty spot here.";return false;}
                var items=all.Where(p=>p.Kind is "ListItem" or "DataItem" or "TreeItem").Select(p=>p.Rect).ToArray();
                for(int row=1;row<12;row++)foreach(double x in new[]{0.5,0.8,0.25}){
                    var at=new System.Windows.Point(place.Rect.Left+place.Rect.Width*x,place.Rect.Bottom-row*Math.Max(24,place.Rect.Height/13));
                    if(items.Any(r=>r.Contains(at)) || TopAt(new((int)at.X,(int)at.Y))!=h)continue;
                    thing=new("",place.Id+" "+Name(h));
                    Press(place,true,new((int)at.X,(int)at.Y));return true;
                }
                why="I couldn’t find an empty spot here.";return false;
            }
            var names=MouseWords.Spellings(ask.Point!).Append(Regex.Replace(ask.Point!,@"(?i) (?:link|button|tab)$","")).Distinct().ToArray();
            static string Bare(string n)=>Regex.Replace(n,@"\.[A-Za-z0-9]{1,5}$","");
            int Kind(Part p)=>p.Kind switch{"ListItem" or "TreeItem" or "DataItem"=>0,"TabItem"=>ask.Point!.EndsWith(" tab",StringComparison.OrdinalIgnoreCase)?-1:1,"Hyperlink" or "Image" or "Button"=>2,"Custom" or "Group"=>3,"Text" or "Document" or "Edit" or "Pane"=>4,_=>5};
            foreach(string name in names){
                var hits=all.Where(p=>p.Name!="" && (MenuRequest.Fits(name,p.Name)>=2 || Bare(name)!=name && MenuRequest.Fits(Bare(name),p.Name)>=3 || MenuRequest.Fits(name,Bare(p.Name))>=3)).ToArray();
                if(hits.Length==0)hits=all.Where(p=>p.Kind is "ListItem" or "TreeItem" or "DataItem" or "TabItem" or "Hyperlink" && MenuRequest.Fits(name,p.Name)==1).ToArray();
                if(hits.Length==0)continue;
                hits=hits.GroupBy(Kind).OrderBy(g=>g.Key).First().OrderBy(p=>p.Rect.Width*p.Rect.Height).ToArray();
                if(hits.Skip(1).Any(p=>!p.Rect.Contains(hits[0].Rect))){why=$"I see more than one “{name}” here.";return false;}
                var grab=Grab(hits[0]);
                if(!Settled(()=>ReceivesNow(hits[0].Element,grab),ct)){why=$"“{Clean(hits[0].Name,60)}” is covered or out of view.";return false;}
                Press(hits[0],true,grab);
                // Beside its name, a row can answer with the menu of the whole folder.
                if(hits[0].Element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var chosen) && hits[0].Kind is "ListItem" or "DataItem" or "TreeItem" && !Settled(()=>((SelectionItemPattern)chosen).Current.IsSelected,ct)){
                    Close();why=$"I couldn’t get the menu of “{Clean(hits[0].Name,60)}”, so I chose nothing.";return false;
                }
                thing=Chosen(hits[0].Element,null);
                return true;
            }
            if(Regex.IsMatch(ask.Point!,@"(?i)^(?:drawing|canvas|picture|image|photo|video|slide|sheet|map|window|page|document)$")){
                var big=all.Where(p=>page && ask.Whole?p.Kind=="Document":p.Kind is "Image" or "Document" or "Custom" or "Pane").OrderByDescending(p=>p.Rect.Width*p.Rect.Height).FirstOrDefault();
                if(big!=null){thing=new(Clean(ask.Point!,40),big.Id);Press(big,true,Middle(big));return true;}
                if(all.Length<14 && Area(h) is var whole && whole.Width>300){thing=new(Clean(ask.Point!,40),Name(h));Press(null!,true,new(whole.Left+whole.Width/2,whole.Top+whole.Height/2));return true;}
            }
            opened=false;why=$"I can’t see “{ask.Point}” here.";return false;
        }
        // The row, tab or picture at that place. A word inside a row isn't what the menu is for.
        AutomationElement? ItemAt(Point at)
        {
            try{
                var first=AutomationElement.FromPoint(new(at.X,at.Y));
                var up=first;
                for(int i=0;i<6 && up!=null && InWindow(h,up);i++,up=TreeWalker.ControlViewWalker.GetParent(up)){
                    var kind=up.Current.ControlType;
                    if(kind==ControlType.ListItem || kind==ControlType.TreeItem || kind==ControlType.DataItem || kind==ControlType.TabItem || kind==ControlType.Hyperlink || kind==ControlType.Button)return up;
                }
                return first;
            }catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException){return null;}
        }
        // A right-click on one of several selected items keeps them all, and then the entry works on all of them.
        MenuThing Chosen(AutomationElement item,Point? at)
        {
            if(item.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var one))Settled(()=>((SelectionItemPattern)one).Current.IsSelected,ct);
            return MenuSelected(item,at);
        }
        // A row is often much wider than its name, so aim at the first picture or word in it.
        static Point Grab(Part p)
        {
            var r=p.Rect;
            if(p.Kind is "ListItem" or "DataItem" or "TreeItem" && r.Width>r.Height*3)
                try{
                    var part=TreeWalker.ControlViewWalker.GetFirstChild(p.Element);
                    for(int i=0;i<8 && part!=null;i++,part=TreeWalker.ControlViewWalker.GetNextSibling(part)){
                        var c=part.Current;var b=c.BoundingRectangle;
                        if(c.ControlType!=ControlType.Text && c.ControlType!=ControlType.Edit && c.ControlType!=ControlType.Image || c.IsOffscreen || b.IsEmpty || b.Width<4 || !r.Contains(b))continue;
                        return new((int)(b.Left+Math.Min(b.Width/2,12)),(int)(b.Top+b.Height/2));
                    }
                }catch(Exception e)when(e is ElementNotAvailableException or COMException){}
            return new((int)(r.Left+(p.Kind is "ListItem" or "DataItem" or "TreeItem" && r.Width>r.Height*4?Math.Min(r.Width/2,40):r.Width/2)),(int)(r.Top+r.Height/2));
        }

        public void Dispose()
        {
            try{
                if(hand is {} at && wire.Taken()==null && MouseGesture.Near(wire.Where(),at) && !wire.Others(null))wire.Send(home,null,false);
            }finally{ear?.Dispose();turn.Dispose();}
        }
    }
}

public partial class Popup
{
    /// <summary>"Open the insert menu and choose special character". Null when the window has no such menu.</summary>
    async Task<string?> MenuTurn(string q,MenuRequest ask,nint target,CancellationToken token)
    {
        if(target==0 || ask.In!="" && !Desktop.MenuIsIn(target,ask.In))return null;
        async Task<string?> Go(string agreed,MenuThing? thing,CancellationToken ct){
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            var answer=await Task.Run(()=>Desktop.ChooseFromMenu(target,ask,agreed,ct,RequireReadyToDispatch,thing),ct);
            if(answer==null)return null;
            if(answer.Ask=="" || agreed!="")return answer.Text;
            // The entry deletes, sends or changes something for good. The menu is closed again until there is a yes.
            if(Navigate.IsChecked!=true){await Review(q,answer.Text,"Choose",ct);return await Go(answer.Ask,answer.Thing,ct);}
            Ask(new(null,0,null,false,Each:new(answer.Text,async yes=>await Go(answer.Ask,answer.Thing,yes)??"That menu is gone, so I chose nothing.")),45);
            return answer.Text;
        }
        if(Navigate.IsChecked!=true)await Review(q,"Open a menu here and choose “"+ask.Steps[^1]+"”?","Choose",token);
        return await Go("",null,token);
    }
}
