using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop{
    // What the fast loop needs from the app. Measure is replaced only in tests.
    // Consent returns only after a yes. Saw, Refuse and Did keep the count of the whole job.
    internal sealed record FastHost(Func<CancellationToken,Task> Checkpoint,Action RequireReady,Func<CancellationToken,Task<IDisposable>> Uncover,Func<Activity>? Measure=null,
        Func<string,string,CancellationToken,Task>? Consent=null,Action<string>? Tell=null,Action<string>? Saw=null,Func<string,string,string,string?>? Refuse=null,Action<string,string,string>? Did=null,
        // The second check of what this step has to do with the request. And whether every step needs a question.
        Func<SecondCheck.Step,FastMay>? Judge=null,bool AskAll=false,
        // The one press of the job was judged by OnePress already: harmless, and all that was asked. The second check still counts.
        bool Clear=false);
    // The job has reached one of its own limits. The message is for the person.
    internal sealed class FastStop(string message):Exception(message);

    // One window for the fast loop. It reads names and places of controls through
    // Windows, takes no picture, and presses through the same checks as today.
    internal sealed partial class FastDesk:IFastWorld{
        const int CheckMs=7000;
        // Programs made with Qt need longer until a large window is read, such as the settings of VLC.
        int ReadMs=>slow??=Regex.IsMatch(ClassOf(window),@"^Qt\d+QWindow")?8000:1500;
        int? slow;
        // The kinds that the screen index reads, and text for what should appear.
        static readonly ControlType[] kinds=[ControlType.Button,ControlType.TabItem,ControlType.MenuItem,ControlType.Edit,ControlType.ComboBox,
            ControlType.ListItem,ControlType.TreeItem,ControlType.Hyperlink,ControlType.RadioButton,ControlType.CheckBox,ControlType.Text];
        sealed record Checked(KnownStep Step,FastSeen At,string Id,object? View,nint Window,string Text,bool Menu=false,AutomationElement? Above=null,ListItemLook? Folder=null);
        readonly nint window;
        readonly FastHost host;
        readonly Func<Activity> measure;
        readonly BoundedReader reader=new();
        Activity idle;
        Checked? ready;
        int personal;
        // The window that is used now: the one the job began in, or a dialog of it that is in front.
        nint active;
        internal Activity Idle=>idle;
        internal nint Active=>active;
        // Why the last reading or press did not work. For tests and the log.
        internal string Trouble{get;private set;}="";
        bool Passes(Exception e){if(!Passing(e))return false;Trouble=e.GetType().Name+": "+e.Message;return true;}

        internal static FastDesk? For(nint h,Activity idle,FastHost host)=>h!=0?new(h,idle,host):null;
        // Requests such as "click Library, then Photos", done without an AI model. Has its own switch.
        internal static readonly bool PressesOn=Environment.GetEnvironmentVariable("ORBIT_DIRECT_PRESSES")=="1";
        // Skills: steps that are written down beforehand.
        // On for the ones that were seen working in the real program. ORBIT_SKILLS=0 switches all of it off.
        internal static readonly bool SkillsOn=Environment.GetEnvironmentVariable("ORBIT_SKILLS")!="0";
        FastDesk(nint h,Activity since,FastHost app){menusToo=true;window=active=h;host=app;measure=app.Measure??Desktop.Measure;idle=since;}

        public Rectangle Area=>Bounds(window);
        public IDisposable Listen(Action<FastChange> changed)=>new FastWatch(window,changed);
        public Task Hold(CancellationToken token)=>host.Checkpoint(token);
        public string Title=>Name(active);
        public bool SameWindow(){
            var next=measure();
            // While a dialog opens or closes, for a moment no window is in front, or the dialog is there and not drawn yet.
            for(int i=0;(next.Window==0 || next.Window!=window && !IsWindowVisible(next.Window) && OwnerOf(next.Window)==window) && i<25;i++){Thread.Sleep(10);next=measure();}
            if(Volatile.Read(ref personal)>0){idle=next;Follow(next.Window);return true;}
            idle.RequireInput(next,false);
            return Follow(next.Window);
        }
        bool Follow(nint front){
            if(front==window || PopupOf(window,front)){active=window;return true;}
            // File Explorer's menus and hints keep the front for a while after they are gone. The window behind them is the one in use.
            if(!IsWindowVisible(front) && OwnerOf(front)==window && ClassOf(front)=="Microsoft.UI.Content.PopupWindowSiteBridge"){active=window;return true;}
            if(!DialogOf(window,front)){Trouble="In front: "+(front==0?"nothing":ClassOf(front)+" of "+OwnerOf(front).ToString("X")+", mine "+window.ToString("X")+(IsWindowVisible(front)?"":", hidden"));return false;}
            active=front;
            return true;
        }
        static string ClassOf(nint h){var kind=new System.Text.StringBuilder(120);GetClassName(h,kind,kind.Capacity);return kind.ToString();}
        // File Explorer and VLC open windows that belong to none of their others. Such a window only counts as the proof
        // that the step worked. Nothing is pressed in it.
        public bool Opened(string[] title){
            nint front=GetForegroundWindow();
            if(front==0 || front==window || !IsWindowVisible(front))return false;
            GetWindowThreadProcessId(window,out uint a);GetWindowThreadProcessId(front,out uint b);
            string now=" "+FastScope.Words(Name(front))+" ";
            // A program in Windows' own frame opens its dialogs from another process. They belong to the frame.
            return (a==b || OwnerOf(front)==window && ClassOf(window)=="ApplicationFrameWindow") && title.Any(t=>now.Contains(" "+FastScope.Words(t)+" ",StringComparison.Ordinal));
        }
        // VLC carries out what is chosen in a menu, and leaves the menu open in front of the window.
        public void CloseMenu(){
            if(Program!="vlc")return;
            Thread.Sleep(150);
            foreach(nint menu in OpenMenus(window))RequestClose(menu,0x10,0,0);
        }
        // The window at the end of the line of owners. GetAncestor skips owners of windows that are no pop-ups.
        internal static nint OwnerOf(nint h){
            for(int i=0;i<16 && GetWindow(h,4) is var next && next!=0;i++)h=next;
            return h;
        }
        [DllImport("user32.dll")] static extern nint GetWindow(nint h,uint which);
        // A window with a title bar that belongs to this one, such as "Create PivotTable".
        static bool DialogOf(nint owner,nint top){
            if(top==0 || !IsWindowVisible(top) || OwnerOf(top)!=owner)return false;
            GetWindowThreadProcessId(owner,out uint a);GetWindowThreadProcessId(top,out uint b);
            return a==b;
        }
        public IDisposable Person(string what){
            Interlocked.Increment(ref personal);host.Tell?.Invoke(what);
            return new Back(this);
        }
        sealed class Back(FastDesk desk):IDisposable{public void Dispose(){desk.idle=desk.measure();Interlocked.Decrement(ref desk.personal);}}
        public async Task Consent(string question,string button,CancellationToken token){
            if(host.Consent==null)throw new FastStop("That step needs a question that I can’t ask here.");
            await host.Consent(question,button,token).ConfigureAwait(false);
            idle=measure();
        }

        public bool Web=>Browser(active);
        // The last look, when it was at everything in the window.
        (nint Window,Seen Seen)? last;
        public FastSeen Also(FastTarget target)=>last is {} l && l.Window==active && !target.Starts && target.Role.Length==0 && target.In.Length==0?Sought(l.Seen,target):new(SceneMatch.Stale);
        // The reading behind a plan, also when another look at this window made it.
        internal FastScreen From(FastScreen screen){if(screen.Read is ValueTuple<nint,Seen> r && r.Item1==active)last=r;return screen;}
        public Task<bool> Anywhere(string name,CancellationToken token)=>Named(name,token);
        List<string>? was;
        public async Task<bool> Differs(CancellationToken token){
            if(was==null)return false;
            try{return await reader.TryRead(stop=>Read(stop,null,null),TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false) is {} now && !now.Names.Order(StringComparer.Ordinal).SequenceEqual(was);}
            catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){return false;}
        }
        public async Task<FastSeen> Glance(FastTarget target,CancellationToken token){
            if(Also(target) is not {Match:SceneMatch.Unique} at)return new(SceneMatch.Stale);
            try{
                return await reader.TryRead(stop=>(object)Is(stop,at),TimeSpan.FromMilliseconds(300),token).ConfigureAwait(false) is true?at:new(SceneMatch.Stale);
            }catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){return new(SceneMatch.Stale);}
        }
        // What is in the middle of that place, or what it is part of, has this name and fills the place.
        static bool Is(CancellationToken stop,FastSeen at){
            var a=AutomationElement.FromPoint(new(at.Box.Left+at.Box.Width/2,at.Box.Top+at.Box.Height/2));
            for(int i=0;i<4 && a!=null;i++,a=TreeWalker.ControlViewWalker.GetParent(a)){
                stop.ThrowIfCancellationRequested();
                var c=a.Current;var r=c.BoundingRectangle;
                if(!r.IsEmpty && c.ControlType!=ControlType.Text && c.IsEnabled && Same(Clean(c.Name??"",300),at.Label))
                    return at.Box==Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
            }
            return false;
        }
        public async Task<FastSeen> Find(FastTarget target,CancellationToken token){
            Seen? seen=null;last=null;nint where=active;
            try{seen=await reader.TryRead(stop=>Read(stop,target,null),TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false);}
            catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){}
            if(seen==null)return new(SceneMatch.Stale);
            if(seen.Controls.Count==0 && target.Role.Length>0 && target!=scrolled){
                // It may be further down the page. It is brought into view once, and then looked for again.
                scrolled=target;
                try{await reader.TryRead(stop=>IntoView(stop,target),TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false);}
                catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){}
            }
            if(target.Role.Length==0 && target.In.Length==0)last=(where,seen);
            return Sought(seen,target);
        }
        FastSeen Sought(Seen seen,FastTarget target){
            var names=target.Starts?seen.Names.Where(n=>target.Names.Any(t=>Begins(n,t))).Distinct():target.Names;
            return FastSeen.Join(names.Select(n=>{
                var f=seen.Index.Find(Words(n),seen.Area,Mine);
                return new FastSeen(f.Match,f.Box,f.Match==SceneMatch.Unique?seen.Controls.FirstOrDefault(c=>Rectangle.Intersect(c.Box,seen.Area)==f.Box && Same(c.Name,n)).Name??n:"");
            }).ToArray());
        }
        FastTarget? scrolled;
        // Only the program's own way to bring one control into view, and only when it is certain which one.
        object IntoView(CancellationToken stop,FastTarget target){
            var types=KnownSteps.Kinds(target.Role).Select(Kind).OfType<ControlType>().Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray();
            var names=target.Names.Select(n=>(Condition)new PropertyCondition(AutomationElement.NameProperty,n,PropertyConditionFlags.IgnoreCase)).ToArray();
            if(types.Length==0 || target.In.Length>0 || target.Starts)return target;
            var found=AutomationElement.FromHandle(active).FindAll(TreeScope.Descendants,new AndCondition(types.Length==1?types[0]:new OrCondition(types),
                names.Length==1?names[0]:new OrCondition(names),new PropertyCondition(AutomationElement.IsOffscreenProperty,true),new PropertyCondition(AutomationElement.IsScrollItemPatternAvailableProperty,true)));
            stop.ThrowIfCancellationRequested();
            if(found.Count is 1 or 2 && found[0].TryGetCurrentPattern(ScrollItemPattern.Pattern,out var scroll))((ScrollItemPattern)scroll).ScrollIntoView();
            return target;
        }
        // The same words in the control's own name, so that "Anna" is not "Annabel".
        static bool Begins(string name,string start)=>(Words(name)+" ").StartsWith(Words(start)+" ",StringComparison.Ordinal);
        static bool Same(string name,string said)=>Words(name)==Words(said) || ControlName(name)==ControlName(said) || Aliases(name).Contains(Words(said));
        sealed record Seen(Rectangle Area,SceneIndex Index,List<string> Names,List<(string Name,Rectangle Box)> Controls);
        // For the planner: the controls that are there now. Null when they could not be read.
        internal async Task<FastScreen?> Screen(CancellationToken token){
            if(!SameWindow())return null;
            var found=new List<FastControl>();nint where=active;Seen? seen;last=null;
            // A restless window can lose a control while it is read. Then it is read once more.
            for(int i=0;;i++){
                found.Clear();
                try{seen=await reader.TryRead(stop=>Read(stop,null,found),TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false);if(seen==null)return null;break;}
                catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){if(i>0 || !SameWindow())return null;}
            }
            last=(where,seen);
            return new(Program,Name(active),found,Named){Read=(where,seen)};
        }
        // Not knowing counts as yes, so the request takes the ordinary way.
        async Task<bool> Named(string name,CancellationToken token){
            nint at=active;
            try{
                return await reader.TryRead(stop=>(object)(AutomationElement.FromHandle(at).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name,PropertyConditionFlags.IgnoreCase))!=null),
                    TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false) is not false;
            }catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){return true;}
        }
        string Program{get{GetWindowThreadProcessId(window,out uint pid);return ProcessName(pid);}}
        // A control can vanish while it is read.
        static bool Passing(Exception e)=>e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException;
        bool Mine(Point p){
            var top=GetAncestor(WindowFromPoint(p),2);
            if(top==active || PopupOf(window,top) || PopupOf(active,top) || wide && small.Contains(top))return true;
            // Godview's own bar moves aside before a press.
            GetWindowThreadProcessId(top,out uint pid);
            return pid==Environment.ProcessId;
        }
        // Programs with new Windows controls show the explanation of a button in a window of its own.
        public bool OnlyTip(){
            nint newest=0;
            EnumWindows((w,_)=>{if(PopupOf(window,w) || PopupOf(active,w))newest=w;return newest==0;},IntPtr.Zero);
            return newest!=0 && TipOnly(newest);
        }
        // A small window that holds an explanation, and nothing that can be pressed.
        internal static bool TipOnly(nint h){
            bool Look(out bool only)=>InTime.Ask(h,500,()=>{
                var tip=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ToolTip);
                var inside=AutomationElement.FromHandle(h);
                return inside.FindFirst(TreeScope.Subtree,tip)!=null && inside.FindFirst(TreeScope.Descendants,new OrCondition(
                    new[]{ControlType.Button,ControlType.MenuItem,ControlType.Edit,ControlType.ListItem,ControlType.CheckBox,ControlType.Hyperlink}.Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray()))==null;
            },out only);
            try{return Look(out bool only) && only;}catch(AggregateException){return false;}
        }
        // The menus and small panels of this window that are open now, without explanations.
        Rectangle[] OpenOver(){
            var open=new List<nint>();
            EnumWindows((w,_)=>{if(PopupOf(window,w) || PopupOf(active,w))open.Add(w);return open.Count<12;},IntPtr.Zero);
            return open.Where(w=>!TipOnly(w)).Select(Bounds).ToArray();
        }
        // A menu can reach past the edge of the window that opened it.
        static Rectangle WithMenus(nint owner,Rectangle area){
            int seen=0;
            EnumWindows((w,_)=>{
                if(PopupOf(owner,w)){area=Rectangle.Union(area,Bounds(w));seen++;}
                return seen<12;
            },IntPtr.Zero);
            return area;
        }
        // Reads names and places. A target narrows it to its kind and group.
        Seen Read(CancellationToken stop,FastTarget? target,List<FastControl>? list){
            nint window=active;
            if(!Viewable(window))throw Error("The window is not available.");
            var area=Bounds(window);
            var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty})cache.Add(p);
            if(target?.Switch==true)cache.Add(AutomationElement.IsTogglePatternAvailableProperty);
            var switches=new List<Rectangle>();
            // Windows takes no "any of" with a single kind in it.
            var types=(target is {Role.Length:>0}?KnownSteps.Kinds(target.Role).Select(Kind).OfType<ControlType>():kinds).Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray();
            // Tab strips are noticed on the way. Looking for them alone reads the whole window once more, and older windows are slow.
            bool tabs=target==null || target.Role is "" or "TabItem",strip=false;
            if(tabs)types=[..types,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Tab)];
            var filter=new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                new PropertyCondition(AutomationElement.IsEnabledProperty,true),new PropertyCondition(AutomationElement.IsPasswordProperty,false),
                types.Length==1?types[0]:new OrCondition(types));
            var controls=new List<(string,string,Rectangle)>();
            var text=new List<SceneWord[]>();
            // Found before the cache is on. What comes from inside it can only be read, not searched.
            var roots=new List<AutomationElement>{AutomationElement.FromHandle(window)};
            Around(roots);
            if(target is {In.Length:>0})
                roots=roots[0].FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.NameProperty,target.In,PropertyConditionFlags.IgnoreCase),
                    new PropertyCondition(AutomationElement.IsOffscreenProperty,false))).Cast<AutomationElement>().ToList();
            // Programs made with Qt answer slowly for a whole window. Their menu entries are in the menu bar and in the open menus.
            if(target is {Role:"MenuItem",In.Length:0} && roots.Count>0 && Regex.IsMatch(ClassOf(window),@"^Qt\d+QWindow")){
                var bars=roots[0].FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuBar)).Cast<AutomationElement>().Concat(roots.Skip(1))
                    .Concat(OpenMenus(window).Select(AutomationElement.FromHandle)).ToList();
                using(cache.Activate())foreach(AutomationElement a in bars.SelectMany(bar=>bar.FindAll(TreeScope.Descendants,filter).Cast<AutomationElement>()))Take(a);
                if(controls.Any(c=>target.Names.Any(n=>target.Starts?Begins(c.Item1,n):Same(c.Item1,n))))roots.Clear();
                else controls.Clear();
            }
            using(cache.Activate())
                foreach(AutomationElement a in roots.SelectMany(root=>root.FindAll(TreeScope.Descendants,filter).Cast<AutomationElement>()))Take(a);
            if(wide && small.Length>0 && !Browser(window)){
                var parts=filter.GetConditions();
                var away=new AndCondition([new PropertyCondition(AutomationElement.IsOffscreenProperty,true),..parts.Skip(1)]);
                using(cache.Activate())foreach(AutomationElement a in roots.SelectMany(root=>root.FindAll(TreeScope.Descendants,away).Cast<AutomationElement>()).Take(200))
                    if(a.Cached.ControlType!=ControlType.Text && Peeks(Clean(a.Cached.Name??"",300),a.Cached.BoundingRectangle))Take(a);
            }
            // A menu can be listed under its window and on its own.
            controls=controls.Distinct().ToList();
            if(strip){
                // Some tab strips give a search only their first tab. The rest is read from the end.
                var strips=roots.SelectMany(root=>root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Tab)).Cast<AutomationElement>().Take(10)).ToList();
                var each=new CacheRequest();
                foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.BoundingRectangleProperty,AutomationElement.IsEnabledProperty,AutomationElement.IsOffscreenProperty})each.Add(p);
                var walker=TreeWalker.ControlViewWalker;
                foreach(var row in strips){
                    int n=0;
                    for(var a=walker.GetLastChild(row,each);a!=null && n++<60 && a.Cached.ControlType==ControlType.TabItem;a=walker.GetPreviousSibling(a,each)){
                        var r=a.Cached.BoundingRectangle;
                        // The first one that the search gave already: so it gave the others too.
                        if(controls.Any(c=>c.Item2=="TabItem" && c.Item1==Clean(a.Cached.Name??"",300) && c.Item3.Contains((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2))))break;
                        if(a.Cached.IsEnabled && !a.Cached.IsOffscreen)Take(a);
                    }
                }
            }
            void Take(AutomationElement a){
                    stop.ThrowIfCancellationRequested();
                    var c=a.Cached;var r=c.BoundingRectangle;
                    if(tabs && c.ControlType==ControlType.Tab){strip=true;return;}
                    if(string.IsNullOrWhiteSpace(c.Name) || r.IsEmpty || r.Width<2 || r.Height<2)return;
                    string name=Clean(c.Name,300);
                    var box=Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
                    if(c.ControlType==ControlType.Text && target?.Role!="Text")text.Add(name.Split(' ').Select(w=>new SceneWord(w,box)).ToArray());
                    else{
                        string kind=c.ControlType.ProgrammaticName.Replace("ControlType.","");
                        if(target?.Switch==true && a.GetCachedPropertyValue(AutomationElement.IsTogglePatternAvailableProperty) is true)switches.Add(box);
                        controls.Add((name,kind,box));list?.Add(new(name,kind));
                    }
                }
            if(Bounds(window)!=area)throw Error("The window moved.");
            if(target is {Role.Length:>0})
                controls=KnownSteps.Meant(target.Role,controls.Where(c=>target.Names.Any(n=>target.Starts?Begins(c.Item1,n):Same(c.Item1,n))).ToArray(),c=>c.Item2,target.In.Length>0?null:c=>c.Item3).ToList();
            // A row in Settings and the switch in it can have the same name. Only one of them can be turned on.
            if(target?.Switch==true && controls.Count>1 && controls.Where(c=>switches.Contains(c.Item3)).ToList() is {Count:>0} real)controls=real;
            // "Details" is not "Details pane" when both are there.
            if(target is {Role.Length:>0,Starts:false} && controls.Count>1 && controls.Where(c=>target.Names.Any(n=>Words(c.Item1)==Words(n))).ToList() is {Count:>0} same)controls=same;
            // An open menu or panel is in front. "Properties" in it is meant, not the one in the window behind it.
            if(target is {Role.Length:>0,In.Length:0} && controls.Count>1){
                var open=OpenOver();
                if(controls.Where(c=>open.Any(o=>o.Contains(c.Item3))).DistinctBy(c=>c.Item3).ToList() is {Count:1} front)controls=front;
            }
            var index=new SceneIndex(name=>[Words(name),ControlName(name),..Aliases(name)]);
            var scope=WithMenus(window,area);
            index.PublishControls(scope,0,controls);
            index.PublishText(scope,0,text);
            return new(scope,index,controls.Select(c=>c.Item1).ToList(),controls.Select(c=>(c.Item1,c.Item3)).ToList());
        }
        static ControlType? Kind(string role)=>typeof(ControlType).GetField(role,System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static)?.GetValue(null) as ControlType;

        // By name alone. Read again from the control itself at every step.
        public FastMay Expected(KnownStep step)=>Least(Named(step));
        FastMay Least(FastMay may)=>host.AskAll && may==FastMay.Go?FastMay.Ask:may;
        // The stricter of today's rules and the second check.
        FastMay Both(FastMay may,SecondCheck.Step facts){
            may=Least(may);
            return host.Judge?.Invoke(facts) is {} second && may!=FastMay.Lost && second>may?second:may;
        }
        // The control itself: one of the listed names, and not inside a page.
        bool OnlyShows(nint target,Item item){
            string program=Program;
            if(!ShowsOnly.Named(program,item.Kind,item.Element.Current.Name,Name(target)))return false;
            if(program is not ("chrome" or "firefox"))return true;
            var up=item.Element;
            for(int i=0;i<60;i++){
                if(up.Current.ControlType==ControlType.Document)return false;
                up=TreeWalker.RawViewWalker.GetParent(up);
                if(up==null || Automation.Compare(up,AutomationElement.RootElement))return true;
            }
            return false;
        }
        FastMay Named(KnownStep step){
            if(step.Do==KnownDo.Key)return OwnKey(step.Key)?FastMay.Go:KeyRule(step.Key);
            string name=step.Name?.FirstOrDefault()??"";
            if(step.Do==KnownDo.Fill)return FastMay.Go; // Judged at the field.
            if(host.Clear && step.Do is (KnownDo.Press or KnownDo.Set))return FastMay.Go;
            if(LastingEffect(name) && !FastScope.Answer(name) || FormatsDisk(step.Role,name) || UnclearCommand(step.Role,name))return FastMay.Person;
            if(step.Do!=KnownDo.Right && ShowsOnly.Named(Program,step.Role,name,null))return FastMay.Go;
            return step.Do is KnownDo.Press or KnownDo.Set && OrdinaryClick(step.Role,name,"click "+name,false,step.Do==KnownDo.Set)?FastMay.Go:FastMay.Ask;
        }
        // In a browser these only open a list, a window or a box, find the next match, move a tab or bring back a closed one.
        // Going back, forward or home is not here: words typed into the page would be lost.
        // Kept: the browser takes it before any page. Bar: a page such as an online spreadsheet can catch it, so the keyboard
        // goes to the address bar first. Find: belongs to the find bar, and only counts while the keyboard is there.
        internal enum BrowserKeyKind{None,Kept,Bar,Find}
        internal static BrowserKeyKind BrowserKey(string program,string key)=>program is not ("chrome" or "msedge" or "firefox" or "brave" or "vivaldi" or "opera")?BrowserKeyKind.None:key switch{
            "Ctrl+N" or "Ctrl+Shift+T" or "F12"=>BrowserKeyKind.Kept,
            "Ctrl+H" or "Ctrl+J" or "Ctrl+O" or "Ctrl+S" or "Ctrl+D" or "Ctrl+Shift+O" or "Ctrl+Shift+D" or "Ctrl+Shift+M" or "Ctrl+Shift+PageUp" or "Ctrl+Shift+PageDown" or "F7" or "Alt+F"=>BrowserKeyKind.Bar,
            "Ctrl+G" or "Ctrl+Shift+G" or "F3"=>BrowserKeyKind.Find,
            // Firefox only: mute the tab, page details, reader view, all history, tab search. None of them loses anything.
            "Ctrl+M" or "Ctrl+I" or "F9" or "Ctrl+Shift+H" or "Ctrl+Shift+A" when program=="firefox"=>BrowserKeyKind.Bar,
            _=>BrowserKeyKind.None};
        // The page would get the key. From then on it is asked about, as any other key.
        bool pageHasKeys;
        // The keyboard is in the browser's own bars, not in the page.
        static bool InBrowserBar(nint h){
            var f=AutomationElement.FocusedElement;
            GetWindowThreadProcessId(h,out uint pid);
            if(f==null || f.Current.ProcessId!=pid || GetForegroundWindow()!=h || f.Current.ControlType!=ControlType.Edit && f.Current.ControlType!=ControlType.ComboBox)return false;
            for(int i=0;f!=null && i<40;i++,f=TreeWalker.RawViewWalker.GetParent(f)){
                if(f.Current.ControlType==ControlType.Document)return false;
                if(f.Current.NativeWindowHandle==(int)h)return true;
            }
            return false;
        }
        // The address bar and the page under it. It never looks inside a page or a tab, so a long page takes no longer.
        static (AutomationElement? Page,AutomationElement? Bar) BrowserParts(nint h){
            var want=new CacheRequest{TreeScope=TreeScope.Element|TreeScope.Children};
            foreach(var p in new[]{AutomationElement.ControlTypeProperty,AutomationElement.IsOffscreenProperty})want.Add(p);
            var pages=new List<AutomationElement>();var fields=new List<AutomationElement>();
            var left=new Queue<AutomationElement>([AutomationElement.FromHandle(h)]);
            for(int i=0;left.Count>0 && i<300;i++)
                foreach(AutomationElement a in left.Dequeue().GetUpdatedCache(want).CachedChildren){
                    var kind=a.Cached.ControlType;
                    if(kind==ControlType.Document){if(!a.Cached.IsOffscreen)pages.Add(a);}
                    else if(kind==ControlType.Edit || kind==ControlType.ComboBox){if(!a.Cached.IsOffscreen)fields.Add(a);}
                    else if(kind!=ControlType.TabItem && kind!=ControlType.Text && kind!=ControlType.Image)left.Enqueue(a);
                }
            foreach(var bar in fields)foreach(var page in pages)if(AddressField(h,page,bar,false))return (page,bar);
            return (null,null);
        }
        static bool ToAddressBar(nint h,CancellationToken token){
            if(InBrowserBar(h))return true;
            // Any page counts here, also a file or one of the browser's own.
            var (page,bar)=BrowserParts(h);
            if(bar==null){
                page=MainDocument(AutomationElement.FromHandle(h));
                if(page==null)return false;
                bar=AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,new AndCondition(new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ComboBox)),
                    new PropertyCondition(AutomationElement.IsOffscreenProperty,false))).Cast<AutomationElement>().FirstOrDefault(e=>AddressField(h,page,e,false));
            }
            if(bar==null || page==null)return false;
            token.ThrowIfCancellationRequested();RequireFocus(h);
            bar.SetFocus();
            for(int i=0;i<15;i++){
                token.ThrowIfCancellationRequested();
                // It was looked at a moment ago. Only the keyboard has moved since.
                if(ExactFocus(bar) && InBrowserBar(h))return true;
                Thread.Sleep(20);
            }
            return false;
        }
        // VLC: these open a window to choose something in, or show and hide a part of the window. None of them plays, saves or loses anything.
        internal static bool OpensOnly(string program,string key)=>program=="vlc" && (key is "Ctrl+O" or "Ctrl+Shift+O" or "Ctrl+D" or "Ctrl+N" or "Ctrl+R" or "Ctrl+E" or "Ctrl+J" or "Ctrl+M" or "Ctrl+H");
        // VLC's own keys for speed, jumping, size and full screen. Playing goes on, and the next press takes it back.
        internal static bool PlaysOnly(string program,string key)=>program=="vlc" && (key is "Plus" or "Minus" or "NumPlus" or "LeftBracket" or "RightBracket" or "Alt+Left" or "Alt+Right" or "F" or "O" or "Alt+1" or "Alt+2" or "Alt+3" or "Alt+4");
        // Keys that only move, look, open a panel or change how text looks.
        // A whole task that was judged by what it does (Untried.cs). In a browser the same key can belong to the page or to the browser.
        bool OwnKey(string key)=>host.Clear && KeyIsOwn(Program,key);
        internal static bool KeyIsOwn(string program,string key)=>program is not ("" or "chrome" or "msedge" or "firefox" or "brave" or "vivaldi" or "opera" or "explorer") && key is not ("Enter" or "Space" or "Delete");
        FastMay KeyRule(string key)=>OpensOnly(Program,key) || PlaysOnly(Program,key) || BrowserKey(Program,key) is var kind && (kind==BrowserKeyKind.Kept || kind!=BrowserKeyKind.None && !pageHasKeys) || Regex.IsMatch(key,@"^(?:(?:Ctrl\+)?(?:Home|End|Up|Down|Left|Right|PageUp|PageDown)|Tab|Shift\+Tab|Esc|Alt|F(?:1|5|6|11)|Shift\+F5|Ctrl\+(?:F|L|T|K|B|I|U|[0-9]|Plus|Minus|Tab)|Ctrl\+Shift\+B|Alt\+(?:Up|Down))$",RegexOptions.CultureInvariant)?FastMay.Go:FastMay.Ask;

        // Today's own reading has to find the same control in the same place, and today's rules judge it.
        public async Task<FastMay> May(KnownStep step,FastSeen at,CancellationToken token){
            ready=null;
            bool key=step.Do==KnownDo.Key;
            string purpose="click "+at.Label;nint target=active;
            try{
                return await Task.Run(()=>{
                    string tree=InspectFor(target,purpose,out var seen,token);
                    host.Saw?.Invoke(tree);
                    token.ThrowIfCancellationRequested();
                    if(key){
                        ready=new(step,at,"",null,target,"Press "+step.Key+" in "+Name(target));
                        // These press the main button of a dialog. When one there deletes or sends, the person does it.
                        bool risky=step.Key is "Enter" or "Space" && target!=window && current?.Items.Any(i=>i.Kind is "Button" or "SplitButton" && LastingEffect(Shown(i)))==true;
                        return Both(risky?FastMay.Person:OwnKey(step.Key)?FastMay.Go:KeyRule(step.Key),new("key",step.Key,"",Program,Name(target)));
                    }
                    // The person's own words are looked up the way they are today. A known step also says the kind.
                    string id=step.Role.Length==0?DirectClick(target,purpose):Number(step,at);
                    if((id.Length==0 || step.Role!="MenuItem") && Above(step,at) is {} above && (id.Length==0 || above.Current.ControlType!=ControlType.MenuItem)){
                        string called=above.Current.ControlType.ProgrammaticName.Replace("ControlType.","");
                        ready=new(step,at,"",null,target,"Click "+called+" “"+at.Label+"” in "+Name(target),true,above);
                        return Both(LastingEffect(at.Label) && !FastScope.Answer(at.Label) || FormatsDisk(called,at.Label) || UnclearCommand(called,at.Label)?FastMay.Person:
                            OrdinaryClick(called,at.Label,purpose)?FastMay.Go:FastMay.Ask,new("click",at.Label,called,Program,Name(target)));
                    }
                    if(!int.TryParse(id,out int number) || current is not {} view || view.Window!=target || number<1 || number>view.Items.Count)return FastMay.Lost;
                    var item=view.Items[number-1];
                    if(!item.Rect.Contains(at.Box.Left+at.Box.Width/2,at.Box.Top+at.Box.Height/2))return FastMay.Lost;
                    if(step.Do is KnownDo.Double or KnownDo.Right){
                        string act=step.Do==KnownDo.Double?"double":"right",goal=(act=="double"?"double-click ":"right-click ")+at.Label;
                        var verdict=JudgeMouse(target,act,id,"",goal,MouseWords.Read(goal));
                        ready=new(step,at,id,seen.View,target,DescribeMouse(target,act,id,""));
                        bool shows=act=="double" && OnlyShows(target,item);
                        return Both(verdict.Refuse!=null?FastMay.Person:verdict.Auto || shows?FastMay.Go:FastMay.Ask,Facts(target,act,id));
                    }
                    ready=new(step,at,id,seen.View,target,Describe(target,"click",id,0,0),item.Kind=="MenuItem",Folder:step.Do==KnownDo.Press && item.Kind=="TreeItem"?Folder(target,item):null);
                    if(step.Do==KnownDo.Fill)return Both(MayFill(view,item,step.Text),Facts(target,"type",step.Text));
                    string label=Shown(item);
                    // An answer such as OK can be agreed to. What changes, sends or removes something is the person's.
                    return Both(host.Clear && step.Name?.Contains(label)==true || Desktop.Automatic(target,"click",id,purpose,said:"") || OnlyShows(target,item)?FastMay.Go:
                        LastingEffect(label) && !FastScope.Answer(label) || FormatsDisk(item.Kind,label) || UnclearCommand(item.Kind,label)?FastMay.Person:FastMay.Ask,Facts(target,"click",id));
                },token).WaitAsync(TimeSpan.FromMilliseconds(CheckMs),token).ConfigureAwait(false);
            }catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){ready=null;return FastMay.Lost;}
        }
        // In File Explorer's list of folders, choosing one marks it and shows nothing. It is opened the way ListItemOpen.cs does it.
        static ListItemLook? Folder(nint h,Item item)=>AutomationClass(h)=="CabinetWClass" && ProcessName((uint)item.Element.Current.ProcessId)=="explorer"?
            new(){Window=h,Title=Desktop.Name(h),File=Shown(item),Label=(item.Element.Current.Name??"").Trim(),Element=item.Element,Tree=true,Explorer=true}:null;
        static FastMay MayFill(View view,Item item,string words){
            var c=item.Element.Current;
            if(c.IsPassword || !c.IsEnabled || c.IsOffscreen)return FastMay.Person;
            // Windows calls the search box of its Settings "CommandSearchTextBox". It finds settings and runs nothing.
            string process=ProcessName(view.Pid),id=ProcessName((uint)c.ProcessId)=="systemsettings" && c.AutomationId=="CommandSearchTextBox"?"":c.AutomationId;
            return OrdinaryField(process,item.Label,item.Label+" "+c.HelpText+" "+id,words)?FastMay.Go:FastMay.Person;
        }
        static bool Switchable(AutomationElement a)=>a.TryGetCurrentPattern(TogglePattern.Pattern,out _);
        static string Number(KnownStep step,FastSeen at){
            var middle=new System.Windows.Point(at.Box.Left+at.Box.Width/2,at.Box.Top+at.Box.Height/2);
            var fits=current?.Items.Select((item,i)=>(item,i)).Where(x=>KnownSteps.Kinds(step.Role).Contains(x.item.Kind) && x.item.Rect.Contains(middle) && Same(x.item.Full.Length>0?x.item.Full:x.item.Label,at.Label)).ToArray();
            if(step.Do==KnownDo.Set && fits is {Length:>1} && fits.Where(x=>Switchable(x.item.Element)).ToArray() is {Length:>0} real)fits=real;
            fits=KnownSteps.Meant(step.Role,fits??[],x=>x.item.Kind);
            // VLC lists its menus twice while a video plays. The same name, kind and place is the same control.
            fits=fits.DistinctBy(x=>(x.item.Kind,x.item.Label,x.item.Full,x.item.Rect)).ToArray();
            return fits is {Length:1}?(fits[0].i+1).ToString():"";
        }

        public async Task<(bool? On,string? Text)> State(KnownStep step,FastSeen at,CancellationToken token){
            nint target=active;
            try{
                return await Task.Run<(bool?,string?)>(()=>{
                    if(Kind(step.Role) is not {} kind)return (null,null);
                    var here=AutomationElement.FromHandle(target).FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,kind),
                        new PropertyCondition(AutomationElement.NameProperty,at.Label),new PropertyCondition(AutomationElement.IsPasswordProperty,false))).Cast<AutomationElement>()
                        .Where(a=>a.Current.BoundingRectangle is {IsEmpty:false} r && r.Contains(at.Box.Left+at.Box.Width/2,at.Box.Top+at.Box.Height/2)).ToArray();
                    if(step.Do==KnownDo.Set && here.Length>1 && here.Where(Switchable).ToArray() is {Length:>0} real)here=real;
                    if(here.Length!=1)return (null,null);
                    bool? on=here[0].TryGetCurrentPattern(TogglePattern.Pattern,out var toggle)?((TogglePattern)toggle).Current.ToggleState switch{ToggleState.On=>true,ToggleState.Off=>false,_=>null}:
                        here[0].TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pick)?((SelectionItemPattern)pick).Current.IsSelected:null;
                    return (on,step.Do==KnownDo.Fill?Written(here[0]):null);
                },token).WaitAsync(TimeSpan.FromMilliseconds(ReadMs),token).ConfigureAwait(false);
            }catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){return (null,null);}
        }

        public async Task<bool> Act(KnownStep step,FastSeen at,CancellationToken token){
            var target=ready;ready=null;
            was=last is {} l && l.Window==active?l.Seen.Names.Order(StringComparer.Ordinal).ToList():null;
            if(target==null || !ReferenceEquals(target.Step,step) || target.At!=at || target.Window!=active)return false;
            string act=step.Do switch{KnownDo.Key=>"key",KnownDo.Fill=>"type",KnownDo.Double=>"double",KnownDo.Right=>"right",_=>"click"};
            if(host.Refuse?.Invoke(act,step.Do==KnownDo.Key?step.Key:at.Label,target.Text) is {} limit)throw new FastStop(limit);
            bool near=false,sent=false,mouse=step.Do is KnownDo.Double or KnownDo.Right;
            using var clear=await host.Uncover(token).ConfigureAwait(false);
            await host.Checkpoint(token).ConfigureAwait(false);
            void Gate(bool dispatched){
                if(!dispatched){
                    RequireUnchanged();
                    if(active!=target.Window)throw Error("The window changed. I stopped.");
                    host.RequireReady();near=true;
                }else{
                    sent=true;
                    // Windows opens the menus of older programs with keys of its own.
                    if(step.Do is KnownDo.Key or KnownDo.Fill || target.Menu)Typed();
                    else idle.RequireInput(measure(),true);
                }
            }
            try{
                await Task.Run(()=>{
                    RequireUnchanged();
                    if(step.Do==KnownDo.Key){
                        var kind=pageHasKeys?BrowserKeyKind.None:BrowserKey(Program,step.Key);
                        bool bar=false;
                        if(kind==BrowserKeyKind.Bar)try{bar=ToAddressBar(target.Window,token);}catch(Exception e) when(!token.IsCancellationRequested && Passes(e)){}
                        if(kind==BrowserKeyKind.Bar && !bar || kind==BrowserKeyKind.Find && !InBrowserBar(target.Window)){
                            pageHasKeys=true;throw Error("The page would get that key.");
                        }
                        // Looked at once more in the last moment.
                        PressKey(target.Window,step.Key,kind is BrowserKeyKind.Bar or BrowserKeyKind.Find?sent=>{
                            if(!sent && !InBrowserBar(target.Window)){pageHasKeys=true;throw Error("The page would get that key.");}
                            Gate(sent);
                        }:Gate,token);
                    }
                    else if(step.Do is KnownDo.Double or KnownDo.Right)MouseAct(target.Window,act,target.Id,"",token,Gate,target.View,host.RequireReady);
                    else if(step.Do==KnownDo.Press && target.Menu && target.Above==null && SubmenuNeedsMouse(target.Window,target.Id)){
                        mouse=true;OpenSubmenu(target.Window,target.Id,token,Gate,target.View,host.RequireReady);
                    }
                    else if(target.Above!=null){
                        // Still the same one at the same place, right before it is chosen.
                        if(Above(step,at) is not {} still || !Automation.Compare(still,target.Above))throw Error("That control moved or changed, so I stopped.");
                        Gate(false);token.ThrowIfCancellationRequested();
                        Choose(still);Gate(true);
                    }
                    else if(target.Folder is {} folder){
                        // Its Enter is a key of ours, like the ones above.
                        string told=OpenListItem(folder,token,()=>{RequireUnchanged();if(active!=target.Window)throw Error("The window changed. I stopped.");host.RequireReady();},()=>{near=sent=true;Typed();});
                        if(!sent)throw Error(told);
                        if(!told.StartsWith("Opened “",StringComparison.Ordinal)){host.Did?.Invoke(act,at.Label,target.Text);throw new FastStop(told);}
                    }
                    else{
                        // Ctrl+F already puts the keyboard in the field. Then a click adds nothing, and the bar may still be sliding in.
                        if(step.Do!=KnownDo.Fill || !HasKeyboard(target.Window,at))Execute(target.Window,"click",target.Id,0,0,token,true,null,Gate,target.View);
                        if(step.Do==KnownDo.Fill)Write(target.Window,at,step.Text,Gate,token);
                    }
                },token).ConfigureAwait(false);
            }
            // Refused before input was near, so nothing was sent.
            catch(Exception e) when(!near && !token.IsCancellationRequested && Passes(e)){return false;}
            // Stopped right after it was sent. What was done is still said.
            catch(Exception) when(sent && token.IsCancellationRequested){
                host.Did?.Invoke(Looking?"look":act,step.Do==KnownDo.Key?step.Key:at.Label,target.Text);throw;
            }
            // Sent, and only its result is unclear. The loop looks for that itself.
            catch(Exception e) when(sent && !token.IsCancellationRequested && Passes(e)){}
            // Anything else is unknown and ends the task.
            var after=measure();
            // The real mouse moved for these, and MouseAct watched the person itself.
            // Keys were measured when they were sent.
            if(!mouse)idle.RequireInput(after,true);
            idle=after;
            host.Did?.Invoke(Looking?"look":act,step.Do==KnownDo.Key?step.Key:at.Label,target.Text);
            return true;
        }
        // The keys that were just sent count as input for Windows. The mouse and held keys still show
        // the person. Their next key does too, because everything is measured from here.
        void Typed(){
            Thread.Sleep(15);
            var after=measure();
            (idle with{At=after.At}).RequireInput(after,true);
            idle=after;
        }
        // What is written in a field. Null when it can't be read, or can't be written in.
        static string? Written(AutomationElement f){
            if(f.TryGetCurrentPattern(ValuePattern.Pattern,out var value))return ((ValuePattern)value).Current.IsReadOnly?null:((ValuePattern)value).Current.Value;
            // The page of a word processor has no value, only text.
            if(ProcessName((uint)f.Current.ProcessId) is not ("notepad" or "wordpad" or "winword") || !f.TryGetCurrentPattern(TextPattern.Pattern,out var text))return null;
            return ((TextPattern)text).DocumentRange.GetText(KnownSteps.MostText*4).TrimEnd('\r','\n');
        }
        static bool HasKeyboard(nint target,FastSeen at){
            var f=AutomationElement.FocusedElement;
            if(f==null || GetForegroundWindow()!=target)return false;
            var c=f.Current;var r=c.BoundingRectangle;
            GetWindowThreadProcessId(target,out uint pid);
            return c.ProcessId==pid && !c.IsPassword && c.IsEnabled && c.HasKeyboardFocus && TakesText(f) && Same(c.Name??"",at.Label) &&
                !r.IsEmpty && at.Box.Contains((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2));
        }
        // The field has the keyboard now. Words that were there were agreed to be replaced.
        static void Write(nint target,FastSeen at,string words,Action<bool> gate,CancellationToken token){
            AutomationElement Field(){
                var f=AutomationElement.FocusedElement;
                var r=f?.Current.BoundingRectangle??System.Windows.Rect.Empty;
                if(f==null || f.Current.IsPassword || r.IsEmpty || !at.Box.Contains((int)(r.Left+r.Width/2),(int)(r.Top+r.Height/2)))throw Error("The field did not take the keyboard. I typed nothing.");
                return f;
            }
            var field=Field();
            if(Written(field) is not {} was)throw Error("I can’t read that field back, so I typed nothing.");
            if(was.Length>0){Execute(target,"key","ctrl+a",0,0,token,true,null,gate);gate(true);Field();}
            Execute(target,"type",words,0,0,token,true,null,gate);gate(true);
        }
        // Only keys that the step format allows. Execute knows fewer.
        static void PressKey(nint target,string key,Action<bool> gate,CancellationToken token){
            if(!KnownSteps.Allowed(key))throw Error("That key is not one I use.");
            GetWindowThreadProcessId(target,out uint pid);
            if(ProcessName(pid) is "explorer" or "searchhost" or "searchapp" or "startmenuexperiencehost")throw Error("Keyboard actions in Windows shell windows are disabled.");
            Focus(target);RequireFocus(target);
            var parts=key.Split('+');string last=parts[^1];
            var held=parts[..^1].Select(p=>p switch{"Ctrl"=>17,"Shift"=>16,_=>18}).ToArray();
            int vk=last switch{"Enter"=>13,"Tab"=>9,"Esc"=>27,"Space"=>32,"Alt"=>18,"Home"=>36,"End"=>35,"PageUp"=>33,"PageDown"=>34,"Left"=>37,"Right"=>39,"Up"=>38,"Down"=>40,
                "Plus"=>0xBB,"Minus"=>0xBD,"Comma"=>0xBC,"Period"=>0xBE,"Slash"=>0xBF,"NumPlus"=>0x6B,"LeftBracket"=>0xDB,"RightBracket"=>0xDD,_=>last.Length==1?last[0]:111+int.Parse(last[1..])};
            var focus=AutomationElement.FocusedElement;
            if(focus==null || focus.Current.IsPassword)throw Error("I can’t tell where that key would go.");
            if(KnownSteps.Typed(key) && TakesText(focus))throw Error("The keyboard is in a text box, so that key would type a letter. I left it.");
            int extra=vk is >=33 and <=40?1:0;
            gate(false);token.ThrowIfCancellationRequested();RequireFocus(target);
            // One batch, so a stop can't leave Ctrl or Alt down.
            Send([..held.Select(h=>Key(h,0)),Key(vk,extra),Key(vk,extra|2),..held.Reverse().Select(h=>Key(h,2))]);
            gate(true);
        }
        static bool TakesText(AutomationElement f){
            var kind=f.Current.ControlType;
            if(kind==ControlType.Edit || kind==ControlType.ComboBox || kind==ControlType.Spinner)return true;
            // A web page is a document that can't be written in.
            return f.TryGetCurrentPattern(ValuePattern.Pattern,out var v)?!((ValuePattern)v).Current.IsReadOnly:kind==ControlType.Document;
        }
        void RequireUnchanged(){
            if(!SameWindow())throw new InputTakeoverException("The active window changed. I stopped.");
        }
    }

    // Open menus are read too (OpenMenus), once this way of working is in use.
    static volatile bool menusToo;
}
