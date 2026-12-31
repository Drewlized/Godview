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

public static partial class Desktop{
    // Looks for controls that are folded in, scrolled away, greyed out or in another tab. It uses what the
    // app offers to Windows for that, so most of it needs no mouse and no key. Before every bit of it, the
    // person, the window in front and "stop" are checked as for a press.
    internal sealed partial class FastDesk:IFastWays{
        const int SurveyMs=4000,MostRead=4000;
        // ORBIT_ANOTHER_WAY=0 switches it off. Without it a step that is not found goes back at once, as before.
        internal static readonly bool WaysOn=Environment.GetEnvironmentVariable("ORBIT_ANOTHER_WAY")!="0";
        internal IFastWays? Ways=>WaysOn?this:null;
        // True while a menu or tab is opened only to look. The reason for that press is the search itself.
        internal bool Looking{get;private set;}
        // Something was opened to look in it, so the window may differ from before.
        internal bool Looked{get;private set;}
        static readonly ControlType[] surveyed=[ControlType.Button,ControlType.SplitButton,ControlType.TabItem,ControlType.MenuItem,ControlType.Edit,ControlType.Document,ControlType.ComboBox,
            ControlType.ListItem,ControlType.TreeItem,ControlType.DataItem,ControlType.Hyperlink,ControlType.RadioButton,ControlType.CheckBox,ControlType.Slider,ControlType.Spinner,ControlType.ProgressBar,ControlType.Group];
        static readonly Regex loading=new(@"^(?:loading|please wait|one moment|just a moment|working on it|getting things ready|connecting)\b[^a-z]*(?:please wait|\w+)?[^a-z]*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        AutomationElement[] elements=[];
        (AutomationElement At,double From)[] parts=[];

        [DllImport("user32.dll")] static extern bool EnumWindows(WindowSeen each,nint value);
        delegate bool WindowSeen(nint h,nint value);
        // Menus and lists of the same program that are open over this window.
        nint[] Popups(){
            var found=new List<nint>();
            uint thread=GetWindowThreadProcessId(active,out uint pid);
            EnumWindows((h,_)=>{
                if(PopupOf(active,h) || PopupOf(window,h))found.Add(h);
                // Drop-down lists and the hidden end of a toolbar have no owner. They run on the same thread and have no title bar.
                else if(h!=active && h!=window && IsWindowVisible(h) && GetWindowThreadProcessId(h,out uint p)==thread && p==pid && (NativeStyle(h,-16)&0x00C00000)!=0x00C00000 && Sized(h))found.Add(h);
                return true;
            },0);
            return found.ToArray();
        }
        // Some of a program's small windows have no size, and those can't be read.
        static bool Sized(nint h){try{return Bounds(h) is {Width:>4,Height:>4};}catch(InvalidOperationException){return false;}}
        // From the first search on, what is in such a small window is read too.
        bool wide;
        nint[] small=[];
        void Around(List<AutomationElement> roots){
            if(!wide)return;
            small=Popups();
            foreach(nint h in small)try{roots.Add(AutomationElement.FromHandle(h));}catch(ElementNotAvailableException){}
        }
        // The hidden end of a toolbar says "not on the screen" about the buttons that it shows. What is at that place decides.
        bool Peeks(string name,System.Windows.Rect r){
            if(r.IsEmpty || r.Width<2 || r.Height<2)return false;
            var middle=new Point((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2));
            if(!small.Contains(GetAncestor(WindowFromPoint(middle),2)))return false;
            // Asked during a search that only collects. This needs the live control.
            using var live=new CacheRequest().Activate();
            var walker=TreeWalker.ControlViewWalker;
            var a=AutomationElement.FromPoint(new(middle.X,middle.Y));
            for(int i=0;i<3 && a!=null;i++,a=walker.GetParent(a))if(Clean(a.Current.Name??"",300)==name)return true;
            return false;
        }
        // A control in such a small window, which today's way of pressing does not reach. Null when anything else is there.
        AutomationElement? Above(KnownStep step,FastSeen at){
            if(!wide || step.Do!=KnownDo.Press)return null;
            var middle=new Point(at.Box.Left+at.Box.Width/2,at.Box.Top+at.Box.Height/2);
            if(!Popups().Contains(GetAncestor(WindowFromPoint(middle),2)))return null;
            var walker=TreeWalker.ControlViewWalker;
            var a=AutomationElement.FromPoint(new(middle.X,middle.Y));
            for(int i=0;i<3 && a!=null;i++,a=walker.GetParent(a)){
                var c=a.Current;
                string kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                if(Same(c.Name??"",at.Label) && kind!="Text")return c.IsEnabled && !c.IsPassword && (step.Role=="" || KnownSteps.Kinds(step.Role).Contains(kind))?Usable(a,middle):null;
            }
            return Browser(active)?Listed(at,middle):null;
        }
        // The open drop-down list of a page is a window of its own that says nothing about its entries. The page does.
        // Only the one entry with this name at this place, and only while its list is open.
        AutomationElement? Listed(FastSeen at,Point middle){
            var fits=AutomationElement.FromHandle(active).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem),new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))
                .Cast<AutomationElement>().Where(a=>Same(a.Current.Name??"",at.Label) && a.Current.BoundingRectangle.Contains(middle.X,middle.Y)).Take(2).ToArray();
            if(fits.Length!=1 || !fits[0].Current.IsEnabled || !fits[0].TryGetCurrentPattern(SelectionItemPattern.Pattern,out _))return null;
            var walker=TreeWalker.ControlViewWalker;var up=walker.GetParent(fits[0]);
            for(int i=0;i<3 && up!=null;i++,up=walker.GetParent(up))if(up.Current.ControlType==ControlType.ComboBox)
                return up.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var fold) && ((ExpandCollapsePattern)fold).Current.ExpandCollapseState==ExpandCollapseState.Expanded?fits[0]:null;
            return null;
        }
        // Some lists answer with a part of the item that can't be chosen itself.
        AutomationElement? Usable(AutomationElement a,Point middle){
            static bool Can(AutomationElement x)=>x.TryGetCurrentPattern(SelectionItemPattern.Pattern,out _) || x.TryGetCurrentPattern(InvokePattern.Pattern,out _);
            if(Can(a))return a;
            var alike=new AndCondition(new PropertyCondition(AutomationElement.NameProperty,a.Current.Name),new PropertyCondition(AutomationElement.ControlTypeProperty,a.Current.ControlType));
            return Popups().Append(active).SelectMany(h=>AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,alike).Cast<AutomationElement>())
                .FirstOrDefault(x=>x.Current.BoundingRectangle.Contains(middle.X,middle.Y) && Can(x));
        }
        static void Choose(AutomationElement a){
            if(a.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pick))((SelectionItemPattern)pick).Select();
            else if(a.TryGetCurrentPattern(InvokePattern.Pattern,out var press))((InvokePattern)press).Invoke();
            else throw Error("This control has no independent action.");
        }

        public async Task<WayView?> Survey(CancellationToken token){
            wide=true;
            try{return await reader.TryRead(ReadAll,TimeSpan.FromMilliseconds(SurveyMs),token).ConfigureAwait(false);}
            catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){return null;}
        }
        static Rectangle Whole(System.Windows.Rect r)=>Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
        WayView ReadAll(CancellationToken stop){
            nint window=active;
            if(!Viewable(window))throw Error("The window is not available.");
            Check(window);
            bool browser=Browser(window);var area=Bounds(window);
            var cache=new CacheRequest();
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsEnabledProperty,AutomationElement.IsOffscreenProperty,
                AutomationElement.IsPasswordProperty,AutomationElement.AcceleratorKeyProperty,ExpandCollapsePattern.ExpandCollapseStateProperty,SelectionItemPattern.IsSelectedProperty,RangeValuePattern.ValueProperty,RangeValuePattern.MaximumProperty})cache.Add(p);
            var filter=new OrCondition(surveyed.Append(ControlType.Text).Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray());
            var root=AutomationElement.FromHandle(window);
            var roots=new List<AutomationElement>{root};
            Around(roots);
            // Move, minimize and close belong to the window, not to the program.
            var frame=root.FindFirst(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TitleBar))?.FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>().Select(a=>string.Join(".",a.GetRuntimeId())).ToHashSet()??[];
            var strips=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Tab)).Cast<AutomationElement>().Take(10).ToArray();
            var page=browser?root.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),new PropertyCondition(AutomationElement.IsOffscreenProperty,false)))?.Current.BoundingRectangle??System.Windows.Rect.Empty:System.Windows.Rect.Empty;
            var list=new List<WayControl>();var kept=new List<AutomationElement>();var known=new HashSet<string>();
            bool busy=false;
            var closed=new List<(string Name,Rectangle Box,bool Open,AutomationElement At)>();
            // Some tab strips give a search only their first tab, so their tabs are also read one by one.
            IEnumerable<AutomationElement> Tabs(){
                var walker=TreeWalker.ControlViewWalker;
                foreach(var strip in strips){
                    int n=0;
                    for(var a=walker.GetFirstChild(strip,cache);a!=null && n++<60;a=walker.GetNextSibling(a,cache))if(a.Cached.ControlType==ControlType.TabItem)yield return a;
                    for(var a=walker.GetLastChild(strip,cache);a!=null && n++<60 && a.Cached.ControlType==ControlType.TabItem;a=walker.GetPreviousSibling(a,cache))yield return a;
                }
            }
            var all=new List<AutomationElement>();
            using(cache.Activate())foreach(var r in roots)all.AddRange(r.FindAll(TreeScope.Descendants,filter).Cast<AutomationElement>());
            all.AddRange(Tabs());
            {
                foreach(AutomationElement a in all.Take(MostRead)){
                    stop.ThrowIfCancellationRequested();
                    var c=a.Cached;
                    if(c.IsPassword)continue;
                    string name=Clean(c.Name??"",300),kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                    var r=c.BoundingRectangle;
                    bool shown=!c.IsOffscreen && !r.IsEmpty && r.Width>=2 && r.Height>=2;
                    // Older windows call a button "on the screen" that is scrolled out of the window.
                    if(shown && small.Length==0 && !area.IntersectsWith(Whole(r)))shown=false;
                    if(!shown && !browser && small.Length>0 && kind is not ("ProgressBar" or "Text"))shown=Peeks(name,r);
                    if(kind=="ProgressBar"){
                        var value=a.GetCachedPropertyValue(RangeValuePattern.ValueProperty,true) as double?;var most=a.GetCachedPropertyValue(RangeValuePattern.MaximumProperty,true) as double?;
                        busy|=shown && (value==null || value<most);
                        continue;
                    }
                    if(kind=="Text"){busy|=shown && name.Length<40 && loading.IsMatch(name);continue;}
                    if(name.Length==0)continue;
                    var box=r.IsEmpty?default:Whole(r);
                    bool? open=a.GetCachedPropertyValue(ExpandCollapsePattern.ExpandCollapseStateProperty,true) is ExpandCollapseState s && s!=ExpandCollapseState.LeafNode?s==ExpandCollapseState.Expanded:null;
                    if(frame.Contains(string.Join(".",a.GetRuntimeId())))continue;
                    if(kind=="Group"){if(open is {} o)closed.Add((name,box,o,a));continue;}
                    if(!known.Add(string.Join(".",a.GetRuntimeId())))continue;
                    bool inPage=page!=System.Windows.Rect.Empty && !r.IsEmpty && page.Contains(new System.Windows.Point(r.Left+r.Width/2,Math.Clamp(r.Top+r.Height/2,page.Top,page.Bottom)));
                    list.Add(new(name,kind,box,c.IsEnabled,shown,open,a.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty,true) is true,c.AcceleratorKey??"",inPage,kept.Count));
                    kept.Add(a);
                }
            }
            // A section that folds: its title is a button inside it, and the section itself says whether it is open.
            foreach(var g in closed){
                int i=list.FindIndex(c=>c.Kind=="Button" && c.Open==null && c.Name==g.Name && g.Box.Contains(c.Box));
                if(i>=0){list[i]=list[i] with{Open=g.Open};kept[list[i].Id]=g.At;}
                else{list.Add(new(g.Name,"Group",g.Box,Open:g.Open,Id:kept.Count));kept.Add(g.At);}
            }
            elements=kept.ToArray();
            // The largest parts that can be scrolled.
            var areas=root.FindAll(TreeScope.Subtree,new AndCondition(new PropertyCondition(ScrollPattern.VerticallyScrollableProperty,true),new PropertyCondition(AutomationElement.IsOffscreenProperty,false))).Cast<AutomationElement>().Take(20)
                .Select(a=>(a,b:a.Current.BoundingRectangle)).Where(x=>!x.b.IsEmpty && x.b.Height>40).OrderByDescending(x=>x.b.Width*x.b.Height).Take(2).Select(x=>x.a).ToArray();
            parts=areas.Select((a,i)=>(a,((ScrollPattern)a.GetCurrentPattern(ScrollPattern.Pattern)).Current.VerticalScrollPercent)).ToArray();
            return new(Program,browser,busy,parts.Length,list);
        }

        // Without input: nothing is clicked and no key goes out, but the person comes first here too.
        async Task<bool> Gently(Func<bool> work,CancellationToken token,int most=SurveyMs){
            await host.Checkpoint(token).ConfigureAwait(false);
            try{
                return await Task.Run(()=>{
                    RequireUnchanged();host.RequireReady();token.ThrowIfCancellationRequested();
                    return work();
                },token).WaitAsync(TimeSpan.FromMilliseconds(most),token).ConfigureAwait(false);
            }catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){return false;}
        }
        AutomationElement? Of(WayControl c)=>c.Id>=0 && c.Id<elements.Length?elements[c.Id]:null;

        public Task<bool> Show(WayControl c,CancellationToken token)=>Gently(()=>{
            if(Of(c) is not {} a)return false;
            var was=a.Current.BoundingRectangle;
            if(a.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var into))((ScrollItemPattern)into).ScrollIntoView();
            // Older windows scroll to the control that gets the keyboard.
            // Only kinds that do nothing else then: a radio button would be chosen.
            else if(c.Kind is "Button" or "Hyperlink" or "CheckBox" && a.Current.IsEnabled && a.Current.IsKeyboardFocusable)a.SetFocus();
            else return false;
            Thread.Sleep(120);
            return !a.Current.IsOffscreen || a.Current.BoundingRectangle!=was;
        // Some windows answer late although they have scrolled. The next look shows it.
        },token,900);

        public Task<bool> Page(int part,bool first,string name,CancellationToken token)=>Gently(()=>{
            if(part>=parts.Length)return false;
            // Many long lists make their items only while they scroll, and can be asked for one by name.
            if(first && parts[part].At.TryGetCurrentPattern(ItemContainerPattern.Pattern,out var holder) && ((ItemContainerPattern)holder).FindItemByProperty(null,AutomationElement.NameProperty,name) is {} item){
                if(item.TryGetCurrentPattern(VirtualizedItemPattern.Pattern,out var made))((VirtualizedItemPattern)made).Realize();
                if(item.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var into))((ScrollItemPattern)into).ScrollIntoView();
                return true;
            }
            var s=(ScrollPattern)parts[part].At.GetCurrentPattern(ScrollPattern.Pattern);
            if(first && s.Current.VerticalScrollPercent>0){s.SetScrollPercent(ScrollPattern.NoScroll,0);return true;}
            double was=s.Current.VerticalScrollPercent;
            if(was>=99.9)return false;
            s.ScrollVertical(ScrollAmount.LargeIncrement);
            Thread.Sleep(60);
            return true;
        },token);
        public Task Return(int part,CancellationToken token)=>Gently(()=>{
            if(part<parts.Length && parts[part].From>=0)((ScrollPattern)parts[part].At.GetCurrentPattern(ScrollPattern.Pattern)).SetScrollPercent(ScrollPattern.NoScroll,parts[part].From);
            return true;
        },token);

        public async Task<bool> Open(WayControl c,CancellationToken token){
            if(Of(c) is not {} a)return false;
            // Never something that could answer, change or send, whatever it unfolds.
            if(host.AskAll || LastingEffect(c.Name) && !Personal(c) || FastScope.Answer(c.Name))return false;
            Looking=Looked=true;
            try{
                if(c.Open==false && await Unfold(a,c,token).ConfigureAwait(false))return true;
                // It says that it unfolds, and did not. Only a button that is known to open a menu is pressed instead.
                if(c.Open==false && (c.Kind is not ("Button" or "MenuItem") || !DrewOrbit.Ways.Opener(c.Name)))return false;
                // A tab, or a "More" button that doesn't say that it unfolds: a press like any other.
                var step=new KnownStep(KnownDo.Press,[c.Name],c.Kind);
                var at=new FastSeen(SceneMatch.Unique,Rectangle.Intersect(c.Box,Bounds(active)),c.Name);
                return await May(step,at,token).ConfigureAwait(false)==FastMay.Go && await Act(step,at,token).ConfigureAwait(false);
            }finally{Looking=false;}
        }
        // The menu behind the picture of the account. Only when it says itself that it unfolds, and it is never pressed for this.
        // What is in it, such as "Sign out", has its own rules.
        static bool Personal(WayControl c)=>c.Open==false && (c.Kind is "Button" or "MenuItem" or "SplitButton") && account.IsMatch(c.Name.Trim());
        static readonly Regex account=new(@"^(?:(?:my|your|user|open) )?(?:account|profile|avatar)(?: (?:menu|options))?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        async Task<bool> Unfold(AutomationElement a,WayControl c,CancellationToken token){
            // "Format" alone would erase a disk, but not where it is a menu.
            if(FormatsDisk(c.Kind,c.Name) && Words(c.Name)!="format" || UnclearCommand(c.Kind,c.Name))return false;
            nint target=active;
            string text=LookText(c,target);
            if(host.Judge?.Invoke(new("click",c.Name,c.Kind,Program,Name(target))) is {} second && second!=FastMay.Go)return false;
            if(host.Refuse?.Invoke("click",c.Name,text) is {} limit)throw new FastStop(limit);
            using var clear=await host.Uncover(token).ConfigureAwait(false);
            bool done=await Gently(()=>{
                Check(target);
                if(!a.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p))return false;
                var fold=(ExpandCollapsePattern)p;
                if(!a.Current.IsEnabled || fold.Current.ExpandCollapseState==ExpandCollapseState.LeafNode)return false;
                fold.Expand();
                // Windows opens the menus of older programs with keys of its own.
                Typed();
                return true;
            },token).ConfigureAwait(false);
            if(!done)return false;
            for(int i=0;i<15 && await Folded(a,token).ConfigureAwait(false);i++)await Task.Delay(20,token).ConfigureAwait(false);
            if(await Folded(a,token).ConfigureAwait(false))return false;
            host.Did?.Invoke("look",c.Name,text);
            return true;
        }
        // An open menu of this program is a small window of its own.
        bool MenuInFront(){
            var w=GetForegroundWindow();
            if(!PopupOf(active,w))return false;
            var name=new System.Text.StringBuilder(120);GetClassName(w,name,name.Capacity);
            return System.Text.RegularExpressions.Regex.IsMatch(name.ToString(),"^#32768$|PopupWindowSiteBridge|Xaml_WindowedPopup|DropDown|Menu",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        // One that vanished when it opened, as some menus do, is not folded.
        Task<bool> Folded(AutomationElement a,CancellationToken token)=>Task.Run(()=>{
            try{return a.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p) && ((ExpandCollapsePattern)p).Current.ExpandCollapseState==ExpandCollapseState.Collapsed;}
            catch(Exception e) when(Passing(e)){return false;}
        },token).WaitAsync(TimeSpan.FromMilliseconds(ReadMs),token);
        static string LookText(WayControl c,nint target)=>"Look in "+c.Kind+" “"+c.Name+"” in "+Name(target);

        public async Task<bool> Close(WayControl c,CancellationToken token){
            // A "More" button that doesn't say whether it is open can stay as it is.
            if(c.Open==null || Of(c) is null)return true;
            return await Gently(()=>{
                var a=AutomationElement.FromHandle(active).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.NameProperty,c.Name),
                    new PropertyCondition(ExpandCollapsePattern.ExpandCollapseStateProperty,ExpandCollapseState.Expanded))).Cast<AutomationElement>().FirstOrDefault();
                if(a!=null && a.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var p)){
                    try{((ExpandCollapsePattern)p).Collapse();}catch(InvalidOperationException){}
                    Typed();
                }
                for(int i=0;i<10 && c.Kind=="MenuItem" && Popups().Length>0;i++)Thread.Sleep(20);
                // Only while a menu of this program is really open. Esc would otherwise close a dialog.
                if(c.Kind=="MenuItem" && Popups().Length>0 && MenuInFront()){
                    SendEscape(token);Typed();
                }
                return true;
            },token).ConfigureAwait(false);
        }

        public Task Clear(KnownStep filled,CancellationToken token)=>Gently(()=>{
            foreach(AutomationElement f in AutomationElement.FromHandle(active).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.NameProperty,filled.Name![0]))))
                if(f.TryGetCurrentPattern(ValuePattern.Pattern,out var v) && ((ValuePattern)v).Current is {IsReadOnly:false} now && now.Value==filled.Text)((ValuePattern)v).SetValue("");
            return true;
        },token);

        public async Task<string?> Front(WayControl c,CancellationToken token){
            string? name="";
            await Gently(()=>{
                var middle=new System.Windows.Point(c.Box.Left+c.Box.Width/2,c.Box.Top+c.Box.Height/2);
                nint top=GetAncestor(WindowFromPoint(new((int)middle.X,(int)middle.Y)),2);
                if(top!=active && top!=window){name=Name(top);return true;}
                var walker=TreeWalker.ControlViewWalker;
                var hit=AutomationElement.FromPoint(middle);
                for(int i=0;i<4 && hit!=null;i++,hit=walker.GetParent(hit))if(hit.Current.Name==c.Name){name=null;return true;}
                for(var a=AutomationElement.FromPoint(middle);a!=null && a.Current.NativeWindowHandle!=(int)active;a=walker.GetParent(a)){
                    var kind=a.Current.ControlType;
                    if(kind==ControlType.Document || kind==ControlType.Window && a.Current.NativeWindowHandle==(int)window)break;
                    if(!string.IsNullOrWhiteSpace(a.Current.Name))name=Clean(a.Current.Name,80);
                }
                return true;
            },token).ConfigureAwait(false);
            return name;
        }
    }
}
