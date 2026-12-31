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
internal sealed record MenuAnswer(string Text,string Ask="");

/// <summary>
/// Goes from menu to menu and chooses one entry, in one go, so a menu that closes when the focus moves has no time to close.
/// It reads each menu after it opened and only takes an entry with the name the person said.
/// </summary>
public static partial class Desktop
{
    [DllImport("user32.dll",EntryPoint="GetMenuInfo")] static extern bool MenuFacts(nint menu,ref MenuData data);
    [StructLayout(LayoutKind.Sequential)] struct MenuData{public int Size,Mask,Style,Height;public nint Back;public int Help;public nint Extra;}

    /// <summary>Null when this window shows no such menu, so another route can try. Nothing was pressed then.</summary>
    internal static MenuAnswer? ChooseFromMenu(nint h,MenuRequest ask,string agreed,CancellationToken ct,Action guard)
    {
        uint pid=Check(h);
        if(IsIconic(h))return null;
        if(ask.Point==null && ask.Near=="" && ClosedMenu(h,pid,ask,agreed,ct,guard) is {} quick)return quick;
        if(ask.Point==null && ask.Near=="" && !Browser(h) && !PageApp(h) && OlderMenu(h,pid,ask,agreed,ct,guard) is {} older)return older;
        // In own words a menu is only opened when it is known where such a command lives.
        if(ask.OwnWords && ask.Anywhere)return null;
        using var walk=new MenuTrip(h,pid,ask,agreed,ct,guard);
        if(ask.OwnWords && !walk.HasRoot())return null;
        var answer=walk.Run();
        // LibreOffice keeps back some entries, such as the ones with a dot, but tells them to the older reader once the menu was open.
        if(walk.Missed && ask.Point==null && !walk.OnPage && OlderMenu(h,pid,ask,agreed,ct,guard) is {} late)return late;
        // A refusal quotes the words that were looked for. In own words that was only an attempt.
        return ask.OwnWords && (walk.Missed || answer?.Text.Contains(MenuRequest.Own)==true)?null:answer;
    }
    /// <summary>Whether this window shows the first menu of the request. A quick look for a sentence that could also be two requests.</summary>
    internal static bool ShowsMenu(nint h,MenuRequest ask,CancellationToken ct)
    {
        try{
            uint pid=Check(h);
            if(ask.Sure && !ask.Tab)return true;
            using var walk=new MenuTrip(h,pid,ask,"",ct,()=>{});
            return walk.HasRoot();
        }catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or ArgumentException or COMException && e is not InputTakeoverException){return false;}
    }
    /// <summary>Null when the entry can be chosen at once, because the person named it whole and it can be taken back or only opens something.</summary>
    static bool MenuNeedsYes(string label,string agreed,MenuRequest? ask=null)
    {
        if(agreed==label)return false;
        if(ask?.OwnWords==true && EntryWords.Asks(ask.Steps[^1][1..],label))return true;
        string name=MenuRequest.Label(label);
        // An erased disk and a drawn-up document both say "Format".
        return LastingEffect(name) || LastingEffect(label) || UnclearCommand("MenuItem",label) || Regex.IsMatch(name,@"^(?:re)?format$") && Regex.IsMatch(label,@"(?:\u2026|\.{2,})\s*$");
    }

    // The menu of an ordinary Windows program can be read and used without opening it.
    static MenuAnswer? ClosedMenu(nint h,uint pid,MenuRequest ask,string agreed,CancellationToken ct,Action guard)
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
        if(MenuNeedsYes(plain,agreed,ask))return new($"Choose {shown} in {app}?",plain);
        Focus(h);guard();ct.ThrowIfCancellationRequested();RequireFocus(h);
        if(Check(h)!=pid || MenuId(menu,at2)!=id || Text(menu,at2)!=label)throw Error("That menu changed. I chose nothing.");
        if(!PostCommand(h,0x111,(nint)id,0))throw Error("Windows blocked that menu entry.");
        return new(ask.On is bool now?$"{shown} is {(now?"on":"off")} now.":$"Chose {shown}{(root2==""?"":$" in the {MenuTitle(root2)} menu")}."+MenuTrip.After(h,pid,ct,Regex.IsMatch(plain,@"(?:\u2026|\.{2,})\s*$")));
    }
    static string MenuTitle(string root)=>root.Length>0?char.ToUpperInvariant(root[0])+root[1..]:root;

    internal static Action<string>? MenuTrace{set=>MenuTrip.Trace=value;}
    sealed partial class MenuTrip:IDisposable
    {
        sealed record Part(AutomationElement Element,string Kind,string Name,System.Windows.Rect Rect,bool Enabled,string Id,nint Window);
        readonly nint h;readonly uint pid;readonly MenuRequest ask;readonly string agreed;readonly CancellationToken ct;readonly Action guard;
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

        internal MenuTrip(nint h,uint pid,MenuRequest ask,string agreed,CancellationToken ct,Action guard)
        {
            this.h=h;this.pid=pid;this.ask=ask;this.agreed=agreed;this.ct=ct;this.guard=guard;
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

        internal bool HasRoot(){first=Read(h,Kinds);return Root(out _)!=null || DrawnBar()!=null;}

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
                    var named=dots.Where(p=>MenuRequest.Label(p.Name).Contains(MenuRequest.Label(ask.Near),StringComparison.Ordinal)).ToArray();
                    if(named.Length==1)return named[0];
                    dots=dots.Where(p=>!Regex.IsMatch(p.Name,@"(?i) (?:for|of) ")).ToArray();
                    var spots=Read(h,pressable.Concat(words).Concat(things)).Where(p=>p.Name!="" && MenuRequest.Label(p.Name) is var n && (n==MenuRequest.Label(ask.Near) || n.StartsWith(MenuRequest.Label(ask.Near)+" ",StringComparison.Ordinal)))
                        .OrderBy(p=>p.Rect.Width*p.Rect.Height).ToArray();
                    if(spots.Length==0){problem=$"I can’t see “{ask.Near}” here.";return null;}
                    var spot=spots[0].Rect;
                    double Away(Part p){
                        double y=p.Rect.Top+p.Rect.Height/2,x=p.Rect.Left+p.Rect.Width/2;
                        double dy=y<spot.Top?spot.Top-y:y>spot.Bottom?y-spot.Bottom:0,dx=x<spot.Left?spot.Left-x:x>spot.Right?x-spot.Right:0;
                        return dy*6+dx;
                    }
                    var near=dots.OrderBy(Away).ToArray();
                    if(near.Length==0){problem=$"I can’t see a menu button for “{ask.Near}”.";return null;}
                    // Two that are about as close can't be told apart.
                    if(near.Length>1 && Away(near[1])<Away(near[0])*1.3+4){problem=$"I can’t tell which menu button belongs to “{ask.Near}”.";return null;}
                    return near[0];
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
                if(!ask.Sure)hits=hits.Where(p=>p.Kind=="MenuItem" || p.Kind is "Button" or "SplitButton" or "ComboBox" && Opens(p)!=null).ToArray();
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
            try{return Go();}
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
                if(root==null && problem=="" && DrawnBar() is {} bar)return DrawnRoot(bar);
                if(root==null)return problem!="" && ask.Sure?new(problem):null;
                MenuAnswer? answer=null;
                for(int i=0;root!=null && i<3;i++){
                    if(!root.Enabled)return answer??new($"“{Shown(root)}” is turned off right now.");
                    if(LastingEffect(root.Name) && !Regex.IsMatch(root.Name,@"(?i)^(?:my )?(?:account|profile|user|settings|security|privacy|billing|payments?|orders?|share)$") && root.Kind is not ("MenuItem" or "TabItem" or "ComboBox") && Opens(root)==null)return answer;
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
        // The button is on another tab of the ribbon. The tab that was open comes back when it isn't.
        Part? InRibbon()
        {
            var tabs=first.Where(p=>p.Kind=="TabItem").ToArray();
            if(tabs.Length<2)return null;
            // Tabs that hold documents stay as they are. Paint and Office call the part with the buttons "Ribbon".
            if(!tabs.Any(p=>Regex.IsMatch(ParentName(p.Element),"(?i)ribbon"))){
                try{if(AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"Ribbon"))==null)return null;}
                catch(Exception e)when(e is ElementNotAvailableException or InvalidOperationException or COMException){return null;}
            }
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
        static string ParentName(AutomationElement a){try{return TreeWalker.ControlViewWalker.GetParent(a)?.Current.Name??"";}catch(Exception e)when(e is ElementNotAvailableException or COMException){return "";}}
        MenuAnswer Follow(int step)
        {
            string inside=ask.Point!=null?"menu":$"{Title()} menu";
            for(;;step++){
                string said=ask.Steps[step];bool last=step==ask.Steps.Length-1;
                var part=Find(said,last,out var seen,out bool several);
                Trace?.Invoke($"menu step {step} “{said}”: {(part==null?"-":part.Kind+" “"+part.Name+"”")} · windows {string.Join(",",Popups().Select(w=>AutomationClass(w)))} · {string.Join(", ",seen.Take(60).Select(p=>p.Kind+" "+p.Name))}");
                // Windows 11 keeps most entries of the right-click menu behind one more.
                if(part==null && ask.Point!=null && !several && seen.FirstOrDefault(p=>MenuRequest.Label(p.Name)=="show more options") is {} longer){
                    Open(longer,said);part=Find(said,last,out seen,out several);
                }
                if(part==null && !several && Deeper(said,seen) is {} hidden)part=hidden;
                if(part==null && !several && !page && seen.All(p=>p.Name=="") && Popups().Length>0 && step<=1)return DrawnFollow(step,older.ToArray());
                if(part==null){
                    Close();missing=step<=1;Missed=!several;
                    string has=string.Join(", ",seen.Where(p=>p.Name!="").Select(Shown).Distinct().Take(6));
                    return new(several?$"I see more than one “{said}” in that menu, so I chose nothing.":
                        seen.Length==0?(ask.Point!=null?"I right-clicked, but no menu that I can read came up.":$"I tried to open the {inside}, but couldn’t read it."):
                        $"There’s no “{said}” in the {inside}. It has {has}{(seen.Length>6?" and more":"")}.");
                }
                if(!part.Enabled){Close();return new($"“{Shown(part)}” is turned off right now.");}
                if(!last){Open(part,ask.Steps[step+1]);continue;}
                // "Find" can be inside "Find and edit".
                if(MenuRequest.Fits(said,part.Name)<2 && Opens(part)!=null){
                    Open(part,said);
                    if(Find(said,true,out _,out _) is {Enabled:true} inner)part=inner;
                }
                if(ask.On is bool on){
                    bool? now=IsOn(part.Element,part.Kind);
                    if(now==on){Close();return new($"“{Shown(part)}” is already {(on?"on":"off")}.");}
                    if(now==null && page){Close();return new($"I see “{Shown(part)}”, but it doesn’t say whether it’s on, so I left it alone.");}
                }
                if(MenuNeedsYes(part.Name,agreed,ask)){Close();return new($"Choose “{Shown(part)}”?",part.Name);}
                return Choose(part,inside);
            }
        }
        string Title()=>root==null?"":ask.Steps[0]==MenuRequest.More?"options":ask.Steps[0]==MenuRequest.Main?"main":MenuTitle(MenuRequest.Label(root.Name));
        static string Shown(Part p)=>Regex.Replace(Clean(p.Name.Split('\t')[0],60),@"(?:\s+(?:(?:Ctrl|Alt|Shift)\s*\+\s*\S.*|F\d{1,2}))$|(?:…|\.{3})$","").Trim();

        // What came up since the menu was opened. Windows of their own first, then new parts of the program's window.
        Part[] Fresh(){
            // A menu inside a menu has a window of its own, and only that one counts.
            var windows=Popups();var newest=windows.Where(w=>!older.Contains(w)).ToArray();
            var own=(newest.Length>0?newest:windows).SelectMany(w=>Read(w,pressable.Concat(words))).Where(p=>!known.Contains(p.Id)).ToArray();
            if(own.Any(p=>p.Name!=""))return own;
            var all=Read(h,Kinds);
            return all.Where(p=>!known.Contains(p.Id)).ToArray();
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
                several=true;return null;
            }
            return null;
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
            void Remember(){foreach(var s in Popups().SelectMany(w=>Read(w,pressable.Concat(words))))known.Add(s.Id);}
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
        static bool Calm(Action act)
        {
            var work=Task.Run(act);
            try{work.Wait(1500);return true;}
            catch(AggregateException e)when(e.InnerException is InvalidOperationException or ElementNotAvailableException or ElementNotEnabledException or COMException or NotSupportedException or System.ComponentModel.Win32Exception){return false;}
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
            nint top=TopAt(to);
            if(!Ours(top))throw Error(Covering(h,to));
            // The File button of Paint's ribbon answers for another part than itself, though nothing lies over it.
            if(place==null && !Settled(()=>ReceivesNow(p.Element,to),ct) && !(p==root && !page && top==h && p.Kind is "Button" or "SplitButton" && p.Rect.Height<60 && p.Rect.Width<200))throw Error(Covering(h,to));
            if(!wire.Send(to,null,false))throw Error("Windows blocked that action.");
            hand=to;wire.Wait(30);Ready();
            if(!wire.Send(null,true,right))throw Error("Windows blocked that action.");
            wire.Wait(35);wire.Send(null,false,right);wire.Wait(20);
        }
        MenuAnswer Choose(Part p,string inside)
        {
            Ready();
            string name=Shown(p);bool done=false;
            var a=p.Element;
            // A Qt program would not answer anybody until the window that this opens is closed again. A click has no such wait.
            if(AutomationClass(h).Contains("QWindow",StringComparison.Ordinal)){Press(p,false);done=true;}
            else if(p.Kind is "TabItem" or "ListItem" or "RadioButton" && a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var s))done=Calm(((SelectionItemPattern)s).Select);
            else if(Opens(p)!=null && !a.TryGetCurrentPattern(InvokePattern.Pattern,out _)){Open(p,"");return Told($"Opened “{name}”.");}
            else if(a.TryGetCurrentPattern(InvokePattern.Pattern,out var i))done=Calm(((InvokePattern)i).Invoke);
            else if(a.TryGetCurrentPattern(TogglePattern.Pattern,out var t))done=Calm(((TogglePattern)t).Toggle);
            if(!done)Press(p,false);
            // A list that opened for its choices stays open in some programs.
            if(root?.Kind=="ComboBox")try{Opens(root)?.Collapse();}catch(Exception e)when(e is InvalidOperationException or ElementNotAvailableException or COMException){}
            string where=ask.Point==null?$" in the {inside}":"";
            return Told(ask.On is bool on?$"Turned “{name}” {(on?"on":"off")}.":$"Chose “{name}”{where}.",Regex.IsMatch(p.Name,@"(?:\u2026|\.{2,})(?:\s|$)"));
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
        void Close()
        {
            if(!opened)return;
            try{
                for(int i=0;i<5 && Popups().Length>0;i++)Escape();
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
                if(ask.On is bool on && IsOn(hit.Element,hit.Kind)==on){Close();return new($"“{Shown(hit)}” is already {(on?"on":"off")}.");}
                if(MenuNeedsYes(hit.Name,agreed)){Close();return new($"Choose “{Shown(hit)}” in the {Title()} menu?",hit.Name);}
                return Choose(hit,Title()+" menu");
            }
            return new($"I looked in all the menus, but there’s no “{ask.Steps[0]}”.");
        }

        bool RightClick(out string why)
        {
            why="";Listen();opened=true;
            if(ask.Point=="" || ask.Whole){
                if(ask.Point==""){
                    var here=wire.Where()??home;
                    if(TopAt(here)!=h){why="Point at the item in the window in front, or say its name.";return false;}
                    Press(null!,true,here);return true;
                }
                var focus=AutomationElement.FocusedElement;
                if(focus!=null && InWindow(h,focus) && focus.Current.IsPassword){why="That’s a password box. I leave those to you.";return false;}
                if(focus!=null && InWindow(h,focus) && focus.Current.ControlType is var type && (type==ControlType.Edit || type==ControlType.Document || type==ControlType.Custom || type==ControlType.Pane || type==ControlType.Text || type==ControlType.Window)){
                    // The menu key opens the menu where the cursor is and keeps the marked words.
                    Ready();RequireFocus(h);Send(Key(0x5D,1),Key(0x5D,3));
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
                return true;
            }
            if(Regex.IsMatch(ask.Point!,@"(?i)^(?:drawing|canvas|picture|image|photo|video|slide|sheet|map|window|page|document)$")){
                var big=all.Where(p=>page && ask.Whole?p.Kind=="Document":p.Kind is "Image" or "Document" or "Custom" or "Pane").OrderByDescending(p=>p.Rect.Width*p.Rect.Height).FirstOrDefault();
                if(big!=null){Press(big,true,Middle(big));return true;}
                if(all.Length<14 && Area(h) is var whole && whole.Width>300){Press(null!,true,new(whole.Left+whole.Width/2,whole.Top+whole.Height/2));return true;}
            }
            opened=false;why=$"I can’t see “{ask.Point}” here.";return false;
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
        if(target==0)return null;
        async Task<string?> Go(string agreed,CancellationToken ct){
            await TaskCheckpoint(ct);RequireReadyToDispatch();State(2,"Acting");
            var answer=await Task.Run(()=>Desktop.ChooseFromMenu(target,ask,agreed,ct,RequireReadyToDispatch),ct);
            if(answer==null)return null;
            if(answer.Ask=="" || agreed!="")return answer.Text;
            // The entry deletes, sends or changes something for good. The menu is closed again until there is a yes.
            if(Navigate.IsChecked!=true){await Review(q,answer.Text,"Choose",ct);return await Go(answer.Ask,ct);}
            Ask(new(null,0,null,false,Each:new(answer.Text,async yes=>await Go(answer.Ask,yes)??"That menu is gone, so I chose nothing.")),45);
            return answer.Text;
        }
        if(Navigate.IsChecked!=true)await Review(q,"Open a menu here and choose “"+ask.Steps[^1]+"”?","Choose",token);
        return await Go("",token);
    }
}
