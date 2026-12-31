using System;
using System.Text;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DrewOrbit;

public static partial class Desktop
{
    // Interpret a direction separately from cadence and distance. One turn gets
    // one bounded move, even if the speaker repeats "down" or says "keep".
    // These immutable grammars are reused rather than competing for the
    // framework's small global static Regex cache with other routes.
    const string ScrollSurface=@"(?:(?:the|this|that) )?(?:web ?page|window|screen|page|list|article|document|feed)";
    const string ScrollDistance=@"(?:(?:(?:a (?:tiny )?)?(?:little(?: bit)?|bit|touch|tad)|slightly|some)(?: (?:more|further|farther))?|further|farther|more|another page)";
    const string ScrollVerb=@"(?:(?:continue|keep(?: on)?|carry on) (?:to )?scroll(?:ing)?|scroll(?:ing)?|move|go|page|show me|take me)";
    static readonly Regex ScrollQuoted=new(@"(?<![\p{L}\p{N}])['‘’]|['‘’](?![\p{L}\p{N}])|^\s*>");
    static readonly Regex ScrollLead=new(@"^(?:(?:um+|uh+|hey|just|please|can we|could we|mind|do you mind|would you mind|let s) )+");
    static readonly Regex ScrollRepeated=new(@"\b(scroll|down|up|left|right)(?: (?:uh |um )?\1\b)+");
    static readonly Regex ScrollSmooth=new(@"\b(?:smooth(?:ly)?|gently|slow(?:ly)?)\b");
    static readonly Regex ScrollShort=new(@"\b(?:little|bit|slightly|tiny|gently|slow(?:ly)?|touch|tad)\b");
    static readonly Regex ScrollSpace=new(@"\s+");
    static readonly Regex ScrollPointing=new(@"^(?:show me|take me) (?:up|down)$");
    static readonly Regex ScrollVertical=new("^(?:"+ScrollVerb+"(?: "+ScrollSurface+")?|(?="+ScrollDistance+" )) ?(?:"+ScrollDistance+@" )?(?<dir>up|down)(?: "+ScrollDistance+")?(?: (?:on |in )?"+ScrollSurface+@")?(?: again| for me| please)?$");
    static readonly Regex ScrollHorizontal=new(@"^scroll (?:the (?:page|window|spreadsheet|panel) )?(?:"+ScrollDistance+@" )?(?:to the )?(?<dir>left|right)(?: "+ScrollDistance+@")?(?: again| for me| please)?$");
    static readonly Regex ScrollRepeat=new(@"^(?:keep(?: on)? scrolling|carry on scrolling|continue scrolling|scroll again|scroll (?:some|a little|a bit) more|scroll (?:further|farther))$");
    static readonly Regex ScrollHere=new(@"(?<=^scroll .*)(?:(?<=up|down) right)?(?: over)? here(?= please$|$)");
    internal static string? ScrollRequest(string text){
        if(text.Length>250 || Intent.IsDiscussion(text) || text.IndexOfAny(['"','“','”','«','»','\u0060'])>=0 || ScrollQuoted.IsMatch(text))return null;
        string q=Words(Actions.CommandText(WithoutDisplay(text)));
        q=ScrollLead.Replace(q,"");
        q=ScrollRepeated.Replace(q,"$1");
        bool smooth=ScrollSmooth.IsMatch(q);
        bool shortStep=ScrollShort.IsMatch(q);
        q=ScrollSmooth.Replace(q,"").Trim();
        q=ScrollSpace.Replace(q," ");
        if(ScrollPointing.IsMatch(q))return null;
        // "Scroll down here" means the area under the mouse, not the largest one of the window.
        bool here=ScrollHere.IsMatch(q);
        if(here)q=ScrollHere.Replace(q,"");
        var m=ScrollVertical.Match(q);
        string direction;
        if(m.Success)direction=m.Groups["dir"].Value;
        // Explicit horizontal scroll only; do not consume general movement.
        else if(ScrollHorizontal.Match(q) is {Success:true} horizontalMatch)
            direction=horizontalMatch.Groups["dir"].Value;
        else if(ScrollRepeat.IsMatch(q))direction="repeat";
        else return null;
        if(here && direction=="repeat")return null;
        return "scroll "+direction+(shortStep?" small":"")+(smooth?" smooth":"")+(here?" here":"");
    }

    // Retain only geometry and ephemeral identifiers, never document text.
    sealed record ScrollStep(nint Window,uint Pid,Rectangle Bounds,string Owner,ScrollPageIdentity Page,bool Up,bool Horizontal,bool Small,bool Smooth,double Position,double ViewSize,long When,Point? Pointer=null);
    static ScrollStep? lastScroll;
    // No concurrent dispatches or stale continuation publication. This lock
    // protects only small in-memory state; never hold it across UIA or callbacks.
    static readonly object scrollLeaseLock=new();
    static bool scrollActive;
    static volatile bool scrollSuperseded;
    static ScrollStep? BeginScroll(CancellationToken token){
        lock(scrollLeaseLock){
            var previous=lastScroll;
            lastScroll=null;
            if(scrollActive){
                scrollSuperseded=true;
                token.ThrowIfCancellationRequested();
                throw Error("Another scroll is still finishing. I stopped the overlapping request.");
            }
            token.ThrowIfCancellationRequested();
            scrollActive=true;
            scrollSuperseded=false;
            return previous;
        }
    }
    static void RequireScrollLease(CancellationToken token){
        token.ThrowIfCancellationRequested();
        // The owning operation cannot be replaced until EndScroll. All
        // writes remain under scrollLeaseLock; this read never waits for it.
        if(scrollSuperseded)throw Error("A newer scroll request interrupted this scroll.");
        token.ThrowIfCancellationRequested();
    }
    static void EndScroll(){
        lock(scrollLeaseLock){scrollActive=false;scrollSuperseded=false;}
    }

    static AutomationElement? ScrollOwner(Point point,nint h,CancellationToken token,bool horizontal=false){
        RequireScrollLease(token);
        if(TopAt(point)!=h)return null;
        var node=AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y));
        for(int depth=0;node!=null && depth<32;depth++,node=TreeWalker.ControlViewWalker.GetParent(node)){
            RequireScrollLease(token);
            if(!node.Current.IsOffscreen && node.Current.IsEnabled && node.Current.BoundingRectangle.Contains(point.X,point.Y)
                && node.TryGetCurrentPattern(ScrollPattern.Pattern,out var pattern) && AxisScrollable((ScrollPattern)pattern,horizontal))return node;
            if(node.Current.NativeWindowHandle==h.ToInt64())break;
        }
        return null;
    }
    static bool AxisScrollable(ScrollPattern scroll,bool horizontal)=>horizontal?scroll.Current.HorizontallyScrollable:scroll.Current.VerticallyScrollable;
    static double AxisPosition(ScrollPattern scroll,bool horizontal)=>horizontal?scroll.Current.HorizontalScrollPercent:scroll.Current.VerticalScrollPercent;
    static double AxisSize(ScrollPattern scroll,bool horizontal)=>horizontal?scroll.Current.HorizontalViewSize:scroll.Current.VerticalViewSize;
    static bool OwnsScroll(AutomationElement node,Point point,nint h,CancellationToken token,bool horizontal=false)=>
        ScrollOwner(point,h,token,horizontal) is {} current && Automation.Compare(node,current);

    // An ancestor and its nested child are one branch; two independent branches
    // are ambiguous without a pointing request. Use actual UIA ancestry, not
    // rectangle containment (overlapping sibling panels need not be nested).
    static bool ScrollAncestor(AutomationElement ancestor,AutomationElement element,CancellationToken token){
        AutomationElement? node=element;
        for(int depth=0;node!=null && depth<32;depth++){
            RequireScrollLease(token);
            if(Automation.Compare(ancestor,node))return true;
            node=TreeWalker.RawViewWalker.GetParent(node);
        }
        return false;
    }

    static Point CenterOf(Rectangle r)=>new(r.Left+r.Width/2,r.Top+r.Height/2);
    // A window can hang off the edge, or lie across a gap between displays of different sizes. Its
    // middle is then on no display, and nothing covers it. Use its largest part on one display.
    internal static Rectangle ShownPart(Rectangle window,Rectangle[] displays){
        var middle=CenterOf(window);
        if(displays.Any(d=>d.Contains(middle)))return window;
        var part=displays.Select(d=>Rectangle.Intersect(d,window)).OrderByDescending(r=>(long)r.Width*r.Height).FirstOrDefault();
        return part.IsEmpty?window:part;
    }
    static (AutomationElement Owner,Point Point) VisibleScroll(nint h,Rectangle bounds,CancellationToken token,bool horizontal=false){
        bounds=ShownPart(bounds,Monitors().Select(m=>m.Bounds).ToArray());
        var center=CenterOf(bounds);
        if(TopAt(center)!=h)throw Error(Covering(h,center,"The middle of that window"));
        var centerOwner=ScrollOwner(center,h,token,horizontal);
        bool browser=Browser(h);
        // Keep the existing native center route. In a browser a center hit is
        // insufficient: UIA can return one of two independent panes at a gutter.
        if(!browser && centerOwner!=null)return(centerOwner,center);
        var root=browser?FirstPage(h,token,ReadingPage):AutomationElement.FromHandle(h);
        var filter=new AndCondition(new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty,true),
            new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
            new PropertyCondition(AutomationElement.IsEnabledProperty,true));
        // Fresh, element-only cache for candidate discovery, never retained
        // across scans or used as proof of final dispatch/settlement.
        var cache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.Full};
        cache.Add(AutomationElement.BoundingRectangleProperty);
        var axisProperty=horizontal?ScrollPattern.HorizontallyScrollableProperty:ScrollPattern.VerticallyScrollableProperty;
        cache.Add(axisProperty);
        AutomationElementCollection options;
        using(cache.Activate())options=root.FindAll(TreeScope.Subtree,filter);
        RequireScrollLease(token);
        if(options.Count>40)throw Error("Several areas can scroll. Choose the panel first.");
        AutomationElement? deepest=centerOwner;
        (AutomationElement Owner,Point Point)? choice=null;
        foreach(AutomationElement node in options){
            RequireScrollLease(token);
            var axis=node.GetCachedPropertyValue(axisProperty,true);
            if(axis is bool canScroll){
                if(!canScroll)continue;
            }else if(!node.TryGetCurrentPattern(ScrollPattern.Pattern,out var raw) || !AxisScrollable((ScrollPattern)raw,horizontal))continue;
            var box=System.Windows.Rect.Intersect(node.Cached.BoundingRectangle,new(bounds.Left,bounds.Top,bounds.Width,bounds.Height));
            if(box.IsEmpty || box.Width<48 || box.Height<48)continue;
            if(browser){
                if(deepest==null || ScrollAncestor(deepest,node,token))deepest=node;
                // Two separate panels: the one under the mouse, otherwise the larger one.
                else if(!ScrollAncestor(node,deepest,token)){if(PreferPanel(node.Cached.BoundingRectangle,deepest.Current.BoundingRectangle))deepest=node;else continue;}
                if(centerOwner!=null)continue;
            }
            var p=new Point((int)(box.X+box.Width*.5),(int)(box.Y+box.Height*.5));
            if(!OwnsScroll(node,p,h,token,horizontal))continue;
            if(choice!=null){
                if(!ScrollAncestor(choice.Value.Owner,node,token) && !PreferPanel(box,choice.Value.Owner.Current.BoundingRectangle))continue;
            }
            choice=(node,p);
        }
        if(centerOwner!=null)return(centerOwner,center);
        if(choice==null && options.Count==0)throw new NoScrollPatternException();
        return choice??throw Error(NothingScrolls);
    }
    // Never reduce page identity to a 32-bit hash. A tab change can
    // preserve the URL and reuse the same renderer window.
    readonly record struct ScrollPageIdentity(string WindowOrUrl,string Document,string Tab);
    static ScrollPageIdentity ScrollPage(nint h,AutomationElement owner,CancellationToken token=default){
        RequireScrollLease(token);
        if(!Browser(h))return new(Name(h),owner.Current.AutomationId,"");
        // Discover documents and selected tabs in one fresh traversal.
        // Avoid a second full browser tree walk at each dispatch/settle fence.
        var filter=new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
            new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem),
                             new PropertyCondition(SelectionItemPattern.IsSelectedProperty,true)));
        var root=AutomationElement.FromHandle(h);
        var cache=new CacheRequest{TreeScope=TreeScope.Element};
        cache.Add(AutomationElement.ControlTypeProperty);
        cache.Add(AutomationElement.IsOffscreenProperty);
        AutomationElementCollection matches;
        using(cache.Activate())matches=root.FindAll(TreeScope.Descendants,filter);
        RequireScrollLease(token);
        var visible=matches.Cast<AutomationElement>().Where(x=>!x.Cached.IsOffscreen).ToArray();
        var documents=visible.Where(x=>x.Cached.ControlType==ControlType.Document).ToArray();
        int main=PageRule.Page(documents.Select(x=>{var r=x.Current.BoundingRectangle;return (Val(x),r.IsEmpty?0:r.Width*r.Height);}).ToArray(),a=>ReadablePage(a));
        var page=main>=0 && ReadablePage(Val(documents[main]))?documents[main]:null;
        if(page==null || page.Current.IsOffscreen)throw Error("The scroll page is no longer visible.");
        var selected=StripTabs(visible.Where(x=>x.Cached.ControlType==ControlType.TabItem),
            BoxOf,BoxOf(page));
        if(selected.Length!=1 || selected[0].Current.IsOffscreen ||
           selected[0].GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is not true)
            throw Error("I couldn't verify the active scroll tab.");
        var tab=string.Join(".",selected[0].GetRuntimeId());
        var document=string.Join(".",page.GetRuntimeId());
        var url=Val(page);
        if(tab.Length==0 || document.Length==0 || !ReadablePage(url))throw Error("I couldn't verify the active scroll page.");
        RequireScrollLease(token);
        return new(url,document,tab);
    }

    /// <summary>The same tab and the same document. Many pages write the place they show into their address while they scroll,
    /// and a window's title changes with every song or message. Neither is another page.</summary>
    internal static bool SameScrollPage(string beforeUrl,string beforeDocument,string beforeTab,string url,string document,string tab)=>
        beforeDocument==document && beforeTab==tab && (tab=="" || beforeUrl==url ||
            Uri.TryCreate(beforeUrl,UriKind.Absolute,out var a) && Uri.TryCreate(url,UriKind.Absolute,out var b) && a.GetLeftPart(UriPartial.Authority)==b.GetLeftPart(UriPartial.Authority));
    static bool SameScrollPage(ScrollPageIdentity a,ScrollPageIdentity b)=>SameScrollPage(a.WindowOrUrl,a.Document,a.Tab,b.WindowOrUrl,b.Document,b.Tab);
    /// <summary>How far down it is, in screens. A page that loads more while it scrolls gets longer, so its percentage alone says nothing.</summary>
    internal static double ScrollOffset(double position,double size)=>size is >0 and <100?position*(100-size)/size/100:position/100;
    /// <summary>Whether it went the way that was asked for, also when the page got longer meanwhile.</summary>
    internal static bool ScrolledOn(double start,double startSize,double position,double size,bool up)=>
        double.IsFinite(position) && double.IsFinite(size) && (up?-1:1)*(ScrollOffset(position,size)-ScrollOffset(start,startSize))>=.03;

    static void RequireScrollTarget(nint h,Point point,AutomationElement owner,ScrollPageIdentity page,Rectangle bounds,CancellationToken token,bool horizontal=false){
        RequireScrollLease(token);RequireFocus(h);
        if(bounds!=Bounds(h) || !OwnsScroll(owner,point,h,token,horizontal) || !SameScrollPage(page,ScrollPage(h,owner,token)))
            throw Error("The scroll target or page changed. I couldn't verify the scroll.");
        RequireScrollLease(token);
    }

    internal static string NavigateScroll(nint h,string value,CancellationToken token,Action? before=null){
        // Consume continuation even if the new request was cancelled before entry.
        var previous=BeginScroll(token);
        try{
            RequireScrollLease(token);
            if(!Regex.IsMatch(value,@"^scroll (?:up|down|left|right|repeat)(?: small)?(?: smooth)?(?: here)?$"))throw Error("I need a scroll direction.");
            bool repeat=value.StartsWith("scroll repeat",StringComparison.Ordinal);
            uint pid=Check(h);
            var bounds=Bounds(h);
            const string expired="The scroll context changed. Should I scroll up or down?";
            // "Keep scrolling" goes on in the same area, wherever the mouse is by then.
            Point? pointer=repeat?previous?.Pointer:null;
            if(pointer is {} was)pointer=new(was.X+bounds.X-previous!.Bounds.X,was.Y+bounds.Y-previous.Bounds.Y); // The window may have been moved.
            if(value.EndsWith(" here",StringComparison.Ordinal)){
                if(!GetCursorPos(out var mouse) || TopAt(mouse)!=h)throw Error("The mouse isn’t over that window, so I didn’t scroll. Point at the part you mean.");
                pointer=mouse;
            }
            if(repeat && (previous==null || previous.Window!=h || previous.Pid!=pid || 
                          Environment.TickCount64-previous.When is <0 or >120000))throw Error(expired);
            bool horizontal=repeat?previous!.Horizontal:value.StartsWith("scroll left",StringComparison.Ordinal)||value.StartsWith("scroll right",StringComparison.Ordinal);
            before?.Invoke();RequireScrollLease(token);BrowserFocus(h,token);RequireFocus(h);
            var idle=Measure();
            bool up=repeat?previous!.Up:value.StartsWith("scroll up",StringComparison.Ordinal)||value.StartsWith("scroll left",StringComparison.Ordinal);
            bool small=value.Contains(" small"),smooth=value.Contains(" smooth");
            // A bare continuation keeps the last verified step size/cadence.
            // Explicit modifiers or a fresh direction select a new cadence.
            if(repeat && !small && !smooth){small=previous!.Small;smooth=previous.Smooth;}
            AutomationElement owner;Point p;
            if(pointer is Point at){
                owner=ScrollOwner(at,h,token,horizontal)??throw Error("I can’t scroll the part under the mouse by itself. Say “scroll down” for the whole window.");
                p=at;
            }
            else try{(owner,p)=VisibleScroll(h,bounds,token,horizontal);}
            catch(NoScrollPatternException){return PlainScroll(h,pid,bounds,idle,up,horizontal,small,smooth,repeat?previous:null,expired,token,before);}
            var page=ScrollPage(h,owner,token);
            var key=string.Join(".",owner.GetRuntimeId());
            var scroll=(ScrollPattern)owner.GetCurrentPattern(ScrollPattern.Pattern);
            // "More" goes on the same way in the same pane, wherever that is now: the page may have grown, and the person may have moved it.
            if(repeat && (!SameScrollPage(previous!.Page,page) || previous.Owner!=key))throw Error(expired);
            void Guard(bool dispatched){
                if(!dispatched)before?.Invoke();
                RequireScrollLease(token);
                if(bounds!=Bounds(h))throw Error("The window moved. I stopped scrolling.");
                GuardLinkInput(idle,bounds,true,dispatched);
            }
            double otherStart=horizontal?AxisPosition(scroll,false):0;
            Guard(false);
            var settled=ApplyScroll(h,p,owner,scroll,up,token,Guard,small,smooth,page,bounds,pointer==null,horizontal,otherStart);
            Guard(true);
            RequireScrollTarget(h,p,owner,page,bounds,token,horizontal);
            if(horizontal && AxisPosition(scroll,false)!=otherStart)
                throw Error("The scroll position changed before I could confirm it.");
            Guard(true);
            token.ThrowIfCancellationRequested();
            lock(scrollLeaseLock){
                RequireScrollLease(token);
                lastScroll=new(h,pid,bounds,key,page,up,horizontal,small,smooth,settled.Position,settled.ViewSize,Environment.TickCount64,pointer);
            }
            if(horizontal)return up?"Scrolled left.":"Scrolled right.";
            return up?"Scrolled up.":"Scrolled down.";
        }finally{EndScroll();}
    }
    static void IndependentScroll(nint h,Point point,bool up,CancellationToken token,Action<bool>? checkInput=null){
        BeginScroll(token);
        try{
            RequireScrollLease(token);RequireFocus(h);
            var owner=ScrollOwner(point,h,token)??throw Error("This area doesn't expose independent scrolling. I left your mouse in place.");
            var scroll=(ScrollPattern)owner.GetCurrentPattern(ScrollPattern.Pattern);
            ApplyScroll(h,point,owner,scroll,up,token,checkInput,false,false,ScrollPage(h,owner,token),Bounds(h));
            RequireScrollLease(token);
        }finally{EndScroll();}
    }
    // A new element-only snapshot per polling iteration batches the two
    // cross-process properties. Never reuse a snapshot across iterations.
    // Final dispatch and settlement confirmation still use live reads.
    static (double Position,double Size) ReadScrollSample(AutomationElement owner,ScrollPattern scroll,CacheRequest cache,bool horizontal){
        var snapshot=owner.GetUpdatedCache(cache);
        var position=snapshot.GetCachedPropertyValue(horizontal?ScrollPattern.HorizontalScrollPercentProperty:ScrollPattern.VerticalScrollPercentProperty,true);
        var size=snapshot.GetCachedPropertyValue(horizontal?ScrollPattern.HorizontalViewSizeProperty:ScrollPattern.VerticalViewSizeProperty,true);
        if(position is double p && size is double v)return(p,v);
        // Some providers do not expose cached pattern properties. Read live
        // instead; do not swallow element-unavailable or other provider errors.
        return(AxisPosition(scroll,horizontal),AxisSize(scroll,horizontal));
    }

    static (double Position,double ViewSize) ApplyScroll(nint h,Point point,AutomationElement owner,ScrollPattern scroll,bool up,CancellationToken token,Action<bool>? check,bool small,bool smooth,ScrollPageIdentity page,Rectangle bounds,bool unpointed=false,bool horizontal=false,double otherStart=0){
        double start=AxisPosition(scroll,horizontal);
        void CheckOtherAxis(){
            if(horizontal && AxisPosition(scroll,false)!=otherStart)
                throw Error("The other scroll axis changed. I couldn't verify the scroll.");
        }
        CheckOtherAxis();
        if(up?start==0:start==100)throw Error(horizontal?(up?"Already at the left edge.":"Already at the right edge."):(up?"Already at the top.":"Already at the bottom."));
        if(!double.IsFinite(start) || start<0 || start>100)throw Error("The scroll position is unavailable.");
        AnnounceIndependent(point,token);
        RequireScrollTarget(h,point,owner,page,bounds,token,horizontal);
        start=AxisPosition(scroll,horizontal); // A page that loads more has moved on by itself. It starts from here.
        double size=AxisSize(scroll,horizontal);
        if(!double.IsFinite(size) || size<0 || size>100)throw Error("The scroll range is unavailable.");
        bool browser=Browser(h);
        // Chromium can hold a SetScrollPercent call for seconds. Deliver one
        // wheel message to the verified renderer. This leaves the user's real
        // pointer untouched and lets Chromium animate according to its settings.
        var renderer=WindowFromPoint(point);
        var name=new StringBuilder(128);
        var role=owner.Current.ControlType;
        bool wheel=browser && point.X is >=short.MinValue and <=short.MaxValue &&
            point.Y is >=short.MinValue and <=short.MaxValue && renderer!=h &&
            GetAncestor(renderer,2)==h && GetClassName(renderer,name,name.Capacity)>0 &&
            name.ToString()=="Chrome_RenderWidgetHostHWND" &&
            (role==ControlType.Document || role==ControlType.Group || role==ControlType.Pane || role==ControlType.Custom) &&
            // Over a number, a slider or a list to choose from, the wheel would change its value. Then the page is moved without a wheel.
            !ValueAt(h,point);
        check?.Invoke(false);
        RequireScrollLease(token);
        if(unpointed && browser){
            var selected=VisibleScroll(h,bounds,token,horizontal);
            if(!Automation.Compare(selected.Owner,owner))
                throw Error("The scroll target changed. I stopped scrolling.");
        }
        RequireScrollTarget(h,point,owner,page,bounds,token,horizontal);
        CheckOtherAxis();
        start=AxisPosition(scroll,horizontal);size=AxisSize(scroll,horizontal);
        if(!double.IsFinite(start) || start<0 || start>100 || !double.IsFinite(size) || size<0 || size>100)throw Error("The scroll position is unavailable.");
        // The reads above can take a second in a busy page. A click, key or spoken stop that
        // came in meanwhile must win, so ask once more with nothing slow left before the scroll.
        check?.Invoke(false);
        RequireFocus(h);
        if(WindowFromPoint(point)!=renderer || GetAncestor(renderer,2)!=h)throw Error("Scroll target changed.");
        RequireScrollLease(token);
        if(wheel){
            // Screen coordinates packed as signed 16-bit halves. No keys or
            // modifier bits; never resend after an uncertain acknowledgement.
            int delta=(horizontal?(up?-1:1):(up?1:-1))*(small?120:smooth?240:360);
            RequireScrollLease(token);
            if(ButtonMessage(renderer,horizontal?0x020Eu:0x020Au,delta<<16,(point.X&65535)|(point.Y<<16),0x22,300,out _)==0)
                throw Error("The browser didn't acknowledge scrolling. I didn't retry.");
        }else if(browser && size>0 && size<100){
            double distance=(small?30:85)*size/(100-size);
            double destination=Math.Clamp(start+(up?-distance:distance),0,100);
            RequireScrollLease(token);
            scroll.SetScrollPercent(horizontal?destination:ScrollPattern.NoScroll,horizontal?ScrollPattern.NoScroll:destination);
        }else{
            var amount=small?(up?ScrollAmount.SmallDecrement:ScrollAmount.SmallIncrement):
                (up?ScrollAmount.LargeDecrement:ScrollAmount.LargeIncrement);
            RequireScrollLease(token);
            scroll.Scroll(horizontal?amount:ScrollAmount.NoAmount,horizontal?ScrollAmount.NoAmount:amount);
        }
        // Keep ownership until the provider has returned. Cancellation
        // here means the effect is uncertain and must never be replayed.
        RequireScrollLease(token);
        check?.Invoke(true);
        // Chrome can report a one-pixel motion and pause during compositor animation.
        // Wait through that pause before making this a follow-up reference.
        double last=start,lastSize=size;
        var settlement=new ScrollSettlement();
        long began=Environment.TickCount64;
        var sampleCache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
        sampleCache.Add(horizontal?ScrollPattern.HorizontalScrollPercentProperty:ScrollPattern.VerticalScrollPercentProperty);
        sampleCache.Add(horizontal?ScrollPattern.HorizontalViewSizeProperty:ScrollPattern.VerticalViewSizeProperty);
        double minimum=size>0 && size<100?Math.Min(100,3*size/(100-size)):0;
        while(settlement.CanPoll(Environment.TickCount64-began)){
            RequireScrollLease(token);RequireFocus(h);
            check?.Invoke(true);
            RequireScrollLease(token);
            // Percent can change without movement if content is added or removed. Then the distance in screens decides.
            CheckOtherAxis();
            var sample=ReadScrollSample(owner,scroll,sampleCache,horizontal);
            RequireScrollLease(token);
            double after=sample.Position;
            bool grew=sample.Size!=size;
            if(!double.IsFinite(after) || after<0 || after>100 || !grew && (up?after>start:after<start))
                throw Error("The scroll position changed unexpectedly.");
            bool moved=grew?ScrolledOn(start,size,after,sample.Size,up):after!=start && (!wheel || after==0 || after==100 || Math.Abs(after-start)>=minimum);
            if(settlement.Observe(after,moved,wheel,Environment.TickCount64-began)){
                RequireScrollTarget(h,point,owner,page,bounds,token,horizontal);
                CheckOtherAxis();
                double confirmed=AxisPosition(scroll,horizontal),range=AxisSize(scroll,horizontal);
                if(!double.IsFinite(confirmed) || confirmed<0 || confirmed>100 || range==size && (up?confirmed>start:confirmed<start))
                    throw Error("The scroll position changed unexpectedly.");
                check?.Invoke(true);
                RequireScrollLease(token);
                if(confirmed==after || range!=size && ScrolledOn(start,size,confirmed,range,up))return (confirmed,range);
                settlement.Again();
            }
            last=after;lastSize=sample.Size;
            token.WaitHandle.WaitOne(30);
            RequireScrollLease(token);
        }
        // Still gliding, but it went where it was asked to.
        if(ScrolledOn(start,size,last,lastSize,up)){RequireScrollTarget(h,point,owner,page,bounds,token,horizontal);return (last,lastSize);}
        throw Error(last==start?"No scroll change detected. The page may be at the edge.":"The page was still moving. I stopped.");
    }
}
